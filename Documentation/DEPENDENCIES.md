# Dependencies

Versions marked *to confirm* are recorded once installed and verified on the build machine.

## Engine

| Item | Version | Notes |
| --- | --- | --- |
| Unity Editor | 6.7 LTS (6000.7.x), *patch to confirm* | Current LTS at project start |
| Unity modules | Windows Build Support (IL2CPP), Android Build Support (SDK, NDK, OpenJDK), iOS Build Support | iOS final builds need macOS and Xcode |

## Unity packages (installed through Package Manager, versions to confirm)

| Package | Purpose |
| --- | --- |
| `com.unity.render-pipelines.universal` | URP, separate PC and Mobile renderer assets |
| `com.unity.inputsystem` | Keyboard, gamepad, touch; two-player device pairing |
| `com.unity.cinemachine` (3.x) | Chase, bumper, hood and garage cameras |
| `com.unity.splines` | Road and racing-line layout |
| `com.unity.textmeshpro` / uGUI | Menus and HUD (bundled with uGUI in Unity 6) |
| `com.unity.test-framework` | Edit-mode and play-mode tests |

Audio Mixer is part of the engine; no package needed.

## Content tools

| Tool | Version | Use |
| --- | --- | --- |
| Blender | *to confirm* | Modelling, UVs, collision meshes, LODs, GLB/FBX export |
| Google Flow | Web (flow.google.com) | Visual references, cinematics |
| Google Flow Music | Web (flowmusic.app) | Original soundtrack |
| Git LFS | any current | Binary assets |
