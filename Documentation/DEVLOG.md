# Development log

## 2026-12-14: First Action and Milestone 1 start

- Inspected the environment (see ENVIRONMENT_REPORT.md). Unity and Blender are not available in the cloud workspace; Unity work moves to the developer's Windows PC.
- Confirmed Google Flow and Google Flow Music are reachable and signed in, in the developer's Chrome. Nothing generated yet.
- Repository `maaziai/SommyartGT` was empty. Created branch `milestone-1-foundation`.
- Added repository layout, `.gitignore` for Unity/Blender, `.gitattributes` with LFS rules, README, plan, dependencies, asset pipeline and brand guide.
- Added the six approved brand reference images under `Documentation/References/`.
- Not done yet: Unity project creation, URP, Input System, scenes, tests. See MILESTONE_1_PLAN.md steps 2–12.
- Developer PC connected. Unity Hub, Unity Editor and Blender were not found in the standard install folders. Blender MCP is configured but Blender was not running. Hardware not yet checked.

## 2026-12-15: Milestone 1 Unity project on the developer PC

- Installed Unity 6000.7.0f1 (6.7 LTS) with Windows (IL2CPP, Mono) and Android (SDK, NDK, OpenJDK) support. Removed the WebGL and Documentation modules to free space on C:. Exact versions are in DEPENDENCIES.md.
- Cloned the repository to `D:\SommyartGT` and created branch `milestone-1/unity-project`.
- Created the URP project in `Game/` from the Universal 3D template and removed `Game/.gitkeep`. Packages: Input System 6.7.0 (set as the only active input handling), Cinemachine (built-in 6.7.0, Cinemachine 3 API), Splines 2.9.2, Test Framework 1.9.0.
- Everything we own lives under `Assets/_SommyartGT/`. `Editor/ProjectSetup.cs` rebuilds the folder tree, render settings, quality levels and scenes from code, so the setup can be repeated.
- Rendering: `URP_PC` and `URP_Mobile` pipeline assets; quality levels Low and Medium use URP_Mobile, High and Ultra use URP_PC; Editor default is Medium, Android default Medium; linear colour space; `GlobalPostProcess_Profile` (ACES tonemapping, light bloom, vignette).
- Input: `SommyartGTControls.inputactions` with Driving and UI maps and Keyboard, Gamepad and Touch schemes, plus the generated `SommyartGTControls` C# class and an `InputDebugOverlay` that shows live values.
- Scenes: `Bootstrap` (loads Sandbox_Test) and `Sandbox_Test` (ground, sun, sky, reflection probe, global volume, Cinemachine follow camera, a cube named `PLACEHOLDER_NotAVehicle`, input overlay). Both are in Build Settings.
- Edit-mode tests: 27 of 27 pass, run through the Unity CLI. The first run had 1 failure (the generated wrapper's Dispose calls Object.Destroy in edit mode); fixed in the test.
- Windows development build (Mono) to `D:\SommyartGT\Build\Windows_Dev\`: 0 errors, 0 warnings, 172 MB, about 11 minutes.
- Not done: asset import presets (plan step 9), key rebinding saved to PlayerPrefs, a live gamepad check, the Play Mode visual check of quality switching, Blender version. Nothing pushed yet.

## 2026-12-15 (later): PR #1 review fixes and import rules

- Pushed `milestone-1/unity-project` and opened PR #1. Fixed the CodeRabbit review points:
  - Setup asks to save open scenes before it changes anything. Cancel stops the whole command with nothing changed. Don't Save carries on without saving them, and the open scenes are replaced when the new scene is created. `CreateScenes` reports Completed, Cancelled or PartialWrite, and the regenerate menu item saves assets only when not cancelled. Existing scenes are kept unless "SommyartGT/Setup/Regenerate Baseline Scenes" is used. Both saves are checked, and a partial write is reported without touching Build Settings. Our scenes are merged into Build Settings instead of replacing the list.
  - `InputDebugOverlay` records the last device from action callbacks instead of polling every frame.
  - Tests check UI/Submit is bound for Keyboard and Gamepad.
  - Removed the template's TutorialInfo folder and Readme asset (template boilerplate with a delete button).
- Plan step 9: `Editor/ImportRules.cs` sets import options by folder under `Assets/_SommyartGT`, on first import only. Models: 1 unit = 1 m, Blender axes converted. Textures: PC high-quality compression up to 2048, Android ASTC 6x6 up to 1024, UI as sprites, `_Normal` files as normal maps. Audio: music streams, effects and engines decompress on load. Added glTFast 6.22.0 so GLB/glTF files import.
- Key rebinding: `BindingOverrideStore` saves and loads binding overrides as JSON in PlayerPrefs; the overlay loads them on start.
- Edit-mode tests: 41 of 41 pass. Editor console: 0 errors. Tests cover the audio and texture rules by importing generated files, and import a generated GLB to check metre scale and +Y up / +Z forward. The FBX scale and axis settings are not tested yet (only which paths the rules apply to).

## 2026-12-15 (afternoon): Blender export check

- PR #1 merged into main. Work continues on `milestone-1/blender-export-check`.
- Blender 5.3.1 installed on the PC; recorded in DEPENDENCIES and ENVIRONMENT_REPORT.
- `Tools/Blender/export_test_model.py` runs Blender headless and builds `PLACEHOLDER_TestBlock` (1.8 m wide, 1.4 m tall, 4.0 m long, front on -Y), four separate wheels with hub origins, and `COL_Body`. It exports FBX and GLB to `Art/Vehicles/_PipelineTest/`. These are pipeline checks, not game assets.
- First run: the GLB was right, but the FBX came into Unity facing backwards (front axle at z = -1.3). Unity's Bake Axis Conversion maps Blender +Y to Unity +Z and ignores the exporter's Forward option. Turning off Bake Axis Conversion fixed the direction but left a 180° rotation on every object. Fix: the script turns the model 180° about Z (baked, origins kept) just before the FBX export. ImportRules is unchanged. ASSET_PIPELINE.md explains this.
- Measured in Unity, world space: FBX and GLB both 1.8000 x 1.4000 x 4.0000 m, base at y = 0, front at +Z, left wheels on -X, no rotations on the FBX objects.
- Edit-mode tests: 48 of 48 pass (7 new in `PipelineExportTests`). Editor console: 0 errors.
- Still open: a live gamepad check.

## 2026-12-15 (evening): Milestone 2, first drivable cars

- Work on `milestone-2/first-vehicle`. The person asked to build all remaining milestones without further questions.
- `Tools/Blender/build_car.py` builds five original fictional cars headless in Blender 5.3.1: SGT Vanguard (hero GT, red), SGT EkoR (AWD coupe, blue), SGT Zuma (rear-engine, silver), SGT Harmattan (mid-engine, orange), SGT Naija GT (track car, green). No real brands or shapes are copied. Each has separate wheels (tyre, rim, caliper), body, glass, trim, lights, mirrors, lip and wing spoilers, interior and steering wheel, a convex `COL_Body` hull under 255 triangles and an LOD1 body. About 21k triangles each. Renders in `Documentation/Renders/`.
- `Editor/VehicleFactory.cs` (menu and batch `BatchTasks.BuildVehicles`) turns the GLBs into prefabs: URP Lit materials, WheelColliders at the hubs, convex body collider, LODGroup, camera points, `VehicleSpec` assets with per-car engines, gears and handling, and `Resources/VehicleCatalog`.
- Driving model (`VehicleController`): torque curves, clutch and gearbox (auto or manual, shift gap, kickdown, reverse by holding brake when stopped), limited-slip differential, FWD/RWD/AWD, brake bias, handbrake, speed-sensitive steering with Ackermann, suspension from ride frequency and damping ratio, anti-roll bars, drag, rolling resistance and downforce, ABS, traction control and stability control (each switchable), and impact damage.
- Cameras with Cinemachine 3: chase, far chase, bonnet, bumper and cockpit, switched with C (or gamepad Y). `PlayerVehicleInput` reads the Input System per player and scheme.
- `Scenes/Drive_Test.unity`: 2 km test ground with grid texture, cones, slalom, skidpad, ramp and a wall. Keys: arrows drive, Space handbrake, E/Q shift, M auto/manual, R reset, C camera.
- First full test run: 92 of 100 passed. Fixed: the collision hull's renderer was left on the prefab (now removed), Zuma and Harmattan were geared for 385 to 403 km/h (now about 350), and the turning test wrapped past 180 degrees on a tight circle (now sums yaw each step).
- Final run: edit-mode 79 of 79, play-mode 21 of 21. Every car settles on its suspension, reaches 95 to 112 km/h in 4 s, brakes from there in 22 to 29 m (1.5 to 1.8 g), turns under full lock without rolling, and the Vanguard reverses on a held brake.
- Not yet checked by a person: how the cars feel with a gamepad, and the camera views in motion. The car models are simple and get a detail pass in Milestone 9.

## 2026-12-15 (night): Milestone 3, Lagos Grand Expressway

- Branch `milestone-3/lagos-expressway` (stacked on Milestone 2 until its PR merges).
- `Tools/Blender/build_track.py` builds Track 01 headless: a 3.15 km closed street circuit from 25 control points, 16 m four-lane asphalt with 2.5 m shoulders, Jersey barriers both sides, kerbs, a concrete bridge with pillars over a lagoon, a flyover across a cross road, 134 skyline buildings with lit windows, a start gantry, and a prop list (street lights, palms, billboards, overhead direction signs for Lagos Island/Ikoyi and Lekki/Victoria Island, danfo buses). Everything is original geometry; no real logos.
- The export also writes `LagosGrandExpressway.json`: the racing line every 3 m, an 8-car grid and the prop positions, all in Unity coordinates.
- `Editor/TrackBuilder.cs` (menu SommyartGT > Scenes > Rebuild Lagos Grand Expressway, or `BatchTasks.BuildTrack`) makes `Scenes/Track_LagosGrandExpressway.unity`: URP materials with procedural textures (asphalt with lane lines, concrete, laterite and grass, windows), mesh colliders on road, shoulders, barriers (low-friction physics material), ground, bridge, kerbs and buildings, prop prefabs with real street lamps, billboards showing the SommyartGT key art, the `TrackLayout` racing line, and the hero car on pole.
- `WeatherController`: dry or wet road (glossy asphalt, rain around the camera, 78% tyre grip) and day, sunset or night lighting (street lamps switch on). `WaterSurface` scrolls the lagoon.
- `TrackLayout` answers lap distance, side of the road, direction, curvature and respawn poses for timing, AI and the mini-map.
- Tests: edit-mode 85 of 85 (adds the TrackLayout maths), play-mode 24 of 24. The track test raycasts the racing line every 15 m and found two dips where the spline overshot below street level after the bridge and flyover ramps; the Blender script now clamps the road to ground level. A hero car with a lane-keeping driver drives the lap start, stays on the road and stays upright. Scene tests now swap in an empty scene afterwards so the driving tests never spawn inside the track.

## 2026-12-15 (late night): Milestone 4, racing systems and menus

- Branch `milestone-4/racing-systems` (stacked on Milestone 3).
- `RaceSession` carries the player's choices from the menu into the race (mode, laps, opponents, difficulty, weather, time of day, driver aids, players and their cars).
- `RacerProgress`: distance raced, 24 checkpoints per lap, laps only count when every checkpoint was passed in order (cuts and reversing over the line do not score), lap and best times, wrong-way and off-track detection, automatic respawn at the last checkpoint when upside down, stuck, off track or fallen.
- `AIDriver`: original pure-pursuit driver that looks ahead along the racing line, takes an apex on the inside, brakes for corners from the curvature and its grip, overtakes round slower cars, reverses when stuck, and gets a gentle catch-up boost when far behind. Easy, Medium and Hard set its skill. On the Lagos track an AI laps in about 115 to 128 s (89 to 99 km/h average) without leaving the road.
- `RaceManager`: grid, 3-2-1 countdown, race clock, positions, finishing, results, credits, pause. Modes: Quick Race, Practice, Time Trial, Career and split-screen Multiplayer.
- UI built from code (`UIKit`): HUD with speed in km/h, gear, rev bar, lap, checkpoints, race and lap timers, position, mini-map, aids and damage; pause (resume, reset car, restart, settings, quit); results table; settings (graphics preset, render scale, frame cap, full screen, volumes, driver aids, keyboard rebinding).
- `MainMenu` scene: splash, main menu (Play, Garage, Career Mode, Multiplayer, Settings, Quit), mode select, car select with stat bars, track select with weather and time of day, race prep, plus the garage, customisation, career and multiplayer screens (finished in later milestones). Every button does something.
- Player 2 keyboard scheme (WASD, left Shift handbrake, T/G shift, V camera, P pause).
- Tests: edit-mode 91 of 91 (adds the save system), play-mode 29 of 29. New: a race with 3 AI starts after the countdown and the AI drive away on the road; an AI completes a lap; a teleport cut does not count but a full lap does and ends the 1-lap race with results and credits; the menu test presses each main-menu button and goes from Main Menu through Quick Race, car, track and prep to the grid. The menu test found a crash when the multiplayer screen was built before two player slots existed; fixed.

## 2026-12-15 (late night): Milestone 5, local split-screen

- Branch `milestone-5/split-screen` (stacked on Milestone 4).
- Multiplayer menu: each player picks controls (keyboard arrows, keyboard WASD, gamepad 1, gamepad 2) and a car; the menu warns and blocks the start if both players pick the same controls or a needed gamepad is not connected.
- In the race each player gets half of the screen with their own camera rig (Cinemachine output channels keep the two views apart), their own HUD tagged PLAYER 1 or PLAYER 2, their own camera button and the shared pause. One audio listener follows player 1.
- Fixed: the HUD could start before the race manager had spawned the cars and then show nothing. The race manager now runs first.
- Tests: play-mode adds two split-screen tests (each camera covers its half and follows its own car, both HUD tags show; W/D move only player 2 and Up/Left only player 1). Full run: edit-mode 91 of 91, play-mode 35 of 35.
- Needs a person: two physical gamepads at once. Gamepad bindings are in place but no gamepad was connected here.

## 2026-12-15 (night): Milestone 6, garage, customisation and career

- Branch `milestone-6/garage-career` (stacked on Milestone 5). The garage, customisation and career code landed with the menus in Milestone 4; this milestone adds its tests and notes.
- Save file (`SaveSystem`, JSON in the player's data folder): 15,000 starting credits, SGT Vanguard and SGT EkoR owned, prices 25,000 (Zuma), 60,000 (Harmattan), 90,000 (Naija GT). A corrupt file starts a fresh save instead of crashing (from the Milestone 4 review on, it is recovered from a backup first, and an unreadable copy is kept).
- Garage: buy cars, five upgrades per car (engine +6% power, brakes +8%, tyres +4% grip, suspension +8% stiffness, weight reduction -3% mass per level), three levels each at 4,000, 9,000 and 16,000 credits. Upgrades change the car's physics in races, not just a number.
- Customisation: 12 paint colours, three rim styles, five rim colours, three spoilers, saved per car and shown on the car in the showroom and in races.
- Career: six events on the Lagos track (Island Sprint, Lagoon Bridge Cup, Harmattan Haze, Rainy Season Run, Eko Night Lights, Grand Expressway Final) with rising difficulty, rain and night; each unlocks after enough podium finishes, and career rewards are double.
- Credits: 1st to last place pay out after each race (none in Time Trial, Practice or split-screen Multiplayer; Career pays double); best laps are saved per car.
- Tests: four new menu tests press the real buttons: an engine upgrade spends the right credits and raises the level and power; buying the Zuma with 30,000 credits leaves 5,000; a chosen paint swatch is saved; the second career event is locked on a new save. Full run: edit-mode 91 of 91, play-mode 35 of 35.

## 2026-12-15 (night): Milestone 7, audio

- Branch `milestone-7/audio` (stacked on Milestone 6).
- All sound effects are synthesised in code at start-up (`SynthBank`), so there are no third-party sound files: two engine loops (recorded at 2,500 and 6,000 rpm and crossfaded by rpm and load), tyre squeal from wheel slip, wind at speed, impacts and barrier scrapes, countdown beeps and a menu click.
- `CarAudio` on every car (the player's own car a little louder), 3D positioned so you hear rivals passing. `RaceAudio` adds the countdown, pauses all game sound in the pause menu (menu clicks still play), and asks for race and results music. `MenuAudio` adds menu music and a click on every button.
- Volumes: master, music, engines and effects sliders in Settings (saved). These scale the sources directly rather than through an Audio Mixer asset; one fewer asset to keep in step, same result for the player.
- Music: `MusicPlayer` plays tracks from `Resources/Music/<cue>` (MainMenu, Garage, RaceDay, RaceNight, RaceWet, Results, Victory). **No music has been made yet.** The tracks are to come from Google Flow Music, which needs the person's sign-in and credits; until then the game is silent where music would play and never substitutes anything else.
- Tests: synthesised clips are audible and do not clip; missing music stays silent without errors; in a race every car has car audio and an AI engine's pitch rises from 0.53 at idle to 0.86 at about 5,200 rpm. Full run: edit-mode 91 of 91, play-mode 38 of 38.

## 2026-12-16: Milestone 8, mobile and USB pads

- Branch `milestone-8/mobile` (stacked on Milestone 7).
- On-screen touch controls for single-player races on phones and tablets: steer left/right (or tilt to steer, in Settings), GO, BRAKE, HANDBRAKE, camera and pause. They feed player one's car alongside keyboard and gamepad, and hide themselves on PCs with a mouse.
- Android settings (`SommyartGT/Mobile` menu, `BatchTasks.BuildAndroid`): landscape only, IL2CPP ARM64, Android 8.0+, Low quality preset and 80% render scale on phones. The APK builds: 48 MB at `Build/Android/SommyartGT.apk` (51 minutes on this PC). Not yet run on a real phone.
- The person's USB pads ("Twin USB Gamepad" adapter, two PlayStation-style pads) reach Windows as plain HID joysticks, so the game ignored them. `GenericPadSupport` re-labels the adapter's HID layout as a Gamepad layout (same report bytes), so both pads appear as gamepads for every binding, menu and split-screen slot. Button numbers came from the person pressing each button while `Editor/GamepadProbe` recorded (4 = bottom/A, 1 = top, 5/6 = L2/R2, 10 = START).
- Tests: touch GO + right drives and steers the car (33 km/h after 2 s), BRAKE brakes, pause pauses, no touch buttons on a PC; the recorded pad description and 8-byte reports become two gamepads with the right buttons and stick. Full run: edit-mode 93 of 93, play-mode 40 of 40.
- Still needs a person: a two-player race with the real pads, and a run on an Android phone.

## 2026-12-16: Milestone 9, polish (first part)

- Branch `milestone-9/polish` (stacked on Milestone 8).
- Every car in a race gets `CarEffects`: skid marks (one pooled mesh per car, fading), tyre smoke when sliding, sparks on impacts. The particle material ships through `Resources/Effects/M_ParticleUnlit` so the shader is in builds.
- Camera shake on the player's own crashes (a Cinemachine extension on each camera rig, decaying in about half a second). The Camera shake option is back in Settings now that it does something.
- `BatchTasks.BuildWindows` builds the PC game to `Build/Windows/SommyartGT.exe`.
- Tests: a sideways slide lays skid marks; driving into a wall makes sparks and shakes the camera, and the shake dies away. Full run: edit-mode 93 of 93, play-mode 42 of 42.

## 2026-12-16: Milestone 9, controls guide and visual pass

- After the first play test (racing worked, controls were unclear): a "How to drive" page on the main menu and in the pause menu, with each gamepad button named and given the number printed on generic USB pads, and the keyboard keys for both players read from the live bindings. A controls line sits under the countdown and fades 5 s after GO.
- Look: evening sun (24 degrees, warm), a procedural golden-hour sky, a stronger grade (ACES, bloom 0.85, contrast, warm highlights and cool shadows), clear-coat car paint (URP Complex Lit), brighter car lights and street lamps, a glossier road.
- `VisualQuality` in race scenes: speed lines above 120 km/h from Medium up; motion blur, chromatic fringe and a time-sliced reflection probe that follows player 1's car on High and Ultra.
- Honest limit: lighting and grading help, but the buildings, palms and props are still simple shapes. A real step towards a modern arcade-racer look needs a Blender art pass on the props and cars.
- Tests: edit-mode 93 of 93, play-mode 45 of 45 (the paint test now expects Complex Lit with a clear coat).

## 2026-12-19: Fuller Lagos Grand Expressway

- The Expressway now uses the same building, walkway and verge builders as Victoria Island: three rows of invented city blocks along the lap, glass towers behind the city straight, paved walkways, grass verges, trees and shrubs on both sides. The buildings are made up, not real Lagos addresses.
- The palm prop has one continuous curved trunk and two layers of arching fronds (the old trunk was seven offset cylinders and looked snapped). Both circuits use it.
- New play-mode test: trees and walkways exist, buildings stand beside most of the lap, and no building or tree is on the track.
- Music: five tracks the owner made in Google Flow Music now play in the menu, garage, races and after a win (see `Audio/Music/README.md`). They stream from disk and crossfade back to the start before their own fade-out.
