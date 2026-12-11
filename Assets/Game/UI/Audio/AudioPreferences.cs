using System;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>Where the audio choices are kept. The game uses <see cref="PlayerPrefsAudioStore"/>; tests use a fake.</summary>
    internal interface IAudioPreferencesStore
    {
        bool TryRead(string key, out int value);

        /// <summary>Sets the value; other readers see it at once. Kept on disk by the next <see cref="Save"/>.</summary>
        void Write(string key, int value);
        void Delete(string key);

        /// <summary>Writes the values to disk (once per finished change, never per slider step).</summary>
        void Save();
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
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        public void Save()
        {
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// The Settings audio choices: music volume, sound effects volume (each 0–1, kept as whole percent 0–100, the
    /// Settings sliders' value; the 14 Dec steps 0/25/50/75/100 are the same numbers, so they load unchanged) and
    /// vibration on/off. While a slider is dragged the value is set without saving (<see cref="SetMusicPercent"/>
    /// with save false) and saved once on release. Built like <see cref="LogistiCore.Facility.FacilityEffectsSettings"/>: no static state;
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

        public const int MaxPercent = 100;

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
            Store(SfxKey, ToPercent(volume), SfxPercent, true);
        }

        public void SetMusicVolume(float volume)
        {
            Store(MusicKey, ToPercent(volume), MusicPercent, true);
        }

        /// <summary>
        /// Sound effects volume as a whole percent, clamped to 0–100 (0 is off). With <paramref name="save"/>
        /// false the value applies at once but is written to disk only by <see cref="Save"/> (slider drag).
        /// </summary>
        public void SetSfxPercent(int percent, bool save = true)
        {
            Store(SfxKey, ClampPercent(percent), SfxPercent, save);
        }

        /// <summary>Music volume as a whole percent, clamped to 0–100 (0 is off); see <see cref="SetSfxPercent"/>.</summary>
        public void SetMusicPercent(int percent, bool save = true)
        {
            Store(MusicKey, ClampPercent(percent), MusicPercent, save);
        }

        /// <summary>Writes the current choices to disk (a slider released).</summary>
        public void Save()
        {
            _store.Save();
        }

        public void SetHaptics(bool enabled)
        {
            var before = HapticsEnabled;
            var stored = _store.TryRead(HapticsKey, out _);
            _store.Write(HapticsKey, enabled ? 1 : 0);
            _store.Save();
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

        /// <summary>A whole percent clamped to 0–100.</summary>
        public static int ClampPercent(int percent)
        {
            return percent < 0 ? 0 : percent > MaxPercent ? MaxPercent : percent;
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

        void Store(string key, int percent, int before, bool save)
        {
            var stored = _store.TryRead(key, out _);
            _store.Write(key, percent);
            if (save)
                _store.Save();
            if (!stored || before != percent)
                Changed?.Invoke(this);
        }
    }
}
