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
        [Tooltip("Control scheme name (Keyboard, KeyboardP2, Gamepad). Empty = any device")]
        public string controlScheme = "";
        [Tooltip("Index of the gamepad to use when the scheme is Gamepad")]
        public int gamepadIndex = 0;

        public event Action CameraPressed;
        public event Action PausePressed;

        /// <summary>Extra input added by on-screen touch controls (mobile).</summary>
        public IVehicleInputSource TouchOverlay { get; set; }

        private SommyartGTControls _controls;
        private int _padId = -1;   // the gamepad this player owns once picked, kept across unplugging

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
                Gamepad pad = OwnedPad();
                _controls.devices = pad != null ? new InputDevice[] { pad } : Array.Empty<InputDevice>();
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

        /// <summary>
        /// The pad this player drives with. It is picked once by its place in the pad list, then
        /// followed by device id, so if another pad is unplugged the remaining ones do not swap
        /// owners. While the owned pad is unplugged this player has no pad, and gets it back when
        /// it reconnects.
        /// </summary>
        private Gamepad OwnedPad()
        {
            if (_padId >= 0)
            {
                foreach (Gamepad g in Gamepad.all)
                    if (g.deviceId == _padId) return g;
                // Our pad is gone. A pad that comes back with a new id, and that no other
                // player owns, is taken over; a pad another player owns never is.
                foreach (Gamepad g in Gamepad.all)
                    if (!OwnedByAnother(g.deviceId)) { _padId = g.deviceId; return g; }
                return null;
            }
            var pads = Gamepad.all;
            if (gamepadIndex >= pads.Count) return null;
            _padId = pads[gamepadIndex].deviceId;
            return pads[gamepadIndex];
        }

        public int OwnedPadId => _padId;

        private static readonly System.Collections.Generic.List<PlayerVehicleInput> Live = new System.Collections.Generic.List<PlayerVehicleInput>();

        private bool OwnedByAnother(int deviceId)
        {
            foreach (PlayerVehicleInput p in Live)
                if (p != this && p.controlScheme == "Gamepad" && (p._padId == deviceId || (p._padId < 0 && p.gamepadIndex < Gamepad.all.Count && Gamepad.all[p.gamepadIndex].deviceId == deviceId)))
                    return true;
            return false;
        }

        public void Configure(string scheme, int padIndex)
        {
            controlScheme = scheme;
            gamepadIndex = padIndex;
            _padId = -1;
            ApplyDevices();
        }

        private void OnEnable()
        {
            if (!Live.Contains(this)) Live.Add(this);
            InputSystem.onDeviceChange += OnDeviceChange;
            ApplyDevices();   // pick up pads plugged in while this player was inactive
            _controls?.Driving.Enable();
        }

        private void OnDisable()
        {
            Live.Remove(this);
            InputSystem.onDeviceChange -= OnDeviceChange;
            _controls?.Driving.Disable();
        }

        // A pad plugged in (or pulled out) mid-race: re-pick this player's gamepad.
        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Gamepad && (change == InputDeviceChange.Added || change == InputDeviceChange.Removed
                                      || change == InputDeviceChange.Reconnected || change == InputDeviceChange.Disconnected))
                ApplyDevices();
        }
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
