using NUnit.Framework;
using SommyartGT.VehiclePhysics;
using UnityEngine;

namespace SommyartGT.Tests.EditMode
{
    public class DrivetrainTests
    {
        [Test]
        public void CurveSampling_InterpolatesAndClamps()
        {
            float[] x = { 1000f, 2000f, 3000f };
            float[] y = { 100f, 200f, 150f };
            Assert.AreEqual(100f, DrivetrainMath.SampleCurve(x, y, 500f), 1e-3f);
            Assert.AreEqual(150f, DrivetrainMath.SampleCurve(x, y, 1500f), 1e-3f);
            Assert.AreEqual(175f, DrivetrainMath.SampleCurve(x, y, 2500f), 1e-3f);
            Assert.AreEqual(150f, DrivetrainMath.SampleCurve(x, y, 9000f), 1e-3f);
        }

        [Test]
        public void EngineRpm_ClutchSlipsWhenPullingAway_LocksAtSpeed()
        {
            // Stationary, full throttle: the clutch holds launch rpm.
            Assert.AreEqual(3200f, DrivetrainMath.EngineRpm(0f, 11.8f, 1f, 900f, 3200f, 7600f), 1f);
            // Stationary, no throttle: idle.
            Assert.AreEqual(900f, DrivetrainMath.EngineRpm(0f, 11.8f, 0f, 900f, 3200f, 7600f), 1f);
            // Moving: rpm follows the wheels through the gearing.
            Assert.AreEqual(5900f, DrivetrainMath.EngineRpm(500f, 11.8f, 1f, 900f, 3200f, 7600f), 1f);
        }

        [Test]
        public void Differential_KeepsTotalTorque_AndFavoursTheSlowerWheel()
        {
            DrivetrainMath.SplitTorque(1000f, 300f, 300f, 0.5f, out float l, out float r);
            Assert.AreEqual(500f, l, 1e-3f);
            Assert.AreEqual(500f, r, 1e-3f);

            DrivetrainMath.SplitTorque(1000f, 600f, 300f, 0.5f, out l, out r);   // left spinning
            Assert.AreEqual(1000f, l + r, 1e-2f);
            Assert.Less(l, r);

            DrivetrainMath.SplitTorque(1000f, 600f, 300f, 0f, out l, out r);     // open diff
            Assert.AreEqual(l, r, 1e-3f);
        }

        [Test]
        public void SteerLimit_FallsWithSpeed()
        {
            float slow = DrivetrainMath.SteerLimit(34f, 0.22f, 55f, 0f);
            float mid = DrivetrainMath.SteerLimit(34f, 0.22f, 55f, 25f);
            float fast = DrivetrainMath.SteerLimit(34f, 0.22f, 55f, 70f);
            Assert.AreEqual(34f, slow, 1e-3f);
            Assert.Less(mid, slow);
            Assert.AreEqual(34f * 0.22f, fast, 1e-2f);
        }

        [Test]
        public void Ackermann_InnerWheelTurnsMore()
        {
            DrivetrainMath.Ackermann(20f, 2.65f, 1.6f, out float left, out float right);
            Assert.Greater(right, left, "turning right: the right wheel is inside");
            DrivetrainMath.Ackermann(-20f, 2.65f, 1.6f, out left, out right);
            Assert.Less(left, right, "turning left: the left wheel turns more (more negative)");
            Assert.Less(left, 0f);
        }

        [Test]
        public void SpringAndDamper_MatchFrequencyAndRatio()
        {
            float k = DrivetrainMath.SpringForFrequency(350f, 2f);
            float f = Mathf.Sqrt(k / 350f) / (2f * Mathf.PI);
            Assert.AreEqual(2f, f, 1e-3f);
            float c = DrivetrainMath.DamperForRatio(k, 350f, 0.4f);
            Assert.AreEqual(0.4f, c / (2f * Mathf.Sqrt(k * 350f)), 1e-4f);
        }
    }

    public class GearboxTests
    {
        private static Gearbox NewBox() => new Gearbox(new[] { 3.2f, 2.2f, 1.65f, 1.3f, 1.05f, 0.86f }, 3f, 0.18f);

        private static void Run(Gearbox g, float seconds, float rpm, float throttle, float brake, float speed)
        {
            for (float t = 0; t < seconds; t += 0.02f) g.Tick(0.02f, rpm, throttle, brake, speed, 7000f, 3300f);
        }

        [Test]
        public void Automatic_ShiftsUpAtHighRpm_WithNeutralGap()
        {
            Gearbox g = NewBox();
            Run(g, 1f, 5000f, 1f, 0f, 10f);
            Assert.AreEqual(1, g.Gear);
            g.Tick(0.02f, 7100f, 1f, 0f, 20f, 7000f, 3300f);
            Assert.IsTrue(g.IsShifting);
            Assert.AreEqual(0, g.Gear, "no drive while shifting");
            Run(g, 0.3f, 5000f, 1f, 0f, 20f);
            Assert.AreEqual(2, g.Gear);
        }

        [Test]
        public void Automatic_ShiftsDownWhenLugging()
        {
            Gearbox g = NewBox();
            g.Request(4);
            Run(g, 1f, 5000f, 0.5f, 0f, 30f);
            Assert.AreEqual(4, g.Gear);
            Run(g, 1.5f, 2500f, 0.3f, 0f, 15f);
            Assert.Less(g.Gear, 4);
        }

        [Test]
        public void Automatic_EngagesReverseWhenStoppedAndBraking_ThenForwardOnThrottle()
        {
            Gearbox g = NewBox();
            Run(g, 0.6f, 900f, 0f, 1f, 0f);
            Assert.AreEqual(-1, g.Gear);
            Assert.Less(g.Ratio, 0f);
            Run(g, 0.6f, 900f, 1f, 0f, 0f);
            Assert.AreEqual(1, g.Gear);
        }

        [Test]
        public void Manual_DoesNotShiftByItself()
        {
            Gearbox g = NewBox();
            g.Automatic = false;
            Run(g, 2f, 7500f, 1f, 0f, 30f);
            Assert.AreEqual(1, g.Gear);
            g.ShiftUp();
            Run(g, 0.3f, 5000f, 1f, 0f, 30f);
            Assert.AreEqual(2, g.Gear);
            Assert.AreEqual("2", g.GearLabel);
        }
    }
}
