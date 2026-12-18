using System.Collections.Generic;
using SommyartGT.Core;
using SommyartGT.Racing;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SommyartGT.Environment
{
    /// <summary>
    /// Race-scene effects that follow the graphics setting:
    /// Medium and up: speed lines streaming past the camera above 120 km/h.
    /// High and up: camera motion blur, chromatic fringe, and a reflection probe that travels with
    /// player 1's car so the paint reflects the road and buildings it is driving past.
    /// Low (and phones by default) keeps only the base grade, for frame rate.
    /// </summary>
    public class VisualQuality : MonoBehaviour
    {
        public const int MediumQuality = 1, HighQuality = 2;
        public const float SpeedLinesFromKmh = 120f;

        private RaceManager _race;
        private Volume _volume;
        private ReflectionProbe _probe;
        private readonly List<(RaceManager.PlayerView view, ParticleSystem lines)> _lines = new List<(RaceManager.PlayerView, ParticleSystem)>();

        /// <summary>True when the moving car reflections are on (High and up).</summary>
        public bool CarReflections => _probe != null && _probe.enabled;
        public bool MotionBlurOn { get; private set; }
        public int SpeedLineSystems => _lines.Count;

        private void Start()
        {
            _race = RaceManager.Current != null ? RaceManager.Current : FindAnyObjectByType<RaceManager>();
            _volume = FindAnyObjectByType<Volume>();
            if (_race != null)
                foreach (RaceManager.PlayerView view in _race.Players)
                    if (view.camera != null) _lines.Add((view, MakeSpeedLines(view.camera.transform)));
            MakeProbe();
            GameSettings.Changed += Apply;
            Apply();
        }

        private void OnDestroy() => GameSettings.Changed -= Apply;

        private void Apply()
        {
            int q = GameSettings.Quality;
            bool high = q >= HighQuality;
            MotionBlurOn = high;
            if (_volume != null)
            {
                VolumeProfile p = _volume.profile;   // per-scene copy, so the shared asset is untouched
                if (p.TryGet(out MotionBlur blur)) blur.active = high;
                if (p.TryGet(out ChromaticAberration ca)) ca.active = high;
            }
            if (_probe != null) _probe.enabled = high;
            foreach (var (_, lines) in _lines) lines.gameObject.SetActive(q >= MediumQuality);
        }

        private void LateUpdate()
        {
            if (_race == null) return;
            foreach (var (view, lines) in _lines)
            {
                if (!lines.gameObject.activeSelf || view.racer == null) continue;
                float kmh = view.racer.Car.SpeedKmh;
                var emission = lines.emission;
                emission.rateOverTime = kmh > SpeedLinesFromKmh ? Mathf.Lerp(10f, 70f, Mathf.InverseLerp(SpeedLinesFromKmh, 260f, kmh)) : 0f;
            }
            if (_probe != null && _probe.enabled && _race.Players.Count > 0 && _race.Players[0].racer != null)
                _probe.transform.position = _race.Players[0].racer.transform.position + Vector3.up * 1.2f;
        }

        private void MakeProbe()
        {
            var go = new GameObject("CarReflectionProbe");
            go.transform.SetParent(transform, false);
            _probe = go.AddComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Realtime;
            _probe.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;   // one face a frame: cheap
            _probe.resolution = 128;
            _probe.size = new Vector3(60f, 30f, 60f);
            _probe.importance = 10;
            _probe.farClipPlane = 400f;
            _probe.hdr = true;
            _probe.enabled = false;
        }

        private static ParticleSystem MakeSpeedLines(Transform cam)
        {
            var go = new GameObject("SpeedLines");
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0f, 0f, 14f);
            go.transform.localRotation = Quaternion.identity;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.35f;
            main.startSpeed = -45f;                   // towards and past the camera
            main.startSize = 0.05f;
            main.startColor = new Color(1f, 1f, 1f, 0.35f);
            main.maxParticles = 120;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;   // straight along the view axis
            shape.angle = 0f;
            shape.radius = 7f;
            shape.radiusThickness = 0.35f;            // ring: lines stay at the edges, away from the car
            shape.rotation = Vector3.zero;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 2f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var template = Resources.Load<Material>("Effects/M_ParticleUnlit");
            if (template != null) r.sharedMaterial = template;
            ps.Play();
            return ps;
        }
    }
}
