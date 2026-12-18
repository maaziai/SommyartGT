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

RINGS_PTS = 36          # points around each body cross-section
STATIONS = 48           # cross-sections along the length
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
def body_section(p, u):
    hw = lerp_keys(p["half_width"], u)
    zb = lerp_keys(p["bottom"], u)
    zt = lerp_keys(p["top"], u)
    zc, hh = (zb + zt) / 2, (zt - zb) / 2
    pts = []
    for i in range(RINGS_PTS):
        t = 2 * math.pi * i / RINGS_PTS
        c, s = math.cos(t), math.sin(t)
        x = hw * spow(c, 2 / SECTION_EXP)
        z = zc + hh * spow(s, 2 / SECTION_EXP)
        x *= 1.0 - 0.07 * max(0.0, s)   # tumblehome: the upper flank leans in
        pts.append((x, z))
    return pts


def loft(bm, sections, ys, cap=True):
    rings = []
    for pts, y in zip(sections, ys):
        rings.append([bm.verts.new((x, y, z)) for x, z in pts])
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    if cap:
        for ring, flip in ((rings[0], True), (rings[-1], False)):
            centre = Vector((0, 0, 0))
            for v in ring:
                centre += v.co
            centre /= len(ring)
            cv = bm.verts.new(centre)
            for i in range(n):
                verts = (ring[i], ring[(i + 1) % n], cv)
                bm.faces.new(tuple(reversed(verts)) if flip else verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def build_body(p):
    y0 = -p["length"] / 2
    us = [i / (STATIONS - 1) for i in range(STATIONS)]
    bm = bmesh.new()
    loft(bm, [body_section(p, u) for u in us], [y0 + u * p["length"] for u in us])
    body = new_object("Body", bm, ["Paint"])
    mod = body.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = 1
    mod.render_levels = 1
    apply_modifiers(body)

    # Wheel arches: cut a cylinder slightly larger than the tyre at each wheel.
    for name, x, y, w in wheel_layout(p):
        bm = bmesh.new()
        cylinder_x(bm, (math.copysign(1.15, x), y, p["wheel_r"]), p["wheel_r"] + 0.06, 0.9, segments=32)
        cutter = new_object("Cutter_" + name, bm, ["Trim"])
        mod = body.modifiers.new("Arch_" + name, "BOOLEAN")
        mod.operation = "DIFFERENCE"
        mod.object = cutter
        mod.solver = "EXACT"
        apply_modifiers(body)
        bpy.data.objects.remove(cutter)
    smooth(body)
    uv_unwrap(body)
    return body


def cabin_section(p, u, belt):
    h = lerp_keys(p["cabin_h"], u)
    w = p["cabin_w"] * (0.985 if p["cabin_start"] < u < p["cabin_end"] else 0.9)
    pts = []
    n = 16
    for i in range(n + 1):
        t = math.pi * i / n
        c, s = math.cos(t), math.sin(t)
        lean = 1.0 - (1.0 - p["roof_ratio"]) * s     # glasshouse narrows to the roof
        pts.append((w * spow(c, 2 / 3.0) * lean, belt + h * spow(s, 2 / 3.0)))
    pts.append((0.0, belt - 0.05))                    # closes the ring inside the body
    return pts


def build_cabin(p):
    y0 = -p["length"] / 2
    n = 20
    us = [p["cabin_start"] + (p["cabin_end"] - p["cabin_start"]) * i / (n - 1) for i in range(n)]
    sections, ys = [], []
    for u in us:
        belt = lerp_keys(p["top"], u) - 0.02
        sections.append(cabin_section(p, u, belt))
        ys.append(y0 + u * p["length"])
    bm = bmesh.new()
    loft(bm, sections, ys)
    cabin = new_object("Cabin", bm, ["Glass", "Paint", "Trim"])
    mod = cabin.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = 1
    apply_modifiers(cabin)

    # Roof and sills are painted; the rest is glass with black frames near the pillars.
    mesh = cabin.data
    roof_y_mid = y0 + (p["cabin_start"] + p["cabin_end"]) / 2 * p["length"]
    for poly in mesh.polygons:
        c = poly.center
        belt = lerp_keys(p["top"], (c.y - y0) / p["length"])
        if poly.normal.z > 0.88 and abs(c.y - roof_y_mid) < p["length"] * 0.12:
            poly.material_index = 1
        elif c.z < belt + 0.035:
            poly.material_index = 1
        elif abs(c.x) < 0.05 and poly.normal.z < 0.5:
            poly.material_index = 2
        else:
            poly.material_index = 0
    smooth(cabin, 50)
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


def build_trim(p):
    L, y0 = p["length"], -p["length"] / 2
    bm = bmesh.new()
    hw0, zb0, zt0 = body_point(p, 0.02)
    box(bm, (0, y0 + 0.16, zb0 - 0.03), (hw0 * 1.75, 0.24, 0.025))                    # front splitter
    box(bm, (0, y0 + 0.02, (zb0 + zt0) / 2 - 0.03), (hw0 * 1.1, 0.06, (zt0 - zb0) * 0.45))  # grille
    hw1, zb1, zt1 = body_point(p, 0.98)
    box(bm, (0, y0 + L - 0.12, zb1 + 0.04), (hw1 * 1.7, 0.28, 0.10))                    # diffuser
    side_y0, side_y1 = y0 + p["front_axle_u"] * L + 0.45, y0 + p["rear_axle_u"] * L - 0.45
    for side in (1, -1):
        hw, zb, _ = body_point(p, 0.5)
        box(bm, (side * (hw - 0.05), (side_y0 + side_y1) / 2, zb + 0.05), (0.06, side_y1 - side_y0, 0.06))
    for side in (1, -1):                                                              # exhaust tips
        cylinder_y(bm, (side * 0.45, y0 + L - 0.02, zb1 + 0.08), 0.045, 0.14)
    # Wheel-arch liners: a dark open tube round each tyre, so the arches read as deep wells
    # instead of showing the hollow inside of the body. Faces point inwards (seen from outside).
    for name, x, y, w in wheel_layout(p):
        u = (y - y0) / L
        hw_axle = body_point(p, u)[0]
        res = bmesh.ops.create_cone(bm, cap_ends=False, segments=28, radius1=p["wheel_r"] + 0.05,
                                    radius2=p["wheel_r"] + 0.05, depth=0.34)
        inner, outer = 0.72, hw_axle - 0.08            # from the arch cut inwards edge to just inside the skin
        m = (Matrix.Translation(Vector((math.copysign((inner + outer) / 2, x), y, p["wheel_r"])))
             @ Matrix.Rotation(math.pi / 2, 4, "Y") @ Matrix.Diagonal((1.0, 1.0, max(0.05, outer - inner) / 0.34, 1.0)))
        bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
        liner_faces = list({f for v in res["verts"] for f in v.link_faces})
        bmesh.ops.reverse_faces(bm, faces=liner_faces)
    trim = new_object("Trim", bm, ["Trim"])
    smooth(trim)
    return trim


def cylinder_y(bm, center, radius, depth, segments=16):
    result = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=depth)
    m = Matrix.Translation(Vector(center)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    bmesh.ops.transform(bm, matrix=m, verts=result["verts"])


def build_lights(p):
    L, y0 = p["length"], -p["length"] / 2
    bm = bmesh.new()
    hw, zb, zt = body_point(p, 0.05)
    for side in (1, -1):
        cx = side * hw * 0.66
        # Lamp cluster: black housing, clear lens, two chrome projector bowls with glowing cores.
        box(bm, (cx, y0 + 0.27, zt - 0.068), (hw * 0.42, 0.30, 0.035), rot_x=math.radians(-17), mat_index=2)
        box(bm, (cx, y0 + 0.25, zt - 0.05), (hw * 0.40, 0.29, 0.012), rot_x=math.radians(-17))
        for k in (-1, 1):
            res = bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.045, radius2=0.03, depth=0.05)
            m = (Matrix.Translation(Vector((cx + k * hw * 0.11, y0 + 0.22, zt - 0.062)))
                 @ Matrix.Rotation(math.radians(-17), 4, "X") @ Matrix.Rotation(math.pi / 2, 4, "X"))
            bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
            for f in {f for v in res["verts"] for f in v.link_faces}:
                f.material_index = 1
        # L-shaped daytime running light under the cluster.
        box(bm, (side * hw * 0.80, y0 + 0.08, zb + 0.05), (0.20, 0.035, 0.022))
        box(bm, (side * hw * 0.90, y0 + 0.09, zb + 0.10), (0.025, 0.035, 0.10))
    front = new_object("Lights_Front", bm, ["LightFront", "Chrome", "Trim"])
    bm = bmesh.new()
    hw, zb, zt = body_point(p, 0.985)
    box(bm, (0, y0 + L - 0.035, zt - 0.06), (hw * 1.8, 0.05, 0.045))                    # full-width light bar
    box(bm, (0, y0 + L - 0.03, zt - 0.10), (hw * 1.84, 0.05, 0.03), mat_index=1)       # dark lens band
    for side in (1, -1):
        box(bm, (side * hw * 0.78, y0 + L - 0.04, zt - 0.10), (hw * 0.34, 0.05, 0.10))
        for k in range(3):                                                              # stacked LED blades
            box(bm, (side * hw * 0.78, y0 + L - 0.012, zt - 0.075 - k * 0.025), (hw * 0.30, 0.02, 0.008))
    rear = new_object("Lights_Rear", bm, ["LightRear", "Trim"])
    return front, rear


