"""Builds a placeholder test block and exports it as FBX and GLB for Unity.

Pipeline check only: the block is not a vehicle and is not a game asset.
It follows Documentation/ASSET_PIPELINE.md: 1 Blender unit = 1 m, front on -Y,
wheels as separate objects with their origin at the hub, and a COL_Body
collision mesh.

Run headless:
    blender -b --factory-startup --python Tools/Blender/export_test_model.py -- <output folder>
"""

import os
import sys

import bpy

LENGTH = 4.0         # along Blender Y; the front is at -Y
WIDTH = 1.8          # along X
HEIGHT = 1.4         # along Z, base at z = 0
WHEEL_RADIUS = 0.33
WHEEL_WIDTH = 0.25
FRONT_AXLE_Y = -1.3  # front and rear axles are not symmetric, so tests can tell front from back
REAR_AXLE_Y = 1.5
WHEEL_X = WIDTH / 2 - WHEEL_WIDTH / 2 - 0.05   # inside the body width
BODY_BOTTOM = 0.25


def output_dir():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not args:
        raise SystemExit("Usage: blender -b --python export_test_model.py -- <output folder>")
    path = os.path.abspath(args[0])
    os.makedirs(path, exist_ok=True)
    return path


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def apply_transforms(obj, location):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=location, rotation=True, scale=True)


def box(name, size_x, size_y, z_min, z_max):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, (z_min + z_max) / 2))
    obj = bpy.context.active_object
    obj.name = obj.data.name = name
    obj.scale = (size_x, size_y, z_max - z_min)
    apply_transforms(obj, location=True)
    return obj


def wheel(name, x, y):
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=24, radius=WHEEL_RADIUS, depth=WHEEL_WIDTH,
        location=(x, y, WHEEL_RADIUS), rotation=(0.0, 1.5707963, 0.0))
    obj = bpy.context.active_object
    obj.name = obj.data.name = name
    # Keep the origin at the hub centre; bake rotation so the axle runs along X.
    apply_transforms(obj, location=False)
    return obj


def build():
    box("PLACEHOLDER_TestBlock", WIDTH, LENGTH, BODY_BOTTOM, HEIGHT)
    box("COL_Body", WIDTH, LENGTH, BODY_BOTTOM, HEIGHT)
    # Car's left is +X when it faces -Y in Blender.
    wheel("Wheel_FL", WHEEL_X, FRONT_AXLE_Y)
    wheel("Wheel_FR", -WHEEL_X, FRONT_AXLE_Y)
    wheel("Wheel_RL", WHEEL_X, REAR_AXLE_Y)
    wheel("Wheel_RR", -WHEEL_X, REAR_AXLE_Y)


def export(folder):
    bpy.ops.object.select_all(action="SELECT")
    fbx = os.path.join(folder, "PipelineTest_Block.fbx")
    glb = os.path.join(folder, "PipelineTest_Block.glb")

    bpy.ops.export_scene.fbx(
        filepath=fbx,
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
    )
    bpy.ops.export_scene.gltf(
        filepath=glb,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_animations=False,
    )
    print(f"Exported {fbx}")
    print(f"Exported {glb}")


if __name__ == "__main__":
    folder = output_dir()
    clear_scene()
    build()
    export(folder)
