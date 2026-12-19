"""Builds the Lagos Grand Expressway in Blender and exports it for Unity.

A fictional circuit inspired by Lagos, not a replica: a long expressway straight, an elevated
bridge over a lagoon, a flyover across a busy city road, a city section lined with towers and
billboards, and an S-bend chicane back to the start.

Outputs (Unity coordinates are written into the JSON; the GLB is converted by glTFast):
  <out>/LagosGrandExpressway.glb   road chunks, shoulders, barriers, bridge, ground, water,
                                   buildings, cross road, start gantry (each object prefixed
                                   ROAD_, SHOULDER_, BARRIER_, CONCRETE_, GROUND_, WATER_, BLD_, DECOR_)
  <out>/LagosGrandExpressway.json  centre line samples (position, width), prop placements, grid
  <out>/Props.glb                  reusable props: StreetLight, PalmTree, Billboard, SignGantry, Danfo, Cone

Run headless:
    blender -b --factory-startup --python Tools/Blender/build_track.py -- <out folder> [<blend folder>] [--render <png>]
"""

import json
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

TRACK_NAME = "LagosGrandExpressway"
ROAD_WIDTH = 16.0          # driving surface
SHOULDER = 2.5             # concrete shoulder each side, outside the white edge line
BARRIER_H = 0.85
SAMPLE_STEP = 3.0          # metres between centre-line samples
CHUNK = 40                 # samples per road chunk (about 120 m) for culling

# Control points (Blender metres: x east, y north, z up). Driven in this order, closed loop.
CONTROL = [
    (0, 0, 0), (200, 0, 0), (420, 0, 0), (580, 12, 0), (680, 85, 0.5), (722, 190, 3),
    (724, 300, 8.5), (722, 450, 9.5), (718, 590, 8), (700, 695, 3), (650, 785, 0.3),
    (560, 828, 0), (430, 832, 0), (335, 832, 4), (250, 832, 8.5), (165, 832, 4),
    (80, 830, 0), (-60, 818, 0), (-150, 760, 0), (-178, 640, 0), (-138, 525, 0),
    (-182, 405, 0), (-205, 265, 0), (-165, 120, 0), (-95, 28, 0),
]
CROSS_ROAD_X = 250.0       # the city road that passes under the flyover
LAGOON = (560.0, 900.0, 240.0, 640.0)   # x0, x1, y0, y1


def to_unity(v):
    """Blender (x, y, z) -> Unity (-x, z, -y), matching glTFast's conversion of our GLB."""
    return [round(-v[0], 3), round(v[2], 3), round(-v[1], 3)]


# ---------------------------------------------------------------------------------------------
# Centre line
# ---------------------------------------------------------------------------------------------
def catmull_rom(p0, p1, p2, p3, t, alpha=0.5):
    """Centripetal Catmull-Rom between p1 and p2."""
    def tj(ti, a, b):
        return ti + max((b - a).length, 1e-4) ** alpha
    t0 = 0.0
    t1 = tj(t0, p0, p1)
    t2 = tj(t1, p1, p2)
    t3 = tj(t2, p2, p3)
    t = t1 + (t2 - t1) * t
    a1 = p0 * ((t1 - t) / (t1 - t0)) + p1 * ((t - t0) / (t1 - t0))
    a2 = p1 * ((t2 - t) / (t2 - t1)) + p2 * ((t - t1) / (t2 - t1))
    a3 = p2 * ((t3 - t) / (t3 - t2)) + p3 * ((t - t2) / (t3 - t2))
    b1 = a1 * ((t2 - t) / (t2 - t0)) + a2 * ((t - t0) / (t2 - t0))
    b2 = a2 * ((t3 - t) / (t3 - t1)) + a3 * ((t - t1) / (t3 - t1))
    return b1 * ((t2 - t) / (t2 - t1)) + b2 * ((t - t1) / (t2 - t1))


def centre_line():
    pts = [Vector(p) for p in CONTROL]
    n = len(pts)
    dense = []
    for i in range(n):
        p0, p1, p2, p3 = pts[(i - 1) % n], pts[i], pts[(i + 1) % n], pts[(i + 2) % n]
        steps = max(8, int((p2 - p1).length / 1.0))
        for s in range(steps):
            dense.append(catmull_rom(p0, p1, p2, p3, s / steps))
    # Resample at an even spacing along the curve.
    out = [dense[0]]
    carry = 0.0
    for a, b in zip(dense, dense[1:] + [dense[0]]):
        seg = (b - a).length
        d = SAMPLE_STEP - carry
        while d <= seg:
            out.append(a.lerp(b, d / seg))
            d += SAMPLE_STEP
        carry = seg - (d - SAMPLE_STEP)
    if (out[-1] - out[0]).length < SAMPLE_STEP * 0.5:
        out.pop()
    # The spline overshoots below ground after the bridge and flyover ramps; the road
    # never goes under street level.
    for p in out:
        p.z = max(p.z, 0.0)
    return out


def frames(points):
    """Tangent and left vector (horizontal) at each sample."""
    n = len(points)
    result = []
    for i in range(n):
        t = points[(i + 1) % n] - points[(i - 1) % n]
        t.z = 0
        t.normalize()
        left = Vector((-t.y, t.x, 0.0))
        result.append((t, left))
    return result


# ---------------------------------------------------------------------------------------------
# Mesh helpers
# ---------------------------------------------------------------------------------------------
MATS = {}


def material(name, color, roughness=0.6, metallic=0.0, emission=None):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1)
        bsdf.inputs["Emission Strength"].default_value = 2.0
    m.diffuse_color = (*color, 1)   # viewport / preview colour
    MATS[name] = m
    return m


