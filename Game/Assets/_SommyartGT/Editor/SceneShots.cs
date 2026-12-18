using System.IO;
using SommyartGT.Racing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Renders still images of scenes from the editor (also in batch mode) into
    /// Documentation/Renders, so progress can be seen without opening Unity.
    /// </summary>
    public static class SceneShots
    {
        public static string RendersDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Documentation", "Renders"));

        /// <summary>Views along the Lagos racing line: grid, bridge, flyover and skyline.</summary>
        public static string Track() => Track(TrackBuilder.ScenePath, "Lagos") + "; " + Track(TrackBuilder.ViScenePath, "VictoriaIsland");

        public static string Track(string scenePath, string prefix)
        {
            EditorSceneManager.OpenScene(scenePath);
            DynamicGI.UpdateEnvironment();
            var track = Object.FindAnyObjectByType<TrackLayout>();
            track.Build();
            Object.DestroyImmediate(Shoot(Vector3.up * 50f, Quaternion.identity, 60f));   // warm-up: lets the sky lighting settle
            float[] at = { 0.0f, 0.18f, 0.37f, 0.55f, 0.74f, 0.9f };
            int n = 0;
            foreach (float f in at)
            {
                float d = f * track.Length;
                Vector3 p = track.PointAt(d - 25f) + Vector3.up * 4.5f + Vector3.Cross(Vector3.up, track.DirectionAt(d)) * -3f;
                Vector3 look = track.PointAt(d + 30f) + Vector3.up * 1.5f;
                Save(Shoot(p, Quaternion.LookRotation(look - p), 62f), $"{prefix}_{n++}.png");
            }
            // High overview of the whole circuit.
            Bounds b = new Bounds(track.centre[0], Vector3.zero);
            foreach (Vector3 c in track.centre) b.Encapsulate(c);
            Vector3 eye = b.center + new Vector3(-b.extents.x * 0.6f, Mathf.Max(b.extents.x, b.extents.z) * 1.1f, -b.extents.z * 1.3f);
            Save(Shoot(eye, Quaternion.LookRotation(b.center - eye), 50f, 3500f), $"{prefix}_Overview.png");
            return $"Shots: {n + 1} {prefix} images in {RendersDir}";
        }

        public static Texture2D Shoot(Vector3 position, Quaternion rotation, float fov, float far = 2500f, int w = 1280, int h = 720)
        {
            var go = new GameObject("ShotCamera");
            var cam = go.AddComponent<Camera>();
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            cam.transform.SetPositionAndRotation(position, rotation);
            cam.fieldOfView = fov;
            cam.farClipPlane = far;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
            return tex;
        }

        public static void Save(Texture2D tex, string file)
        {
            Directory.CreateDirectory(RendersDir);
            File.WriteAllBytes(Path.Combine(RendersDir, file), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
