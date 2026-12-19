"""Builds an original SommyartGT car in Blender from a parameter preset and exports it.

All cars are original fictional designs (no manufacturer shapes, badges or names).
The body is lofted from cross-sections, smoothed, and has the wheel arches cut out.
Layout follows Documentation/ASSET_PIPELINE.md:
  * 1 Blender unit = 1 m, the car faces -Y, its left side is +X, ground at z = 0.
  * Separate objects: Body, Body_LOD1, Cabin (glass + roof), Trim, Lights_Front, Lights_Rear,
    Interior, SteeringWheel, Mirrors, Spoiler_Lip, Spoiler_Wing, COL_Body.
  * Wheels: empty Wheel_FL/FR/RL/RR at the hub centre with children Tyre_xx, Rim_xx_0/1/2
    (three rim styles; Unity shows one) and Caliper_xx (does not spin).
  * Material slots: Paint, Glass, Trim, Chrome, LightFront, LightRear, Interior, Tyre, Rim, Caliper.

Run headless:
    blender -b --factory-startup --python Tools/Blender/build_car.py -- <preset> <glb out folder> [<blend out folder>] [--render <png>]
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

# ---------------------------------------------------------------------------------------------
# Presets. Keyframes are (u, value) with u = 0 at the nose and 1 at the tail.
# ---------------------------------------------------------------------------------------------
PRESETS = {
    # Front-engine grand tourer: long bonnet, fastback cabin set back.
    "SGT_Vanguard": dict(
        length=4.55, wheel_r=0.34, wheel_w_f=0.26, wheel_w_r=0.29, front_axle_u=0.20, rear_axle_u=0.785,
        half_width=[(0, 0.70), (0.04, 0.86), (0.12, 0.95), (0.22, 0.975), (0.35, 0.95), (0.55, 0.94),
                    (0.75, 0.985), (0.90, 0.97), (0.98, 0.90), (1, 0.80)],
        bottom=[(0, 0.30), (0.05, 0.22), (0.15, 0.18), (0.85, 0.18), (0.97, 0.24), (1, 0.32)],
        top=[(0, 0.50), (0.05, 0.60), (0.15, 0.70), (0.30, 0.76), (0.40, 0.84), (0.55, 0.88),
             (0.75, 0.93), (0.90, 0.92), (0.98, 0.88), (1, 0.80)],
        cabin_start=0.40, cabin_end=0.93,
        cabin_h=[(0.40, 0.02), (0.47, 0.20), (0.55, 0.34), (0.62, 0.37), (0.72, 0.35), (0.82, 0.22), (0.93, 0.02)],
        cabin_w=0.80, roof_ratio=0.72, paint=(0.62, 0.03, 0.04),
    ),
    # Mid-engine supercar: cab-forward, very low and wide.
    "SGT_Harmattan": dict(
        length=4.52, wheel_r=0.34, wheel_w_f=0.25, wheel_w_r=0.32, front_axle_u=0.21, rear_axle_u=0.79,
        half_width=[(0, 0.74), (0.05, 0.90), (0.18, 0.98), (0.40, 0.95), (0.62, 0.99), (0.78, 1.01),
                    (0.92, 0.99), (1, 0.86)],
        bottom=[(0, 0.24), (0.05, 0.17), (0.90, 0.17), (1, 0.28)],
        top=[(0, 0.42), (0.08, 0.54), (0.18, 0.64), (0.30, 0.72), (0.60, 0.86), (0.80, 0.90), (0.95, 0.88), (1, 0.80)],
        cabin_start=0.27, cabin_end=0.78,
        cabin_h=[(0.27, 0.02), (0.36, 0.22), (0.44, 0.36), (0.52, 0.38), (0.62, 0.30), (0.70, 0.16), (0.78, 0.02)],
        cabin_w=0.78, roof_ratio=0.66, paint=(0.85, 0.55, 0.05),
    ),
    # Sports coupe with a practical, upright cabin.
    "SGT_EkoR": dict(
        length=4.70, wheel_r=0.335, wheel_w_f=0.25, wheel_w_r=0.27, front_axle_u=0.19, rear_axle_u=0.775,
        half_width=[(0, 0.74), (0.04, 0.88), (0.15, 0.94), (0.50, 0.93), (0.78, 0.96), (0.95, 0.92), (1, 0.84)],
        bottom=[(0, 0.30), (0.05, 0.22), (0.15, 0.19), (0.88, 0.19), (1, 0.34)],
        top=[(0, 0.56), (0.06, 0.66), (0.18, 0.76), (0.32, 0.80), (0.40, 0.88), (0.80, 0.94), (0.95, 0.94), (1, 0.86)],
        cabin_start=0.37, cabin_end=0.90,
        cabin_h=[(0.37, 0.02), (0.45, 0.26), (0.52, 0.42), (0.70, 0.44), (0.80, 0.36), (0.86, 0.22), (0.90, 0.02)],
        cabin_w=0.82, roof_ratio=0.78, paint=(0.08, 0.30, 0.62),
    ),
    # Rear-engine sports car: short nose, rounded tail.
    "SGT_Zuma": dict(
        length=4.45, wheel_r=0.335, wheel_w_f=0.25, wheel_w_r=0.30, front_axle_u=0.185, rear_axle_u=0.73,
        half_width=[(0, 0.72), (0.05, 0.87), (0.16, 0.93), (0.45, 0.90), (0.72, 0.97), (0.88, 0.95), (1, 0.82)],
        bottom=[(0, 0.28), (0.05, 0.20), (0.12, 0.18), (0.88, 0.18), (1, 0.30)],
        top=[(0, 0.48), (0.06, 0.60), (0.18, 0.70), (0.30, 0.76), (0.55, 0.86), (0.80, 0.86), (0.95, 0.80), (1, 0.70)],
        cabin_start=0.30, cabin_end=0.90,
        cabin_h=[(0.30, 0.02), (0.38, 0.22), (0.47, 0.40), (0.58, 0.42), (0.70, 0.34), (0.82, 0.18), (0.90, 0.02)],
        cabin_w=0.78, roof_ratio=0.74, paint=(0.80, 0.80, 0.82),
    ),
    # Track-focused coupe: aggressive wedge, the green and white brand colours.
    "SGT_Naija": dict(
        length=4.68, wheel_r=0.345, wheel_w_f=0.27, wheel_w_r=0.31, front_axle_u=0.19, rear_axle_u=0.79,
        half_width=[(0, 0.76), (0.04, 0.90), (0.14, 0.99), (0.24, 1.0), (0.45, 0.95), (0.70, 1.0), (0.88, 1.0), (1, 0.88)],
        bottom=[(0, 0.26), (0.05, 0.18), (0.88, 0.18), (1, 0.30)],
        top=[(0, 0.48), (0.06, 0.58), (0.16, 0.68), (0.30, 0.74), (0.42, 0.84), (0.70, 0.90), (0.95, 0.92), (1, 0.86)],
        cabin_start=0.38, cabin_end=0.92,
        cabin_h=[(0.38, 0.02), (0.45, 0.20), (0.53, 0.33), (0.62, 0.35), (0.74, 0.30), (0.84, 0.16), (0.92, 0.02)],
        cabin_w=0.80, roof_ratio=0.70, paint=(0.0, 0.45, 0.18),
    ),
}

RINGS_PTS = 44          # points around each body cross-section
STATIONS = 52           # cross-sections along the length
ARCH_GAP = 0.042        # clearance between tyre and wheel arch
SECTION_EXP = 4.0       # superellipse exponent: higher is boxier


def lerp_keys(keys, u):
    if u <= keys[0][0]:
        return keys[0][1]
    for (u0, v0), (u1, v1) in zip(keys, keys[1:]):
        if u <= u1:
            t = (u - u0) / (u1 - u0) if u1 > u0 else 0.0
            t = t * t * (3 - 2 * t)  # smoothstep between keys for soft surfaces
            return v0 + (v1 - v0) * t
    return keys[-1][1]


def spow(value, exponent):
    return math.copysign(abs(value) ** exponent, value)


# ---------------------------------------------------------------------------------------------
# Scene helpers
# ---------------------------------------------------------------------------------------------
def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for collection in (bpy.data.meshes, bpy.data.materials, bpy.data.curves, bpy.data.cameras, bpy.data.lights):
        for block in list(collection):
            collection.remove(block)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


MATERIALS = {}


def material(name, color, metallic=0.0, roughness=0.5, emission=None, alpha=1.0):
    if name in MATERIALS:
        return MATERIALS[name]
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 3.0
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        mat.surface_render_method = "BLENDED"
    MATERIALS[name] = mat
    return mat


def make_materials(preset):
    material("Paint", preset["paint"], metallic=0.6, roughness=0.25)
    material("Glass", (0.02, 0.03, 0.04), metallic=0.0, roughness=0.05, alpha=0.45)
    material("Trim", (0.015, 0.015, 0.017), metallic=0.2, roughness=0.45)
    material("Chrome", (0.85, 0.85, 0.87), metallic=1.0, roughness=0.12)
    material("LightFront", (0.9, 0.92, 0.95), roughness=0.1, emission=(1.0, 0.97, 0.9))
    material("LightRear", (0.6, 0.02, 0.02), roughness=0.2, emission=(1.0, 0.05, 0.03))
    material("Interior", (0.05, 0.05, 0.055), roughness=0.8)
    material("Tyre", (0.03, 0.03, 0.03), roughness=0.9)
    material("Rim", (0.70, 0.71, 0.73), metallic=1.0, roughness=0.3)
    material("Caliper", (0.75, 0.55, 0.08), metallic=0.3, roughness=0.4)


def new_object(name, bm, mats, parent=None):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    for m in mats:
        mesh.materials.append(MATERIALS[m])
    if parent is not None:
        obj.parent = parent
    return obj


def select_only(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def apply_modifiers(obj):
    select_only(obj)
    for mod in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)


def smooth(obj, angle=40.0):
    select_only(obj)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))


def box(bm, center, size, rot_x=0.0, mat_index=0):
    """Adds an axis-aligned box (optionally pitched about X) to a bmesh."""
    result = bmesh.ops.create_cube(bm, size=1.0)
    verts = result["verts"]
    m = Matrix.Translation(Vector(center)) @ Matrix.Rotation(rot_x, 4, "X") @ Matrix.Diagonal((*size, 1.0))
    bmesh.ops.transform(bm, matrix=m, verts=verts)
    for f in {f for v in verts for f in v.link_faces}:
        f.material_index = mat_index
    return verts


def cylinder_x(bm, center, radius, width, segments=24, mat_index=0):
    """Adds a cylinder whose axis runs along X."""
    result = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=width)
    verts = result["verts"]
    m = Matrix.Translation(Vector(center)) @ Matrix.Rotation(math.pi / 2, 4, "Y")
    bmesh.ops.transform(bm, matrix=m, verts=verts)
    for f in {f for v in verts for f in v.link_faces}:
        f.material_index = mat_index
    return verts


def lathe_x(bm, profile, segments, mat_index=0):
    """Spins a profile of (x, radius) points around the X axis; returns the new faces."""
    rings = []
    for i in range(segments):
        a = 2 * math.pi * i / segments
        ring = [bm.verts.new((x, r * math.cos(a), r * math.sin(a))) for x, r in profile]
        rings.append(ring)
    faces = []
    for i in range(segments):
        a, b = rings[i], rings[(i + 1) % segments]
        for j in range(len(profile) - 1):
            f = bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
            f.material_index = mat_index
            faces.append(f)
    return faces


# ---------------------------------------------------------------------------------------------
# Body
# ---------------------------------------------------------------------------------------------
def bump(x, centre, width):
    return math.exp(-((x - centre) / width) ** 2)


def body_section(p, u):
    hw = lerp_keys(p["half_width"], u)
    zb = lerp_keys(p["bottom"], u)
    zt = lerp_keys(p["top"], u)
    zc, hh = (zb + zt) / 2, (zt - zb) / 2
    uf, ur = p["front_axle_u"], p["rear_axle_u"]
    arches = bump(u, uf, 0.085) + bump(u, ur, 0.10)
    doors = max(0.0, min(1.0, (u - uf - 0.06) / 0.08)) * max(0.0, min(1.0, (ur - 0.06 - u) / 0.08))
    near = min(1.0, arches)
    exponent = SECTION_EXP + 4.0 * near                                 # squarer shoulders where the wheels sit
    crest = max(0.0, 2 * p["wheel_r"] + ARCH_GAP + 0.05 - zt) * near    # wings rise clear of the arch openings
    pts = []
    for i in range(RINGS_PTS):
        t = 2 * math.pi * i / RINGS_PTS
        c, s = math.cos(t), math.sin(t)
        nx, nz = spow(c, 2 / exponent), spow(s, 2 / exponent)
        x = hw * nx
        z = zc + hh * nz
        x *= 1.0 - 0.09 * max(0.0, s)                                   # tumblehome: the upper flank leans in
        side = bump(abs(nx), 1.0, 0.12)
        x += math.copysign(side * (0.014 * bump(nz, 0.50, 0.16)          # shoulder crease along the flank
                                   - 0.045 * doors * bump(nz, -0.12, 0.42)  # scalloped doors
                                   + 0.012 * arches), nx)                # muscular haunches
        if s > 0:                                                        # wings crown over the wheels
            k = max(0.0, min(1.0, (abs(nx) - 0.35) / 0.25))
            z += s * (crest * k * k * (3 - 2 * k) + 0.015 * arches * bump(abs(nx), 0.78, 0.22))
            if u < p["cabin_start"]:                                    # bonnet: two soft ridges, lower centre
                z += 0.016 * bump(abs(nx), 0.42, 0.09) * min(1.0, u / 0.15)
        pts.append((x, z))
    return pts


def loft(bm, sections, ys, cap=True, cap_bulge=1.0):
    rings = []
    for pts, y in zip(sections, ys):
        rings.append([bm.verts.new((x, y, z)) for x, z in pts])
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    if cap:
        # Rounded ends: shrinking rings that bulge out a little, so nose and tail are not flat discs.
        for pts, y, out, flip in ((sections[0], ys[0], -1, True), (sections[-1], ys[-1], 1, False)):
            cx = sum(x for x, _ in pts) / n
            cz = sum(z for _, z in pts) / n
            prev = rings[0] if flip else rings[-1]
            for scale, bulge in ((0.86, 0.018), (0.55, 0.030), (0.2, 0.034)):
                ring = [bm.verts.new((cx + (x - cx) * scale, y + out * bulge * cap_bulge, cz + (z - cz) * scale)) for x, z in pts]
                for i in range(n):
                    bm.faces.new((prev[i], prev[(i + 1) % n], ring[(i + 1) % n], ring[i]))
                prev = ring
            cv = bm.verts.new((cx, y + out * 0.035 * cap_bulge, cz))
            for i in range(n):
                bm.faces.new((prev[i], prev[(i + 1) % n], cv))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def stations(n):
    """Cross-section positions, closer together at the nose and tail where the shape turns fastest."""
    out = []
    for i in range(n):
        t = i / (n - 1)
        out.append(0.72 * t + 0.28 * (0.5 - 0.5 * math.cos(math.pi * t)))
    return out


def build_body(p):
    """Returns the body with its arches cut, and a search tree of the uncut skin for fitting details to it."""
    y0 = -p["length"] / 2
    us = stations(STATIONS)
    bm = bmesh.new()
    loft(bm, [body_section(p, u) for u in us], [y0 + u * p["length"] for u in us])
    body = new_object("Body", bm, ["Paint"])
    mod = body.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = 1
    mod.render_levels = 1
    apply_modifiers(body)
    skin_bm = bmesh.new()
    skin_bm.from_mesh(body.data)
    skin = BVHTree.FromBMesh(skin_bm)
    skin_bm.free()

    # Wheel arches: cut a cylinder slightly larger than the tyre at each wheel.
    for name, x, y, w in wheel_layout(p):
        bm = bmesh.new()
        cylinder_x(bm, (math.copysign(1.15, x), y, p["wheel_r"]), p["wheel_r"] + ARCH_GAP, 1.2, segments=48)
        cutter = new_object("Cutter_" + name, bm, ["Trim"])
        mod = body.modifiers.new("Arch_" + name, "BOOLEAN")
        mod.operation = "DIFFERENCE"
        mod.object = cutter
        mod.solver = "EXACT"
        apply_modifiers(body)
        bpy.data.objects.remove(cutter)
    # The cut also leaves the cylinder wall inside the body: the arch liners replace it.
    bm = bmesh.new()
    bm.from_mesh(body.data)
    inner = [f for f in bm.faces if any(
        abs(math.hypot(f.calc_center_median().y - y, f.calc_center_median().z - p["wheel_r"]) - (p["wheel_r"] + ARCH_GAP)) < 0.012
        and abs(f.normal.x) < 0.2 and abs(f.calc_center_median().x) > 0.5
        and f.normal.y * (y - f.calc_center_median().y) + f.normal.z * (p["wheel_r"] - f.calc_center_median().z) > 0   # faces the hub
        and (f.calc_center_median().x > 0) == (x > 0) for _, x, y, _ in wheel_layout(p))]
    bmesh.ops.delete(bm, geom=inner, context="FACES")
    bm.to_mesh(body.data)
    bm.free()
    smooth(body, 50)
    uv_unwrap(body)
    return body, skin


def patch(bm, skin, fn, nu, nv, direction, offset, mat=0):
    """A panel that lies on the body: fn(s, t) gives start points outside the car (s, t in 0..1), and
    each one is dropped onto the skin along direction. Lamps, grilles and shut lines all use this."""
    d = Vector(direction).normalized()
    grid = []
    for i in range(nu + 1):
        row = []
        for j in range(nv + 1):
            hit, normal, _, _ = skin.ray_cast(Vector(fn(i / nu, j / nv)), d)
            if hit is None:
                row.append(None)
                continue
            if normal.dot(d) > 0:
                normal = -normal
            row.append(bm.verts.new(hit + normal * offset))
        grid.append(row)
    for i in range(nu):
        for j in range(nv):
            quad = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
            if None in quad:
                continue
            f = bm.faces.new(quad)
            f.normal_update()
            if f.normal.dot(d) > 0:
                f.normal_flip()
            f.material_index = mat
            f.smooth = True


def quad_fn(a, b, c, d):
    """Bilinear panel outline with corners a, b, c, d (a-b along s at t=0, d-c along s at t=1)."""
    a, b, c, d = (Vector(v) for v in (a, b, c, d))
    return lambda s, t: a.lerp(b, s).lerp(d.lerp(c, s), t)


# Angles round the glasshouse, right to left. The columns between them become painted sill, side
# glass, roof rail and roof, so every edge between glass and metal follows a clean line.
CABIN_ANGLES = (0, 3, 16, 32, 44, 56, 72, 90, 108, 124, 136, 148, 164, 177, 180)


def cabin_section(p, u, belt, extra):
    h = lerp_keys(p["cabin_h"], u) + extra
    w = p["cabin_w"] * 0.985
    pts = []
    for deg in CABIN_ANGLES:
        t = math.radians(deg)
        c, s = math.cos(t), math.sin(t)
        lean = 1.0 - (1.0 - p["roof_ratio"]) * s     # glasshouse narrows to the roof
        pts.append((w * spow(c, 2 / 3.0) * lean, belt + h * spow(s, 2 / 3.0)))
    pts.append((0.0, belt - 0.05))                    # closes the ring inside the body
    return pts


def skin_z(skin, x, y, fallback):
    hit = skin.ray_cast(Vector((x, y, 3.0)), Vector((0, 0, -1)))[0]
    return hit.z if hit is not None else fallback


def build_cabin(p, skin):
    y0 = -p["length"] / 2
    n = 22
    us = [p["cabin_start"] + (p["cabin_end"] - p["cabin_start"]) * i / (n - 1) for i in range(n)]
    heights = [lerp_keys(p["cabin_h"], u) for u in us]
    top = max(heights)
    roof = [k for k, h in enumerate(heights) if h > top * 0.86]
    roof_a, roof_b = roof[0], roof[-1]
    pillar = (roof_a + roof_b) // 2 + 2
    bm = bmesh.new()
    rings = []
    for u in us:
        # The glasshouse stands on the body skin, so its sill never hangs over the doors.
        y, zt = y0 + u * p["length"], lerp_keys(p["top"], u)
        belt = skin_z(skin, p["cabin_w"] * 0.985, y, zt - 0.05) - 0.012
        rings.append([bm.verts.new((x, y, z)) for x, z in cabin_section(p, u, belt, max(0.0, zt - belt))])
    m = len(rings[0])
    GLASS, PAINT, TRIM = 0, 1, 2
    for k in range(n - 1):
        for i in range(m):
            f = bm.faces.new((rings[k][i], rings[k][(i + 1) % m], rings[k + 1][(i + 1) % m], rings[k + 1][i]))
            col = min(i, 13 - i) if i < 14 else -1
            if col <= 0:
                mat = PAINT
            elif col in (1, 2):                                  # side windows with a black centre pillar
                mat = TRIM if k == pillar else GLASS if 2 <= k <= n - 5 else PAINT
            elif col == 3:
                mat = PAINT                                      # pillars and roof rail, one sweep front to back
            elif roof_a <= k < roof_b:
                mat = PAINT
            elif k == 0:
                mat = PAINT                                      # cowl: lies in the bonnet, so it must match it
            else:
                mat = GLASS if k <= n - 4 else PAINT
            f.material_index = mat
    for ring in (rings[0], rings[-1]):
        f = bm.faces.new(ring)
        f.material_index = PAINT
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    cabin = new_object("Cabin", bm, ["Glass", "Paint", "Trim"])
    mod = cabin.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = 2
    apply_modifiers(cabin)
    smooth(cabin, 60)
    uv_unwrap(cabin)
    return cabin


def uv_unwrap(obj):
    select_only(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------------------------------------
# Details
# ---------------------------------------------------------------------------------------------
def body_point(p, u):
    return lerp_keys(p["half_width"], u), lerp_keys(p["bottom"], u), lerp_keys(p["top"], u)


def build_trim(p, skin):
    """Black parts and shut lines, all fitted to the body skin. Slots: Trim, Chrome."""
    L, y0 = p["length"], -p["length"] / 2
    bm = bmesh.new()
    front, back = y0 - 1.0, y0 + L + 1.0
    hwn, zb, zt = body_point(p, 0.02)
    lo, hi = zb + 0.02, zb + (zt - zb) * 0.58
    # Nose: wide centre grille with bars, and a corner intake each side.
    patch(bm, skin, quad_fn((-hwn * 0.50, front, lo), (hwn * 0.50, front, lo), (hwn * 0.40, front, hi), (-hwn * 0.40, front, hi)),
          16, 6, (0, 1, 0), 0.004)
    for k in range(3):
        z = lo + (hi - lo) * (k + 1) / 4
        patch(bm, skin, quad_fn((-hwn * 0.43, front, z - 0.004), (hwn * 0.43, front, z - 0.004), (hwn * 0.43, front, z + 0.004),
                                (-hwn * 0.43, front, z + 0.004)), 16, 1, (0, 1, 0), 0.010, 1)
    for side in (1, -1):
        patch(bm, skin, quad_fn((side * hwn * 0.60, front, lo), (side * hwn * 0.94, front, lo + 0.02),
                                (side * hwn * 0.90, front, hi), (side * hwn * 0.56, front, hi - 0.03)), 8, 5, (0, 1, 0), 0.004)
    # Front splitter: a thin blade with the outline of the nose.
    us = [0.0, 0.01, 0.025, 0.045, 0.07, 0.10]
    edge = [(lerp_keys(p["half_width"], u) * (0.90 + 0.6 * min(u, 0.10)), y0 + u * L - 0.055 * (1 - u / 0.10)) for u in us]
    outline = [(-x, y) for x, y in reversed(edge)] + edge
    z = lerp_keys(p["bottom"], 0.06) - 0.008
    low = [bm.verts.new((x, y, z - 0.014)) for x, y in outline]
    top = [bm.verts.new((x, y, z)) for x, y in outline]
    bm.faces.new(low)
    bm.faces.new(list(reversed(top)))
    for i in range(len(outline)):
        j = (i + 1) % len(outline)
        bm.faces.new((low[j], low[i], top[i], top[j]))

    # Tail: black lower panel with diffuser fins, and paired exhausts.
    hwt, zbt, ztt = body_point(p, 0.985)
    mid = zbt + (ztt - zbt) * 0.36
    patch(bm, skin, quad_fn((-hwt * 0.86, back, zbt + 0.015), (hwt * 0.86, back, zbt + 0.015), (hwt * 0.70, back, mid),
                            (-hwt * 0.70, back, mid)), 18, 5, (0, -1, 0), 0.004)
    for k in range(-2, 3):
        box(bm, (k * 0.17, y0 + L - 0.06, zbt + 0.0), (0.012, 0.26, 0.12))
    patch(bm, skin, quad_fn((-0.26, back, mid + 0.03), (0.26, back, mid + 0.03), (0.26, back, mid + 0.14), (-0.26, back, mid + 0.14)),
          6, 3, (0, -1, 0), 0.006, 1)                                                                      # number plate
    for side in (1, -1):
        for k in (0, 1):
            cylinder_y(bm, (side * (0.50 + k * 0.11), y0 + L + 0.01, zbt + 0.07), 0.046, 0.12, 20, 1)
            cylinder_y(bm, (side * (0.50 + k * 0.11), y0 + L + 0.014, zbt + 0.07), 0.036, 0.12, 20, 0)

    yf, yr = y0 + p["front_axle_u"] * L, y0 + p["rear_axle_u"] * L
    door_a, door_b = y0 + (p["cabin_start"] + 0.02) * L, min(y0 + (p["cabin_start"] + 0.31) * L, yr - 0.48)
    for side in (1, -1):
        out, d = side * 1.6, (-side, 0, 0)
        _, zbs, zts = body_point(p, 0.5)
        # Side skirt between the wheels, and a vent behind the front wheel.
        patch(bm, skin, quad_fn((out, yf + 0.46, zbs + 0.035), (out, yr - 0.46, zbs + 0.035), (out, yr - 0.46, zbs + 0.115),
                                (out, yf + 0.46, zbs + 0.105)), 18, 2, d, 0.012)
        patch(bm, skin, quad_fn((out, yf + 0.47, zbs + 0.26), (out, yf + 0.60, zbs + 0.30), (out, yf + 0.54, zbs + 0.46),
                                (out, yf + 0.47, zbs + 0.46)), 4, 5, d, 0.004)
        # Door shut lines and handle.
        seam, low, high = 0.0035, zbs + 0.15, zts - 0.05
        for y, rake in ((door_a, 0.05), (door_b, -0.06)):
            patch(bm, skin, quad_fn((out, y - seam, low), (out, y + seam, low), (out, y + rake + seam, high), (out, y + rake - seam, high)),
                  1, 14, d, 0.003)
        patch(bm, skin, quad_fn((out, door_a, low - seam), (out, door_b, low - seam), (out, door_b, low + seam), (out, door_a, low + seam)),
              18, 1, d, 0.003)
        patch(bm, skin, quad_fn((out, door_b - 0.27, high - 0.11), (out, door_b - 0.10, high - 0.11), (out, door_b - 0.10, high - 0.088),
                                (out, door_b - 0.27, high - 0.088)), 6, 1, d, 0.014, 1)
    # Bonnet shut line and two vents.
    bonnet_a, bonnet_b = y0 + 0.085 * L, y0 + (p["cabin_start"] - 0.01) * L
    wide = lerp_keys(p["half_width"], 0.2) * 0.66
    for side in (1, -1):
        x0, x1 = side * wide * 0.82, side * wide
        patch(bm, skin, quad_fn((x0 - 0.0035, bonnet_a, 2), (x0 + 0.0035, bonnet_a, 2), (x1 + 0.0035, bonnet_b, 2), (x1 - 0.0035, bonnet_b, 2)),
              1, 24, (0, 0, -1), 0.003)
        vy = y0 + (p["front_axle_u"] + 0.05) * L
        patch(bm, skin, quad_fn((side * 0.22, vy, 2), (side * 0.40, vy + 0.03, 2), (side * 0.38, vy + 0.15, 2), (side * 0.24, vy + 0.12, 2)),
              5, 4, (0, 0, -1), 0.004)
    patch(bm, skin, quad_fn((-wide * 0.82, bonnet_a - 0.0035, 2), (wide * 0.82, bonnet_a - 0.0035, 2), (wide * 0.82, bonnet_a + 0.0035, 2),
                            (-wide * 0.82, bonnet_a + 0.0035, 2)), 20, 1, (0, 0, -1), 0.003)

    # Wheel arches: a dark well that meets the skin exactly, closed behind the wheel, with a slim lip.
    for name, x, y, w in wheel_layout(p):
        side = 1 if x > 0 else -1
        R, r = p["wheel_r"] + ARCH_GAP, p["wheel_r"]
        rows = []
        for i in range(45):
            a = math.radians(-14 + 208 * i / 44)
            at = lambda rad: (y + rad * math.cos(a), r + rad * math.sin(a))
            (ya, za), (yb, zb2) = at(R), at(R + 0.026)
            h1 = skin.ray_cast(Vector((side * 1.8, ya, za)), Vector((-side, 0, 0)))[0]
            h2 = skin.ray_cast(Vector((side * 1.8, yb, zb2)), Vector((-side, 0, 0)))[0]
            if h1 is None or h2 is None or h1.x * side < 0.5 or h2.x * side < 0.5:
                rows.append(None)
                continue
            rows.append([bm.verts.new((side * 0.56, ya, za)), bm.verts.new((h1.x + side * 0.010, ya, za)),
                         bm.verts.new((h2.x + side * 0.006, yb, zb2))])
        centre = bm.verts.new((side * 0.56, y, r))
        for a, b in zip(rows, rows[1:]):
            if a is None or b is None:
                continue
            for j, want in ((0, "in"), (1, "out")):
                f = bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
                f.normal_update()
                c = f.calc_center_median()
                ref = Vector((0, y - c.y, r - c.z)) if want == "in" else Vector((side, 0, 0))
                if f.normal.dot(ref) < 0:
                    f.normal_flip()
                f.smooth = True
            f = bm.faces.new((a[0], b[0], centre))
            f.normal_update()
            if f.normal.x * side < 0:
                f.normal_flip()
    return new_object("Trim", bm, ["Trim", "Chrome"])


def cylinder_y(bm, center, radius, depth, segments=16, mat_index=0):
    result = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=depth)
    m = Matrix.Translation(Vector(center)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    bmesh.ops.transform(bm, matrix=m, verts=result["verts"])
    for f in {f for v in result["verts"] for f in v.link_faces}:
        f.material_index = mat_index


def build_lights(p, skin):
    """Lamp units laid into the skin: a black lens area with bright LED elements on top."""
    L, y0 = p["length"], -p["length"] / 2
    bm = bmesh.new()
    down = (0, 0.35, -1)
    hw = lerp_keys(p["half_width"], 0.07)
    for side in (1, -1):
        def at(x, y):
            return (side * hw * x, y0 + y - 0.35 * 1.4, lerp_keys(p["top"], 0.06) + 1.4)
        patch(bm, skin, quad_fn(at(0.50, 0.15), at(0.90, 0.26), at(0.93, 0.50), at(0.60, 0.30)), 14, 8, down, 0.004, 2)
        for k in (0.34, 0.62):                                                     # two projector lamps
            patch(bm, skin, quad_fn(at(0.50 + k * 0.40, 0.17 + k * 0.13), at(0.60 + k * 0.40, 0.195 + k * 0.13),
                                    at(0.61 + k * 0.38, 0.25 + k * 0.15), at(0.53 + k * 0.38, 0.22 + k * 0.15)), 4, 4, down, 0.010, 0)
        patch(bm, skin, quad_fn(at(0.515, 0.155), at(0.90, 0.265), at(0.905, 0.280), at(0.525, 0.170)), 14, 1, down, 0.009, 0)   # day light
    front = new_object("Lights_Front", bm, ["LightFront", "Chrome", "Trim"])

    bm = bmesh.new()
    back = y0 + L + 1.0
    hwt, zbt, ztt = body_point(p, 0.985)
    z1 = zbt + (ztt - zbt) * 0.86
    z0 = z1 - 0.11
    hw = hwt * 0.93
    rear = (0, -1, 0)
    patch(bm, skin, quad_fn((-hw, back, z0), (hw, back, z0), (hw * 0.97, back, z1), (-hw * 0.97, back, z1)), 30, 5, rear, 0.004, 1)
    patch(bm, skin, quad_fn((-hw * 0.95, back, z1 - 0.034), (hw * 0.95, back, z1 - 0.034), (hw * 0.94, back, z1 - 0.010),
                            (-hw * 0.94, back, z1 - 0.010)), 30, 1, rear, 0.010, 0)                        # full-width light bar
    for side in (1, -1):
        for k in range(2):                                                         # brake lamp blades
            za = z0 + 0.010 + k * 0.034
            patch(bm, skin, quad_fn((side * hw * 0.56, back, za), (side * hw * 0.95, back, za), (side * hw * 0.95, back, za + 0.026),
                                    (side * hw * 0.60, back, za + 0.026)), 10, 1, rear, 0.010, 0)
    return front, new_object("Lights_Rear", bm, ["LightRear", "Trim"])


def build_mirrors(p, skin):
    L, y0 = p["length"], -p["length"] / 2
    u = p["cabin_start"] + 0.075
    y = y0 + u * L
    bm = bmesh.new()
    for side in (1, -1):
        x = side * p["cabin_w"] * 1.0
        hit = skin.ray_cast(Vector((x, y, 2.0)), Vector((0, 0, -1)))[0]
        base = hit if hit is not None else Vector((x, y, body_point(p, u)[2]))
        c = base + Vector((side * 0.125, -0.01, 0.082))
        arm = [base + Vector((-side * 0.01, 0.0, -0.02)), c + Vector((-side * 0.05, 0.0, -0.02))]
        d = arm[1] - arm[0]
        res = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.030, radius2=0.018, depth=d.length)
        bmesh.ops.transform(bm, verts=res["verts"], matrix=Matrix.Translation((arm[0] + arm[1]) / 2)
                            @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4())
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = 1
        res = bmesh.ops.create_uvsphere(bm, u_segments=18, v_segments=10, radius=1.0)
        for v in res["verts"]:                                                     # teardrop housing, flat at the back
            q = v.co
            v.co = Vector((q.x * 0.105, (q.y * 0.085 if q.y < 0 else q.y * 0.02), q.z * 0.062)) + c
        res = bmesh.ops.create_circle(bm, cap_ends=True, segments=18, radius=1.0)
        for v in res["verts"]:
            v.co = Vector((v.co.x * 0.088, 0.0215, v.co.y * 0.048)) + c
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = 2
            f.normal_update()
            if f.normal.y < 0:
                f.normal_flip()
    mirrors = new_object("Mirrors", bm, ["Paint", "Trim", "Chrome"])
    smooth(mirrors, 50)
    return mirrors


def build_spoilers(p, skin):
    L, y0 = p["length"], -p["length"] / 2
    hw, _, zt = body_point(p, 0.95)
    bm = bmesh.new()
    rows = []
    for i in range(25):                                                   # ducktail that grows out of the boot lid
        t = -1 + 2 * i / 24
        x, sweep = t * hw * 0.82, 0.07 * t * t
        ya, yb = y0 + L - 0.26 - sweep, y0 + L - 0.07 - sweep
        rise = 0.050 * (1 - t ** 6)
        za, zb = skin_z(skin, x, ya, zt), skin_z(skin, x, yb, zt)
        rows.append([bm.verts.new((x, ya, za - 0.004)), bm.verts.new((x, yb, zb + rise)),
                     bm.verts.new((x, yb + 0.012, zb + rise - 0.012)), bm.verts.new((x, yb - 0.02, zb - 0.015))])
    for a, b in zip(rows, rows[1:]):
        for j in range(4):
            bm.faces.new((a[j], a[(j + 1) % 4], b[(j + 1) % 4], b[j]))
    bm.faces.new(rows[0])
    bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    lip = new_object("Spoiler_Lip", bm, ["Paint"])

    bm = bmesh.new()
    wing_y, wing_z = y0 + L - 0.28, zt + 0.30
    box(bm, (0, wing_y, wing_z), (hw * 1.85, 0.32, 0.03), rot_x=math.radians(8))
    for side in (1, -1):
        box(bm, (side * hw * 0.93, wing_y, wing_z - 0.03), (0.02, 0.36, 0.14))       # end plates
        box(bm, (side * hw * 0.45, wing_y + 0.04, (zt + wing_z) / 2), (0.03, 0.10, wing_z - zt))  # struts
    wing = new_object("Spoiler_Wing", bm, ["Trim"])
    return lip, wing


def build_interior(p):
    L, y0 = p["length"], -p["length"] / 2
    u_seat = p["cabin_start"] + (p["cabin_end"] - p["cabin_start"]) * 0.42
    u_dash = p["cabin_start"] + 0.09
    _, zb, zt = body_point(p, u_seat)
    bm = bmesh.new()
    for side in (1, -1):
        box(bm, (side * 0.38, y0 + u_seat * L, zb + 0.22), (0.46, 0.50, 0.12))                    # cushion
        box(bm, (side * 0.38, y0 + u_seat * L + 0.24, zb + 0.50), (0.46, 0.10, 0.60), rot_x=math.radians(-12))
    box(bm, (0, y0 + u_dash * L + 0.05, zt - 0.10), (p["cabin_w"] * 1.7, 0.30, 0.12))           # dashboard
    box(bm, (0, y0 + u_seat * L, zb + 0.18), (0.22, 1.0, 0.22))                                 # centre tunnel
    interior = new_object("Interior", bm, ["Interior"])

    # Left-hand drive (Nigeria drives on the right). The car's left is +X.
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=False, segments=24, radius=0.18)
    ring = bm.verts[:]
    geom = bmesh.ops.extrude_edge_only(bm, edges=bm.edges[:])
    bmesh.ops.scale(bm, vec=(0.85, 0.85, 1.0), verts=[v for v in geom["geom"] if isinstance(v, bmesh.types.BMVert)])
    box(bm, (0, 0, 0), (0.30, 0.03, 0.02))
    box(bm, (0, -0.07, 0), (0.03, 0.14, 0.02))
    # Face the driver (-Y) with a tilt, then place it.
    centre = Vector((0.38, y0 + u_dash * L + 0.32, zt + 0.02))
    bmesh.ops.rotate(bm, verts=bm.verts[:], cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(70), 3, "X"))
    wheel = new_object("SteeringWheel", bm, ["Interior"])
    wheel.location = centre
    return interior, wheel


# ---------------------------------------------------------------------------------------------
# Wheels
# ---------------------------------------------------------------------------------------------
def wheel_layout(p):
    L, y0 = p["length"], -p["length"] / 2
    yf, yr = y0 + p["front_axle_u"] * L, y0 + p["rear_axle_u"] * L
    out = []
    for name, u, y, w in (("F", p["front_axle_u"], yf, p["wheel_w_f"]), ("R", p["rear_axle_u"], yr, p["wheel_w_r"])):
        hw = lerp_keys(p["half_width"], u)
        x = hw - w / 2 - 0.02
        out.append((name + "L", x, y, w))
        out.append((name + "R", -x, y, w))
    return out


def tyre_mesh(r, w):
    rim_r = r * 0.71
    half = w / 2
    profile = [(-half * 0.92, rim_r), (-half, rim_r + 0.02), (-half * 1.02, r * 0.88), (-half * 0.9, r * 0.98),
               (-half * 0.6, r), (half * 0.6, r), (half * 0.9, r * 0.98), (half * 1.02, r * 0.88),
               (half, rim_r + 0.02), (half * 0.92, rim_r)]
    bm = bmesh.new()
    lathe_x(bm, profile, 40)
    return bm


def rim_mesh(r, w, style):
    rim_r = r * 0.71
    half = w / 2
    bm = bmesh.new()
    # Barrel (inside the tyre), stepped lip and a bright outer edge.
    lathe_x(bm, [(-half * 0.9, rim_r - 0.004), (-half * 0.9, rim_r * 0.93), (half * 0.45, rim_r * 0.90), (half * 0.62, rim_r * 0.93),
                 (half * 0.84, rim_r * 0.965), (half * 0.95, rim_r * 0.985), (half * 0.95, rim_r + 0.008), (half * 0.86, rim_r + 0.008)], 48)
    hub_x, edge_x = half * 0.50, half * 0.80               # dished: spokes run out from the hub to the lip
    hub = [(hub_x - 0.05, 0.001), (hub_x - 0.05, rim_r * 0.25), (hub_x + 0.004, rim_r * 0.24), (hub_x + 0.016, rim_r * 0.13),
           (hub_x + 0.030, rim_r * 0.12), (hub_x + 0.032, 0.001)]
    lathe_x(bm, hub, 24)

    def spoke(a0, a1, w0, w1, depth):
        """Tapered arm from the hub (angle a0, width w0) to the lip (angle a1, width w1), bevelled."""
        rows = []
        for k in range(5):
            s = k / 4
            rad = rim_r * (0.17 + 0.79 * s)
            ang = a0 + (a1 - a0) * s
            x = hub_x + (edge_x - hub_x) * (s ** 1.5)
            wide = w0 + (w1 - w0) * s
            radial = Vector((0, math.sin(ang), math.cos(ang)))
            across = Vector((0, math.cos(ang), -math.sin(ang)))
            c = radial * rad
            rows.append([bm.verts.new(c + across * u * wide / 2 + Vector((x + dx, 0, 0)))
                         for u, dx in ((-1.0, -depth), (-1.0, -0.010), (-0.62, 0.0), (0.62, 0.0), (1.0, -0.010), (1.0, -depth))])
        for a, b in zip(rows, rows[1:]):
            for j in range(len(a)):
                bm.faces.new((a[j], a[(j + 1) % len(a)], b[(j + 1) % len(b)], b[j]))

    count = {0: 5, 1: 10, 2: 7}[style]
    for i in range(count):
        a = 2 * math.pi * i / count
        if style == 0:                                     # five split spokes
            for o in (-0.15, 0.15):
                spoke(a + o * 0.75, a + o * 1.5, 0.042, 0.034, 0.040)
        elif style == 1:
            spoke(a, a, 0.034, 0.026, 0.036)
        else:                                              # Y spokes: arms spread from a shared root
            for o in (-0.02, 0.02):
                spoke(a + o, a + o * 9.0, 0.030, 0.022, 0.034)
    for i in range(5):                                     # wheel nuts
        a = 2 * math.pi * (i + 0.5) / 5
        cylinder_x(bm, (hub_x + 0.012, rim_r * 0.185 * math.sin(a), rim_r * 0.185 * math.cos(a)), 0.009, 0.02, segments=6)
    return bm


def caliper_mesh(r, w):
    """Brake disc and caliper: they steer with the wheel but do not spin."""
    rim_r = r * 0.71
    bm = bmesh.new()
    x = -w * 0.02
    lathe_x(bm, [(x - 0.014, rim_r * 0.30), (x - 0.014, rim_r * 0.80), (x + 0.014, rim_r * 0.80), (x + 0.014, rim_r * 0.34),
                 (x + 0.030, rim_r * 0.33), (x + 0.030, 0.001)], 40, mat_index=1)
    rows = []
    for k in range(7):                                     # caliper wraps the rear edge of the disc
        a = math.radians(62 + 56 * k / 6)
        radial = Vector((0, math.sin(a), math.cos(a)))
        rows.append([bm.verts.new(radial * rad + Vector((x + dx, 0, 0)))
                     for rad, dx in ((rim_r * 0.56, -0.032), (rim_r * 0.86, -0.032), (rim_r * 0.88, 0.028), (rim_r * 0.84, 0.040),
                                     (rim_r * 0.58, 0.040), (rim_r * 0.56, 0.030))])
    for a, b in zip(rows, rows[1:]):
        for j in range(6):
            bm.faces.new((a[j], a[(j + 1) % 6], b[(j + 1) % 6], b[j]))
    bm.faces.new(rows[0])
    bm.faces.new(rows[-1])
    return bm


def build_wheels(p):
    wheels = []
    for name, x, y, w in wheel_layout(p):
        r = p["wheel_r"]
        root = bpy.data.objects.new("Wheel_" + name, None)
        root.empty_display_type = "SPHERE"
        root.empty_display_size = 0.1
        bpy.context.scene.collection.objects.link(root)
        root.location = (x, y, r)
        right = name.endswith("R")
        parts = [("Tyre_" + name, tyre_mesh(r, w), ["Tyre"])]
        for style in range(3):
            parts.append((f"Rim_{name}_{style}", rim_mesh(r, w, style), ["Rim"]))
        parts.append(("Caliper_" + name, caliper_mesh(r, w), ["Caliper", "Rim"]))
        for part_name, bm, mats in parts:
            if right:   # mirror the outward-facing side to -X by turning 180 degrees about Z
                bmesh.ops.rotate(bm, verts=bm.verts[:], cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi, 3, "Z"))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            obj = new_object(part_name, bm, mats, parent=root)
            smooth(obj, 35)
            if part_name.startswith("Rim_") and not part_name.endswith("_0"):
                obj.hide_render = True
        wheels.append(root)
    return wheels


# ---------------------------------------------------------------------------------------------
# Collision and LOD
# ---------------------------------------------------------------------------------------------
def build_collision(body, cabin):
    bm = bmesh.new()
    for obj in (body, cabin):
        for v in obj.data.vertices:
            bm.verts.new(obj.matrix_world @ v.co)
    bmesh.ops.convex_hull(bm, input=bm.verts[:])
    col = new_object("COL_Body", bm, [])
    mod = col.modifiers.new("Decimate", "DECIMATE")
    mod.ratio = 1.0
    apply_modifiers(col)
    # Keep it under Unity's 255-triangle limit for convex mesh colliders.
    tris = sum(len(poly.vertices) - 2 for poly in col.data.polygons)
    if tris > 240:
        mod = col.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = 230.0 / tris
        apply_modifiers(col)
    col.hide_render = True
    return col


def build_lod(body):
    lod = body.copy()
    lod.data = body.data.copy()
    lod.name = lod.data.name = "Body_LOD1"
    bpy.context.scene.collection.objects.link(lod)
    mod = lod.modifiers.new("Decimate", "DECIMATE")
    mod.ratio = 0.35
    apply_modifiers(lod)
    lod.hide_render = True
    return lod


# ---------------------------------------------------------------------------------------------
# Preview render
# ---------------------------------------------------------------------------------------------
def render_preview(path, p):
    scene = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
    ground = bpy.context.active_object
    ground.name = "PREVIEW_Ground"
    ground.data.materials.append(material("PreviewGround", (0.30, 0.31, 0.33), roughness=0.6))
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 50
    cam = bpy.data.objects.new("PREVIEW_Camera", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (5.2, -6.4, 2.0)
    direction = Vector((0, 0.1, 0.55)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    sun_data = bpy.data.lights.new("PreviewSun", "SUN")
    sun_data.energy = 4.0
    sun = bpy.data.objects.new("PREVIEW_Sun", sun_data)
    sun.rotation_euler = (math.radians(50), 0, math.radians(30))
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("PreviewWorld")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.55, 0.62, 0.72, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.8
    scene.world = world
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.render.filepath = path
    for obj in scene.objects:
        if obj.name in ("COL_Body", "Body_LOD1", "Spoiler_Wing"):
            obj.hide_render = True
    bpy.ops.render.render(write_still=True)
    cam.location = (-3.6, 6.6, 2.1)                         # rear three-quarter, close to the chase view
    cam.rotation_euler = (Vector((0, 0, 0.55)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.splitext(path)[0] + "_Rear.png"
    bpy.ops.render.render(write_still=True)
    for obj in (ground, cam, sun):
        bpy.data.objects.remove(obj)


# ---------------------------------------------------------------------------------------------
# Export
# ---------------------------------------------------------------------------------------------
def export_glb(path):
    for obj in bpy.context.scene.objects:
        obj.hide_set(False)
        obj.hide_viewport = False
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_animations=False,
        export_extras=False,
    )


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    render = None
    if "--render" in args:
        i = args.index("--render")
        render = os.path.abspath(args[i + 1])
        args = args[:i] + args[i + 2:]
    if len(args) < 2 or args[0] not in PRESETS:
        raise SystemExit(f"Usage: build_car.py -- <{'|'.join(PRESETS)}> <glb folder> [blend folder] [--render png]")
    name, glb_dir = args[0], os.path.abspath(args[1])
    blend_dir = os.path.abspath(args[2]) if len(args) > 2 else None
    p = dict(PRESETS[name])
    p["bottom"] = [(0, p["bottom"][0][1] * 0.75)] + p["bottom"][1:]      # a low chin instead of a raised, rounded nose

    clear_scene()
    make_materials(p)
    body, skin = build_body(p)
    cabin = build_cabin(p, skin)
    build_trim(p, skin)
    build_lights(p, skin)
    build_mirrors(p, skin)
    build_spoilers(p, skin)
    build_interior(p)
    build_wheels(p)
    build_collision(body, cabin)
    build_lod(body)

    os.makedirs(glb_dir, exist_ok=True)
    if blend_dir:
        os.makedirs(blend_dir, exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(blend_dir, name + ".blend"))
    if render:
        os.makedirs(os.path.dirname(render), exist_ok=True)
        render_preview(render, p)
    glb = os.path.join(glb_dir, name + ".glb")
    export_glb(glb)

    tris = 0
    for obj in bpy.context.scene.objects:
        if obj.type == "MESH" and not obj.name.startswith(("COL_", "Body_LOD", "Rim_")) or obj.name.endswith("_0"):
            if obj.type == "MESH":
                tris += sum(len(poly.vertices) - 2 for poly in obj.data.polygons)
    print(f"BUILD_CAR_OK {name} triangles~{tris} -> {glb}")


if __name__ == "__main__":
    main()
