using UnityEngine;

namespace SommyartGT.Core
{
    /// <summary>Physics timing for the vehicle simulation, applied before the first scene loads.</summary>
    public static class PhysicsConfig
    {
        public const float FixedStep = 1f / 60f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply()
        {
            Time.fixedDeltaTime = FixedStep;
            Time.maximumDeltaTime = 0.1f;   // on a slow frame, drop time rather than spiral
            Physics.defaultSolverIterations = 8;
            Physics.defaultSolverVelocityIterations = 2;
        }
    }
}
