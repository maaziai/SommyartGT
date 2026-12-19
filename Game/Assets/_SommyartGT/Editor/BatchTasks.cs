using System;
using UnityEditor;
using UnityEngine;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Entry points for the Unity command line (-executeMethod). Each one logs a summary line
    /// starting with SGT_BATCH and exits with code 1 if anything throws, so scripts can tell.
    /// </summary>
    public static class BatchTasks
    {
        /// <summary>Vehicle assets only (prefabs, materials, specs, catalog). Never touches a scene.</summary>
        public static void BuildVehicles() => Run("BuildVehicles", () =>
        {
            AssetDatabase.Refresh();
            Debug.Log(VehicleFactory.BuildAll());
        });

        /// <summary>Rebuilds and overwrites Scenes/Drive_Test.unity from the current vehicle prefabs.</summary>
        public static void BuildDriveTest() => Run("BuildDriveTest", () =>
        {
            AssetDatabase.Refresh();
            Debug.Log(DriveTestSceneBuilder.Build());
        });

        public static void BuildTrack() => Run("BuildTrack", () =>
        {
            AssetDatabase.Refresh();
            VehicleFactory.RefreshMaterials();   // clear-coat paint and light glow follow the visual style
            Report(TrackBuilder.Build());
            Report(TrackBuilder.BuildVictoriaIsland());
        });

        /// <summary>Cars, both circuits, then pictures of the circuits: one Unity start for a full look at visual changes.</summary>
        public static void BuildWorld() => Run("BuildWorld", () =>
        {
            AssetDatabase.Refresh();
            Debug.Log(VehicleFactory.BuildAll());
            Report(TrackBuilder.Build());
            Report(TrackBuilder.BuildVictoriaIsland());
            Debug.Log(SceneShots.Track());
        });

        public static void BuildFrontend() => Run("BuildFrontend", () =>
        {
            AssetDatabase.Refresh();
            Report(FrontendBuilder.Build());
        });

        /// <summary>Rebuilds every generated asset and scene, in dependency order.</summary>
        public static void BuildAll() => Run("BuildAll", () =>
        {
            AssetDatabase.Refresh();
            Debug.Log(VehicleFactory.BuildAll());
            Debug.Log(DriveTestSceneBuilder.Build());
            Report(TrackBuilder.Build());
            Report(TrackBuilder.BuildVictoriaIsland());
            Report(FrontendBuilder.Build());
        });

        public static void BuildAndroid() => Run("BuildAndroid", () =>
        {
            AssetDatabase.Refresh();
            Report(TrackBuilder.Build());
            Report(TrackBuilder.BuildVictoriaIsland());
            Report(MobileSetup.BuildApk());
        });

        /// <summary>Builds the Windows game to Build/Windows/SommyartGT.exe.</summary>
        public static void BuildWindows() => Run("BuildWindows", () =>
        {
            string exe = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "Build", "Windows", "SommyartGT.exe"));
            var report = UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                options = UnityEditor.BuildOptions.None
            });
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new Exception($"Windows build {report.summary.result}, {report.summary.totalErrors} errors");
            Report($"Windows: built {exe} in {report.summary.totalTime.TotalMinutes:0.0} min");
        });

        public static void TrackShots() => Run("TrackShots", () => Debug.Log(SceneShots.Track()));

        /// <summary>Logs a builder's summary and fails the task if it reports a problem.</summary>
        private static void Report(string summary)
        {
            Debug.Log(summary);
            if (summary.Contains("FAILED") || summary.Contains("missing")) throw new Exception(summary);
        }

        private static void Run(string name, Action action)
        {
            try
            {
                action();
                AssetDatabase.SaveAssets();
                Debug.Log($"SGT_BATCH {name} OK");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"SGT_BATCH {name} FAILED: {e}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
    }
}
