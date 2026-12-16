using SommyartGT.Cameras;
using SommyartGT.InputHandling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SommyartGT.Vehicles
{
    /// <summary>
    /// Wires one player car to its input and camera in the Drive_Test scene, and adds test-only
    /// keys: M toggles automatic/manual gears, R puts the car back at the start.
    /// </summary>
    public class DriveTestSession : MonoBehaviour
    {
        public VehicleController car;
        public Camera outputCamera;

        private VehicleCameraRig _rig;
        private Vector3 _startPos;
        private Quaternion _startRot;

        private void Start()
        {
            if (car == null) car = FindAnyObjectByType<VehicleController>();
            if (outputCamera == null) outputCamera = Camera.main;
            _startPos = car.transform.position;
            _startRot = car.transform.rotation;

            var input = car.GetComponent<PlayerVehicleInput>();
            if (input == null) input = car.gameObject.AddComponent<PlayerVehicleInput>();
            car.InputSource = input;

            _rig = new GameObject("CameraRig").AddComponent<VehicleCameraRig>();
            _rig.Setup(car, outputCamera, 0);
            input.CameraPressed += _rig.Next;

            var overlay = gameObject.GetComponent<DriveTelemetryOverlay>();
            if (overlay == null) overlay = gameObject.AddComponent<DriveTelemetryOverlay>();
            overlay.target = car;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.mKey.wasPressedThisFrame)
            {
                car.SetDriverAids(car.abs, car.tractionControl, car.stabilityControl, !car.automaticGearbox);
            }
            if (kb.rKey.wasPressedThisFrame)
            {
                car.ResetTo(_startPos + Vector3.up * 0.3f, _startRot);
                car.RepairFully();
            }
        }
    }
}
