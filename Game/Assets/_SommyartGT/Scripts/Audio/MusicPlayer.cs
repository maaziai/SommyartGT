using SommyartGT.Core;
using UnityEngine;

namespace SommyartGT.Audio
{
    /// <summary>The music cues the game asks for. <see cref="MusicPlayer.TrackFor"/> maps each to a clip in Resources/Music.</summary>
    public enum MusicCue { MainMenu, Garage, RaceDay, RaceNight, RaceWet, Results, Victory }

    /// <summary>
    /// Plays the music for the current screen with a short crossfade, at the Music volume setting.
    /// The tracks are made in Google Flow Music and dropped into Assets/_SommyartGT/Resources/Music
    /// Tracks that end with a fade-out loop by crossfading back to their start before the fade begins.
    /// A cue without a track is silent.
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

        private const float LoopFadeSeconds = 2f, CueFadeSeconds = 1.5f;
        private float _fadeSeconds = CueFadeSeconds;

        /// <summary>The source that is playing, or fading in, now.</summary>
        public AudioSource Current => _a;

        public static bool HasTrack(MusicCue cue) => Load(cue) != null;

        private static AudioClip Load(MusicCue cue) => Resources.Load<AudioClip>("Music/" + TrackFor(cue));

        /// <summary>The track for a cue. Wet races share the second racing track; results after a loss use the calm garage track.</summary>
        public static string TrackFor(MusicCue cue) => cue switch
        {
            MusicCue.RaceWet => nameof(MusicCue.RaceNight),
            MusicCue.Results => nameof(MusicCue.Garage),
            _ => cue.ToString(),
        };

        /// <summary>Seconds into a track where its own ending starts (measured from the files).</summary>
        public static float LoopPoint(AudioClip clip)
        {
            float end = clip.name switch { "MainMenu" => 181f, "Garage" => 139f, "RaceDay" => 135.5f, "RaceNight" => 148f, _ => float.MaxValue };
            return Mathf.Min(end, clip.length - LoopFadeSeconds);
        }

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
            StartClip(Load(cue), CueFadeSeconds);
        }

        private void StartClip(AudioClip clip, float fadeSeconds)
        {
            // Swap sources: b fades out, a fades in with the new clip (or silence).
            (_a, _b) = (_b, _a);
            _a.clip = clip;
            _a.loop = _cue != MusicCue.Victory;   // the sting must not start over while it fades out
            _a.volume = 0f;
            if (clip != null) _a.Play(); else _a.Stop();
            _fade = 0f;
            _fadeSeconds = fadeSeconds;
        }

        public void Stop() => Play((MusicCue)(-1));

        private void Update()
        {
            if (_a.clip != null && _cue != MusicCue.Victory && _a.time >= LoopPoint(_a.clip)) StartClip(_a.clip, LoopFadeSeconds);
            else if (_cue == MusicCue.Victory && _a.clip != null
                     && (_a.time >= _a.clip.length - 1f || (!_a.isPlaying && !AudioListener.pause))) Play(MusicCue.Results);   // the sting plays once
            _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime / _fadeSeconds);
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
