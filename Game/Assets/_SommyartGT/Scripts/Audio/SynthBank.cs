using System;
using UnityEngine;

namespace SommyartGT.Audio
{
    /// <summary>
    /// Sound effects made in code at start-up (no recorded or downloaded audio): engine loops,
    /// tyre squeal, wind, impacts, countdown beeps and menu clicks. Each clip is generated once
    /// and shared, so the cost is a few milliseconds when the game starts.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SynthBank
    {
        public const int Rate = 44100;
        /// <summary>Engine rpm each loop represents (V8 firing frequency = rpm / 15 Hz).</summary>
        public const float EngineLowRpm = 2500f, EngineHighRpm = 6000f;

        private static AudioClip _engineLow, _engineHigh, _skid, _wind, _impact, _scrape, _beep, _beepGo, _click;

        public static AudioClip EngineLow => _engineLow ??= Engine("EngineLow", 0.55f, EngineLowRpm / 15f);
        public static AudioClip EngineHigh => _engineHigh ??= Engine("EngineHigh", 1f, EngineHighRpm / 15f);
        public static AudioClip Skid => _skid ??= Make("Skid", 1.0f, SkidSample);
        public static AudioClip Wind => _wind ??= Make("Wind", 2.0f, WindSample);
        public static AudioClip Impact => _impact ??= Make("Impact", 0.6f, ImpactSample, loop: false);
        public static AudioClip Scrape => _scrape ??= Make("Scrape", 1.0f, ScrapeSample);
        public static AudioClip Beep => _beep ??= Make("Beep", 0.25f, (t, i) => Tone(t, 660f, 0.25f), loop: false);
        public static AudioClip BeepGo => _beepGo ??= Make("BeepGo", 0.6f, (t, i) => Tone(t, 1320f, 0.6f), loop: false);
        public static AudioClip Click => _click ??= Make("Click", 0.05f, (t, i) => Mathf.Sin(t * 2f * Mathf.PI * 1800f) * Mathf.Exp(-t * 90f) * 0.5f, loop: false);

        private static AudioClip Make(string name, float seconds, Func<float, int, float> sample, bool loop = true)
        {
            int n = Mathf.RoundToInt(seconds * Rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            _rng = rng;
            for (int i = 0; i < n; i++) data[i] = sample(i / (float)Rate, i);
            if (loop)
            {
                // Crossfade the ends so the loop has no click.
                int fade = Mathf.Min(n / 8, Rate / 20);
                for (int i = 0; i < fade; i++)
                {
                    float a = i / (float)fade;
                    data[i] = data[i] * a + data[n - fade + i] * (1f - a);
                }
                Array.Resize(ref data, n - fade);
            }
            AudioClip clip = AudioClip.Create("SGT_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static System.Random _rng;
        private static float Noise() => (float)(_rng.NextDouble() * 2.0 - 1.0);

        /// <summary>
        /// A four-stroke engine note: firing pulses at the base frequency with harmonics, a little
        /// roughness, and (for the high clip) more upper harmonics and intake rasp.
        /// </summary>
        private static AudioClip Engine(string name, float brightness, float f)
        {
            float lp = 0f;
            return Make(name, 1.0f, (t, i) =>
            {
                float s = 0f;
                for (int h = 1; h <= 10; h++)
                {
                    float amp = 1f / Mathf.Pow(h, 1.25f - brightness * 0.45f);
                    if (h % 2 == 0) amp *= 1.3f;      // even harmonics give the V8-style burble
                    s += Mathf.Sin(t * 2f * Mathf.PI * f * h + h * 0.7f) * amp;
                }
                // Combustion roughness, slightly random per cycle.
                float cycle = Mathf.Repeat(t * f, 1f);
                s *= 0.85f + 0.15f * Mathf.Sin(t * 2f * Mathf.PI * f * 0.25f);
                float rasp = Noise() * (0.08f + 0.18f * brightness) * Mathf.Exp(-cycle * 6f);
                lp += (s * 0.22f + rasp - lp) * (0.25f + 0.5f * brightness);
                return Mathf.Clamp(lp, -1f, 1f) * 0.8f;
            });
        }

        private static float SkidSample(float t, int i)
        {
            // Tyre squeal: a wavering tone around 900 Hz with rubbery noise.
            float wobble = 1f + 0.03f * Mathf.Sin(t * 2f * Mathf.PI * 7f);
            float tone = Mathf.Sin(t * 2f * Mathf.PI * 880f * wobble) * 0.35f + Mathf.Sin(t * 2f * Mathf.PI * 1310f * wobble) * 0.15f;
            return (tone + Noise() * 0.2f) * 0.6f;
        }

        private static float _windLp;
        private static float WindSample(float t, int i)
        {
            _windLp += (Noise() - _windLp) * 0.04f;
            return _windLp * 2.2f * (0.8f + 0.2f * Mathf.Sin(t * 2f * Mathf.PI * 0.5f));
        }

        private static float ImpactSample(float t, int i)
        {
            float body = Mathf.Sin(t * 2f * Mathf.PI * (70f + 40f * Mathf.Exp(-t * 20f))) * Mathf.Exp(-t * 9f);
            float crunch = Noise() * Mathf.Exp(-t * 18f) * 0.6f;
            return Mathf.Clamp((body + crunch) * 0.9f, -1f, 1f);
        }

        private static float _scrapeLp;
        private static float ScrapeSample(float t, int i)
        {
            _scrapeLp += (Noise() - _scrapeLp) * 0.35f;
            return (_scrapeLp * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 2400f) * 0.08f * Noise()) * 0.7f;
        }

        private static float Tone(float t, float hz, float length)
        {
            float env = Mathf.Clamp01(t * 200f) * Mathf.Clamp01((length - t) * 30f);
            return Mathf.Sin(t * 2f * Mathf.PI * hz) * 0.5f * env;
        }
    }
}
