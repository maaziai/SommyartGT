using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Debug = UnityEngine.Debug;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Lists the controllers Unity sees (with their HID descriptions) and logs every button or stick a
    /// person moves, for up to 10 minutes (90 s after the first press). Needs the editor with a window
    /// (device input does not run in -batchmode): Unity.exe -projectPath ... -executeMethod
    /// SommyartGT.EditorTools.GamepadProbe.Run
    /// </summary>
    public static class GamepadProbe
    {
        private static Stopwatch _sw;
        private static long _firstInput = -1, _lastList = -100000;
        private static readonly Dictionary<InputControl, float> Last = new Dictionary<InputControl, float>();
        private static readonly HashSet<int> Listed = new HashSet<int>();

        public static void Run()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _sw = Stopwatch.StartNew();
            Debug.Log("SGT_PAD probe started");
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            InputSystem.Update();
            foreach (InputDevice d in InputSystem.devices)
            {
                if (!Listed.Add(d.deviceId)) continue;
                Debug.Log($"SGT_PAD device: {d.layout} | {d.displayName} | id {d.deviceId} | gamepad {(d is Gamepad)} | joystick {(d is Joystick)} | {d.description.interfaceName} {d.description.product}");
                if (!(d is Keyboard || d is Mouse))
                {
                    Debug.Log($"SGT_PAD controls {d.deviceId}: " + string.Join(", ", System.Linq.Enumerable.Select(d.allControls, c => c.path)));
                    Debug.Log($"SGT_PAD caps {d.deviceId}: {d.description.capabilities}");
                }
            }
            foreach (InputDevice d in InputSystem.devices)
            {
                if (d is Keyboard || d is Mouse) continue;
                foreach (InputControl c in d.allControls)
                {
                    if (!(c is AxisControl a) || c.synthetic) continue;
                    float v = a.ReadValue();
                    if (!Last.TryGetValue(c, out float prev)) { Last[c] = v; continue; }
                    if (System.Math.Abs(v - prev) > 0.5f)
                    {
                        Debug.Log($"SGT_PAD input: (id {d.deviceId}) {c.path} = {v:0.00} at {_sw.ElapsedMilliseconds / 1000f:0.0}s");
                        Last[c] = v;
                        if (_firstInput < 0) _firstInput = _sw.ElapsedMilliseconds;
                    }
                }
            }
            long t = _sw.ElapsedMilliseconds;
            if (t - _lastList > 30000) { _lastList = t; Debug.Log($"SGT_PAD listening {t / 1000}s, {Gamepad.all.Count} gamepads, {Joystick.all.Count} joysticks"); }
            if (t > 1800000 || (_firstInput >= 0 && t - _firstInput > 90000))
            {
                Debug.Log("SGT_PAD done");
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
            }
        }
    }
}
