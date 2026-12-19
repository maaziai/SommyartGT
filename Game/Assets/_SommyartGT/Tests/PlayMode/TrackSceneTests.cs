using System.Collections;
using NUnit.Framework;
using SommyartGT.Racing;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>Loads the Lagos Grand Expressway scene and checks it is a drivable circuit.</summary>
    public class TrackSceneTests
    {
        private const string Scene = "Track_LagosGrandExpressway";

        private class Pedal : IVehicleInputSource
        {
            public VehicleInputState State;
            public VehicleInputState ReadInput() => State;
        }

        [UnitySetUp]
        public IEnumerator Load()
        {
            RaceSession.Mode = RaceMode.Practice;
            RaceSession.Opponents = 0;
            RaceSession.ResetPlayers(1);
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload() => TestScenes.Clear();

        [Test]
        public void Layout_IsAClosedLapOfAboutThreeKilometres()
        {
            var track = Object.FindAnyObjectByType<TrackLayout>();
            Assert.IsNotNull(track);
            Assert.That(track.Length, Is.InRange(2800f, 3500f));
            Assert.That(track.grid.Length, Is.GreaterThanOrEqualTo(8));
            Assert.That(Vector3.Distance(track.centre[0], track.centre[track.Count - 1]), Is.LessThan(6f), "closed loop");
        }

        [Test]
        public void EveryPartOfTheRacingLineHasRoadUnderIt()
        {
            var track = Object.FindAnyObjectByType<TrackLayout>();
            int missing = 0;
            for (float d = 0f; d < track.Length; d += 15f)
            {
                Vector3 p = track.PointAt(d) + Vector3.up * 3f;
                if (!UnityEngine.Physics.Raycast(p, Vector3.down, out RaycastHit hit, 8f) ||
                    !(hit.collider.name.StartsWith("ROAD_") || hit.collider.name.StartsWith("CONCRETE_") || hit.collider.name.StartsWith("KERB_"))
                    || Mathf.Abs(hit.point.y - (p.y - 3f)) > 0.6f)   // the road must be at the racing line's height, not under it
                {
                    missing++;
                    Debug.Log(hit.collider != null
                        ? $"No road at {d:0} m ({p.y - 3f:0.0} m high): hit {hit.collider.name} at {hit.point.y:0.0}"
                        : $"No road at {d:0} m ({p.y - 3f:0.0} m high): nothing below");
                }
            }
            Assert.AreEqual(0, missing, "points on the racing line without a road surface");
        }

        [Test]
        public void Roadside_IsBuiltUpButNeverBlocksTheTrack()
        {
            var track = Object.FindAnyObjectByType<TrackLayout>();
            int trees = 0, pavements = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (t.name.StartsWith("PF_PalmTree") || t.name.StartsWith("PF_ShadeTree")) trees++;
                if (t.name.StartsWith("SIDEWALK_")) pavements++;
            }
            Assert.Greater(trees, 100, "trees along the road");
            Assert.Greater(pavements, 10, "walkways behind the barriers");

            int samples = 0, builtUp = 0;
            for (float d = 0f; d < track.Length; d += 15f)
            {
                Vector3 p = track.PointAt(d) + Vector3.up * 2f;
                samples++;
                bool near = false;
                foreach (Collider c in UnityEngine.Physics.OverlapSphere(p, track.drivableHalfWidth + 1f))
                    Assert.IsFalse(c.name.StartsWith("BLD_") || c.name.Contains("Tree"), $"{c.name} on the track at {d:0} m");
                Vector3 side = Vector3.Cross(Vector3.up, track.DirectionAt(d)).normalized;
                foreach (Vector3 dir in new[] { side, -side })
                    foreach (RaycastHit hit in UnityEngine.Physics.RaycastAll(p, dir, 90f))
                        near |= hit.collider.name.StartsWith("BLD_");
                if (near) builtUp++;
            }
            Debug.Log($"Roadside: {trees} trees, {pavements} walkway pieces, buildings beside {builtUp} of {samples} points");
            Assert.Greater(builtUp, samples * 0.6f, "buildings beside most of the lap (the lagoon bridge has none)");
        }

        [UnityTest]
        public IEnumerator HeroCar_DrivesOffTheGridAndStaysOnTheRoad()
        {
            var track = Object.FindAnyObjectByType<TrackLayout>();
            // Practice with no opponents: the race manager spawns just the player's car.
            RaceManager race = RaceManager.Current;
            Assert.IsNotNull(race, "race manager in the track scene");
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            VehicleController car = race.Players[0].racer.Car;
            var pedal = new Pedal();
            car.InputSource = pedal;
            car.inputEnabled = true;
            yield return new WaitForSeconds(1f);
            int hint = -1;
            float start = track.Project(car.transform.position, ref hint, out _);
            pedal.State.Throttle = 0.6f;
            for (float t = 0f; t < 5f; t += Time.fixedDeltaTime)
            {
                // Simple lane keeping so the test drives along the track.
                float d = track.Project(car.transform.position, ref hint, out float lateral);
                Vector3 aim = track.PointAt(d + 20f);
                Vector3 local = car.transform.InverseTransformPoint(aim);
                pedal.State.Steer = Mathf.Clamp(local.x / 10f, -1f, 1f);
                yield return new WaitForFixedUpdate();
            }
            float end = track.Project(car.transform.position, ref hint, out float lat);
            float travelled = track.Delta(start, end);
            Debug.Log($"Track drive: {travelled:0} m along the lap, lateral {lat:0.0} m, {car.SpeedKmh:0} km/h");
            Assert.That(travelled, Is.GreaterThan(40f), "moved forward along the circuit");
            Assert.That(Mathf.Abs(lat), Is.LessThan(track.drivableHalfWidth), "still on the road");
            Assert.That(Vector3.Dot(car.transform.up, Vector3.up), Is.GreaterThan(0.9f));
        }
    }
}
