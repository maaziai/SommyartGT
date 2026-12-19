using System;
using SommyartGT.VehiclePhysics;
using UnityEngine;

namespace SommyartGT.Vehicles
{
    /// <summary>
    /// Simulation-style car on four WheelColliders: engine torque curve, clutch, sequential
    /// gearbox, limited-slip differential, brake bias, ABS / traction / stability assists,
    /// Ackermann steering, anti-roll bars, aerodynamic drag and downforce, and impact damage.
    /// Input comes from any <see cref="IVehicleInputSource"/> on the same object (player, AI, touch).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class VehicleController : MonoBehaviour
    {
        public const int FL = 0, FR = 1, RL = 2, RR = 3;

        [Serializable]
        public struct WheelTelemetry
        {
            public bool Grounded;
            public float ForwardSlip;
            public float SidewaysSlip;
            public Vector3 ContactPoint;
            public Collider Surface;
        }

        [Header("Setup (filled by the vehicle prefab builder)")]
        public VehicleSpec spec;
        public WheelCollider[] wheels = new WheelCollider[4];      // FL, FR, RL, RR
        public Transform[] wheelVisuals = new Transform[4];        // spin and steer with the wheel
        public Transform[] caliperVisuals = new Transform[4];      // steer but do not spin
        public Transform steeringWheel;
        public Vector3 steeringWheelAxis = new Vector3(0f, 0.34f, 0.94f);

        [Header("Driver aids (overridden by player settings)")]
        public bool abs = true;
        public bool tractionControl = true;
        public bool stabilityControl = true;
        public bool automaticGearbox = true;

        [Header("Runtime")]
        [Tooltip("When false the car ignores input and holds the brakes (countdown, results)")]
        public bool inputEnabled = true;
        [Tooltip("Set by the track or weather: 1 dry, about 0.75 wet")]
        public float surfaceGripMultiplier = 1f;

        /// <summary>Raised on impacts that cause damage: speed change in m/s and contact point.</summary>
        public event Action<float, Vector3> Impact;

        public IVehicleInputSource InputSource { get; set; }
        public VehicleTuning Tuning { get; private set; } = VehicleTuning.Stock;
        public Rigidbody Body { get; private set; }
        public Gearbox Gearbox { get; private set; }
        public float EngineRpm { get; private set; }
        public float ForwardSpeed { get; private set; }           // m/s along the nose, negative backwards
        public float SpeedKmh => Body != null ? Body.linearVelocity.magnitude * 3.6f : 0f;
        public float Throttle { get; private set; }              // throttle actually applied, 0..1
        public float BrakeInput { get; private set; }
        public bool HandbrakeOn { get; private set; }
        public float SteerAngle { get; private set; }
        public float Health { get; private set; } = 1f;
        public bool AbsActive { get; private set; }
        public bool TcsActive { get; private set; }
        public bool EscActive { get; private set; }
        /// <summary>True from the handbrake flick until the car has straightened up again.</summary>
        public bool Drifting { get; private set; }
        /// <summary>Degrees the nose points away from the direction of travel, positive to the right.</summary>
        public float DriftAngle { get; private set; }
        public readonly WheelTelemetry[] Telemetry = new WheelTelemetry[4];

        private VehicleInputState _input;
        private bool _shiftUpLatched, _shiftDownLatched;
        private float _tcsFactor = 1f;
        private float _rearGripFactor = 1f;
        private Vector3 _lastCourse;
        private float _courseRate;      // how fast the direction of travel turns, rad/s, smoothed
        private float _wheelbase = 2.6f, _track = 1.6f;
        private Quaternion _steeringWheelRest;
        private bool _configured;

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            if (InputSource == null) InputSource = GetComponent<IVehicleInputSource>();
            if (steeringWheel != null) _steeringWheelRest = steeringWheel.localRotation;
            Configure();
        }

