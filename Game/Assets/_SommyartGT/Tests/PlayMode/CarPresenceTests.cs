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

        /// <summary>Looks at the picture, not the setting: the lamps must be seen to glow, and more so under braking.</summary>
        [UnityTest]
        public IEnumerator TailLights_AreSeenToGlow([ValueSource(nameof(Cars))] string id)
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _ground.transform.localScale = new Vector3(200f, 1f, 200f);
            _car = VehicleCatalog.Load().Spawn(id, new Vector3(0f, 0.25f, 0f), Quaternion.identity);
            var input = new ScriptedInput();
            _car.InputSource = input;
            _car.GetComponent<VehicleAppearance>().SetPaint(new Color(0.02f, 0.05f, 0.3f));   // so red can only be the lamps
            yield return new WaitForSeconds(1f);
            // The first car of a run can be drawn before its shaders are ready: give them up to ten seconds.
            (float light, float red) idle = LampLight(_car.transform);
            for (int i = 0; i < 20 && idle.light < 5f; i++) { yield return new WaitForSeconds(0.5f); idle = LampLight(_car.transform); }
            // Brake from speed: on a standing car the same pedal selects reverse, and the brake lights go out.
            input.State = new VehicleInputState { Throttle = 1f };
            yield return new WaitForSeconds(1.5f);
            input.State = new VehicleInputState { Brake = 1f };
            yield return new WaitForSeconds(0.2f);
            (float light, float red) braking = LampLight(_car.transform);
            Debug.Log($"TAIL {id}: {idle.light:0} driving, {braking.light:0} braking, redness {braking.red:0.00}");
            Assert.Greater(idle.light, 5f, "tail lights glow");
            Assert.Greater(braking.light, idle.light * 1.2f, "brake lights are visibly brighter");
            Assert.Greater(braking.red, 0.35f, "and still red, not burnt out to white");
        }

        /// <summary>
        /// Total brightness of the lit lamp pixels, and how red they are (0 white, 1 pure red). Measured in a
        /// high-range picture, because an ordinary one clips and cannot show that one lamp is brighter than another.
        /// </summary>
        private static (float light, float red) LampLight(Transform car)
        {
            var go = new GameObject("TailCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 30f;
            go.transform.position = car.TransformPoint(0f, 0.9f, -5f);
            go.transform.LookAt(car.TransformPoint(0f, 0.8f, 0f));
            var rt = new RenderTexture(400, 200, 24, RenderTextureFormat.ARGBHalf);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(400, 200, TextureFormat.RGBAHalf, false, true);
            t.ReadPixels(new Rect(0, 0, 400, 200), 0, 0);
            t.Apply();
            RenderTexture.active = null;
            float light = 0f, red = 0f;
            foreach (Color c in t.GetPixels())
            {
                if (c.r < 0.3f || c.r < c.g * 2f || c.r < c.b * 2f) continue;   // lamps only, not sunlit ground
                light += c.r + c.g + c.b;
                red += c.r - 0.5f * (c.g + c.b);
            }
            cam.targetTexture = null;
            Object.Destroy(go);
            Object.Destroy(rt);
            Object.Destroy(t);
            return (light, light > 0f ? red / light : 0f);
        }

        private static Color BrakeGlow(VehicleAppearance look)
        {
            var block = new MaterialPropertyBlock();
            look.rearLights.GetPropertyBlock(block);
            return block.isEmpty ? look.rearLightIdle : (Color)block.GetVector(VehicleAppearance.EmissionColorId);
        }
    }
}
