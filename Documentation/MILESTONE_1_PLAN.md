# Milestone 1: Project Foundation

Goal: a clean Unity project that opens without errors, renders through URP on PC and mobile quality tiers, reads keyboard, gamepad and touch input, and has a test scene plus a documented asset-import path.

## Steps

| # | Step | Where | Done when |
| --- | --- | --- | --- |
| 1 | Repository layout, `.gitignore`, `.gitattributes` (LFS), docs | Cloud | Committed on `milestone-1-foundation` ✅ |
| 2 | Check Unity Hub, Unity 6.7 LTS, Blender and hardware on the PC | PC | Versions written into DEPENDENCIES.md |
| 3 | Create the Unity project in `Game/` from the **Universal 3D** template | PC | Project opens, console clean |
| 4 | Create the `Game/Assets` folder tree (section 9 of the brief), under `Assets/_SommyartGT/` so third-party packages never mix with ours | PC | Folders committed with `.meta` files |
| 5 | URP: `URP_PC` and `URP_Mobile` pipeline assets, four quality levels (Low, Medium, High, Ultra) mapped to them; linear colour space; post-processing volume profile | PC | Switching quality level in Play Mode changes renderer |
| 6 | Packages: Input System (set as active input handling), Cinemachine 3, Splines, Test Framework | PC | Listed in `Packages/manifest.json`, no compile errors |
| 7 | `SommyartGTControls.inputactions` with action maps `Driving` (Steer, Throttle, Brake, Handbrake, ShiftUp, ShiftDown, Camera, Pause) and `UI`; control schemes Keyboard, Gamepad, Touch; key rebinding saved to PlayerPrefs | PC | Debug overlay shows live values from keyboard and a gamepad |
| 8 | Bootstrap scene + `Sandbox_Test` scene: flat ground, directional light, sky, reflection probe, a primitive placeholder block clearly labelled as placeholder, Cinemachine camera | PC | Enters Play Mode with no errors |
| 9 | Asset import workflow: import presets for FBX/GLB (scale 1 = 1 m, +Z forward), textures (PC vs Android compression), audio (music streamed, SFX decompressed) | PC | One test GLB from Blender imports at correct scale and orientation |
| 10 | Edit-mode tests: input asset loads, every action bound in every scheme, quality levels map to the right URP asset | PC | Tests pass in Test Runner |
| 11 | Windows development build from `Game/` | PC | Build launches and shows the sandbox scene |
| 12 | Update DEVLOG, commit, push (with approval) | Both | Pushed branch, pull request opened |

## Not in Milestone 1

No car, no physics, no track, no menus. Those start in Milestone 2. The sandbox placeholder block is not a vehicle and is not presented as one.

## Risks

- **Flow Music credits**: the free plan shows 24 credits. Seven looping themes with revisions will probably need a paid plan. Decision needed before Milestone 7, not now.
- **Licensed cars**: Mercedes-AMG, Porsche, Nissan, Lamborghini and BMW designs and badges cannot ship without licences. Milestone 2 should use an original fictional car whose proportions are inspired by the class (front-engine GT coupe), with badge-free styling. The brand mockups show real badges; those images stay internal concept references.
- **Mobile split-screen**: rendering two cameras halves mobile frame budget. Investigated separately in Milestone 8.
