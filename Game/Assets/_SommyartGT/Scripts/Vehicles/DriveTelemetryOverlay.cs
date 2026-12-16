using UnityEngine;

namespace SommyartGT.Vehicles
{
    /// <summary>
    /// Test-drive readout (speed, gear, rpm, assists, health) drawn with IMGUI. Used in the
    /// Drive_Test scene to tune handling; the race HUD replaces it in races.
    /// </summary>
    public class DriveTelemetryOverlay : MonoBehaviour
    {
        public VehicleController target;
        private GUIStyle _style;

        private void OnGUI()
        {
            if (target == null || target.Gearbox == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 18, normal = { textColor = Color.white } };
            string assists = (target.AbsActive ? "ABS " : "") + (target.TcsActive ? "TCS " : "") + (target.EscActive ? "ESC" : "");
            string text =
                $"{target.spec.displayName}\n" +
                $"{target.SpeedKmh,5:0} km/h   gear {target.Gearbox.GearLabel}{(target.automaticGearbox ? " (auto)" : " (manual)")}\n" +
                $"{target.EngineRpm,5:0} rpm   throttle {target.Throttle:0.00}   brake {target.BrakeInput:0.00}\n" +
                $"steer {target.SteerAngle,5:0.0}°   health {target.Health * 100f:0}%   {assists}\n" +
                "Arrows drive, Space handbrake, Q/E shift, C camera, M auto/manual, R reset";
            GUI.Box(new Rect(10, 10, 560, 130), GUIContent.none);
            GUI.Label(new Rect(20, 15, 550, 125), text, _style);
        }
    }
}
