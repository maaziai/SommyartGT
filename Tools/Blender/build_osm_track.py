"""Builds a circuit on real Lagos streets from an OpenStreetMap layout (Tools/OSM/osm_route.py).

Map data (c) OpenStreetMap contributors, ODbL 1.0. Road surfaces, barriers, bridges and props reuse
the Lagos Grand Expressway builder (build_track.py); buildings are the real OSM footprints,
extruded to their mapped height (or a 2 to 5 floor estimate where OSM has none).

Run headless:
    blender -b --factory-startup --python Tools/Blender/build_osm_track.py -- <layout.json> <out folder> [--render <png>]

Outputs <out>/<id>.glb and <out>/<id>.json in the same format as the Expressway, so TrackBuilder
can assemble the Unity scene the same way.
"""

import json
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_track as bt  # noqa: E402

TRACK_ID = "VictoriaIslandIkoyi"
DISPLAY_NAME = "Victoria Island - Ikoyi"
CELL = 450.0               # building chunk size for culling
WATER_Z = 0.15             # lagoon surface, just above the ground plane
WATER = []


def inside(x, y, poly):
    hit = False
    for (ax, ay), (bx, by) in zip(poly, poly[1:] + poly[:1]):
        if (ay > y) != (by > y) and x < ax + (y - ay) * (bx - ax) / (by - ay):
            hit = not hit
    return hit


def in_water(p):
    return sum(inside(p.x, p.y, w) for w in WATER) % 2 == 1


def rotate_to_start(points):
    """Starts the lap on the flattest, straightest stretch on land, so the grid is level."""
    n = len(points)
    best, best_i = None, 0
    for i in range(0, n, 2):
        window = [points[(i + k) % n] for k in range(-45, 46, 3)]
        if max(abs(p.z) for p in window) > 0.01:
            continue
        a, m, b = points[(i - 40) % n], points[i], points[(i + 40) % n]
        bend = (a - m).normalized().dot((b - m).normalized())   # -1 is perfectly straight
        if best is None or bend < best:
            best, best_i = bend, i
    return points[best_i:] + points[:best_i]


def build_ground(points):
    xs = [p.x for p in points]
    ys = [p.y for p in points]
    x0, x1, y0, y1 = min(xs) - 900, max(xs) + 900, min(ys) - 900, max(ys) + 900
    bm = bmesh.new()
    uv = bm.loops.layers.uv.verify()
    step = 300.0                       # physics wants triangles under 500 m
    x = x0
    while x < x1:
        y = y0
        while y < y1:
            vs = [bm.verts.new((x, y, -0.06)), bm.verts.new((x + step, y, -0.06)),
                  bm.verts.new((x + step, y + step, -0.06)), bm.verts.new((x, y + step, -0.06))]
            f = bm.faces.new(vs)
            for loop in f.loops:
                loop[uv].uv = (loop.vert.co.x / 20.0, loop.vert.co.y / 20.0)
            y += step
        x += step
    ground = bt.mesh_object("GROUND_Main", bm, ["Ground_Urban"])

    objs = [ground]
    for k, ring in enumerate(WATER):
        bm = bmesh.new()
        verts = [bm.verts.new((x, y, WATER_Z)) for x, y in ring]
        edges = [bm.edges.new((verts[i], verts[(i + 1) % len(verts)])) for i in range(len(verts))
                 if verts[i].co != verts[(i + 1) % len(verts)].co]
        bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=edges)
        for f in bm.faces:
            if f.normal.z < 0:
                f.normal_flip()
        wuv = bm.loops.layers.uv.verify()
        for f in bm.faces:
            for loop in f.loops:
                loop[wuv].uv = (loop.vert.co.x / 20.0, loop.vert.co.y / 20.0)   # one wave tile per 20 m
        if bm.faces:
            objs.append(bt.mesh_object(f"WATER_{k:02d}", bm, ["Water"]))
        else:
            bm.free()
    return objs


FACADES = ["Facade_Sand", "Facade_White", "Facade_Terracotta", "Facade_Cream", "Facade_Glass", "Roof",
           "Shopfront", "WaterTank", "Balcony_White", "Balcony_Sand"]
