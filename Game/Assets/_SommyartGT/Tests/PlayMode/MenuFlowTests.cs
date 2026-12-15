using System.Collections;
using System.Reflection;
using NUnit.Framework;
using SommyartGT.Garage;
using SommyartGT.Racing;
using SommyartGT.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>Presses the real menu buttons and checks each one leads somewhere.</summary>
    public class MenuFlowTests
    {
        private MainMenu _menu;

        [UnitySetUp]
        public IEnumerator Load()
        {
            // A throwaway save file, so the tests never touch the player's progress.
            SaveSystem.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "menu_test_save.json");
            if (System.IO.File.Exists(SaveSystem.PathOverride)) System.IO.File.Delete(SaveSystem.PathOverride);
            SaveSystem.Load();
            RaceSession.ResetPlayers(1);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            _menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.IsNotNull(_menu, "MainMenu component in the menu scene");
            Invoke("ShowScreen", "Main", true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            SaveSystem.PathOverride = null;
            SaveSystem.Load();
            yield return TestScenes.Clear();
        }

        private string Current => (string)typeof(MainMenu).GetField("_current", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_menu);

        private void Invoke(string method, params object[] args) =>
            typeof(MainMenu).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_menu, args);

        /// <summary>Clicks the visible button with this label.</summary>
        private void Press(string label)
        {
            foreach (Button b in _menu.GetComponentsInChildren<Button>(false))
            {
                Text t = b.GetComponentInChildren<Text>();
                if (b.name == label || (t != null && t.text == label))
                {
                    Assert.IsTrue(b.interactable, $"{label} can be pressed");
                    b.onClick.Invoke();
                    return;
                }
            }
            Assert.Fail($"No visible button '{label}' on screen {Current}");
        }

        [UnityTest]
        public IEnumerator MainMenuButtons_EachOpenTheirScreen()
        {
            string[] buttons = { "PLAY", "GARAGE", "CAREER MODE", "MULTIPLAYER", "SETTINGS" };
            string[] screens = { "Mode", "Garage", "Career", "Multiplayer", "Settings" };
            for (int i = 0; i < buttons.Length; i++)
            {
                Assert.AreEqual("Main", Current);
                Press(buttons[i]);
                yield return null;
                Assert.AreEqual(screens[i], Current, $"{buttons[i]} opens {screens[i]}");
                Invoke("Back");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator QuickRace_FromMenuToTheGrid()
        {
            Press("PLAY");
            yield return null;
            Press("QUICK RACE");
            yield return null;
            Assert.AreEqual("CarSelect", Current);
            Press("SELECT");
            yield return null;
            Assert.AreEqual("Track", Current);
            Press("CONTINUE");
            yield return null;
            Assert.AreEqual("Prep", Current);
            Assert.AreEqual(RaceMode.QuickRace, RaceSession.Mode);
            Press("START RACE");
            float end = Time.realtimeSinceStartup + 60f;
            while (RaceManager.Current == null && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsNotNull(RaceManager.Current, "the race scene loaded");
            yield return new WaitUntil(() => RaceManager.Current.Phase != RacePhase.Loading);
            Assert.AreEqual(RaceSession.Opponents + 1, RaceManager.Current.Racers.Count);
        }
    }
}
