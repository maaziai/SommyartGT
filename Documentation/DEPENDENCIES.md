# Dependencies

Exact versions recorded on the developer PC on 2026-12-15 (Milestone 1). glTFast added the same day for GLB import.

## Engine

| Item | Version | Notes |
| --- | --- | --- |
| Unity Editor | 6000.7.0f1 (6.7 LTS), revision ea2b73bb28cf | Installed on C: through Unity Hub; may move to D: later |
| Windows Build Support | IL2CPP and Mono | Dev builds so far use Mono |
| Android Build Support | NDK r27c, SDK platforms 34 / 36 / 37, build-tools 36.0.0, platform-tools 37.0.1, cmdline-tools 21.0, CMake 3.22.1, OpenJDK 17.0.21.1+2 | Installed through Unity Hub |
| iOS Build Support | not installed | Final iOS builds need macOS and Xcode |
| WebGL, Documentation modules | removed | Removed to free space on C: |
| Unity CLI | 1.0.1 (1.3.0 available) | Ships with Unity Hub; not on PATH |
| Licence | Unity Personal | |

## Unity packages (Game/Packages/manifest.json, resolved versions)

| Package | Version | Purpose |
| --- | --- | --- |
| `com.unity.render-pipelines.universal` | 17.7.0 | URP, separate PC and Mobile renderer assets |
| `com.unity.render-pipelines.core` | 17.7.0 | URP dependency |
| `com.unity.inputsystem` | 6.7.0 | Keyboard, gamepad, touch; Active Input Handling = Input System only |
| `com.unity.cinemachine` | 6.7.0 (built-in) | Cinemachine 3 API. The manifest lists 3.1.8 but the Editor resolves the built-in 6.7.0 package |
| `com.unity.splines` | 2.9.2 | Road and racing-line layout |
| `com.unity.cloud.gltfast` | 6.22.0 | Imports .glb/.gltf from Blender (1 unit = 1 m, +Y up, +Z forward) |
| `com.unity.ugui` | 2.7.0 | Menus and HUD (includes TextMeshPro) |
| `com.unity.test-framework` | 1.9.0 | Edit-mode and play-mode tests |
| `com.unity.pipeline` | 1.1.0 | Lets the Unity CLI drive the Editor (tests, builds, scripts) |
| `com.unity.ide.visualstudio` | 2.0.29 | IDE support |
| `com.unity.ide.rider` | 3.0.40 | IDE support |
| `com.unity.collab-proxy` | 2.15.0 | Added by the project template |

Audio Mixer is part of the engine; no package needed.

## Tools

| Tool | Version | Use |
| --- | --- | --- |
| Git | 2.55.0.windows.5 | Source control |
| Git LFS | 3.7.1 | Binary assets |
| Blender | 5.3.1 (build 2026-12-08), `C:\Program Files\Blender Foundation\Blender 5.3` | Modelling, UVs, collision meshes, LODs, GLB/FBX export. `Tools/Blender/export_test_model.py` runs it headless |
| Google Flow | Web (flow.google.com) | Visual references, cinematics |
| Google Flow Music | Web (flowmusic.app) | Original soundtrack |

## Developer PC

| Item | Value |
| --- | --- |
| OS | Windows 11 Pro |
| CPU | Intel Core i5-8350U, 4 cores / 8 threads |
| RAM | 8 GB |
| GPU | Intel UHD Graphics 620 (integrated) |
| C: | about 7.5 GB free of 236 GB (tight) |
| D: | about 404 GB free of 464 GB; repo, UPM cache (D:\UnityCache\upm) and builds live here |

This PC is below a comfortable spec for a 3D racing game: expect slow imports and builds (the first Windows build took about 11 minutes), and check High/Ultra quality on stronger hardware.
