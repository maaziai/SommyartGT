using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SommyartGT.Core
{
    /// <summary>
    /// Player options kept in PlayerPrefs: graphics preset (Low, Medium, High, Ultra), resolution
    /// scale, frame cap, fullscreen, volumes, speed units shown, camera shake and default camera.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameSettings
    {
        public static readonly string[] QualityNames = { "Low", "Medium", "High", "Ultra" };
        public static readonly int[] FrameCaps = { 30, 60, 120, 0 };

        public static int Quality { get => PlayerPrefs.GetInt("sgt.quality", DefaultQuality); set => Set("sgt.quality", value); }
        public static float RenderScale { get => PlayerPrefs.GetFloat("sgt.renderScale", DefaultRenderScale); set => Set("sgt.renderScale", value); }
        public static int FrameCapIndex { get => PlayerPrefs.GetInt("sgt.frameCap", 1); set => Set("sgt.frameCap", value); }
        public static bool Fullscreen { get => PlayerPrefs.GetInt("sgt.fullscreen", 1) == 1; set => Set("sgt.fullscreen", value ? 1 : 0); }
        public static float MasterVolume { get => PlayerPrefs.GetFloat("sgt.volMaster", 0.9f); set => Set("sgt.volMaster", value); }
        public static float MusicVolume { get => PlayerPrefs.GetFloat("sgt.volMusic", 0.6f); set => Set("sgt.volMusic", value); }
        public static float EffectsVolume { get => PlayerPrefs.GetFloat("sgt.volSfx", 0.9f); set => Set("sgt.volSfx", value); }
        public static float EngineVolume { get => PlayerPrefs.GetFloat("sgt.volEngine", 0.9f); set => Set("sgt.volEngine", value); }
        public static bool CameraShake { get => PlayerPrefs.GetInt("sgt.shake", 1) == 1; set => Set("sgt.shake", value ? 1 : 0); }
        public static bool TouchSteerTilt { get => PlayerPrefs.GetInt("sgt.tilt", 0) == 1; set => Set("sgt.tilt", value ? 1 : 0); }

        private static readonly string[] TipKinds = { "touch", "gamepad", "keyboard" };

        /// <summary>True once the player has driven with (or dismissed) the driving tips for this kind of control.</summary>
        public static bool TipsSeen(string kind) => PlayerPrefs.GetInt("sgt.tips." + kind, 0) == 1;
        public static void MarkTipsSeen(string kind) { PlayerPrefs.SetInt("sgt.tips." + kind, 1); PlayerPrefs.Save(); }
        public static void ShowTipsAgain()
        {
            foreach (string k in TipKinds) PlayerPrefs.DeleteKey("sgt.tips." + k);
            PlayerPrefs.Save();
        }

        /// <summary>Raised after any setting changes, so audio and cameras can follow.</summary>
        public static event Action Changed;

        private static int DefaultQuality => Application.isMobilePlatform ? 0 : 1;
        private static float DefaultRenderScale => Application.isMobilePlatform ? 0.8f : 1f;

        private static void Set(string key, int v) { PlayerPrefs.SetInt(key, v); PlayerPrefs.Save(); Apply(); }
        private static void Set(string key, float v) { PlayerPrefs.SetFloat(key, v); PlayerPrefs.Save(); Apply(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Apply()
        {
            int q = Mathf.Clamp(Quality, 0, Mathf.Min(QualityNames.Length, QualitySettings.names.Length) - 1);
            if (QualitySettings.GetQualityLevel() != q) QualitySettings.SetQualityLevel(q, true);
            // In the editor this would rewrite the pipeline asset on disk, so it only applies in builds.
            if (!Application.isEditor && QualitySettings.renderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = Mathf.Clamp(RenderScale, 0.5f, 1f);
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FrameCaps[Mathf.Clamp(FrameCapIndex, 0, FrameCaps.Length - 1)] is var cap && cap > 0 ? cap : -1;
            if (!Application.isMobilePlatform && !Application.isEditor)
            {
                Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            }
            AudioListener.volume = MasterVolume;
            Changed?.Invoke();
        }

        public static void ResetAll()
        {
            foreach (string k in new[] { "sgt.quality", "sgt.renderScale", "sgt.frameCap", "sgt.fullscreen", "sgt.volMaster",
                         "sgt.volMusic", "sgt.volSfx", "sgt.volEngine", "sgt.shake", "sgt.tilt" })
            {
                PlayerPrefs.DeleteKey(k);
            }
            ShowTipsAgain();
            Apply();
        }
    }
}
