using System;
using SommyartGT.Controls;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SommyartGT.InputHandling
{
    /// <summary>
    /// Reads the Driving action map for one player. Each player gets its own copy of the
    /// actions, limited to that player's devices and control scheme, so two players can drive
    /// at once (split-screen). Also raises camera and pause presses for the camera rig and menus.
    /// </summary>
    public class PlayerVehicleInput : MonoBehaviour, IVehicleInputSource
    {
        [Tooltip("Control scheme name (Keyboard, KeyboardP2, Gamepad, Touch). Empty = any device")]
        public string controlScheme = "";
        [Tooltip("Index of the gamepad to use when the scheme is Gamepad")]
        public int gamepadIndex = 0;

        public event Action CameraPressed;
        public event Action PausePressed;

        /// <summary>Extra input added by on-screen touch controls (mobile).</summary>
        public IVehicleInputSource TouchOverlay { get; set; }

        private SommyartGTControls _controls;

        public SommyartGTControls Controls => _controls;

        private void Awake()
        {
            _controls = new SommyartGTControls();
            BindingOverrideStore.Load(_controls.asset);
            ApplyDevices();
            _controls.Driving.Camera.performed += _ => CameraPressed?.Invoke();
            _controls.Driving.Pause.performed += _ => PausePressed?.Invoke();
        }

        /// <summary>Limits this player's actions to one scheme and its devices.</summary>
        public void ApplyDevices()
        {
            if (_controls == null) return;
            if (string.IsNullOrEmpty(controlScheme))
            {
                _controls.bindingMask = null;
                _controls.devices = null;
                return;
            }
            _controls.bindingMask = InputBinding.MaskByGroup(controlScheme);
            if (controlScheme == "Gamepad")
            {
                var pads = Gamepad.all;
                _controls.devices = gamepadIndex < pads.Count
                    ? new InputDevice[] { pads[gamepadIndex] }
                    : Array.Empty<InputDevice>();
            }
            else if (controlScheme.StartsWith("Keyboard") && Keyboard.current != null)
            {
                _controls.devices = new InputDevice[] { Keyboard.current };
            }
            else
            {
                _controls.devices = null;
            }
        }

        public void Configure(string scheme, int padIndex)
        {
            controlScheme = scheme;
            gamepadIndex = padIndex;
            ApplyDevices();
        }

        private void OnEnable() => _controls?.Driving.Enable();
        private void OnDisable() => _controls?.Driving.Disable();
        private void OnDestroy() => _controls?.Dispose();

        public VehicleInputState ReadInput()
        {
            var d = _controls.Driving;
            var state = new VehicleInputState
            {
                Steer = d.Steer.ReadValue<float>(),
                Throttle = d.Throttle.ReadValue<float>(),
                Brake = d.Brake.ReadValue<float>(),
                Handbrake = d.Handbrake.IsPressed(),
                ShiftUp = d.ShiftUp.WasPressedThisFrame(),
                ShiftDown = d.ShiftDown.WasPressedThisFrame()
            };
            if (TouchOverlay != null)
            {
                VehicleInputState touch = TouchOverlay.ReadInput();
                state.Steer += touch.Steer;
                state.Throttle = Mathf.Max(state.Throttle, touch.Throttle);
                state.Brake = Mathf.Max(state.Brake, touch.Brake);
                state.Handbrake |= touch.Handbrake;
                state.ShiftUp |= touch.ShiftUp;
                state.ShiftDown |= touch.ShiftDown;
            }
            return state;
        }
    }
}
