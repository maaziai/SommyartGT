using System.Collections;
using NUnit.Framework;
using SommyartGT.Core;
using SommyartGT.Racing;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>The controls reminder at the start of a race, and the Controls page in the pause menu.</summary>
    public class ControlsHintTests
    {
        [UnitySetUp]
        public IEnumerator Setup()
        {
            GameSettings.ShowTipsAgain();
            RaceSession.Mode = RaceMode.Practice;
            RaceSession.Opponents = 0;
            RaceSession.ResetPlayers(1);
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return TestScenes.Clear();
        }

        private static Text Named(string name)
        {
            foreach (Text t in Object.FindObjectsByType<Text>(FindObjectsInactive.Include))
                if (t.name == name) return t;
            return null;
        }

        [UnityTest]
        public IEnumerator Hint_ShowsDuringCountdown_AndFadesAfterTheStart()
        {
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => Named("ControlsHint") != null);
            Text hint = Named("ControlsHint");
            yield return null;
            Debug.Log($"Start hint: {hint.text}");
            Assert.AreEqual(RacePhase.Countdown, race.Phase);
            Assert.IsTrue(hint.enabled, "hint visible in the countdown");
            StringAssert.Contains("accelerate", hint.text);
            StringAssert.Contains("pause", hint.text);
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing && race.Clock > 6.5f);
            Assert.IsFalse(hint.enabled, "hint gone once racing");
        }

        [UnityTest]
        public IEnumerator Hint_StaysHidden_OnceThePlayerKnowsTheControls()
        {
            foreach (string kind in new[] { "touch", "gamepad", "keyboard" }) GameSettings.MarkTipsSeen(kind);
            try
            {
                yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
                yield return new WaitUntil(() => Named("ControlsHint") != null);
                yield return null;
                Assert.IsFalse(Named("ControlsHint").enabled, "no tips in the countdown for a player who has driven before");
            }
            finally { GameSettings.ShowTipsAgain(); }
        }

        [UnityTest]
        public IEnumerator PauseMenu_ControlsButton_OpensTheGuide()
        {
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            race.SetPaused(true);
            yield return null;
            Button controls = null;
            foreach (Button b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude))
                if (b.name == "Controls") controls = b;
            Assert.IsNotNull(controls, "CONTROLS button in the pause menu");
            controls.onClick.Invoke();
            yield return null;
            Text title = null;
            foreach (Text t in Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude))
                if (t.text == "HOW TO DRIVE") title = t;
            Assert.IsNotNull(title, "guide is open");
            race.SetPaused(false);
            yield return null;
            Assert.IsFalse(title.gameObject.activeInHierarchy, "guide closes with the pause menu");
        }
    }
}