def build_mirrors(p):
    L, y0 = p["length"], -p["length"] / 2
    u = p["cabin_start"] + 0.05
    hw, _, zt = body_point(p, u)
    bm = bmesh.new()
    for side in (1, -1):
        # Stalk from the door top out to the housing, so the mirror is attached to the car.
        box(bm, (side * (p["cabin_w"] + 0.03), y0 + u * L + 0.03, zt + 0.035), (0.12, 0.05, 0.025), mat_index=1)
        box(bm, (side * (p["cabin_w"] + 0.07), y0 + u * L + 0.03, zt - 0.03), (0.035, 0.05, 0.2), mat_index=1)   # post into the door
        box(bm, (side * (p["cabin_w"] + 0.14), y0 + u * L, zt + 0.075), (0.14, 0.09, 0.07))
        box(bm, (side * (p["cabin_w"] + 0.14), y0 + u * L + 0.046, zt + 0.075), (0.12, 0.004, 0.055), mat_index=2)
    mirrors = new_object("Mirrors", bm, ["Paint", "Trim", "Chrome"])
    bev = mirrors.modifiers.new("Bevel", "BEVEL")
    bev.width = 0.018
    bev.segments = 2
    apply_modifiers(mirrors)
    smooth(mirrors)
    return mirrors


