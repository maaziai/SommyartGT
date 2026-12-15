# Asset pipeline

## Vehicles (Google Flow → Blender → Unity)

1. **Reference** (`GoogleFlow/Vehicles/<car>/`): generate front, rear, side, three-quarter and top views plus a green-screen turntable video in Google Flow. Save the prompt beside each output in `GoogleFlow/Prompts/`. These are references only.
2. **Mesh** (`Blender/Vehicles/<car>/<car>.blend`): model, or bring in a licensed or CC0 base mesh with its licence file saved next to it. Never trace a protected manufacturer design for commercial release.
3. **Prepare in Blender**:
   - Scale: 1 Blender unit = 1 m. Apply all transforms.
   - Orientation: car faces −Y in Blender (wheel left side on +X).
     - **GLB**: export with +Y up; glTFast brings it into Unity facing +Z with no extra step.
     - **FBX**: Unity's Bake Axis Conversion maps Blender +Y to Unity +Z and ignores the exporter's Forward setting, so turn the model 180° about Z (baked, origins kept) just before the FBX export. `Tools/Blender/export_test_model.py` shows how, and `PipelineExportTests` checks the result.
   - Separate objects: `Body`, `Wheel_FL/FR/RL/RR` (origin at hub centre), `Caliper_*`, `SteeringWheel`, `Door_*` if animated, `Glass`, `Lights_Front/Rear`.
   - Collision: `COL_Body` (low-poly convex, ≤ 255 tris).
   - LODs: `_LOD0` (hero), `_LOD1` (~50%), `_LOD2` (~20%).
   - UVs: non-overlapping UV0 for paint and textures, UV1 for lightmaps where needed.
   - Materials: PBR (Base Color, Metallic, Roughness, Normal, AO). Paint is one material slot so the garage can recolour it.
4. **Export** to `Blender/Exports/<car>.fbx` (or `.glb`), then copy into `Game/Assets/_SommyartGT/Art/Vehicles/<car>/`.
5. **Unity**: prefab with Rigidbody, WheelColliders (or custom tyre model), centre of mass marker, and a `VehicleSpec` ScriptableObject for mass, gear ratios, torque curve and tyre grip.
6. **Test**: drive in `Sandbox_Test`, then on the track.

## Environments

Same flow: Flow references in `GoogleFlow/Environments/`, modular kits in `Blender/Environments/` (road segments, barriers, flyover spans, signs, streetlights, buildings), collision meshes prefixed `COL_`, exported to `Blender/Exports/` then Unity.

## Audio

Flow Music exports go to `Audio/Music/<theme>/` with the prompt and loop points in a `notes.md`. Engine, tyre and impact sounds go to `Audio/Engines` and `Audio/Effects`. Unity copies live under `Game/Assets/_SommyartGT/Audio/`.

## Naming

`PascalCase` for assets, `SM_` static mesh, `SK_` skinned, `M_` material, `T_<Name>_<Map>` textures (`T_Lagos_Road_BaseColor`), `PF_` prefabs, `SFX_`, `MUS_`.
