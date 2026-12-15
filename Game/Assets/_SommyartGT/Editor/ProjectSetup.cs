using System.Collections.Generic;
using System.IO;
using SommyartGT.Controls;
using SommyartGT.Core;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Milestone 1 project setup. Each step is safe to run again: it rebuilds the
    /// SommyartGT settings and folders from code so the setup is reviewable. Existing
    /// scenes are kept; use "Regenerate Baseline Scenes" to rebuild them.
    /// </summary>
    public enum SceneSetupOutcome
    {
        Completed,
        Cancelled,
        PartialWrite
    }

    public static class ProjectSetup
    {
        public const string Root = "Assets/_SommyartGT";
        public const string SettingsDir = Root + "/Settings";
        public const string ScenesDir = Root + "/Scenes";
        public const string MaterialsDir = Root + "/Materials";
        public const string UrpPcPath = SettingsDir + "/URP_PC.asset";
        public const string UrpMobilePath = SettingsDir + "/URP_Mobile.asset";
        public const string VolumeProfilePath = SettingsDir + "/GlobalPostProcess_Profile.asset";
        public const string InputActionsPath = SettingsDir + "/Input/SommyartGTControls.inputactions";
        public const string WrapperPath = Root + "/Scripts/Input/SommyartGTControls.cs";
        public const string BootstrapScenePath = ScenesDir + "/Bootstrap.unity";
        public const string SandboxScenePath = ScenesDir + "/Sandbox_Test.unity";

        private static readonly string[] Folders =
        {
            "Art/Vehicles", "Art/Environments", "Art/Buildings", "Art/Roads", "Art/UI", "Art/Textures",
            "Audio/Music", "Audio/Engines", "Audio/Environment", "Audio/Effects",
            "Animations", "Materials", "Prefabs", "Scenes",
            "Scripts/Core", "Scripts/Vehicles", "Scripts/Physics", "Scripts/Cameras", "Scripts/Input",
            "Scripts/AI", "Scripts/Racing", "Scripts/Multiplayer", "Scripts/UI", "Scripts/Audio",
            "Scripts/Environment", "Scripts/SaveSystem",
            "Settings", "Settings/Input", "Resources"
        };

        [MenuItem("SommyartGT/Setup/Run Milestone 1 Setup")]
        public static string RunAll()
        {
            // Setup ends by creating scenes, which replaces the open ones. Ask before changing anything.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return "Setup cancelled: nothing was changed";
            }

            var log = new List<string>();
            log.Add(CreateFolders());
            log.Add(SetupInputWrapper());
            log.Add(SetupRendering());
            log.Add(SetupQualityLevels());
            log.Add(SetupPlayerSettings());
            CreateScenes(out string scenes, askToSave: false);
            log.Add(scenes);
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        public static string CreateFolders()
        {
            foreach (string folder in Folders)
            {
                string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), Root, folder);
                Directory.CreateDirectory(full);
                // Git does not keep empty folders; a .gitkeep keeps the tree (Unity ignores dot files).
                if (Directory.GetFileSystemEntries(full).Length == 0)
                {
                    File.WriteAllText(Path.Combine(full, ".gitkeep"), string.Empty);
                }
            }
            AssetDatabase.Refresh();
            return $"Folders: {Folders.Length} ensured under {Root}";
        }

        public static string SetupInputWrapper()
        {
            var importer = AssetImporter.GetAtPath(InputActionsPath);
            if (importer == null) return $"Input: no asset at {InputActionsPath}";
            var so = new SerializedObject(importer);
            so.FindProperty("m_GenerateWrapperCode").boolValue = true;
            so.FindProperty("m_WrapperCodePath").stringValue = WrapperPath;
            so.FindProperty("m_WrapperClassName").stringValue = "SommyartGTControls";
            so.FindProperty("m_WrapperCodeNamespace").stringValue = "SommyartGT.Controls";
            so.ApplyModifiedPropertiesWithoutUndo();
            importer.SaveAndReimport();
            return $"Input: wrapper generation enabled -> {WrapperPath}";
        }

        public static string SetupRendering()
        {
            var pc = CopyPipeline("Assets/Settings/PC_RPAsset.asset", "Assets/Settings/PC_Renderer.asset",
                UrpPcPath, SettingsDir + "/URP_PC_Renderer.asset");
            var mobile = CopyPipeline("Assets/Settings/Mobile_RPAsset.asset", "Assets/Settings/Mobile_Renderer.asset",
                UrpMobilePath, SettingsDir + "/URP_Mobile_Renderer.asset");

            GraphicsSettings.defaultRenderPipeline = pc;
            CreateVolumeProfile();
            return $"Rendering: {pc.name}, {mobile.name}, default pipeline {GraphicsSettings.defaultRenderPipeline.name}";
        }

        private static UniversalRenderPipelineAsset CopyPipeline(string srcAsset, string srcRenderer, string dstAsset, string dstRenderer)
        {
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(dstAsset) == null)
            {
                AssetDatabase.CopyAsset(srcAsset, dstAsset);
            }
            if (AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(dstRenderer) == null)
            {
                AssetDatabase.CopyAsset(srcRenderer, dstRenderer);
            }

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(dstAsset);
            var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(dstRenderer);
            var so = new SerializedObject(asset);
            var list = so.FindProperty("m_RendererDataList");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            so.FindProperty("m_DefaultRendererIndex").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static VolumeProfile CreateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null) return profile;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.4f);
            bloom.threshold.Override(1.1f);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0f);
            color.saturation.Override(5f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.2f);

            foreach (VolumeComponent component in profile.components)
            {
                component.name = component.GetType().Name;
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        public static string SetupQualityLevels()
        {
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPcPath);
            var mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpMobilePath);

            var qualityAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            var so = new SerializedObject(qualityAsset);
            var levels = so.FindProperty("m_QualitySettings");
            levels.arraySize = 4;

            string[] names = { "Low", "Medium", "High", "Ultra" };
            RenderPipelineAsset[] pipelines = { mobile, mobile, pc, pc };
            float[] lodBias = { 0.5f, 1f, 1.5f, 2f };
            int[] textureLimit = { 1, 0, 0, 0 };

            for (int i = 0; i < 4; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = names[i];
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipelines[i];
                level.FindPropertyRelative("lodBias").floatValue = lodBias[i];
                var mip = level.FindPropertyRelative("globalTextureMipmapLimit");
                if (mip != null) mip.intValue = textureLimit[i];
                var excluded = level.FindPropertyRelative("excludedTargetPlatforms");
                if (excluded != null) excluded.arraySize = 0;
            }

            // Default per platform: PC builds start on High, mobile on Medium.
            var defaults = so.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < defaults.arraySize; i++)
            {
                var pair = defaults.GetArrayElementAtIndex(i);
                string platform = pair.FindPropertyRelative("first").stringValue;
                bool isMobile = platform == "Android" || platform == "iPhone" || platform == "WebGL";
                pair.FindPropertyRelative("second").intValue = isMobile ? 1 : 2;
            }

            // This development PC (Intel UHD 620, 8 GB) works in the Editor at Medium.
            so.FindProperty("m_CurrentQuality").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(1, true);
            return $"Quality: {string.Join(", ", QualitySettings.names)}; current {QualitySettings.names[QualitySettings.GetQualityLevel()]}";
        }

        public static string SetupPlayerSettings()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.productName = "SommyartGT";

            // 1 = Input System package only (the old Input Manager is off). Takes effect after an Editor restart.
            var projectSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0];
            var so = new SerializedObject(projectSettings);
            so.FindProperty("activeInputHandler").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            return $"Player: colour space {PlayerSettings.colorSpace}, active input handling = Input System";
        }

        [MenuItem("SommyartGT/Setup/Regenerate Baseline Scenes")]
        public static void RegenerateBaselineScenes()
        {
            SceneSetupOutcome outcome = CreateScenes(out string message, regenerate: true);
            Debug.Log(message);
            if (outcome != SceneSetupOutcome.Cancelled)
            {
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>
        /// Creates Bootstrap and Sandbox_Test if they are missing. Existing scenes are kept
        /// unless <paramref name="regenerate"/> is true (the "Regenerate Baseline Scenes" menu item).
        /// Our two scenes are merged into Build Settings; other scenes there are kept.
        /// </summary>
        public static SceneSetupOutcome CreateScenes(out string message, bool regenerate = false, bool askToSave = true)
        {
            // Creating a scene replaces the open ones, so let the user save their work first.
            if (askToSave && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                message = "Scenes: cancelled, nothing changed";
                return SceneSetupOutcome.Cancelled;
            }

            var notes = new List<string>();
            bool bootstrapOk = EnsureScene(BootstrapScenePath, regenerate, CreateBootstrapScene, notes);
            bool sandboxOk = EnsureScene(SandboxScenePath, regenerate, CreateSandboxScene, notes);

            if (!bootstrapOk || !sandboxOk)
            {
                message = $"Scenes: PARTIAL WRITE, Build Settings left unchanged ({string.Join("; ", notes)})";
                return SceneSetupOutcome.PartialWrite;
            }

            MergeIntoBuildSettings(BootstrapScenePath, SandboxScenePath);
            message = $"Scenes: {string.Join("; ", notes)}; both in Build Settings";
            return SceneSetupOutcome.Completed;
        }

        private static bool EnsureScene(string path, bool regenerate, System.Func<bool> create, List<string> notes)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
            if (exists && !regenerate)
            {
                notes.Add($"{path} kept");
                return true;
            }

            bool saved = create();
            notes.Add(saved ? $"{path} {(exists ? "regenerated" : "created")}" : $"{path} FAILED to save");
            return saved;
        }

        /// <summary>
        /// Puts our scenes first (Bootstrap must be index 0 to start the game) and keeps
        /// every other scene already listed, in its existing order.
        /// </summary>
        public static void MergeIntoBuildSettings(params string[] ourScenes)
        {
            var merged = new List<EditorBuildSettingsScene>();
            foreach (string path in ourScenes)
            {
                merged.Add(new EditorBuildSettingsScene(path, true));
            }
            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (System.Array.IndexOf(ourScenes, existing.path) < 0)
                {
                    merged.Add(existing);
                }
            }
            EditorBuildSettings.scenes = merged.ToArray();
        }

        private static bool CreateBootstrapScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootstrap = new GameObject("Bootstrap");
            bootstrap.AddComponent<SceneLoader>();
            return EditorSceneManager.SaveScene(scene, BootstrapScenePath);
        }

        private static bool CreateSandboxScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Sun
            var sunGo = new GameObject("Directional Light");
            sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.shadows = LightShadows.Soft;
            sunGo.AddComponent<UniversalAdditionalLightData>();

            // Sky and ambient
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;

            // Ground
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = LitMaterial("Sandbox_Ground", new Color(0.35f, 0.36f, 0.38f));

            // Placeholder block: not a vehicle, only something for the camera to look at.
            var placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placeholder.name = "PLACEHOLDER_NotAVehicle";
            placeholder.transform.position = new Vector3(0f, 0.75f, 0f);
            placeholder.transform.localScale = new Vector3(2f, 1.5f, 4.5f);
            placeholder.GetComponent<MeshRenderer>().sharedMaterial = LitMaterial("Placeholder_Orange", new Color(1f, 0.45f, 0.05f));

            // Reflection probe, refreshed once on load so nothing has to be baked yet.
            var probeGo = new GameObject("Reflection Probe");
            probeGo.transform.position = new Vector3(0f, 2f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(100f, 30f, 100f);

            // Post-processing
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);

            // Camera with Cinemachine
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0f, 3.5f, -9f);
            cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<CinemachineBrain>();

            var vcamGo = new GameObject("CM Sandbox Camera");
            vcamGo.transform.position = new Vector3(0f, 3.5f, -9f);
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Follow = placeholder.transform;
            vcam.LookAt = placeholder.transform;
            vcamGo.AddComponent<CinemachineFollow>().FollowOffset = new Vector3(0f, 3f, -9f);
            vcamGo.AddComponent<CinemachineRotationComposer>();

            // Input debug overlay
            new GameObject("InputDebugOverlay").AddComponent<InputDebugOverlay>();

            return EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static Material LitMaterial(string name, Color color)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material; // keep any changes made to an existing material

            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
