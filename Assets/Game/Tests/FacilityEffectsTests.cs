using System.Collections.Generic;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Facility effects (<see cref="FacilityEffects"/>): exhaust and dust follow the trucks' measured motion, forklifts
    /// raise dust, dock lights glow with their doors, nothing emits off screen, the quality level turns every effect
    /// up, down or off, a finished structure's appear dust and flash follow it too, and a frame allocates nothing.
    /// </summary>
    public sealed class FacilityEffectsTests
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

        readonly List<Object> _made = new List<Object>();
        MemoryPreferences _store;
        FacilityEffectsSettings _settings;
        FacilityEffects _effects;
        Light _sun;
        GameObject _volume;
        Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryPreferences { Has = true, Value = (int)FacilityEffectsQuality.High };
            _settings = new FacilityEffectsSettings(_store, new FacilityDeviceCapability(4000, 6, 50));

            var cameraObject = Make("EffectsCamera");
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 60f, 0f), Quaternion.Euler(90f, 0f, 0f));
            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 40f;
            _camera.aspect = 16f / 9f;
            _camera.enabled = false;

            _sun = Make("Sun").AddComponent<Light>();
            _sun.type = LightType.Directional;
            _volume = Make("Volume");

            var root = Make("Effects");
            var exhaust = System("Exhaust", root.transform);
            var dust = System("Dust", root.transform);
            var glow = System("Glow", root.transform);
            _effects = root.AddComponent<FacilityEffects>();
            _effects.Configure(exhaust, dust, glow, _sun, _volume, _camera);
            _effects.UseSettings(_settings);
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

        static ParticleSystem System(string name, Transform parent)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            var system = item.AddComponent<ParticleSystem>();
            var emission = system.emission;
            emission.enabled = false;
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 2f;
            main.startSpeed = 0f;
            return system;
        }

        FacilityTruckView Truck(Vector3 at)
        {
            var truck = Make("Truck").AddComponent<FacilityTruckView>();
            truck.transform.position = at;
            return truck;
        }

        FacilityDockDoor Door(Vector3 at)
        {
            var ramp = Make("Ramp");
            ramp.transform.position = at;
            var door = ramp.AddComponent<FacilityDockDoor>();
            var lamp = new GameObject(FacilityEffects.DockLightName);
            lamp.transform.SetParent(ramp.transform, false);
            lamp.transform.localPosition = new Vector3(2f, 3.6f, 1f);
            return door;
        }

        /// <summary>Drives <paramref name="truck"/> forward (its front is local −Z) at <paramref name="speed"/> for <paramref name="frames"/> frames.</summary>
        void Drive(FacilityTruckView truck, float speed, int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                truck.transform.position += Vector3.back * (speed * Step);
                _effects.Tick(Step);
            }
        }

        [Test]
        public void Rescan_FindsTrucksForkliftsAndDockLights()
        {
            var truck = Truck(Vector3.zero);
            var forklift = Make("Forklift").AddComponent<FacilityForkliftView>();
            var door = Door(new Vector3(5f, 0f, 5f));
            var bare = Make("RampWithoutLight").AddComponent<FacilityDockDoor>();
            _effects.Rescan();

            Assert.IsTrue(_effects.Tracks(truck));
            Assert.IsTrue(_effects.Tracks(forklift));
            Assert.IsTrue(_effects.Tracks(door));
            Assert.IsFalse(_effects.Tracks(bare), "a door without a dock light has no glow");

            var scans = _effects.ScanCount;
            _effects.Tick(Step);
            Assert.AreEqual(scans, _effects.ScanCount, "no scan every frame");
            for (var i = 0; i < Mathf.CeilToInt(FacilityEffects.RescanSeconds / Step) + 1; i++)
                _effects.Tick(Step);
            Assert.AreEqual(scans + 1, _effects.ScanCount, "looks again once a second");
        }

        [Test]
        public void Truck_SpeedComesFromItsMotion_AndDrivingEmitsMoreSmokeThanIdling()
        {
            var truck = Truck(Vector3.zero);
            _effects.Rescan();

            for (var i = 0; i < 120; i++)
                _effects.Tick(Step);
            var idle = _effects.EmittedCount;
            Assert.Greater(idle, 0, "a wisp at idle");
            Assert.AreEqual(0f, _effects.TruckSpeedOf(truck), 0.01f);

            Drive(truck, 6f, 120);
            var driving = _effects.EmittedCount - idle;
            Assert.AreEqual(6f, _effects.TruckSpeedOf(truck), 0.2f, "forward speed from the transform");
            Assert.Greater(driving, idle, "more smoke while driving");
            Assert.Greater(_effects.Exhaust.particleCount, 0);
        }

        [Test]
        public void Truck_JumpingFarIsAReappearance_NotASpeed()
        {
            var truck = Truck(Vector3.zero);
            _effects.Rescan();
            Drive(truck, 6f, 60);
            truck.transform.position = new Vector3(20f, 0f, 20f);
            _effects.Tick(Step);
            Assert.AreEqual(0f, _effects.TruckSpeedOf(truck), 0.001f);
        }

        [Test]
        public void OffScreen_NothingEmits()
        {
            var truck = Truck(new Vector3(500f, 0f, 0f));
            _effects.Rescan();
            Drive(truck, 6f, 120);
            Assert.AreEqual(0, _effects.EmittedCount);
            Assert.IsFalse(FacilityEffects.Visible(_camera, new Vector3(500f, 0f, 0f)));
            Assert.IsTrue(FacilityEffects.Visible(_camera, Vector3.zero));
        }

        [Test]
        public void Rates_FollowThrottleBrakingAndTurning()
        {
            Assert.AreEqual(FacilityEffects.ExhaustIdleRate, FacilityEffects.ExhaustRate(0f, 0f), 0.001f);
            Assert.Greater(FacilityEffects.ExhaustRate(2f, 2f), FacilityEffects.ExhaustRate(2f, 0f), "pulling away");
            Assert.AreEqual(FacilityEffects.ExhaustRate(2f, 2f), FacilityEffects.ExhaustRate(-2f, -2f), 0.001f, "reversing away");
            Assert.AreEqual(FacilityEffects.ExhaustRate(2f, 0f), FacilityEffects.ExhaustRate(2f, -3f), 0.001f, "braking adds no smoke");
            Assert.AreEqual(FacilityEffects.ExhaustMaxRate, FacilityEffects.ExhaustRate(30f, 30f), 0.001f);

            Assert.AreEqual(0f, FacilityEffects.TruckDust(5f, 0f, 0f), "cruising straight");
            Assert.AreEqual(FacilityEffects.TruckDustRate, FacilityEffects.TruckDust(5f, -2f, 0f), "braking");
            Assert.AreEqual(FacilityEffects.TruckDustRate, FacilityEffects.TruckDust(-5f, 2f, 0f), "braking in reverse");
            Assert.AreEqual(FacilityEffects.TruckDustRate, FacilityEffects.TruckDust(5f, 0f, 30f), "hard turn");
            Assert.AreEqual(0f, FacilityEffects.TruckDust(0.3f, -5f, 90f), "too slow for dust");
        }

        [Test]
        public void Braking_RaisesDust()
        {
            var truck = Truck(Vector3.zero);
            _effects.Rescan();
            Drive(truck, 8f, 90);
            var before = _effects.Dust.particleCount;
            for (var i = 0; i < 30; i++)
            {
                truck.transform.position += Vector3.back * (Mathf.Lerp(8f, 1f, i / 29f) * Step);
                _effects.Tick(Step);
            }

            Assert.Greater(_effects.Dust.particleCount, before);
        }

        [Test]
        public void Forklift_DrivingRaisesDust_StandingDoesNot()
        {
            var forklift = Make("Forklift").AddComponent<FacilityForkliftView>();
            _effects.Rescan();
            for (var i = 0; i < 60; i++)
                _effects.Tick(Step);
            Assert.AreEqual(0, _effects.Dust.particleCount, "standing");

            for (var i = 0; i < 120; i++)
            {
                forklift.transform.position += Vector3.forward * (1.5f * Step);
                _effects.Tick(Step);
            }

            Assert.Greater(_effects.Dust.particleCount, 0, "driving");
        }

        [Test]
        public void DockGlow_OnePerLight_BrighterWithTheDoorUp()
        {
            Door(Vector3.zero).SetOpenness(1f);
            Door(new Vector3(8f, 0f, 0f)).SetOpenness(1f);
            var shut = Door(new Vector3(16f, 0f, 0f));
            _effects.Rescan();
            _effects.Tick(Step);
            Assert.AreEqual(2, _effects.Glow.particleCount, "a shut door's lamp is off (2 Jan 2027)");
            Assert.Less(FacilityEffects.GlowStrength(0.5f, 1f), FacilityEffects.GlowStrength(1f, 1f));
            Assert.AreEqual(0f, FacilityEffects.GlowStrength(0f, 1f));
            shut.SetOpenness(0.5f);
            _effects.Tick(Step);
            Assert.AreEqual(3, _effects.Glow.particleCount, "it comes on with the door");
        }

        /// <summary>Owner, 2 Jan 2027: an empty ramp with its door shut stood lit.</summary>
        [Test]
        public void Lamp_IsOnWhileTheDoorIsUp_AndOffWhenItIsShut()
        {
            Assert.AreEqual(0f, FacilityDockDoor.LampLight(0f, false));
            Assert.AreEqual(1f, FacilityDockDoor.LampLight(1f, false));
            Assert.AreEqual(1f, FacilityDockDoor.LampLight(0.5f, false), "well before the door is up");
            Assert.AreEqual(1f, FacilityDockDoor.LampLight(0f, true), "a stuck door keeps its light: somebody works there");

            var door = Door(Vector3.zero);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.name = "LampWall";
            wall.transform.SetParent(door.transform, false);
            var drawn = wall.GetComponent<MeshRenderer>();
            drawn.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            door.SetOpenness(0f);
            Assert.AreEqual(0f, door.Lit);
            Assert.IsFalse(drawn.enabled);
            door.SetOpenness(1f);
            Assert.AreEqual(1f, door.Lit);
            Assert.IsTrue(drawn.enabled);
            Assert.IsFalse(drawn.HasPropertyBlock(), "fully on it is the material itself");
            Object.DestroyImmediate(drawn.sharedMaterial);
        }

        [Test]
        public void AppearBursts_DustRingAndFlash_HalfOnMedium_NoneOnLow()
        {
            IFacilityAppearBursts bursts = _effects;
            var start = _effects.EmittedCount;
            bursts.AppearDust(new Vector3(4f, 0f, 2f), new Vector2(4f, 8f));
            var high = _effects.EmittedCount - start;
            Assert.AreEqual(FacilityEffects.AppearDustCount, high, "a ring of dust on High");

            Door(Vector3.zero).SetOpenness(1f);
            _effects.Rescan();
            bursts.AppearFlash(new Vector3(4f, 9f, 2f), 8f);
            Assert.AreEqual(1, _effects.FlashCount);
            _effects.Tick(Step);
            Assert.AreEqual(1 + 1 + FacilityEffects.AppearSparkles, _effects.GlowParticleCount, "the dock glow, the flash core and its sparkles");
            Assert.LessOrEqual(_effects.GlowParticleCount, FacilityEffects.MaxGlowParticles);

            _effects.Apply(FacilityEffectsQuality.Medium);
            start = _effects.EmittedCount;
            bursts.AppearDust(Vector3.zero, new Vector2(4f, 8f));
            Assert.AreEqual(FacilityEffects.AppearDustCount / 2, _effects.EmittedCount - start, "half on Medium");
            _effects.Tick(Step);
            Assert.AreEqual(1 + 1 + FacilityEffects.AppearSparkles / 2, _effects.GlowParticleCount, "fewer sparkles on Medium");

            _effects.Apply(FacilityEffectsQuality.Low);
            Assert.AreEqual(0, _effects.FlashCount, "Low clears a flash");
            start = _effects.EmittedCount;
            bursts.AppearDust(Vector3.zero, new Vector2(4f, 8f));
            bursts.AppearFlash(Vector3.up * 9f, 8f);
            Assert.AreEqual(start, _effects.EmittedCount, "no dust on Low");
            Assert.AreEqual(0, _effects.FlashCount, "no flash on Low");
        }

        [Test]
        public void AppearFlash_TwinklesOut_AndAFrameWithItDoesNotAllocate()
        {
            Door(Vector3.zero).SetOpenness(1f);
            _effects.Rescan();
            _effects.Tick(Step);
            _effects.StartFlash(new Vector3(0f, 9f, 0f), 8f);
            _effects.StartFlash(new Vector3(8f, 9f, 0f), 8f);
            _effects.StartFlash(new Vector3(16f, 9f, 0f), 8f);
            Assert.AreEqual(FacilityEffects.MaxFlashes, _effects.FlashCount, "a newer flash replaces the oldest");

            Assert.That(() =>
            {
                for (var i = 0; i < 30; i++)
                    _effects.Tick(Step);
            }, Is.Not.AllocatingGCMemory());

            for (var i = 0; i < Mathf.CeilToInt(FacilityEffects.SparkleSeconds / Step) + 1; i++)
                _effects.Tick(Step);
            Assert.AreEqual(0, _effects.FlashCount, "gone after the sparkles");
            Assert.AreEqual(1, _effects.GlowParticleCount, "only the dock glow is left");
        }

        [Test]
        public void Low_SwitchesParticlesShadowsAndColourGradingOff_HighTurnsThemBack()
        {
            var truck = Truck(Vector3.zero);
            Door(new Vector3(6f, 0f, 0f));
            _effects.Rescan();
            Assert.AreEqual(FacilityEffectsQuality.High, _effects.Quality);
            Assert.AreEqual(LightShadows.Soft, _sun.shadows);
            Assert.IsTrue(_volume.activeSelf);

            _settings.Set(FacilityEffectsQuality.Low);
            for (var i = 0; i < Mathf.CeilToInt(FacilityEffects.SettingsPollSeconds / Step) + 1; i++)
                _effects.Tick(Step);
            Assert.AreEqual(FacilityEffectsQuality.Low, _effects.Quality, "the choice reaches the effects within half a second");
            Assert.IsFalse(_effects.Exhaust.gameObject.activeSelf);
            Assert.IsFalse(_effects.Dust.gameObject.activeSelf);
            Assert.IsFalse(_effects.Glow.gameObject.activeSelf);
            Assert.AreEqual(LightShadows.None, _sun.shadows);
            Assert.IsFalse(_volume.activeSelf);

            var before = _effects.EmittedCount;
            Drive(truck, 6f, 120);
            Assert.AreEqual(before, _effects.EmittedCount, "no particles on Low");
            Assert.AreEqual(0, _effects.Exhaust.particleCount);

            _effects.Apply(FacilityEffectsQuality.High);
            Assert.IsTrue(_effects.Exhaust.gameObject.activeSelf);
            Assert.AreEqual(LightShadows.Soft, _sun.shadows);
            Assert.IsTrue(_volume.activeSelf);
        }

        [Test]
        public void Low_AlsoStopsTheModelsDetailMotion_MediumAndHighKeepIt()
        {
            var forklift = Make("Forklift").AddComponent<FacilityForkliftView>();
            var workers = Make("Workers").AddComponent<FacilityWorkers>();
            _effects.Rescan();
            Assert.IsTrue(forklift.DetailMotion);
            Assert.IsTrue(workers.DetailMotion);

            _effects.Apply(FacilityEffectsQuality.Low);
            Assert.IsFalse(forklift.DetailMotion, "no wheel spin, pitch or beacon on Low");
            Assert.IsFalse(workers.DetailMotion, "no corner easing or limb swing on Low");

            var later = Make("LaterForklift").AddComponent<FacilityForkliftView>();
            _effects.Rescan();
            Assert.IsFalse(later.DetailMotion, "a forklift found later follows the quality too");

            _effects.Apply(FacilityEffectsQuality.Medium);
            Assert.IsTrue(forklift.DetailMotion);
            Assert.IsTrue(workers.DetailMotion);
            Assert.IsTrue(later.DetailMotion);
        }

        [Test]
        public void Medium_HalvesTheParticleCaps_AndUsesHardShadows()
        {
            _effects.Apply(FacilityEffectsQuality.Medium);
            Assert.AreEqual(FacilityEffects.ExhaustCap / 2, _effects.Exhaust.main.maxParticles);
            Assert.AreEqual(FacilityEffects.DustCap / 2, _effects.Dust.main.maxParticles);
            Assert.AreEqual(LightShadows.Hard, _sun.shadows);
            Assert.IsTrue(_volume.activeSelf);

            _effects.Apply(FacilityEffectsQuality.High);
            Assert.AreEqual(FacilityEffects.ExhaustCap, _effects.Exhaust.main.maxParticles);
            Assert.AreEqual(FacilityEffects.DustCap, _effects.Dust.main.maxParticles);
            Assert.AreEqual(0, FacilityEffects.Cap(100, 0f));
            Assert.AreEqual(1, FacilityEffects.Cap(1, 0.5f));
        }

        [Test]
        public void Medium_EmitsAboutHalfOfHigh()
        {
            var truck = Truck(Vector3.zero);
            _effects.Rescan();
            Drive(truck, 5f, 240);
            var high = _effects.EmittedCount;

            // Chosen as the player does: the effects poll the setting every SettingsPollSeconds, so an Apply alone
            // went back to the stored High after half a second and "medium" ran mostly at High.
            _settings.Set(FacilityEffectsQuality.Medium);
            _effects.Apply(FacilityEffectsQuality.Medium);
            var start = _effects.EmittedCount;
            Drive(truck, 5f, 240);
            var medium = _effects.EmittedCount - start;
            Assert.AreEqual(FacilityEffectsQuality.Medium, _effects.Quality, "medium for the whole drive");
            Assert.Greater(medium, 0);
            Assert.Less(medium, high * 0.7f);
        }

        [Test]
        public void Tick_DoesNotAllocate()
        {
            var trucks = new FacilityTruckView[4];
            for (var i = 0; i < trucks.Length; i++)
                trucks[i] = Truck(new Vector3(i * 6f, 0f, 0f));
            var forklift = Make("Forklift").AddComponent<FacilityForkliftView>();
            Door(new Vector3(0f, 0f, 12f));
            Door(new Vector3(8f, 0f, 12f));

            var frame = 0;
            void Frame()
            {
                frame++;
                var t = frame * Step;
                for (var i = 0; i < trucks.Length; i++)
                {
                    var angle = t * 0.8f + i;
                    trucks[i].transform.SetPositionAndRotation(
                        new Vector3(i * 6f + Mathf.Cos(angle) * 8f, 0f, Mathf.Sin(angle) * 8f),
                        Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f));
                }

                forklift.transform.position = new Vector3(Mathf.PingPong(t * 1.5f, 6f), 0f, 10f);
                _effects.Tick(Step);
            }

            // Warm up past the first looks (lists and particle buffers grow once).
            for (var i = 0; i < 180; i++)
                Frame();

            Assert.That(() =>
            {
                for (var i = 0; i < 600; i++)
                    Frame();
            }, Is.Not.AllocatingGCMemory());
            Assert.Greater(_effects.EmittedCount, 0);
        }
    }
}
