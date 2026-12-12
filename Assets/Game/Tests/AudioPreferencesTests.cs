using System.Collections.Generic;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Settings → Sound as stored choices (<see cref="AudioPreferences"/>): defaults, any whole percent 0–100 from
    /// the sliders (clamped; the old 0/25/50/75/100 steps load as the same numbers), saved once on release, the
    /// change notification, a second instance reading the same choice, persistence in PlayerPrefs as display preferences,
    /// and reading without allocating.
    /// </summary>
    public sealed class AudioPreferencesTests
    {
        internal sealed class MemoryStore : IAudioPreferencesStore
        {
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
            public int Writes;
            public int Saves;

            public bool TryRead(string key, out int value)
            {
                return Values.TryGetValue(key, out value);
            }

            public void Write(string key, int value)
            {
                Values[key] = value;
                Writes++;
            }

            public void Delete(string key)
            {
                Values.Remove(key);
            }

            public void Save()
            {
                Saves++;
            }
        }

        [Test]
        public void Defaults_MusicAt75_EffectsAt100_VibrationOn()
        {
            var preferences = new AudioPreferences(new MemoryStore());
            Assert.AreEqual(0.75f, preferences.MusicVolume, 0.0001f);
            Assert.AreEqual(1f, preferences.SfxVolume, 0.0001f);
            Assert.IsTrue(preferences.HapticsEnabled);
            Assert.AreEqual(AudioPreferences.DefaultMusicPercent, preferences.MusicPercent);
            Assert.AreEqual(AudioPreferences.DefaultSfxPercent, preferences.SfxPercent);
        }

        [Test]
        public void Set_StoresWholePercent_Clamped_AndASecondInstanceReadsIt()
        {
            var store = new MemoryStore();
            var preferences = new AudioPreferences(store);
            preferences.SetMusicVolume(0.5f);
            preferences.SfxVolume = 0.254f;
            preferences.HapticsEnabled = false;
            Assert.AreEqual(50, store.Values[AudioPreferences.MusicKey]);
            Assert.AreEqual(25, store.Values[AudioPreferences.SfxKey]);
            Assert.AreEqual(0, store.Values[AudioPreferences.HapticsKey]);

            var other = new AudioPreferences(store);
            Assert.AreEqual(0.5f, other.MusicVolume, 0.0001f);
            Assert.AreEqual(0.25f, other.SfxVolume, 0.0001f);
            Assert.IsFalse(other.HapticsEnabled);

            preferences.SetSfxVolume(7f);
            Assert.AreEqual(100, preferences.SfxPercent);
            preferences.SetSfxVolume(-1f);
            Assert.AreEqual(0, preferences.SfxPercent);
            preferences.SetMusicVolume(float.NaN);
            Assert.AreEqual(0, preferences.MusicPercent);

            preferences.Clear();
            Assert.AreEqual(AudioPreferences.DefaultMusicPercent, other.MusicPercent, "back to the defaults");
            Assert.IsTrue(other.HapticsEnabled);
        }

        [Test]
        public void UnknownStoredValues_CountAsNoChoice()
        {
            var store = new MemoryStore();
            store.Values[AudioPreferences.MusicKey] = 140;
            store.Values[AudioPreferences.SfxKey] = -3;
            store.Values[AudioPreferences.HapticsKey] = 5;
            var preferences = new AudioPreferences(store);
            Assert.AreEqual(AudioPreferences.DefaultMusicPercent, preferences.MusicPercent);
            Assert.AreEqual(AudioPreferences.DefaultSfxPercent, preferences.SfxPercent);
            Assert.AreEqual(AudioPreferences.DefaultHaptics, preferences.HapticsEnabled);
        }

        [Test]
        public void Changed_FiresOncePerRealChange()
        {
            var preferences = new AudioPreferences(new MemoryStore());
            var fired = 0;
            preferences.Changed += p =>
            {
                Assert.AreSame(preferences, p);
                fired++;
            };

            preferences.SetMusicVolume(0.25f);
            Assert.AreEqual(1, fired);
            preferences.SetMusicVolume(0.25f);
            Assert.AreEqual(1, fired, "the same value again is not a change");
            preferences.SetSfxVolume(0f);
            Assert.AreEqual(2, fired);
            preferences.SetHaptics(false);
            Assert.AreEqual(3, fired);
            preferences.SetHaptics(false);
            Assert.AreEqual(3, fired);
        }

        [Test]
        public void SliderPercent_AnyWholeStep_Clamped_ZeroIsOff()
        {
            var store = new MemoryStore();
            var preferences = new AudioPreferences(store);
            preferences.SetMusicPercent(37);
            preferences.SetSfxPercent(63);
            Assert.AreEqual(37, store.Values[AudioPreferences.MusicKey]);
            Assert.AreEqual(63, store.Values[AudioPreferences.SfxKey]);
            Assert.AreEqual(0.37f, preferences.MusicVolume, 0.0001f);
            Assert.AreEqual(0.63f, preferences.SfxVolume, 0.0001f);

            preferences.SetSfxPercent(140);
            Assert.AreEqual(100, preferences.SfxPercent, "clamped high");
            preferences.SetMusicPercent(-8);
            Assert.AreEqual(0, preferences.MusicPercent, "clamped low");
            Assert.AreEqual(0f, preferences.MusicVolume, "0 is off");
            preferences.SetSfxPercent(0);
            Assert.AreEqual(0f, UiSoundMix.Volume(UiSoundCue.Click, preferences.SfxVolume), "0 mutes every effect");

            Assert.AreEqual(0, AudioPreferences.ClampPercent(-1));
            Assert.AreEqual(1, AudioPreferences.ClampPercent(1));
            Assert.AreEqual(99, AudioPreferences.ClampPercent(99));
            Assert.AreEqual(100, AudioPreferences.ClampPercent(int.MaxValue));
        }

        [Test]
        public void OldSteppedValues_LoadAsTheSameNumber()
        {
            var steps = new[] { 0, 25, 50, 75, 100 };
            foreach (var step in steps)
            {
                var store = new MemoryStore();
                store.Values[AudioPreferences.MusicKey] = step;
                store.Values[AudioPreferences.SfxKey] = step;
                var preferences = new AudioPreferences(store);
                Assert.AreEqual(step, preferences.MusicPercent);
                Assert.AreEqual(step, preferences.SfxPercent);
            }
        }

        [Test]
        public void Drag_AppliesAtOnce_ButSavesOnlyOnRelease()
        {
            var store = new MemoryStore();
            var preferences = new AudioPreferences(store);
            var other = new AudioPreferences(store);
            for (var p = 0; p <= 100; p += 7)
                preferences.SetMusicPercent(p, false);
            Assert.AreEqual(98, other.MusicPercent, "another holder sees the drag at once");
            Assert.AreEqual(0, store.Saves, "nothing written to disk while dragging");
            preferences.Save();
            Assert.AreEqual(1, store.Saves, "one save on release");
            preferences.SetSfxPercent(40);
            Assert.AreEqual(2, store.Saves, "a single set saves at once");
        }

        [Test]
        public void Keys_AreDisplayPreferences()
        {
            Assert.AreEqual("logisticore.display.sfx_volume", AudioPreferences.SfxKey);
            Assert.AreEqual("logisticore.display.music_volume", AudioPreferences.MusicKey);
            Assert.AreEqual("logisticore.display.haptics", AudioPreferences.HapticsKey);
        }

        [Test]
        public void PlayerPrefs_KeepTheChoicesForTheNextLaunch()
        {
            var keys = new[] { AudioPreferences.SfxKey, AudioPreferences.MusicKey, AudioPreferences.HapticsKey };
            var had = new bool[keys.Length];
            var saved = new int[keys.Length];
            for (var i = 0; i < keys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(keys[i]);
                saved[i] = PlayerPrefs.GetInt(keys[i], 0);
            }

            try
            {
                var preferences = new AudioPreferences();
                preferences.SetMusicVolume(0.25f);
                preferences.SetSfxVolume(0f);
                preferences.SetHaptics(false);
                Assert.AreEqual(25, PlayerPrefs.GetInt(AudioPreferences.MusicKey));
                Assert.AreEqual(0, PlayerPrefs.GetInt(AudioPreferences.SfxKey));
                Assert.AreEqual(0, PlayerPrefs.GetInt(AudioPreferences.HapticsKey));

                // A new instance (the next screen, the next launch) reads the same choices.
                var next = new AudioPreferences();
                Assert.AreEqual(0.25f, next.MusicVolume, 0.0001f);
                Assert.AreEqual(0f, next.SfxVolume, 0.0001f);
                Assert.IsFalse(next.HapticsEnabled);
            }
            finally
            {
                for (var i = 0; i < keys.Length; i++)
                {
                    if (had[i])
                        PlayerPrefs.SetInt(keys[i], saved[i]);
                    else
                        PlayerPrefs.DeleteKey(keys[i]);
                }

                PlayerPrefs.Save();
            }
        }

        [Test]
        public void Reading_DoesNotAllocate()
        {
            var store = new MemoryStore();
            store.Values[AudioPreferences.MusicKey] = 50;
            var preferences = new AudioPreferences(store);
            Assert.AreEqual(0.5f, preferences.MusicVolume, 0.0001f);
            TestDelegate read = () =>
            {
                for (var i = 0; i < 100; i++)
                {
                    if (preferences.MusicVolume + preferences.SfxVolume < 0f || !preferences.HapticsEnabled)
                        Assert.Fail("changed");
                }
            };
            // Run the measured code once first: its first run JIT-compiles the loop and loads its string literals,
            // one-time runtime work that is not a read. The check is that reading again allocates nothing.
            read();
            Assert.That(read, Is.Not.AllocatingGCMemory());
        }
    }
}
