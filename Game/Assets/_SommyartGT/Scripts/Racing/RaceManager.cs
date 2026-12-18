using System;
using System.Collections.Generic;
using SommyartGT.Cameras;
using SommyartGT.Environment;
using SommyartGT.InputHandling;
using SommyartGT.Vehicles;
using UnityEngine;

namespace SommyartGT.Racing
{
    public enum RacePhase { Loading, Countdown, Racing, Finished }

    /// <summary>
    /// Runs a race in a track scene from the choices in <see cref="RaceSession"/>: spawns the
    /// players and AI on the grid, gives every player their own camera (split vertically for two
    /// players), runs the 3-2-1 countdown, keeps positions and lap times, and ends the race.
    /// </summary>
    // Runs before the HUD, screens, audio and touch controls so the field is spawned when they start.
    [DefaultExecutionOrder(-100)]
    public class RaceManager : MonoBehaviour
    {
        public TrackLayout track;
        public float countdownSeconds = 3f;
        [Tooltip("Seconds after the last player finishes before the results")] public float resultsDelay = 3f;

        public static RaceManager Current { get; private set; }
        public RacePhase Phase { get; private set; } = RacePhase.Loading;
        public float Clock { get; private set; }
        public float CountdownRemaining { get; private set; }
        public int TotalLaps => RaceSession.Mode == RaceMode.Practice ? 0 : RaceSession.Laps;
        public readonly List<RacerProgress> Racers = new List<RacerProgress>();
        public readonly List<PlayerView> Players = new List<PlayerView>();
        public bool Paused { get; private set; }

        public event Action<int> CountdownTick;     // 3, 2, 1, 0 = GO
        public event Action RaceStarted;
        public event Action<RacerProgress> RacerFinished;
        public event Action<RaceResult> RaceEnded;
        public event Action<bool> PauseChanged;

        /// <summary>What one human player sees and drives.</summary>
        public class PlayerView
        {
            public int index;
            public RacerProgress racer;
            public PlayerVehicleInput input;
            public VehicleCameraRig rig;
            public Camera camera;
        }

        private readonly List<RacerProgress> _finishOrder = new List<RacerProgress>();
        private float _endTimer = -1f;
        private int _lastTick = -1;

        private static readonly string[] AiNames =
        {
            "Tunde A.", "Chiamaka O.", "Emeka N.", "Aisha B.", "Kelechi U.", "Funmi A.", "Ibrahim S.", "Ngozi E.",
        };

        private void Awake()
        {
            Current = this;
            if (track == null) track = FindAnyObjectByType<TrackLayout>();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            Time.timeScale = 1f;
        }

        private void Start()
        {
            track.Build();
            var weather = FindAnyObjectByType<WeatherController>();
            SpawnField();
            weather?.Apply(RaceSession.Weather, RaceSession.TimeOfDay);
            CountdownRemaining = countdownSeconds + 1.5f;  // a moment to look at the grid
            Phase = RacePhase.Countdown;
        }

        // ------------------------------------------------------------------------------------
        // Spawning
        // ------------------------------------------------------------------------------------
        private void SpawnField()
        {
            VehicleCatalog catalog = VehicleCatalog.Load();
            int humans = Mathf.Clamp(RaceSession.Players.Count, 1, 2);
            int ai = RaceSession.HasOpponents ? Mathf.Clamp(RaceSession.Opponents, 0, track.grid.Length - humans) : 0;
            int slot = 0;

            // AI fill the front of the grid; the players start behind them, as in a real race.
            for (int i = 0; i < ai; i++)
            {
                VehicleCatalog.Entry entry = catalog.cars[(i + 1) % catalog.cars.Length];
                RacerProgress r = SpawnCar(catalog, entry.spec.carId, slot++);
                r.racerName = AiNames[i % AiNames.Length];
                var appearance = r.GetComponent<VehicleAppearance>();
                appearance?.SetPaint(Color.HSVToRGB((i * 0.137f + 0.05f) % 1f, 0.75f, 0.8f));
                var driver = r.gameObject.AddComponent<AIDriver>();
                driver.track = track;
                driver.skill = AIDriver.SkillFor(RaceSession.Difficulty) + UnityEngine.Random.Range(-0.03f, 0.03f);
                driver.laneOffset = UnityEngine.Random.Range(-2.5f, 2.5f);
                r.Car.InputSource = driver;
                r.Car.SetDriverAids(true, true, true, true);
            }

            for (int p = 0; p < humans; p++)
            {
                PlayerSlot ps = RaceSession.Players[p];
                RacerProgress r = SpawnCar(catalog, ps.carId, slot++);
                r.playerIndex = p;
                r.GetComponent<CarEffects>().shakesCamera = true;
                r.racerName = humans > 1 ? $"Player {p + 1}" : "You";
                var appearance = r.GetComponent<VehicleAppearance>();
                if (appearance != null)
                {
                    appearance.SetPaint(ps.paint);
                    appearance.SetRimColour(ps.rimColour);
                    appearance.SetRimStyle(ps.rimStyle);
                    if (ps.spoiler >= 0) appearance.SetSpoiler(ps.spoiler);
                }
                r.Car.SetDriverAids(RaceSession.Abs, RaceSession.TractionControl, RaceSession.StabilityControl, RaceSession.AutomaticGearbox);
                Garage.SaveSystem.ApplyUpgrades(r.Car, ps.carId);
                Players.Add(CreatePlayerView(p, humans, r, ps));
            }
        }

