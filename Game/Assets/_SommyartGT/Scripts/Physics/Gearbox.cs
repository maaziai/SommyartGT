using UnityEngine;

namespace SommyartGT.VehiclePhysics
{
    /// <summary>
    /// Sequential gearbox with automatic or manual shifting. Gear -1 is reverse, 0 is neutral,
    /// 1..N are forward gears. While a shift is in progress no torque reaches the wheels.
    /// </summary>
    public class Gearbox
    {
        public int Gear { get; private set; } = 1;
        public bool Automatic { get; set; } = true;
        public bool IsShifting => _shiftTimer > 0f;
        public int ForwardGears => _ratios.Length;

        private readonly float[] _ratios;
        private readonly float _reverse;
        private readonly float _shiftTime;
        private float _shiftTimer;
        private int _pendingGear;
        private float _sinceLastShift = 10f;

        public Gearbox(float[] ratios, float reverseRatio, float shiftTime)
        {
            _ratios = ratios;
            _reverse = reverseRatio;
            _shiftTime = shiftTime;
        }

        /// <summary>Gear ratio before the final drive. Negative in reverse, zero in neutral.</summary>
        public float Ratio
        {
            get
            {
                if (Gear > 0) return _ratios[Gear - 1];
                if (Gear < 0) return -_reverse;
                return 0f;
            }
        }

        public string GearLabel => Gear switch { -1 => "R", 0 => "N", _ => Gear.ToString() };

        public void Request(int gear)
        {
            gear = Mathf.Clamp(gear, -1, _ratios.Length);
            if (gear == Gear && !IsShifting) return;
            _pendingGear = gear;
            _sinceLastShift = 0f;
            if (_shiftTime <= 0f)
            {
                _shiftTimer = 0f;
                Gear = gear;   // instant shift
                return;
            }
            _shiftTimer = _shiftTime;
            Gear = 0;   // neutral during the shift
        }

        public void ShiftUp() => Request(Mathf.Min((IsShifting ? _pendingGear : Gear) + 1, _ratios.Length));
        public void ShiftDown() => Request(Mathf.Max((IsShifting ? _pendingGear : Gear) - 1, -1));

        /// <summary>
        /// Advances shift timing and, in automatic mode, picks a gear from engine rpm.
        /// <paramref name="forwardSpeed"/> is the car's speed along its nose in m/s.
        /// </summary>
        public void Tick(float dt, float engineRpm, float throttle, float brake, float forwardSpeed,
            float shiftUpRpm, float shiftDownRpm)
        {
            _sinceLastShift += dt;
            if (_shiftTimer > 0f)
            {
                _shiftTimer -= dt;
                if (_shiftTimer <= 0f)
                {
                    Gear = _pendingGear;
                }
                return;
            }

            if (!Automatic) return;

            // Reverse when (nearly) stopped and only the brake is held; forward again on throttle.
            if (Gear >= 0 && forwardSpeed < 0.8f && brake > 0.5f && throttle < 0.05f)
            {
                Request(-1);
                return;
            }
            if (Gear < 0)
            {
                if (forwardSpeed > -0.8f && throttle > 0.5f && brake < 0.05f) Request(1);
                return;
            }
            if (Gear == 0)
            {
                Request(1);
                return;
            }

            // Hysteresis: wait a moment after each shift so the gearbox does not hunt.
            if (_sinceLastShift < 0.6f) return;
            if (engineRpm > shiftUpRpm && Gear < _ratios.Length && throttle > 0.1f)
            {
                Request(Gear + 1);
            }
            else if (Gear > 1)
            {
                // Downshift when rpm would still be under the redline in the lower gear.
                float lowerGearRpm = engineRpm * _ratios[Gear - 2] / _ratios[Gear - 1];
                bool lugging = engineRpm < shiftDownRpm;
                bool kickdown = throttle > 0.9f && lowerGearRpm < shiftUpRpm * 0.85f && engineRpm < shiftUpRpm * 0.6f;
                if ((lugging || kickdown) && lowerGearRpm < shiftUpRpm * 0.95f)
                {
                    Request(Gear - 1);
                }
            }
        }
    }
}
