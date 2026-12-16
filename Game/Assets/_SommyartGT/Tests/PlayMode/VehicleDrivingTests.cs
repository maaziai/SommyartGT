using System.Collections;
using NUnit.Framework;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>
    /// Drives each car with scripted inputs on a flat test surface and checks the physics:
    /// it settles on its suspension, accelerates through the gears, brakes to a stop, turns,
    /// and reverses.
    /// </summary>
    public class VehicleDrivingTests
    {
        private class ScriptedInput : IVehicleInputSource
        {
            public VehicleInputState State;
            public VehicleInputState ReadInput() => State;
        }

        private GameObject _ground;
        private VehicleController _car;
        private ScriptedInput _input;

        private static readonly string[] Cars = { "SGT_Vanguard", "SGT_EkoR", "SGT_Zuma", "SGT_Harmattan", "SGT_Naija" };

        private IEnumerator Spawn(string id)
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _ground.transform.localScale = new Vector3(400f, 1f, 400f);   // 4 km square
            VehicleCatalog catalog = VehicleCatalog.Load();
            Assert.IsNotNull(catalog, "Resources/VehicleCatalog missing");
            _car = catalog.Spawn(id, new Vector3(0f, 0.25f, 0f), Quaternion.identity);
            _input = new ScriptedInput();
            _car.InputSource = _input;
            _car.SetDriverAids(true, true, true, true);
            yield return Wait(1.5f);
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return new WaitForFixedUpdate();
        }

        [TearDown]
        public void TearDown()
        {
            if (_car != null) Object.Destroy(_car.gameObject);
            if (_ground != null) Object.Destroy(_ground);
        }

        [UnityTest]
        public IEnumerator SettlesUprightOnItsSuspension([ValueSource(nameof(Cars))] string id)
        {
            yield return Spawn(id);
            Assert.Greater(Vector3.Dot(_car.transform.up, Vector3.up), 0.99f, "upright");
            Assert.Less(_car.Body.linearVelocity.magnitude, 0.2f, "at rest");
            float rideHeight = _car.transform.position.y;
            Assert.That(rideHeight, Is.InRange(-0.12f, 0.12f), "body sits on its wheels near the modelled height");
            int grounded = 0;
            foreach (WheelCollider w in _car.wheels) if (w.isGrounded) grounded++;
            Assert.AreEqual(4, grounded);
        }

        [UnityTest]
        public IEnumerator AcceleratesThroughTheGears([ValueSource(nameof(Cars))] string id)
        {
            yield return Spawn(id);
            _input.State.Throttle = 1f;
            yield return Wait(4f);
            float kmh4 = _car.SpeedKmh;
            Debug.Log($"{id}: {kmh4:0} km/h after 4 s, gear {_car.Gearbox.GearLabel}, rpm {_car.EngineRpm:0}");
            Assert.Greater(kmh4, 80f, "0-80 km/h in under 4 s for a GT car");
            Assert.GreaterOrEqual(_car.Gearbox.Gear, 2, "shifted up");
            Assert.Less(Mathf.Abs(_car.transform.position.x), 3f, "stays straight with no steering");
            Assert.Greater(Vector3.Dot(_car.transform.up, Vector3.up), 0.97f);
        }

        [UnityTest]
        public IEnumerator BrakesToAStop([ValueSource(nameof(Cars))] string id)
        {
            yield return Spawn(id);
            _input.State.Throttle = 1f;
            yield return Wait(4f);
            float startSpeed = _car.Body.linearVelocity.magnitude;
            Vector3 start = _car.transform.position;
            _input.State.Throttle = 0f;
            _input.State.Brake = 1f;
            float t = 0f;
            while (_car.Body.linearVelocity.magnitude > 0.5f && t < 6f)
            {
                yield return new WaitForFixedUpdate();
                t += Time.fixedDeltaTime;
            }
            float distance = Vector3.Distance(start, _car.transform.position);
            float decel = startSpeed / Mathf.Max(0.01f, t) / 9.81f;
            Debug.Log($"{id}: braked from {startSpeed * 3.6f:0} km/h in {distance:0.0} m, {t:0.00} s ({decel:0.00} g)");
            Assert.Less(t, 4f, "stops within 4 s");
            Assert.Greater(decel, 0.7f, "average deceleration above 0.7 g");
            Assert.Greater(Vector3.Dot(_car.transform.up, Vector3.up), 0.97f);
        }

        [UnityTest]
        public IEnumerator TurnsWhenSteering([ValueSource(nameof(Cars))] string id)
        {
            yield return Spawn(id);
            _input.State.Throttle = 0.5f;
            yield return Wait(2f);
            _input.State.Steer = 1f;
            // Sum the yaw frame by frame so a full-lock circle past 180 degrees cannot wrap.
            float turned = 0f, lastYaw = _car.transform.eulerAngles.y;
            for (float t = 0f; t < 2f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                float yaw = _car.transform.eulerAngles.y;
                turned += Mathf.DeltaAngle(lastYaw, yaw);
                lastYaw = yaw;
            }
            Debug.Log($"{id}: turned {turned:0} degrees in 2 s at {_car.SpeedKmh:0} km/h");
            Assert.Greater(turned, 20f, "steering right turns the car clockwise");
            Assert.Greater(Vector3.Dot(_car.transform.up, Vector3.up), 0.9f, "does not roll over");
        }

        [UnityTest]
        public IEnumerator ReversesWithTheBrakePedalWhenStopped()
        {
            yield return Spawn("SGT_Vanguard");
            _input.State.Brake = 1f;
            yield return Wait(3f);
            Assert.AreEqual(-1, _car.Gearbox.Gear);
            Assert.Less(_car.ForwardSpeed, -1f, "moving backwards");
        }
    }
}
