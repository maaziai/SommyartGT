using SommyartGT.Vehicles;
using UnityEngine;

namespace SommyartGT.Racing
{
    /// <summary>
    /// Computer driver. Steers toward a point ahead on its own lane of the racing line,
    /// picks a target speed from the curvature ahead and the car's grip, brakes for corners,
    /// moves over to pass cars in front and rubber-bands gently by difficulty.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class AIDriver : MonoBehaviour, IVehicleInputSource
    {
        public TrackLayout track;
        [Range(0.5f, 1.1f)] public float skill = 0.85f;        // fraction of the grip limit used
        public float laneOffset;                              // preferred metres right of centre
        public float maxLaneOffset = 5f;
        public bool rubberBand = true;

        /// <summary>Set by the race manager: lap distance of the leading human, for rubber-banding.</summary>
        public float LeaderGap { get; set; }

        private VehicleController _car;
        private int _hint = -1;
        private float _avoid;                 // extra lateral offset to pass, smoothed
        private float _reverseTimer, _stuckTimer;
        private float _lastRead = -1f;

        public static float SkillFor(AiDifficulty d) => d switch
        {
            AiDifficulty.Easy => 0.72f,
            AiDifficulty.Hard => 0.97f,
            _ => 0.85f,
        };

        private void Awake() => _car = GetComponent<VehicleController>();

        public VehicleInputState ReadInput()
        {
            var s = new VehicleInputState();
            if (track == null || _car.Body == null) return s;
            // Real time since the last read, so timers run at the same speed at any frame rate
            // (the car reads its input once per rendered frame, not per physics step).
            float dt = _lastRead < 0f ? 0f : Mathf.Clamp(Time.time - _lastRead, 0f, 0.1f);
            _lastRead = Time.time;

            float speed = Mathf.Max(0f, _car.ForwardSpeed);
            float here = track.Project(transform.position, ref _hint, out float lateral);

            // Overtaking: look for a car just ahead in our lane and move over.
            float wantAvoid = 0f;
            if (UnityEngine.Physics.SphereCast(transform.position + Vector3.up * 0.6f, 1.1f, transform.forward,
                    out RaycastHit hit, 8f + speed * 0.9f, ~0, QueryTriggerInteraction.Ignore) &&
                hit.rigidbody != null && hit.rigidbody != _car.Body)
            {
                float side = Vector3.Dot(hit.point - transform.position, transform.right);
                wantAvoid = side > 0f ? -3.2f : 3.2f;
            }
            _avoid = Mathf.MoveTowards(_avoid, wantAvoid, dt * 3f);
            float targetLateral = Mathf.Clamp(laneOffset + _avoid, -maxLaneOffset, maxLaneOffset);

            // Steering: pure pursuit on a look-ahead point.
            float lookAhead = Mathf.Clamp(6f + speed * 0.55f, 8f, 40f);
            float aimAt = here + lookAhead;
            Vector3 dir = track.DirectionAt(aimAt);
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            // Cut the inside of corners a little, like a racing line.
            float curve = track.CurvatureAt(aimAt, 15f);
            float apex = Mathf.Clamp(curve * 180f, -3.5f, 3.5f);   // toward the inside of the bend
            Vector3 target = track.PointAt(aimAt) + right * (targetLateral + apex);
            Vector3 local = transform.InverseTransformPoint(target);
            float angle = Mathf.Atan2(local.x, Mathf.Max(0.1f, local.z)) * Mathf.Rad2Deg;
            float maxSteer = Mathf.Max(5f, _car.spec.maxSteerAngle);
            s.Steer = Mathf.Clamp(angle / maxSteer, -1f, 1f);

            // Speed: slowest corner within braking distance.
            float grip = _car.spec.sidewaysGrip * 9.81f * skill * _car.surfaceGripMultiplier;
            float targetSpeed = 95f;
            float brakeDecel = 9.81f * _car.spec.forwardGrip * 0.8f;
            for (float d = 10f; d <= 160f; d += 10f)
            {
                float k = Mathf.Abs(track.CurvatureAt(here + d, 10f));
                if (k < 1e-4f) continue;
                float cornerSpeed = Mathf.Sqrt(grip / k);
                // Speed we may carry now and still slow to cornerSpeed in distance d.
                float allowed = Mathf.Sqrt(cornerSpeed * cornerSpeed + 2f * brakeDecel * d);
                targetSpeed = Mathf.Min(targetSpeed, allowed);
            }
            targetSpeed = Mathf.Min(targetSpeed, Mathf.Sqrt(grip / Mathf.Max(1e-4f, Mathf.Abs(track.CurvatureAt(here, 8f)))));
            if (rubberBand)
            {
                // Ahead of the leading human: ease off up to 10 %. Behind: push up to 6 % more.
                targetSpeed *= 1f - Mathf.Clamp(LeaderGap / 400f, -0.06f, 0.1f);
            }

            float error = targetSpeed - speed;
            if (error > 0f)
            {
                s.Throttle = Mathf.Clamp01(error / 4f + 0.35f) * (1f - Mathf.Abs(s.Steer) * 0.25f);
            }
            else
            {
                s.Brake = Mathf.Clamp01(-error / 6f);
                s.Throttle = 0f;
            }

            // Unstick: if stopped against something, reverse briefly with opposite lock.
            bool stuck = speed < 1.5f && _car.inputEnabled && Time.timeSinceLevelLoad > 8f;
            _stuckTimer = stuck ? _stuckTimer + dt : 0f;
            if (_stuckTimer > 1.5f) _reverseTimer = 1.6f;
            if (_reverseTimer > 0f)
            {
                _reverseTimer -= dt;
                s.Throttle = 0f;
                s.Brake = 1f;            // held brake at a stop engages reverse
                s.Steer = -s.Steer;
                _stuckTimer = 0f;
            }
            return s;
        }
    }
}
