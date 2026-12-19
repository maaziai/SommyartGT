using System;
using UnityEngine;

namespace SommyartGT.UI
{
    /// <summary>Crisp shapes for the race display, drawn once from code: discs, rings, arrows and pedals.</summary>
    public static class HudArt
    {
        private static Sprite _disc, _ring, _gauge, _chevron, _pause, _camera, _pedal;

        public static Sprite Disc => _disc != null ? _disc : _disc = Draw("Disc", 256, p => p.magnitude - 0.98f);
        public static Sprite Ring => _ring != null ? _ring : _ring = Draw("Ring", 256, p => Mathf.Abs(p.magnitude - 0.955f) - 0.022f);
        public static Sprite Gauge => _gauge != null ? _gauge : _gauge = Draw("Gauge", 256, p => Mathf.Abs(p.magnitude - 0.90f) - 0.06f);

        /// <summary>An arrow head pointing left; rotate it for right.</summary>
        public static Sprite Chevron => _chevron != null ? _chevron : _chevron = Draw("Chevron", 128, p =>
            Mathf.Min(Segment(p, new Vector2(0.28f, 0.62f), new Vector2(-0.34f, 0f)),
                Segment(p, new Vector2(0.28f, -0.62f), new Vector2(-0.34f, 0f))) - 0.13f);

        public static Sprite Pause => _pause != null ? _pause : _pause = Draw("Pause", 128, p =>
            Box(new Vector2(Mathf.Abs(p.x) - 0.30f, p.y), new Vector2(0.15f, 0.58f), 0.06f));

        public static Sprite Camera => _camera != null ? _camera : _camera = Draw("Camera", 128, p =>
        {
            float body = Mathf.Min(Box(p + new Vector2(0f, 0.08f), new Vector2(0.80f, 0.48f), 0.12f),
                Box(p - new Vector2(0f, 0.48f), new Vector2(0.30f, 0.16f), 0.06f));
            float lens = Mathf.Abs((p + new Vector2(0f, 0.08f)).magnitude - 0.28f) - 0.07f;
            return Mathf.Max(body, -lens);
        });

        /// <summary>A rounded pedal pad with grip bars cut through it.</summary>
        public static Sprite Pedal => _pedal != null ? _pedal : _pedal = Draw("Pedal", 256, p =>
        {
            float pad = Box(p, new Vector2(0.94f, 0.94f), 0.22f);
            float bars = float.MaxValue;
            for (int i = -1; i <= 1; i++) bars = Mathf.Min(bars, Box(p - new Vector2(0f, 0.16f + i * 0.28f), new Vector2(0.52f, 0.05f), 0.05f));
            return Mathf.Max(pad, -bars);
        });

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            return (pa - ba * Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude)).magnitude;
        }

        private static float Box(Vector2 p, Vector2 half, float round)
        {
            var q = new Vector2(Mathf.Abs(p.x) - half.x + round, Mathf.Abs(p.y) - half.y + round);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - round;
        }

        /// <summary>Fills a texture from a signed distance (negative inside) over the square -1..1, with smooth edges.</summary>
        private static Sprite Draw(string name, int n, Func<Vector2, float> distance)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Hud_" + name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = distance(new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(0.5f - d * n * 0.5f)));
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
        }
    }

    /// <summary>Keeps a full-screen rect inside the part of the screen free of notches and rounded corners.</summary>
    public class SafeArea : MonoBehaviour
    {
        private Rect _applied;

        private void OnEnable() => Fit();
        private void Update() => Fit();

        private void Fit()
        {
            Rect safe = Screen.safeArea;
            if (safe == _applied || Screen.width <= 0 || Screen.height <= 0 || safe.width <= 0f) return;
            _applied = safe;
            ((RectTransform)transform).Place(new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height),
                new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height));
        }
    }
}