def city_materials():
    """Facades, paving and ground shared by both circuits."""
    bt.material("Facade_Sand", (0.78, 0.70, 0.56), 0.8)
    bt.material("Facade_White", (0.88, 0.87, 0.84), 0.7)
    bt.material("Facade_Terracotta", (0.66, 0.42, 0.30), 0.8)
    bt.material("Facade_Cream", (0.86, 0.80, 0.64), 0.8)
    bt.material("Facade_Glass", (0.28, 0.40, 0.48), 0.2, 0.5)
    bt.material("Roof", (0.42, 0.40, 0.38), 0.9)
    bt.material("Shopfront", (0.30, 0.30, 0.30), 0.4)
    bt.material("Paving", (0.62, 0.58, 0.52), 0.9)
    bt.material("WaterTank", (0.06, 0.06, 0.07), 0.5)
    bt.material("Balcony_White", (0.90, 0.89, 0.86), 0.7)
    bt.material("Balcony_Sand", (0.80, 0.72, 0.58), 0.8)
    bt.material("Ground_Urban", (0.52, 0.49, 0.43), 1.0)
    bt.material("Ground", (0.30, 0.42, 0.20), 1.0)


SHOP_H = 4.0                    # ground floor: shopfronts and showrooms
PARAPET = 0.9                   # roof edge wall height


def wall_quad(bm, uv, a0, a1, z0, z1, run, seg, mat, tile_w, tile_h):
    f = bm.faces.new((bm.verts.new((*a0, z0)), bm.verts.new((*a1, z0)), bm.verts.new((*a1, z1)), bm.verts.new((*a0, z1))))
    f.material_index = mat
    for loop, (u, v) in zip(f.loops, ((run, z0), (run + seg, z0), (run + seg, z1), (run, z1))):
        loop[uv].uv = (u / tile_w, v / tile_h)


def add_tank(bm, x, y, z, rng):
    """Black or blue polythene water tank on a stand: the rooftop signature of Lagos."""
    r = rng.uniform(0.55, 0.8)
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=8, radius1=r, radius2=r * 0.92,
                                depth=r * 2.0, matrix=Matrix.Translation((x, y, z + 0.5 + r)))
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = 7
    bt.add_box(bm, Vector((x, y, z + 0.25)), (r * 2.1, r * 2.1, 0.5), mat=5)


def build_buildings(layout, points):
    """Real footprints from OpenStreetMap, extruded, chunked into cells for culling.
    Low and mid-rise blocks get a shopfront ground floor, a parapet round the roof and water tanks."""
    cells = {}
    rng = random.Random(2026)
    for b in layout["buildings"]:
        poly = b["poly"]
        if len(poly) < 3:
            continue
        cx = sum(p[0] for p in poly) / len(poly)
        cy = sum(p[1] for p in poly) / len(poly)
        key = (int(math.floor(cx / CELL)), int(math.floor(cy / CELL)))
        cells.setdefault(key, []).append(b)

    objects = []
    tanks = 0
    for (i, j), group in sorted(cells.items()):
        bm = bmesh.new()
        uv = bm.loops.layers.uv.verify()
        for b in group:
            h = max(3.5, min(b["h"], 180.0))
            rng.seed(b["id"])
            glass = h > 30
            wall = 4 if glass else rng.choice((0, 1, 2, 3, 8, 9))
            shops = not glass and h >= 7.0 and rng.random() < 0.75
            ring = b["poly"]
            # Counter-clockwise rings so wall normals face outwards.
            area = sum(ax * by - bx * ay for (ax, ay), (bx, by) in zip(ring, ring[1:] + ring[:1]))
            if area < 0:
                ring = ring[::-1]
            run = 0.0
            for k in range(len(ring)):
                a, c = ring[k], ring[(k + 1) % len(ring)]
                seg = math.dist(a, c)
                if seg < 0.05:
                    continue
                if shops:
                    wall_quad(bm, uv, a, c, -0.3, SHOP_H, run, seg, 6, 4.0, 4.3)
                    wall_quad(bm, uv, a, c, SHOP_H, h, run, seg, wall, 4.0, 3.4)
                else:
                    # One texture tile = one window bay (4 m) by one floor (3.4 m).
                    wall_quad(bm, uv, a, c, -0.3, h, run, seg, wall, 4.0, 3.4)
                run += seg
            try:
                roof = bm.faces.new([bm.verts.new((x, y, h)) for x, y in ring])
            except ValueError:
                continue
            roof.material_index = 5
            if not glass and abs(area) > 60:
                # Parapet: inset the roof and drop the middle, so the walls rise past the roof deck.
                res = bmesh.ops.inset_region(bm, faces=[roof], thickness=0.3, depth=-PARAPET, use_even_offset=True)
                for f in res["faces"]:
                    f.material_index = 5
            for loop in roof.loops:
                loop[uv].uv = (loop.vert.co.x / 6.0, loop.vert.co.y / 6.0)
            if h < 26 and abs(area) > 80 and rng.random() < 0.55:
                cx = sum(p[0] for p in ring) / len(ring)
                cy = sum(p[1] for p in ring) / len(ring)
                for _ in range(rng.randint(1, 3)):
                    x, y = cx + rng.uniform(-3, 3), cy + rng.uniform(-3, 3)
                    if inside(x, y, ring):
                        add_tank(bm, x, y, h - PARAPET, rng)
                        tanks += 1
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.01)
        objects.append(bt.mesh_object(f"BLD_{i:+03d}_{j:+03d}", bm, FACADES))
    print(f"building cells: {len(objects)}, water tanks: {tanks}")
    return objects

