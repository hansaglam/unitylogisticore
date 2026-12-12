using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The "Effects quality" setting: what each level turns on, the default chosen from the device, and the stored
    /// choice (a local display preference, tested here with an in-memory store instead of PlayerPrefs).
    /// </summary>
    public sealed class FacilityEffectsSettingsTests
    {
        sealed class MemoryPreferences : IFacilityEffectsPreferences
        {
            public bool Has;
            public int Value;
            public int Writes;

            public bool TryRead(out int value)
            {
                value = Value;
                return Has;
            }

            public void Write(int value)
            {
                Has = true;
                Value = value;
                Writes++;
            }

            public void Clear()
            {
                Has = false;
                Value = 0;
            }
        }

        static readonly FacilityDeviceCapability OldPhone = new FacilityDeviceCapability(1900, 4, 50);
        static readonly FacilityDeviceCapability MidPhone = new FacilityDeviceCapability(3750, 6, 50);
        static readonly FacilityDeviceCapability NewPhone = new FacilityDeviceCapability(7800, 6, 50);

        [Test]
        public void Levels_LowSwitchesEverythingOff_MediumHalves_HighIsFull()
        {
            Assert.AreEqual(0f, FacilityEffectsLevels.ParticleScale(FacilityEffectsQuality.Low));
            Assert.IsFalse(FacilityEffectsLevels.Particles(FacilityEffectsQuality.Low));
            Assert.AreEqual(LightShadows.None, FacilityEffectsLevels.Shadows(FacilityEffectsQuality.Low));
            Assert.IsFalse(FacilityEffectsLevels.PostProcessing(FacilityEffectsQuality.Low));

            Assert.AreEqual(0.5f, FacilityEffectsLevels.ParticleScale(FacilityEffectsQuality.Medium));
            Assert.IsTrue(FacilityEffectsLevels.Particles(FacilityEffectsQuality.Medium));
            Assert.AreEqual(LightShadows.Hard, FacilityEffectsLevels.Shadows(FacilityEffectsQuality.Medium));
            Assert.IsTrue(FacilityEffectsLevels.PostProcessing(FacilityEffectsQuality.Medium));

            Assert.AreEqual(1f, FacilityEffectsLevels.ParticleScale(FacilityEffectsQuality.High));
            Assert.AreEqual(LightShadows.Soft, FacilityEffectsLevels.Shadows(FacilityEffectsQuality.High));
            Assert.IsTrue(FacilityEffectsLevels.PostProcessing(FacilityEffectsQuality.High));
        }

        [Test]
        public void Next_CyclesLowMediumHigh()
        {
            Assert.AreEqual(FacilityEffectsQuality.Medium, FacilityEffectsLevels.Next(FacilityEffectsQuality.Low));
            Assert.AreEqual(FacilityEffectsQuality.High, FacilityEffectsLevels.Next(FacilityEffectsQuality.Medium));
            Assert.AreEqual(FacilityEffectsQuality.Low, FacilityEffectsLevels.Next(FacilityEffectsQuality.High));
            Assert.IsTrue(FacilityEffectsLevels.IsDefined(0));
            Assert.IsTrue(FacilityEffectsLevels.IsDefined(2));
            Assert.IsFalse(FacilityEffectsLevels.IsDefined(-1));
            Assert.IsFalse(FacilityEffectsLevels.IsDefined(3));
        }

        [Test]
        public void DefaultFor_PicksLowOnOldDevices_HighOnStrongOnes_MediumOtherwise()
        {
            Assert.AreEqual(FacilityEffectsQuality.Low, FacilityEffectsLevels.DefaultFor(OldPhone), "2 GB phone");
            Assert.AreEqual(FacilityEffectsQuality.Low, FacilityEffectsLevels.DefaultFor(new FacilityDeviceCapability(8000, 8, 30)), "GPU below ES 3.0");
            Assert.AreEqual(FacilityEffectsQuality.Medium, FacilityEffectsLevels.DefaultFor(MidPhone), "4 GB phone");
            Assert.AreEqual(FacilityEffectsQuality.Medium, FacilityEffectsLevels.DefaultFor(new FacilityDeviceCapability(8000, 4, 50)), "few cores");
            Assert.AreEqual(FacilityEffectsQuality.High, FacilityEffectsLevels.DefaultFor(NewPhone), "8 GB phone");
            Assert.AreEqual(FacilityEffectsQuality.Medium, FacilityEffectsLevels.DefaultFor(new FacilityDeviceCapability(0, 0, 0)), "unknown device");
        }

        [Test]
        public void Settings_UseTheDeviceDefaultUntilThePlayerChooses()
        {
            var store = new MemoryPreferences();
            var settings = new FacilityEffectsSettings(store, OldPhone);
            Assert.IsFalse(settings.HasChoice);
            Assert.AreEqual(FacilityEffectsQuality.Low, settings.Default);
            Assert.AreEqual(FacilityEffectsQuality.Low, settings.Current);

            settings.Set(FacilityEffectsQuality.High);
            Assert.IsTrue(settings.HasChoice);
            Assert.AreEqual(FacilityEffectsQuality.High, settings.Current);
            Assert.AreEqual((int)FacilityEffectsQuality.High, store.Value, "stored as the number");

            // A second instance (Settings and the Facility each hold their own) reads the same choice.
            var other = new FacilityEffectsSettings(store, NewPhone);
            Assert.AreEqual(FacilityEffectsQuality.High, other.Current);

            settings.Clear();
            Assert.IsFalse(settings.HasChoice);
            Assert.AreEqual(FacilityEffectsQuality.Low, settings.Current, "back to the device default");
        }

        [Test]
        public void Settings_IgnoreAnUnknownStoredNumberAndUndefinedLevels()
        {
            var store = new MemoryPreferences { Has = true, Value = 7 };
            var settings = new FacilityEffectsSettings(store, MidPhone);
            Assert.IsFalse(settings.HasChoice);
            Assert.AreEqual(FacilityEffectsQuality.Medium, settings.Current);

            settings.Set((FacilityEffectsQuality)9);
            Assert.AreEqual(0, store.Writes, "an undefined level is not stored");
            Assert.AreEqual(7, store.Value);
        }

        [Test]
        public void Settings_ReadWithoutAllocating()
        {
            var settings = new FacilityEffectsSettings(new MemoryPreferences { Has = true, Value = 1 }, MidPhone);
            Assert.AreEqual(FacilityEffectsQuality.Medium, settings.Current);
            TestDelegate read = () =>
            {
                for (var i = 0; i < 100; i++)
                {
                    if (settings.Current != FacilityEffectsQuality.Medium)
                        Assert.Fail("changed");
                }
            };
            // Run the measured code once first: its first run JIT-compiles the loop and loads its string literals,
            // one-time runtime work that is not a read. The check is that reading again allocates nothing.
            read();
            Assert.That(read, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void PlayerPrefsKey_IsADisplayPreference()
        {
            Assert.AreEqual("logisticore.display.effects_quality", PlayerPrefsEffectsPreferences.Key);
        }
    }
}
