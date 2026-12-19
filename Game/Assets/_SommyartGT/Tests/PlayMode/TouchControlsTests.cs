using System.Collections;
using NUnit.Framework;
using SommyartGT.Core;
using SommyartGT.Racing;
using SommyartGT.UI;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>Holds the on-screen buttons (as a finger would) and checks the car responds.</summary>
    public class TouchControlsTests
    {
        private bool _savedTilt;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _savedTilt = GameSettings.TouchSteerTilt;
            GameSettings.TouchSteerTilt = false;
            TouchControls.ForceShow = true;
            RaceSession.Mode = RaceMode.Practice;
            RaceSession.Opponents = 0;
            RaceSession.ResetPlayers(1);
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TouchControls.ForceShow = false;
            GameSettings.TouchSteerTilt = _savedTilt;
            yield return TestScenes.Clear();
        }

        private static GameObject Button(string label)
        {
            TouchControls touch = Object.FindAnyObjectByType<TouchControls>();
            Assert.IsNotNull(touch, "touch controls shown");
            foreach (Transform t in touch.GetComponentsInChildren<Transform>())
                if (t.name == label) return t.gameObject;
            Assert.Fail($"no touch button {label}");
            return null;
        }

        private static void Hold(GameObject button, bool down)
        {
            var e = new PointerEventData(EventSystem.current);
            if (down) ExecuteEvents.Execute(button, e, ExecuteEvents.pointerDownHandler);
            else ExecuteEvents.Execute(button, e, ExecuteEvents.pointerUpHandler);
        }

        [UnityTest]
        public IEnumerator HoldingGoAndRight_DrivesAndSteersTheCar()
        {
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            VehicleController car = race.Players[0].racer.Car;
            var input = (IVehicleInputSource)race.Players[0].input;

            Hold(Button("GO"), true);
            Hold(Button(">"), true);
            yield return new WaitForSeconds(2f);
            VehicleInputState s = input.ReadInput();
            Assert.AreEqual(1f, s.Throttle, 0.01f, "GO is full throttle");
            Assert.Greater(s.Steer, 0.9f, "> steers right");
            Assert.Greater(car.SpeedKmh, 20f, "the car moves");
            Debug.Log($"Touch drive: {car.SpeedKmh:0} km/h after 2 s, steer {s.Steer:0.00}");

            Hold(Button("GO"), false);
            Hold(Button(">"), false);
            Hold(Button("BRAKE"), true);
            yield return null;
            s = input.ReadInput();
            Assert.AreEqual(0f, s.Throttle, 0.01f);
            Assert.AreEqual(1f, s.Brake, 0.01f, "BRAKE brakes");
            Hold(Button("BRAKE"), false);

            Hold(Button("II"), true);
            yield return null;
            Assert.IsTrue(race.Paused, "II pauses");
            race.TogglePause();
        }

        [Test]
        public void StartHint_NamesTheOnScreenButtons()
        {
            StringAssert.Contains("GO", ControlsGuide.StartHint(""));
            StringAssert.Contains("< or >", ControlsGuide.StartHint(""));
            GameSettings.TouchSteerTilt = true;
            StringAssert.Contains("Tilt", ControlsGuide.StartHint(""));
        }

        [Test]
        public void StartHint_OnAPhone_IgnoresSensorsListedAsGamepads()
        {
            Gamepad pad = InputSystem.AddDevice<Gamepad>();
            try { StringAssert.DoesNotContain("R2", ControlsGuide.StartHint("")); }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator Buttons_DoNotCoverTheRaceDisplay()
        {
            GameObject speedo = null;
            yield return new WaitUntil(() => (speedo = GameObject.Find("Speedo")) != null);
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (string display in new[] { "Speedo", "MiniMap", "Time", "Position", "Lap" })
            foreach (string button in new[] { "<", ">", "GO", "BRAKE", "HANDBRAKE", "CAM", "II" })
                Assert.IsFalse(ScreenRect(GameObject.Find(display)).Overlaps(ScreenRect(Button(button))), $"{button} covers {display}");
        }

        private static Rect ScreenRect(GameObject go)
        {
            var c = new Vector3[4];
            ((RectTransform)go.transform).GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        [UnityTest]
        public IEnumerator SwitchingToTiltAndBackMidRace_SwapsTheSteerButtons()
        {
            bool before = GameSettings.TouchSteerTilt;
            Accelerometer sensor = InputSystem.AddDevice<Accelerometer>();
            try
            {
                GameSettings.TouchSteerTilt = false;
                yield return null;
                GameObject right = Button(">");
                Assert.IsTrue(right.activeInHierarchy, "buttons shown with button steering");

                Hold(right, true);
                GameSettings.TouchSteerTilt = true;
                yield return null;
                Assert.IsFalse(right.activeInHierarchy, "buttons hidden with tilt steering");
                Assert.IsTrue(sensor.enabled, "tilt sensor on");

                GameSettings.TouchSteerTilt = false;
                yield return null;
                Assert.IsTrue(right.activeInHierarchy, "buttons back");
                yield return new WaitForSeconds(0.5f);
                var input = (IVehicleInputSource)RaceManager.Current.Players[0].input;
                Assert.AreEqual(0f, input.ReadInput().Steer, 0.01f, "a button hidden while held does not stick");
            }
            finally
            {
                GameSettings.TouchSteerTilt = before;
                InputSystem.RemoveDevice(sensor);
            }
        }

        [UnityTest]
        public IEnumerator NotShown_OnADesktopWithoutForceShow()
        {
            TouchControls.ForceShow = false;
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            yield return null;
            yield return null;
            if (!TouchControls.ShouldShow)
                Assert.IsNull(Object.FindAnyObjectByType<TouchControls>(), "no touch buttons on a PC with a mouse");
        }
    }
}
