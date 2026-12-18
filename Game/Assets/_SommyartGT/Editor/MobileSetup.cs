using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Android settings for phones and tablets, and a command-line APK build.
    /// Landscape only, IL2CPP + ARM64 (required by Google Play), Android 8.0 (API 26) and up.
    /// The game starts on the Low quality preset on phones (see GameSettings).
    /// </summary>
    public static class MobileSetup
    {
        public const string AppId = "com.sommyartimagery.sommyartgt";
        public static string ApkPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Build", "Android", "SommyartGT.apk"));

        [MenuItem("SommyartGT/Mobile/Apply Android Settings")]
        public static string Apply()
        {
            PlayerSettings.companyName = "Sommyart Imagery";
            PlayerSettings.productName = "SommyartGT";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.bundleVersion = "0.8.0";
            PlayerSettings.Android.bundleVersionCode = 8;
            AssetDatabase.SaveAssets();
            return $"Mobile: Android settings applied ({AppId}, landscape, IL2CPP ARM64, API 26+)";
        }

        [MenuItem("SommyartGT/Mobile/Build Android APK")]
        public static string BuildApk()
        {
            Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            EditorUserBuildSettings.buildAppBundle = false;
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            return s.result == BuildResult.Succeeded
                ? $"Mobile: APK built, {s.totalSize / (1024f * 1024f):0.0} MB at {ApkPath} in {s.totalTime.TotalMinutes:0.0} min"
                : $"Mobile: APK build FAILED ({s.result}, {s.totalErrors} errors)";
        }
    }
}
