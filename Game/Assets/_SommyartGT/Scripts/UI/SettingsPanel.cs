using System;
using System.Collections.Generic;
using SommyartGT.Controls;
using SommyartGT.Core;
using SommyartGT.InputHandling;
using SommyartGT.Racing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SommyartGT.UI
{
    /// <summary>
    /// The Settings screen, used from the main menu and the pause menu: graphics, audio,
    /// driver aids and keyboard rebinding. Every control changes and saves a real setting.
    /// </summary>
    public static class SettingsPanel
    {
        /// <summary>Creates the panel; show and hide the returned object.</summary>
        public static RectTransform Build(Transform parent, Action onBack)
        {
            RectTransform holder = UIKit.Rect("Settings", parent).Fill();
            holder.gameObject.AddComponent<SettingsPanelState>();
            Populate(holder, onBack);
            return holder;
        }

        private static void Populate(RectTransform holder, Action onBack)
        {
            var state = holder.GetComponent<SettingsPanelState>();
            state.refreshers.Clear();
            Func<Transform, string, Func<string>, Action<int>, Action> row = (p, l, v, c) =>
            {
                Action r = UIKit.OptionRow(p, l, v, c);
                state.refreshers.Add(r);
                return r;
            };
            Image dim = UIKit.Panel("Dim", holder, new Color(0f, 0f, 0f, 0.8f));
            dim.rectTransform.Fill();
            Image box = UIKit.Panel("Box", dim.transform, Brand.CarbonPanel);
            box.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 960f));
            Text title = UIKit.Label("Title", box.transform, "SETTINGS", 52, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(48f, -100f), new Vector2(-48f, -16f));

            RectTransform content = ScrollArea(box.transform, new Vector2(48f, 120f), new Vector2(-48f, -110f));
            UIKit.VerticalList(content, 10f);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Section(content, "GRAPHICS");
            row(content, "Quality preset", () => GameSettings.QualityNames[GameSettings.Quality],
                d => GameSettings.Quality = Wrap(GameSettings.Quality + d, GameSettings.QualityNames.Length));
            row(content, "Resolution scale", () => $"{Mathf.RoundToInt(GameSettings.RenderScale * 100f)}%",
                d => GameSettings.RenderScale = Mathf.Clamp(Mathf.Round((GameSettings.RenderScale + d * 0.1f) * 10f) / 10f, 0.5f, 1f));
            row(content, "Frame rate limit", () => GameSettings.FrameCaps[GameSettings.FrameCapIndex] is var c && c > 0 ? $"{c} FPS" : "Unlimited",
                d => GameSettings.FrameCapIndex = Wrap(GameSettings.FrameCapIndex + d, GameSettings.FrameCaps.Length));
            if (!Application.isMobilePlatform)
            {
                row(content, "Display", () => GameSettings.Fullscreen ? "Fullscreen" : "Windowed",
                    _ => GameSettings.Fullscreen = !GameSettings.Fullscreen);
            }
            row(content, "Camera shake", () => GameSettings.CameraShake ? "On" : "Off",
                _ => GameSettings.CameraShake = !GameSettings.CameraShake);

            Section(content, "AUDIO");
            UIKit.Slider(content, "Master volume", 0f, 1f, GameSettings.MasterVolume, v => GameSettings.MasterVolume = v);
            UIKit.Slider(content, "Music", 0f, 1f, GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
            UIKit.Slider(content, "Effects", 0f, 1f, GameSettings.EffectsVolume, v => GameSettings.EffectsVolume = v);
            UIKit.Slider(content, "Engines", 0f, 1f, GameSettings.EngineVolume, v => GameSettings.EngineVolume = v);

            Section(content, "DRIVER AIDS (NEXT RACE)");
            row(content, "Gearbox", () => RaceSession.AutomaticGearbox ? "Automatic" : "Manual (E / Q)",
                _ => RaceSession.AutomaticGearbox = !RaceSession.AutomaticGearbox);
            row(content, "ABS", () => RaceSession.Abs ? "On" : "Off", _ => RaceSession.Abs = !RaceSession.Abs);
            row(content, "Traction control", () => RaceSession.TractionControl ? "On" : "Off",
                _ => RaceSession.TractionControl = !RaceSession.TractionControl);
            row(content, "Stability control", () => RaceSession.StabilityControl ? "On" : "Off",
                _ => RaceSession.StabilityControl = !RaceSession.StabilityControl);
            if (Application.isMobilePlatform)
            {
                row(content, "Touch steering", () => GameSettings.TouchSteerTilt ? "Tilt" : "Buttons",
                    _ => GameSettings.TouchSteerTilt = !GameSettings.TouchSteerTilt);
            }

            Section(content, "KEYBOARD CONTROLS (CLICK TO CHANGE)");
            AddRebindRows(content, state);

            RectTransform buttons = UIKit.Rect("Buttons", box.transform).Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(48f, 28f), new Vector2(-48f, 100f));
            var h = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 20f;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = true;
            Button back = UIKit.Button("Back", buttons, "BACK", () => { state.CancelRebind(); onBack?.Invoke(); });
            UIKit.Button("Defaults", buttons, "RESET TO DEFAULTS", () =>
            {
                state.CancelRebind();
                GameSettings.ResetAll();
                RaceSession.AutomaticGearbox = RaceSession.Abs = RaceSession.TractionControl = RaceSession.StabilityControl = true;
                var controls = new SommyartGTControls();
                BindingOverrideStore.Reset(controls.asset);
                controls.Dispose();
                ApplyBindingsToLivePlayers(true);
                UnityEngine.Object.Destroy(dim.gameObject);
                Populate(holder, onBack);
            });
            back.Select();
        }

        private static int Wrap(int v, int n) => ((v % n) + n) % n;

        private static void Section(Transform parent, string text)
        {
            Text t = UIKit.Label("Section", parent, text, 26, TextAnchor.LowerLeft, Brand.Red, FontStyle.Bold);
            UIKit.Height(t, 54f);
        }

        private static RectTransform ScrollArea(Transform parent, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform view = UIKit.Rect("Scroll", parent).Place(Vector2.zero, Vector2.one, offsetMin, offsetMax);
            view.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            RectTransform content = UIKit.Rect("Content", view);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            return content;
        }

        /// <summary>Pushes the saved key bindings into every car a player is driving right now.</summary>
        private static void ApplyBindingsToLivePlayers(bool reset)
        {
            foreach (PlayerVehicleInput input in UnityEngine.Object.FindObjectsByType<PlayerVehicleInput>())
            {
                if (input.Controls == null) continue;
                if (reset) input.Controls.asset.RemoveAllBindingOverrides();
                else BindingOverrideStore.Load(input.Controls.asset);
            }
        }

        /// <summary>The keyboard key another binding already uses, or null if the key is free.</summary>
        private static string ClashFor(InputActionAsset asset, InputAction action, int index)
        {
            string path = action.bindings[index].effectivePath;
            foreach (InputActionMap map in asset.actionMaps)
                foreach (InputAction a in map.actions)
                    for (int i = 0; i < a.bindings.Count; i++)
                    {
                        if (a == action && i == index) continue;
                        InputBinding b = a.bindings[i];
                        if (b.isComposite || string.IsNullOrEmpty(b.groups) || !b.groups.Contains("Keyboard")) continue;
                        if (string.Equals(b.effectivePath, path, StringComparison.OrdinalIgnoreCase)) return a.name;
                    }
            return null;
        }

        private static void AddRebindRows(Transform parent, SettingsPanelState state)
        {
            var controls = new SommyartGTControls();
            state.controls?.Dispose();
            state.controls = controls;
            BindingOverrideStore.Load(controls.asset);
            foreach (InputAction action in controls.Driving.Get().actions)
            {
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    InputBinding b = action.bindings[i];
                    if (b.isComposite || string.IsNullOrEmpty(b.groups)) continue;
                    if (!Array.Exists(b.groups.Split(';'), g => g == "Keyboard")) continue;
                    string name = action.name + (b.isPartOfComposite ? $" ({PartName(b.name)})" : "");
                    AddRebindRow(parent, state, controls, action, i, name);
                }
            }
        }

        private static string PartName(string part) => part switch
        {
            "negative" => "left",
            "positive" => "right",
            _ => part,
        };

        private static void AddRebindRow(Transform parent, SettingsPanelState state, SommyartGTControls controls, InputAction action, int index, string label)
        {
            RectTransform row = UIKit.Rect(label, parent);
            UIKit.Height(row, 60f);
            row.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.125f, 0.14f, 0.9f);
            Text l = UIKit.Label("Name", row, Nice(label), 26, TextAnchor.MiddleLeft, Brand.Dim);
            l.rectTransform.Place(Vector2.zero, new Vector2(0.5f, 1f), new Vector2(24f, 0f), Vector2.zero);
            Button key = null;
            key = UIKit.Button("Key", row, action.GetBindingDisplayString(index), () =>
            {
                state.CancelRebind();
                key.SetLabel("Press a key... (Esc cancels)");
                action.Disable();
                string before = action.bindings[index].overridePath;
                state.rebind = action.PerformInteractiveRebinding(index)
                    .WithControlsHavingToMatchPath("<Keyboard>")
                    .WithCancelingThrough("<Keyboard>/escape")
                    .OnComplete(op =>
                    {
                        state.Finish(op);
                        string clash = ClashFor(controls.asset, action, index);
                        if (clash != null)
                        {
                            // Two controls on one key would fight (and split-screen players would share it).
                            if (string.IsNullOrEmpty(before)) action.RemoveBindingOverride(index);
                            else action.ApplyBindingOverride(index, before);
                            key.SetLabel($"Used by {Nice(clash)}: {action.GetBindingDisplayString(index)}");
                            return;
                        }
                        BindingOverrideStore.Save(controls.asset);
                        ApplyBindingsToLivePlayers(false);
                        key.SetLabel(action.GetBindingDisplayString(index));
                    })
                    .OnCancel(op =>
                    {
                        state.Finish(op);
                        if (key != null) key.SetLabel(action.GetBindingDisplayString(index));
                    })
                    .Start();
            }, 26);
            ((RectTransform)key.transform).Place(new Vector2(0.55f, 0.1f), new Vector2(0.98f, 0.9f));
        }

        private static string Nice(string s)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i]) && char.IsLower(s[i - 1])) sb.Append(' ');
                sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Per-panel state: refreshes the option rows each time the panel opens (values can change
    /// elsewhere, such as driver aids in race setup) and owns any key rebind in progress so it
    /// can be cancelled when the panel closes.
    /// </summary>
    public class SettingsPanelState : MonoBehaviour
    {
        public readonly List<Action> refreshers = new List<Action>();
        public InputActionRebindingExtensions.RebindingOperation rebind;
        public SommyartGTControls controls;

        private void OnEnable()
        {
            foreach (Action r in refreshers) r();
        }

        private void OnDisable() => CancelRebind();

        private void OnDestroy()
        {
            CancelRebind();
            controls?.Dispose();
        }

        public void CancelRebind()
        {
            // Cancel runs the OnCancel callback, which disposes the operation and resets the label.
            if (rebind != null && !rebind.completed && !rebind.canceled) rebind.Cancel();
            rebind = null;
        }

        public void Finish(InputActionRebindingExtensions.RebindingOperation op)
        {
            if (rebind == op) rebind = null;
            op.Dispose();
        }
    }
}