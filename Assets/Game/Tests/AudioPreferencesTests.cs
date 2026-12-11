using System.Collections.Generic;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Settings → Sound as stored choices (<see cref="AudioPreferences"/>): defaults, the 0–100 % steps, the change
    /// notification, a second instance reading the same choice, persistence in PlayerPrefs as display preferences,
    /// and reading without allocating.
    /// </summary>
    public sealed class AudioPreferencesTests
    {
        internal sealed class MemoryStore : IAudioPreferencesStore
        {
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
            public int Writes;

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
        public void NextStep_Cycles0To100InQuarters()
        {
            Assert.AreEqual(25, AudioPreferences.NextStep(0));
            Assert.AreEqual(50, AudioPreferences.NextStep(25));
            Assert.AreEqual(75, AudioPreferences.NextStep(50));
            Assert.AreEqual(100, AudioPreferences.NextStep(75));
            Assert.AreEqual(0, AudioPreferences.NextStep(100));
            Assert.AreEqual(50, AudioPreferences.NextStep(30), "between steps: the next step above");
            Assert.AreEqual(0, AudioPreferences.NextStep(-5));
            Assert.AreEqual(0, AudioPreferences.NextStep(130));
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
            Assert.That(() =>
            {
                for (var i = 0; i < 100; i++)
                {
                    if (preferences.MusicVolume + preferences.SfxVolume < 0f || !preferences.HapticsEnabled)
                        Assert.Fail("changed");
                }
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