def build_spoilers(p):
    L, y0 = p["length"], -p["length"] / 2
    hw, _, zt = body_point(p, 0.95)
    bm = bmesh.new()
    box(bm, (0, y0 + L - 0.14, zt + 0.02), (hw * 1.6, 0.14, 0.025), rot_x=math.radians(10))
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
    # Barrel (inside the tyre) and lip.
    lathe_x(bm, [(-half * 0.9, rim_r - 0.01), (-half * 0.9, rim_r * 0.9), (half * 0.6, rim_r * 0.9),
                 (half * 0.8, rim_r - 0.005), (half * 0.92, rim_r + 0.008)], 40)
    face_x = half * 0.62
    hub = cylinder_x(bm, (face_x, 0, 0), rim_r * 0.22, 0.06, segments=16)
    spokes = {0: 5, 1: 10, 2: 7}[style]
    for i in range(spokes):
        a = 2 * math.pi * i / spokes
        if style == 2:   # Y-spokes: two thin arms per spoke
            arms = (a - 0.09, a + 0.09)
            thickness = 0.022
        else:
            arms = (a,)
            thickness = 0.05 if style == 0 else 0.022
        for arm in arms:
            length = rim_r * 0.78
            mid = rim_r * 0.55
            v = box(bm, (0, 0, 0), (0.035, thickness, length))
            m = (Matrix.Translation((face_x - 0.01, mid * math.sin(arm), mid * math.cos(arm)))
                 @ Matrix.Rotation(-arm, 4, "X"))
            bmesh.ops.transform(bm, matrix=m, verts=v)
    return bm


def caliper_mesh(r, w):
    bm = bmesh.new()
    box(bm, (-w * 0.15, 0, r * 0.45), (0.07, 0.20, 0.09))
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
        parts.append(("Caliper_" + name, caliper_mesh(r, w), ["Caliper"]))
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
    p = PRESETS[name]

    clear_scene()
    make_materials(p)
    body = build_body(p)
    cabin = build_cabin(p)
    build_trim(p)
    build_lights(p)
    build_mirrors(p)
    build_spoilers(p)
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
