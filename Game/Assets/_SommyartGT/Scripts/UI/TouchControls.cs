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
        private class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
        {
            public bool Held;
            public Action Pressed;
            public Image face;
            public Color idle, active;
            private PointerEventData _slid;

            public void OnPointerDown(PointerEventData e)
            {
                Press();
                Pressed?.Invoke();
            }

            // A thumb that slides from one driving button to the next presses the next one.
            public void OnPointerEnter(PointerEventData e)
            {
                if (Pressed != null || e.pointerPress == null || e.pointerPress == gameObject) return;
                HoldButton from = e.pointerPress.GetComponent<HoldButton>();
                if (from == null || from.Pressed != null) return;
                _slid = e;
                Press();
            }

            private void Update()
            {
                if (_slid != null && _slid.pointerPress == null) Release();   // lifted after sliding here
            }

            public void OnPointerUp(PointerEventData e) => Release();
            public void OnPointerExit(PointerEventData e) => Release();

            private void OnDisable() => Release();   // hidden while held: no pointer-up will come

            private void Press()
            {
                Held = true;
                face.color = active;
                transform.localScale = Vector3.one * 0.95f;
            }

            private void Release()
            {
                Held = false;
                _slid = null;
                if (face != null) face.color = idle;
                transform.localScale = Vector3.one;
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
            Transform root = UIKit.Rect("Safe", canvas.transform).Fill();
            root.gameObject.AddComponent<SafeArea>();

            // Steering under the left thumb, pedals under the right; the middle of the screen stays clear.
            _left = Round(root, "<", HudArt.Chevron, new Vector2(0f, 0f), new Vector2(44f, 44f), 196f, 0.46f);
            _right = Round(root, ">", HudArt.Chevron, new Vector2(0f, 0f), new Vector2(264f, 44f), 196f, 0.46f);
            _right.transform.Find("Icon").localRotation = Quaternion.Euler(0f, 0f, 180f);
            _throttle = Pedal(root, "GO", new Vector2(-44f, 44f), new Vector2(164f, 258f), new Color(0.10f, 0.78f, 0.42f, 0.85f));
            _brake = Pedal(root, "BRAKE", new Vector2(-232f, 44f), new Vector2(176f, 176f), new Color(0.90f, 0.14f, 0.16f, 0.85f));
            _handbrake = Round(root, "HANDBRAKE", null, new Vector2(1f, 0f), new Vector2(-258f, 244f), 124f, 0f);
            Text drift = UIKit.Label("Label", _handbrake.transform, "DRIFT", 26, TextAnchor.MiddleCenter, Brand.White, FontStyle.BoldAndItalic);
            drift.rectTransform.Fill();
            HoldButton pause = Round(root, "II", HudArt.Pause, new Vector2(1f, 1f), new Vector2(-28f, -24f), 84f, 0.46f);
            HoldButton cam = Round(root, "CAM", HudArt.Camera, new Vector2(1f, 1f), new Vector2(-128f, -24f), 84f, 0.50f);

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

        private static HoldButton Round(Transform parent, string name, Sprite icon, Vector2 anchor, Vector2 position, float size, float iconSize)
        {
            Image face = UIKit.Panel(name, parent, new Color(0.03f, 0.035f, 0.045f, 0.34f));
            face.sprite = HudArt.Disc;
            face.rectTransform.At(anchor, position, new Vector2(size, size));
            Image ring = UIKit.Panel("Ring", face.transform, new Color(1f, 1f, 1f, 0.55f));
            ring.sprite = HudArt.Ring;
            ring.raycastTarget = false;
            ring.rectTransform.Fill();
            if (icon != null)
            {
                Image i = UIKit.Panel("Icon", face.transform, new Color(1f, 1f, 1f, 0.9f));
                i.sprite = icon;
                i.raycastTarget = false;
                i.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (size * iconSize));
            }
            return Hold(face, new Color(0.78f, 0.06f, 0.09f, 0.70f));
        }

        private static HoldButton Pedal(Transform parent, string name, Vector2 position, Vector2 size, Color active)
        {
            Image face = UIKit.Panel(name, parent, new Color(0.92f, 0.94f, 0.97f, 0.34f));
            face.sprite = HudArt.Pedal;
            face.rectTransform.At(new Vector2(1f, 0f), position, size);
            Text t = UIKit.Label("Label", face.transform, name, 28, TextAnchor.MiddleCenter, Brand.White, FontStyle.BoldAndItalic);
            t.rectTransform.Place(new Vector2(0f, 0.05f), new Vector2(1f, 0.28f));
            UIKit.Shadow(t);
            return Hold(face, active);
        }

        private static HoldButton Hold(Image face, Color active)
        {
            var b = face.gameObject.AddComponent<HoldButton>();
            b.face = face;
            b.idle = face.color;
            b.active = active;
            return b;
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
