using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// The game's look: a bright, hazy Lagos afternoon, a clear colour grade with light bloom, and
    /// clear-coated car paint. Everything is made from code so a rebuild reproduces it.
    /// Costly effects (motion blur, the moving reflection probe) are switched at runtime by
    /// VisualQuality according to the graphics setting.
    /// </summary>
    public static class VisualStyle
    {
        public const string SkyPath = "Assets/_SommyartGT/Art/Materials/Environment/M_Sky_GoldenHour.mat";

        /// <summary>Afternoon sun, slightly warm against a blue sky.</summary>
        public static readonly Vector3 SunEuler = new Vector3(42f, -60f, 0f);
        public static readonly Color SunColour = new Color(1f, 0.94f, 0.83f);
        public const float SunIntensity = 2.1f;
        public const float DayAmbient = SommyartGT.Environment.WeatherController.DayAmbient;
        public static readonly Color FogColour = new Color(0.71f, 0.79f, 0.87f);

        public static Material Sky()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SkyPath));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("Skybox/Procedural")) { name = "M_Sky_GoldenHour" };
            mat.SetFloat("_SunDisk", 2f);                 // high quality sun disk
            mat.SetFloat("_SunSize", 0.05f);
            mat.SetFloat("_SunSizeConvergence", 4f);
            mat.SetFloat("_AtmosphereThickness", 1.0f);
            mat.SetColor("_SkyTint", new Color(0.5f, 0.53f, 0.6f));
            mat.SetColor("_GroundColor", new Color(0.42f, 0.37f, 0.31f));
            mat.SetFloat("_Exposure", 1.2f);
            if (created) AssetDatabase.CreateAsset(mat, SkyPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Rewrites the shared post-processing profile with the racing grade.</summary>
        public static void ApplyPostProcess()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProjectSetup.VolumeProfilePath);
            if (profile == null) throw new System.InvalidOperationException($"Missing {ProjectSetup.VolumeProfilePath}; run project setup first");

            Get<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);

            var bloom = Get<Bloom>(profile);
            bloom.intensity.Override(0.32f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.84f));
            bloom.highQualityFiltering.Override(false);

            var colour = Get<ColorAdjustments>(profile);
            colour.postExposure.Override(0.05f);
            colour.contrast.Override(9f);
            colour.saturation.Override(16f);

            Get<WhiteBalance>(profile).temperature.Override(6f);

            var smh = Get<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(1.01f, 1.0f, 0.99f, 0.02f));     // open shadows: the blue sky already cools them
            smh.highlights.Override(new Vector4(1.04f, 1.0f, 0.95f, 0f));   // warm highlights

            var vignette = Get<Vignette>(profile);
            vignette.intensity.Override(0.14f);
            vignette.smoothness.Override(0.45f);

            var blur = Get<MotionBlur>(profile);
            blur.mode.Override(MotionBlurMode.CameraOnly);
            blur.quality.Override(MotionBlurQuality.Low);
            blur.intensity.Override(0.3f);
            blur.clamp.Override(0.04f);

            Get<ChromaticAberration>(profile).intensity.Override(0.025f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T existing)) { existing.active = true; return existing; }
            T c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        /// <summary>
        /// Turns a car paint material into URP Complex Lit with a glossy clear coat over the colour,
        /// the layered look of real automotive paint.
        /// </summary>
        public static void ClearCoat(Material paint)
        {
            Shader complex = Shader.Find("Universal Render Pipeline/Complex Lit");
            if (complex == null) return;
            if (paint.shader != complex) paint.shader = complex;
            paint.SetFloat("_ClearCoat", 1f);
            paint.EnableKeyword("_CLEARCOAT");
            paint.SetFloat("_ClearCoatMask", 1f);
            paint.SetFloat("_ClearCoatSmoothness", 0.96f);
            paint.SetFloat("_Metallic", 0.45f);
            paint.SetFloat("_Smoothness", 0.8f);
            EditorUtility.SetDirty(paint);
        }
    }
}
