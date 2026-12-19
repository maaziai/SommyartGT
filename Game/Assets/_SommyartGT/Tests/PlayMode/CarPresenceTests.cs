using System.Collections;
using NUnit.Framework;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>The shadow under the car, body lean on the springs, and brake lights.</summary>
    public class CarPresenceTests
    {
        private class ScriptedInput : IVehicleInputSource
        {
            public VehicleInputState State;
            public VehicleInputState ReadInput() => State;
        }

        private static readonly string[] Cars = { "SGT_Vanguard", "SGT_EkoR", "SGT_Zuma", "SGT_Harmattan", "SGT_Naija" };
        private GameObject _ground;
        private VehicleController _car;

        [TearDown]
        public void TearDown()
        {
            if (_car != null) Object.Destroy(_car.gameObject);
            if (_ground != null) Object.Destroy(_ground);
        }

        [UnityTest]
        public IEnumerator Car_SitsOnItsShadow_LeansAndLightsItsBrakes([ValueSource(nameof(Cars))] string id)
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _ground.transform.localScale = new Vector3(200f, 1f, 200f);
            _car = VehicleCatalog.Load().Spawn(id, new Vector3(0f, 0.25f, 0f), Quaternion.identity);
            var input = new ScriptedInput();
            _car.InputSource = input;
            CarPresence presence = _car.GetComponent<CarPresence>();
            VehicleAppearance look = _car.GetComponent<VehicleAppearance>();
            yield return new WaitForSeconds(1.5f);

            Transform shadow = presence.contactShadow.transform;
            Assert.IsTrue(presence.contactShadow.enabled, "shadow drawn");
            Assert.AreEqual(0.03f, shadow.position.y, 0.03f, "shadow lies on the ground");
            Assert.Greater(Vector3.Dot(-shadow.forward, Vector3.up), 0.99f, "shadow faces up");
            Assert.Greater(Mathf.Abs(Vector3.Dot(shadow.up, _car.transform.forward)), 0.99f, "its long side runs along the car");

            input.State.Throttle = 1f;
            float squat = 0f;
            for (float t = 0f; t < 4f; t += Time.deltaTime) { squat = Mathf.Min(squat, presence.Lean.x); yield return null; }
            Assert.Less(squat, -0.2f, "the nose lifts under power");

            input.State.Steer = 1f;
            float roll = 0f;
            for (float t = 0f; t < 1f; t += Time.deltaTime) { roll = Mathf.Max(roll, presence.Lean.y); yield return null; }
            Assert.Greater(roll, 0.3f, "the body leans out of a right-hand bend");

            Color idle = BrakeGlow(look);
            input.State = new VehicleInputState { Brake = 1f };
            float dive = 0f;
            for (float t = 0f; t < 1f; t += Time.deltaTime) { dive = Mathf.Max(dive, presence.Lean.x); yield return null; }
            Assert.Greater(dive, 0.3f, "the nose dips under braking");
            Assert.Greater(BrakeGlow(look).r, idle.r + 1f, "brake lights brighten");
            Debug.Log($"PRESENCE {id}: squat {squat:0.0}, roll {roll:0.0}, dive {dive:0.0} degrees, brake glow {idle.r:0.0} to {BrakeGlow(look).r:0.0}");
        }

        private static Color BrakeGlow(VehicleAppearance look)
        {
            var block = new MaterialPropertyBlock();
            look.rearLights.GetPropertyBlock(block);
            return block.isEmpty ? look.rearLightIdle : block.GetColor(VehicleAppearance.EmissionColorId);
        }
    }
}
