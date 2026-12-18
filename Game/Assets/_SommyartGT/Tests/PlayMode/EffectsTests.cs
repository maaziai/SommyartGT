using System.Collections;
using NUnit.Framework;
using SommyartGT.Core;
using SommyartGT.Racing;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>Skid marks when the tyres slide; sparks and camera shake when the car hits a wall.</summary>
    public class EffectsTests
    {
        private bool _shake;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _shake = GameSettings.CameraShake;
            GameSettings.CameraShake = true;
            RaceSession.Mode = RaceMode.Practice;
            RaceSession.Opponents = 0;
            RaceSession.ResetPlayers(1);
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            yield return null;
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameSettings.CameraShake = _shake;
            yield return TestScenes.Clear();
        }

        private static (VehicleController car, CarEffects fx) Player()
        {
            VehicleController car = RaceManager.Current.Players[0].racer.Car;
            var fx = car.GetComponent<CarEffects>();
            Assert.IsNotNull(fx, "player car has effects");
            return (car, fx);
        }

        [UnityTest]
        public IEnumerator SlidingSideways_LaysSkidMarks()
        {
            var (car, fx) = Player();
            foreach (RacerProgress r in RaceManager.Current.Racers)
                Assert.IsNotNull(r.GetComponent<CarEffects>(), $"{r.racerName} has effects");
            yield return new WaitForFixedUpdate();
            car.Body.linearVelocity = car.transform.right * 14f + car.transform.forward * 6f;   // a big slide
            float end = Time.time + 1.5f;
            while (Time.time < end && fx.SkidSegments == 0) yield return null;
            Debug.Log($"Skid segments after slide: {fx.SkidSegments}");
            Assert.Greater(fx.SkidSegments, 0, "skid marks laid");
        }

        [UnityTest]
        public IEnumerator HittingAWall_MakesSparksAndShakesTheCamera()
        {
            var (car, fx) = Player();
            yield return new WaitForFixedUpdate();
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(car.transform.position + car.transform.forward * 7f + Vector3.up * 0.8f, car.transform.rotation);
            wall.transform.localScale = new Vector3(8f, 2f, 1f);
            car.Body.linearVelocity = car.transform.forward * 22f;
            float end = Time.time + 2f;
            while (Time.time < end && fx.SparkBursts == 0) yield return null;
            float shake = fx.Shake;
            Debug.Log($"Sparks bursts {fx.SparkBursts}, camera shake {shake:0.00}");
            Assert.Greater(fx.SparkBursts, 0, "sparks on impact");
            Assert.Greater(shake, 0.05f, "camera shakes for the player's own crash");
            yield return new WaitForSeconds(1.5f);
            Assert.Less(fx.Shake, 0.01f, "shake dies away");
        }

        [UnityTest]
        public IEnumerator SplitScreen_OnlyTheCrashingPlayersViewShakes()
        {
            RaceSession.Mode = RaceMode.Multiplayer;
            RaceSession.ResetPlayers(2);
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            yield return null;
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            Assert.AreEqual(2, race.Players.Count);
            VehicleController car = race.Players[1].racer.Car;
            var first = race.Players[0].racer.GetComponent<CarEffects>();
            var second = car.GetComponent<CarEffects>();

            // Player 2 alone, high above the grid, into a wall.
            yield return new WaitForFixedUpdate();
            Vector3 up = car.transform.position + Vector3.up * 60f;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(up + car.transform.forward * 7f, car.transform.rotation);
            wall.transform.localScale = new Vector3(12f, 12f, 1f);
            car.Body.position = up;
            car.Body.linearVelocity = car.transform.forward * 22f;
            float end = Time.time + 2f, firstShake = 0f;
            while (Time.time < end && second.Shake < 0.05f)
            {
                firstShake = Mathf.Max(firstShake, first.Shake);
                yield return null;
            }
            Assert.Greater(second.Shake, 0.05f, "player 2 feels the crash");
            Assert.Less(Mathf.Max(firstShake, first.Shake), 0.01f, "player 1 does not");
        }
    }
}
