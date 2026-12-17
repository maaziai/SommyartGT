using System.IO;
using SommyartGT.Audio;
using SommyartGT.Core;
using SommyartGT.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Builds Scenes/MainMenu.unity: a showroom stage (floor, turntable, lights, camera) behind
    /// the menu UI, with the brand logo and key art copied in from Documentation/References.
    /// Also points the Bootstrap scene at the main menu.
    /// </summary>
    public static class FrontendBuilder
    {
        public const string ScenePath = ProjectSetup.ScenesDir + "/MainMenu.unity";
        public const string UiArtDir = ProjectSetup.Root + "/Art/UI";

        [MenuItem("SommyartGT/Scenes/Rebuild Main Menu")]
        public static string Build()
        {
            Texture2D logo = CopyReference("logo-primary.png", "T_UI_Logo.png");
            Texture2D keyArt = CopyReference("key-art-banner.png", "T_UI_KeyArt.png");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneKit.AddSunSkyAndVolume(new Vector3(35f, -140f, 0f), 0.6f, new Color(0.9f, 0.92f, 1f));
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.2f);

            // Showroom floor and stand.
            Material floorMat = MaterialLibrary.Lit(ProjectSetup.MaterialsDir + "/M_ShowroomFloor.mat", new Color(0.05f, 0.05f, 0.06f), 0.2f, 0.85f);
            Material standMat = MaterialLibrary.Lit(ProjectSetup.MaterialsDir + "/M_ShowroomStand.mat", new Color(0.12f, 0.12f, 0.13f), 0.8f, 0.6f);
            Material ringMat = MaterialLibrary.Lit(ProjectSetup.MaterialsDir + "/M_ShowroomRing.mat", new Color(0.78f, 0.06f, 0.09f), 0f, 0.5f,
                emission: new Color(0.78f, 0.06f, 0.09f) * 2.5f);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(6f, 1f, 6f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            GameObject stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stand.name = "Stand";
            stand.transform.localScale = new Vector3(6.4f, 0.02f, 6.4f);
            stand.transform.position = new Vector3(0f, 0.01f, 0f);
            stand.GetComponent<Renderer>().sharedMaterial = standMat;
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring";
            ring.transform.localScale = new Vector3(6.6f, 0.008f, 6.6f);
            ring.GetComponent<Renderer>().sharedMaterial = ringMat;
            Object.DestroyImmediate(ring.GetComponent<Collider>());

            var turntable = new GameObject("Turntable").transform;
            turntable.position = new Vector3(0f, 0.03f, 0f);
            turntable.rotation = Quaternion.Euler(0f, 210f, 0f);
            var showroom = turntable.gameObject.AddComponent<Showroom>();
            showroom.turntable = turntable;

            // Studio lights.
            AddLight("Key", new Vector3(4f, 5f, -3f), new Color(1f, 0.95f, 0.9f), 60f);
            AddLight("Rim", new Vector3(-4f, 3f, 4f), new Color(0.75f, 0.85f, 1f), 40f);
            AddLight("Red", new Vector3(0f, 1.2f, -5f), new Color(1f, 0.2f, 0.2f), 18f);

            // Camera framed so the car sits right of the menu panel.
            Camera cam = SceneKit.AddMainCamera(new Vector3(-1.3f, 1.55f, -6.6f));
            cam.transform.LookAt(new Vector3(-2.3f, 0.55f, 0f));
            cam.fieldOfView = 38f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.04f);

            var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
            menu.gameObject.AddComponent<MenuAudio>();
            menu.showroom = showroom;
            menu.logo = logo;
            menu.keyArt = keyArt;

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved) return "Frontend: FAILED to save scene";
            DriveTestSceneBuilder.AddToBuildSettings(ScenePath);
            string boot = PointBootstrapAtMenu();
            return boot == null ? $"Frontend: {ScenePath} saved" : $"Frontend: FAILED, {boot}";
        }

        private static void AddLight(string name, Vector3 position, Color colour, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 14f;
            l.color = colour;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.transform.position = position;
        }

        private static Texture2D CopyReference(string source, string target)
        {
            string from = Path.Combine(Path.GetDirectoryName(Application.dataPath), "..", "Documentation", "References", source);
            string to = $"{UiArtDir}/{target}";
            if (!File.Exists(from)) return AssetDatabase.LoadAssetAtPath<Texture2D>(to);
            Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Application.dataPath), UiArtDir));
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), to);
            if (!File.Exists(full)) File.Copy(from, full);
            AssetDatabase.ImportAsset(to);
            var importer = (TextureImporter)AssetImporter.GetAtPath(to);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(to);
        }

        /// <summary>The Bootstrap scene loads the main menu first.</summary>
        /// <returns>Null when done, else what went wrong.</returns>
        private static string PointBootstrapAtMenu()
        {
            Scene boot = EditorSceneManager.OpenScene(ProjectSetup.BootstrapScenePath, OpenSceneMode.Additive);
            int loaders = 0;
            foreach (GameObject root in boot.GetRootGameObjects())
            {
                foreach (SceneLoader loader in root.GetComponentsInChildren<SceneLoader>(true))
                {
                    var so = new SerializedObject(loader);
                    so.FindProperty("sceneToLoad").stringValue = SceneFlow.MainMenuScene;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    loaders++;
                }
            }
            bool saved = loaders > 0 && EditorSceneManager.SaveScene(boot);
            EditorSceneManager.CloseScene(boot, true);
            if (loaders == 0) return "Bootstrap scene has no SceneLoader, so the game would not reach the menu";
            if (!saved) return "could not save the Bootstrap scene";
            // Bootstrap must be the enabled first scene, and the menu it loads must be in the build.
            ProjectSetup.MergeIntoBuildSettings(ProjectSetup.BootstrapScenePath);
            DriveTestSceneBuilder.AddToBuildSettings(ScenePath);
            return null;
        }
    }
}
