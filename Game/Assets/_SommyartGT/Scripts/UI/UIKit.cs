using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SommyartGT.UI
{
    /// <summary>Brand colours from the brand guide.</summary>
    public static class Brand
    {
        public static readonly Color Red = new Color(0.78f, 0.06f, 0.09f);
        public static readonly Color Silver = new Color(0.78f, 0.79f, 0.82f);
        public static readonly Color Carbon = new Color(0.06f, 0.065f, 0.075f);
        public static readonly Color CarbonPanel = new Color(0.09f, 0.095f, 0.11f, 0.92f);
        public static readonly Color Green = new Color(0.0f, 0.53f, 0.32f);
        public static readonly Color White = new Color(0.96f, 0.96f, 0.96f);
        public static readonly Color Gold = new Color(0.86f, 0.68f, 0.22f);
        public static readonly Color Dim = new Color(0.62f, 0.64f, 0.68f);
    }

    /// <summary>
    /// Builds uGUI from code: canvases, panels, labels, buttons, sliders and option pickers in the
    /// SommyartGT style. Every button it makes takes a real action; nothing is decorative.
    /// </summary>
    public static class UIKit
    {
        private static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Canvas CreateCanvas(string name, int sortOrder = 0, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            UnityEngine.Object.DontDestroyOnLoad(es);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Anchors a rect: anchor min/max in 0..1, then offsets in reference pixels.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Fill(this RectTransform rt) => rt.Place(Vector2.zero, Vector2.one);

        /// <summary>Fixed-size rect at an anchor point.</summary>
        public static RectTransform At(this RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Panel(string name, Transform parent, Color colour)
        {
            RectTransform rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = colour;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size = 28,
            TextAnchor align = TextAnchor.MiddleLeft, Color? colour = null, FontStyle style = FontStyle.Normal)
        {
            RectTransform rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = colour ?? Brand.White;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static void Shadow(Graphic g, float distance = 2f)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.7f);
            s.effectDistance = new Vector2(distance, -distance);
        }

        public static Button Button(string name, Transform parent, string label, UnityAction onClick,
            int fontSize = 30, Color? colour = null)
        {
            Image bg = Panel(name, parent, colour ?? new Color(0.14f, 0.145f, 0.16f, 0.95f));
            var button = bg.gameObject.AddComponent<Button>();
            ColorBlock cb = button.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.25f, 0.55f, 0.55f);
            cb.selectedColor = new Color(1.3f, 0.5f, 0.5f);
            cb.pressedColor = new Color(0.8f, 0.3f, 0.3f);
            cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            cb.colorMultiplier = 1.6f;
            button.colors = cb;
            button.targetGraphic = bg;
            // Red accent stripe on the left edge.
            Image stripe = Panel("Accent", bg.transform, Brand.Red);
            stripe.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(6f, 0f));
            stripe.raycastTarget = false;
            Text t = Label("Label", bg.transform, label, fontSize, TextAnchor.MiddleCenter, Brand.White, FontStyle.Bold);
            t.rectTransform.Fill();
            if (onClick != null) button.onClick.AddListener(onClick);
            return button;
        }

        public static void SetLabel(this Button b, string text) => b.GetComponentInChildren<Text>().text = text;

        public static VerticalLayoutGroup VerticalList(RectTransform rt, float spacing = 14f, int padding = 0)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;
            return v;
        }

        public static LayoutElement Height(Component c, float height)
        {
            var le = c.gameObject.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return le;
        }

        /// <summary>
        /// A "&lt; value &gt;" picker row: label on the left, arrows change the value.
        /// Returns a refresh action so callers can update the value text.
        /// </summary>
        public static Action OptionRow(Transform parent, string label, Func<string> value, Action<int> change)
        {
            RectTransform row = Rect(label, parent);
            Height(row, 64f);
            Image bg = row.gameObject.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.125f, 0.14f, 0.9f);
            Text l = Label("Name", row, label, 28, TextAnchor.MiddleLeft, Brand.Dim);
            l.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0.45f, 1f), new Vector2(24f, 0f), Vector2.zero);
            Text v = Label("Value", row, value(), 28, TextAnchor.MiddleCenter, Brand.White, FontStyle.Bold);
            v.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.94f, 1f), new Vector2(64f, 0f), new Vector2(-64f, 0f));
            Action refresh = () => v.text = value();
            Button left = Button("Prev", row, "<", () => { change(-1); refresh(); }, 32);
            ((RectTransform)left.transform).Place(new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.9f), Vector2.zero, new Vector2(60f, 0f));
            Button right = Button("Next", row, ">", () => { change(1); refresh(); }, 32);
            ((RectTransform)right.transform).Place(new Vector2(0.94f, 0.1f), new Vector2(0.94f, 0.9f), new Vector2(-60f, 0f), Vector2.zero);
            return refresh;
        }

        public static Slider Slider(Transform parent, string label, float min, float max, float value, Action<float> changed)
        {
            RectTransform row = Rect(label, parent);
            Height(row, 64f);
            row.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.125f, 0.14f, 0.9f);
            Text l = Label("Name", row, label, 28, TextAnchor.MiddleLeft, Brand.Dim);
            l.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0.45f, 1f), new Vector2(24f, 0f), Vector2.zero);

            RectTransform sr = Rect("Slider", row).Place(new Vector2(0.5f, 0.3f), new Vector2(0.94f, 0.7f));
            var slider = sr.gameObject.AddComponent<Slider>();
            Image track = Panel("Track", sr, new Color(0.25f, 0.26f, 0.28f));
            track.rectTransform.Fill();
            RectTransform fillArea = Rect("FillArea", sr).Fill();
            Image fill = Panel("Fill", fillArea, Brand.Red);
            fill.rectTransform.Fill();
            RectTransform handleArea = Rect("HandleArea", sr).Fill();
            Image handle = Panel("Handle", handleArea, Brand.White);
            handle.rectTransform.sizeDelta = new Vector2(24f, 0f);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.onValueChanged.AddListener(v => changed(v));
            return slider;
        }

        public static RawImage Picture(string name, Transform parent, Texture texture)
        {
            RectTransform rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = texture;
            img.raycastTarget = false;
            return img;
        }

        public static string FormatTime(float seconds)
        {
            if (seconds <= 0f || float.IsInfinity(seconds) || float.IsNaN(seconds)) return "--:--.---";
            int m = (int)(seconds / 60f);
            float s = seconds - m * 60f;
            return $"{m:00}:{s:00.000}";
        }

        public static string Ordinal(int n)
        {
            if (n % 100 is 11 or 12 or 13) return n + "th";
            return n + (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        }
    }
}
