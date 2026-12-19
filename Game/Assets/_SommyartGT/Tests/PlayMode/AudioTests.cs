using System.Collections;
using NUnit.Framework;
using SommyartGT.Audio;
using SommyartGT.Racing;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>Checks the sounds made in code and that races and cars use them.</summary>
    public class AudioTests
    {
        private static float Peak(AudioClip clip)
        {
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            float peak = 0f;
            foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            return peak;
        }

        [Test]
        public void SynthesisedClips_AreAudibleAndNotClipping()
        {
            AudioClip[] clips = { SynthBank.EngineLow, SynthBank.EngineHigh, SynthBank.Skid, SynthBank.Wind,
                SynthBank.Impact, SynthBank.Scrape, SynthBank.Beep, SynthBank.BeepGo, SynthBank.Click };
            foreach (AudioClip c in clips)
            {
                Assert.IsNotNull(c);
                Assert.Greater(c.length, 0.04f, c.name);
                float peak = Peak(c);
                Assert.That(peak, Is.InRange(0.05f, 1.0f), $"{c.name} peak {peak}");
            }
        }

        [Test]
        public void MusicPlayer_StaysSilentWhenATrackIsMissing()
        {
            // A cue without a track must stay silent, never throw.
            foreach (MusicCue cue in System.Enum.GetValues(typeof(MusicCue)))
            {
                if (MusicPlayer.HasTrack(cue)) continue;
                Assert.DoesNotThrow(() => MusicPlayer.Instance.Play(cue));
                var source = MusicPlayer.Instance.GetComponent<AudioSource>();
                Assert.IsTrue(source == null || !source.isPlaying || source.clip == null, $"{cue}: nothing plays");
            }
            Object.Destroy(MusicPlayer.Instance.gameObject);
        }

        [UnityTest]
        public IEnumerator EveryCue_HasMusic_AndItLoopsBeforeItsFadeOut()
        {
            foreach (MusicCue cue in System.Enum.GetValues(typeof(MusicCue)))
                Assert.IsTrue(MusicPlayer.HasTrack(cue), $"{cue} has a track");

            MusicPlayer player = MusicPlayer.Instance;
            foreach (MusicCue cue in new[] { MusicCue.MainMenu, MusicCue.Garage, MusicCue.RaceDay, MusicCue.RaceNight })
            {
                player.Play(cue);
                yield return new WaitForSecondsRealtime(0.3f);
                AudioSource first = player.Current;
                Assert.AreEqual(MusicPlayer.TrackFor(cue), first.clip.name);
                Assert.IsTrue(first.isPlaying, $"{cue} plays");
                float loop = MusicPlayer.LoopPoint(first.clip);
                Assert.That(loop, Is.InRange(60f, first.clip.length - 2f), $"{cue} loop point");
                first.time = loop + 0.1f;
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.AreNotSame(first, player.Current, $"{cue} crossfades into a new pass");
                Assert.AreEqual(first.clip, player.Current.clip);
                Assert.Less(player.Current.time, 5f, $"{cue} starts again from the top");
            }

            player.Play(MusicCue.Victory);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual("Victory", player.Current.clip.name);
            AudioSource sting = player.Current;
            Assert.IsFalse(sting.loop, "the sting does not loop");
            sting.time = sting.clip.length - 0.9f;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual("Garage", player.Current.clip.name, "the victory sting plays once, then calm results music");
            Assert.IsTrue(player.Current.loop, "results music loops");
            float end = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < end)
            {
                Assert.IsFalse(sting.isPlaying && sting.time < 5f, "the sting never starts over while fading out");
                yield return null;
            }
            player.Play(MusicCue.MainMenu);
            Assert.IsTrue(player.Current.loop, "a reused source loops again");
            Object.Destroy(player.gameObject);
        }

        [UnityTest]
        public IEnumerator Race_GivesEveryCarAnEngineThatRevs()
        {
            RaceSession.Mode = RaceMode.QuickRace;
            RaceSession.Laps = 1;
            RaceSession.Opponents = 2;
            RaceSession.ResetPlayers(1);
            yield return SceneManager.LoadSceneAsync("Track_LagosGrandExpressway");
            yield return null;
            RaceManager race = RaceManager.Current;
            foreach (RacerProgress r in race.Racers)
                Assert.IsNotNull(r.GetComponent<CarAudio>(), $"{r.racerName} has car audio");

            RacerProgress ai = race.Racers.Find(r => r.playerIndex < 0);
            yield return null;   // car audio builds its sources in Start
            AudioSource engine = FindSource(ai.gameObject, "Audio_EngineHigh");
            Assert.IsNotNull(engine, "engine loop source");
            yield return new WaitForSeconds(1f);
            float idlePitch = engine.pitch;
            yield return new WaitUntil(() => race.Phase == RacePhase.Racing);
            yield return new WaitForSeconds(4f);
            Debug.Log($"Engine pitch idle {idlePitch:0.00}, racing {engine.pitch:0.00} at {ai.Car.EngineRpm:0} rpm");
            Assert.Greater(engine.pitch, idlePitch + 0.2f, "engine pitch rises as the AI drives away");
            Assert.IsTrue(engine.isPlaying);
            yield return TestScenes.Clear();
        }

        private static AudioSource FindSource(GameObject root, string name)
        {
            foreach (AudioSource s in root.GetComponentsInChildren<AudioSource>(true))
                if (s.gameObject.name == name || (s.clip != null && s.clip.name == name)) return s;
            return null;
        }
    }
}
