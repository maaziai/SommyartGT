using System.Collections;
using NUnit.Framework;
using SommyartGT.Racing;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>The real-roads circuit built from OpenStreetMap: a drivable closed lap with the map credit.</summary>
    public class VictoriaIslandTrackTests
    {
        private const string Scene = "Track_VictoriaIslandIkoyi";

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
            RaceSession.TrackScene = Scene;
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            RaceSession.TrackScene = "Track_LagosGrandExpressway";
            yield return TestScenes.Clear();
        }

        [Test]
        public void Layout_IsTheTenKilometreLapWithItsMapCredit()
        {
            var track = Object.FindAnyObjectByType<TrackLayout>();
            Assert.IsNotNull(track);
            Assert.AreEqual("VictoriaIslandIkoyi", track.trackId);
            Assert.That(track.Length, Is.InRange(9500f, 11500f));
            Assert.That(track.grid.Length, Is.GreaterThanOrEqualTo(8));
            Assert.That(Vector3.Distance(track.centre[0], track.centre[track.Count - 1]), Is.LessThan(6f), "closed loop");
            StringAssert.Contains("OpenStreetMap", track.attribution);
            Assert.AreEqual(TrackCatalog.ByScene(Scene).id, track.trackId, "catalogue entry matches the scene");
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
                    if (missing < 10) Debug.Log(hit.collider != null ? $"No road at {d:0} m: hit {hit.collider.name}" : $"No road at {d:0} m");
                }
            }
            Assert.AreEqual(0, missing, "points on the racing line without a road surface");
        }

        [Test]
        public void BridgesRiseOverTheLagoon_AndRealBuildingsLineTheRoad()
        {
            var track = Object.FindAnyObjectByType<TrackLayout>();
            float highest = 0f;
            foreach (Vector3 c in track.centre) highest = Mathf.Max(highest, c.y);
            Assert.That(highest, Is.GreaterThan(7f), "Lekki-Ikoyi Link Bridge deck is raised");
            int buildingChunks = 0;
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>()) if (r.name.StartsWith("BLD_")) buildingChunks++;
            Assert.That(buildingChunks, Is.GreaterThan(20), "OpenStreetMap building chunks in the scene");
        }

        [Test]
        public void LagoonWaterHasMovingWaves()
        {
            var water = Object.FindObjectsByType<SommyartGT.Environment.WaterSurface>();
            Assert.That(water.Length, Is.GreaterThan(0), "lagoon water in the scene");
            foreach (var w in water) Assert.IsTrue(w.HasWaves, $"{w.name} has a wave normal map to move");
        }

        [UnityTest]
        public IEnumerator HudShowsTheOpenStreetMapCredit()
        {
            RaceManager race = RaceManager.Current;
            Assert.IsNotNull(race);
            yield return null;
            GameObject credit = GameObject.Find("MapCredit");
            Assert.IsNotNull(credit, "map credit on the race HUD");
            StringAssert.Contains("OpenStreetMap", credit.GetComponent<UnityEngine.UI.Text>().text);
        }

        [UnityTest]
        public IEnumerator HeroCar_DrivesOffTheGridAndStaysOnTheRoad()
        {
            var track = Object.FindAnyObjectByType<TrackLayout>();
            RaceManager race = RaceManager.Current;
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
                float d = track.Project(car.transform.position, ref hint, out float lateral);
                Vector3 local = car.transform.InverseTransformPoint(track.PointAt(d + 20f));
                pedal.State.Steer = Mathf.Clamp(local.x / 10f, -1f, 1f);
                yield return new WaitForFixedUpdate();
            }
            float end = track.Project(car.transform.position, ref hint, out float lat);
            Assert.That(track.Delta(start, end), Is.GreaterThan(40f), "moved forward along the circuit");
            Assert.That(Mathf.Abs(lat), Is.LessThan(track.drivableHalfWidth), "still on the road");
            Assert.That(Vector3.Dot(car.transform.up, Vector3.up), Is.GreaterThan(0.9f));
        }
    }
}
