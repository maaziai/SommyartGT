using System;
using SommyartGT.Core;
using SommyartGT.Racing;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SommyartGT.UI
{
    /// <summary>
    /// On-screen driving controls for phones and tablets: steer left/right (or tilt to steer),
    /// throttle, brake, handbrake, camera and pause. Feeds player one's car through
    /// PlayerVehicleInput.TouchOverlay, so the keyboard and gamepads keep working too.
    /// Shown automatically on touch devices.
    /// </summary>
    public class TouchControls : MonoBehaviour, IVehicleInputSource
    {
        private class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            public bool Held;
            public Action Pressed;
            private Image _image;
            private Color _idle;

            private void Awake()
            {
                _image = GetComponent<Image>();
                _idle = _image.color;
            }

            public void OnPointerDown(PointerEventData e)
            {
                Held = true;
                _image.color = _idle * 1.8f;
                Pressed?.Invoke();
            }

            public void OnPointerUp(PointerEventData e) => Release();
            public void OnPointerExit(PointerEventData e) => Release();

            private void OnDisable() => Release();   // hidden while held: no pointer-up will come

            private void Release()
            {
                Held = false;
                _image.color = _idle;
            }
        }

        private HoldButton _left, _right, _throttle, _brake, _handbrake;
        private float _steer;

        /// <summary>True on phones and tablets, or when a touchscreen is the only pointer.</summary>
        public static bool ShouldShow => ForceShow || Application.isMobilePlatform || (Touchscreen.current != null && Mouse.current == null);

        /// <summary>Shows the controls on any device (tests, and touch laptops that also have a mouse).</summary>
        public static bool ForceShow;

        private void Start()
        {
            RaceManager race = RaceManager.Current != null ? RaceManager.Current : FindAnyObjectByType<RaceManager>();
            if (!ShouldShow || race == null || race.Players.Count != 1)
            {
                Destroy(gameObject);   // touch controls are for single-player races
                return;
            }
            Canvas canvas = UIKit.CreateCanvas("TouchControls", 15);
            canvas.transform.SetParent(transform, false);
            Transform root = canvas.transform;
            var c = new Color(1f, 1f, 1f, 0.16f);

            _left = Make(root, "<", new Vector2(0f, 0f), new Vector2(60f, 60f), new Vector2(220f, 220f), c);
            _right = Make(root, ">", new Vector2(0f, 0f), new Vector2(310f, 60f), new Vector2(220f, 220f), c);
            _throttle = Make(root, "GO", new Vector2(1f, 0f), new Vector2(-60f, 60f), new Vector2(200f, 300f), new Color(0.2f, 0.9f, 0.4f, 0.22f));
            _brake = Make(root, "BRAKE", new Vector2(1f, 0f), new Vector2(-290f, 60f), new Vector2(200f, 200f), new Color(1f, 0.2f, 0.2f, 0.22f));
            _handbrake = Make(root, "HAND\nBRAKE", new Vector2(1f, 0f), new Vector2(-290f, 290f), new Vector2(160f, 120f), c);
            HoldButton cam = Make(root, "CAM", new Vector2(1f, 1f), new Vector2(-60f, -140f), new Vector2(120f, 90f), c);
            HoldButton pause = Make(root, "II", new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(110f, 90f), c);

            RaceManager.PlayerView view = race.Players[0];
            view.input.TouchOverlay = this;
            cam.Pressed = view.rig.Next;
            pause.Pressed = race.TogglePause;
            ApplySteerMode();
        }

        private static bool TiltActive => GameSettings.TouchSteerTilt && Accelerometer.current != null;

        // Checked every frame: the pause menu can switch between tilt and buttons mid-race.
        private void Update()
        {
            if (_left != null && _left.gameObject.activeSelf == TiltActive) ApplySteerMode();
        }

        private void ApplySteerMode()
        {
            bool tilt = TiltActive;
            if (tilt) InputSystem.EnableDevice(Accelerometer.current);
            _left.gameObject.SetActive(!tilt);
            _right.gameObject.SetActive(!tilt);
        }

        private static HoldButton Make(Transform parent, string label, Vector2 anchor, Vector2 position, Vector2 size, Color colour)
        {
            Image img = UIKit.Panel(label, parent, colour);
            img.rectTransform.At(anchor, position, size);
            Text t = UIKit.Label("Label", img.transform, label, 40, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f), FontStyle.Bold);
            t.rectTransform.Fill();
            return img.gameObject.AddComponent<HoldButton>();
        }

        public VehicleInputState ReadInput()
        {
            var s = new VehicleInputState();
            if (_throttle == null) return s;
            float target;
            if (TiltActive)
            {
                // Landscape phone: tilting left/right shows up on the accelerometer's x axis.
                target = Mathf.Clamp(Accelerometer.current.acceleration.ReadValue().x * 2.2f, -1f, 1f);
            }
            else
            {
                target = (_right.Held ? 1f : 0f) - (_left.Held ? 1f : 0f);
            }
            // Smooth digital steering so taps do not jerk the car.
            _steer = Mathf.MoveTowards(_steer, target, Time.deltaTime * (target == 0f ? 6f : 3.5f));
            s.Steer = _steer;
            s.Throttle = _throttle.Held ? 1f : 0f;
            s.Brake = _brake.Held ? 1f : 0f;
            s.Handbrake = _handbrake.Held;
            return s;
        }
    }
}
