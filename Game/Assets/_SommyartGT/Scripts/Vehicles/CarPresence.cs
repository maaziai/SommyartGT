using UnityEngine;

namespace SommyartGT.Vehicles
{
    /// <summary>
    /// Looks only, no physics: a soft dark patch where the car meets the ground (so it never seems to
    /// float, on any graphics setting), and body lean, dive and squat on top of the real suspension.
    /// </summary>
    public class CarPresence : MonoBehaviour
    {
        [Tooltip("Flat quad with the soft shadow picture")]
        public Renderer contactShadow;
        public Vector2 shadowSize = new Vector2(2.3f, 5f);
        [Range(0f, 1f)] public float shadowStrength = 0.75f;

        // Degrees per m/s², and the most the body may move: the arches leave about 4 cm above the tyres.
        private const float RollPerAccel = 0.16f, PitchPerAccel = 0.11f, MaxRoll = 1.8f, MaxPitch = 1.3f;
        private const float SpringHz = 2.0f, Damping = 0.45f, PivotHeight = 0.35f;
        private const float ShadowLift = 0.03f;

        private VehicleController _car;
        private Transform _sprung;
        private Vector3 _lastVelocity, _accel;
        private Vector2 _lean, _leanRate;   // x = pitch, y = roll
        private MaterialPropertyBlock _block;
        private float _shadowAlpha = 1f;

        /// <summary>The extra pitch (x) and roll (y) of the body now, in degrees.</summary>
        public Vector2 Lean => _lean;

        private void Awake()
        {
            _car = GetComponent<VehicleController>();
            _block = new MaterialPropertyBlock();
            Transform model = transform.Find("Model");
            if (model == null) return;
            _sprung = new GameObject("Sprung").transform;
            _sprung.SetParent(model, false);
            _sprung.position = transform.TransformPoint(0f, PivotHeight, 0f);
            _sprung.rotation = transform.rotation;
            for (int i = model.childCount - 1; i >= 0; i--)
            {
                Transform child = model.GetChild(i);
                if (child == _sprung || child.name.StartsWith("Wheel_") || child.name == "COL_Body") continue;
                child.SetParent(_sprung, true);
            }
        }

        private void FixedUpdate()
        {
            if (_car == null || _car.Body == null) return;
            Vector3 v = _car.Body.linearVelocity;
            Vector3 a = transform.InverseTransformDirection(v - _lastVelocity) / Time.fixedDeltaTime;
            _lastVelocity = v;
            _accel = a.sqrMagnitude > 3600f ? Vector3.zero : Vector3.Lerp(_accel, a, 0.25f);   // ignore crashes and respawns
        }

        private void LateUpdate()
        {
            UpdateLean(Mathf.Min(Time.deltaTime, 0.04f));
            UpdateShadow();
        }

        private void UpdateLean(float dt)
        {
            if (_sprung == null || dt <= 0f) return;
            var target = new Vector2(Mathf.Clamp(-_accel.z * PitchPerAccel, -MaxPitch, MaxPitch),
                                     Mathf.Clamp(_accel.x * RollPerAccel, -MaxRoll, MaxRoll));
            const float w = 2f * Mathf.PI * SpringHz;
            _leanRate += ((target - _lean) * (w * w) - _leanRate * (2f * Damping * w)) * dt;
            _lean += _leanRate * dt;
            _lean.x = Mathf.Clamp(_lean.x, -MaxPitch, MaxPitch);
            _lean.y = Mathf.Clamp(_lean.y, -MaxRoll, MaxRoll);
            _sprung.rotation = transform.rotation * Quaternion.Euler(_lean.x, 0f, _lean.y);
        }

        private void UpdateShadow()
        {
            if (contactShadow == null || _car == null) return;
            Vector3 fl = Foot(0), fr = Foot(1), rl = Foot(2), rr = Foot(3);
            Vector3 up = Vector3.Cross(fl - rr, fr - rl).normalized;
            if (Vector3.Dot(up, transform.up) < 0f) up = -up;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, up);
            if (up.sqrMagnitude < 0.5f || forward.sqrMagnitude < 0.01f) return;

            int grounded = 0;
            foreach (VehicleController.WheelTelemetry w in _car.Telemetry) if (w.Grounded) grounded++;
            bool parked = !_car.enabled || _car.Body == null || _car.Body.isKinematic;   // showroom cars
            _shadowAlpha = Mathf.MoveTowards(_shadowAlpha, parked ? 1f : grounded / 4f, Time.deltaTime * 6f);

            Transform t = contactShadow.transform;
            // A Unity quad faces -Z: lay it flat, its top edge towards the nose.
            t.SetPositionAndRotation((fl + fr + rl + rr) * 0.25f + up * ShadowLift, Quaternion.LookRotation(-up, forward));
            t.localScale = new Vector3(shadowSize.x, shadowSize.y, 1f);
            contactShadow.enabled = _shadowAlpha > 0.01f;
            _block.SetColor(VehicleAppearance.BaseColorId, new Color(0f, 0f, 0f, shadowStrength * _shadowAlpha));
            contactShadow.SetPropertyBlock(_block);
        }

        /// <summary>Where a tyre touches the ground (or would, when it is in the air).</summary>
        private Vector3 Foot(int i)
        {
            if (_car.Telemetry[i].Grounded) return _car.Telemetry[i].ContactPoint;
            float radius = _car.spec != null ? _car.spec.wheelRadius : 0.34f;
            return _car.wheelVisuals[i].position - transform.up * radius;
        }
    }
}
