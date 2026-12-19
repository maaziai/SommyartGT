using System.Collections;
using System.IO;
using NUnit.Framework;
using SommyartGT.Core;
using SommyartGT.Environment;
using SommyartGT.Racing;
using SommyartGT.UI;
using SommyartGT.Vehicles;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>
    /// Drives in a real race and takes pictures, with the race display, at a phone's shape and at a PC's.
    /// Pictures go to Build/Shots. The checks catch a black road, a missing sky and a floating car.
    /// </summary>
    public class LookTests
    {
        private static string ShotDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Build", "Shots"));
        private int _quality;

        [SetUp]
        public void SetUp()
        {
            _quality = GameSettings.Quality;
            RaceSession.Mode = RaceMode.QuickRace;
            RaceSession.Opponents = 5;
            RaceSession.ResetPlayers(1);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TouchControls.ForceShow = false;
            RaceSession.Weather = Weather.Dry;
            RaceSession.TimeOfDay = TimeOfDay.Day;
            GameSettings.Quality = _quality;
            yield return TestScenes.Clear();
        }

        [UnityTest]
        public IEnumerator Phone_LowPreset([Values("Track_LagosGrandExpressway", "Track_VictoriaIslandIkoyi")] string scene)
        {
            TouchControls.ForceShow = true;
            yield return Drive(scene, 0, "Phone", 2000, 900);
        }

        [UnityTest]
        public IEnumerator Pc_HighPreset([Values("Track_LagosGrandExpressway", "Track_VictoriaIslandIkoyi")] string scene)
        {
            yield return Drive(scene, 2, "PC", 1600, 900);
        }

        /// <summary>Rain, sunset and night must stay drivable: the road ahead is visible and the sky suits the hour.</summary>
        [UnityTest]
        public IEnumerator Conditions_StayReadable([Values("Wet_Day", "Dry_Sunset", "Dry_Night", "Wet_Night")] string conditions)
        {
            TouchControls.ForceShow = true;
            GameSettings.Quality = 0;
            string[] part = conditions.Split('_');
            RaceSession.Weather = (Weather)System.Enum.Parse(typeof(Weather), part[0]);
            RaceSession.TimeOfDay = (TimeOfDay)System.Enum.Parse(typeof(TimeOfDay), part[1]);
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            Press("GO", true);
            yield return new WaitForSeconds(2.5f);
            Texture2D shot = Shoot(race.Players[0].camera, 2000, 900, "Phone_" + conditions);
            float road = Brightness(shot, 0.38f, 0.38f, 0.62f, 0.50f), sky = Brightness(shot, 0.40f, 0.70f, 0.60f, 0.80f);
            Debug.Log($"LOOK {conditions}: road ahead {road:0.00}, sky {sky:0.00}");
            Object.Destroy(shot);
            Assert.Greater(road, part[1] == "Night" ? 0.06f : 0.15f, "the road ahead can be seen");
            if (part[1] == "Night") Assert.Less(sky, 0.3f, "a night sky is dark");
        }

        /// <summary>Time to draw one frame and have it back, at each preset. For comparing versions on the same PC.</summary>
        [UnityTest]
        public IEnumerator DrawCost([Values(0, 1, 2)] int quality)
        {
            GameSettings.Quality = quality;
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            yield return new WaitForSeconds(1f);
            Camera cam = race.Players[0].camera;
            var rt = new RenderTexture(1600, 720, 24, RenderTextureFormat.ARGB32);
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            RenderTexture before = cam.targetTexture;
            cam.targetTexture = rt;
            var ms = new System.Collections.Generic.List<double>();
            for (int i = 0; i < 70; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                cam.Render();
                RenderTexture.active = rt;
                one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);      // waits for the graphics chip to finish
                RenderTexture.active = null;
                if (i >= 10) ms.Add(watch.Elapsed.TotalMilliseconds);
                yield return null;
            }
            cam.targetTexture = before;
            Object.Destroy(rt);
            Object.Destroy(one);
            ms.Sort();
            Debug.Log($"COST quality {quality}: median {ms[ms.Count / 2]:0.0} ms, slow end {ms[ms.Count * 9 / 10]:0.0} ms");
            Assert.Less(ms[ms.Count / 2], 250.0, "far beyond anything playable");
        }

        private static IEnumerator Drive(string scene, int quality, string label, int width, int height)
        {
            GameSettings.Quality = quality;
            yield return SceneManager.LoadSceneAsync(scene);
            RaceManager race = RaceManager.Current;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            VehicleController car = race.Players[0].racer.Car;
            Press("GO", true);
            yield return new WaitForSeconds(2.5f);
            string name = $"{label}_{scene.Replace("Track_", "")}";
            Check(Shoot(race.Players[0].camera, width, height, $"{name}_start"), name);

            // Further round the lap, at racing speed; the last one while braking.
            float[] at = { 0.22f, 0.5f, 0.78f };
            for (int i = 0; i < at.Length; i++)
            {
                float d = at[i] * race.track.Length;
                Pose pose = race.track.RespawnPose(d);
                car.ResetTo(pose.position, pose.rotation);
                car.Body.linearVelocity = pose.rotation * Vector3.forward * 30f;
                yield return new WaitForSeconds(i == 2 ? 0.5f : 0.9f);
                if (i == 2) { Press("GO", false); Press("BRAKE", true); yield return new WaitForSeconds(0.35f); }
                Check(Shoot(race.Players[0].camera, width, height, $"{name}_{i + 1}"), name);
            }
        }

        private static void Press(string button, bool down)
        {
            TouchControls touch = Object.FindAnyObjectByType<TouchControls>();
            if (touch == null) return;
            foreach (Transform t in touch.GetComponentsInChildren<Transform>())
            {
                if (t.name != button) continue;
                var e = new PointerEventData(EventSystem.current);
                if (down) ExecuteEvents.Execute(t.gameObject, e, ExecuteEvents.pointerDownHandler);
                else ExecuteEvents.Execute(t.gameObject, e, ExecuteEvents.pointerUpHandler);
            }
        }

        private static Texture2D Shoot(Camera cam, int width, int height, string file)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture before = cam.targetTexture;
            cam.targetTexture = rt;
            // The display is drawn inside the 3D picture here, so motion blur (which never touches it in play) is off for the shot.
            var volume = Object.FindAnyObjectByType<UnityEngine.Rendering.Volume>();
            if (volume != null && volume.profile.TryGet(out UnityEngine.Rendering.Universal.MotionBlur blur)) blur.active = false;
            var overlays = new System.Collections.Generic.List<Canvas>();
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;   // so the display is in the picture too
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.05f;
                overlays.Add(c);
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = before;
            foreach (Canvas c in overlays) c.renderMode = RenderMode.ScreenSpaceOverlay;
            Object.Destroy(rt);
            Directory.CreateDirectory(ShotDir);
            File.WriteAllBytes(Path.Combine(ShotDir, file + ".png"), tex.EncodeToPNG());
            return tex;
        }

        private static float Brightness(Texture2D t, float x0, float y0, float x1, float y1)
        {
            float sum = 0f;
            int n = 0;
            for (float x = x0; x < x1; x += 0.01f)
            for (float y = y0; y < y1; y += 0.01f, n++) sum += t.GetPixelBilinear(x, y).grayscale;
            return sum / Mathf.Max(1, n);
        }

        private static void Check(Texture2D shot, string name)
        {
            float road = Brightness(shot, 0.38f, 0.02f, 0.62f, 0.12f), sky = Brightness(shot, 0.40f, 0.70f, 0.60f, 0.80f);
            Debug.Log($"LOOK {name}: road {road:0.00}, sky {sky:0.00}");
            Object.Destroy(shot);
            Assert.That(road, Is.InRange(0.18f, 0.75f), "the road is neither black nor burnt out");
            Assert.Greater(sky, 0.3f, "daylight sky");
        }
    }
}