def make_materials():
    material("Road", (0.09, 0.09, 0.095), 0.85)
    material("Shoulder", (0.45, 0.45, 0.43), 0.9)
    material("Barrier", (0.72, 0.72, 0.70), 0.9)
    material("Concrete", (0.55, 0.55, 0.53), 0.9)
    material("Ground", (0.34, 0.38, 0.20), 1.0)
    material("Sand", (0.62, 0.55, 0.40), 1.0)
    material("Water", (0.05, 0.18, 0.22), 0.1)
    material("Kerb", (0.8, 0.1, 0.1), 0.7)
    material("BuildingA", (0.70, 0.68, 0.62), 0.8)
    material("BuildingB", (0.30, 0.42, 0.50), 0.3, 0.4)
    material("BuildingC", (0.80, 0.78, 0.74), 0.7)
    material("BuildingD", (0.45, 0.30, 0.22), 0.8)
    material("Windows", (0.12, 0.18, 0.24), 0.1, 0.6)
    material("Metal", (0.55, 0.56, 0.58), 0.4, 1.0)
    material("Paint_Green", (0.0, 0.42, 0.18), 0.5)
    material("Paint_White", (0.92, 0.92, 0.92), 0.5)
    material("Paint_Red", (0.75, 0.05, 0.05), 0.5)
    material("Paint_Yellow", (0.95, 0.72, 0.05), 0.5)
    material("Paint_Black", (0.03, 0.03, 0.03), 0.5)
    material("Gold", (0.83, 0.65, 0.2), 0.3, 1.0)
    material("Lamp", (1.0, 0.92, 0.75), 0.2, emission=(1.0, 0.85, 0.6))
    material("Bark", (0.35, 0.25, 0.15), 1.0)
    material("PalmFrond", (0.14, 0.36, 0.08), 0.6)      # Unity draws these two with leaf-shaped cut-outs
    material("Foliage", (0.12, 0.32, 0.08), 0.7)
    material("BillboardPanel", (0.9, 0.9, 0.9), 0.5)
    material("Glass", (0.05, 0.07, 0.08), 0.05)
    material("Tyre", (0.03, 0.03, 0.03), 0.9)


def mesh_object(name, bm, mat_names, parent=None):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    for m in mat_names:
        me.materials.append(MATS[m])
    if parent is not None:
        obj.parent = parent
    return obj


def add_box(bm, center, size, yaw=0.0, mat=0):
    res = bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Translation(Vector(center)) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Diagonal((*size, 1.0))
    bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mat
    return res["verts"]


def add_cylinder(bm, center, radius, depth, segments=10, mat=0, axis="Z", radius2=None, direction=None):
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius,
                                radius2=radius if radius2 is None else radius2, depth=depth)
    rot = {"Z": Matrix.Identity(4), "X": Matrix.Rotation(math.pi / 2, 4, "Y"), "Y": Matrix.Rotation(math.pi / 2, 4, "X")}[axis]
    if direction is not None:   # any axis: turn +Z onto the given direction
        rot = Vector((0, 0, 1)).rotation_difference(Vector(direction)).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot, verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mat
    return res["verts"]


def strip(bm, rows, closed_loop, mat=0, uv=None):
    """Connects rows of vertex positions into quads. rows[i] is a list of Vectors across."""
    vrows = [[bm.verts.new(p) for p in row] for row in rows]
    uv_layer = bm.loops.layers.uv.verify()
    count = len(vrows) if closed_loop else len(vrows) - 1
    for i in range(count):
        a, b = vrows[i], vrows[(i + 1) % len(vrows)]
        for j in range(len(a) - 1):
            f = bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
            f.material_index = mat
            if uv:
                for loop, (ri, cj) in zip(f.loops, ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))):
                    loop[uv_layer].uv = uv(ri, cj)
    return vrows


# ---------------------------------------------------------------------------------------------
# Track pieces
# ---------------------------------------------------------------------------------------------
def build_road(points, fr):
    n = len(points)
    hw = ROAD_WIDTH / 2
    objects = []
    for c0 in range(0, n, CHUNK):
        idx = [(c0 + k) % n for k in range(min(CHUNK, n - c0) + 1)]
        # Road surface: UV u across (0..1), v along (metres / 10).
        bm = bmesh.new()
        rows = []
        for i in idx:
            p, (t, l) = points[i], fr[i]
            rows.append([p + l * hw, p + l * (hw * 0.5), p, p - l * (hw * 0.5), p - l * hw])
        dist0 = c0 * SAMPLE_STEP
        strip(bm, rows, False, uv=lambda ri, cj: (cj / 4.0, (dist0 + ri * SAMPLE_STEP) / 10.0))
        objects.append(mesh_object(f"ROAD_{c0 // CHUNK:03d}", bm, ["Road"]))

        # Shoulders slope slightly down and out, then the barrier foot.
        bm = bmesh.new()
        for side in (1, -1):
            rows = []
            for i in idx:
                p, (t, l) = points[i], fr[i]
                a = p + l * side * hw
                b = p + l * side * (hw + SHOULDER) - Vector((0, 0, 0.04))
                rows.append([b, a] if side > 0 else [a, b])   # wound so the face points up
            strip(bm, rows, False, uv=lambda ri, cj: (cj, ri * SAMPLE_STEP / 4.0))
        objects.append(mesh_object(f"SHOULDER_{c0 // CHUNK:03d}", bm, ["Shoulder"]))

        # Jersey barriers (concrete profile) on both edges.
        bm = bmesh.new()
        profile = [(0.0, 0.0), (0.05, 0.08), (0.16, 0.25), (0.22, BARRIER_H), (0.38, BARRIER_H), (0.44, 0.25),
                   (0.55, 0.08), (0.6, 0.0)]
        for side in (1, -1):
            rows = []
            for i in idx:
                p, (t, l) = points[i], fr[i]
                base = p + l * side * (hw + SHOULDER) - Vector((0, 0, 0.04))
                row = [base + l * side * dx + Vector((0, 0, dz)) for dx, dz in profile]
                rows.append(list(reversed(row)) if side > 0 else row)   # outward-facing winding
            strip(bm, rows, False, uv=lambda ri, cj: (cj / 7.0, ri * SAMPLE_STEP / 4.0))
        objects.append(mesh_object(f"BARRIER_{c0 // CHUNK:03d}", bm, ["Barrier"]))
    return objects


