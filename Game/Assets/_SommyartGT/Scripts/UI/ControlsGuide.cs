using System;
using System.Collections.Generic;
using SommyartGT.Controls;
using SommyartGT.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SommyartGT.UI
{
    /// <summary>
    /// "How to drive" screen: gamepad and keyboard controls side by side. Keyboard keys are read
    /// from the live bindings (including the player's own re-binds), so the guide never goes stale.
    /// Gamepad rows also name the numbered buttons of generic USB pads (the numbers printed on them).
    /// </summary>
    public static class ControlsGuide
    {
        /// <summary>Gamepad rows: action, button name, the numbered button on a generic USB pad.</summary>
        public static readonly (string action, string pad, string generic)[] GamepadRows =
        {
            ("Accelerate", "R2 (right trigger)", "button 6"),
            ("Brake / reverse", "L2 (left trigger)", "button 5"),
            ("Steer", "Left stick", "left stick"),
            ("Handbrake", "Cross / A (bottom)", "button 4"),
            ("Change camera", "Triangle / Y (top)", "button 1"),
            ("Gear up / down (manual)", "R1 / L1", "buttons 8 / 7"),
            ("Pause", "START", "button 10"),
            ("Menus: choose / back", "Bottom / right button", "buttons 4 / 2"),
        };

        private static readonly (string label, string action)[] KeyboardActions =
        {
            ("Accelerate", "Throttle"),
            ("Brake / reverse", "Brake"),
            ("Steer", "Steer"),
            ("Handbrake", "Handbrake"),
            ("Change camera", "Camera"),
            ("Gear up / down (manual)", "ShiftUp|ShiftDown"),
            ("Pause", "Pause"),
        };

        /// <summary>Keys bound to an action for one control scheme, e.g. "Left Arrow / Right Arrow".</summary>
        public static string KeyFor(InputActionAsset asset, string actionName, string scheme)
        {
            var parts = new List<string>();
            foreach (string name in actionName.Split('|'))
            {
                InputAction action = asset.FindAction("Driving/" + name);
                if (action == null) continue;
                var keys = new List<string>();
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    InputBinding b = action.bindings[i];
                    if (b.isComposite || string.IsNullOrEmpty(b.groups)) continue;
                    if (!Array.Exists(b.groups.Split(';'), g => g == scheme)) continue;
                    keys.Add(action.GetBindingDisplayString(i));
                }
                if (keys.Count > 0) parts.Add(string.Join(" / ", keys));
            }
            return parts.Count > 0 ? string.Join(" / ", parts) : "-";
        }

        /// <summary>
        /// One line for the start of a race, shown under the countdown. The scheme is the player's
        /// control scheme; an empty scheme means any device, so a connected gamepad wins.
        /// </summary>
        public static string StartHint(string scheme)
        {
            if (TipKind(scheme) == "touch") return TouchHint;
            if (string.IsNullOrEmpty(scheme)) scheme = Gamepad.all.Count > 0 ? "Gamepad" : "Keyboard";
            if (scheme == "Gamepad") return "R2 accelerate    L2 brake    Left stick steer    START pause";
            var controls = new SommyartGTControls();
            BindingOverrideStore.Load(controls.asset);
            string hint = $"{KeyFor(controls.asset, "Throttle", scheme)} accelerate    " +
                          $"{KeyFor(controls.asset, "Brake", scheme)} brake    " +
                          $"{KeyFor(controls.asset, "Steer", scheme)} steer    " +
                          $"{KeyFor(controls.asset, "Pause", scheme)} pause";
            controls.Dispose();
            return hint;
        }

        /// <summary>
        /// Which tips fit the player: "touch", "gamepad" or "keyboard". A phone always gets the touch tips:
        /// Android lists some built-in sensors as gamepads, so a listed gamepad does not mean one is in use.
        /// </summary>
        public static string TipKind(string scheme)
        {
            if (string.IsNullOrEmpty(scheme) && TouchControls.ShouldShow) return "touch";
            return scheme == "Gamepad" || (string.IsNullOrEmpty(scheme) && Gamepad.all.Count > 0) ? "gamepad" : "keyboard";
        }

        private static string TouchHint => (GameSettings.TouchSteerTilt ? "Tilt to steer" : "Hold < or > to steer") + "    Hold GO to accelerate    BRAKE to slow down    II pause";

        /// <summary>Builds the full-screen guide. It starts hidden; call SetActive(true) to show it.</summary>
        public static RectTransform Build(Transform parent, Action onBack)
        {
            Image dim = UIKit.Panel("ControlsGuide", parent, new Color(0f, 0f, 0f, 0.8f));
            dim.rectTransform.Fill();
            Image box = UIKit.Panel("Box", dim.transform, Brand.CarbonPanel);
            box.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 900f));
            Text title = UIKit.Label("Title", box.transform, "HOW TO DRIVE", 52, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(48f, -100f), new Vector2(-48f, -16f));

            var controls = new SommyartGTControls();
            BindingOverrideStore.Load(controls.asset);

            RectTransform pad = Column(box.transform, "Gamepad", 0f, 0.5f, "GAMEPAD");
            foreach (var row in GamepadRows) Row(pad, row.action, row.pad, row.generic);

            RectTransform keys = Column(box.transform, "Keyboard", 0.5f, 1f, "KEYBOARD  (PLAYER 1  |  PLAYER 2)");
            foreach (var (label, action) in KeyboardActions)
                Row(keys, label, KeyFor(controls.asset, action, "Keyboard"), KeyFor(controls.asset, action, "KeyboardP2"));
            controls.Dispose();

            Text note = UIKit.Label("Note", box.transform,
                TouchControls.ShouldShow ? "On screen: " + TouchHint + ". Choose tilt or buttons in Settings."
                    : "Two players: each player uses a gamepad, or player 2 uses the second set of keys. Keyboard keys can be changed in Settings.",
                22, TextAnchor.MiddleLeft, Brand.Dim);
            note.rectTransform.Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(48f, 110f), new Vector2(-48f, 170f));

            RectTransform buttons = UIKit.Rect("Buttons", box.transform).Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(48f, 24f), new Vector2(-48f, 100f));
            buttons.gameObject.AddComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            UIKit.Button("Back", buttons, "BACK", () => onBack?.Invoke());
            dim.gameObject.AddComponent<SelectOnEnable>();
            dim.gameObject.SetActive(false);
            return dim.rectTransform;
        }

        private static RectTransform Column(Transform box, string name, float x0, float x1, string heading)
        {
            RectTransform col = UIKit.Rect(name, box).Place(new Vector2(x0, 0f), new Vector2(x1, 1f), new Vector2(48f, 180f), new Vector2(-24f, -110f));
            UIKit.VerticalList(col, 6f);
            Text h = UIKit.Label("Heading", col, heading, 26, TextAnchor.LowerLeft, Brand.Red, FontStyle.Bold);
            UIKit.Height(h, 48f);
            return col;
        }

        private static void Row(Transform col, string action, string main, string extra)
        {
            RectTransform row = UIKit.Rect("Row_" + action, col);
            UIKit.Height(row, 58f);
            Text a = UIKit.Label("Action", row, action, 24, TextAnchor.MiddleLeft, Brand.Silver);
            a.rectTransform.Place(Vector2.zero, new Vector2(0.42f, 1f));
            Text m = UIKit.Label("Main", row, main, 24, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
            m.rectTransform.Place(new Vector2(0.42f, 0f), new Vector2(0.76f, 1f));
            Text e = UIKit.Label("Extra", row, extra, 20, TextAnchor.MiddleLeft, Brand.Dim);
            e.rectTransform.Place(new Vector2(0.76f, 0f), Vector2.one);
        }

        /// <summary>Selects the Back button when the guide opens, so a gamepad can close it.</summary>
        private class SelectOnEnable : MonoBehaviour
        {
            private void OnEnable()
            {
                Button b = GetComponentInChildren<Button>();
                if (b != null) b.Select();
            }
        }
    }
}
