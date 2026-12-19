using System.Collections;
using System.Text;
using NUnit.Framework;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>
    /// Plays the inputs a player uses to corner and drift, and checks how the car answers:
    /// it must rotate into the corner and follow its nose, not slide away sideways.
    /// </summary>
    public class DriftHandlingTests
    {
        private class ScriptedInput : IVehicleInputSource
        {
            public VehicleInputState State;
            public VehicleInputState ReadInput() => State;
        }

        private static readonly string[] Cars = { "SGT_Vanguard", "SGT_EkoR", "SGT_Zuma", "SGT_Harmattan", "SGT_Naija" };

        private GameObject _ground;
        private VehicleController _car;
        private ScriptedInput _input;

        private float _maxSlip, _endSlip, _turned, _courseTurned, _entryKmh, _endKmh;

        private IEnumerator SpawnAtSpeed(string id, float kmh)
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _ground.transform.localScale = new Vector3(400f, 1f, 400f);
            _car = VehicleCatalog.Load().Spawn(id, new Vector3(0f, 0.25f, 0f), Quaternion.identity);
            _input = new ScriptedInput();
            _car.InputSource = _input;
            _car.SetDriverAids(true, true, true, true);
            for (float t = 0f; t < 1f; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
            _input.State.Throttle = 1f;
            for (float t = 0f; t < 12f && _car.SpeedKmh < kmh; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
            _entryKmh = _car.SpeedKmh;
            _maxSlip = _turned = _courseTurned = 0f;
        }

        private float SlipAngle()
        {
            Vector3 v = _car.transform.InverseTransformDirection(_car.Body.linearVelocity);
            return new Vector2(v.x, v.z).magnitude < 2f ? 0f : Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        }

        private IEnumerator Hold(float seconds, string label)
        {
            var log = new StringBuilder($"DRIFT {_car.spec.carId} {label}:");
            float lastYaw = _car.transform.eulerAngles.y;
            Vector3 lastV = _car.Body.linearVelocity;
            int step = 0;
            for (float t = 0f; t < seconds; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                float yaw = _car.transform.eulerAngles.y;
                _turned += Mathf.DeltaAngle(lastYaw, yaw);
                lastYaw = yaw;
                Vector3 v = _car.Body.linearVelocity;
                if (v.magnitude > 2f) _courseTurned += Vector3.SignedAngle(lastV, v, Vector3.up);
                lastV = v;
                _endSlip = SlipAngle();
                _maxSlip = Mathf.Max(_maxSlip, Mathf.Abs(_endSlip));
                if (step++ % 12 == 0) log.Append($" [{t:0.0}s slip {_endSlip:0} nose {_turned:0} path {_courseTurned:0} {_car.SpeedKmh:0}km/h]");
            }
            _endKmh = _car.SpeedKmh;
            Debug.Log(log.ToString());
        }

        [TearDown]
        public void TearDown()
        {
            if (_car != null) Object.Destroy(_car.gameObject);
            if (_ground != null) Object.Destroy(_ground);
        }

        [UnityTest]
        public IEnumerator Cornering_FollowsTheNose([ValueSource(nameof(Cars))] string id)
        {
            yield return SpawnAtSpeed(id, 100f);
            _input.State.Throttle = 0.6f;
            _input.State.Steer = 1f;
            yield return Hold(1.5f, "corner");
            Assert.Greater(_courseTurned, 30f, "the car's path bends into the corner");
            Assert.Less(_maxSlip, 14f, "normal cornering does not slide");
        }

        [UnityTest]
        public IEnumerator Drift_RotatesAndCarriesThroughTheCorner([ValueSource(nameof(Cars))] string id)
        {
            yield return SpawnAtSpeed(id, 100f);
            // Tap the handbrake to start the slide, then hold steering and throttle.
            _input.State.Steer = 1f;
            _input.State.Handbrake = true;
            yield return Hold(0.6f, "handbrake");
            _input.State.Handbrake = false;
            yield return Hold(1.2f, "power");
            Assert.That(_maxSlip, Is.InRange(12f, 50f), "a visible drift that does not turn the car sideways");
            Assert.Greater(_courseTurned, 45f, "the path bends through the corner instead of sliding on");
            Assert.Greater(_endKmh, _entryKmh * 0.5f, "the drift keeps its speed");
            _input.State.Steer = 0f;
            yield return Hold(1.2f, "straighten");
            Assert.Less(Mathf.Abs(_endSlip), 6f, "the car straightens when the steering is released");
        }

        [UnityTest]
        public IEnumerator Handbrake_HeldLong_DoesNotSpinTheCar([ValueSource(nameof(Cars))] string id)
        {
            yield return SpawnAtSpeed(id, 100f);
            _input.State.Steer = 1f;
            _input.State.Handbrake = true;
            yield return Hold(2f, "long handbrake");
            Assert.Less(_maxSlip, 60f, "holding the handbrake does not throw the car sideways or around");
        }
    }
}