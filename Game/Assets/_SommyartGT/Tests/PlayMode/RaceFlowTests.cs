using System.Collections;
using System.IO;
using NUnit.Framework;
using SommyartGT.Garage;
using SommyartGT.Racing;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>Starts real races on the Lagos track and checks the race flow end to end.</summary>
    public class RaceFlowTests
    {
        private string _savePath;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "race_flow_save.json");
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSystem.PathOverride = _savePath;
            SaveSystem.Load();
            RaceSession.Mode = RaceMode.QuickRace;
            RaceSession.Laps = 1;
            RaceSession.Opponents = 3;
            RaceSession.Difficulty = AiDifficulty.Medium;
            RaceSession.ResetPlayers(1);
            RaceSession.Players[0].carId = "SGT_Vanguard";
            RaceSession.Players[0].scheme = "Keyboard";
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SaveSystem.PathOverride = null;
            SaveSystem.Load();
            if (File.Exists(_savePath)) File.Delete(_savePath);
            yield return TestScenes.Clear();
        }

        [UnityTest]
        public IEnumerator CountdownThenRace_AIDriveAway()
        {
            RaceManager race = RaceManager.Current;
            Assert.IsNotNull(race, "race manager in the track scene");
            Assert.AreEqual(4, race.Racers.Count, "player + 3 AI");
            Assert.AreEqual(1, race.Players.Count);
            Assert.AreEqual(RacePhase.Countdown, race.Phase);
            foreach (RacerProgress r in race.Racers) Assert.IsFalse(r.Car.inputEnabled, "cars held during the countdown");

            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            yield return new WaitForSeconds(12f);
            foreach (RacerProgress r in race.Racers)
            {
                if (r.playerIndex >= 0) continue;
                Debug.Log($"{r.racerName}: {r.RaceDistance:0} m, {r.Car.SpeedKmh:0} km/h, lateral {r.Lateral:0.0}");
                Assert.That(r.RaceDistance, Is.GreaterThan(120f), $"{r.racerName} drives round the lap");
                Assert.That(Mathf.Abs(r.Lateral), Is.LessThan(race.track.drivableHalfWidth + 2f), $"{r.racerName} stays on the road");
            }
            var positions = new System.Collections.Generic.HashSet<int>();
            foreach (RacerProgress r in race.Racers) positions.Add(r.Position);
            Assert.AreEqual(race.Racers.Count, positions.Count, "every racer has its own position");
        }

        [UnityTest]
        public IEnumerator AI_CompletesALapInAReasonableTime()
        {
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            RacerProgress ai = race.Racers.Find(r => r.playerIndex < 0);
            Time.timeScale = 3f;
            float limit = 150f;   // race seconds
            while (ai.LapsCompleted < 1 && race.Clock < limit) yield return null;
            Time.timeScale = 1f;
            Debug.Log($"AI lap: {ai.LastLap:0.0} s ({race.track.Length / Mathf.Max(1f, ai.LastLap) * 3.6f:0} km/h average)");
            Assert.AreEqual(1, ai.LapsCompleted, "AI finished the lap");
            Assert.That(ai.LastLap, Is.InRange(60f, limit));
        }

        private static void Place(RacerProgress racer, Pose pose)
        {
            racer.Car.Body.position = pose.position;
            racer.Car.Body.rotation = pose.rotation;
            racer.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        [UnityTest]
        public IEnumerator PlayerLap_CountsOnlyWhenDrivenInOrder()
        {
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            RacerProgress player = race.Players[0].racer;
            player.Car.Body.isKinematic = true;
            player.Car.Body.interpolation = RigidbodyInterpolation.None;   // so teleports take effect at once

            // A cut: jump straight to just before the line. No lap.
            Pose nearEnd = race.track.RespawnPose(race.track.Length - 10f);
            Place(player, nearEnd);
            yield return null;   // progress is checked once per frame
            yield return null;   // progress is checked once per frame
            Pose past = race.track.RespawnPose(15f);
            Place(player, past);
            yield return null;   // progress is checked once per frame
            yield return null;   // progress is checked once per frame
            Assert.AreEqual(0, player.LapsCompleted, "cutting the track does not count a lap");

            // Drive the whole lap in 8 m steps.
            // Drive forward from wherever the car is now, one full lap plus a little.
            float from = player.LapDistance;
            for (float moved = 8f; moved <= race.track.Length + 40f; moved += 8f)
            {
                Pose p = race.track.RespawnPose(Mathf.Repeat(from + moved, race.track.Length));
                Place(player, p);
                yield return null;   // progress is checked once per frame
            }
            Debug.Log($"Player after the lap: race distance {player.RaceDistance:0} m of {race.track.Length:0}, " +
                      $"checkpoints {player.CheckpointsThisLap}, lap distance {player.LapDistance:0}, " +
                      $"car at {player.transform.position}, kinematic {player.Car.Body.isKinematic}");
            Assert.AreEqual(1, player.LapsCompleted, "a full lap in order counts");
            Assert.IsTrue(player.Finished, "1-lap race is finished");
            yield return new WaitUntil(() => race.Phase == RacePhase.Finished);
            Assert.IsNotNull(RaceSession.LastResult);
            Assert.AreEqual(4, RaceSession.LastResult.entries.Count);
            Assert.That(SaveSystem.Data.credits, Is.GreaterThan(15000), "credits awarded");
        }
    }
}
