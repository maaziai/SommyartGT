using SommyartGT.Core;
using SommyartGT.Vehicles;
using UnityEngine;

namespace SommyartGT.Audio
{
    /// <summary>
    /// Sound for one car: two engine loops crossfaded and pitched by rpm and throttle, tyre squeal
    /// from wheel slip, wind at speed, impacts and barrier scrapes. Volumes follow the Engine and
    /// Effects settings. Uses <see cref="SynthBank"/> clips, so it needs no audio files.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class CarAudio : MonoBehaviour
    {
        [Tooltip("Engine loudness for this car; the player's own car is a little louder")]
        public float engineVolume = 0.7f;

        private VehicleController _car;
        private AudioSource _low, _high, _skid, _wind, _scrape, _oneShot;
        private float _scrapeTimer;

        private void Awake() => _car = GetComponent<VehicleController>();

        private void Start()
        {
            _low = Loop("EngineLow", SynthBank.EngineLow);
            _high = Loop("EngineHigh", SynthBank.EngineHigh);
            _skid = Loop("Skid", SynthBank.Skid);
            _wind = Loop("Wind", SynthBank.Wind);
            _scrape = Loop("Scrape", SynthBank.Scrape);
            _oneShot = Loop("Impacts", null);
            _oneShot.loop = false;
            _oneShot.volume = 1f;   // PlayOneShot scales by this; the loops above start at 0 and are driven every frame
            _car.Impact += OnImpact;
        }

        private void OnDestroy()
        {
            if (_car != null) _car.Impact -= OnImpact;
        }

        private AudioSource Loop(string name, AudioClip clip)
        {
            var go = new GameObject("Audio_" + name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.minDistance = 6f;
            s.maxDistance = 220f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.dopplerLevel = 0.3f;
            s.volume = 0f;
            if (clip != null) s.Play();
            return s;
        }

        private void OnImpact(float deltaV, Vector3 point)
        {
            if (deltaV < 1.5f) return;
            _oneShot.transform.position = point;
            _oneShot.pitch = Random.Range(0.85f, 1.15f);
            _oneShot.PlayOneShot(SynthBank.Impact, Mathf.Clamp01(deltaV / 12f) * GameSettings.EffectsVolume);
            _scrapeTimer = 0.4f;
        }

        private void Update()
        {
            if (_low == null) return;
            float engineVol = engineVolume * GameSettings.EngineVolume;
            float fx = GameSettings.EffectsVolume;
            bool paused = Time.timeScale < 0.01f;

            // Engine: each loop is made for one rpm, so pitch = rpm / that rpm.
            float rpm = Mathf.Max(_car.EngineRpm, _car.spec.idleRpm);
            float blend = Mathf.InverseLerp(_car.spec.maxRpm * 0.35f, _car.spec.maxRpm * 0.75f, rpm);
            float load = 0.55f + 0.45f * _car.Throttle;
            _low.pitch = Mathf.Clamp(rpm / SynthBank.EngineLowRpm, 0.3f, 3f);
            _high.pitch = Mathf.Clamp(rpm / SynthBank.EngineHighRpm, 0.3f, 3f);
            _low.volume = paused ? 0f : engineVol * load * (1f - blend * 0.7f);
            _high.volume = paused ? 0f : engineVol * load * blend;

            // Tyres: the largest slip of the grounded wheels.
            float slip = 0f;
            foreach (VehicleController.WheelTelemetry w in _car.Telemetry)
            {
                if (!w.Grounded) continue;
                slip = Mathf.Max(slip, Mathf.Abs(w.SidewaysSlip) * 1.4f, Mathf.Abs(w.ForwardSlip));
            }
            float squeal = Mathf.InverseLerp(0.25f, 0.9f, slip) * Mathf.Clamp01(_car.SpeedKmh / 25f);
            _skid.volume = paused ? 0f : Mathf.MoveTowards(_skid.volume, squeal * 0.55f * fx, Time.unscaledDeltaTime * 4f);
            _skid.pitch = 0.9f + 0.2f * squeal;

            float speed01 = Mathf.Clamp01(_car.SpeedKmh / 260f);
            _wind.volume = paused ? 0f : speed01 * speed01 * 0.5f * fx;
            _wind.pitch = 0.8f + speed01 * 0.6f;

            _scrapeTimer -= Time.deltaTime;
            _scrape.volume = paused || _scrapeTimer <= 0f ? 0f : Mathf.Clamp01(_car.SpeedKmh / 80f) * 0.4f * fx;
        }

        private void OnCollisionStay(Collision c)
        {
            // Rubbing along a barrier keeps the scrape going.
            if (c.relativeVelocity.magnitude > 3f) _scrapeTimer = 0.15f;
        }
    }
}
