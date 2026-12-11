using System.Collections.Generic;
using LogistiCore.Facility;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Facility scene sound (<see cref="FacilityAudio"/>): the voice limits hold with a full yard, the reverse beeper
    /// plays only while a truck backs up, the air brake sounds once per stop, pallets and doors make their one-shots,
    /// everything stops while the Facility is not the active screen or the volume is 0, Low quality plays fewer voices
    /// without ambience, and a frame allocates nothing.
    /// </summary>
    public sealed class FacilityAudioTests
    {
        const float Step = 1f / 60f;

        sealed class MemoryPreferences : IFacilityEffectsPreferences
        {
            public bool Has;
            public int Value;

            public bool TryRead(out int value)
            {
                value = Value;
                return Has;
            }

            public void Write(int value)
            {
                Has = true;
                Value = value;
            }

            public void Clear()
            {
                Has = false;
            }
        }

        sealed class MemoryAudioStore : IAudioPreferencesStore
        {
            readonly Dictionary<string, int> _values = new Dictionary<string, int>();

            public bool TryRead(string key, out int value) => _values.TryGetValue(key, out value);
            public void Write(string key, int value) => _values[key] = value;
            public void Delete(string key) => _values.Remove(key);
            public void Save() { }
        }

        readonly List<Object> _made = new List<Object>();
        MemoryPreferences _store;
        FacilityAudio _audio;
        Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryPreferences { Has = true, Value = (int)FacilityEffectsQuality.High };

            var cameraObject = Make("AudioCamera");
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 60f, 0f), Quaternion.Euler(90f, 0f, 0f));
            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 40f;
            _camera.aspect = 16f / 9f;
            _camera.enabled = false;

            var root = Make("Audio");
            _audio = root.AddComponent<FacilityAudio>();
            _audio.Configure(
                Clip("Engine", 2f), Clip("Beeper", 2f), Clip("Forklift", 2f), Clip("Ambience", 6f), Clip("Brake", 2.2f),
                new[] { Clip("Pallet1", 0.3f), Clip("Pallet2", 0.3f) },
                new[] { Clip("Clank1", 0.4f), Clip("Clank2", 0.4f) },
                _camera);
            _audio.UseSettings(new FacilityEffectsSettings(_store, new FacilityDeviceCapability(4000, 6, 50)));
            _audio.ForceScreenActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _made)
            {
                if (item != null)
                    Object.DestroyImmediate(item);
            }

            _made.Clear();
        }

        GameObject Make(string name)
        {
            var item = new GameObject(name);
            _made.Add(item);
            return item;
        }

        AudioClip Clip(string name, float seconds)
        {
            var clip = AudioClip.Create(name, Mathf.RoundToInt(seconds * 8000f), 1, 8000, false);
            _made.Add(clip);
            return clip;
        }

        FacilityTruckView Truck(Vector3 at)
        {
            var truck = Make("Truck").AddComponent<FacilityTruckView>();
            truck.Drive(at, Quaternion.identity, Step, true);
            return truck;
        }

        FacilityForkliftView Forklift(Vector3 at, out GameObject pallet)
        {
            var root = Make("Forklift");
            root.transform.position = at;
            pallet = new GameObject("Pallet");
            pallet.transform.SetParent(root.transform, false);
            pallet.SetActive(false);
            var view = root.AddComponent<FacilityForkliftView>();
            var settings = new SerializedObject(view);
            settings.FindProperty("pallet").objectReferenceValue = pallet;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        FacilityDockDoor Door(Vector3 at)
        {
            var ramp = Make("Ramp");
            ramp.transform.position = at;
            return ramp.AddComponent<FacilityDockDoor>();
        }

        /// <summary>Moves <paramref name="truck"/> along its heading (front is local −Z) at a signed speed, ticking the sound.</summary>
        void Drive(FacilityTruckView truck, float speed, float seconds)
        {
            for (var t = 0f; t < seconds; t += Step)
            {
                var position = truck.transform.position + Vector3.back * (speed * Step);
                truck.Drive(position, Quaternion.identity, Step, false);
                _audio.Tick(Step);
            }
        }

        void Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += Step)
                _audio.Tick(Step);
        }

        [Test]
        public void Voices_AreAFixedSmallPool()
        {
            _audio.Tick(Step);
            Assert.AreEqual(FacilityAudioLevels.MaxLoopVoices, _audio.LoopSourceCount);
            Assert.AreEqual(FacilityAudioLevels.MaxShotVoices, _audio.ShotSourceCount);
            var sources = _audio.GetComponentsInChildren<AudioSource>(true);
            Assert.AreEqual(FacilityAudioLevels.MaxLoopVoices + FacilityAudioLevels.MaxShotVoices + 1, sources.Length, "loops, one-shots and the ambience");
            foreach (var source in sources)
            {
                Assert.AreEqual(0f, source.spatialBlend, source.name + ": screen-space level and pan, not 3D falloff");
                Assert.IsFalse(source.playOnAwake, source.name);
            }

            Assert.AreEqual(1f, _audio.SfxVolume, "the effects volume seam starts at 1");
        }

        [Test]
        public void ManyTrucks_NeverTakeMoreThanTheLoopVoices()
        {
            var trucks = new List<FacilityTruckView>();
            for (var i = 0; i < 10; i++)
                trucks.Add(Truck(new Vector3(-20f + i * 4f, 0f, 0f)));
            _audio.Rescan();
            for (var f = 0; f < 60; f++)
            {
                foreach (var truck in trucks)
                    truck.Drive(truck.transform.position + Vector3.back * (-3f * Step), Quaternion.identity, Step, false);
                _audio.Tick(Step);
                Assert.LessOrEqual(_audio.LoopVoicesInUse, FacilityAudioLevels.MaxLoopVoices);
            }

            Assert.AreEqual(10, _audio.TruckCount);
            Assert.AreEqual(FacilityAudioLevels.MaxLoopVoices, _audio.LoopVoicesInUse, "a full yard fills every voice");
            Assert.Greater(_audio.BeepersPlaying, 0, "reversing trucks' beepers outrank engines");
        }

        [Test]
        public void ReverseBeeper_PlaysOnlyWhileReversing()
        {
            var truck = Truck(Vector3.zero);
            _audio.Rescan();
            Drive(truck, 6f, 1f);
            Assert.IsFalse(_audio.IsBeeping(truck), "driving forward");
            Assert.AreEqual(1, _audio.EnginesPlaying, "the engine runs");

            Drive(truck, -3.2f, 1f);
            Assert.IsTrue(_audio.IsReversing(truck));
            Assert.IsTrue(_audio.IsBeeping(truck), "backing into a bay");

            Drive(truck, 0f, 1f);
            Assert.IsFalse(_audio.IsBeeping(truck), "docked");
            Assert.AreEqual(1, _audio.EnginesPlaying, "the engine idles at the dock");

            Drive(truck, 6f, 1f);
            Assert.IsFalse(_audio.IsBeeping(truck), "pulling away");
        }

        [Test]
        public void AirBrake_SoundsOncePerStop()
        {
            var truck = Truck(Vector3.zero);
            _audio.Rescan();
            Drive(truck, 6f, 1f);
            Drive(truck, 0f, 3f);
            Assert.AreEqual(1, _audio.BrakeCount, "one brake however long it stands");
            Assert.AreEqual(1, _audio.ShotsPlayed);

            Drive(truck, -3f, 1f);
            Drive(truck, 0f, 2f);
            Assert.AreEqual(2, _audio.BrakeCount, "a second stop after moving again");
        }

        [Test]
        public void Forklift_MotorWhileMovingAndPalletDropWhenSetDown()
        {
            var forklift = Forklift(new Vector3(0f, 0f, 5f), out var pallet);
            _audio.Rescan();
            var z = 5f;
            for (var t = 0f; t < 1f; t += Step)
            {
                z -= 1.5f * Step;
                forklift.ApplyMotion(new Vector3(0f, 0f, z), Step, FacilityForkliftState.ToTruck, t);
                _audio.Tick(Step);
            }

            Assert.AreEqual(1, _audio.ForkliftsPlaying, "the motor runs while it drives");

            pallet.SetActive(true);
            _audio.Tick(Step);
            pallet.SetActive(false);
            _audio.Tick(Step);
            Assert.AreEqual(1, _audio.PalletDrops, "the pallet is set down once");
            Assert.AreEqual(1, _audio.ShotsPlayed);

            for (var t = 0f; t < 2f; t += Step)
            {
                forklift.ApplyMotion(new Vector3(0f, 0f, z), Step, FacilityForkliftState.Idle, 0f);
                _audio.Tick(Step);
            }

            Assert.AreEqual(0, _audio.ForkliftsPlaying, "the motor fades out at rest");
        }

        [Test]
        public void DockDoor_ClanksWhenItLands()
        {
            var door = Door(new Vector3(3f, 0f, 0f));
            _audio.Rescan();
            Wait(0.2f);
            Assert.AreEqual(0, _audio.DoorClanks, "a shut door at the start is silent");
            door.SetOpenness(0.5f);
            _audio.Tick(Step);
            door.SetOpenness(1f);
            _audio.Tick(Step);
            Assert.AreEqual(1, _audio.DoorClanks, "rolled fully up");
            door.SetOpenness(0.4f);
            _audio.Tick(Step);
            door.SetOpenness(0f);
            Wait(0.5f);
            Assert.AreEqual(2, _audio.DoorClanks, "landed shut, once");
        }

        [Test]
        public void OneShots_NeverExceedTheirVoices()
        {
            var trucks = new List<FacilityTruckView>();
            for (var i = 0; i < 8; i++)
                trucks.Add(Truck(new Vector3(-14f + i * 4f, 0f, 0f)));
            _audio.Rescan();
            for (var t = 0f; t < 1f; t += Step)
            {
                foreach (var truck in trucks)
                    truck.Drive(truck.transform.position + Vector3.back * (6f * Step), Quaternion.identity, Step, false);
                _audio.Tick(Step);
            }

            // Every truck stops at once: 8 brakes want a voice.
            for (var t = 0f; t < 2f; t += Step)
            {
                foreach (var truck in trucks)
                    truck.Drive(truck.transform.position, Quaternion.identity, Step, false);
                _audio.Tick(Step);
                Assert.LessOrEqual(_audio.ShotVoicesBusy, FacilityAudioLevels.MaxShotVoices);
            }

            Assert.AreEqual(8, _audio.BrakeCount);
            Assert.AreEqual(FacilityAudioLevels.MaxShotVoices, _audio.ShotsPlayed);
            Assert.AreEqual(8 - FacilityAudioLevels.MaxShotVoices, _audio.ShotsDropped);
        }

        [Test]
        public void InactiveScreen_MutesEverythingAndResumes()
        {
            var truck = Truck(Vector3.zero);
            _audio.Rescan();
            Drive(truck, 6f, 1f);
            Assert.Greater(_audio.LoopVoicesInUse, 0);
            Assert.IsTrue(_audio.AmbienceOn);

            _audio.ForceScreenActive(false);
            Drive(truck, 0f, 2f);
            Assert.IsTrue(_audio.Silenced);
            Assert.AreEqual(0, _audio.LoopVoicesInUse);
            Assert.IsFalse(_audio.AmbienceOn);
            Assert.AreEqual(0, _audio.ShotsPlayed, "the stop while away plays no brake");
            Assert.AreEqual(1, _audio.BrakeCount, "but is counted, so it does not fire on return");

            _audio.ForceScreenActive(true);
            Drive(truck, 0f, 0.5f);
            Assert.IsFalse(_audio.Silenced);
            Assert.AreEqual(1, _audio.EnginesPlaying, "the idle engine is back");
            Assert.IsTrue(_audio.AmbienceOn);
            Assert.AreEqual(0, _audio.ShotsPlayed, "no stale brake on return");
        }

        [Test]
        public void ZeroVolume_StopsEveryVoice()
        {
            var truck = Truck(Vector3.zero);
            _audio.Rescan();
            Drive(truck, 6f, 0.5f);
            _audio.SetSfxVolume(0f);
            Drive(truck, 6f, 0.2f);
            Assert.IsTrue(_audio.Silenced);
            Assert.AreEqual(0, _audio.LoopVoicesInUse);
            _audio.SetSfxVolume(0.5f);
            Drive(truck, 6f, 0.2f);
            Assert.AreEqual(1, _audio.EnginesPlaying);
            Assert.AreEqual(0.5f, _audio.SfxVolume);
            _audio.SetSfxVolume(2f);
            Assert.AreEqual(1f, _audio.SfxVolume, "clamped");
        }

        [Test]
        public void LowQuality_FewerVoicesNoAmbienceButStillSounds()
        {
            var trucks = new List<FacilityTruckView>();
            for (var i = 0; i < 8; i++)
                trucks.Add(Truck(new Vector3(-14f + i * 4f, 0f, 0f)));
            _audio.Rescan();
            _store.Value = (int)FacilityEffectsQuality.Low;
            for (var t = 0f; t < 2f; t += Step)
            {
                foreach (var truck in trucks)
                    truck.Drive(truck.transform.position + Vector3.back * (6f * Step), Quaternion.identity, Step, false);
                _audio.Tick(Step);
            }

            Assert.AreEqual(FacilityEffectsQuality.Low, _audio.Quality);
            Assert.AreEqual(FacilityAudioLevels.LoopVoices(FacilityEffectsQuality.Low), _audio.LoopVoicesInUse);
            Assert.Greater(_audio.LoopVoicesInUse, 0, "sound stays on");
            Assert.IsFalse(_audio.AmbienceOn, "no ambience layer on Low");
        }

        [Test]
        public void OffScreenTrucks_TakeNoVoice()
        {
            var truck = Truck(new Vector3(400f, 0f, 0f));
            _audio.Rescan();
            Drive(truck, 6f, 0.5f);
            Assert.AreEqual(0, _audio.LoopVoicesInUse);
        }

        [Test]
        public void Preferences_SfxVolumeFollowsSettingsAndMutesAtZero()
        {
            var store = new MemoryAudioStore();
            var preferences = new AudioPreferences(store);
            _audio.UsePreferences(preferences);
            Assert.AreEqual(1f, _audio.SfxVolume, "default 100 %");

            var truck = Truck(Vector3.zero);
            _audio.Rescan();
            Drive(truck, 6f, 0.5f);
            Assert.AreEqual(1, _audio.EnginesPlaying);

            preferences.SetSfxVolume(0f);
            Assert.AreEqual(0f, _audio.SfxVolume, "the change event applies at once");
            Drive(truck, 6f, 0.1f);
            Assert.IsTrue(_audio.Silenced, "muted at 0");
            Assert.AreEqual(0, _audio.LoopVoicesInUse);

            // Another instance (the Settings panel's) writes 50 %: seen on the next poll.
            new AudioPreferences(store).SetSfxVolume(0.5f);
            Drive(truck, 6f, AudioPreferences.PollSeconds + 0.1f);
            Assert.AreEqual(0.5f, _audio.SfxVolume, 1e-4f);
            Assert.AreEqual(1, _audio.EnginesPlaying, "plays again");
        }

        [Test]
        public void Levels_AmbienceSitsUnderTheMusic()
        {
            var music = UiSoundMix.MusicVolume(AudioPreferences.DefaultMusicPercent / 100f, UiSoundMix.FacilityMusic, 1f, 1f);
            var loudestAmbience = FacilityAudio.AmbienceVolume * (1f + FacilityAudio.AmbienceZoomBoost);
            Assert.Less(loudestAmbience, music, "ambience under the music at the default volumes");
            Assert.Less(FacilityAudio.EngineVolume * FacilityAudio.EngineIdleLevel, music, "idling engines stay under the music");
        }

        [Test]
        public void Tick_DoesNotAllocate()
        {
            var trucks = new List<FacilityTruckView>();
            for (var i = 0; i < 8; i++)
                trucks.Add(Truck(new Vector3(-14f + i * 4f, 0f, 0f)));
            var forklift = Forklift(new Vector3(0f, 0f, 8f), out var pallet);
            var door = Door(new Vector3(3f, 0f, 0f));
            _audio.UsePreferences(new AudioPreferences(new MemoryAudioStore()));
            var time = 0f;

            void Frame()
            {
                time += Step;
                for (var i = 0; i < trucks.Count; i++)
                {
                    // Forward, stop, reverse, stop: every sound and one-shot path runs.
                    var phase = Mathf.Repeat(time + i * 0.3f, 6f);
                    var speed = phase < 1.5f ? 6f : phase < 3f ? 0f : phase < 4.5f ? -3f : 0f;
                    var t = trucks[i].transform;
                    trucks[i].Drive(t.position + Vector3.back * (speed * Step), Quaternion.identity, Step, false);
                }

                forklift.ApplyMotion(new Vector3(Mathf.PingPong(time * 1.5f, 6f), 0f, 8f), Step, FacilityForkliftState.ToTruck, 0.5f);
                var carry = Mathf.Repeat(time, 2f) < 1f;
                if (pallet.activeSelf != carry)
                    pallet.SetActive(carry);
                door.SetOpenness(Mathf.PingPong(time * 0.8f, 1.4f));
                _audio.Tick(Step);
            }

            // Warm up past the first looks (lists and voices are made once).
            for (var i = 0; i < 180; i++)
                Frame();

            Assert.That(() =>
            {
                for (var i = 0; i < 600; i++)
                    Frame();
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
