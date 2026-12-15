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
        public static void BuildVehicles() => Run("BuildVehicles", () =>
        {
            AssetDatabase.Refresh();
            Debug.Log(VehicleFactory.BuildAll());
            Debug.Log(DriveTestSceneBuilder.Build());
        });

        public static void BuildTrack() => Run("BuildTrack", () =>
        {
            AssetDatabase.Refresh();
            Report(TrackBuilder.Build());
        });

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
