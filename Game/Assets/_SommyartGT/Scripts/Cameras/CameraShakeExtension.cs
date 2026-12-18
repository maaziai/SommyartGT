using SommyartGT.Core;
using SommyartGT.Vehicles;
using Unity.Cinemachine;
using UnityEngine;

namespace SommyartGT.Cameras
{
    /// <summary>
    /// Shakes a Cinemachine camera briefly after impacts (amount from the followed car's <see cref="CarEffects"/>).
    /// Off when the Camera shake setting is off.
    /// </summary>
    public class CameraShakeExtension : CinemachineExtension
    {
        public CarEffects source;
        public float maxOffset = 0.18f;
        public float maxRoll = 2.5f;
        public float frequency = 22f;

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Noise || !GameSettings.CameraShake || source == null) return;
            float a = source.Shake;
            if (a <= 0.001f) return;
            float t = Time.time * frequency;
            var offset = new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, t) - 0.5f, 0f) * (2f * maxOffset * a);
            state.PositionCorrection += state.GetCorrectedOrientation() * offset;
            state.OrientationCorrection *= Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, t) - 0.5f) * 2f * maxRoll * a);
        }
    }
}
