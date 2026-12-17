using LogistiCore.Facility;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The background music of one screen: loops the bank's tracks (music_calm_01, and music_calm_02 once it is
    /// added to the bank) with a crossfade between them, a little lower on the map than on the Facility, ducked
    /// briefly under the level-up jingle, paused while the app is paused and silent (and paused) at music
    /// volume 0. The tracks stream (their import setting), so only the playing part is in memory.
    /// <para>
    /// Lives on the screen's <see cref="UiSoundPlayer"/> object and goes with its screen; the next screen picks the
    /// track up where it was (<see cref="ResumePoint"/>) and fades in, so a tab switch does not restart the song.
    /// A single track loops seamlessly on one source. Effects quality Low changes track with a short fade on one
    /// stream instead of a crossfade on two. Per frame: a few float operations, no allocation; idle (no music,
    /// or paused) it does nothing.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiMusic : MonoBehaviour
    {
        /// <summary>
        /// Where the music was when the last screen closed or was switched off: track and time. The one piece of
        /// state that passes from screen to screen; a plain value, reset when play mode starts.
        /// </summary>
        internal struct Resume
        {
            public bool Has;
            public int Track;
            public float Time;
        }

        static Resume _resume;

        internal static Resume ResumePoint
        {
            get => _resume;
            set => _resume = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetResume()
        {
            _resume = default;
        }

        readonly AudioSource[] _sources = new AudioSource[2];
        UiSoundBank _bank;
        AudioPreferences _preferences;
        FacilityEffectsSettings _effects;
        int _active;
        int _track;
        float _scene = 1f;
        float _fadeIn = 1f;
        float _fadeInSpeed;
        float _crossElapsed;
        float _crossLength;
        bool _crossing;
        bool _ducking;
        float _duckElapsed;
        float _duckHold;
        float _poll;
        float _music;
        bool _playing;
        bool _appPaused;
        bool _silentPaused;

        public bool Playing => _playing;
        public bool Ducking => _ducking;
        public bool Crossing => _crossing;
        public int Track => _track;
        public float SceneLevel => _scene;

        /// <summary>The playing source's volume (0 when nothing plays).</summary>
        public float Volume => _playing && _sources[_active] != null ? _sources[_active].volume : 0f;

        internal AudioSource ActiveSource => _sources[_active];
        internal AudioSource OtherSource => _sources[1 - _active];
        internal bool SilentPaused => _silentPaused;
        internal bool AppPaused => _appPaused;

        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set => _effects = value;
        }

        internal void UsePreferences(AudioPreferences preferences)
        {
            if (_preferences == preferences)
                return;
            if (_preferences != null)
                _preferences.Changed -= OnPreferences;
            _preferences = preferences;
            if (_preferences != null)
            {
                _preferences.Changed += OnPreferences;
                _music = _preferences.MusicVolume;
            }
        }

        /// <summary>
        /// Starts the bank's music at <paramref name="sceneLevel"/> (<see cref="UiSoundMix.SceneMusic"/>),
        /// resuming the track and time the previous screen left. Calling it again only changes the level.
        /// </summary>
        public void Begin(UiSoundBank bank, float sceneLevel)
        {
            _scene = Mathf.Clamp01(sceneLevel);
            if (_playing)
                return;
            if (bank == null || bank.MusicCount == 0)
                return;

            Build();
            _bank = bank;
            if (_preferences == null)
                UsePreferences(new AudioPreferences());
            _music = _preferences.MusicVolume;

            var resume = _resume;
            _track = resume.Has ? Wrap(resume.Track) : 0;
            var clip = _bank.Music(_track);
            if (clip == null)
                return;

            _active = 0;
            var source = _sources[_active];
            source.clip = clip;
            source.loop = _bank.MusicCount == 1;
            source.volume = 0f;
            source.Play();
            if (resume.Has && resume.Time > 0f && resume.Time < clip.length - 0.1f)
                source.time = resume.Time;
            _playing = true;
            _crossing = false;
            StartFadeIn(UiSoundMix.FadeInSeconds);
            ApplySilence();
            Apply();
            enabled = true;
        }

        /// <summary>Lowers the music for a jingle of <paramref name="seconds"/>, then brings it back.</summary>
        public void Duck(float seconds)
        {
            _ducking = true;
            _duckElapsed = 0f;
            _duckHold = Mathf.Max(0f, seconds);
            Apply();
        }

        /// <summary>Stops the music and remembers where it was for the next screen.</summary>
        public void Stop()
        {
            Remember();
            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null)
                    _sources[i].Stop();
            }

            _playing = false;
            _crossing = false;
            _ducking = false;
        }

        void Update()
        {
            if (!Application.isPlaying)
                return;
            Step(Time.unscaledDeltaTime);
        }

        /// <summary>Advances fades, duck, crossfade and the preference poll (tests drive it directly).</summary>
        internal void Step(float seconds)
        {
            if (!_playing || _appPaused)
                return;
            seconds = Mathf.Clamp(seconds, 0f, 0.25f);

            _poll += seconds;
            if (_poll >= AudioPreferences.PollSeconds && _preferences != null)
            {
                _poll = 0f;
                _music = _preferences.MusicVolume;
                ApplySilence();
            }

            if (_silentPaused)
                return;

            if (_fadeIn < 1f)
                _fadeIn = Mathf.Min(1f, _fadeIn + seconds * _fadeInSpeed);

            if (_ducking)
            {
                _duckElapsed += seconds;
                if (UiSoundMix.DuckDone(_duckElapsed, _duckHold))
                    _ducking = false;
            }

            if (_crossing)
            {
                _crossElapsed += seconds;
                if (_crossElapsed >= _crossLength)
                {
                    _crossing = false;
                    _sources[1 - _active].Stop();
                }
            }
            else if (_bank != null && _bank.MusicCount > 1)
            {
                CheckTrackEnd();
            }

            Apply();
        }

        /// <summary>True when a track at <paramref name="time"/> of <paramref name="length"/> should start crossfading.</summary>
        internal static bool CrossfadeDue(float time, float length, float crossfade)
        {
            if (length <= 0f)
                return false;
            return time >= length - Mathf.Min(crossfade, length * 0.5f);
        }

        void CheckTrackEnd()
        {
            var source = _sources[_active];
            var clip = source.clip;
            if (clip == null)
                return;
            var quality = UiFeel.Read(ref _effects);
            var crossfade = UiSoundMix.Crossfade(quality);
            if (crossfade > 0f)
            {
                if (source.isPlaying && CrossfadeDue(source.time, clip.length, crossfade))
                    NextTrack(crossfade);
            }
            else if (!source.isPlaying)
            {
                // Low: one stream at a time; the next track fades in when this one ends.
                NextTrack(0f);
            }
        }

        /// <summary>Moves to the next track: a crossfade of <paramref name="crossfade"/> seconds, or a fade-in on the same source.</summary>
        internal void NextTrack(float crossfade)
        {
            if (_bank == null || _bank.MusicCount == 0)
                return;
            _track = Wrap(_track + 1);
            var clip = _bank.Music(_track);
            if (clip == null)
                return;

            if (crossfade > 0f)
            {
                _active = 1 - _active;
                _crossing = true;
                _crossElapsed = 0f;
                _crossLength = crossfade;
            }
            else
            {
                StartFadeIn(UiSoundMix.FadeInSeconds);
            }

            var source = _sources[_active];
            source.clip = clip;
            source.loop = false;
            source.volume = 0f;
            source.Play();
            Apply();
        }

        void StartFadeIn(float seconds)
        {
            _fadeIn = 0f;
            _fadeInSpeed = seconds > 0f ? 1f / seconds : 1000f;
        }

        void Apply()
        {
            if (!_playing)
                return;
            var duck = _ducking ? UiSoundMix.Duck(_duckElapsed, _duckHold) : 1f;
            if (_crossing)
            {
                var t = _crossLength > 0f ? Mathf.Clamp01(_crossElapsed / _crossLength) : 1f;
                // Equal-power crossfade so the middle does not dip.
                var rise = Mathf.Sin(t * Mathf.PI * 0.5f);
                var fall = Mathf.Cos(t * Mathf.PI * 0.5f);
                _sources[_active].volume = UiSoundMix.MusicVolume(_music, _scene, duck, rise);
                _sources[1 - _active].volume = UiSoundMix.MusicVolume(_music, _scene, duck, fall * _fadeIn);
                return;
            }

            _sources[_active].volume = UiSoundMix.MusicVolume(_music, _scene, duck, _fadeIn);
        }

        /// <summary>Music volume 0: pause the streams (no decoding); above 0 again: carry on where they were.</summary>
        void ApplySilence()
        {
            var silent = _music <= UiSoundMix.Silent;
            if (silent == _silentPaused)
                return;
            _silentPaused = silent;
            if (_appPaused)
                return;
            for (var i = 0; i < _sources.Length; i++)
            {
                var source = _sources[i];
                if (source == null)
                    continue;
                if (silent)
                {
                    source.volume = 0f;
                    source.Pause();
                }
                else
                {
                    source.UnPause();
                }
            }

            if (!silent)
                Apply();
        }

        void OnPreferences(AudioPreferences preferences)
        {
            _music = preferences.MusicVolume;
            ApplySilence();
            Apply();
        }

        void OnApplicationPause(bool paused)
        {
            SetAppPaused(paused);
        }

        /// <summary>The app went to the background (true) or came back (false).</summary>
        internal void SetAppPaused(bool paused)
        {
            if (_appPaused == paused)
                return;
            _appPaused = paused;
            if (!_playing)
                return;
            for (var i = 0; i < _sources.Length; i++)
            {
                var source = _sources[i];
                if (source == null)
                    continue;
                if (paused)
                    source.Pause();
                else if (!_silentPaused)
                    source.UnPause();
            }
        }

        /// <summary>
        /// The screen closes or is switched off behind another one (the map stays loaded while Company or the
        /// Facility shows): the point is remembered and the streams stop, so the next screen, or this one when it
        /// shows again, picks the song up from there with <see cref="Begin"/>.
        /// </summary>
        void OnDisable()
        {
            if (!_playing)
                return;

            Remember();
            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null)
                    _sources[i].Stop();
            }

            _playing = false;
            _crossing = false;
            _ducking = false;
            _silentPaused = false;
        }

        void OnDestroy()
        {
            if (_preferences != null)
                _preferences.Changed -= OnPreferences;
        }

        void Remember()
        {
            if (!_playing || _bank == null)
                return;
            var source = _sources[_active];
            _resume = new Resume
            {
                Has = true,
                Track = _track,
                Time = source != null && source.clip != null ? source.time : 0f
            };
        }

        int Wrap(int track)
        {
            var count = _bank != null ? _bank.MusicCount : 0;
            if (count <= 0)
                return 0;
            var i = track % count;
            return i < 0 ? i + count : i;
        }

        void Build()
        {
            if (_sources[0] != null)
                return;
            for (var i = 0; i < _sources.Length; i++)
            {
                var source = UiSoundPlayer.NewSource(gameObject, 0);
                source.ignoreListenerPause = false;
                _sources[i] = source;
            }
        }
    }
}
