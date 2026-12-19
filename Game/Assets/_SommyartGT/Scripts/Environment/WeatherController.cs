using SommyartGT.Vehicles;
using UnityEngine;

namespace SommyartGT.Environment
{
    public enum Weather { Dry, Wet }
    public enum TimeOfDay { Day, Sunset, Night }

    /// <summary>
    /// Dry or wet road and day, sunset or night lighting for a track. Wet roads look glossy,
    /// get rain particles around each camera and lower tyre grip for every car.
    /// </summary>
    public class WeatherController : MonoBehaviour
    {
        public const float WetGrip = 0.78f;
        public const float DayAmbient = 1.3f;

        public Light sun;
        public Material roadMaterial;
        public Material shoulderMaterial;
        public Weather weather = Weather.Dry;
        public TimeOfDay timeOfDay = TimeOfDay.Day;

        public static WeatherController Current { get; private set; }
        public float GripMultiplier => weather == Weather.Wet ? WetGrip : 1f;

        private float _roadSmoothnessDry = 0.18f, _shoulderSmoothnessDry = 0.1f;
        private ParticleSystem _rain;

        private Quaternion _builtSun = Quaternion.Euler(42f, -60f, 0f);
        private float _builtFogEnd = 1600f;
        private Material _sky;
        private float _skyExposure = 1f;

        private void Awake()
        {
            Current = this;
            // The scene builder lines the sun up with the sky photo; daytime keeps that.
            if (sun != null) _builtSun = sun.transform.rotation;
            _builtFogEnd = RenderSettings.fogEndDistance;
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
            {
                _sky = new Material(RenderSettings.skybox);   // a copy, so the asset is never changed
                _skyExposure = _sky.GetFloat("_Exposure");
                RenderSettings.skybox = _sky;
            }
            if (roadMaterial != null) _roadSmoothnessDry = roadMaterial.GetFloat("_Smoothness");
            if (shoulderMaterial != null) _shoulderSmoothnessDry = shoulderMaterial.GetFloat("_Smoothness");
        }

        private bool _applied;

        // The inspector's choice is used when nothing else sets the conditions (a race sets them from RaceSession).
        private void Start()
        {
            if (!_applied) Apply(weather, timeOfDay);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_sky != null) Destroy(_sky);
            // Shared materials: put them back as they were so the asset is not left wet.
            if (roadMaterial != null) roadMaterial.SetFloat("_Smoothness", _roadSmoothnessDry);
            if (shoulderMaterial != null) shoulderMaterial.SetFloat("_Smoothness", _shoulderSmoothnessDry);
        }

        public void Apply(Weather w, TimeOfDay t)
        {
            _applied = true;
            weather = w;
            timeOfDay = t;
            bool wet = w == Weather.Wet;
            if (roadMaterial != null) roadMaterial.SetFloat("_Smoothness", wet ? 0.82f : _roadSmoothnessDry);
            if (shoulderMaterial != null) shoulderMaterial.SetFloat("_Smoothness", wet ? 0.6f : _shoulderSmoothnessDry);

            switch (t)
            {
                case TimeOfDay.Day:
                    SetSun(_builtSun.eulerAngles, wet ? 0.9f : 2.1f, new Color(1f, 0.94f, 0.83f));
                    RenderSettings.ambientIntensity = wet ? 1.0f : DayAmbient;
                    break;
                case TimeOfDay.Sunset:
                    SetSun(new Vector3(9f, -110f, 0f), wet ? 0.7f : 1.3f, new Color(1f, 0.6f, 0.35f));
                    RenderSettings.ambientIntensity = 0.7f;
                    break;
                case TimeOfDay.Night:
                    SetSun(new Vector3(35f, 40f, 0f), 0.08f, new Color(0.55f, 0.65f, 1f));
                    RenderSettings.ambientIntensity = 0.25f;
                    break;
            }
            RenderSettings.fogColor = t == TimeOfDay.Night ? new Color(0.05f, 0.06f, 0.09f)
                : wet ? new Color(0.55f, 0.58f, 0.6f)
                : t == TimeOfDay.Sunset ? new Color(0.80f, 0.66f, 0.54f) : new Color(0.71f, 0.79f, 0.87f);
            RenderSettings.fogEndDistance = wet ? 700f : _builtFogEnd;
            if (_sky != null)
            {
                // Darken the photographed sky for sunset and night, and relight the scene from it.
                float k = t == TimeOfDay.Night ? 0.06f : t == TimeOfDay.Sunset ? 0.65f : wet ? 0.6f : 1f;
                _sky.SetFloat("_Exposure", _skyExposure * k);
                DynamicGI.UpdateEnvironment();
            }
            foreach (StreetLamp lamp in FindObjectsByType<StreetLamp>(FindObjectsSortMode.None)) lamp.SetOn(t != TimeOfDay.Day);
            foreach (VehicleController car in FindObjectsByType<VehicleController>(FindObjectsSortMode.None)) car.SetSurfaceGrip(GripMultiplier);
            SetRain(wet);
        }

        private void SetSun(Vector3 euler, float intensity, Color colour)
        {
            if (sun == null) return;
            sun.transform.rotation = Quaternion.Euler(euler);
            sun.intensity = intensity;
            sun.color = colour;
        }

        private void SetRain(bool on)
        {
            if (!on)
            {
                if (_rain != null) Destroy(_rain.gameObject);
                return;
            }
            if (_rain != null) return;
            _rain = RainEffect.Create(transform);
        }

        private void LateUpdate()
        {
            // Rain follows the main camera so it always falls around the player.
            if (_rain != null && Camera.main != null)
            {
                _rain.transform.position = Camera.main.transform.position + Vector3.up * 12f;
            }
        }
    }

    /// <summary>Builds a light rain particle system from code (no texture needed).</summary>
    public static class RainEffect
    {
        public static ParticleSystem Create(Transform parent)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 22f;
            main.startSize3D = true;
            main.startSizeX = 0.02f;
            main.startSizeY = 0.7f;
            main.startSizeZ = 0.02f;
            main.maxParticles = 2500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.35f);
            var emission = ps.emission;
            emission.rateOverTime = 1800f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 1f, 40f);
            shape.rotation = new Vector3(90f, 0f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.03f;
            renderer.lengthScale = 1f;
            renderer.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            renderer.material.SetColor("_BaseColor", new Color(0.8f, 0.85f, 0.95f, 0.35f));
            ps.Play();
            return ps;
        }
    }
}
