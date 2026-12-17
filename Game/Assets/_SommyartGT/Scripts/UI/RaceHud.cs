using System.Collections.Generic;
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
            public Image rpmFill, rpmRedline;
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
            if (count == 1) h.root.Fill();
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

            // Top left: position and lap.
            Image tl = UIKit.Panel("TopLeft", h.root, Brand.CarbonPanel);
            tl.rectTransform.At(new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(360f, 190f) * s);
            h.position = UIKit.Label("Position", tl.transform, "1/1", (int)(64 * s), TextAnchor.UpperLeft, Brand.White, FontStyle.Bold);
            h.position.rectTransform.Place(new Vector2(0f, 0.45f), Vector2.one, new Vector2(20f, 0f), new Vector2(-10f, -6f));
            h.lap = UIKit.Label("Lap", tl.transform, "LAP 1/3", (int)(30 * s), TextAnchor.LowerLeft, Brand.Silver);
            h.lap.rectTransform.Place(Vector2.zero, new Vector2(1f, 0.45f), new Vector2(20f, 8f), new Vector2(-10f, 0f));
            h.checkpoint = UIKit.Label("Checkpoint", tl.transform, "", (int)(22 * s), TextAnchor.LowerRight, Brand.Dim);
            h.checkpoint.rectTransform.Place(Vector2.zero, new Vector2(1f, 0.45f), new Vector2(10f, 8f), new Vector2(-16f, 0f));

            // Top right: timers.
            Image tr = UIKit.Panel("TopRight", h.root, Brand.CarbonPanel);
            tr.rectTransform.At(new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(380f, 130f) * s);
            h.time = UIKit.Label("Time", tr.transform, "00:00.000", (int)(44 * s), TextAnchor.UpperRight, Brand.White, FontStyle.Bold);
            h.time.rectTransform.Place(new Vector2(0f, 0.45f), Vector2.one, new Vector2(10f, 0f), new Vector2(-20f, -6f));
            h.best = UIKit.Label("Best", tr.transform, "BEST --:--.---", (int)(24 * s), TextAnchor.LowerRight, Brand.Gold);
            h.best.rectTransform.Place(Vector2.zero, new Vector2(1f, 0.45f), new Vector2(10f, 8f), new Vector2(-20f, 0f));

            // Player tag under the timers.
            h.tag = UIKit.Label("Tag", h.root, count > 1 ? $"PLAYER {view.index + 1}" : "", (int)(26 * s), TextAnchor.UpperRight,
                view.index == 0 ? Brand.Red : new Color(0.3f, 0.55f, 1f), FontStyle.Bold);
            h.tag.rectTransform.At(new Vector2(1f, 1f), new Vector2(-28f, -24f - 136f * s), new Vector2(300f, 40f));

            // Bottom right: speedometer.
            Image br = UIKit.Panel("Speedo", h.root, Brand.CarbonPanel);
            br.rectTransform.At(new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(380f, 200f) * s);
            h.speed = UIKit.Label("Speed", br.transform, "0", (int)(88 * s), TextAnchor.MiddleRight, Brand.White, FontStyle.Bold);
            h.speed.rectTransform.Place(new Vector2(0f, 0.3f), new Vector2(0.72f, 1f), Vector2.zero, new Vector2(0f, -6f));
            Text unit = UIKit.Label("Unit", br.transform, "km/h", (int)(24 * s), TextAnchor.LowerLeft, Brand.Dim);
            unit.rectTransform.Place(new Vector2(0.74f, 0.42f), new Vector2(1f, 0.75f));
            h.gear = UIKit.Label("Gear", br.transform, "N", (int)(64 * s), TextAnchor.MiddleCenter, Brand.Red, FontStyle.Bold);
            h.gear.rectTransform.Place(new Vector2(0.74f, 0.55f), new Vector2(1f, 1f));
            Image rpmBg = UIKit.Panel("RpmBar", br.transform, new Color(0.2f, 0.2f, 0.22f));
            rpmBg.rectTransform.Place(new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.26f));
            h.rpmFill = UIKit.Panel("Fill", rpmBg.transform, Brand.Silver);
            h.rpmFill.rectTransform.Fill();
            h.rpmFill.type = Image.Type.Filled;
            h.rpmFill.fillMethod = Image.FillMethod.Horizontal;
            h.rpmFill.sprite = WhiteSprite();
            h.aids = UIKit.Label("Aids", br.transform, "", (int)(18 * s), TextAnchor.LowerLeft, Brand.Gold);
            h.aids.rectTransform.Place(new Vector2(0.05f, 0.0f), new Vector2(0.95f, 0.12f));
            h.damage = UIKit.Label("Damage", br.transform, "", (int)(18 * s), TextAnchor.LowerRight, Brand.Dim);
            h.damage.rectTransform.Place(new Vector2(0.05f, 0.0f), new Vector2(0.95f, 0.12f));

            // Bottom left: mini-map.
            Image mapBg = UIKit.Panel("MiniMap", h.root, Brand.CarbonPanel);
            mapBg.rectTransform.At(new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(280f, 280f) * s);
            RawImage map = UIKit.Picture("Track", mapBg.transform, _mapTexture);
            map.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(10f, 10f), new Vector2(-10f, -10f));
            h.mapDots = map.rectTransform;
            foreach (RacerProgress r in _race.Racers)
            {
                Image dot = UIKit.Panel("Dot", h.mapDots, r == view.racer ? Brand.Red
                    : r.playerIndex >= 0 ? new Color(0.3f, 0.55f, 1f) : Brand.White);
                float size = r == view.racer ? 16f : 11f;
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = Vector2.zero;
                dot.rectTransform.sizeDelta = new Vector2(size, size) * s;
                h.dots.Add(dot);
                if (r == view.racer) dot.transform.SetAsLastSibling();
            }

            // Centre messages (countdown, wrong way, lap times).
            h.centre = UIKit.Label("Centre", h.root, "", (int)(96 * s), TextAnchor.MiddleCenter, Brand.White, FontStyle.Bold);
            h.centre.rectTransform.Place(new Vector2(0f, 0.55f), new Vector2(1f, 0.8f));
            UIKit.Shadow(h.centre, 4f);

            // Controls reminder under the countdown; fades out a few seconds after GO.
            string scheme = view.input != null ? view.input.controlScheme : "";
            h.hint = UIKit.Label("ControlsHint", h.root, ControlsGuide.StartHint(scheme), (int)(26 * s),
                TextAnchor.MiddleCenter, Brand.White, FontStyle.Bold);
            h.hint.rectTransform.Place(new Vector2(0.05f, 0.36f), new Vector2(0.95f, 0.46f));
            UIKit.Shadow(h.hint, 3f);
            return h;
        }

        private static Sprite _white;
        private static Sprite WhiteSprite()
        {
            if (_white == null) _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            return _white;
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
                // Controls reminder: shown through the countdown and the first 5 s of racing.
                float hintAlpha = _race.Phase is RacePhase.Loading or RacePhase.Countdown ? 1f
                    : _race.Phase == RacePhase.Racing ? Mathf.Clamp01(6f - _race.Clock) : 0f;
                h.hint.color = new Color(1f, 1f, 1f, hintAlpha);
                h.hint.enabled = hintAlpha > 0f;
                h.speed.text = Mathf.RoundToInt(car.SpeedKmh).ToString();
                h.gear.text = car.Gearbox != null ? car.Gearbox.GearLabel : "N";
                float rpm01 = Mathf.InverseLerp(car.spec.idleRpm, car.spec.maxRpm, car.EngineRpm);
                h.rpmFill.fillAmount = rpm01;
                h.rpmFill.color = rpm01 > 0.92f ? Brand.Red : rpm01 > 0.8f ? Brand.Gold : Brand.Silver;
                string aids = (car.AbsActive ? "ABS " : "") + (car.TcsActive ? "TCS " : "") + (car.EscActive ? "ESC" : "");
                h.aids.text = (car.automaticGearbox ? "AUTO  " : "MANUAL  ") + aids;
                h.damage.text = car.Health < 0.995f ? $"DAMAGE {Mathf.RoundToInt((1f - car.Health) * 100f)}%" : "";

                h.position.text = _race.TotalLaps > 0 || field > 1 ? $"{r.Position}<size=32>/{field}</size>" : "PRACTICE";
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
