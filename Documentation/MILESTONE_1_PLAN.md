# Milestone 1: Project Foundation

Goal: a clean Unity project that opens without errors, renders through URP on PC and mobile quality tiers, reads keyboard, gamepad and touch input, and has a test scene plus a documented asset-import path.

## Steps

| # | Step | Where | Done when |
| --- | --- | --- | --- |
| 1 | Repository layout, `.gitignore`, `.gitattributes` (LFS), docs | Cloud | Committed on `milestone-1-foundation` ✅ |
| 2 | Check Unity Hub, Unity 6.7 LTS, Blender and hardware on the PC | PC | Versions written into DEPENDENCIES.md ✅ (Unity, modules, hardware, Blender 5.3.1) |
| 3 | Create the Unity project in `Game/` from the **Universal 3D** template | PC | Project opens, console clean ✅ |
| 4 | Create the `Game/Assets` folder tree (section 9 of the brief), under `Assets/_SommyartGT/` so third-party packages never mix with ours | PC | Folders committed with `.meta` files ✅ (empty folders hold a `.gitkeep`) |
| 5 | URP: `URP_PC` and `URP_Mobile` pipeline assets, four quality levels (Low, Medium, High, Ultra) mapped to them; linear colour space; post-processing volume profile | PC | Mapping verified by edit-mode tests ✅. Visual check of switching levels in Play Mode still to do in the Editor window |
| 6 | Packages: Input System (set as active input handling), Cinemachine 3, Splines, Test Framework | PC | Listed in `Packages/manifest.json`, no compile errors ✅ |
| 7 | `SommyartGTControls.inputactions` with action maps `Driving` (Steer, Throttle, Brake, Handbrake, ShiftUp, ShiftDown, Camera, Pause) and `UI`; control schemes Keyboard, Gamepad, Touch; key rebinding saved to PlayerPrefs | PC | Actions, schemes, generated C# class and debug overlay done ✅. Touch bindings come in Milestone 8. Rebinding overrides saved to and loaded from PlayerPrefs by `BindingOverrideStore` ✅ (no rebinding menu yet; that comes with the options screen). Live check with a real gamepad still to do |
| 8 | Bootstrap scene + `Sandbox_Test` scene: flat ground, directional light, sky, reflection probe, a primitive placeholder block clearly labelled as placeholder, Cinemachine camera | PC | Scenes built from code by `ProjectSetup` and added to Build Settings ✅ |
| 9 | Asset import workflow: import rules for FBX/GLB (scale 1 = 1 m, +Z forward), textures (PC vs Android compression), audio (music streamed, SFX decompressed) | PC | `Editor/ImportRules.cs` applies the settings by folder on first import ✅. Tests import generated audio and texture files and check their settings, and import a generated GLB through glTFast 6.22.0 and check 1 unit = 1 m with +Y up and +Z forward ✅. Real Blender 5.3.1 export checked ✅: `Tools/Blender/export_test_model.py` exports a placeholder block as FBX and GLB, and `PipelineExportTests` checks both in world space (1.8 x 1.4 x 4.0 m within 1 cm, base at y = 0, front at +Z, left wheels on -X, separate wheels and COL_Body, FBX import settings) |
| 10 | Edit-mode tests: input asset loads, every action bound in every scheme, quality levels map to the right URP asset | PC | Tests pass in Test Runner ✅ (27 of 27, run through the Unity CLI) |
| 11 | Windows development build from `Game/` | PC | Mono development build in `D:\SommyartGT\Build\Windows_Dev\`, 0 errors ✅. The player opens its window and loads Bootstrap then Sandbox_Test with no errors in the log; nobody has looked at the screen yet. First launch on this PC took about 90 s (low RAM); later launches about 10 s |
| 12 | Update DEVLOG, commit, push (with approval) | Both | DEVLOG updated and committed locally on `milestone-1/unity-project` ✅. Not pushed yet; push and pull request wait for approval |

## Not in Milestone 1

No car, no physics, no track, no menus. Those start in Milestone 2. The sandbox placeholder block is not a vehicle and is not presented as one.

## Risks

- **Flow Music credits**: the free plan shows 24 credits. Seven looping themes with revisions will probably need a paid plan. Decision needed before Milestone 7, not now.
- **Licensed cars**: Mercedes-AMG, Porsche, Nissan, Lamborghini and BMW designs and badges cannot ship without licences. Milestone 2 should use an original fictional car whose proportions are inspired by the class (front-engine GT coupe), with badge-free styling. The brand mockups show real badges; those images stay internal concept references.
- **Mobile split-screen**: rendering two cameras halves mobile frame budget. Investigated separately in Milestone 8.
