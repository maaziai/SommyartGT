using System.Collections;
using NUnit.Framework;
using SommyartGT.Racing;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>Two players on one keyboard: arrows for player 1, WASD for player 2.</summary>
    public class SplitScreenTests
    {
        private Keyboard _keyboard;
        private bool _addedKeyboard;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehaviour;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _keyboard = Keyboard.current;
            if (_keyboard == null)
            {
                _keyboard = InputSystem.AddDevice<Keyboard>();
                _addedKeyboard = true;
            }
            // Batch-mode test runs have no focused window; let keyboard events through anyway.
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _editorBehaviour = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            RaceSession.Mode = RaceMode.Multiplayer;
            RaceSession.Laps = 1;
            RaceSession.Opponents = 2;
            RaceSession.ResetPlayers(2);
            RaceSession.Players[0].carId = "SGT_Vanguard";
            RaceSession.Players[0].scheme = "Keyboard";
            RaceSession.Players[1].carId = "SGT_Zuma";
            RaceSession.Players[1].scheme = "KeyboardP2";
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Press(new KeyboardState());
            if (_addedKeyboard) InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehaviour;
            RaceSession.Mode = RaceMode.QuickRace;
            RaceSession.ResetPlayers(1);
            yield return TestScenes.Clear();
        }

        /// <summary>Sets which keys are held, straight into the keyboard state the actions watch.</summary>
        private void Press(KeyboardState state) => InputState.Change(_keyboard, state);

        [UnityTest]
        public IEnumerator TwoPlayers_GetHalfTheScreenEach()
        {
            RaceManager race = RaceManager.Current;
            Assert.AreEqual(2, race.Players.Count);
            Assert.AreEqual(4, race.Racers.Count, "2 players + 2 AI");
            Rect left = race.Players[0].camera.rect, right = race.Players[1].camera.rect;
            Assert.AreEqual(new Rect(0f, 0f, 0.5f, 1f), left);
            Assert.AreEqual(new Rect(0.5f, 0f, 0.5f, 1f), right);
            Assert.AreNotSame(race.Players[0].camera, race.Players[1].camera);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, "one audio listener");

            // Each camera follows its own player's car.
            yield return new WaitForSeconds(1f);
            for (int i = 0; i < 2; i++)
            {
                float d = Vector3.Distance(race.Players[i].camera.transform.position, race.Players[i].racer.transform.position);
                Assert.Less(d, 15f, $"player {i + 1} camera is near player {i + 1}'s car");
            }

            // Each player has a HUD tag.
            int tags = 0;
            foreach (Text t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
                if (t.text == "PLAYER 1" || t.text == "PLAYER 2") tags++;
            if (tags != 2)
            {
                var all = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var names = new System.Text.StringBuilder();
                foreach (Text t in all) names.Append(t.name).Append("=").Append(t.text).Append(t.isActiveAndEnabled ? "" : "(off)").Append("; ");
                Debug.Log($"HUD texts ({all.Length}), RaceHud present: {Object.FindAnyObjectByType<SommyartGT.UI.RaceHud>() != null}: {names}");
            }
            Assert.AreEqual(2, tags, "PLAYER 1 and PLAYER 2 HUD tags");
        }

        [UnityTest]
        public IEnumerator EachPlayer_OnlyReadsTheirOwnKeys()
        {
            RaceManager race = RaceManager.Current;
            var p1 = (IVehicleInputSource)race.Players[0].input;
            var p2 = (IVehicleInputSource)race.Players[1].input;

            Press(new KeyboardState(Key.W, Key.D));
            yield return null;
            Assert.AreEqual(1f, p2.ReadInput().Throttle, 0.01f, "W is player 2's throttle");
            Assert.AreEqual(1f, p2.ReadInput().Steer, 0.01f, "D steers player 2 right");
            Assert.AreEqual(0f, p1.ReadInput().Throttle, 0.01f, "W does nothing for player 1");

            Press(new KeyboardState(Key.UpArrow, Key.LeftArrow));
            yield return null;
            Assert.AreEqual(1f, p1.ReadInput().Throttle, 0.01f, "Up is player 1's throttle");
            Assert.AreEqual(-1f, p1.ReadInput().Steer, 0.01f, "Left steers player 1 left");
            Assert.AreEqual(0f, p2.ReadInput().Throttle, 0.01f, "Up does nothing for player 2");
        }
    }
}
