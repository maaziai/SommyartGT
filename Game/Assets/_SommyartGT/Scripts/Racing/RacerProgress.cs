using System;
using System.Collections.Generic;
using SommyartGT.Vehicles;
using UnityEngine;

namespace SommyartGT.Racing
{
    /// <summary>
    /// Follows one car round the track: distance raced, checkpoints, laps and lap times,
    /// wrong-way and off-track detection, and respawning at the last checkpoint.
    /// A lap only counts once every checkpoint of it has been passed in order, so cutting
    /// across the infield or reversing over the line does not score.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class RacerProgress : MonoBehaviour
    {
        public string racerName = "Driver";
        public int playerIndex = -1;           // -1 = AI
        public TrackLayout track;

        [Tooltip("Largest jump in lap distance accepted in one step; bigger jumps are cuts or teleports")]
        public float maxStep = 25f;
        public float offTrackRespawnSeconds = 4f;
        public float upsideDownRespawnSeconds = 2.5f;

        public VehicleController Car { get; private set; }
        public float LapDistance { get; private set; }
        public float Lateral { get; private set; }
        /// <summary>Total distance raced from the start line; negative while on the grid.</summary>
        public float RaceDistance { get; private set; }
        public int LapsCompleted { get; private set; }
        public int CurrentLap => LapsCompleted + 1;
        /// <summary>Checkpoints passed in the current lap (0..checkpointCount).</summary>
        public int CheckpointsThisLap { get; private set; }
        public float LapStartTime { get; private set; }
        public float BestLap { get; private set; } = float.PositiveInfinity;
        public float LastLap { get; private set; }
        public readonly List<float> LapTimes = new List<float>();
        public bool Finished { get; private set; }
        public float FinishTime { get; private set; }
        public bool WrongWay { get; private set; }
        public bool OffTrack { get; private set; }
        public int Position { get; set; } = 1;
        public bool Timing { get; set; }

        /// <summary>(racer, lap number just completed, lap time)</summary>
        public event Action<RacerProgress, int, float> LapCompleted;
        public event Action<RacerProgress, int> CheckpointPassed;
        public event Action<RacerProgress> Respawned;

        private int _hint = -1;
        private float _bestDistance;            // furthest valid race distance reached
        private float _wrongWayTimer, _offTrackTimer, _upsideDownTimer, _stuckTimer;
        private float _clock;                   // race clock owned by the RaceManager

        private float CheckpointSpacing => track.Length / Mathf.Max(1, track.checkpointCount);

        private void Awake() => Car = GetComponent<VehicleController>();

        /// <summary>Places the racer on the grid: progress starts from its position behind the line.</summary>
        public void Begin(TrackLayout layout)
        {
            track = layout;
            _hint = -1;
            LapDistance = track.Project(transform.position, ref _hint, out float lateral);
            Lateral = lateral;
            RaceDistance = track.Delta(0f, LapDistance);   // a few metres negative on the grid
            _bestDistance = RaceDistance;
            LapsCompleted = 0;
            CheckpointsThisLap = 0;
            LapTimes.Clear();
            BestLap = float.PositiveInfinity;
            Finished = false;
        }

        /// <summary>Called by the race manager when the lights go green.</summary>
        public void StartTiming(float clock)
        {
            _clock = clock;
            LapStartTime = clock;
            Timing = true;
        }

        public void Tick(float clock, float dt)
        {
            _clock = clock;
            if (track == null || track.Count < 2) return;

            float previous = LapDistance;
            LapDistance = track.Project(transform.position, ref _hint, out float lateral);
            Lateral = lateral;
            float step = track.Delta(previous, LapDistance);
            if (Mathf.Abs(step) <= maxStep) RaceDistance += step;

            OffTrack = Mathf.Abs(Lateral) > track.drivableHalfWidth + 6f;

            // Laps and checkpoints only count on new ground.
            if (RaceDistance > _bestDistance)
            {
                _bestDistance = RaceDistance;
                UpdateCheckpoints();
            }

            // Wrong way: moving backwards along the track for a while.
            Vector3 dir = track.DirectionAt(LapDistance);
            float along = Vector3.Dot(Car.Body != null ? Car.Body.linearVelocity : Vector3.zero, dir);
            _wrongWayTimer = along < -3f ? _wrongWayTimer + dt : 0f;
            WrongWay = _wrongWayTimer > 1.5f;

            if (!Finished) CheckRespawn(dt);
        }

        private void UpdateCheckpoints()
        {
            if (Finished) return;
            float lapStart = LapsCompleted * track.Length;
            int passed = Mathf.FloorToInt((_bestDistance - lapStart) / CheckpointSpacing);
            passed = Mathf.Clamp(passed, 0, track.checkpointCount);
            while (CheckpointsThisLap < passed)
            {
                CheckpointsThisLap++;
                if (CheckpointsThisLap < track.checkpointCount) CheckpointPassed?.Invoke(this, CheckpointsThisLap);
            }
            if (CheckpointsThisLap >= track.checkpointCount && _bestDistance >= lapStart + track.Length)
            {
                CompleteLap();
            }
        }

        private void CompleteLap()
        {
            float time = Timing ? _clock - LapStartTime : 0f;
            LapsCompleted++;
            CheckpointsThisLap = 0;
            if (Timing)
            {
                LastLap = time;
                LapTimes.Add(time);
                if (time < BestLap) BestLap = time;
                LapStartTime = _clock;
            }
            LapCompleted?.Invoke(this, LapsCompleted, time);
        }

        public void MarkFinished(float clock)
        {
            if (Finished) return;
            Finished = true;
            FinishTime = clock;
        }

        /// <summary>Total time for the laps driven so far.</summary>
        public float TotalTime
        {
            get
            {
                float sum = 0f;
                foreach (float t in LapTimes) sum += t;
                return sum;
            }
        }

        public float CurrentLapTime => Timing ? _clock - LapStartTime : 0f;

        private void CheckRespawn(float dt)
        {
            bool upsideDown = Vector3.Dot(transform.up, Vector3.up) < 0.2f;
            _upsideDownTimer = upsideDown ? _upsideDownTimer + dt : 0f;
            _offTrackTimer = OffTrack ? _offTrackTimer + dt : 0f;
            bool stuck = Timing && Car.inputEnabled && Car.SpeedKmh < 2f && Car.Throttle > 0.5f;
            _stuckTimer = stuck ? _stuckTimer + dt : 0f;
            if (transform.position.y < -30f || _upsideDownTimer > upsideDownRespawnSeconds ||
                _offTrackTimer > offTrackRespawnSeconds || _stuckTimer > 5f)
            {
                Respawn();
            }
        }

        /// <summary>Puts the car back on the road at the furthest checkpoint reached.</summary>
        public void Respawn()
        {
            float target = _bestDistance < 0f
                ? _bestDistance
                : LapsCompleted * track.Length + CheckpointsThisLap * CheckpointSpacing;
            target = Mathf.Min(target, _bestDistance) + 2f;
            Pose pose = track.RespawnPose(Mathf.Repeat(target, track.Length), Lateral * 0.5f);
            Car.ResetTo(pose.position, pose.rotation);
            _hint = -1;
            LapDistance = track.Project(pose.position, ref _hint, out float lateral);
            Lateral = lateral;
            RaceDistance = target;
            _upsideDownTimer = _offTrackTimer = _stuckTimer = _wrongWayTimer = 0f;
            Respawned?.Invoke(this);
        }
    }
}
