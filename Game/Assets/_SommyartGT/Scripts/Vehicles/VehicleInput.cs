using UnityEngine;

namespace SommyartGT.Vehicles
{
    /// <summary>One frame of driver commands. Players, AI and touch controls all produce this.</summary>
    public struct VehicleInputState
    {
        public float Steer;      // -1 left .. 1 right
        public float Throttle;   // 0..1
        public float Brake;      // 0..1
        public bool Handbrake;
        public bool ShiftUp;     // true for one frame per press
        public bool ShiftDown;   // true for one frame per press

        public static VehicleInputState Clamp(VehicleInputState s)
        {
            s.Steer = Mathf.Clamp(s.Steer, -1f, 1f);
            s.Throttle = Mathf.Clamp01(s.Throttle);
            s.Brake = Mathf.Clamp01(s.Brake);
            return s;
        }
    }

    /// <summary>Anything that can drive a <see cref="VehicleController"/>.</summary>
    public interface IVehicleInputSource
    {
        VehicleInputState ReadInput();
    }
}
