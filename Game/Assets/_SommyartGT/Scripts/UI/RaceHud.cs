using System.Collections.Generic;
using SommyartGT.Core;
using SommyartGT.Racing;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace SommyartGT.UI
{
    /// <summary>
    /// In-race heads-up display for every player (each in their half of the screen when two play):
    /// speed in km/h, gear, rev bar, lap, lap timer, best lap, position, checkpoints, mini-map,
    /// player tag, wrong-way warning and the 3-2-1-GO countdown.
    /// </summary>
    public class RaceHud : MonoBehaviour
    {
        private class PlayerHud
        {
            public RaceManager.PlayerView view;
            public RectTransform root;
            public Text speed, gear, lap, time, best, position, checkpoint, tag, centre, aids, damage, hint;
            public Image rpmFill;
            public string tips;             // kind of driving tips on show, empty when there are none
            public bool driven, dismissed;
            public RectTransform mapDots;
            public readonly List<Image> dots = new List<Image>();
            public float centreUntil;
        }

        private RaceManager _race;
        private Canvas _canvas;
        private readonly List<PlayerHud> _huds = new List<PlayerHud>();
        private Texture2D _mapTexture;
        private Rect _mapBounds;
        private string _centreText;
        private float _centreUntil;

        private System.Collections.IEnumerator Start()
        {
            _race = RaceManager.Current != null ? RaceManager.Current : FindAnyObjectByType<RaceManager>();
            // The field is spawned in RaceManager.Start; build the HUD only once the players exist.
            while (_race != null && _race.Players.Count == 0) yield return null;
            if (_race == null) yield break;
            _canvas = UIKit.CreateCanvas("HUD", 10);
            _canvas.transform.SetParent(transform, false);
            BuildMapTexture();
            int count = _race.Players.Count;
            foreach (RaceManager.PlayerView view in _race.Players) _huds.Add(BuildHud(view, count));
            if (_race.track != null && !string.IsNullOrEmpty(_race.track.attribution))
            {
                // Licence credit for tracks built from map data (OpenStreetMap, ODbL), always on screen.
                Text credit = UIKit.Label("MapCredit", _canvas.transform, _race.track.attribution, 18, TextAnchor.LowerCenter,
                    new Color(1f, 1f, 1f, 0.6f));
                credit.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(700f, 28f));
            }
            _race.CountdownTick += OnCountdown;
            _race.RacerFinished += OnRacerFinished;
            foreach (RacerProgress r in _race.Racers) r.LapCompleted += OnLap;
        }

        private void OnDestroy()
        {
            if (_mapTexture != null) Destroy(_mapTexture);
        }

        private PlayerHud BuildHud(RaceManager.PlayerView view, int count)
        {
            var h = new PlayerHud { view = view };
            h.root = UIKit.Rect($"P{view.index + 1}", _canvas.transform);
            if (count == 1) h.root.Fill().gameObject.AddComponent<SafeArea>();
            else h.root.Place(new Vector2(view.index * 0.5f, 0f), new Vector2(view.index * 0.5f + 0.5f, 1f));
            if (count > 1)
            {
                // Divider line between the two views.
                if (view.index == 1)
                {
                    Image div = UIKit.Panel("Divider", h.root, Brand.Carbon);
                    div.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-3f, 0f), new Vector2(3f, 0f));
                }
            }
            float s = count > 1 ? 0.8f : 1f;
            // On a phone both bottom corners belong to the thumbs, so the map and speed move up.
            bool touch = count == 1 && TouchControls.ShouldShow;

            // Top left: position and lap. No panels: outlined numbers keep the road in view.
            h.position = Number("Position", h.root, "1/1", (int)(76 * s), TextAnchor.UpperLeft, Brand.White);
            h.position.rectTransform.At(new Vector2(0f, 1f), new Vector2(34f, -18f), new Vector2(300f, 92f) * s);
            h.lap = Number("Lap", h.root, "LAP 1/3", (int)(30 * s), TextAnchor.UpperLeft, Brand.White);
            h.lap.rectTransform.At(new Vector2(0f, 1f), new Vector2(38f, -18f - 88f * s), new Vector2(220f, 38f) * s);
            h.checkpoint = Number("Checkpoint", h.root, "", (int)(22 * s), TextAnchor.UpperLeft, Brand.Silver);
            h.checkpoint.rectTransform.At(new Vector2(0f, 1f), new Vector2(38f, -18f - 126f * s), new Vector2(220f, 30f) * s);

            // Timers: top right, or top centre on a phone where pause and camera have the corner.
            Vector2 timerAt = touch ? new Vector2(0.5f, 1f) : Vector2.one;
            TextAnchor timerAlign = touch ? TextAnchor.UpperCenter : TextAnchor.UpperRight;
            float timerX = touch ? 0f : -34f;
            h.time = Number("Time", h.root, "00:00.000", (int)((touch ? 38 : 46) * s), timerAlign, Brand.White);
            h.time.rectTransform.At(timerAt, new Vector2(timerX, -18f), new Vector2(460f, 56f) * s);
            h.best = Number("Best", h.root, "BEST --:--.---", (int)((touch ? 20 : 24) * s), timerAlign, Brand.Gold);
            h.best.rectTransform.At(timerAt, new Vector2(timerX, -18f - (touch ? 46f : 58f) * s), new Vector2(560f, 34f) * s);

            // Player tag under the timers.
            h.tag = Number("Tag", h.root, count > 1 ? $"PLAYER {view.index + 1}" : "", (int)(26 * s), TextAnchor.UpperRight,
                view.index == 0 ? Brand.Red : new Color(0.3f, 0.55f, 1f));
            h.tag.rectTransform.At(new Vector2(1f, 1f), new Vector2(-34f, -18f - 96f * s), new Vector2(300f, 40f));

            // Speedometer: a round dial whose rim is the rev counter, gear above, speed across the middle.
            float d = (touch ? 196f : 272f) * s;
            Image dial = UIKit.Panel("Speedo", h.root, new Color(0.02f, 0.025f, 0.035f, 0.42f));
            dial.sprite = HudArt.Disc;
            dial.raycastTarget = false;
            if (touch) dial.rectTransform.At(Vector2.one, new Vector2(-28f, -128f), new Vector2(d, d));
            else dial.rectTransform.At(new Vector2(1f, 0f), new Vector2(-34f, 30f), new Vector2(d, d));
            Sweep("RpmTrack", dial.transform, new Color(1f, 1f, 1f, 0.20f)).fillAmount = GaugeSweep;
            h.rpmFill = Sweep("RpmFill", dial.transform, Brand.White);
            h.gear = Number("Gear", dial.transform, "N", (int)(d * 0.17f), TextAnchor.MiddleCenter, Brand.Gold);
            h.gear.rectTransform.Place(new Vector2(0.2f, 0.66f), new Vector2(0.8f, 0.88f));
            h.speed = Number("Speed", dial.transform, "0", (int)(d * 0.34f), TextAnchor.MiddleCenter, Brand.White);
            h.speed.rectTransform.Place(new Vector2(0.05f, 0.32f), new Vector2(0.93f, 0.70f));
            Text unit = Number("Unit", dial.transform, "km/h", (int)(d * 0.095f), TextAnchor.MiddleCenter, Brand.Silver);
            unit.rectTransform.Place(new Vector2(0.2f, 0.20f), new Vector2(0.8f, 0.33f));
            h.aids = Number("Aids", dial.transform, "", (int)(d * 0.07f), TextAnchor.MiddleCenter, Brand.Gold);
            h.aids.rectTransform.Place(new Vector2(0.1f, 0.09f), new Vector2(0.9f, 0.19f));
            h.damage = Number("Damage", dial.transform, "", (int)(20 * s), touch ? TextAnchor.UpperRight : TextAnchor.LowerRight, Brand.White);
            if (touch) h.damage.rectTransform.At(new Vector2(1f, 0f), new Vector2(0f, -32f), new Vector2(260f, 28f));
            else h.damage.rectTransform.At(Vector2.one, new Vector2(0f, 32f), new Vector2(260f, 28f));

            // Mini-map: round, with the whole circuit inside the circle.
            float m = (touch ? 196f : 252f) * s;
            Image mapBg = UIKit.Panel("MiniMap", h.root, new Color(0.02f, 0.025f, 0.035f, 0.42f));
            mapBg.sprite = HudArt.Disc;
            mapBg.raycastTarget = false;
            if (touch) mapBg.rectTransform.At(new Vector2(0f, 1f), new Vector2(34f, -182f), new Vector2(m, m));
            else mapBg.rectTransform.At(Vector2.zero, new Vector2(34f, 30f), new Vector2(m, m));
            Image rim = UIKit.Panel("Rim", mapBg.transform, new Color(1f, 1f, 1f, 0.55f));
            rim.sprite = HudArt.Ring;
            rim.raycastTarget = false;
            rim.rectTransform.Fill();
            RawImage map = UIKit.Picture("Track", mapBg.transform, _mapTexture);
            map.rectTransform.Place(new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f));
            h.mapDots = map.rectTransform;
            foreach (RacerProgress r in _race.Racers)
            {
                Image dot = UIKit.Panel("Dot", h.mapDots, r == view.racer ? Brand.Red
                    : r.playerIndex >= 0 ? new Color(0.3f, 0.55f, 1f) : Brand.White);
                float size = r == view.racer ? 18f : 12f;
                dot.sprite = HudArt.Disc;
                dot.raycastTarget = false;
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = Vector2.zero;
                dot.rectTransform.sizeDelta = new Vector2(size, size) * s;
                h.dots.Add(dot);
                if (r == view.racer) dot.transform.SetAsLastSibling();
            }

            // Centre messages (countdown, wrong way, lap times).
            h.centre = UIKit.Label("Centre", h.root, "", (int)(96 * s), TextAnchor.MiddleCenter, Brand.White, FontStyle.Bold);
            h.centre.rectTransform.Place(new Vector2(0f, 0.55f), new Vector2(1f, 0.8f));
            UIKit.Shadow(h.centre, 4f);

            // Driving tips under the countdown, only until the player has driven with them or tapped them away.
            string scheme = view.input != null ? view.input.controlScheme : "";
            string kind = ControlsGuide.TipKind(scheme);
            h.tips = GameSettings.TipsSeen(kind) ? "" : kind;
            h.hint = UIKit.Label("ControlsHint", h.root, ControlsGuide.StartHint(scheme) + (kind == "touch" ? "\n<size=20>Tap here to hide</size>" : ""),
                (int)(26 * s), TextAnchor.MiddleCenter, Brand.White, FontStyle.Bold);
            h.hint.rectTransform.Place(new Vector2(0.2f, 0.75f), new Vector2(0.8f, 0.86f));
            UIKit.Shadow(h.hint, 3f);
            if (kind == "touch")
            {
                h.hint.raycastTarget = true;
                h.hint.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    h.dismissed = true;
                    GameSettings.MarkTipsSeen(kind);
                });
            }
            return h;
        }

        private const float GaugeSweep = 0.75f;   // the dial runs three quarters of the way round

        private static Text Number(string name, Transform parent, string text, int size, TextAnchor align, Color colour)
        {
            Text t = UIKit.Label(name, parent, text, size, align, colour, FontStyle.BoldAndItalic);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Shadow(t);
            return t;
        }

        /// <summary>An arc round the dial that fills clockwise from the lower left.</summary>
        private static Image Sweep(string name, Transform parent, Color colour)
        {
            Image img = UIKit.Panel(name, parent, colour);
            img.sprite = HudArt.Gauge;
            img.raycastTarget = false;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Bottom;
            img.fillClockwise = true;
            img.rectTransform.Fill();
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            return img;
        }

        private void BuildMapTexture()
        {
            TrackLayout t = _race.track;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            foreach (Vector3 p in t.centre)
            {
                min = Vector2.Min(min, new Vector2(p.x, p.z));
                max = Vector2.Max(max, new Vector2(p.x, p.z));
            }
            float size = Mathf.Max(max.x - min.x, max.y - min.y) * 1.08f;
            Vector2 mid = (min + max) * 0.5f;
            _mapBounds = new Rect(mid.x - size * 0.5f, mid.y - size * 0.5f, size, size);
            const int res = 256;
            _mapTexture = new Texture2D(res, res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[res * res];
            for (int i = 0; i < t.centre.Length; i++)
            {
                Vector2 a = MapUV(t.centre[i]) * res, b = MapUV(t.centre[(i + 1) % t.centre.Length]) * res;
                int steps = Mathf.CeilToInt(Vector2.Distance(a, b)) + 1;
                for (int k = 0; k <= steps; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, k / (float)steps);
                    for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int x = (int)p.x + dx, y = (int)p.y + dy;
                        if (x < 0 || y < 0 || x >= res || y >= res) continue;
                        px[y * res + x] = i == 0 && k == 0 ? new Color32(220, 175, 55, 255) : new Color32(200, 202, 210, 230);
                    }
                }
            }
            _mapTexture.SetPixels32(px);
            _mapTexture.Apply();
        }

        private Vector2 MapUV(Vector3 world) =>
            new Vector2((world.x - _mapBounds.x) / _mapBounds.width, (world.z - _mapBounds.y) / _mapBounds.height);

        private void OnCountdown(int n)
        {
            _centreText = n > 0 ? n.ToString() : "GO!";
            _centreUntil = Time.unscaledTime + (n > 0 ? 0.9f : 1.2f);
        }

        private void OnLap(RacerProgress racer, int lap, float time)
        {
            PlayerHud h = _huds.Find(x => x.view.racer == racer);
            if (h == null || racer.Finished || time <= 0f) return;
            bool best = Mathf.Approximately(time, racer.BestLap);
            int total = _race.TotalLaps;
            string head = total > 0 && lap == total - 1 ? "FINAL LAP" : $"LAP {lap}";
            ShowFor(h, $"{head}\n<size=40>{UIKit.FormatTime(time)}{(best ? "  BEST" : "")}</size>", 2.5f);
        }

        private void OnRacerFinished(RacerProgress racer)
        {
            PlayerHud h = _huds.Find(x => x.view.racer == racer);
            if (h != null) ShowFor(h, $"FINISHED\n<size=48>{UIKit.Ordinal(racer.Position)}</size>", 10f);
        }

        private void ShowFor(PlayerHud h, string text, float seconds)
        {
            h.centre.text = text;
            h.centreUntil = Time.unscaledTime + seconds;
        }

        private void LateUpdate()
        {
            if (_race == null) return;
            int field = _race.Racers.Count;
            foreach (PlayerHud h in _huds)
            {
                RacerProgress r = h.view.racer;
                VehicleController car = r.Car;
                // Driving tips: shown through the countdown and the first 5 s of racing.
                if (car.SpeedKmh > 20f) h.driven = true;
                if (h.tips != "" && h.driven && _race.Phase == RacePhase.Racing && _race.Clock > 6f)
                {
                    GameSettings.MarkTipsSeen(h.tips);
                    h.tips = "";
                }
                float hintAlpha = h.tips == "" || h.dismissed ? 0f : _race.Phase is RacePhase.Loading or RacePhase.Countdown ? 1f
                    : _race.Phase == RacePhase.Racing ? Mathf.Clamp01(6f - _race.Clock) : 0f;
                h.hint.color = new Color(1f, 1f, 1f, hintAlpha);
                h.hint.enabled = hintAlpha > 0f;
                h.speed.text = Mathf.RoundToInt(car.SpeedKmh).ToString();
                h.gear.text = car.Gearbox != null ? car.Gearbox.GearLabel : "N";
                float rpm01 = Mathf.InverseLerp(car.spec.idleRpm, car.spec.maxRpm, car.EngineRpm);
                h.rpmFill.fillAmount = rpm01 * GaugeSweep;
                h.rpmFill.color = rpm01 > 0.92f ? Brand.Red : rpm01 > 0.8f ? Brand.Gold : Brand.White;
                string aids = (car.AbsActive ? "ABS " : "") + (car.TcsActive ? "TCS " : "") + (car.EscActive ? "ESC" : "");
                h.aids.text = (car.automaticGearbox ? "AUTO  " : "MANUAL  ") + aids;
                h.damage.text = car.Health < 0.995f ? $"DAMAGE {Mathf.RoundToInt((1f - car.Health) * 100f)}%" : "";

                h.position.text = _race.TotalLaps > 0 || field > 1 ? $"{r.Position}<size=36>/{field}</size>" : "PRACTICE";
                int laps = _race.TotalLaps;
                h.lap.text = laps > 0 ? $"LAP {Mathf.Min(r.CurrentLap, laps)}/{laps}" : $"LAP {r.CurrentLap}";
                h.checkpoint.text = $"CP {r.CheckpointsThisLap}/{_race.track.checkpointCount}";
                h.time.text = UIKit.FormatTime(r.Finished ? r.FinishTime : _race.Clock);
                float best = Mathf.Min(r.BestLap, Garage.SaveSystem.GetBestLap(_race.track.trackId, car.spec.carId) is var b && b > 0f ? b : float.PositiveInfinity);
                h.best.text = $"LAP {UIKit.FormatTime(r.CurrentLapTime)}   BEST {UIKit.FormatTime(best)}";

                for (int i = 0; i < _race.Racers.Count; i++)
                {
                    Vector2 uv = MapUV(_race.Racers[i].transform.position);
                    Rect area = h.mapDots.rect;
                    h.dots[i].rectTransform.anchoredPosition = new Vector2(uv.x * area.width, uv.y * area.height);
                }

                if (Time.unscaledTime < _centreUntil) h.centre.text = _centreText;
                else if (Time.unscaledTime < h.centreUntil) { /* keep lap message */ }
                else if (r.WrongWay && !r.Finished) h.centre.text = "<color=#e0303a>WRONG WAY</color>";
                else h.centre.text = "";
            }
        }
    }
}