        /// <summary>Applies the spec and tuning to the rigidbody and wheels. Safe to call again.</summary>
        public void Configure()
        {
            if (spec == null || wheels == null || wheels.Length != 4 || wheels[0] == null)
            {
                Debug.LogError($"{name}: VehicleController needs a spec and four wheels", this);
                enabled = false;
                return;
            }
            Body = GetComponent<Rigidbody>();
            Body.mass = spec.mass * Tuning.massMultiplier;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.linearDamping = 0f;
            Body.angularDamping = 0.05f;
            Body.ResetInertiaTensor();
            Body.centerOfMass = spec.centreOfMass;
            Body.inertiaTensor *= spec.inertiaScale;

            Gearbox = new Gearbox(spec.gearRatios, spec.reverseRatio, spec.shiftTime) { Automatic = automaticGearbox };
            EngineRpm = spec.idleRpm;

            Vector3 fl = transform.InverseTransformPoint(wheels[FL].transform.position);
            Vector3 fr = transform.InverseTransformPoint(wheels[FR].transform.position);
            Vector3 rl = transform.InverseTransformPoint(wheels[RL].transform.position);
            _wheelbase = Mathf.Max(1f, fl.z - rl.z);
            _track = Mathf.Max(1f, Mathf.Abs(fl.x - fr.x));

            float sprungMass = Body.mass - 4f * spec.wheelMass;
            float frontShare = Mathf.Clamp01((spec.centreOfMass.z - rl.z) / _wheelbase);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                WheelCollider w = wheels[i];
                w.mass = spec.wheelMass;
                w.radius = spec.wheelRadius;
                w.suspensionDistance = spec.suspensionDistance;
                w.forceAppPointDistance = spec.forceAppPoint;
                w.wheelDampingRate = 0.4f;

                float cornerMass = sprungMass * 0.5f * (front ? frontShare : 1f - frontShare);
                float freq = (front ? spec.rideFrequencyFront : spec.rideFrequencyRear) * Tuning.suspensionMultiplier;
                float k = DrivetrainMath.SpringForFrequency(cornerMass, freq);
                w.suspensionSpring = new JointSpring
                {
                    spring = k,
                    damper = DrivetrainMath.DamperForRatio(k, cornerMass, spec.dampingRatio),
                    targetPosition = 0.5f
                };
            }
            ApplyFriction();
            wheels[0].ConfigureVehicleSubsteps(5f, 12, 15);
            _configured = true;
        }

        /// <summary>Applies garage upgrades and parts; reconfigures the car.</summary>
        public void ApplyTuning(VehicleTuning tuning)
        {
            Tuning = tuning;
            if (_configured) Configure();
        }

        public void SetDriverAids(bool absOn, bool tcsOn, bool escOn, bool automatic)
        {
            abs = absOn;
            tractionControl = tcsOn;
            stabilityControl = escOn;
            automaticGearbox = automatic;
            if (Gearbox != null) Gearbox.Automatic = automatic;
        }

        /// <summary>Puts the car back on the track (respawn, race start) with no motion.</summary>
        public void ResetTo(Vector3 position, Quaternion rotation)
        {
            Body.position = position;
            Body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            foreach (WheelCollider w in wheels)
            {
                w.motorTorque = 0f;
                w.brakeTorque = spec.brakeTorque;
            }
            EngineRpm = spec.idleRpm;
            Gearbox?.Request(1);
        }

        public void RepairFully() => Health = 1f;

        private void Update()
        {
            if (InputSource != null && inputEnabled)
            {
                VehicleInputState read = VehicleInputState.Clamp(InputSource.ReadInput());
                _shiftUpLatched |= read.ShiftUp;
                _shiftDownLatched |= read.ShiftDown;
                _input = read;
            }
            else
            {
                _input = default;
            }
            UpdateVisuals();
        }

        private void FixedUpdate()
        {
            if (!_configured) return;
            float dt = Time.fixedDeltaTime;
            Vector3 velocity = Body.linearVelocity;
            Vector3 localVelocity = transform.InverseTransformDirection(velocity);
            ForwardSpeed = localVelocity.z;
            float speed = velocity.magnitude;

            ReadTelemetry();

            // Pedals. In automatic reverse the pedals swap: the brake pedal drives backwards.
            float throttlePedal = _input.Throttle;
            float brakePedal = _input.Brake;
            if (!inputEnabled) { throttlePedal = 0f; brakePedal = 1f; }

            Gearbox.Automatic = automaticGearbox;
            if (_shiftUpLatched) { Gearbox.ShiftUp(); _shiftUpLatched = false; }
            if (_shiftDownLatched) { Gearbox.ShiftDown(); _shiftDownLatched = false; }
            // With input disabled the car just holds still: no gear changes, no throttle, full brakes.
            if (inputEnabled)
                Gearbox.Tick(dt, EngineRpm, throttlePedal, brakePedal, ForwardSpeed, spec.autoShiftUpRpm, spec.autoShiftDownRpm);
            if (Gearbox.Gear < 0 && automaticGearbox)
            {
                (throttlePedal, brakePedal) = (brakePedal, throttlePedal);
            }
            if (!inputEnabled) { throttlePedal = 0f; brakePedal = 1f; }
            // Holding brake to stop a car that is rolling the wrong way for the selected gear.
            HandbrakeOn = _input.Handbrake || !inputEnabled;

            UpdateEngine(dt, throttlePedal);
            ApplyDrive(dt, throttlePedal);
            ApplyBrakes(brakePedal);
            ApplySteering(dt, speed);
            ApplyAntiRoll();
            ApplyAero(velocity, localVelocity, speed);
            ApplyStability(dt, localVelocity, speed);
            BrakeInput = brakePedal;
        }

        private void ReadTelemetry()
        {
            for (int i = 0; i < 4; i++)
            {
                if (wheels[i].GetGroundHit(out WheelHit hit))
                {
                    Telemetry[i] = new WheelTelemetry
                    {
                        Grounded = true,
                        ForwardSlip = hit.forwardSlip,
                        SidewaysSlip = hit.sidewaysSlip,
                        ContactPoint = hit.point,
                        Surface = hit.collider
                    };
                }
                else
                {
                    Telemetry[i] = default;
                }
            }
        }

        private float DrivenWheelRpm()
        {
            switch (spec.drivetrain)
            {
                case Drivetrain.FrontWheelDrive: return (wheels[FL].rpm + wheels[FR].rpm) * 0.5f;
                case Drivetrain.AllWheelDrive: return (wheels[FL].rpm + wheels[FR].rpm + wheels[RL].rpm + wheels[RR].rpm) * 0.25f;
                default: return (wheels[RL].rpm + wheels[RR].rpm) * 0.5f;
            }
        }

        private void UpdateEngine(float dt, float throttle)
        {
            float totalRatio = Gearbox.Ratio * spec.finalDrive;
            float target;
            if (Gearbox.Gear == 0 || Gearbox.IsShifting)
            {
                // Free revving: rises with throttle, falls back to idle.
                float free = Mathf.Lerp(spec.idleRpm, spec.maxRpm * 0.95f, throttle);
                target = Mathf.MoveTowards(EngineRpm, free, dt * (throttle > 0.05f ? 9000f : 3500f) * (0.22f / spec.engineInertia));
            }
            else
            {
                target = DrivetrainMath.EngineRpm(DrivenWheelRpm(), totalRatio, throttle, spec.idleRpm, spec.launchRpm, spec.maxRpm);
            }
            EngineRpm = Mathf.Lerp(EngineRpm, target, 0.6f);
        }

        private void ApplyDrive(float dt, float throttle)
        {
            // Traction control: trim the throttle while a driven wheel spins past the grip peak.
            float maxSlip = 0f;
            for (int i = 0; i < 4; i++)
            {
                if (IsDriven(i) && Telemetry[i].Grounded) maxSlip = Mathf.Max(maxSlip, Mathf.Abs(Telemetry[i].ForwardSlip));
            }
            bool slipping = tractionControl && maxSlip > 0.45f && Mathf.Abs(ForwardSpeed) > 1f;
            _tcsFactor = Mathf.MoveTowards(_tcsFactor, slipping ? 0.25f : 1f, dt * (slipping ? 8f : 2.5f));
            TcsActive = tractionControl && _tcsFactor < 0.95f;

            float applied = throttle * _tcsFactor;
            if (EngineRpm >= spec.maxRpm) applied = 0f;              // rev limiter
            Throttle = applied;

            float totalRatio = Gearbox.Ratio * spec.finalDrive;
            float healthFactor = Mathf.Lerp(0.55f, 1f, Health);
            float engineTorque = spec.TorqueAt(EngineRpm) * applied * Tuning.powerMultiplier * healthFactor;
            float wheelTorque = Gearbox.IsShifting ? 0f : engineTorque * totalRatio * spec.transmissionEfficiency;

            float front = spec.drivetrain switch
            {
                Drivetrain.FrontWheelDrive => 1f,
                Drivetrain.AllWheelDrive => spec.awdFrontShare,
                _ => 0f
            };
            DrivetrainMath.SplitTorque(wheelTorque * front, wheels[FL].rpm, wheels[FR].rpm, spec.differentialLock, out float tfl, out float tfr);
            DrivetrainMath.SplitTorque(wheelTorque * (1f - front), wheels[RL].rpm, wheels[RR].rpm, spec.differentialLock, out float trl, out float trr);
            wheels[FL].motorTorque = tfl;
            wheels[FR].motorTorque = tfr;
            wheels[RL].motorTorque = trl;
            wheels[RR].motorTorque = trr;
        }

        private bool IsDriven(int i)
        {
            return spec.drivetrain == Drivetrain.AllWheelDrive
                   || (spec.drivetrain == Drivetrain.RearWheelDrive && i >= 2)
                   || (spec.drivetrain == Drivetrain.FrontWheelDrive && i < 2);
        }

        private void ApplyBrakes(float brakePedal)
        {
            float bias = spec.brakeBiasFront;
            bool absWorking = false;
            float engineBrake = 0f;
            if (Throttle < 0.05f && Gearbox.Gear != 0 && !Gearbox.IsShifting)
            {
                float totalRatio = Mathf.Abs(Gearbox.Ratio * spec.finalDrive);
                engineBrake = spec.engineBrakeNm * Mathf.InverseLerp(spec.idleRpm, spec.maxRpm, EngineRpm) * totalRatio * 0.5f;
            }

            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float share = front ? bias : 1f - bias;
                float torque = brakePedal * spec.brakeTorque * Tuning.brakeMultiplier * share * 2f;
                if (abs && torque > 0f && Telemetry[i].Grounded && Mathf.Abs(ForwardSpeed) > 2f
                    && Mathf.Abs(Telemetry[i].ForwardSlip) > 0.55f)
                {
                    torque *= 0.3f;      // release and reapply: the ABS pulse
                    absWorking = true;
                }
                if (IsDriven(i)) torque += engineBrake;
                if (!front && HandbrakeOn)
                {
                    // On the move the handbrake drags the rear tyres without locking them: a locked tyre
                    // has no sideways grip left, and the tail swings round until the car slides backwards.
                    bool locking = inputEnabled && Mathf.Abs(ForwardSpeed) > 4f && Mathf.Abs(Telemetry[i].ForwardSlip) > 0.2f;
                    torque += locking ? 0f : spec.handbrakeTorque * (inputEnabled && Mathf.Abs(ForwardSpeed) > 4f ? 0.25f : 1f);
                }
                // Hold a stopped car still when no pedal is pressed so it does not creep.
                if (brakePedal < 0.01f && Throttle < 0.01f && Mathf.Abs(ForwardSpeed) < 0.15f) torque += 300f;
                wheels[i].brakeTorque = torque;
            }
            AbsActive = absWorking;

            float targetRear = HandbrakeOn && inputEnabled ? spec.handbrakeGripFactor : 1f;
            if (!Mathf.Approximately(targetRear, _rearGripFactor))
            {
                _rearGripFactor = Mathf.MoveTowards(_rearGripFactor, targetRear, Time.fixedDeltaTime * 3f);
                ApplyFriction();
            }
        }

        private void ApplySteering(float dt, float speed)
        {
            float limit = DrivetrainMath.SteerLimit(spec.maxSteerAngle, spec.highSpeedSteerFactor, spec.steerReductionSpeed, speed);
            float target = _input.Steer * limit;
            float rate = spec.steerRate * (Mathf.Abs(target) < Mathf.Abs(SteerAngle) ? 1.6f : 1f);  // returns faster
            SteerAngle = Mathf.MoveTowards(SteerAngle, target, rate * dt);
            DrivetrainMath.Ackermann(SteerAngle, _wheelbase, _track, out float left, out float right);
            wheels[FL].steerAngle = left;
            wheels[FR].steerAngle = right;
        }

        private void ApplyAntiRoll()
        {
            AntiRoll(wheels[FL], wheels[FR], spec.antiRollFront * Tuning.suspensionMultiplier);
            AntiRoll(wheels[RL], wheels[RR], spec.antiRollRear * Tuning.suspensionMultiplier);
        }

        private void AntiRoll(WheelCollider left, WheelCollider right, float stiffness)
        {
            float travelL = Travel(left, out bool groundedL);
            float travelR = Travel(right, out bool groundedR);
            float force = (travelL - travelR) * stiffness;
            if (groundedL) Body.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            if (groundedR) Body.AddForceAtPosition(right.transform.up * force, right.transform.position);
        }

        private static float Travel(WheelCollider w, out bool grounded)
        {
            grounded = w.GetGroundHit(out WheelHit hit);
            if (!grounded) return 1f;
            return (-w.transform.InverseTransformPoint(hit.point).y - w.radius) / Mathf.Max(0.01f, w.suspensionDistance);
        }

        private void ApplyAero(Vector3 velocity, Vector3 localVelocity, float speed)
        {
            if (speed < 0.5f) return;
            Vector3 dir = velocity / speed;
            Body.AddForce(-dir * spec.dragCoefficient * Tuning.dragMultiplier * speed * speed);

            bool anyGrounded = Telemetry[0].Grounded || Telemetry[1].Grounded || Telemetry[2].Grounded || Telemetry[3].Grounded;
            if (anyGrounded) Body.AddForce(-dir * spec.rollingResistance);

            float forward = Mathf.Max(0f, localVelocity.z);
            float downforce = (spec.downforceCoefficient + Tuning.extraDownforce) * forward * forward;
            float frontShare = Mathf.Clamp01(spec.aeroBalanceFront + Tuning.aeroBalanceShift);
            Vector3 down = -transform.up;
            Vector3 frontAxle = (wheels[FL].transform.position + wheels[FR].transform.position) * 0.5f;
            Vector3 rearAxle = (wheels[RL].transform.position + wheels[RR].transform.position) * 0.5f;
            Body.AddForceAtPosition(down * downforce * frontShare, frontAxle);
            Body.AddForceAtPosition(down * downforce * (1f - frontShare), rearAxle);
        }

        private const float DriftMaxAngle = 30f, CornerMaxAngle = 7f;

        /// <summary>
        /// Keeps the nose at an angle the driver asked for. In a drift that angle follows the steering
        /// (hold into the corner to slide, let go or counter-steer to straighten); in normal driving it
        /// only steps in when the tail starts to slide. The tyres still bend the car's path.
        /// </summary>
        private void ApplyStability(float dt, Vector3 localVelocity, float speed)
        {
            EscActive = false;
            Vector3 course = Body.linearVelocity;
            course.y = 0f;
            if (speed > 4f && _lastCourse.sqrMagnitude > 1f)
            {
                float rate = Vector3.SignedAngle(_lastCourse, course, Vector3.up) * Mathf.Deg2Rad / dt;
                _courseRate = Mathf.Lerp(_courseRate, Mathf.Clamp(rate, -2f, 2f), 0.2f);
            }
            else _courseRate = 0f;
            _lastCourse = course;

            int grounded = 0;
            for (int i = 0; i < 4; i++) if (Telemetry[i].Grounded) grounded++;
            DriftAngle = speed > 2f ? -Mathf.Atan2(localVelocity.x, localVelocity.z) * Mathf.Rad2Deg : 0f;
            if (speed < 8f || grounded < 2 || Mathf.Abs(DriftAngle) > 110f) { Drifting = false; return; }

            float steer = _input.Steer;
            bool handbrake = _input.Handbrake && inputEnabled;
            if (handbrake && Mathf.Abs(steer) > 0.2f) Drifting = true;
            else if (!handbrake && Mathf.Abs(DriftAngle) < 6f && (Mathf.Abs(steer) < 0.2f || Throttle < 0.1f)) Drifting = false;
            if (!Drifting && !stabilityControl) return;

            float wanted;
            if (Drifting)
            {
                float power = handbrake ? 1f : Mathf.Clamp01(_input.Throttle);
                wanted = steer * Mathf.Lerp(CornerMaxAngle, DriftMaxAngle, power) * (stabilityControl ? 1f : 1.3f);
            }
            else
            {
                if (Mathf.Abs(DriftAngle) < CornerMaxAngle) return;
                wanted = Mathf.Sign(DriftAngle) * CornerMaxAngle;
                EscActive = Mathf.Abs(DriftAngle) > CornerMaxAngle + 3f;
            }
            float yaw = Vector3.Dot(Body.angularVelocity, transform.up);
            float wantedYaw = _courseRate + Mathf.Clamp((wanted - DriftAngle) * Mathf.Deg2Rad * 4f, -2f, 2f);
            float push = Mathf.Clamp((wantedYaw - yaw) * 8f, -14f, 14f);
            Body.AddTorque(transform.up * push, ForceMode.Acceleration);

            // Sliding tyres scrub speed; on the throttle the engine makes up part of it.
            if (Drifting && !handbrake)
                Body.AddForce(course.normalized * (_input.Throttle * 4f * Mathf.Clamp01(Mathf.Abs(DriftAngle) / DriftMaxAngle)), ForceMode.Acceleration);
        }
        private void ApplyFriction()
        {
            float grip = Tuning.gripMultiplier * Mathf.Max(0.2f, surfaceGripMultiplier);
            for (int i = 0; i < 4; i++)
            {
                bool rear = i >= 2;
                WheelCollider w = wheels[i];
                w.forwardFriction = new WheelFrictionCurve
                {
                    extremumSlip = 0.4f, extremumValue = 1f,
                    asymptoteSlip = 0.8f, asymptoteValue = 0.75f,
                    stiffness = spec.forwardGrip * grip
                };
                w.sidewaysFriction = new WheelFrictionCurve
                {
                    extremumSlip = 0.22f, extremumValue = 1f,
                    asymptoteSlip = 0.55f, asymptoteValue = 0.78f,
                    stiffness = spec.sidewaysGrip * grip * (rear ? _rearGripFactor : 1f)
                };
            }
        }

        /// <summary>Call when the surface grip changes (rain starts, the car drives onto dirt).</summary>
        public void SetSurfaceGrip(float multiplier)
        {
            surfaceGripMultiplier = multiplier;
            if (_configured) ApplyFriction();
        }

        private void UpdateVisuals()
        {
            for (int i = 0; i < 4; i++)
            {
                if (wheels[i] == null) continue;
                wheels[i].GetWorldPose(out Vector3 pos, out Quaternion rot);
                if (wheelVisuals[i] != null) wheelVisuals[i].SetPositionAndRotation(pos, rot);
                if (caliperVisuals[i] != null)
                {
                    caliperVisuals[i].SetPositionAndRotation(pos, transform.rotation * Quaternion.Euler(0f, wheels[i].steerAngle, 0f));
                }
            }
            if (steeringWheel != null)
            {
                // About 1.25 turns lock to lock over the full steering angle.
                float turn = -SteerAngle / Mathf.Max(1f, spec.maxSteerAngle) * 225f;
                steeringWheel.localRotation = _steeringWheelRest * Quaternion.AngleAxis(turn, steeringWheelAxis.normalized);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Body == null || spec == null) return;
            float deltaV = collision.impulse.magnitude / Body.mass;
            if (deltaV < spec.damageThreshold) return;
            Health = Mathf.Clamp01(Health - (deltaV - spec.damageThreshold) * spec.damagePerMs);
            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Impact?.Invoke(deltaV, point);
        }
    }
}
