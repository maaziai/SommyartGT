using System.IO;
using SommyartGT.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Builds the Drive_Test scene: a large flat test area with a grid, cones, a slalom, a
    /// skid-pad ring, a ramp and a wall, and the hero car ready to drive. Used to tune handling.
    /// </summary>
    public static class DriveTestSceneBuilder
    {
        public const string ScenePath = ProjectSetup.ScenesDir + "/Drive_Test.unity";
        public const string GridTexturePath = ProjectSetup.Root + "/Art/Textures/T_TestGrid_BaseColor.png";

        [MenuItem("SommyartGT/Scenes/Rebuild Drive Test Scene")]
        public static string Build()
        {
            // Let the user save (or keep) unsaved scene edits before the open scenes are replaced.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return "Drive_Test: cancelled, open scenes kept";
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneKit.AddSunSkyAndVolume(new Vector3(48f, -35f, 0f));

            Texture2D grid = EnsureGridTexture();
            Material groundMat = MaterialLibrary.Lit(ProjectSetup.MaterialsDir + "/M_TestGround.mat", Color.white, 0f, 0.25f,
                baseMap: grid, tiling: new Vector2(200f, 200f));
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(200f, 1f, 200f);   // 2 km square
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
            ground.isStatic = true;

            Material cone = MaterialLibrary.Lit(ProjectSetup.MaterialsDir + "/M_Cone.mat", new Color(1f, 0.4f, 0.02f), 0f, 0.4f);
            Material concrete = MaterialLibrary.Lit(ProjectSetup.MaterialsDir + "/M_Concrete.mat", new Color(0.62f, 0.62f, 0.6f), 0f, 0.2f);
            var props = new GameObject("TestProps").transform;

            // Slalom: cones every 18 m straight ahead.
            for (int i = 0; i < 10; i++) Cone(props, new Vector3(0f, 0f, 60f + i * 18f), cone);
            // Braking zone markers at 100 m.
            for (int i = -3; i <= 3; i++) Cone(props, new Vector3(i * 2.5f + 30f, 0f, 260f), cone);
            // Skid pad: a ring of cones, 40 m radius.
            for (int i = 0; i < 36; i++)
            {
                float a = i * 10f * Mathf.Deg2Rad;
                Cone(props, new Vector3(-120f + Mathf.Cos(a) * 40f, 0f, 120f + Mathf.Sin(a) * 40f), cone);
            }
            // A ramp and a wall to test suspension and impacts.
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "Ramp";
            ramp.transform.SetParent(props);
            ramp.transform.SetPositionAndRotation(new Vector3(60f, 0.6f, 120f), Quaternion.Euler(-8f, 0f, 0f));
            ramp.transform.localScale = new Vector3(8f, 0.6f, 14f);
            ramp.GetComponent<Renderer>().sharedMaterial = concrete;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "ImpactWall";
            wall.transform.SetParent(props);
            wall.transform.position = new Vector3(120f, 1f, 200f);
            wall.transform.localScale = new Vector3(30f, 2f, 1f);
            wall.GetComponent<Renderer>().sharedMaterial = concrete;

            // Hero car.
            var catalog = AssetDatabase.LoadAssetAtPath<VehicleCatalog>(VehicleFactory.CatalogPath);
            GameObject carPrefab = catalog != null && catalog.cars.Length > 0 ? catalog.cars[0].prefab : null;
            if (carPrefab == null) throw new System.InvalidOperationException("Drive_Test: no car prefab; run SommyartGT/Vehicles/Build All first");
            var car = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
            car.transform.position = new Vector3(0f, 0.3f, 0f);

            Camera cam = SceneKit.AddMainCamera(new Vector3(0f, 3f, -8f));
            var session = new GameObject("DriveTestSession").AddComponent<DriveTestSession>();
            session.car = car.GetComponent<VehicleController>();
            session.outputCamera = cam;

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            ProjectSetup.MergeIntoBuildSettings(ProjectSetup.BootstrapScenePath);
            AddToBuildSettings(ScenePath);
            if (!saved) throw new System.IO.IOException($"Drive_Test: could not save {ScenePath}");
            return $"Drive_Test: saved {ScenePath}";
        }

        private static void Cone(Transform parent, Vector3 pos, Material mat)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.name = "Cone";
            c.transform.SetParent(parent);
            c.transform.position = pos + Vector3.up * 0.35f;
            c.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
            c.GetComponent<Renderer>().sharedMaterial = mat;
            var rb = c.AddComponent<Rigidbody>();
            rb.mass = 4f;
        }

        public static void AddToBuildSettings(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int i = scenes.FindIndex(s => s.path == path);
            // A scene the game loads by name must be enabled, even if it was listed but switched off.
            if (i < 0) scenes.Add(new EditorBuildSettingsScene(path, true));
            else if (!scenes[i].enabled) scenes[i] = new EditorBuildSettingsScene(path, true);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static Texture2D EnsureGridTexture()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(GridTexturePath);
            if (existing != null) return existing;
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, true);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool major = x < 3 || y < 3;
                    bool minor = x % 64 < 1 || y % 64 < 1;
                    float v = major ? 0.85f : minor ? 0.55f : 0.32f + 0.02f * Mathf.PerlinNoise(x * 0.1f, y * 0.1f);
                    tex.SetPixel(x, y, new Color(v, v, v * 1.02f));
                }
            }
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Path.GetDirectoryName(Application.dataPath), GridTexturePath)));
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath), GridTexturePath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(GridTexturePath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(GridTexturePath);
        }
    }

    /// <summary>Common scene pieces: sun, sky, reflection probe, post-processing, main camera.</summary>
    public static class SceneKit
    {
        public static Light AddSunSkyAndVolume(Vector3 sunEuler, float intensity = 1.6f, Color? colour = null)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.rotation = Quaternion.Euler(sunEuler);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = intensity;
            sun.color = colour ?? new Color(1f, 0.94f, 0.84f);
            sun.shadows = LightShadows.Soft;
            sunGo.AddComponent<UniversalAdditionalLightData>();

            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 250f;
            RenderSettings.fogEndDistance = 1400f;
            RenderSettings.fogColor = new Color(0.72f, 0.76f, 0.80f);

            var probeGo = new GameObject("Reflection Probe");
            probeGo.transform.position = new Vector3(0f, 5f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(2000f, 200f, 2000f);
            probe.resolution = 128;

            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProjectSetup.VolumeProfilePath);
            return sun;
        }

        public static Camera AddMainCamera(Vector3 position)
        {
            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.transform.position = position;
            var cam = cameraGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1500f;
            cameraGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            cameraGo.AddComponent<AudioListener>();
            return cam;
        }
    }
}