        private RacerProgress SpawnCar(VehicleCatalog catalog, string carId, int slot)
        {
            TrackLayout.GridSlot g = track.grid[Mathf.Min(slot, track.grid.Length - 1)];
            Quaternion rot = Quaternion.Euler(0f, g.yaw, 0f);
            VehicleController car = catalog.Spawn(carId, g.position + Vector3.up * 0.5f, rot);
            car.inputEnabled = false;
            car.gameObject.AddComponent<CarEffects>();   // skid marks, tyre smoke, sparks
            var r = car.gameObject.AddComponent<RacerProgress>();
            r.Begin(track);
            r.LapCompleted += OnLapCompleted;
            Racers.Add(r);
            return r;
        }

        private PlayerView CreatePlayerView(int index, int count, RacerProgress racer, PlayerSlot slot)
        {
            var input = racer.gameObject.AddComponent<PlayerVehicleInput>();
            // One player drives with any keyboard, pad or touch; split-screen players are kept to their own devices.
            if (count == 1) input.Configure("", 0);
            else input.Configure(slot.scheme, slot.gamepadIndex);
            racer.Car.InputSource = input;

            Camera cam;
            if (index == 0 && Camera.main != null) cam = Camera.main;
            else
            {
                cam = new GameObject($"Camera_P{index + 1}").AddComponent<Camera>();
                cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            }
            cam.rect = count == 1 ? new Rect(0f, 0f, 1f, 1f)
                : index == 0 ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0.5f, 0f, 0.5f, 1f);
            cam.farClipPlane = 2500f;
            // Only the first camera renders audio.
            var listener = cam.GetComponent<AudioListener>();
            if (index > 0 && listener != null) Destroy(listener);
            if (index == 0 && listener == null) cam.gameObject.AddComponent<AudioListener>();

            var rig = new GameObject($"CameraRig_P{index + 1}").AddComponent<VehicleCameraRig>();
            rig.Setup(racer.Car, cam, index);
            input.CameraPressed += rig.Next;
            input.PausePressed += TogglePause;

            var view = new PlayerView { index = index, racer = racer, input = input, rig = rig, camera = cam };
            return view;
        }

        // ------------------------------------------------------------------------------------
        // Race flow
        // ------------------------------------------------------------------------------------
        private void Update()
        {
            if (Paused) return;
            float dt = Time.deltaTime;
            switch (Phase)
            {
                case RacePhase.Countdown:
                    CountdownRemaining -= dt;
                    int tick = Mathf.CeilToInt(CountdownRemaining);
                    if (tick <= countdownSeconds && tick != _lastTick && tick > 0)
                    {
                        _lastTick = tick;
                        CountdownTick?.Invoke(tick);
                    }
                    if (CountdownRemaining <= 0f) StartRace();
                    break;
                case RacePhase.Racing:
                    Clock += dt;
                    if (_endTimer >= 0f)
                    {
                        _endTimer -= dt;
                        if (_endTimer < 0f) EndRace();
                    }
                    break;
            }
        }

