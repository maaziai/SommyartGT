using UnityEngine;

// Named VehiclePhysics (not Physics) so it never hides UnityEngine.Physics inside SommyartGT code.
namespace SommyartGT.VehiclePhysics
{
    /// <summary>Pure drivetrain functions with no Unity objects, so edit-mode tests can check them.</summary>
    public static class DrivetrainMath
    {
        public const float RadPerSecToRpm = 60f / (2f * Mathf.PI);

        /// <summary>Linear interpolation over a curve given as matching x and y arrays (x ascending).</summary>
        public static float SampleCurve(float[] xs, float[] ys, float x)
        {
            if (xs == null || ys == null || xs.Length == 0 || xs.Length != ys.Length) return 0f;
            if (x <= xs[0]) return ys[0];
            for (int i = 1; i < xs.Length; i++)
            {
                if (x <= xs[i])
                {
                    float t = (x - xs[i - 1]) / Mathf.Max(1e-4f, xs[i] - xs[i - 1]);
                    return Mathf.Lerp(ys[i - 1], ys[i], t);
                }
            }
            return ys[ys.Length - 1];
        }

        /// <summary>
        /// Engine rpm with the clutch model: when the wheels are too slow for the gear (pulling
        /// away), the clutch slips and holds the engine near <paramref name="launchRpm"/> scaled by
        /// throttle; otherwise the engine is locked to the wheels.
        /// </summary>
        public static float EngineRpm(float wheelRpm, float totalRatio, float throttle, float idleRpm, float launchRpm, float maxRpm)
        {
            float locked = Mathf.Abs(wheelRpm * totalRatio);
            float slipTarget = Mathf.Lerp(idleRpm, launchRpm, Mathf.Clamp01(throttle));
            return Mathf.Clamp(Mathf.Max(locked, slipTarget), idleRpm, maxRpm * 1.02f);
        }

        /// <summary>
        /// Splits axle torque between left and right wheels. An open differential splits it
        /// equally; <paramref name="lockFactor"/> moves torque toward the slower wheel, like a
        /// limited-slip differential, up to the whole axle torque at 1.
        /// </summary>
        public static void SplitTorque(float axleTorque, float leftRpm, float rightRpm, float lockFactor, out float left, out float right)
        {
            float half = axleTorque * 0.5f;
            float speedSum = Mathf.Abs(leftRpm) + Mathf.Abs(rightRpm) + 1f;
            // Positive when the left wheel spins faster than the right one.
            float relativeSlip = Mathf.Clamp((leftRpm - rightRpm) / speedSum, -1f, 1f);
            float transfer = half * Mathf.Clamp01(lockFactor) * Mathf.Clamp(relativeSlip * 4f, -1f, 1f);
            left = half - transfer;
            right = half + transfer;
        }

        /// <summary>Steering angle limit for the current speed (m/s).</summary>
        public static float SteerLimit(float maxAngle, float highSpeedFactor, float reductionSpeed, float speed)
        {
            float t = Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(1f, reductionSpeed));
            return maxAngle * Mathf.Lerp(1f, highSpeedFactor, t * t * (3f - 2f * t));
        }

        /// <summary>
        /// Ackermann angles: for a turn of the outer-reference <paramref name="angle"/> (degrees,
        /// positive = right), the inner wheel turns more than the outer one.
        /// </summary>
        public static void Ackermann(float angle, float wheelbase, float track, out float leftAngle, out float rightAngle)
        {
            if (Mathf.Abs(angle) < 0.01f)
            {
                leftAngle = rightAngle = angle;
                return;
            }
            float radius = wheelbase / Mathf.Tan(Mathf.Abs(angle) * Mathf.Deg2Rad);
            float inner = Mathf.Atan(wheelbase / Mathf.Max(0.1f, radius - track * 0.5f)) * Mathf.Rad2Deg;
            float outer = Mathf.Atan(wheelbase / (radius + track * 0.5f)) * Mathf.Rad2Deg;
            if (angle > 0f) { rightAngle = inner; leftAngle = outer; }
            else { leftAngle = -inner; rightAngle = -outer; }
        }

        /// <summary>Spring rate (N/m) that gives a ride frequency in Hz for a sprung corner mass.</summary>
        public static float SpringForFrequency(float cornerMass, float frequencyHz)
        {
            float w = 2f * Mathf.PI * frequencyHz;
            return cornerMass * w * w;
        }

        /// <summary>Damper rate (N·s/m) for a damping ratio.</summary>
        public static float DamperForRatio(float spring, float cornerMass, float ratio)
        {
            return 2f * ratio * Mathf.Sqrt(spring * cornerMass);
        }
    }
}
