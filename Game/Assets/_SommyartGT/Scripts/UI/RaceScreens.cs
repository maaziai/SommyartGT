using SommyartGT.Core;
using SommyartGT.Racing;
using UnityEngine;
using UnityEngine.UI;

namespace SommyartGT.UI
{
    /// <summary>
    /// Pause menu (Esc / Start) and results screen for a race scene.
    /// Pause: Resume, Reset car, Restart race, Settings, Quit to menu.
    /// Results: finishing order with times and credits, then Race again or Main menu.
    /// </summary>
    public class RaceScreens : MonoBehaviour
    {
        private RaceManager _race;
        private Canvas _canvas;
        private GameObject _pause, _results, _settings, _controls;

        private void Start()
        {
            _race = RaceManager.Current != null ? RaceManager.Current : FindAnyObjectByType<RaceManager>();
            _canvas = UIKit.CreateCanvas("RaceScreens", 20);
            _canvas.transform.SetParent(transform, false);
            BuildPause();
            _race.PauseChanged += OnPause;
            _race.RaceEnded += ShowResults;
        }

        private void OnDestroy()
        {
            if (_race == null) return;
            _race.PauseChanged -= OnPause;
            _race.RaceEnded -= ShowResults;
        }

        private void BuildPause()
        {
            Image dim = UIKit.Panel("Pause", _canvas.transform, new Color(0f, 0f, 0f, 0.65f));
            dim.rectTransform.Fill();
            _pause = dim.gameObject;
            Image box = UIKit.Panel("Box", dim.transform, Brand.CarbonPanel);
            box.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 740f));
            Text title = UIKit.Label("Title", box.transform, "PAUSED", 56, TextAnchor.MiddleCenter, Brand.White, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -110f), new Vector2(0f, -20f));
            RectTransform list = UIKit.Rect("Buttons", box.transform).Place(Vector2.zero, Vector2.one, new Vector2(60f, 40f), new Vector2(-60f, -130f));
            UIKit.VerticalList(list, 16f);
            Button resume = UIKit.Button("Resume", list, "RESUME", () => _race.SetPaused(false));
            UIKit.Height(resume, 76f);
            UIKit.Height(UIKit.Button("ResetCar", list, "RESET CAR TO TRACK", () =>
            {
                for (int i = 0; i < _race.Players.Count; i++) _race.RespawnPlayer(i);
                _race.SetPaused(false);
            }), 76f);
            UIKit.Height(UIKit.Button("Restart", list, "RESTART RACE", () =>
            {
                Time.timeScale = 1f;
                SceneFlow.LoadRace();
            }), 76f);
            UIKit.Height(UIKit.Button("Controls", list, "CONTROLS", () => _controls.SetActive(true)), 76f);
            UIKit.Height(UIKit.Button("Settings", list, "SETTINGS", () => _settings.SetActive(true)), 76f);
            UIKit.Height(UIKit.Button("Quit", list, "QUIT TO MAIN MENU", () =>
            {
                Time.timeScale = 1f;
                SceneFlow.LoadMainMenu();
            }), 76f);
            _settings = SettingsPanel.Build(_canvas.transform, () => _settings.SetActive(false)).gameObject;
            _settings.SetActive(false);
            _controls = ControlsGuide.Build(_canvas.transform, () => { _controls.SetActive(false); _resumeButton.Select(); }).gameObject;
            _pause.SetActive(false);
            _resumeButton = resume;
        }

        private Button _resumeButton;

        private void OnPause(bool paused)
        {
            _pause.SetActive(paused);
            if (!paused) { _settings.SetActive(false); _controls.SetActive(false); }
            if (paused) _resumeButton.Select();
        }

        private void ShowResults(RaceResult result)
        {
            Image dim = UIKit.Panel("Results", _canvas.transform, new Color(0f, 0f, 0f, 0.72f));
            dim.rectTransform.Fill();
            _results = dim.gameObject;
            Image box = UIKit.Panel("Box", dim.transform, Brand.CarbonPanel);
            box.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 900f));
            string mode = result.mode switch
            {
                RaceMode.TimeTrial => "TIME TRIAL",
                RaceMode.Practice => "PRACTICE",
                RaceMode.Career => "CAREER EVENT",
                RaceMode.Multiplayer => "SPLIT-SCREEN RACE",
                _ => "QUICK RACE",
            };
            Text title = UIKit.Label("Title", box.transform, $"RESULTS  <size=30><color=#9ea3ad>{mode}  |  {result.trackName.ToUpper()}</color></size>",
                52, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(50f, -110f), new Vector2(-50f, -20f));

            RectTransform table = UIKit.Rect("Table", box.transform).Place(Vector2.zero, Vector2.one, new Vector2(50f, 150f), new Vector2(-50f, -130f));
            UIKit.VerticalList(table, 6f);
            AddRow(table, "POS", "DRIVER", "CAR", "TIME", "BEST LAP", "CREDITS", Brand.Dim, null);
            foreach (RaceResult.Entry e in result.entries)
            {
                Color c = e.playerIndex == 0 ? Brand.Red : e.playerIndex == 1 ? new Color(0.3f, 0.55f, 1f) : Brand.White;
                AddRow(table, e.finished ? UIKit.Ordinal(e.position) : "DNF", e.name, e.carName,
                    e.finished ? UIKit.FormatTime(e.totalTime) : "--", UIKit.FormatTime(e.bestLap),
                    e.playerIndex >= 0 && e.reward > 0 ? $"+{e.reward:N0}" : "", c, e.playerIndex >= 0 ? new Color(1f, 1f, 1f, 0.06f) : (Color?)null);
            }

            RectTransform buttons = UIKit.Rect("Buttons", box.transform).Place(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(50f, 40f), new Vector2(-50f, 120f));
            var h = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 24f;
            h.childForceExpandWidth = true;
            h.childControlWidth = true;
            h.childControlHeight = true;
            Button again = UIKit.Button("Again", buttons, "RACE AGAIN", SceneFlow.LoadRace);
            UIKit.Button("Garage", buttons, "GARAGE", () => SceneFlow.LoadMainMenu(MenuScreen.Garage));
            UIKit.Button("Menu", buttons, "MAIN MENU", () => SceneFlow.LoadMainMenu());
            again.Select();
        }

        private static void AddRow(Transform table, string pos, string name, string car, string time, string best, string credits,
            Color colour, Color? background)
        {
            RectTransform row = UIKit.Rect("Row", table);
            UIKit.Height(row, 52f);
            if (background.HasValue) row.gameObject.AddComponent<Image>().color = background.Value;
            float[] cols = { 0f, 0.09f, 0.33f, 0.58f, 0.73f, 0.88f, 1f };
            string[] values = { pos, name, car, time, best, credits };
            for (int i = 0; i < values.Length; i++)
            {
                Text t = UIKit.Label("C" + i, row, values[i], 28, i >= 3 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, colour,
                    i == 0 ? FontStyle.Bold : FontStyle.Normal);
                t.rectTransform.Place(new Vector2(cols[i], 0f), new Vector2(cols[i + 1], 1f), new Vector2(10f, 0f), new Vector2(-10f, 0f));
            }
        }
    }
}
