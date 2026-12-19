using SommyartGT.Racing;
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

        [Header("A sky for each condition (empty: the day sky, darkened)")]
        public Material skySunset;
        public Material skyOvercast;
        public Material skyNight;
        public Vector3 sunsetSun = new Vector3(14f, -110f, 0f);
        public Material rainMaterial;

        /// <summary>Street lamps light the road only this near a player; phones cannot draw them all.</summary>
        public const float LampReach = 120f;
        private StreetLamp[] _lamps = System.Array.Empty<StreetLamp>();
        private bool _lampsWanted;
        private float _nextLampCheck;
        private Vector3 _lastEye;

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

            Material sky = t == TimeOfDay.Night ? skyNight : t == TimeOfDay.Sunset ? skySunset : wet ? skyOvercast : _sky;
            bool photographed = sky != null && sky != _sky;      // a sky of its own for this hour, already at the right brightness
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            switch (t)
            {
                case TimeOfDay.Day:
                    SetSun(_builtSun.eulerAngles, wet ? 1.0f : 2.1f, wet ? new Color(0.92f, 0.96f, 1f) : new Color(1f, 0.94f, 0.83f));
                    RenderSettings.ambientIntensity = wet ? 1.1f : DayAmbient;
                    break;
                case TimeOfDay.Sunset:
                    SetSun(sunsetSun, wet ? 1.1f : 2.4f, new Color(1f, 0.66f, 0.40f));
                    RenderSettings.ambientIntensity = 1.5f;
                    break;
                case TimeOfDay.Night:
                    // The night sky gives almost no light of its own: a fixed city glow keeps walls and cars readable.
                    SetSun(new Vector3(35f, 40f, 0f), 0.35f, new Color(0.55f, 0.65f, 1f));
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                    RenderSettings.ambientSkyColor = new Color(0.38f, 0.42f, 0.58f);
                    RenderSettings.ambientEquatorColor = new Color(0.46f, 0.40f, 0.36f);
                    RenderSettings.ambientGroundColor = new Color(0.26f, 0.23f, 0.20f);
                    break;
            }
            RenderSettings.fogColor = t == TimeOfDay.Night ? new Color(0.10f, 0.11f, 0.16f)
                : t == TimeOfDay.Sunset ? new Color(0.78f, 0.62f, 0.50f)
                : wet ? new Color(0.60f, 0.64f, 0.68f) : new Color(0.71f, 0.79f, 0.87f);
            RenderSettings.fogEndDistance = wet ? 700f : _builtFogEnd;
            if (photographed)
            {
                RenderSettings.skybox = sky;
            }
            else if (_sky != null)
            {
                // No sky photo for this hour: darken the daytime one.
                float k = t == TimeOfDay.Night ? 0.06f : t == TimeOfDay.Sunset ? 0.65f : wet ? 0.6f : 1f;
                _sky.SetFloat("_Exposure", _skyExposure * k);
                RenderSettings.skybox = _sky;
            }
            DynamicGI.UpdateEnvironment();     // ambient light and reflections follow the sky
            _lamps = FindObjectsByType<StreetLamp>(FindObjectsSortMode.None);
            _lampsWanted = t != TimeOfDay.Day;
            _nextLampCheck = 0f;
            foreach (StreetLamp lamp in _lamps) lamp.SetOn(false);     // the ones near a player come on in LateUpdate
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
            _rain = RainEffect.Create(transform, rainMaterial);
        }

        private void LateUpdate()
        {
            // Rain follows the main camera, ahead of it by how far the car moves while a drop falls.
            if (_rain != null && Camera.main != null)
            {
                Transform eye = Camera.main.transform;
                Vector3 velocity = Time.deltaTime > 0f ? (eye.position - _lastEye) / Time.deltaTime : Vector3.zero;
                _lastEye = eye.position;
                Vector3 ahead = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized * 10f
                              + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(velocity, Vector3.up), 90f) * 0.45f;
                _rain.transform.position = eye.position + ahead + Vector3.up * 11f;
            }
            if (Time.time >= _nextLampCheck)
            {
                _nextLampCheck = Time.time + 0.25f;
                LightTheWay();
            }
        }

        /// <summary>Street lamps near each player, and the players' headlight beams, for sunset and night.</summary>
        private void LightTheWay()
        {
            RaceManager race = RaceManager.Current;
            if (race == null) return;
            if (_lampsWanted)
            {
                foreach (StreetLamp lamp in _lamps)
                {
                    bool near = false;
                    foreach (var p in race.Players)
                    {
                        if (p.racer != null && p.racer.Car != null
                            && (lamp.transform.position - p.racer.Car.transform.position).sqrMagnitude < LampReach * LampReach) near = true;
                    }
                    if (lamp.IsOn != near) lamp.SetOn(near);
                }
            }
            foreach (var p in race.Players)
            {
                if (p.racer != null && p.racer.Car != null) HeadlightBeam.Set(p.racer.Car.transform, timeOfDay == TimeOfDay.Night);
            }
        }
    }

    /// <summary>One soft beam on the road ahead of a player's car. It sits above the car so the light reaches the road instead of skimming it.</summary>
    public static class HeadlightBeam
    {
        public const string Name = "HeadlightBeam";

        public static void Set(Transform car, bool on)
        {
            Transform beam = car.Find(Name);
            if (beam == null)
            {
                if (!on) return;
                beam = new GameObject(Name).transform;
                beam.SetParent(car, false);
                beam.localPosition = new Vector3(0f, 4f, -1.5f);
                beam.localRotation = Quaternion.Euler(10f, 0f, 0f);
                Light l = beam.gameObject.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 62f;
                l.innerSpotAngle = 14f;
                l.range = 75f;
                l.intensity = 1100f;
                l.color = new Color(1f, 0.95f, 0.86f);
                l.shadows = LightShadows.None;
            }
            beam.gameObject.SetActive(on);
        }
    }

    /// <summary>Builds a light rain particle system from code (no texture needed).</summary>
    public static class RainEffect
    {
        public static ParticleSystem Create(Transform parent, Material material)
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
            main.startSizeX = 0.012f;
            main.startSizeY = 0.7f;
            main.startSizeZ = 0.012f;
            main.maxParticles = 2500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.35f);
            var emission = ps.emission;
            emission.rateOverTime = 1800f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 44f, 2f);       // a flat sheet of cloud: the box sends drops along its own z
            shape.rotation = new Vector3(90f, 0f, 0f);    // turned to point down
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.03f;
            renderer.lengthScale = 1f;
            if (material != null) renderer.sharedMaterial = material;
            else
            {
                renderer.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                renderer.material.SetColor("_BaseColor", new Color(0.8f, 0.85f, 0.95f, 0.35f));
            }
            ps.Play();
            return ps;
        }
    }
}
