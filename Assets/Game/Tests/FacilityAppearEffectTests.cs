using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using F = LogistiCore.Tests.FacilityBuildFixtures;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The finished structure's appear effect (13 December, <see cref="FacilityStructureAppear"/>): its curves, that it
    /// plays only on the site → built transition (never for a structure first read as built, nor on a later read), that
    /// Low quality swaps at once and a switch to Low mid-rise finishes it, that it allocates nothing per frame, and that
    /// it only scales the structure's own model and site (the ramp's door keeps matching its ramp, so the yard's traffic
    /// is unchanged). The curve and quality tests are pure; the rest need the editor (Unity Test Runner).
    /// </summary>
    public sealed class FacilityAppearEffectTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 13, 10, 0, 0, DateTimeKind.Utc);

        sealed class Clock
        {
            public DateTime Now = Start;
        }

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

        sealed class RecordingBursts : IFacilityAppearBursts
        {
            public int Dust;
            public int Flash;
            public Vector3 DustCenter;
            public Vector2 DustHalf;
            public Vector3 FlashTop;

            public void AppearDust(Vector3 center, Vector2 halfSize)
            {
                Dust++;
                DustCenter = center;
                DustHalf = halfSize;
            }

            public void AppearFlash(Vector3 top, float size)
            {
                Flash++;
                FlashTop = top;
            }
        }

        readonly List<Object> _made = new List<Object>();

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

        static FacilityEffectsSettings Settings(MemoryPreferences preferences, FacilityEffectsQuality quality)
        {
            preferences.Write((int)quality);
            return new FacilityEffectsSettings(preferences, new FacilityDeviceCapability(4096, 4, 45));
        }

        // ----- Curves (pure) -----

        [Test]
        public void Curves_RiseFromTheGround_OvershootSlightly_AndEndExactlyBuilt()
        {
            Assert.AreEqual(FacilityAppearCurves.MinScale, FacilityAppearCurves.ModelHeight(0f), 1e-6f, "starts flat on the ground");
            Assert.AreEqual(FacilityAppearCurves.MinScale, FacilityAppearCurves.ModelHeight(FacilityAppearCurves.RiseStart * 0.5f), 1e-6f, "waits for the scaffold to start dropping");
            Assert.AreEqual(1f, FacilityAppearCurves.ModelHeight(FacilityAppearCurves.Duration), 0f, "exactly built at the end");
            Assert.AreEqual(1f, FacilityAppearCurves.ModelHeight(FacilityAppearCurves.Duration + 3f), 0f);
            Assert.AreEqual(1f, FacilityAppearCurves.ModelWidth(FacilityAppearCurves.Duration), 0f);
            Assert.AreEqual(FacilityAppearCurves.StartWidth, FacilityAppearCurves.ModelWidth(0f), 1e-6f);

            var peak = 0f;
            var peakAt = 0f;
            var lastWidth = 0f;
            for (var t = 0f; t <= FacilityAppearCurves.Duration; t += 0.005f)
            {
                var h = FacilityAppearCurves.ModelHeight(t);
                if (h > peak)
                {
                    peak = h;
                    peakAt = t;
                }

                var w = FacilityAppearCurves.ModelWidth(t);
                Assert.GreaterOrEqual(w, lastWidth - 1e-6f, "it only widens");
                lastWidth = w;
            }

            Assert.That(peak, NUnit.Framework.Is.InRange(1.03f, 1.09f), "a slight overshoot");
            Assert.AreEqual(FacilityAppearCurves.FlashAt, peakAt, 0.02f, "the flash comes at the top of the overshoot");
            Assert.Less(FacilityAppearCurves.DustAt, FacilityAppearCurves.FlashAt);
            Assert.Less(FacilityAppearCurves.FlashAt, FacilityAppearCurves.Duration);
            Assert.Less(FacilityAppearCurves.Duration, 1f, "a short moment");
        }

        [Test]
        public void Curves_TheScaffoldDropsAway_BeforeTheBuildingIsUp()
        {
            Assert.AreEqual(0f, FacilityAppearCurves.SiteSink(0f), 0f);
            Assert.AreEqual(1f, FacilityAppearCurves.SiteSink(FacilityAppearCurves.SiteDropSeconds), 1e-6f);
            Assert.Less(FacilityAppearCurves.SiteSink(FacilityAppearCurves.SiteDropSeconds * 0.5f), 0.5f, "it accelerates as it drops");
            Assert.IsFalse(FacilityAppearCurves.SiteGone(FacilityAppearCurves.SiteDropSeconds - 0.01f));
            Assert.IsTrue(FacilityAppearCurves.SiteGone(FacilityAppearCurves.SiteDropSeconds));
            Assert.Less(FacilityAppearCurves.SiteDropSeconds, FacilityAppearCurves.FlashAt, "gone before the flash");
        }

        [Test]
        public void Quality_LowSwapsAtOnce_MediumAndHighAnimate()
        {
            Assert.IsFalse(FacilityEffectsLevels.AppearAnimation(FacilityEffectsQuality.Low));
            Assert.IsTrue(FacilityEffectsLevels.AppearAnimation(FacilityEffectsQuality.Medium));
            Assert.IsTrue(FacilityEffectsLevels.AppearAnimation(FacilityEffectsQuality.High));
            Assert.AreEqual(0, FacilityEffectsLevels.AppearSparkles(FacilityEffectsQuality.Low));
            Assert.AreEqual(FacilityEffects.AppearSparkles / 2, FacilityEffectsLevels.AppearSparkles(FacilityEffectsQuality.Medium));
            Assert.AreEqual(FacilityEffects.AppearSparkles, FacilityEffectsLevels.AppearSparkles(FacilityEffectsQuality.High));
            Assert.AreEqual(FacilityEffects.MaxDockLights + FacilityEffects.MaxFlashes * (1 + FacilityEffects.AppearSparkles), FacilityEffects.MaxGlowParticles);

            var preferences = new MemoryPreferences();
            var appear = new FacilityStructureAppear(Settings(preferences, FacilityEffectsQuality.Low));
            Assert.IsFalse(appear.Animates);
            Assert.IsFalse(appear.Play(null, null, Vector3.zero, Vector2.one, 5f), "nothing to play");
            preferences.Write((int)FacilityEffectsQuality.Medium);
            Assert.IsTrue(appear.Animates, "a change in Settings reaches it");
            Assert.IsFalse(appear.Play(null, null, Vector3.zero, Vector2.one, 5f), "no model: the caller swaps at once");
            Assert.AreEqual(0, appear.PlayingCount);
            appear.Tick(0.1f);
            appear.FinishAll();
            Assert.AreEqual(0, appear.StartedCount);
        }

        // ----- The player (needs the editor) -----

        (Transform model, Transform site) Parts()
        {
            var root = new GameObject("Structure");
            _made.Add(root);
            var site = new GameObject("ConstructionSite").transform;
            site.SetParent(root.transform, false);
            site.localPosition = new Vector3(0f, 0f, -3f);
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.gameObject.SetActive(false);
            return (model, site);
        }

        [Test]
        public void Play_DropsTheSite_RaisesTheModel_PuffsDustAndFlashesOnce_ThenEndsBuilt()
        {
            var (model, site) = Parts();
            var bursts = new RecordingBursts();
            var appear = new FacilityStructureAppear(Settings(new MemoryPreferences(), FacilityEffectsQuality.High)) { Bursts = bursts };

            Assert.IsTrue(appear.Play(model, site, new Vector3(10f, 0f, 4f), new Vector2(4f, 8f), 9f));
            Assert.IsTrue(appear.IsPlaying(model));
            Assert.IsTrue(model.gameObject.activeSelf, "the model shows from the start, flat");
            Assert.IsTrue(site.gameObject.activeSelf, "the scaffold is still there");
            Assert.AreEqual(FacilityAppearCurves.MinScale, model.localScale.y, 1e-5f);
            Assert.IsTrue(appear.Play(model, site, Vector3.zero, Vector2.one, 1f), "playing already: not restarted");
            Assert.AreEqual(1, appear.StartedCount);

            var peak = 0f;
            for (var i = 0; i < 10; i++)
            {
                appear.Tick(0.02f);
                peak = Mathf.Max(peak, model.localScale.y);
            }

            Assert.IsTrue(site.gameObject.activeSelf, "0.2 s in: the scaffold is still dropping");
            Assert.Less(site.localPosition.y, 0f, "the scaffold sinks");
            Assert.AreEqual(-3f, site.localPosition.z, 1e-5f, "straight down");
            Assert.Less(site.localScale.y, 1f, "and flattens");
            Assert.AreEqual(1, bursts.Dust, "one dust puff");
            Assert.AreEqual(new Vector3(10f, 0f, 4f), bursts.DustCenter);
            Assert.AreEqual(new Vector2(4f, 8f), bursts.DustHalf);
            Assert.AreEqual(0, bursts.Flash, "the flash waits for the top of the rise");

            for (var i = 0; i < 50; i++)
            {
                appear.Tick(0.02f);
                peak = Mathf.Max(peak, model.localScale.y);
            }

            Assert.Greater(peak, 1f, "it overshoots");
            Assert.AreEqual(1, bursts.Dust);
            Assert.AreEqual(1, bursts.Flash, "one flash");
            Assert.AreEqual(9f, bursts.FlashTop.y, 1e-4f);
            Assert.IsFalse(appear.IsPlaying(model));
            Assert.AreEqual(0, appear.PlayingCount);
            Assert.AreEqual(Vector3.one, model.localScale, "exactly built");
            Assert.IsTrue(model.gameObject.activeSelf);
            Assert.IsFalse(site.gameObject.activeSelf, "the site is gone");
            Assert.AreEqual(new Vector3(0f, 0f, -3f), site.localPosition, "and put back where it was, for a later cancel");
            Assert.AreEqual(Vector3.one, site.localScale);
        }

        [Test]
        public void SwitchingToLow_MidRise_FinishesAtOnce_AndLowNeverStarts()
        {
            var preferences = new MemoryPreferences();
            var (model, site) = Parts();
            var bursts = new RecordingBursts();
            var appear = new FacilityStructureAppear(Settings(preferences, FacilityEffectsQuality.Medium)) { Bursts = bursts };
            Assert.IsTrue(appear.Play(model, site, Vector3.zero, Vector2.one, 5f));
            appear.Tick(0.05f);
            Assert.IsTrue(appear.IsPlaying(model));

            preferences.Write((int)FacilityEffectsQuality.Low);
            appear.Tick(FacilityStructureAppear.SettingsPollSeconds);
            Assert.IsFalse(appear.IsPlaying(model), "Low finishes it on the next look at the setting");
            Assert.AreEqual(Vector3.one, model.localScale);
            Assert.IsFalse(site.gameObject.activeSelf);
            Assert.AreEqual(0, bursts.Flash, "no flash after the switch");

            var (other, otherSite) = Parts();
            Assert.IsFalse(appear.Play(other, otherSite, Vector3.zero, Vector2.one, 5f), "Low: the caller swaps at once");
            Assert.IsFalse(other.gameObject.activeSelf, "left to the caller");
        }

        [Test]
        public void Tick_WhilePlaying_DoesNotAllocate()
        {
            var (model, site) = Parts();
            var appear = new FacilityStructureAppear(Settings(new MemoryPreferences(), FacilityEffectsQuality.High)) { Bursts = new RecordingBursts() };
            appear.Tick(0.01f);
            Assert.IsTrue(appear.Play(model, site, Vector3.zero, Vector2.one, 5f));
            appear.Tick(0.001f);
            Assert.That(() =>
            {
                for (var i = 0; i < 50; i++)
                    appear.Tick(0.01f);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void MoreThanTheSlots_TheOldestEndsBuilt()
        {
            var appear = new FacilityStructureAppear(Settings(new MemoryPreferences(), FacilityEffectsQuality.High));
            var first = Parts();
            Assert.IsTrue(appear.Play(first.model, first.site, Vector3.zero, Vector2.one, 5f));
            appear.Tick(0.1f);
            for (var i = 1; i < FacilityStructureAppear.MaxPlaying; i++)
            {
                var parts = Parts();
                Assert.IsTrue(appear.Play(parts.model, parts.site, Vector3.zero, Vector2.one, 5f));
            }

            Assert.AreEqual(FacilityStructureAppear.MaxPlaying, appear.PlayingCount);
            var extra = Parts();
            Assert.IsTrue(appear.Play(extra.model, extra.site, Vector3.zero, Vector2.one, 5f));
            Assert.IsFalse(appear.IsPlaying(first.model), "the one furthest along ended");
            Assert.AreEqual(Vector3.one, first.model.localScale);
            Assert.AreEqual(FacilityStructureAppear.MaxPlaying, appear.PlayingCount);
        }

        // ----- In the build mode: only on the transition (needs the editor) -----

        static Dictionary<string, object> Command(int n, Dictionary<string, object> payload)
        {
            return F.Map("idempotencyKey", "appear-key-" + n.ToString("D4") + "-0000-0000-000000000000", "payload", payload);
        }

        static void Run(IFacilityBuildBackend backend, int n, string callable, Dictionary<string, object> payload)
        {
            var ok = false;
            backend.Execute(callable, Command(n, payload), o => ok = o.Ok);
            Assert.IsTrue(ok, callable);
        }

        static string PlaceRamp(FacilityDemoBuildBackend demo, Clock clock)
        {
            string id = null;
            demo.Execute(ClientFacilityCallables.PlaceStructure, Command(1, F.Map("structureType", ClientFacilityVocabulary.ExtraRamp, "ordinal", 1L)), o =>
            {
                Assert.IsTrue(o.Ok, o.DetailsCode);
                Assert.IsTrue(ClientFacilityParser.TryParsePlace(o.Envelope.Result, out var place));
                id = place.StructureId;
            });
            Assert.IsNotNull(id);
            return id;
        }

        static void Finish(FacilityDemoBuildBackend demo, Clock clock, string id)
        {
            clock.Now = Start.AddHours(2);
            Run(demo, 2, ClientFacilityCallables.ClaimStructureCompletion, F.Map("structureId", id));
        }

        FacilityBuildMode BuildMode(FacilityBuildController controller, FacilityEffectsQuality quality, RecordingBursts bursts)
        {
            var item = new GameObject(FacilityBuildMode.ObjectName);
            _made.Add(item);
            var buildMode = item.AddComponent<FacilityBuildMode>();
            buildMode.UseAppear(Settings(new MemoryPreferences(), quality), bursts);
            buildMode.AttachForTests(controller);
            if (buildMode.GhostMaterialInstance != null)
                _made.Add(buildMode.GhostMaterialInstance);
            return buildMode;
        }

        [Test]
        public void ClaimingACompletion_PlaysTheEffectOnce_FromSiteToBuilding()
        {
            var clock = new Clock();
            var demo = new FacilityDemoBuildBackend(() => clock.Now);
            var controller = new FacilityBuildController(demo);
            var bursts = new RecordingBursts();
            var buildMode = BuildMode(controller, FacilityEffectsQuality.High, bursts);
            controller.Refresh();

            var id = PlaceRamp(demo, clock);
            controller.Refresh();
            Assert.IsTrue(buildMode.TryGetStructureParts(id, out var site, out var model));
            Assert.IsTrue(site.activeSelf, "a construction site");
            Assert.IsFalse(model.activeSelf);

            clock.Now = Start.AddHours(2);
            controller.Refresh();
            Assert.IsTrue(site.activeSelf, "finished but not claimed: still a site");
            Assert.AreEqual(0, buildMode.Appear.StartedCount);

            Run(demo, 2, ClientFacilityCallables.ClaimStructureCompletion, F.Map("structureId", id));
            controller.Refresh();
            Assert.AreEqual(1, buildMode.Appear.StartedCount, "the claim's read starts the effect");
            Assert.IsTrue(buildMode.Appear.IsPlaying(model.transform));
            Assert.IsTrue(model.activeSelf);
            Assert.Less(model.transform.localScale.y, 0.1f, "rising from the ground");

            for (var i = 0; i < 60; i++)
                buildMode.Tick(1f / 60f);

            Assert.AreEqual(Vector3.one, model.transform.localScale, "built");
            Assert.IsFalse(site.activeSelf);
            Assert.AreEqual(1, bursts.Dust);
            Assert.AreEqual(1, bursts.Flash);

            controller.Refresh();
            buildMode.Tick(1f / 60f);
            Assert.AreEqual(1, buildMode.Appear.StartedCount, "a later read of the built ramp does not play it again");
        }

        [Test]
        public void AStructureAlreadyBuilt_WhenFirstRead_ShowsBuiltWithoutTheEffect()
        {
            var clock = new Clock();
            var demo = new FacilityDemoBuildBackend(() => clock.Now);
            var id = PlaceRamp(demo, clock);
            Finish(demo, clock, id);

            var controller = new FacilityBuildController(demo);
            var bursts = new RecordingBursts();
            var buildMode = BuildMode(controller, FacilityEffectsQuality.High, bursts);
            controller.Refresh();
            buildMode.Tick(1f / 60f);

            Assert.IsTrue(buildMode.TryGetStructureParts(id, out var site, out var model));
            Assert.IsTrue(model.activeSelf);
            Assert.IsFalse(site.activeSelf);
            Assert.AreEqual(Vector3.one, model.transform.localScale);
            Assert.AreEqual(0, buildMode.Appear.StartedCount, "reloading the facility does not replay it");
            Assert.AreEqual(0, bursts.Dust + bursts.Flash);
        }

        [Test]
        public void OnLowQuality_TheClaimSwapsAtOnce()
        {
            var clock = new Clock();
            var demo = new FacilityDemoBuildBackend(() => clock.Now);
            var controller = new FacilityBuildController(demo);
            var bursts = new RecordingBursts();
            var buildMode = BuildMode(controller, FacilityEffectsQuality.Low, bursts);
            controller.Refresh();
            var id = PlaceRamp(demo, clock);
            controller.Refresh();
            Finish(demo, clock, id);
            controller.Refresh();

            Assert.IsTrue(buildMode.TryGetStructureParts(id, out var site, out var model));
            Assert.IsTrue(model.activeSelf);
            Assert.IsFalse(site.activeSelf);
            Assert.AreEqual(Vector3.one, model.transform.localScale);
            Assert.AreEqual(0, buildMode.Appear.StartedCount);
            Assert.AreEqual(0, bursts.Dust + bursts.Flash);
        }

        [Test]
        public void TheEffect_OnlyScalesTheStructure_ItsDoorKeepsMatchingItsRamp()
        {
            var clock = new Clock();
            var demo = new FacilityDemoBuildBackend(() => clock.Now);
            var controller = new FacilityBuildController(demo);
            var buildMode = BuildMode(controller, FacilityEffectsQuality.High, new RecordingBursts());
            controller.Refresh();
            var id = PlaceRamp(demo, clock);
            controller.Refresh();
            Assert.IsTrue(buildMode.TryGetStructureParts(id, out _, out var model));
            var root = model.transform.parent;
            var rootPosition = root.position;
            var docks = controller.State.Capacity.LoadingDocks;

            Finish(demo, clock, id);
            controller.Refresh();
            Assert.IsTrue(buildMode.Appear.IsPlaying(model.transform));
            var door = model.GetComponentInChildren<FacilityDockDoor>(true);
            Assert.IsNotNull(door, "the new ramp's door");
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            var ramp = FacilityDockDoor.RampAt(routes, door.Door.position);
            Assert.GreaterOrEqual(ramp, 0, "mid-rise the door still stands on its ramp");

            for (var i = 0; i < 60; i++)
            {
                buildMode.Tick(1f / 60f);
                Assert.AreEqual(ramp, FacilityDockDoor.RampAt(routes, door.Door.position), "frame " + i);
                Assert.AreEqual(rootPosition, root.position, "the structure itself never moves");
            }

            Assert.AreEqual(docks + 1, controller.State.Capacity.LoadingDocks, "the dock count comes from the read, not the effect");
        }
    }
}