PAVE_IN = bt.ROAD_WIDTH / 2 + bt.SHOULDER + 0.7    # just behind the jersey barrier
PAVE_OUT = PAVE_IN + 4.5
VERGE_OUT = PAVE_OUT + 9.0      # grass verge between the walkway and the plots


def build_pavements(points, fr, inner=None, outer=None, z=0.12, uv_size=2.0, prefix="SIDEWALK", material="Paving"):
    """Interlocking-paver walkways behind the barriers wherever the road is at ground level
    (and, with other widths, the grass verges beyond them)."""
    inner = PAVE_IN if inner is None else inner
    outer = PAVE_OUT if outer is None else outer
    n = len(points)
    objects = []
    for c0 in range(0, n, bt.CHUNK):
        bm = bmesh.new()
        uv = bm.loops.layers.uv.verify()
        for k in range(c0, min(c0 + bt.CHUNK, n)):
            i, j = k, (k + 1) % n
            if points[i].z > 0.3 or points[j].z > 0.3:
                continue                                    # bridges have no pavement
            for side in (1, -1):
                ring = []
                for m, w in ((i, inner), (j, inner), (j, outer), (i, outer)):
                    p, (t, l) = points[m], fr[m]
                    q = p + l * side * w
                    ring.append(Vector((q.x, q.y, z)))
                if in_water(ring[2]) or in_water(ring[3]):
                    continue
                if side < 0:
                    ring.reverse()                          # keep the face pointing up
                f = bm.faces.new([bm.verts.new(v) for v in ring])
                for loop in f.loops:
                    loop[uv].uv = (loop.vert.co.x / uv_size, loop.vert.co.y / uv_size)
        if bm.faces:
            objects.append(bt.mesh_object(f"{prefix}_{c0 // bt.CHUNK:03d}", bm, [material]))
        else:
            bm.free()
    return objects


