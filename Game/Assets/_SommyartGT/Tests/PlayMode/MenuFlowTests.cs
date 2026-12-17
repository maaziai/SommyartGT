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
            string[] buttons = { "PLAY", "GARAGE", "CAREER MODE", "MULTIPLAYER", "HOW TO DRIVE", "SETTINGS" };
            string[] screens = { "Mode", "Garage", "Career", "Multiplayer", "Controls", "Settings" };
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
        public IEnumerator HowToDrive_ListsGamepadAndKeyboardControls()
        {
            Press("HOW TO DRIVE");
            yield return null;
            Assert.AreEqual("Controls", Current);
            var all = new System.Text.StringBuilder();
            foreach (Text t in _menu.GetComponentsInChildren<Text>(false)) all.AppendLine(t.text);
            string text = all.ToString();
            Debug.Log("Controls guide:\n" + text);
            foreach (string expected in new[] { "HOW TO DRIVE", "R2 (right trigger)", "button 6", "L2 (left trigger)", "Left stick", "START", "Up Arrow", "W", "Escape" })
                StringAssert.Contains(expected, text, $"guide shows {expected}");
            Press("BACK");
            yield return null;
            Assert.AreEqual("Main", Current, "BACK closes the guide");
        }

        private Button Find(string label, int nth = 0)
        {
            foreach (Button b in _menu.GetComponentsInChildren<Button>(false))
            {
                Text t = b.GetComponentInChildren<Text>();
                if ((b.name == label || (t != null && t.text == label)) && nth-- == 0) return b;
            }
            Assert.Fail($"No visible button '{label}' on screen {Current}");
            return null;
        }

        [UnityTest]
        public IEnumerator CarSelect_NextAndPrevious_MoveThroughTheCars()
        {
            Press("PLAY");
            yield return null;
            Press("QUICK RACE");
            yield return null;
            Assert.AreEqual("CarSelect", Current);
            FieldInfo index = typeof(MainMenu).GetField("_carIndex", BindingFlags.NonPublic | BindingFlags.Instance);
            int n = SommyartGT.Vehicles.VehicleCatalog.Load().cars.Length;
            int start = (int)index.GetValue(_menu);
            Press("Next");
            yield return null;
            Assert.AreEqual((start + 1) % n, (int)index.GetValue(_menu), "NEXT shows the next car");
            Press("Next");
            yield return null;
            Assert.AreEqual((start + 2) % n, (int)index.GetValue(_menu), "and the one after");
            Press("Prev");
            yield return null;
            Assert.AreEqual((start + 1) % n, (int)index.GetValue(_menu), "PREVIOUS steps back");
        }

        [UnityTest]
        public IEnumerator Customise_SwatchesFitAboveTheRimsRow()
        {
            Press("GARAGE");
            yield return null;
            Press("CUSTOMISE PAINT, RIMS & SPOILER");
            yield return null;
            Canvas.ForceUpdateCanvases();
            RectTransform grid = null, rims = null;
            foreach (RectTransform r in _menu.GetComponentsInChildren<RectTransform>(false))
            {
                if (r.name == "Swatches") grid = r;
                if (r.name == "Rims") rims = r;
            }
            Assert.IsNotNull(grid);
            Assert.IsNotNull(rims);
            var corners = new Vector3[4];
            rims.GetWorldCorners(corners);
            float rimsTop = corners[1].y;
            foreach (Transform s in grid)
            {
                ((RectTransform)s).GetWorldCorners(corners);
                Assert.That(corners[0].y, Is.GreaterThanOrEqualTo(rimsTop - 0.5f), $"swatch {s.GetSiblingIndex()} stays above the Rims row");
            }
        }

        [UnityTest]
        public IEnumerator Garage_EveryButtonCanBeScrolledIntoView()
        {
            Press("GARAGE");
            yield return null;
            Canvas.ForceUpdateCanvases();
            ScrollRect scroll = _menu.GetComponentInChildren<ScrollRect>(false);
            Assert.IsNotNull(scroll, "the garage list scrolls");
            Button back = Find("BACK");
            back.Select();
            yield return null;
            yield return null;
            var viewport = (RectTransform)scroll.transform;
            var corners = new Vector3[4];
            viewport.GetWorldCorners(corners);
            float bottom = corners[0].y;
            ((RectTransform)back.transform).GetWorldCorners(corners);
            Assert.That(corners[0].y, Is.GreaterThanOrEqualTo(bottom - 0.5f), "BACK scrolled into view when selected");
        }

        [UnityTest]
        public IEnumerator Garage_UpgradeSpendsCreditsAndRaisesTheLevel()
        {
            Press("GARAGE");
            yield return null;
            string car = SaveSystem.Data.selectedCar;
            int credits = SaveSystem.Data.credits;
            int price = SaveSystem.NextUpgradePrice(car, 0);
            Press("Engine");
            yield return null;
            Assert.AreEqual(1, SaveSystem.UpgradesFor(car).engine, "engine level 1");
            Assert.AreEqual(credits - price, SaveSystem.Data.credits);
            Assert.That(SaveSystem.TuningFor(car).powerMultiplier, Is.GreaterThan(1f));
            StringAssert.Contains("ENGINE  |", Find("Engine").GetComponentInChildren<Text>().text, "button shows the new level");
        }

        [UnityTest]
        public IEnumerator Garage_BuyACar()
        {
            SaveSystem.Data.credits = 30000;
            SaveSystem.Save();
            Press("GARAGE");
            yield return null;
            // Step through the cars to the Zuma (25,000 credits).
            var catalog = SommyartGT.Vehicles.VehicleCatalog.Load();
            FieldInfo index = typeof(MainMenu).GetField("_carIndex", BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < catalog.cars.Length && catalog.cars[(int)index.GetValue(_menu)].spec.carId != "SGT_Zuma"; i++)
            {
                Press("CAR >");
                yield return null;
            }
            Press("BUY");
            yield return null;
            Assert.IsTrue(SaveSystem.Owns("SGT_Zuma"), "Zuma bought");
            Assert.AreEqual(5000, SaveSystem.Data.credits);
        }

        [UnityTest]
        public IEnumerator Customise_SavesThePaint()
        {
            Press("GARAGE");
            yield return null;
            string car = SaveSystem.Data.selectedCar;
            Press("CUSTOMISE PAINT, RIMS & SPOILER");
            yield return null;
            Assert.AreEqual("Customise", Current);
            Find("Swatch", 3).onClick.Invoke();
            Press("SAVE");
            yield return null;
            var look = new PlayerSlot();
            SaveSystem.LoadLook(car, look, Color.black);
            Assert.AreEqual(MainMenu.PaintSwatches[3], look.paint, "chosen paint saved");
        }

        [UnityTest]
        public IEnumerator Career_LaterEventsLockedUntilPodiums()
        {
            Press("CAREER MODE");
            yield return null;
            Assert.IsTrue(Find(MainMenu.CareerEvents[0].name).interactable, "first event open");
            Assert.IsFalse(Find(MainMenu.CareerEvents[1].name).interactable, "second event locked on a new save");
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
