using System;

namespace SommyartGT.Vehicles
{
    /// <summary>
    /// Multipliers applied on top of a <see cref="VehicleSpec"/> by garage upgrades and parts
    /// (engine, brakes, suspension, tyres, spoiler, weight reduction). Stock is all ones.
    /// </summary>
    [Serializable]
    public struct VehicleTuning
    {
        public float powerMultiplier;
        public float brakeMultiplier;
        public float suspensionMultiplier;
        public float gripMultiplier;
        public float massMultiplier;
        public float dragMultiplier;
        public float extraDownforce;      // added to the spec's downforce coefficient
        public float aeroBalanceShift;    // added to the front aero balance

        public static VehicleTuning Stock => new VehicleTuning
        {
            powerMultiplier = 1f,
            brakeMultiplier = 1f,
            suspensionMultiplier = 1f,
            gripMultiplier = 1f,
            massMultiplier = 1f,
            dragMultiplier = 1f,
            extraDownforce = 0f,
            aeroBalanceShift = 0f
        };
    }
}