def prop_placements(points, fr):
    out = []
    n = len(points)
    hw = bt.ROAD_WIDTH / 2 + bt.SHOULDER + 1.6
    rng = random.Random(11)

    def place(kind, pos, yaw_deg):
        out.append({"type": kind, "position": bt.to_unity(pos), "yaw": round(yaw_deg, 2)})

    for i in range(0, n, 14):
        p, (t, l) = points[i], fr[i]
        side = 1 if (i // 14) % 2 == 0 else -1
        place("StreetLight", p + l * side * hw, bt.unity_yaw(l * side * -1))
    for i in range(4, n, 6):
        p, (t, l) = points[i], fr[i]
        if p.z > 0.3:
            continue
        for side in (1, -1):
            spot = p + l * side * (PAVE_OUT + rng.uniform(1.5, 4.0))
            spot.z = 0.0
            if in_water(spot):
                continue
            kind = "PalmTree" if ((i // 6) + (side > 0)) % 3 else "ShadeTree"
            place(kind, spot, rng.uniform(0, 360))
            bush = p + t * 12.0 + l * side * (PAVE_OUT + rng.uniform(0.8, 2.5))
            bush.z = 0.0
            if not in_water(bush) and rng.random() < 0.7:
                place("Bush", bush, rng.uniform(0, 360))
    bt.place_street_life(points, fr, place, PAVE_OUT, rng, in_water)
    for i in range(90, n, 260):
        p, (t, l) = points[i], fr[i]
        if p.z > 0.3:
            continue
        side = -1 if (i // 260) % 2 else 1
        place("Billboard", p + l * side * (hw + 9), bt.unity_yaw(-t))
    for i in range(400, n, 900):
        place("SignGantry", points[i], bt.unity_yaw(-fr[i][0]))
    return out


def render_preview(path, points):
    scene = bpy.context.scene
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 22
    cam_data.clip_end = 20000
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    # Low aerial view along the Lekki-Ikoyi Link Bridge.
    bridge = max(range(len(points)), key=lambda i: points[i].z)
    target = points[bridge]
    cam.location = target + Vector((-260, -320, 140))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 4
    sun.rotation_euler = (math.radians(55), 0, math.radians(-40))
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.62, 0.66, 0.74, 1)
    scene.world = world
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.light = "STUDIO"
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    bpy.data.objects.remove(sun)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    render = None
    if "--render" in args:
        i = args.index("--render")
        render = os.path.abspath(args[i + 1])
        args = args[:i] + args[i + 2:]
    with open(args[0], encoding="utf-8") as fh:
        layout = json.load(fh)
    out = os.path.abspath(args[1])
    os.makedirs(out, exist_ok=True)

    WATER.extend([[tuple(p) for p in w] for w in layout["water"]])
    bt.in_lagoon = in_water            # bridge piers stand on the lagoon bed

    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    bt.make_materials()
    city_materials()

    # Drive the lap anticlockwise (Ikoyi > Falomo > Victoria Island > Lekki > Link Bridge), the same
    # sense as the Expressway, so signs, gantries and billboards face the oncoming cars.
    points = rotate_to_start([Vector(p) for p in reversed(layout["centre"])])
    fr = bt.frames(points)
    length = len(points) * bt.SAMPLE_STEP

    objs = bt.build_road(points, fr)
    objs.append(bt.build_kerbs(points, fr))
    objs.append(bt.build_bridge(points, fr))
    objs.extend(build_ground(points))
    objs.extend(build_pavements(points, fr))
    objs.extend(build_pavements(points, fr, PAVE_OUT, VERGE_OUT, 0.08, 6.0, "VERGE", "Ground"))
    objs.extend(build_buildings(layout, points))
    objs.append(bt.build_start_gantry(points, fr))
    objs.extend(o for o in bpy.context.scene.objects if o.name.startswith("DECOR_") and o not in objs)

    if render:
        render_preview(render, points)
    bt.export_glb(os.path.join(out, TRACK_ID + ".glb"), objs)

    data = {
        "name": DISPLAY_NAME,
        "id": TRACK_ID,
        "attribution": layout["attribution"],
        "lengthMetres": round(length, 1),
        "roadWidth": bt.ROAD_WIDTH,
        "drivableHalfWidth": bt.ROAD_WIDTH / 2 + bt.SHOULDER,
        "sampleStep": bt.SAMPLE_STEP,
        "closed": True,
        "centre": [c for p in points for c in bt.to_unity(p)],
        "grid": bt.grid_slots(points, fr),
        "props": prop_placements(points, fr),
    }
    with open(os.path.join(out, TRACK_ID + ".json"), "w") as fh:
        json.dump(data, fh, separators=(",", ":"))
    print(f"BUILD_OSM_TRACK_OK samples={len(points)} length={length:.0f}m buildings={len(layout['buildings'])} "
          f"props={len(data['props'])}")


if __name__ == "__main__":
    main()
