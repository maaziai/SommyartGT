using SommyartGT.Environment;
using SommyartGT.Racing;
using UnityEngine;
using UnityEngine.UI;

namespace SommyartGT.Audio
{
    /// <summary>
    /// Adds sound to a race: car audio for every car, countdown beeps, race music for the
    /// weather and time of day, and results music at the end.
    /// </summary>
    public class RaceAudio : MonoBehaviour
    {
        private RaceManager _race;

        private void Start()
        {
            _race = RaceManager.Current != null ? RaceManager.Current : FindAnyObjectByType<RaceManager>();
            if (_race == null) return;
            foreach (RacerProgress r in _race.Racers)
            {
                var audio = r.gameObject.AddComponent<CarAudio>();
                audio.engineVolume = r.playerIndex >= 0 ? 0.85f : 0.55f;
            }
            _race.CountdownTick += n => UISound.Play(n > 0 ? SynthBank.Beep : SynthBank.BeepGo, 0.8f);
            _race.RaceEnded += result =>
            {
                bool won = result.entries.Count > 1 && result.entries[0].playerIndex >= 0;
                MusicPlayer.Instance.Play(won ? MusicCue.Victory : MusicCue.Results);
            };
            MusicPlayer.Instance.Play(RaceSession.Weather == Weather.Wet ? MusicCue.RaceWet
                : RaceSession.TimeOfDay == TimeOfDay.Night ? MusicCue.RaceNight : MusicCue.RaceDay);
            AudioListener.pause = false;
            _race.PauseChanged += p => AudioListener.pause = p;
        }

        private void OnDestroy() => AudioListener.pause = false;
    }

    /// <summary>Menu music and a click on every button press in the frontend.</summary>
    public class MenuAudio : MonoBehaviour
    {
        private void Start()
        {
            MusicPlayer.Instance.Play(MusicCue.MainMenu);
            Invoke(nameof(HookButtons), 0.1f);
        }

        private void HookButtons()
        {
            foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                b.onClick.AddListener(UISound.Click);
            }
        }
    }
}
