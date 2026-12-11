using System;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>Where the audio choices are kept. The game uses <see cref="PlayerPrefsAudioStore"/>; tests use a fake.</summary>
    internal interface IAudioPreferencesStore
    {
        bool TryRead(string key, out int value);
        void Write(string key, int value);
        void Delete(string key);
    }

    /// <summary>The audio choices as local display preferences on this device (not game state, never sent to the backend).</summary>
    internal sealed class PlayerPrefsAudioStore : IAudioPreferencesStore
    {
        public bool TryRead(string key, out int value)
        {
            if (!PlayerPrefs.HasKey(key))
            {
                value = 0;
                return false;
            }

            value = PlayerPrefs.GetInt(key, 0);
            return true;
        }

        public void Write(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// The Settings audio choices: music volume, sound effects volume (each 0–1, kept as whole percent) and
    /// vibration on/off. Built like <see cref="LogistiCore.Facility.FacilityEffectsSettings"/>: no static state;
    /// each holder (the screen's <see cref="UiSoundPlayer"/>, Settings through that player, the Facility's
    /// scene audio at integration) has an instance over the same preference. <see cref="Changed"/> fires when
    /// this instance writes; other instances see the change on their next read (holders poll every
    /// <see cref="PollSeconds"/>). Reading does not allocate.
    /// </summary>
    public sealed class AudioPreferences
    {
        public const string SfxKey = "logisticore.display.sfx_volume";
        public const string MusicKey = "logisticore.display.music_volume";
        public const string HapticsKey = "logisticore.display.haptics";

        /// <summary>How often a holder re-reads the stored choices written by another instance.</summary>
        public const float PollSeconds = 0.5f;

        public const int DefaultSfxPercent = 100;
        public const int DefaultMusicPercent = 75;
        public const bool DefaultHaptics = true;

        /// <summary>The Settings steps: 0, 25, 50, 75 and 100 percent.</summary>
        public const int StepPercent = 25;

        readonly IAudioPreferencesStore _store;

        public AudioPreferences()
            : this(null)
        {
        }

        internal AudioPreferences(IAudioPreferencesStore store)
        {
            _store = store ?? new PlayerPrefsAudioStore();
        }

        /// <summary>Raised after this instance stores a new value (only when it changed).</summary>
        public event Action<AudioPreferences> Changed;

        public int SfxPercent => Read(SfxKey, DefaultSfxPercent);
        public int MusicPercent => Read(MusicKey, DefaultMusicPercent);

        /// <summary>Sound effects volume, 0–1 (stored as a whole percent).</summary>
        public float SfxVolume
        {
            get => SfxPercent / 100f;
            set => SetSfxVolume(value);
        }

        /// <summary>Music volume, 0–1 (stored as a whole percent).</summary>
        public float MusicVolume
        {
            get => MusicPercent / 100f;
            set => SetMusicVolume(value);
        }

        /// <summary>Vibration on reward collect, level-up and claims.</summary>
        public bool HapticsEnabled
        {
            get
            {
                if (_store.TryRead(HapticsKey, out var value) && (value == 0 || value == 1))
                    return value == 1;
                return DefaultHaptics;
            }
            set => SetHaptics(value);
        }

        public void SetSfxVolume(float volume)
        {
            Store(SfxKey, ToPercent(volume), SfxPercent);
        }

        public void SetMusicVolume(float volume)
        {
            Store(MusicKey, ToPercent(volume), MusicPercent);
        }

        public void SetHaptics(bool enabled)
        {
            var before = HapticsEnabled;
            var stored = _store.TryRead(HapticsKey, out _);
            _store.Write(HapticsKey, enabled ? 1 : 0);
            if (!stored || before != enabled)
                Changed?.Invoke(this);
        }

        /// <summary>Forgets every choice so the defaults apply again.</summary>
        internal void Clear()
        {
            _store.Delete(SfxKey);
            _store.Delete(MusicKey);
            _store.Delete(HapticsKey);
            Changed?.Invoke(this);
        }

        /// <summary>
        /// The next Settings step after <paramref name="percent"/>: 0 → 25 → 50 → 75 → 100 → 0. A value between
        /// steps moves to the next step above it.
        /// </summary>
        public static int NextStep(int percent)
        {
            if (percent >= 100)
                return 0;
            if (percent < 0)
                return 0;
            return Mathf.Min(100, (percent / StepPercent + 1) * StepPercent);
        }

        /// <summary>0–1 to a whole percent, clamped; NaN counts as 0.</summary>
        public static int ToPercent(float volume)
        {
            if (float.IsNaN(volume))
                return 0;
            return Mathf.Clamp(Mathf.RoundToInt(volume * 100f), 0, 100);
        }

        int Read(string key, int fallback)
        {
            if (_store.TryRead(key, out var value) && value >= 0 && value <= 100)
                return value;
            return fallback;
        }

        void Store(string key, int percent, int before)
        {
            var stored = _store.TryRead(key, out _);
            _store.Write(key, percent);
            if (!stored || before != percent)
                Changed?.Invoke(this);
        }
    }
}
