using UnityEngine;

namespace SommyartGT.Vehicles
{
    public enum Drivetrain { RearWheelDrive, AllWheelDrive, FrontWheelDrive }

    /// <summary>
    /// Every tunable number for one car. One asset per car under Settings/Vehicles. Upgrades
    /// and garage parts are applied on top of these base values by <see cref="VehicleTuning"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "SommyartGT/Vehicle Spec", fileName = "Spec_")]
    public class VehicleSpec : ScriptableObject
    {
        [Header("Identity")]
        public string carId = "SGT_Vanguard";
        public string displayName = "SGT Vanguard";
        [TextArea] public string description = "";
        public Color defaultPaint = new Color(0.62f, 0.03f, 0.04f);
        public int price = 0;

        [Header("Body")]
        [Tooltip("Kilograms, with driver and fuel")] public float mass = 1480f;
        [Tooltip("Centre of mass relative to the car root (root sits on the ground)")]
        public Vector3 centreOfMass = new Vector3(0f, 0.42f, -0.05f);
        [Tooltip("Scales the inertia tensor Unity computes from the colliders")] public float inertiaScale = 1.0f;
        [Tooltip("Aerodynamic drag: N per (m/s)^2")] public float dragCoefficient = 0.40f;
        [Tooltip("Downforce: N per (m/s)^2, split by aeroBalanceFront")] public float downforceCoefficient = 0.9f;
        [Range(0f, 1f)] public float aeroBalanceFront = 0.42f;
        [Tooltip("Rolling resistance force in N")] public float rollingResistance = 180f;

        [Header("Engine")]
        public float idleRpm = 900f;
        public float maxRpm = 7600f;
        [Tooltip("Rpm points of the full-throttle torque curve")]
        public float[] torqueCurveRpm = { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7000f, 7600f };
        [Tooltip("Torque in Nm at each rpm point")]
        public float[] torqueCurveNm = { 320f, 420f, 520f, 580f, 600f, 590f, 545f, 480f };
        [Tooltip("Engine braking torque at max rpm with the throttle closed, Nm")] public float engineBrakeNm = 110f;
        [Tooltip("Engine rotational inertia used for free revving")] public float engineInertia = 0.22f;

        [Header("Transmission")]
        public Drivetrain drivetrain = Drivetrain.RearWheelDrive;
        public float[] gearRatios = { 3.20f, 2.20f, 1.65f, 1.30f, 1.05f, 0.86f };
        public float reverseRatio = 3.0f;
        public float finalDrive = 3.70f;
        [Range(0.5f, 1f)] public float transmissionEfficiency = 0.88f;
        public float shiftTime = 0.18f;
        public float autoShiftUpRpm = 7000f;
        public float autoShiftDownRpm = 3300f;
        [Tooltip("Rpm the clutch holds when launching from a stop")] public float launchRpm = 3200f;
        [Range(0f, 1f), Tooltip("0 = open differential, 1 = fully locked")] public float differentialLock = 0.35f;
        [Range(0f, 1f), Tooltip("AWD only: share of torque sent to the front axle")] public float awdFrontShare = 0.4f;

        [Header("Brakes")]
        [Tooltip("Maximum brake torque per wheel, Nm")] public float brakeTorque = 3400f;
        [Range(0f, 1f)] public float brakeBiasFront = 0.64f;
        public float handbrakeTorque = 5000f;

        [Header("Steering")]
        public float maxSteerAngle = 34f;
        [Tooltip("Steering angle left at high speed, as a fraction of the maximum")] [Range(0.1f, 1f)]
        public float highSpeedSteerFactor = 0.22f;
        [Tooltip("Speed in m/s at which the high-speed factor is fully applied")] public float steerReductionSpeed = 55f;
        [Tooltip("Degrees per second the wheels can turn")] public float steerRate = 220f;

        [Header("Suspension")]
        public float wheelRadius = 0.34f;
        public float wheelMass = 22f;
        public float suspensionDistance = 0.12f;
        [Tooltip("Ride frequency in Hz; higher is stiffer")] public float rideFrequencyFront = 1.9f;
        public float rideFrequencyRear = 2.0f;
        [Range(0.1f, 1f)] public float dampingRatio = 0.38f;
        [Tooltip("Anti-roll bar stiffness, N per metre of travel difference")] public float antiRollFront = 9000f;
        public float antiRollRear = 7000f;
        [Range(0f, 1f), Tooltip("Where the suspension pushes on the body: lower values reduce roll")]
        public float forceAppPoint = 0.15f;

        [Header("Tyres")]
        public float forwardGrip = 1.55f;
        public float sidewaysGrip = 1.70f;
        [Range(0.2f, 1f), Tooltip("Rear sideways grip while the handbrake is held")] public float handbrakeGripFactor = 0.75f;

        [Header("Assists (defaults; players can change them in Settings)")]
        public bool absDefault = true;
        public bool tractionControlDefault = true;
        public bool stabilityControlDefault = true;

        [Header("Damage")]
        [Tooltip("Impact speed change in m/s that starts to cause damage")] public float damageThreshold = 6f;
        [Tooltip("Health lost per m/s above the threshold")] public float damagePerMs = 0.012f;

        /// <summary>Full-throttle engine torque at <paramref name="rpm"/>, linearly interpolated.</summary>
        public float TorqueAt(float rpm) => VehiclePhysics.DrivetrainMath.SampleCurve(torqueCurveRpm, torqueCurveNm, rpm);

        /// <summary>Peak power in kW over the torque curve (for the garage statistics).</summary>
        public float PeakPowerKw()
        {
            float best = 0f;
            for (float rpm = idleRpm; rpm <= maxRpm; rpm += 50f)
            {
                best = Mathf.Max(best, TorqueAt(rpm) * rpm * 2f * Mathf.PI / 60f / 1000f);
            }
            return best;
        }

        /// <summary>Theoretical top speed in km/h limited by gearing and rpm (not by drag).</summary>
        public float GearedTopSpeedKmh()
        {
            float lastRatio = gearRatios[gearRatios.Length - 1] * finalDrive;
            float wheelRadPerSec = maxRpm * 2f * Mathf.PI / 60f / lastRatio;
            return wheelRadPerSec * wheelRadius * 3.6f;
        }

        private void OnValidate()
        {
            if (torqueCurveNm.Length != torqueCurveRpm.Length)
            {
                Debug.LogWarning($"{name}: torque curve arrays must have the same length", this);
            }
        }
    }
}
