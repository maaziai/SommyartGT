using UnityEngine;
using UnityEngine.InputSystem;

namespace SommyartGT.Controls
{
    /// <summary>
    /// Milestone 1 debug overlay: shows live values of the Driving actions
    /// so keyboard and gamepad bindings can be checked in the Sandbox_Test scene.
    /// </summary>
    public class InputDebugOverlay : MonoBehaviour
    {
        private SommyartGTControls controls;
        private string lastDevice = "none yet";

        private void OnEnable()
        {
            if (controls == null)
            {
                controls = new SommyartGTControls();
                BindingOverrideStore.Load(controls.asset);
            }

            foreach (InputAction action in controls.Driving.Get().actions)
            {
                action.started += OnDrivingInput;
                action.performed += OnDrivingInput;
            }
            controls.Driving.Enable();
        }

        private void OnDisable()
        {
            if (controls == null) return;
            controls.Driving.Disable();
            foreach (InputAction action in controls.Driving.Get().actions)
            {
                action.started -= OnDrivingInput;
                action.performed -= OnDrivingInput;
            }
        }

        private void OnDestroy()
        {
            controls?.Dispose();
        }

        private void OnDrivingInput(InputAction.CallbackContext context)
        {
            if (context.control != null)
            {
                lastDevice = context.control.device.displayName;
            }
        }

        private void OnGUI()
        {
            SommyartGTControls.DrivingActions d = controls.Driving;
            GUILayout.BeginArea(new Rect(10, 10, 300, 250), GUI.skin.box);
            GUILayout.Label("SommyartGT input debug (Milestone 1)");
            GUILayout.Label($"Steer:     {d.Steer.ReadValue<float>():0.00}");
            GUILayout.Label($"Throttle:  {d.Throttle.ReadValue<float>():0.00}");
            GUILayout.Label($"Brake:     {d.Brake.ReadValue<float>():0.00}");
            GUILayout.Label($"Handbrake: {d.Handbrake.IsPressed()}");
            GUILayout.Label($"Shift up / down: {d.ShiftUp.IsPressed()} / {d.ShiftDown.IsPressed()}");
            GUILayout.Label($"Camera: {d.Camera.IsPressed()}   Pause: {d.Pause.IsPressed()}");
            GUILayout.Label($"Last device: {lastDevice}");
            GUILayout.EndArea();
        }
    }
}