        private void FixedUpdate()
        {
            foreach (RacerProgress r in Racers) r.Tick(Clock, Time.fixedDeltaTime);
            UpdatePositions();
            UpdateRubberBand();
        }

        private void StartRace()
        {
            Phase = RacePhase.Racing;
            Clock = 0f;
            foreach (RacerProgress r in Racers)
            {
                r.Car.inputEnabled = true;
                r.StartTiming(0f);
            }
            CountdownTick?.Invoke(0);
            RaceStarted?.Invoke();
        }

        private void OnLapCompleted(RacerProgress racer, int lap, float time)
        {
            if (racer.playerIndex >= 0 && RaceSession.Mode != RaceMode.Practice && time > 0f)
            {
                Garage.SaveSystem.RecordLap(track.trackId, racer.Car.spec.carId, time);
            }
            if (TotalLaps > 0 && lap >= TotalLaps && !racer.Finished)
            {
                racer.MarkFinished(Clock);
                _finishOrder.Add(racer);
                UpdatePositions();   // listeners read the final place
                RacerFinished?.Invoke(racer);
                if (racer.playerIndex >= 0)
                {
                    // Let the computer bring the player's car home.
                    var auto = racer.gameObject.AddComponent<AIDriver>();
                    auto.track = track;
                    auto.skill = 0.6f;
                    auto.rubberBand = false;
                    racer.Car.InputSource = auto;
                }
                bool allPlayersDone = true;
                foreach (PlayerView p in Players) allPlayersDone &= p.racer.Finished;
                if (allPlayersDone && _endTimer < 0f) _endTimer = resultsDelay;
            }
        }

        private void UpdatePositions()
        {
            var order = new List<RacerProgress>(Racers);
            order.Sort((a, b) =>
            {
                int ia = _finishOrder.IndexOf(a), ib = _finishOrder.IndexOf(b);
                if (ia >= 0 || ib >= 0)
                {
                    if (ia < 0) return 1;
                    if (ib < 0) return -1;
                    return ia.CompareTo(ib);
                }
                return b.RaceDistance.CompareTo(a.RaceDistance);
            });
            for (int i = 0; i < order.Count; i++) order[i].Position = i + 1;
        }

        private void UpdateRubberBand()
        {
            if (Players.Count == 0) return;
            float leader = float.MinValue;
            foreach (PlayerView p in Players) leader = Mathf.Max(leader, p.racer.RaceDistance);
            foreach (RacerProgress r in Racers)
            {
                var ai = r.GetComponent<AIDriver>();
                if (ai != null && r.playerIndex < 0) ai.LeaderGap = r.RaceDistance - leader;
            }
        }

        public RacerProgress RacerAtPosition(int position) => Racers.Find(r => r.Position == position);

        /// <summary>Ends the race now (results screen); used by the timer and by Pause > Finish.</summary>
        public void EndRace()
        {
            if (Phase == RacePhase.Finished) return;
            Phase = RacePhase.Finished;
            SetPaused(false);
            var result = new RaceResult { mode = RaceSession.Mode, trackName = track.displayName, laps = TotalLaps };
            var order = new List<RacerProgress>(Racers);
            order.Sort((a, b) => a.Position.CompareTo(b.Position));
            foreach (RacerProgress r in order)
            {
                result.entries.Add(new RaceResult.Entry
                {
                    name = r.racerName,
                    carName = r.Car.spec.displayName,
                    playerIndex = r.playerIndex,
                    finished = r.Finished,
                    totalTime = r.Finished ? r.FinishTime : r.TotalTime,
                    bestLap = r.BestLap,
                    position = r.Position,
                    reward = r.playerIndex >= 0 ? Garage.SaveSystem.RewardFor(r.Position, order.Count, RaceSession.Mode) : 0,
                });
            }
            Garage.SaveSystem.AwardRace(result);
            RaceSession.LastResult = result;
            RaceEnded?.Invoke(result);
        }

        public void TogglePause() => SetPaused(!Paused);

        public void SetPaused(bool paused)
        {
            if (Phase == RacePhase.Finished && paused) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            PauseChanged?.Invoke(paused);
        }

        /// <summary>Puts a player's car back on track at its last checkpoint (Restart car in the pause menu).</summary>
        public void RespawnPlayer(int index)
        {
            if (index >= 0 && index < Players.Count) Players[index].racer.Respawn();
        }
    }
}
