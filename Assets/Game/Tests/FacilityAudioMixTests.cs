using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The pure parts of the Facility sound (FacilityAudioMix.cs): voices per quality level, loudness and
    /// pan from the screen position, the truck's reverse and air brake states, the loop voice mixer and the one-shot pool.
    /// </summary>
    public sealed class FacilityAudioMixTests
    {
        const float Step = 1f / 60f;

        [Test]
        public void Levels_LowPlaysFewerVoicesWithoutAmbienceButStillSounds()
        {
            Assert.AreEqual(FacilityAudioLevels.MaxLoopVoices, FacilityAudioLevels.LoopVoices(FacilityEffectsQuality.High));
            Assert.AreEqual(FacilityAudioLevels.MaxShotVoices, FacilityAudioLevels.ShotVoices(FacilityEffectsQuality.High));
            Assert.LessOrEqual(FacilityAudioLevels.MaxLoopVoices, 6, "small loop budget");
            Assert.LessOrEqual(FacilityAudioLevels.MaxShotVoices, 4, "small one-shot budget");
            Assert.Less(FacilityAudioLevels.LoopVoices(FacilityEffectsQuality.Low), FacilityAudioLevels.LoopVoices(FacilityEffectsQuality.High));
            Assert.Less(FacilityAudioLevels.ShotVoices(FacilityEffectsQuality.Low), FacilityAudioLevels.ShotVoices(FacilityEffectsQuality.High));
            foreach (FacilityEffectsQuality quality in System.Enum.GetValues(typeof(FacilityEffectsQuality)))
            {
                Assert.Greater(FacilityAudioLevels.LoopVoices(quality), 0, quality + ": sound stays on");
                Assert.Greater(FacilityAudioLevels.ShotVoices(quality), 0, quality + ": sound stays on");
            }

            Assert.IsFalse(FacilityAudioLevels.Ambience(FacilityEffectsQuality.Low));
            Assert.IsTrue(FacilityAudioLevels.Ambience(FacilityEffectsQuality.Medium));
            Assert.IsTrue(FacilityAudioLevels.Ambience(FacilityEffectsQuality.High));
        }

        [Test]
        public void Focus_FullInTheMiddleFadingToTheEdgesAndQuieterZoomedOut()
        {
            var centre = new Vector3(0.5f, 0.5f, 10f);
            Assert.AreEqual(1f, FacilityAudioFocus.Gain(centre, FacilityAudioFocus.NearSize), 1e-5f);
            Assert.AreEqual(0f, FacilityAudioFocus.Pan(centre), 1e-5f);

            var edge = FacilityAudioFocus.Gain(new Vector3(0.95f, 0.5f, 10f), FacilityAudioFocus.NearSize);
            Assert.Greater(edge, 0.1f, "still heard at the screen's side");
            Assert.Greater(FacilityAudioFocus.Gain(new Vector3(0.5f, 0.98f, 10f), FacilityAudioFocus.NearSize), 0.05f, "and at its top");
            Assert.Greater(FacilityAudioFocus.Gain(new Vector3(0.97f, 0.97f, 10f), FacilityAudioFocus.NearSize), 0f, "and near a corner");
            Assert.Less(edge, 1f, "quieter than the middle");
            Assert.AreEqual(0f, FacilityAudioFocus.Gain(new Vector3(2f, 0.5f, 10f), FacilityAudioFocus.NearSize), "far off screen");
            Assert.AreEqual(0f, FacilityAudioFocus.Gain(new Vector3(0.5f, 0.5f, -1f), FacilityAudioFocus.NearSize), "behind the camera");

            var far = FacilityAudioFocus.Gain(centre, FacilityAudioFocus.FarSize);
            Assert.AreEqual(FacilityAudioFocus.FarGain, far, 1e-5f, "zoomed out, quieter but not silent");

            Assert.Greater(FacilityAudioFocus.Pan(new Vector3(0.8f, 0.5f, 10f)), 0f, "right of centre pans right");
            Assert.Less(FacilityAudioFocus.Pan(new Vector3(0.2f, 0.5f, 10f)), 0f, "left of centre pans left");
            Assert.LessOrEqual(Mathf.Abs(FacilityAudioFocus.Pan(new Vector3(5f, 0.5f, 10f))), FacilityAudioFocus.MaxPan);
        }

        static int Run(ref FacilityTruckSound sound, float speed, float seconds)
        {
            var brakes = 0;
            for (var t = 0f; t < seconds; t += Step)
            {
                if (sound.Step(speed, Step))
                    brakes++;
            }

            return brakes;
        }

        [Test]
        public void TruckSound_ReversesOnlyWhileBackingUp()
        {
            var sound = new FacilityTruckSound();
            Run(ref sound, 6f, 1f);
            Assert.IsFalse(sound.Reversing, "driving forward");
            Run(ref sound, -0.2f, 0.2f);
            Assert.IsFalse(sound.Reversing, "creeping backwards below the threshold");
            Run(ref sound, -3.2f, 0.5f);
            Assert.IsTrue(sound.Reversing, "backing into a bay");
            Run(ref sound, -0.2f, 0.2f);
            Assert.IsTrue(sound.Reversing, "hysteresis: still backing while slowing");
            Run(ref sound, 0f, 0.1f);
            Assert.IsFalse(sound.Reversing, "stopped");
            Run(ref sound, 4f, 0.5f);
            Assert.IsFalse(sound.Reversing, "pulling away forward");
        }

        [Test]
        public void TruckSound_BrakesOncePerStop()
        {
            var sound = new FacilityTruckSound();
            Assert.AreEqual(0, Run(ref sound, 0f, 2f), "never moved: no brake");
            Run(ref sound, 5f, 1f);
            Assert.AreEqual(1, Run(ref sound, 0f, 3f), "one brake however long it stands");
            Assert.AreEqual(0, Run(ref sound, 0.5f, 0.5f), "creeping does not re-arm it");
            Assert.AreEqual(0, Run(ref sound, 0f, 1f));
            Run(ref sound, -3f, 1f);
            Assert.AreEqual(1, Run(ref sound, 0f, 1f), "a new stop after moving again");
        }

        [Test]
        public void TruckSound_PassingThroughZeroIsNotAStop()
        {
            var sound = new FacilityTruckSound();
            Run(ref sound, 6f, 1f);
            // Forward, a moment at rest shorter than the hold, then backing up.
            Assert.AreEqual(0, Run(ref sound, 0f, FacilityTruckSound.StopHoldSeconds * 0.5f));
            Assert.AreEqual(0, Run(ref sound, -3f, 1f));
            Assert.AreEqual(1, Run(ref sound, 0f, 1f), "the real stop at the dock");
        }

        [Test]
        public void Mixer_GivesTheFewVoicesToTheLoudestAndKeepsThem()
        {
            var mixer = new FacilityLoopMixer(3, 16);
            mixer.BeginFrame();
            for (var i = 0; i < 8; i++)
                mixer.Add(i, FacilityLoopSound.Engine, 0.1f * (i + 1), 1f, 0f, 0.1f * (i + 1));
            mixer.Mix();
            Assert.AreEqual(3, mixer.ActiveVoices, "never more than the voices");
            Assert.IsTrue(mixer.IsPlaying(7) && mixer.IsPlaying(6) && mixer.IsPlaying(5), "the loudest three");
            for (var v = 0; v < mixer.VoiceCount; v++)
                Assert.IsTrue(mixer.VoiceStarted(v), "new sounds start");

            // Same set, different order: nobody restarts.
            mixer.BeginFrame();
            mixer.Add(5, FacilityLoopSound.Engine, 0.9f, 1f, 0f, 0.9f);
            mixer.Add(6, FacilityLoopSound.Engine, 0.5f, 1f, 0f, 0.5f);
            mixer.Add(7, FacilityLoopSound.Engine, 0.6f, 1f, 0f, 0.6f);
            mixer.Mix();
            for (var v = 0; v < mixer.VoiceCount; v++)
                Assert.IsFalse(mixer.VoiceStarted(v), "kept voices do not restart");

            // A louder newcomer takes the quietest one's voice; the quietest is released.
            mixer.BeginFrame();
            mixer.Add(5, FacilityLoopSound.Engine, 0.9f, 1f, 0f, 0.9f);
            mixer.Add(6, FacilityLoopSound.Engine, 0.5f, 1f, 0f, 0.5f);
            mixer.Add(7, FacilityLoopSound.Engine, 0.6f, 1f, 0f, 0.6f);
            mixer.Add(20, FacilityLoopSound.Beeper, 0.8f, 1f, 0f, 1.2f);
            mixer.Mix();
            Assert.IsTrue(mixer.IsPlaying(20));
            Assert.IsFalse(mixer.IsPlaying(6), "the quietest let go");
            Assert.AreEqual(3, mixer.ActiveVoices);
            Assert.AreEqual(1, mixer.CountPlaying(FacilityLoopSound.Beeper));
        }

        [Test]
        public void Mixer_ReleasesSoundsThatStopAndHonoursALowerLimit()
        {
            var mixer = new FacilityLoopMixer(4, 8);
            mixer.BeginFrame();
            for (var i = 0; i < 4; i++)
                mixer.Add(i, FacilityLoopSound.Engine, 0.5f, 1f, 0f, 0.5f + i * 0.01f);
            mixer.Mix();
            Assert.AreEqual(4, mixer.ActiveVoices);

            mixer.Limit = 2;
            mixer.BeginFrame();
            for (var i = 0; i < 4; i++)
                mixer.Add(i, FacilityLoopSound.Engine, 0.5f, 1f, 0f, 0.5f + i * 0.01f);
            mixer.Mix();
            Assert.AreEqual(2, mixer.ActiveVoices, "Low quality share");

            mixer.BeginFrame();
            mixer.Mix();
            Assert.AreEqual(0, mixer.ActiveVoices, "no candidates, no voices");
            var releasing = 0;
            for (var v = 0; v < mixer.VoiceCount; v++)
            {
                if (mixer.VoiceReleasing(v))
                    releasing++;
            }

            Assert.Greater(releasing, 0, "released voices fade out");

            mixer.BeginFrame();
            mixer.Add(9, FacilityLoopSound.Engine, 0.01f, 1f, 0f, 0.001f);
            mixer.Mix();
            Assert.AreEqual(0, mixer.ActiveVoices, "inaudible sounds take no voice");
        }

        [Test]
        public void ShotPool_LimitsVoicesAndLetsTheBrakeTakeOver()
        {
            var pool = new FacilityShotPool(4);
            for (var i = 0; i < 4; i++)
                Assert.GreaterOrEqual(pool.Request(FacilityShotSound.DoorClank, 0f, 1f), 0);
            Assert.AreEqual(4, pool.Busy(0.1f));
            Assert.AreEqual(-1, pool.Request(FacilityShotSound.DoorClank, 0.1f, 1f), "equal importance is dropped");
            var brake = pool.Request(FacilityShotSound.AirBrake, 0.1f, 2f);
            Assert.GreaterOrEqual(brake, 0, "the brake takes a door's voice");
            Assert.AreEqual(FacilityShotSound.AirBrake, pool.SoundOf(brake));
            Assert.AreEqual(4, pool.Busy(0.2f), "still never more than the voices");
            Assert.GreaterOrEqual(pool.Request(FacilityShotSound.PalletDrop, 1.5f, 0.3f), 0, "free again once a sound ends");

            pool.Limit = 2;
            pool.Clear();
            Assert.GreaterOrEqual(pool.Request(FacilityShotSound.PalletDrop, 0f, 1f), 0);
            Assert.GreaterOrEqual(pool.Request(FacilityShotSound.PalletDrop, 0f, 1f), 0);
            Assert.AreEqual(-1, pool.Request(FacilityShotSound.PalletDrop, 0f, 1f), "Low share");
            Assert.AreEqual(2, pool.Busy(0.5f));
        }
    }
}
