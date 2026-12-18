using SommyartGT.Core;
using UnityEngine;

namespace SommyartGT.Audio
{
    /// <summary>The music cues the game asks for. Each is a clip in Resources/Music named after the cue.</summary>
    public enum MusicCue { MainMenu, Garage, RaceDay, RaceNight, RaceWet, Results, Victory }

    /// <summary>
    /// Plays the music for the current screen with a short crossfade, at the Music volume setting.
    /// The tracks are made in Google Flow Music and dropped into Assets/_SommyartGT/Resources/Music
    /// with the cue names above. Until a track exists for a cue, that cue is silent: the game never
    /// substitutes other music.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        private static MusicPlayer _instance;
        private AudioSource _a, _b;
        private MusicCue? _cue;
        private float _fade = 1f;

        public static MusicPlayer Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("MusicPlayer");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<MusicPlayer>();
                }
                return _instance;
            }
        }

        public static bool HasTrack(MusicCue cue) => Resources.Load<AudioClip>("Music/" + cue) != null;

        private void Awake()
        {
            _a = Make();
            _b = Make();
        }

        private AudioSource Make()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            // Music pauses with the race (RaceAudio pauses the listener); only UI clicks ignore that.
            s.ignoreListenerPause = false;
            return s;
        }

        public void Play(MusicCue cue)
        {
            if (_cue == cue) return;
            _cue = cue;
            AudioClip clip = Resources.Load<AudioClip>("Music/" + cue);
            // Swap sources: b fades out, a fades in with the new clip (or silence).
            (_a, _b) = (_b, _a);
            _a.clip = clip;
            _a.volume = 0f;
            if (clip != null) _a.Play(); else _a.Stop();
            _fade = 0f;
        }

        public void Stop() => Play((MusicCue)(-1));

        private void Update()
        {
            _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime / 1.5f);
            float v = GameSettings.MusicVolume * 0.8f;
            _a.volume = _a.clip != null ? v * _fade : 0f;
            _b.volume = _b.clip != null ? v * (1f - _fade) : 0f;
            if (_fade >= 1f && _b.isPlaying) _b.Stop();
        }
    }

    /// <summary>Menu click sounds and countdown beeps, played flat (not in 3D).</summary>
    public static class UISound
    {
        private static AudioSource _source;

        private static AudioSource Source
        {
            get
            {
                if (_source == null)
                {
                    var go = new GameObject("UISound");
                    Object.DontDestroyOnLoad(go);
                    _source = go.AddComponent<AudioSource>();
                    _source.spatialBlend = 0f;
                    _source.ignoreListenerPause = true;
                }
                return _source;
            }
        }

        public static void Play(AudioClip clip, float volume = 1f) => Source.PlayOneShot(clip, volume * GameSettings.EffectsVolume);
        public static void Click() => Play(SynthBank.Click, 0.6f);
    }
}
