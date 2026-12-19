using System;
using System.Collections.Generic;
using SommyartGT.Audio;
using SommyartGT.Core;
using SommyartGT.Environment;
using SommyartGT.Garage;
using SommyartGT.Racing;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SommyartGT.UI
{
    /// <summary>
    /// The whole frontend: Splash, Main Menu, Mode select, Car select, Garage, Customisation,
    /// Career, Multiplayer setup, Track select, Race prep and Settings. Built from code on a
    /// single canvas over the 3D showroom. Every button leads somewhere or changes something.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public Showroom showroom;
        public Texture2D logo;
        public Texture2D keyArt;

        private Canvas _canvas;
        private readonly Dictionary<string, GameObject> _screens = new Dictionary<string, GameObject>();
        private readonly Stack<string> _history = new Stack<string>();
        private string _current;
        private VehicleCatalog _catalog;
        private Text _credits;
        private int _trackIndex;   // circuit picked on the track screen (TrackCatalog order)

        // Car-select / garage state.
        private int _carIndex;
        private int _playerEditing;             // which player is choosing a car (multiplayer)
        private string _afterCarSelect = "Track";
        private Action _refreshCarSelect, _refreshGarage, _refreshCustom;

        public static readonly Color[] PaintSwatches =
        {
            new Color(0.70f, 0.04f, 0.06f), new Color(0.78f, 0.79f, 0.82f), new Color(0.05f, 0.05f, 0.06f),
            new Color(0.0f, 0.45f, 0.18f), new Color(0.95f, 0.95f, 0.95f), new Color(0.86f, 0.68f, 0.22f),
            new Color(0.05f, 0.25f, 0.75f), new Color(0.85f, 0.55f, 0.05f), new Color(0.45f, 0.1f, 0.6f),
            new Color(0.1f, 0.6f, 0.75f), new Color(0.95f, 0.8f, 0.1f), new Color(0.35f, 0.36f, 0.38f),
        };

        private void Start()
        {
            _catalog = VehicleCatalog.Load();
            _canvas = UIKit.CreateCanvas("Menu", 0);
            _canvas.transform.SetParent(transform, false);
            SaveSystem.Load();
            if (!SaveSystem.Owns(SaveSystem.Data.selectedCar)) SaveSystem.Data.selectedCar = SaveSystem.Data.ownedCars[0];
            SaveSystem.LoadLook(SaveSystem.Data.selectedCar, RaceSession.Players[0], _catalog.Get(SaveSystem.Data.selectedCar).spec.defaultPaint);

            BuildTopBar();
            BuildSplash();
            BuildMain();
            BuildModeSelect();
            BuildCarSelect();
            BuildGarage();
            BuildCustomisation();
            BuildCareer();
            BuildMultiplayer();
            BuildTrackSelect();
            BuildRacePrep();
            _screens["Settings"] = SettingsPanel.Build(_canvas.transform, Back).gameObject;
            _screens["Controls"] = ControlsGuide.Build(_canvas.transform, Back).gameObject;
            _notice.transform.SetAsLastSibling();

            string first = SceneFlow.NextMenuScreen switch
            {
                MenuScreen.Garage => "Garage",
                MenuScreen.Main => "Main",
                _ => "Splash",
            };
            ShowScreen(first, false);
            SaveSystem.Changed += UpdateCredits;
            SaveSystem.SaveFailed += ShowSaveError;
            UpdateCredits();
            if (SaveSystem.LoadFailed) ShowSaveError("Your save could not be read. A copy was kept; a new profile was started.");
        }

        private void OnDestroy()
        {
            SaveSystem.Changed -= UpdateCredits;
            SaveSystem.SaveFailed -= ShowSaveError;
        }

        private Text _notice;
        private float _noticeUntil;

        private void ShowSaveError(string message)
        {
            if (_notice == null) return;
            _notice.text = message;
            _noticeUntil = Time.unscaledTime + 6f;
        }

        private void Update()
        {
            if (_notice != null && _notice.text.Length > 0 && Time.unscaledTime > _noticeUntil) _notice.text = "";
            if (_current == "Splash")
            {
                bool any = (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                    || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                    || (Gamepad.current != null && (Gamepad.current.startButton.wasPressedThisFrame || Gamepad.current.buttonSouth.wasPressedThisFrame))
                    || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
                if (any) ShowScreen("Main", false);
                return;
            }
            bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
            if (back && _current != "Main") Back();
        }

        // ------------------------------------------------------------------------------------
        // Navigation
        // ------------------------------------------------------------------------------------
        private void ShowScreen(string name, bool remember = true)
        {
            if (remember && _current != null) _history.Push(_current);
            foreach (KeyValuePair<string, GameObject> kv in _screens) kv.Value.SetActive(kv.Key == name);
            _current = name;
            _topBar.SetActive(name != "Splash");
            MusicPlayer.Instance.Play(name is "Garage" or "Customise" ? MusicCue.Garage : MusicCue.MainMenu);
            showroom.gameObject.SetActive(name is "Main" or "CarSelect" or "Garage" or "Customise" or "Splash" or "Multiplayer");
            switch (name)
            {
                case "CarSelect":
                    // Opening the screen starts on the player's current car; NEXT/PREV then move freely.
                    if (remember) _carIndex = Mathf.Max(0, _catalog.IndexOf(RaceSession.Players[Mathf.Min(_playerEditing, RaceSession.Players.Count - 1)].carId));
                    _refreshCarSelect?.Invoke();
                    break;
                case "Garage":
                    if (remember || !_garageOpened) _carIndex = Mathf.Max(0, _catalog.IndexOf(SaveSystem.Data.selectedCar));
                    _garageOpened = true;
                    _refreshGarage?.Invoke();
                    break;
                case "Customise": _refreshCustom?.Invoke(); break;
                case "Main": showroom.Show(SaveSystem.Data.selectedCar); ApplyLook(showroom, RaceSession.Players[0]); break;
            }
            Selectable first = _screens[name].GetComponentInChildren<Selectable>();
            if (first != null) first.Select();
        }

        private void Back()
        {
            if (_history.Count == 0) { ShowScreen("Main", false); return; }
            ShowScreen(_history.Pop(), false);
        }

        private RectTransform NewScreen(string name)
        {
            RectTransform rt = UIKit.Rect(name, _canvas.transform).Fill();
            _screens[name] = rt.gameObject;
            return rt;
        }

        private RectTransform SidePanel(RectTransform screen, string title, string subtitle = null, bool scroll = false)
        {
            Image panel = UIKit.Panel("Panel", screen, Brand.CarbonPanel);
            panel.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(60f, 60f), new Vector2(700f, -140f));
            Text t = UIKit.Label("Title", panel.transform, title, 52, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
            t.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -100f), new Vector2(-40f, -10f));
            if (subtitle != null)
            {
                Text s = UIKit.Label("Subtitle", panel.transform, subtitle, 24, TextAnchor.UpperLeft, Brand.Dim);
                s.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -150f), new Vector2(-40f, -96f));
            }
            RectTransform list = UIKit.Rect("List", panel.transform).Place(Vector2.zero, Vector2.one, new Vector2(40f, 40f),
                new Vector2(-40f, subtitle != null ? -160f : -120f));
            if (scroll)
            {
                // Taller than the panel at 1080p: scroll, and follow the selected button with a pad.
                list.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
                list.gameObject.AddComponent<RectMask2D>();
                var sr = list.gameObject.AddComponent<ScrollRect>();
                RectTransform content = UIKit.Rect("Content", list);
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = Vector2.one;
                content.pivot = new Vector2(0.5f, 1f);
                content.offsetMin = content.offsetMax = Vector2.zero;
                content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                sr.content = content;
                sr.horizontal = false;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.scrollSensitivity = 40f;
                list.gameObject.AddComponent<ScrollToSelected>();
                UIKit.VerticalList(content, 14f);
                return content;
            }
            UIKit.VerticalList(list, 14f);
            return list;
        }

        private Button MenuButton(Transform list, string label, Action action, float height = 82f)
        {
            Button b = UIKit.Button(label, list, label, () => action());
            UIKit.Height(b, height);
            return b;
        }

        private GameObject _topBar;

        private void BuildTopBar()
        {
            Image bar = UIKit.Panel("TopBar", _canvas.transform, new Color(0.04f, 0.04f, 0.05f, 0.9f));
            bar.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -100f), Vector2.zero);
            _topBar = bar.gameObject;
            if (logo != null)
            {
                RawImage l = UIKit.Picture("Logo", bar.transform, logo);
                float aspect = logo.width / (float)Mathf.Max(1, logo.height);
                l.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(80f * aspect, 80f));
            }
            else
            {
                Text t = UIKit.Label("Logo", bar.transform, "SOMMYART GT", 40, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
                t.rectTransform.Place(Vector2.zero, new Vector2(0.5f, 1f), new Vector2(40f, 0f), Vector2.zero);
            }
            _credits = UIKit.Label("Credits", bar.transform, "", 32, TextAnchor.MiddleRight, Brand.Gold, FontStyle.Bold);
            _credits.rectTransform.Place(new Vector2(0.5f, 0f), Vector2.one, Vector2.zero, new Vector2(-40f, 0f));
            _notice = UIKit.Label("Notice", _canvas.transform, "", 26, TextAnchor.MiddleCenter, Brand.Red, FontStyle.Bold);
            _notice.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -150f), new Vector2(0f, -104f));
            Image stripe = UIKit.Panel("Stripe", bar.transform, Brand.Red);
            stripe.rectTransform.Place(Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 4f));
        }

        private void UpdateCredits()
        {
            if (_credits != null) _credits.text = $"CR {SaveSystem.Data.credits:N0}";
        }

        // ------------------------------------------------------------------------------------
        // Splash and main menu
        // ------------------------------------------------------------------------------------
        private void BuildSplash()
        {
            RectTransform s = NewScreen("Splash");
            Image shade = UIKit.Panel("Shade", s, new Color(0f, 0f, 0f, 0.35f));
            shade.rectTransform.Fill();
            if (logo != null)
            {
                RawImage l = UIKit.Picture("Logo", s, logo);
                float aspect = logo.width / (float)Mathf.Max(1, logo.height);
                l.rectTransform.At(new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(420f * aspect, 420f));
            }
            Text tag = UIKit.Label("Tagline", s, "NIGERIAN STREET & CIRCUIT RACING EXPERIENCE", 36, TextAnchor.MiddleCenter, Brand.Silver, FontStyle.Bold);
            tag.rectTransform.Place(new Vector2(0f, 0.3f), new Vector2(1f, 0.38f));
            UIKit.Shadow(tag);
            Text press = UIKit.Label("Press", s, "PRESS ANY KEY", 30, TextAnchor.MiddleCenter, Brand.White);
            press.rectTransform.Place(new Vector2(0f, 0.14f), new Vector2(1f, 0.2f));
            press.gameObject.AddComponent<Blink>();
        }

        private void BuildMain()
        {
            RectTransform s = NewScreen("Main");
            RectTransform list = SidePanel(s, "MAIN MENU", "Original cars. Lagos roads.");
            MenuButton(list, "PLAY", () => ShowScreen("Mode"));
            MenuButton(list, "GARAGE", () => ShowScreen("Garage"));
            MenuButton(list, "CAREER MODE", () => ShowScreen("Career"));
            MenuButton(list, "MULTIPLAYER", () => ShowScreen("Multiplayer"));
            MenuButton(list, "HOW TO DRIVE", () => ShowScreen("Controls"));
            MenuButton(list, "SETTINGS", () => ShowScreen("Settings"));
            MenuButton(list, "QUIT", SceneFlow.Quit);
        }

        private void BuildModeSelect()
        {
            RectTransform s = NewScreen("Mode");
            RectTransform list = SidePanel(s, "CHOOSE A MODE");
            ModeButton(list, "QUICK RACE", "Race five AI drivers over 3 laps. Win credits.", RaceMode.QuickRace);
            ModeButton(list, "TIME TRIAL", "Just you and the clock. Beat your best lap.", RaceMode.TimeTrial);
            ModeButton(list, "PRACTICE", "Free driving with no timer and no opponents.", RaceMode.Practice);
            MenuButton(list, "BACK", Back);
        }

        private void ModeButton(Transform list, string label, string help, RaceMode mode)
        {
            Button b = MenuButton(list, label, () =>
            {
                RaceSession.Mode = mode;
                RaceSession.CareerEvent = -1;
                RaceSession.ResetPlayers(1);
                RaceSession.Opponents = mode == RaceMode.QuickRace ? 5 : 0;
                _playerEditing = 0;
                _afterCarSelect = "Track";
                ShowScreen("CarSelect");
            }, 96f);
            Text t = UIKit.Label("Help", b.transform, help, 20, TextAnchor.LowerCenter, Brand.Dim);
            t.rectTransform.Place(Vector2.zero, new Vector2(1f, 0.38f));
            b.GetComponentInChildren<Text>().rectTransform.Place(new Vector2(0f, 0.3f), Vector2.one);
        }

        // ------------------------------------------------------------------------------------
        // Car select
        // ------------------------------------------------------------------------------------
        private void BuildCarSelect()
        {
            RectTransform s = NewScreen("CarSelect");
            RectTransform list = SidePanel(s, "CHOOSE YOUR CAR");
            Text who = UIKit.Label("Who", list, "", 26, TextAnchor.MiddleLeft, Brand.Red, FontStyle.Bold);
            UIKit.Height(who, 36f);
            Text name = UIKit.Label("Name", list, "", 40, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
            UIKit.Height(name, 56f);
            Text desc = UIKit.Label("Desc", list, "", 22, TextAnchor.UpperLeft, Brand.Dim);
            UIKit.Height(desc, 70f);
            var bars = StatBars(list);
            Text locked = UIKit.Label("Locked", list, "", 24, TextAnchor.MiddleLeft, Brand.Gold);
            UIKit.Height(locked, 34f);

            RectTransform arrows = UIKit.Rect("Arrows", list);
            UIKit.Height(arrows, 76f);
            var h = arrows.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14f; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true;
            UIKit.Button("Prev", arrows, "< PREVIOUS", () => { StepCar(-1); _refreshCarSelect(); });
            UIKit.Button("Next", arrows, "NEXT >", () => { StepCar(1); _refreshCarSelect(); });
            Button choose = MenuButton(list, "SELECT", () =>
            {
                string id = _catalog.cars[_carIndex].spec.carId;
                if (RaceSession.Mode != RaceMode.Multiplayer && !SaveSystem.Owns(id)) return;
                PlayerSlot slot = RaceSession.Players[_playerEditing];
                SaveSystem.LoadLook(id, slot, _catalog.cars[_carIndex].spec.defaultPaint);
                if (_playerEditing == 0 && SaveSystem.Owns(id))
                {
                    SaveSystem.Data.selectedCar = id;
                    SaveSystem.Save();
                }
                ShowScreen(_afterCarSelect);
            });
            MenuButton(list, "BACK", Back);

            _refreshCarSelect = () =>
            {
                VehicleSpec spec = _catalog.cars[_carIndex].spec;
                who.text = RaceSession.Mode == RaceMode.Multiplayer ? $"PLAYER {_playerEditing + 1}" : "";
                name.text = spec.displayName.ToUpper();
                desc.text = spec.description;
                FillStats(bars, spec);
                bool owned = SaveSystem.Owns(spec.carId) || RaceSession.Mode == RaceMode.Multiplayer;
                locked.text = owned ? "" : $"LOCKED  |  Buy in the Garage for CR {spec.price:N0}";
                choose.interactable = owned;
                showroom.Show(spec.carId);
                var look = new PlayerSlot();
                SaveSystem.LoadLook(spec.carId, look, spec.defaultPaint);
                ApplyLook(showroom, look);
            };
        }

        private bool _garageOpened;

        private void StepCar(int d)
        {
            _carIndex = (_carIndex + d + _catalog.cars.Length) % _catalog.cars.Length;
        }

        private class Bars
        {
            public Image power, speed, handling, braking;
            public Text info;
        }

        private Bars StatBars(Transform list)
        {
            var b = new Bars
            {
                power = StatBar(list, "POWER"),
                speed = StatBar(list, "TOP SPEED"),
                handling = StatBar(list, "HANDLING"),
                braking = StatBar(list, "BRAKING"),
            };
            b.info = UIKit.Label("Info", list, "", 22, TextAnchor.MiddleLeft, Brand.Silver);
            UIKit.Height(b.info, 34f);
            return b;
        }

        private Image StatBar(Transform list, string label)
        {
            RectTransform row = UIKit.Rect(label, list);
            UIKit.Height(row, 30f);
            Text t = UIKit.Label("L", row, label, 20, TextAnchor.MiddleLeft, Brand.Dim);
            t.rectTransform.Place(Vector2.zero, new Vector2(0.3f, 1f));
            Image bg = UIKit.Panel("Bg", row, new Color(0.2f, 0.2f, 0.22f));
            bg.rectTransform.Place(new Vector2(0.3f, 0.25f), new Vector2(1f, 0.75f));
            Image fill = UIKit.Panel("Fill", bg.transform, Brand.Red);
            fill.rectTransform.Place(Vector2.zero, new Vector2(0.5f, 1f));
            return fill;
        }

        private static void SetBar(Image fill, float v) => fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(v, 0.05f, 1f), 1f);

        private static void FillStats(Bars b, VehicleSpec spec, VehicleTuning? tuning = null)
        {
            VehicleTuning t = tuning ?? VehicleTuning.Stock;
            float kw = spec.PeakPowerKw() * t.powerMultiplier;
            float mass = spec.mass * t.massMultiplier;
            SetBar(b.power, kw / 560f);
            SetBar(b.speed, (spec.GearedTopSpeedKmh() - 200f) / 160f);
            SetBar(b.handling, (spec.sidewaysGrip * t.gripMultiplier + spec.downforceCoefficient * 0.15f - 1.4f) / 0.8f);
            SetBar(b.braking, spec.brakeTorque * t.brakeMultiplier / mass / 3.2f);
            string drive = spec.drivetrain switch
            {
                Drivetrain.AllWheelDrive => "AWD",
                Drivetrain.FrontWheelDrive => "FWD",
                _ => "RWD",
            };
            b.info.text = $"{Mathf.RoundToInt(kw)} kW  |  {Mathf.RoundToInt(mass)} kg  |  {drive}  |  {spec.gearRatios.Length}-speed";
        }

        private static void ApplyLook(Showroom room, PlayerSlot look)
        {
            if (room.Appearance == null) return;
            room.Appearance.SetPaint(look.paint);
            room.Appearance.SetRimColour(look.rimColour);
            room.Appearance.SetRimStyle(look.rimStyle);
            if (look.spoiler >= 0) room.Appearance.SetSpoiler(look.spoiler);
        }

        // ------------------------------------------------------------------------------------
        // Garage: buy cars and upgrades
        // ------------------------------------------------------------------------------------
        private void BuildGarage()
        {
            RectTransform s = NewScreen("Garage");
            RectTransform list = SidePanel(s, "GARAGE", scroll: true);
            Text name = UIKit.Label("Name", list, "", 38, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
            UIKit.Height(name, 50f);
            var bars = StatBars(list);
            RectTransform arrows = UIKit.Rect("Arrows", list);
            UIKit.Height(arrows, 64f);
            var h = arrows.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14f; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true;
            UIKit.Button("Prev", arrows, "< CAR", () => { StepCar(-1); _refreshGarage(); });
            UIKit.Button("Next", arrows, "CAR >", () => { StepCar(1); _refreshGarage(); });

            Button buy = MenuButton(list, "BUY", () =>
            {
                VehicleSpec spec = _catalog.cars[_carIndex].spec;
                if (SaveSystem.TryBuyCar(spec.carId, spec.price)) _refreshGarage();
            }, 64f);
            var upgradeButtons = new Button[SaveSystem.UpgradeNames.Length];
            for (int k = 0; k < upgradeButtons.Length; k++)
            {
                int kind = k;
                upgradeButtons[k] = MenuButton(list, SaveSystem.UpgradeNames[k], () =>
                {
                    if (SaveSystem.TryBuyUpgrade(_catalog.cars[_carIndex].spec.carId, kind)) _refreshGarage();
                }, 54f);
            }
            Button customise = MenuButton(list, "CUSTOMISE PAINT, RIMS & SPOILER", () => ShowScreen("Customise"), 64f);
            Button drive = MenuButton(list, "SET AS MY CAR", () =>
            {
                string id = _catalog.cars[_carIndex].spec.carId;
                SaveSystem.Data.selectedCar = id;
                SaveSystem.Save();
                SaveSystem.LoadLook(id, RaceSession.Players[0], _catalog.cars[_carIndex].spec.defaultPaint);
                _refreshGarage();
            }, 64f);
            MenuButton(list, "BACK", Back, 64f);

            _refreshGarage = () =>
            {
                VehicleSpec spec = _catalog.cars[_carIndex].spec;
                bool owned = SaveSystem.Owns(spec.carId);
                bool mine = SaveSystem.Data.selectedCar == spec.carId;
                name.text = spec.displayName.ToUpper() + (mine ? "  <size=24><color=#dcae38>YOUR CAR</color></size>" : "");
                FillStats(bars, spec, SaveSystem.TuningFor(spec.carId));
                buy.gameObject.SetActive(!owned);
                buy.SetLabel($"BUY FOR CR {spec.price:N0}");
                buy.interactable = SaveSystem.Data.credits >= spec.price;
                CarUpgrades u = SaveSystem.UpgradesFor(spec.carId);
                for (int k = 0; k < upgradeButtons.Length; k++)
                {
                    int level = SaveSystem.GetLevel(u, k);
                    int price = SaveSystem.NextUpgradePrice(spec.carId, k);
                    upgradeButtons[k].gameObject.SetActive(owned);
                    upgradeButtons[k].SetLabel(price < 0
                        ? $"{SaveSystem.UpgradeNames[k].ToUpper()}  {new string('|', level)}  MAX"
                        : $"{SaveSystem.UpgradeNames[k].ToUpper()}  {new string('|', level)}{new string('.', SaveSystem.MaxLevel - level)}  CR {price:N0}");
                    upgradeButtons[k].interactable = price >= 0 && SaveSystem.Data.credits >= price;
                }
                customise.gameObject.SetActive(owned);
                drive.gameObject.SetActive(owned && !mine);
                showroom.Show(spec.carId);
                var look = new PlayerSlot();
                SaveSystem.LoadLook(spec.carId, look, spec.defaultPaint);
                ApplyLook(showroom, look);
            };
        }

        // ------------------------------------------------------------------------------------
        // Customisation
        // ------------------------------------------------------------------------------------
        private void BuildCustomisation()
        {
            RectTransform s = NewScreen("Customise");
            RectTransform list = SidePanel(s, "CUSTOMISE");
            var look = new PlayerSlot();

            Text paintLabel = UIKit.Label("PaintLabel", list, "PAINT", 24, TextAnchor.LowerLeft, Brand.Dim);
            UIKit.Height(paintLabel, 32f);
            RectTransform grid = UIKit.Rect("Swatches", list);
            UIKit.Height(grid, 120f);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 6;
            g.cellSize = new Vector2(76f, 52f);   // 6 x 76 + 5 x 12 = 516, inside the 560 px list
            g.spacing = new Vector2(12f, 12f);
            foreach (Color c in PaintSwatches)
            {
                Color colour = c;
                Button b = UIKit.Button("Swatch", grid, "", () => { look.paint = colour; ApplyLook(showroom, look); }, 10, colour);
                b.transform.Find("Accent").gameObject.SetActive(false);
            }
            Action r1 = UIKit.OptionRow(list, "Rims", () => VehicleAppearance.RimStyleNames[look.rimStyle],
                d => { look.rimStyle = (look.rimStyle + d + VehicleAppearance.RimStyleCount) % VehicleAppearance.RimStyleCount; ApplyLook(showroom, look); });
            Color[] rimColours = { new Color(0.75f, 0.75f, 0.78f), new Color(0.08f, 0.08f, 0.09f), new Color(0.86f, 0.68f, 0.22f), new Color(0.35f, 0.36f, 0.38f), new Color(0.95f, 0.95f, 0.95f) };
            string[] rimColourNames = { "Silver", "Black", "Gold", "Gunmetal", "White" };
            int rimColourIndex = 0;
            Action r2 = UIKit.OptionRow(list, "Rim colour", () => rimColourNames[rimColourIndex],
                d => { rimColourIndex = (rimColourIndex + d + rimColours.Length) % rimColours.Length; look.rimColour = rimColours[rimColourIndex]; ApplyLook(showroom, look); });
            Action r3 = UIKit.OptionRow(list, "Spoiler", () => VehicleAppearance.SpoilerNames[Mathf.Max(0, look.spoiler)],
                d => { look.spoiler = (Mathf.Max(0, look.spoiler) + d + VehicleAppearance.SpoilerCount) % VehicleAppearance.SpoilerCount; ApplyLook(showroom, look); });
            MenuButton(list, "SAVE", () =>
            {
                if (!SaveSystem.SaveLook(look.carId, look.paint, look.rimColour, look.rimStyle, look.spoiler)) return;   // stay; the notice says why
                if (RaceSession.Players[0].carId == look.carId) SaveSystem.LoadLook(look.carId, RaceSession.Players[0], look.paint);
                Back();
            }, 72f);
            MenuButton(list, "CANCEL", Back, 72f);

            _refreshCustom = () =>
            {
                VehicleSpec spec = _catalog.cars[_carIndex].spec;
                SaveSystem.LoadLook(spec.carId, look, spec.defaultPaint);
                showroom.Show(spec.carId);
                if (look.spoiler < 0) look.spoiler = VehicleAppearance.DefaultSpoilerOf(_catalog.Get(spec.carId).prefab);
                rimColourIndex = 0;
                for (int i = 0; i < rimColours.Length; i++)
                    if (Vector4.Distance(rimColours[i], look.rimColour) < 0.02f) rimColourIndex = i;
                r1(); r2(); r3();
                showroom.Show(spec.carId);
                ApplyLook(showroom, look);
            };
        }

        // ------------------------------------------------------------------------------------
        // Career
        // ------------------------------------------------------------------------------------
        public struct CareerEvent
        {
            public string name;
            public int laps, opponents;
            public AiDifficulty difficulty;
            public Weather weather;
            public TimeOfDay time;
            public int unlockWins;    // earlier events needed in the top 3
        }

        public static readonly CareerEvent[] CareerEvents =
        {
            new CareerEvent { name = "Island Sprint", laps = 2, opponents = 3, difficulty = AiDifficulty.Easy, weather = Weather.Dry, time = TimeOfDay.Day, unlockWins = 0 },
            new CareerEvent { name = "Lagoon Bridge Cup", laps = 3, opponents = 5, difficulty = AiDifficulty.Easy, weather = Weather.Dry, time = TimeOfDay.Sunset, unlockWins = 1 },
            new CareerEvent { name = "Harmattan Haze", laps = 3, opponents = 5, difficulty = AiDifficulty.Medium, weather = Weather.Dry, time = TimeOfDay.Day, unlockWins = 2 },
            new CareerEvent { name = "Rainy Season Run", laps = 3, opponents = 6, difficulty = AiDifficulty.Medium, weather = Weather.Wet, time = TimeOfDay.Day, unlockWins = 3 },
            new CareerEvent { name = "Eko Night Lights", laps = 4, opponents = 7, difficulty = AiDifficulty.Hard, weather = Weather.Dry, time = TimeOfDay.Night, unlockWins = 4 },
            new CareerEvent { name = "Grand Expressway Final", laps = 5, opponents = 7, difficulty = AiDifficulty.Hard, weather = Weather.Wet, time = TimeOfDay.Night, unlockWins = 5 },
        };

        private void BuildCareer()
        {
            RectTransform s = NewScreen("Career");
            RectTransform list = SidePanel(s, "CAREER MODE", "Finish in the top 3 to unlock the next event. Double credits.");
            var buttons = new List<Button>();
            for (int i = 0; i < CareerEvents.Length; i++)
            {
                int index = i;
                buttons.Add(MenuButton(list, CareerEvents[i].name, () => StartCareerEvent(index), 74f));
            }
            MenuButton(list, "BACK", Back, 74f);
            // Refresh labels whenever the screen is shown.
            var refresher = s.gameObject.AddComponent<OnEnableHook>();
            refresher.action = () =>
            {
                int podiums = 0;
                foreach (int p in SaveSystem.Data.careerPlaces) if (p > 0 && p <= 3) podiums++;
                for (int i = 0; i < CareerEvents.Length; i++)
                {
                    CareerEvent e = CareerEvents[i];
                    int place = i < SaveSystem.Data.careerPlaces.Count ? SaveSystem.Data.careerPlaces[i] : 0;
                    bool open = podiums >= e.unlockWins || place > 0;
                    string best = place > 0 ? $"  BEST {UIKit.Ordinal(place)}" : "";
                    buttons[i].SetLabel(open ? $"{i + 1}. {e.name.ToUpper()}  <size=20>{e.laps} LAPS, {e.weather}, {e.time}{best}</size>"
                        : $"{i + 1}. LOCKED  <size=20>needs {e.unlockWins} podiums</size>");
                    buttons[i].interactable = open;
                }
            };
        }

        private void StartCareerEvent(int index)
        {
            CareerEvent e = CareerEvents[index];
            RaceSession.Mode = RaceMode.Career;
            RaceSession.CareerEvent = index;
            RaceSession.ResetPlayers(1);
            SaveSystem.LoadLook(SaveSystem.Data.selectedCar, RaceSession.Players[0], _catalog.Get(SaveSystem.Data.selectedCar).spec.defaultPaint);
            RaceSession.Laps = e.laps;
            RaceSession.Opponents = e.opponents;
            RaceSession.Difficulty = e.difficulty;
            RaceSession.Weather = e.weather;
            RaceSession.TimeOfDay = e.time;
            RaceSession.TrackScene = "Track_LagosGrandExpressway";
            ShowScreen("Prep");
        }

        // ------------------------------------------------------------------------------------
        // Multiplayer setup
        // ------------------------------------------------------------------------------------
        private static readonly string[] SchemeNames = { "Keyboard (arrows)", "Keyboard (WASD)", "Gamepad 1", "Gamepad 2" };

        private static int SchemeIndex(PlayerSlot p) => p.scheme switch
        {
            "Keyboard" => 0,
            "KeyboardP2" => 1,
            _ => p.gamepadIndex == 0 ? 2 : 3,
        };

        private static void SetScheme(PlayerSlot p, int i)
        {
            i = (i + 4) % 4;
            p.scheme = i == 0 ? "Keyboard" : i == 1 ? "KeyboardP2" : "Gamepad";
            p.gamepadIndex = i == 3 ? 1 : 0;
        }

        private void BuildMultiplayer()
        {
            RectTransform s = NewScreen("Multiplayer");
            RectTransform list = SidePanel(s, "SPLIT-SCREEN", "Two players on one screen. Use two gamepads, or keyboard and a gamepad.");
            Text pads = UIKit.Label("Pads", list, "", 22, TextAnchor.MiddleLeft, Brand.Gold);
            UIKit.Height(pads, 34f);
            var refreshers = new List<Action>();
            for (int p = 0; p < 2; p++)
            {
                int player = p;
                refreshers.Add(UIKit.OptionRow(list, $"Player {p + 1} controls",
                    // Built before the screen opens, when only one player slot may exist yet.
                    () => player < RaceSession.Players.Count ? SchemeNames[SchemeIndex(RaceSession.Players[player])] : "",
                    d => SetScheme(RaceSession.Players[player], SchemeIndex(RaceSession.Players[player]) + d)));
                Button car = MenuButton(list, "", () =>
                {
                    _playerEditing = player;
                    _afterCarSelect = "Multiplayer";
                    ShowScreen("CarSelect");
                }, 64f);
                refreshers.Add(() => car.SetLabel($"PLAYER {player + 1} CAR: {_catalog.Get(RaceSession.Players[player].carId).spec.displayName.ToUpper()}"));
            }
            Text warning = UIKit.Label("Warning", list, "", 22, TextAnchor.MiddleLeft, Brand.Red);
            UIKit.Height(warning, 34f);
            Button go = MenuButton(list, "CHOOSE TRACK", () => ShowScreen("Track"), 72f);
            MenuButton(list, "BACK", Back, 72f);
            var hook = s.gameObject.AddComponent<OnEnableHook>();
            hook.action = () =>
            {
                RaceSession.Mode = RaceMode.Multiplayer;
                RaceSession.CareerEvent = -1;
                RaceSession.ResetPlayers(2);
                RaceSession.Opponents = 4;
                pads.text = $"Gamepads connected: {Gamepad.all.Count}";
                foreach (Action r in refreshers) r();
                showroom.Show(RaceSession.Players[0].carId);
            };
            hook.everyFrame = () =>
            {
                PlayerSlot a = RaceSession.Players[0], b = RaceSession.Players[1];
                bool clash = SchemeIndex(a) == SchemeIndex(b);
                int needPads = (a.scheme == "Gamepad" ? a.gamepadIndex + 1 : 0);
                needPads = Mathf.Max(needPads, b.scheme == "Gamepad" ? b.gamepadIndex + 1 : 0);
                bool missing = needPads > Gamepad.all.Count;
                warning.text = clash ? "Both players have the same controls." : missing ? $"Connect {needPads} gamepad(s) for these controls." : "";
                go.interactable = !clash && !missing;
                pads.text = $"Gamepads connected: {Gamepad.all.Count}";
            };
        }

        // ------------------------------------------------------------------------------------
        // Track select and race prep
        // ------------------------------------------------------------------------------------
        private void BuildTrackSelect()
        {
            RectTransform s = NewScreen("Track");
            if (keyArt != null)
            {
                RawImage art = UIKit.Picture("Art", s, keyArt);
                art.rectTransform.Place(new Vector2(0.4f, 0.2f), new Vector2(0.97f, 0.85f));
                art.color = new Color(1f, 1f, 1f, 0.95f);
            }
            RectTransform list = SidePanel(s, "TRACK", "Choose a circuit.");
            Text name = UIKit.Label("Name", list, "", 34, TextAnchor.MiddleLeft, Brand.White, FontStyle.Bold);
            UIKit.Height(name, 48f);
            Text info = UIKit.Label("Info", list, "", 22, TextAnchor.UpperLeft, Brand.Dim);
            UIKit.Height(info, 84f);
            Text credit = UIKit.Label("Credit", list, "", 18, TextAnchor.MiddleLeft, Brand.Dim);
            UIKit.Height(credit, 26f);
            Text best = UIKit.Label("Best", list, "", 24, TextAnchor.MiddleLeft, Brand.Gold);
            UIKit.Height(best, 36f);
            Action showTrack = () =>
            {
                TrackCatalog.Entry e = TrackCatalog.All[_trackIndex];
                name.text = e.name.ToUpper();
                info.text = e.info;
                credit.text = e.credit;
                float b = SaveSystem.GetBestLap(e.id, RaceSession.Players[0].carId);
                best.text = b > 0f ? $"Your best lap: {UIKit.FormatTime(b)}" : "No lap time set yet";
            };
            Action trackRow = UIKit.OptionRow(list, "Circuit", () => $"{_trackIndex + 1} of {TrackCatalog.All.Length}", d =>
            {
                _trackIndex = (_trackIndex + d + TrackCatalog.All.Length) % TrackCatalog.All.Length;
                showTrack();
            });
            UIKit.OptionRow(list, "Weather", () => RaceSession.Weather.ToString(),
                _ => RaceSession.Weather = RaceSession.Weather == Weather.Dry ? Weather.Wet : Weather.Dry);
            UIKit.OptionRow(list, "Time of day", () => RaceSession.TimeOfDay.ToString(),
                d => RaceSession.TimeOfDay = (TimeOfDay)(((int)RaceSession.TimeOfDay + d + 3) % 3));
            MenuButton(list, "CONTINUE", () =>
            {
                RaceSession.TrackScene = TrackCatalog.All[_trackIndex].scene;
                ShowScreen("Prep");
            }, 76f);
            MenuButton(list, "BACK", Back, 76f);
            s.gameObject.AddComponent<OnEnableHook>().action = () =>
            {
                _trackIndex = TrackCatalog.IndexOfScene(RaceSession.TrackScene);
                trackRow();
                showTrack();
            };
        }

        private void BuildRacePrep()
        {
            RectTransform s = NewScreen("Prep");
            RectTransform list = SidePanel(s, "RACE SETUP");
            Text summary = UIKit.Label("Summary", list, "", 24, TextAnchor.UpperLeft, Brand.Silver);
            UIKit.Height(summary, 110f);
            var rows = new List<GameObject>();
            Action lapsRow = UIKit.OptionRow(list, "Laps", () => RaceSession.Laps.ToString(),
                d => RaceSession.Laps = Mathf.Clamp(RaceSession.Laps + d, 1, 10));
            rows.Add(list.GetChild(list.childCount - 1).gameObject);
            Action oppRow = UIKit.OptionRow(list, "Opponents", () => RaceSession.Opponents.ToString(),
                d => RaceSession.Opponents = Mathf.Clamp(RaceSession.Opponents + d, 0, 7 - (RaceSession.Players.Count - 1)));
            rows.Add(list.GetChild(list.childCount - 1).gameObject);
            Action diffRow = UIKit.OptionRow(list, "AI difficulty", () => RaceSession.Difficulty.ToString(),
                d => RaceSession.Difficulty = (AiDifficulty)(((int)RaceSession.Difficulty + d + 3) % 3));
            rows.Add(list.GetChild(list.childCount - 1).gameObject);
            Action gearRow = UIKit.OptionRow(list, "Gearbox", () => RaceSession.AutomaticGearbox ? "Automatic" : "Manual",
                _ => RaceSession.AutomaticGearbox = !RaceSession.AutomaticGearbox);
            Action aidsRow = UIKit.OptionRow(list, "Driver aids", () => RaceSession.Abs && RaceSession.TractionControl && RaceSession.StabilityControl ? "All on"
                    : !RaceSession.Abs && !RaceSession.TractionControl && !RaceSession.StabilityControl ? "All off" : "Custom",
                _ =>
                {
                    bool on = !(RaceSession.Abs && RaceSession.TractionControl && RaceSession.StabilityControl);
                    RaceSession.Abs = RaceSession.TractionControl = RaceSession.StabilityControl = on;
                });
            Button start = MenuButton(list, "START RACE", SceneFlow.LoadRace, 90f);
            start.GetComponent<Image>().color = Brand.Red;
            MenuButton(list, "BACK", Back, 72f);
            s.gameObject.AddComponent<OnEnableHook>().action = () =>
            {
                bool career = RaceSession.Mode == RaceMode.Career;
                bool opponents = RaceSession.HasOpponents;
                rows[0].SetActive(!career && RaceSession.Mode != RaceMode.Practice);
                rows[1].SetActive(!career && opponents);
                rows[2].SetActive(!career && opponents);
                string mode = career ? $"Career: {CareerEvents[RaceSession.CareerEvent].name}" : RaceSession.Mode.ToString();
                var cars = new List<string>();
                foreach (PlayerSlot p in RaceSession.Players) cars.Add(_catalog.Get(p.carId).spec.displayName);
                summary.text = $"{mode}\n{TrackNames.Display(RaceSession.TrackScene)}  |  {RaceSession.Weather}, {RaceSession.TimeOfDay}\n{string.Join("  vs  ", cars)}";
                lapsRow(); oppRow(); diffRow(); gearRow(); aidsRow();
            };
        }
    }

    /// <summary>Runs an action every time its object is shown (and optionally every frame).</summary>
    public class OnEnableHook : MonoBehaviour
    {
        public Action action;
        public Action everyFrame;
        private void OnEnable() => action?.Invoke();
        private void Start() => action?.Invoke();
        private void Update() => everyFrame?.Invoke();
    }

    /// <summary>Fades a text in and out.</summary>
    public class Blink : MonoBehaviour
    {
        private Graphic _g;
        private void Awake() => _g = GetComponent<Graphic>();
        private void Update()
        {
            Color c = _g.color;
            c.a = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.2f));
            _g.color = c;
        }
    }
}