def build_kerbs(points, fr):
    """Red and white kerbs on the inside of the sharper corners."""
    n = len(points)
    bm = bmesh.new()
    mat_red, mat_white = 0, 1
    for i in range(n):
        t0, _ = fr[i]
        t1, _ = fr[(i + 3) % n]
        turn = math.atan2(t0.x * t1.y - t0.y * t1.x, t0.dot(t1))   # + = left turn
        if abs(turn) < math.radians(4.5):
            continue
        side = 1 if turn > 0 else -1
        p, (t, l) = points[i], fr[i]
        a = p + l * side * (ROAD_WIDTH / 2 - 0.9) + Vector((0, 0, 0.02))
        b = a + l * side * 1.1 + Vector((0, 0, 0.04))
        a2 = a + t * SAMPLE_STEP
        b2 = b + t * SAMPLE_STEP
        verts = [bm.verts.new(v) for v in (a, b, b2, a2)]
        f = bm.faces.new(verts if side < 0 else list(reversed(verts)))
        f.material_index = mat_red if (i // 1) % 2 == 0 else mat_white
    return mesh_object("KERB_All", bm, ["Kerb", "Paint_White"])


def build_bridge(points, fr):
    """Deck underside, side beams and pillars wherever the road is raised."""
    n = len(points)
    hw = ROAD_WIDTH / 2 + SHOULDER + 0.6
    bm = bmesh.new()
    pillars = 0
    for i in range(n):
        p, (t, l) = points[i], fr[i]
        if p.z < 1.0:
            continue
        q, (t2, l2) = points[(i + 1) % n], fr[(i + 1) % n]
        # Deck slab 0.9 m thick under the road.
        top = [p + l * hw, p - l * hw, q - l2 * hw, q + l2 * hw]
        bot = [v - Vector((0, 0, 0.9)) for v in top]
        vt = [bm.verts.new(v) for v in top]
        vb = [bm.verts.new(v) for v in bot]
        bm.faces.new((vb[3], vb[2], vb[1], vb[0]))
        bm.faces.new((vt[0], vt[3], vb[3], vb[0]))
        bm.faces.new((vt[2], vt[1], vb[1], vb[2]))
        if i % 10 == 0 and p.z > 2.5:
            ground_z = -1.2 if in_lagoon(p) else -0.05
            h = p.z - 0.9 - ground_z
            for side in (1, -1):
                add_box(bm, p + l * side * (hw * 0.45) - Vector((0, 0, 0.9 + h / 2)), (1.6, 1.6, h))
            add_box(bm, p - Vector((0, 0, 1.4)), (hw * 2.0, 1.8, 1.0))   # pier cap
            pillars += 1
    return mesh_object("CONCRETE_Bridge", bm, ["Concrete"])


def in_lagoon(p):
    x0, x1, y0, y1 = LAGOON
    return x0 < p.x < x1 and y0 < p.y < y1


def build_ground():
    """Big ground plane split into tiles around the lagoon, plus the lagoon water."""
    bm = bmesh.new()
    x0, x1, y0, y1 = LAGOON
    ext = (-700, 1400, -500, 1400)
    tiles = [(ext[0], x0, ext[2], ext[3]), (x1, ext[1], ext[2], ext[3]), (x0, x1, ext[2], y0), (x0, x1, y1, ext[3])]
    uv_layer = bm.loops.layers.uv.verify()
    for ax0, ax1, ay0, ay1 in tiles:
        vs = [bm.verts.new((ax0, ay0, -0.06)), bm.verts.new((ax1, ay0, -0.06)),
              bm.verts.new((ax1, ay1, -0.06)), bm.verts.new((ax0, ay1, -0.06))]
        f = bm.faces.new(vs)
        for loop in f.loops:
            loop[uv_layer].uv = (loop.vert.co.x / 20.0, loop.vert.co.y / 20.0)
    ground = mesh_object("GROUND_Main", bm, ["Ground"])
    bm = bmesh.new()
    # Sandy banks sloping into the water.
    for (ax0, ay0, ax1, ay1) in ((x0, y0, x1, y0), (x1, y0, x1, y1), (x1, y1, x0, y1), (x0, y1, x0, y0)):
        inward = Vector((ay1 - ay0, -(ax1 - ax0), 0)).normalized() * -12
        a, b = Vector((ax0, ay0, -0.06)), Vector((ax1, ay1, -0.06))
        vs = [bm.verts.new(a), bm.verts.new(b), bm.verts.new(b + inward - Vector((0, 0, 1.6))),
              bm.verts.new(a + inward - Vector((0, 0, 1.6)))]
        bm.faces.new(vs)
    banks = mesh_object("GROUND_LagoonBanks", bm, ["Sand"])
    bm = bmesh.new()
    vs = [bm.verts.new((x0 - 10, y0 - 10, -1.2)), bm.verts.new((x1 + 10, y0 - 10, -1.2)),
          bm.verts.new((x1 + 10, y1 + 10, -1.2)), bm.verts.new((x0 - 10, y1 + 10, -1.2))]
    bm.faces.new(vs)
    water = mesh_object("WATER_Lagoon", bm, ["Water"])
    return ground, banks, water


def build_cross_road():
    """The city road under the flyover (not part of the race), with markings and kerbs."""
    bm = bmesh.new()
    x = CROSS_ROAD_X
    uv_layer = bm.loops.layers.uv.verify()
    vs = [bm.verts.new((x - 7, 620, -0.02)), bm.verts.new((x + 7, 620, -0.02)),
          bm.verts.new((x + 7, 1150, -0.02)), bm.verts.new((x - 7, 1150, -0.02))]
    f = bm.faces.new(vs)
    for loop, uv in zip(f.loops, ((0, 0), (1, 0), (1, 53), (0, 53))):
        loop[uv_layer].uv = uv
    return mesh_object("ROAD_CrossRoad", bm, ["Road"])


def city_lots(points, fr):
    """Rectangular building plots lining the whole circuit: dense mid-rise blocks and glass towers on
    the city straight, shops, flats and estates elsewhere. Same format as the OpenStreetMap footprints."""
    rng = random.Random(1960)
    track = [(p.x, p.y) for p in points[::2]]
    lots, taken = [], []

    def add(cx, cy, along, w, d, h):
        across = Vector((-along.y, along.x, 0))
        half_w, half_d = along * (w / 2), across * (d / 2)
        c = Vector((cx, cy, 0))
        edge = [c + half_w * u + half_d * v for u in (-1, 0, 1) for v in (-1, 0, 1)]
        for q in edge:
            if min(math.dist((q.x, q.y), t) for t in track) < 27.0:
                return False                                   # barrier, walkway and verge stay free
            x0, x1, y0, y1 = LAGOON
            if x0 - 8 < q.x < x1 + 8 and y0 - 8 < q.y < y1 + 8:
                return False
            if abs(q.x - CROSS_ROAD_X) < 14 and q.y > 600:
                return False
        r = math.hypot(w, d) / 2
        if any(math.dist((cx, cy), (x, y)) < (r + r2) * 0.8 for x, y, r2 in taken):
            return False
        taken.append((cx, cy, r))
        corners = (c - half_w - half_d, c + half_w - half_d, c + half_w + half_d, c - half_w + half_d)
        lots.append({"id": len(lots) + 1, "poly": [[round(q.x, 2), round(q.y, 2)] for q in corners], "h": round(h, 1)})
        return True

    for row, (near, far) in enumerate(((29, 34), (62, 76), (108, 130))):
        step = 8 + row * 2
        for i in range(0, len(points), step):
            p, (t, l) = points[i], fr[i]
            for side in (1, -1):
                city = p.y > 700
                w, d = rng.uniform(15, 25), rng.uniform(13, 22)
                if city:
                    h = rng.uniform(45, 130) if row and rng.random() < 0.45 else rng.uniform(12, 29)
                else:
                    h = rng.uniform(18, 28) if rng.random() < 0.15 else rng.uniform(4, 14)
                q = p + l * side * (rng.uniform(near, far) + d / 2)
                add(q.x, q.y, t, w, d, h)
    for _ in range(26):                                        # Marina-style skyline behind the city
        add(rng.uniform(-150, 650), rng.uniform(980, 1180), Vector((1, 0, 0)), rng.uniform(20, 32), rng.uniform(20, 32),
            rng.uniform(60, 150))
    return lots


def build_start_gantry(points, fr):
    p, (t, l) = points[0], fr[0]
    hw = ROAD_WIDTH / 2 + SHOULDER + 1.0
    bm = bmesh.new()
    for side in (1, -1):
        add_box(bm, p + l * side * hw + Vector((0, 0, 4.0)), (0.8, 0.8, 8.0), yaw=math.atan2(t.y, t.x), mat=0)
    add_box(bm, p + Vector((0, 0, 7.6)), (2 * hw + 0.8, 1.0, 1.6), yaw=math.atan2(l.y, l.x), mat=1)   # banner spans the road
    gantry = mesh_object("DECOR_StartGantry", bm, ["Metal", "Paint_Black"])
    # Lettering on both faces of the banner, and a chequered line across the road.
    for face, label in ((-1, "SOMMYARTGT"), (1, "START / FINISH")):
        text = text_mesh("DECOR_GantryText_" + ("Front" if face < 0 else "Back"), label, 1.0, "Paint_White")
        text.rotation_euler = (math.pi / 2, 0, math.atan2(t.y, t.x) + (-math.pi / 2 if face < 0 else math.pi / 2))
        text.location = p + t * face * 0.62 + Vector((0, 0, 7.25))
    bm = bmesh.new()
    squares = 16
    for k in range(squares):
        for row in range(2):
            a = p + l * (ROAD_WIDTH / 2 - k * ROAD_WIDTH / squares) + t * (row * 1.0) + Vector((0, 0, 0.015))
            vs = [bm.verts.new(a), bm.verts.new(a - l * ROAD_WIDTH / squares),
                  bm.verts.new(a - l * ROAD_WIDTH / squares + t * 1.0), bm.verts.new(a + t * 1.0)]
            f = bm.faces.new(vs)
            f.material_index = (k + row) % 2
    mesh_object("DECOR_StartLine", bm, ["Paint_White", "Paint_Black"])
    return gantry


def text_mesh(name, body, size, mat, parent=None):
    curve = bpy.data.curves.new(name, "FONT")
    curve.body = body
    curve.size = size
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve.extrude = 0.02
    obj = bpy.data.objects.new(name, curve)
    bpy.context.scene.collection.objects.link(obj)
    curve.materials.append(MATS[mat])
    # Convert to a mesh so it exports to glTF.
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.active_object
    obj.name = name
    if parent is not None:
        obj.parent = parent
    return obj


# ---------------------------------------------------------------------------------------------
# Props kit (separate GLB; Unity places copies from the JSON)
# ---------------------------------------------------------------------------------------------
def build_props():
    props = []
    # Street light: tapered pole on a footing, two curved arms and slim LED heads.
    bm = bmesh.new()
    add_cylinder(bm, (0, 0, 0.25), 0.26, 0.5, 12, mat=0, radius2=0.22)
    add_cylinder(bm, (0, 0, 4.9), 0.115, 9.0, 12, mat=0, radius2=0.065)
    for s in (1, -1):
        bend = [Vector((0, 0, 9.2)), Vector((0, s * 0.25, 9.65)), Vector((0, s * 0.9, 9.85)), Vector((0, s * 1.5, 9.88))]
        for a, b in zip(bend, bend[1:]):
            add_cylinder(bm, tuple((a + b) / 2), 0.05, (b - a).length + 0.03, 8, mat=0, direction=(b - a).normalized())
        add_box(bm, (0, s * 1.85, 9.87), (0.26, 0.85, 0.09), mat=0)
        add_box(bm, (0, s * 1.90, 9.815), (0.20, 0.62, 0.03), mat=1)
    props.append(prop_object("StreetLight", bm, ["Metal", "Lamp"]))

    # Coconut palm: ringed, gently curved trunk and a full crown of arching, feathered fronds.
    rng = random.Random(7)
    bm = bmesh.new()
    rings = []
    for k in range(17):
        z = k * 0.52
        r = (0.25 - k * 0.0085 + (0.10 if k == 0 else 0.0)) * (1.06 if k % 2 else 0.97)
        rings.append([Vector((0.0055 * k * k + r * math.cos(a), r * math.sin(a), z))
                      for a in (j * 2 * math.pi / 9 for j in range(10))])
    strip(bm, rings, closed_loop=False, mat=0, uv=lambda ri, cj: (cj / 9.0 * 2.0, ri * 0.35))
    top = Vector((0.0055 * 256, 0, 8.3))
    for k in range(6):                                          # coconuts under the crown
        a = k * 2 * math.pi / 6
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.15,
                                   matrix=Matrix.Translation(top + Vector((0.26 * math.cos(a), 0.26 * math.sin(a), -0.18))))
    for layer, (count, rise, length) in enumerate(((7, 1.25, 3.1), (9, 0.70, 3.9), (8, 0.10, 3.9))):
        for k in range(count):
            a = (k + 0.37 * layer) * 2 * math.pi / count + rng.uniform(-0.12, 0.12)
            frond(bm, top, a, rise + rng.uniform(-0.12, 0.12), length * rng.uniform(0.92, 1.08), 1)
    for f in bm.faces:
        f.smooth = True
    palm = prop_object("PalmTree", bm, ["Bark", "PalmFrond"])
    leaf_normals(palm, 1, top - Vector((0, 0, 1.5)))
    props.append(palm)

    # Shade tree (almond / neem, as along Lagos avenues): forked trunk and a canopy of leafy sprays.
    bm = bmesh.new()
    add_cylinder(bm, (0, 0, 1.6), 0.27, 3.2, 10, mat=0, radius2=0.19)
    for ang in (0.4, 1.9, 3.2, 4.8):
        d = Vector((math.cos(ang), math.sin(ang), 0))
        base = Vector((0, 0, 2.9))
        tip = base + d * 1.5 + Vector((0, 0, 2.1))
        add_cylinder(bm, tuple((base + tip) / 2), 0.12, (tip - base).length, 7, mat=0, radius2=0.05,
                     direction=(tip - base).normalized())
    centre = Vector((0, 0, 5.6))
    leaf_cloud(bm, rng, centre, (3.1, 3.1, 2.0), 64, 2.3, 1)
    tree = prop_object("ShadeTree", bm, ["Bark", "Foliage"])
    leaf_normals(tree, 1, centre - Vector((0, 0, 1.0)))
    props.append(tree)

    # Low shrub for verges and medians.
    bm = bmesh.new()
    leaf_cloud(bm, rng, Vector((0, 0, 0.55)), (0.95, 0.8, 0.5), 16, 1.15, 0)
    bush = prop_object("Bush", bm, ["Foliage"])
    leaf_normals(bush, 0, Vector((0, 0, -0.2)))
    props.append(bush)

    # Billboard: two legs and a 12 x 5 m panel facing -Y (Unity: +Z).
    bm = bmesh.new()
    for s in (1, -1):
        add_box(bm, (s * 3.5, 0.4, 4.5), (0.5, 0.5, 9.0), mat=0)
    add_box(bm, (0, 0.2, 11.0), (12.4, 0.4, 5.4), mat=0)
    v = [bm.verts.new(c) for c in ((-6, -0.02, 8.5), (6, -0.02, 8.5), (6, -0.02, 13.5), (-6, -0.02, 13.5))]
    f = bm.faces.new(v)
    f.material_index = 1
    uv = bm.loops.layers.uv.verify()
    for loop, c in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        loop[uv].uv = c
    props.append(prop_object("Billboard", bm, ["Metal", "BillboardPanel"]))

    # Overhead direction sign gantry: green panels with white text, Nigerian style.
    bm = bmesh.new()
    span = ROAD_WIDTH + 2 * SHOULDER + 2
    for s in (1, -1):
        add_box(bm, (s * span / 2, 0, 3.6), (0.5, 0.5, 7.2), mat=0)
    add_box(bm, (0, 0, 7.0), (span, 0.4, 0.4), mat=0)
    add_box(bm, (-4.5, -0.25, 7.6), (7.0, 0.12, 2.4), mat=1)
    add_box(bm, (4.5, -0.25, 7.6), (7.0, 0.12, 2.4), mat=1)
    gantry = prop_object("SignGantry", bm, ["Metal", "Paint_Green"])
    for x, label in ((-4.5, "LAGOS ISLAND\nIKOYI"), (4.5, "LEKKI\nVICTORIA ISLAND")):
        t = text_mesh(f"SignText_{'L' if x < 0 else 'R'}", label, 0.62, "Paint_White", parent=gantry)
        t.rotation_euler = (math.pi / 2, 0, 0)          # reads from the front (-Y), the side drivers see
        t.location = (x, -0.42, 7.6)
    props.append(gantry)

    # Danfo-style minibus: yellow with black bands (a generic Lagos bus shape, no brand).
    bm = bmesh.new()
    side = [(-2.45, 0.42), (-2.50, 0.85), (-2.36, 1.12), (-1.78, 1.98), (-1.45, 2.14), (2.28, 2.16), (2.46, 2.02), (2.50, 0.42)]
    xs = (-1.0, -0.96, 0.96, 1.0)
    rows = []
    for x in xs:                                                # side profile swept across, edges tucked in
        k = 0.97 if abs(x) == 1.0 else 1.0
        rows.append([Vector((x, y * k, 1.28 + (z - 1.28) * k)) for y, z in side])
    vs = [[bm.verts.new(q) for q in r] for r in rows]
    m = len(side)
    for a, b in zip(vs, vs[1:]):
        for j in range(m):
            bm.faces.new((a[j], b[j], b[(j + 1) % m], a[(j + 1) % m]))
    bm.faces.new(vs[0])
    bm.faces.new(list(reversed(vs[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for s in (1, -1):
        add_box(bm, (s * 0.985, 0.15, 1.10), (0.06, 4.55, 0.10), mat=1)            # black bands
        add_box(bm, (s * 0.985, 0.15, 0.80), (0.06, 4.55, 0.05), mat=1)
        for y0, y1 in ((-1.45, -0.75), (-0.65, 0.35), (0.45, 1.35), (1.45, 2.15)):
            add_box(bm, (s * 0.985, (y0 + y1) / 2, 1.62), (0.05, y1 - y0, 0.56), mat=2)
        add_box(bm, (s * 0.72, -2.49, 0.86), (0.26, 0.05, 0.20), mat=4)             # headlights
        add_box(bm, (s * 0.84, 2.46, 0.98), (0.16, 0.05, 0.34), mat=5)              # tail lights
        add_box(bm, (s * 1.12, -1.72, 1.42), (0.20, 0.08, 0.24), mat=1)             # mirrors
        for wy in (-1.6, 1.6):
            add_cylinder(bm, (s * 0.90, wy, 0.35), 0.35, 0.24, 16, mat=3, axis="X")
            add_cylinder(bm, (s * 1.015, wy, 0.35), 0.18, 0.03, 12, mat=4, axis="X")
    add_box(bm, (0, 2.44, 1.66), (1.6, 0.05, 0.5), mat=2)
    screen = add_box(bm, (0, 0, 0), (1.72, 0.04, 0.78), mat=2)
    tilt = Matrix.Translation((0, -2.085, 1.56)) @ Matrix.Rotation(math.atan2(0.58, 0.86) * -1, 4, "X")
    bmesh.ops.transform(bm, matrix=tilt, verts=screen)
    for s in (-2.52, 2.50):
        add_box(bm, (0, s, 0.46), (1.96, 0.12, 0.18), mat=1)                        # bumpers
    props.append(prop_object("Danfo", bm, ["Paint_Yellow", "Paint_Black", "Glass", "Tyre", "Metal", "Paint_Red"]))

    # Roadside seller: painted kiosk with a serving hatch, goods on the counter and a big parasol.
    bm = bmesh.new()
    add_box(bm, (0, 0, 1.15), (2.2, 1.6, 2.3), mat=0)
    add_box(bm, (0, -0.1, 2.36), (2.6, 2.2, 0.08), mat=2)
    add_box(bm, (0, -0.79, 1.55), (1.7, 0.06, 0.9), mat=1)
    add_box(bm, (0, -1.0, 1.05), (2.0, 0.45, 0.06), mat=2)
    for k in range(7):
        add_box(bm, (-0.8 + k * 0.27, -1.0, 1.19), (0.16, 0.16, 0.22), mat=(3, 4, 5)[k % 3])
    add_cylinder(bm, (2.1, -0.9, 1.15), 0.025, 2.3, 6, mat=2)
    res = bmesh.ops.create_cone(bm, cap_ends=False, segments=8, radius1=1.35, radius2=0.04, depth=0.5,
                                matrix=Matrix.Translation((2.1, -0.9, 2.45)))
    for k, f in enumerate(sorted({f for v in res["verts"] for f in v.link_faces}, key=lambda f: math.atan2(
            f.calc_center_median().y + 0.9, f.calc_center_median().x - 2.1))):
        f.material_index = 3 if k % 2 else 5
    add_box(bm, (2.1, -0.9, 0.38), (1.1, 0.7, 0.76), mat=1)
    for k in range(6):
        add_box(bm, (1.72 + (k % 3) * 0.36, -1.08 + (k // 3) * 0.34, 0.84), (0.28, 0.26, 0.16), mat=(4, 3, 5)[k % 3])
    props.append(prop_object("Kiosk", bm, ["Paint_Green", "Bark", "Metal", "Paint_Yellow", "Paint_Red", "Paint_White"]))

    # Power pole: two crossarms with insulators and a transformer drum.
    bm = bmesh.new()
    add_cylinder(bm, (0, 0, 4.6), 0.15, 9.2, 8, mat=0, radius2=0.10)
    for z, w in ((8.8, 2.2), (8.0, 1.7)):
        add_box(bm, (0, 0, z), (w, 0.12, 0.14), mat=0)
        for k in (-0.45, -0.18, 0.18, 0.45):
            add_cylinder(bm, (w * k, 0, z + 0.17), 0.05, 0.2, 6, mat=1)
    add_cylinder(bm, (0.42, 0, 6.7), 0.28, 0.9, 10, mat=2)
    props.append(prop_object("PowerPole", bm, ["Bark", "Paint_White", "Metal"]))

    # Traffic cone.
    bm = bmesh.new()
    add_cylinder(bm, (0, 0, 0.36), 0.16, 0.72, 12, mat=0, radius2=0.03)
    add_box(bm, (0, 0, 0.02), (0.42, 0.42, 0.04), mat=1)
    props.append(prop_object("Cone", bm, ["Paint_Red", "Paint_Black"]))
    return props


def frond(bm, root, angle, rise, length, mat):
    """One palm leaf: a folded ribbon that climbs, then droops. UV v runs from stem to tip."""
    d = Vector((math.cos(angle), math.sin(angle), 0))
    across = Vector((-d.y, d.x, 0))
    rows = []
    for i in range(7):
        s = i / 6
        c = root + d * (length * (s - 0.12 * s * s)) + Vector((0, 0, rise * 1.5 * s - (1.5 + rise) * s * s * 1.25))
        w = 0.62 * (0.55 + 0.45 * math.sin(math.pi * min(1.0, s * 0.9 + 0.12)))
        drop = Vector((0, 0, w * 0.45))
        rows.append([c - across * w - drop, c, c + across * w - drop])
    strip(bm, rows, False, mat=mat, uv=lambda ri, cj: (cj / 2.0, 0.01 + 0.98 * ri / 6.0))


def leaf_cloud(bm, rng, centre, radii, count, size, mat):
    """Leafy sprays spread evenly over an ellipsoid, each a tilted square that Unity cuts to leaf shapes."""
    uv = bm.loops.layers.uv.verify()
    for k in range(count):
        z = 1 - 2 * (k + 0.5) / count
        a = k * 2.399963
        r = math.sqrt(1 - z * z)
        out = Vector((r * math.cos(a), r * math.sin(a), z))
        depth = rng.uniform(0.55, 1.0)
        c = centre + Vector((out.x * radii[0], out.y * radii[1], out.z * radii[2])) * depth
        n = (out + Vector((rng.uniform(-0.7, 0.7), rng.uniform(-0.7, 0.7), rng.uniform(-0.3, 0.8)))).normalized()
        u = n.cross(Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))).normalized()
        v = n.cross(u)
        spin, h = rng.uniform(0, 2 * math.pi), size * rng.uniform(0.8, 1.15) / 2
        u, v = u * math.cos(spin) + v * math.sin(spin), v * math.cos(spin) - u * math.sin(spin)
        f = bm.faces.new([bm.verts.new(c + u * h * su + v * h * sv) for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        f.material_index = mat
        f.smooth = True
        for loop, t in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
            loop[uv].uv = t


def leaf_normals(obj, mat, centre):
    """Lights a crown as one soft round shape: leaf normals point away from its centre."""
    me = obj.data
    normals = [None] * len(me.loops)
    for poly in me.polygons:
        for li in poly.loop_indices:
            if poly.material_index == mat:
                normals[li] = (me.vertices[me.loops[li].vertex_index].co - centre).normalized()
            else:
                normals[li] = Vector(me.corner_normals[li].vector)
    me.normals_split_custom_set(normals)


def prop_object(name, bm, mats):
    obj = mesh_object(name, bm, mats)
    obj.location = (0, 0, 0)
    return obj


def prop_placements(points, fr):
    """Street lights, palms, billboards, gantries along the track, in Unity coordinates."""
    out = []
    n = len(points)
    hw = ROAD_WIDTH / 2 + SHOULDER + 1.6
    rng = random.Random(7)

    def place(kind, pos, yaw_deg):
        out.append({"type": kind, "position": to_unity(pos), "yaw": round(yaw_deg, 2)})

    for i in range(0, n, 14):            # lights every ~42 m on alternating sides
        p, (t, l) = points[i], fr[i]
        side = 1 if (i // 14) % 2 == 0 else -1
        yaw = unity_yaw(l * side * -1)
        place("StreetLight", p + l * side * hw, yaw)
    import build_osm_track as osm
    for i in range(4, n, 6):             # trees and shrubs on the verge, both sides
        p, (t, l) = points[i], fr[i]
        if p.z > 0.3:
            continue
        for side in (1, -1):
            spot = p + l * side * (osm.PAVE_OUT + rng.uniform(1.5, 4.0))
            spot.z = 0.0
            if in_lagoon(spot) or (abs(spot.x - CROSS_ROAD_X) < 12 and spot.y > 600):
                continue
            place("ShadeTree" if ((i // 6) + (side > 0)) % 3 == 0 else "PalmTree", spot, rng.uniform(0, 360))
            bush = p + t * 12.0 + l * side * (osm.PAVE_OUT + rng.uniform(0.8, 2.5))
            bush.z = 0.0
            if not in_lagoon(bush) and rng.random() < 0.7:
                place("Bush", bush, rng.uniform(0, 360))
    place_street_life(points, fr, place, osm.PAVE_OUT, rng,
                      lambda q: in_lagoon(q) or (abs(q.x - CROSS_ROAD_X) < 14 and q.y > 600))
    for i in (60, 150, 300, 420, 520, 610, 700, 820):
        if i >= n:
            continue
        p, (t, l) = points[i], fr[i]
        side = -1 if i % 2 else 1
        place("Billboard", p + l * side * (hw + 9) - Vector((0, 0, max(0.0, p.z))), unity_yaw(-t))
    for i in (110, 480, 760):
        if i >= n:
            continue
        p, (t, l) = points[i], fr[i]
        place("SignGantry", p, unity_yaw(-t))
    # Static traffic queues on the cross road under the flyover.
    for k in range(14):
        y = 650 + k * 34 + rng.uniform(-6, 6)
        lane = -3.5 if k % 2 else 3.5
        place("Danfo", Vector((CROSS_ROAD_X + lane, y, 0)), 0 if lane > 0 else 180)
    return out


def place_street_life(points, fr, place, pave_out, rng, blocked):
    """Kiosks, parked danfos and power poles behind the walkway: a few per stretch, never crowded."""
    n = len(points)
    for i in range(10, n, 13):
        p, (t, l) = points[i], fr[i]
        if p.z > 0.3:
            continue
        pole = p + l * (pave_out + 6.5)
        if not blocked(pole):
            place("PowerPole", Vector((pole.x, pole.y, 0)), unity_yaw(t))
    for k, i in enumerate(range(22, n, 37)):
        p, (t, l) = points[i], fr[i]
        side = 1 if k % 2 else -1
        spot = p + l * side * (pave_out + 1.4)
        if p.z > 0.3 or blocked(spot):
            continue
        if k % 3 == 2:
            q = p + l * side * (pave_out + 5.6)
            place("Danfo", Vector((q.x, q.y, 0)), unity_yaw(t * -side) + rng.uniform(-4, 4))
        else:
            place("Kiosk", Vector((spot.x, spot.y, 0)), unity_yaw(l * -side))


def unity_yaw(direction):
    """Unity yaw (degrees about +Y) that makes a prop's +Z face along a Blender direction."""
    u = to_unity((direction.x, direction.y, 0))
    return math.degrees(math.atan2(u[0], u[2]))


def grid_slots(points, fr, count=8):
    """Two-wide staggered grid behind the start line, Unity coordinates and facing."""
    n = len(points)
    slots = []
    for k in range(count):
        i = (n - 3 - k * 3) % n
        p, (t, l) = points[i], fr[i]
        side = 1 if k % 2 == 0 else -1
        pos = p + l * side * 3.2 + Vector((0, 0, 0.3))
        slots.append({"position": to_unity(pos), "yaw": round(unity_yaw(t), 2)})
    return slots


# ---------------------------------------------------------------------------------------------
def export_glb(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
        for c in o.children_recursive:
            c.select_set(True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True,
                              export_apply=True, export_animations=False)


def render_preview(path):
    scene = bpy.context.scene
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 24
    cam_data.clip_end = 5000
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (900, -350, 420)
    cam.rotation_euler = (Vector((250, 450, 0)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 4
    sun.rotation_euler = (math.radians(45), 0, math.radians(30))
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.55, 0.65, 0.8, 1)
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
    out = os.path.abspath(args[0])
    blend_dir = os.path.abspath(args[1]) if len(args) > 1 else None
    os.makedirs(out, exist_ok=True)

    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    make_materials()
    import build_osm_track as osm
    osm.city_materials()

    points = centre_line()
    fr = frames(points)
    length = len(points) * SAMPLE_STEP

    track_objects = build_road(points, fr)
    track_objects.append(build_kerbs(points, fr))
    track_objects.append(build_bridge(points, fr))
    track_objects.extend(build_ground())
    track_objects.append(build_cross_road())
    # City blocks, walkways and grass verges use the same builders as the Victoria Island circuit.
    x0, x1, y0, y1 = LAGOON
    osm.WATER[:] = [[(x0, y0), (x1, y0), (x1, y1), (x0, y1)]]
    track_objects.extend(osm.build_buildings({"buildings": city_lots(points, fr)}, points))
    track_objects.extend(osm.build_pavements(points, fr))
    track_objects.extend(osm.build_pavements(points, fr, osm.PAVE_OUT, osm.VERGE_OUT, 0.08, 6.0, "VERGE", "Ground"))
    gantry = build_start_gantry(points, fr)
    track_objects.append(gantry)
    track_objects.extend(o for o in bpy.context.scene.objects if o.name.startswith("DECOR_") and o not in track_objects)

    if render:
        render_preview(render)
    export_glb(os.path.join(out, TRACK_NAME + ".glb"), track_objects)

    data = {
        "name": "Lagos Grand Expressway",
        "id": TRACK_NAME,
        "lengthMetres": round(length, 1),
        "roadWidth": ROAD_WIDTH,
        "drivableHalfWidth": ROAD_WIDTH / 2 + SHOULDER,
        "sampleStep": SAMPLE_STEP,
        "closed": True,
        "centre": [c for p in points for c in to_unity(p)],
        "grid": grid_slots(points, fr),
        "props": prop_placements(points, fr),
    }
    with open(os.path.join(out, TRACK_NAME + ".json"), "w") as fh:
        json.dump(data, fh, separators=(",", ":"))

    # Props kit in its own file.
    for o in list(bpy.context.scene.objects):
        o.hide_set(True)
    props = build_props()
    for i, p in enumerate(props):
        p.location = (i * 20.0, 0, 0)   # spread out in the .blend; Unity uses each object's mesh only
    export_glb(os.path.join(out, "Props.glb"), props)
    for p in props:
        p.location = (0, 0, 0)

    if blend_dir:
        os.makedirs(blend_dir, exist_ok=True)
        for o in bpy.context.scene.objects:
            o.hide_set(False)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(blend_dir, TRACK_NAME + ".blend"))
    print(f"BUILD_TRACK_OK samples={len(points)} length={length:.0f}m props={len(data['props'])}")


if __name__ == "__main__":
    # Run as the imported module, so build_osm_track shares the same materials.
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import build_track
    build_track.main()
