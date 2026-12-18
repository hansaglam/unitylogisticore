using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;
using F = LogistiCore.Tests.FacilityBuildFixtures;

namespace LogistiCore.Tests
{
    /// <summary>
    /// FACILITY_CONTRACT §0 v3.1 on the client: the parser's gate, lanes and wings, the local demo build backend (no
    /// session or emulator), the session chooser, and the construction site the UI labels. No backend call is made.
    /// </summary>
    public class FacilityV31BuildTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);

        sealed class Clock
        {
            public DateTime Now = Start;
        }

        static Dictionary<string, object> Command(string key, Dictionary<string, object> payload)
        {
            return F.Map("idempotencyKey", key, "payload", payload);
        }

        static ClientCommandOutcome Run(IFacilityBuildBackend backend, string callable, string key, Dictionary<string, object> payload)
        {
            ClientCommandOutcome outcome = default;
            var calls = 0;
            backend.Execute(callable, Command(key, payload), o =>
            {
                outcome = o;
                calls++;
            });
            Assert.AreEqual(1, calls, "the demo answers at once, exactly once");
            return outcome;
        }

        static ClientFacilityState Read(IFacilityBuildBackend backend)
        {
            ClientFacilityReadOutcome read = default;
            backend.ReadState(o => read = o);
            Assert.AreEqual(ClientCallableFault.None, read.Fault);
            return read.State;
        }

        static string Key(int n)
        {
            return "demo-key-" + n.ToString("D4") + "-0000-0000-000000000000";
        }

        // ----- Parser -----

        [Test]
        public void Parser_ReadsTheGateAndTheWings()
        {
            var state = F.Parse(F.ReadyState());
            Assert.AreEqual(FacilityV3Layout.Gate, state.Gate);
            for (var slot = 1; slot <= 5; slot++)
            {
                Assert.IsTrue(state.TryGetDockSlot(slot, out var dock));
                Assert.AreEqual(slot >= 3, dock.HasWing, "slot " + slot);
                if (FacilityV3Layout.TryGetWing(slot, out var wing))
                    Assert.AreEqual(wing, dock.Wing);
            }
        }

        [Test]
        public void Parser_RefusesAStateWithoutEitherLane()
        {
            foreach (var zone in new[] { "entry_lane", "exit_lane" })
            {
                var raw = F.ReadyState();
                var zones = (List<object>)raw["closedZones"];
                zones.RemoveAll(z => (string)((Dictionary<string, object>)z)["zoneId"] == zone);
                Assert.IsFalse(ClientFacilityParser.TryParseState(raw, F.ServerTime, out _), "without " + zone);
            }
        }

        [Test]
        public void Parser_RefusesAMissingOrMisplacedGate()
        {
            var missing = F.ReadyState();
            missing.Remove("gate");
            Assert.IsFalse(ClientFacilityParser.TryParseState(missing, F.ServerTime, out _), "no gate");

            var inland = F.ReadyState();
            inland["gate"] = F.Rect(5, 19, 1, 4);
            Assert.IsFalse(ClientFacilityParser.TryParseState(inland, F.ServerTime, out _), "the gate is on the plot edge");

            var offLane = F.ReadyState();
            offLane["gate"] = F.Rect(0, 12, 1, 4);
            Assert.IsFalse(ClientFacilityParser.TryParseState(offLane, F.ServerTime, out _), "the gate opens onto both lanes");
        }

        [Test]
        public void Parser_RefusesWingsThatBreakTheRules()
        {
            var fixedWithWing = F.ReadyState();
            DockSlot(fixedWithWing, 1)["wing"] = F.Rect(29, 3, 4, 6);
            Assert.IsFalse(ClientFacilityParser.TryParseState(fixedWithWing, F.ServerTime, out _), "a fixed slot has no wing");

            var missingWing = F.ReadyState();
            DockSlot(missingWing, 3).Remove("wing");
            Assert.IsFalse(ClientFacilityParser.TryParseState(missingWing, F.ServerTime, out _), "the wing key is required");

            var nullWing = F.ReadyState();
            DockSlot(nullWing, 4)["wing"] = null;
            Assert.IsFalse(ClientFacilityParser.TryParseState(nullWing, F.ServerTime, out _), "an extra slot has a wing");

            var onBuilding = F.ReadyState();
            DockSlot(onBuilding, 3)["wing"] = F.Rect(25, 3, 4, 6);
            Assert.IsFalse(ClientFacilityParser.TryParseState(onBuilding, F.ServerTime, out _), "a wing never overlaps the base building");

            var overlapping = F.ReadyState();
            DockSlot(overlapping, 4)["wing"] = F.Rect(31, 3, 4, 6);
            Assert.IsFalse(ClientFacilityParser.TryParseState(overlapping, F.ServerTime, out _), "wings never overlap");
        }

        static Dictionary<string, object> DockSlot(Dictionary<string, object> state, int slot)
        {
            return (Dictionary<string, object>)((List<object>)state["dockSlots"])[slot - 1];
        }

        // ----- Demo backend -----

        [Test]
        public void Demo_StartsInAnkaraWithTwoRampsAndTheOwnersNumbers()
        {
            var demo = new FacilityDemoBuildBackend(() => Start);
            Assert.IsTrue(demo.IsDemo);
            var state = Read(demo);
            Assert.IsTrue(state.FacilityReady);
            Assert.AreEqual(FacilityDemoBuildBackend.CatalogVersion, state.CatalogVersion);
            StringAssert.Contains("demo", state.CatalogVersion, "clearly labelled demo");
            Assert.AreEqual("ankara", state.FacilityCityId);
            Assert.AreEqual(FacilityV3Layout.GridWidth, state.GridWidth);
            Assert.AreEqual(FacilityV3Layout.Building, state.Building);
            Assert.AreEqual(2, state.Capacity.LoadingDocks);
            Assert.AreEqual(0, state.Structures.Length);

            Assert.IsTrue(state.TryGetNextBuild(ClientFacilityVocabulary.ExtraRamp, out var ramp));
            Assert.AreEqual(3, ramp.Slot);
            Assert.AreEqual(3L * 60000L, ramp.DurationMs, "ramp tier 1: 3 minutes");
            Assert.AreEqual(3, ramp.RequiredLevel);
            Assert.IsTrue(state.TryGetNextBuild(ClientFacilityVocabulary.ColdRoom, out var cold));
            Assert.AreEqual(20L * 60000L, cold.DurationMs, "cold room: 20 minutes");
            Assert.AreEqual("2480000", cold.Price, "24,800 LGC");

            Assert.AreEqual(15L * 60000L, FacilityDemoBuildBackend.RampTiers[1].DurationMs);
            Assert.AreEqual(45L * 60000L, FacilityDemoBuildBackend.RampTiers[2].DurationMs);
            Assert.AreEqual(5000, state.CancelRefund.RefundBps, "cancel refunds 50 %");
        }

        [Test]
        public void Demo_PlaceRunsInRealTime_ThenClaimCompletesIt()
        {
            var clock = new Clock();
            var demo = new FacilityDemoBuildBackend(() => clock.Now);
            var balance = demo.BalanceMinor;
            var placed = Run(demo, ClientFacilityCallables.PlaceStructure, Key(1), F.Map("structureType", "extra_ramp", "ordinal", 1L));
            Assert.IsTrue(placed.Ok, placed.DetailsCode);
            Assert.IsTrue(ClientFacilityParser.TryParsePlace(placed.Envelope.Result, out var place));
            Assert.AreEqual(3, place.Slot);
            Assert.AreEqual(FacilityV3Layout.Ramp(3), place.Rect);
            Assert.AreEqual(balance - 1550000L, demo.BalanceMinor);

            var building = Read(demo);
            Assert.IsTrue(building.Construction.Active);
            Assert.AreEqual(180000L, building.Construction.RemainingMs);
            Assert.IsTrue(building.TryGetDockSlot(3, out var slot));
            Assert.AreEqual(ClientFacilityVocabulary.SlotUnderConstruction, slot.State);

            var early = Run(demo, ClientFacilityCallables.ClaimStructureCompletion, Key(2), F.Map("structureId", place.StructureId));
            Assert.AreEqual("CONSTRUCTION_NOT_FINISHED", early.DetailsCode);
            var busy = Run(demo, ClientFacilityCallables.PlaceStructure, Key(3), F.Map("structureType", "cold_room", "ordinal", 1L));
            Assert.AreEqual("FACILITY_QUEUE_BUSY", busy.DetailsCode, "one construction at a time");

            clock.Now = Start.AddMinutes(3);
            var done = Read(demo);
            Assert.IsFalse(done.Construction.Active);
            Assert.AreEqual(3, done.Capacity.LoadingDocks, "the finished ramp docks trucks");
            Assert.IsTrue(done.Structures[0].XpClaimable);

            var claim = Run(demo, ClientFacilityCallables.ClaimStructureCompletion, Key(4), F.Map("structureId", place.StructureId));
            Assert.IsTrue(claim.Ok, claim.DetailsCode);
            Assert.IsFalse(Read(demo).Structures[0].XpClaimable);
            var again = Run(demo, ClientFacilityCallables.ClaimStructureCompletion, Key(5), F.Map("structureId", place.StructureId));
            Assert.IsFalse(again.Ok, "a structure is claimed once");

            Assert.IsTrue(Read(demo).TryGetNextBuild(ClientFacilityVocabulary.ExtraRamp, out var next));
            Assert.AreEqual(4, next.Slot);
            Assert.AreEqual(15L * 60000L, next.DurationMs, "tier 2: 15 minutes");
        }

        [Test]
        public void Demo_CancelRefundsHalf_AndReplaysAKeyOnlyForTheSameIntent()
        {
            var clock = new Clock();
            var demo = new FacilityDemoBuildBackend(() => clock.Now);
            var start = demo.BalanceMinor;
            var place = Run(demo, ClientFacilityCallables.PlaceStructure, Key(1), F.Map("structureType", "cold_room", "ordinal", 1L));
            Assert.IsTrue(place.Ok);
            var replay = Run(demo, ClientFacilityCallables.PlaceStructure, Key(1), F.Map("structureType", "cold_room", "ordinal", 1L));
            Assert.IsTrue(replay.Ok, "same key, same intent: the stored answer");
            Assert.IsTrue(ClientFacilityParser.TryParsePlace(replay.Envelope.Result, out var replayed));
            Assert.AreEqual(start - 2480000L, demo.BalanceMinor, "charged once");
            var conflict = Run(demo, ClientFacilityCallables.PlaceStructure, Key(1), F.Map("structureType", "extra_ramp", "ordinal", 1L));
            Assert.AreEqual("IDEMPOTENCY_CONFLICT", conflict.DetailsCode);

            Assert.IsTrue(ClientFacilityParser.TryParsePlace(place.Envelope.Result, out var placed));
            Assert.AreEqual(placed.StructureId, replayed.StructureId);
            clock.Now = Start.AddMinutes(5);
            var cancel = Run(demo, ClientFacilityCallables.CancelConstruction, Key(2), F.Map("structureId", placed.StructureId));
            Assert.IsTrue(cancel.Ok, cancel.DetailsCode);
            Assert.IsTrue(ClientFacilityParser.TryParseCancel(cancel.Envelope.Result, out var cancelled));
            Assert.AreEqual(5000, cancelled.RefundBps);
            Assert.AreEqual(start - 1240000L, demo.BalanceMinor, "half of 24,800 LGC back");
            var state = Read(demo);
            Assert.AreEqual(0, state.Structures.Length);
            Assert.IsFalse(state.Construction.Active);
        }

        // ----- Session chooser -----

        [Test]
        public void Session_PicksTheDemoWithoutASessionAndKeepsItsChoice()
        {
            var ready = false;
            var liveMade = 0;
            var demoMade = 0;
            var backend = new FacilitySessionBuildBackend(
                () => ready,
                () =>
                {
                    liveMade++;
                    return new FacilityDemoBuildBackend(() => Start);
                },
                () =>
                {
                    demoMade++;
                    return new FacilityDemoBuildBackend(() => Start);
                });
            Assert.IsTrue(backend.IsDemo, "no session: the demo, predicted before any call");
            Assert.IsNull(backend.Chosen);

            Read(backend);
            Assert.AreEqual(1, demoMade);
            Assert.AreEqual(0, liveMade);
            ready = true;
            Read(backend);
            Assert.AreEqual(1, demoMade, "chosen once");
            Assert.AreEqual(0, liveMade, "a session that appears later does not swap the facility under the player");
            Assert.IsTrue(backend.IsDemo);

            var controller = new FacilityBuildController(backend);
            Assert.IsTrue(controller.IsDemo);
            Assert.IsTrue(new FacilityBuildPanelAdapter(controller).IsDemo);
        }

        [Test]
        public void Session_PicksTheLiveBackendWhenASessionIsReady()
        {
            var live = new FacilityDemoBuildBackend(() => Start);
            var backend = new FacilitySessionBuildBackend(() => true, () => live, () => throw new InvalidOperationException("no demo"));
            Assert.IsFalse(backend.IsDemo);
            Read(backend);
            Assert.AreSame(live, backend.Chosen);
        }

        // ----- Construction site -----

        [Test]
        public void Controller_ReportsTheConstructionSiteForTheLabel()
        {
            var clock = new Clock();
            var demo = new FacilityDemoBuildBackend(() => clock.Now);
            var controller = new FacilityBuildController(demo);
            controller.Refresh();
            Assert.IsFalse(controller.TryGetConstructionSite(out _, out _, out _, out _), "nothing is being built");

            controller.EnterBuildMode();
            Assert.IsTrue(controller.Select(ClientFacilityVocabulary.ExtraRamp));
            Assert.AreEqual(FacilityV3Layout.Ramp(3), controller.GhostRect, "the ghost sits on the assigned slot");
            Assert.IsTrue(controller.GhostValid);
            Assert.IsTrue(controller.Confirm());
            controller.Refresh();

            Assert.IsTrue(controller.TryGetConstructionSite(out var site, out var anchor, out var progress, out var remaining));
            Assert.IsTrue(FacilityV3Layout.TryGetWing(3, out var wing));
            Assert.AreEqual(new ClientFacilityRect(29, 3, 4, 8), site, "the ramp and its wing");
            var layout = FacilityPlotLayout.Default;
            var center = layout.RectCenter(site);
            Assert.AreEqual(center.x, anchor.x, 1e-4f);
            Assert.AreEqual(center.z, anchor.z, 1e-4f);
            Assert.Greater(anchor.y, FacilityStructureModels.WingHeight, "above the wing's roof");
            Assert.AreEqual(0f, progress, 1e-4f);
            Assert.AreEqual(180000L, remaining);

            controller.Tick(90f);
            Assert.IsTrue(controller.TryGetConstructionSite(out _, out _, out progress, out remaining));
            Assert.AreEqual(0.5f, progress, 0.01f);
            Assert.AreEqual(90000L, remaining, 50L);

            var adapter = new FacilityBuildPanelAdapter(controller);
            Assert.IsTrue(adapter.TryGetConstructionAnchor(out var adapterAnchor));
            Assert.AreEqual(anchor, adapterAnchor);
            Assert.AreEqual(0.5f, adapter.ConstructionProgress, 0.01f);
            Assert.AreEqual(90000L, adapter.ConstructionRemainingMs, 50L);
            Assert.IsTrue(adapter.IsDemo);

            // Through the UI's build source interface (default members overridden by the adapter).
            LogistiCore.UI.IFacilityBuildSource source = adapter;
            Assert.IsTrue(source.TryGetConstructionAnchor(out var sourceAnchor));
            Assert.AreEqual(anchor, sourceAnchor);
            Assert.AreEqual(0.5f, source.ConstructionProgress, 0.01f);
        }

        [Test]
        public void PanelFlow_WithoutASession_RunsAWholeRampBuildOnTheDemoBackend()
        {
            // What FacilityShell binds when the scene has build mode: the adapter over build mode's controller, whose
            // session backend falls back to the local demo without a session or emulator.
            var clock = new Clock();
            var liveMade = 0;
            var backend = new FacilitySessionBuildBackend(
                () => false,
                () =>
                {
                    liveMade++;
                    return null;
                },
                () => new FacilityDemoBuildBackend(() => clock.Now));
            var controller = new FacilityBuildController(backend);
            LogistiCore.UI.IFacilityBuildSource source = new FacilityBuildPanelAdapter(controller);
            Assert.IsTrue(source.IsDemo, "Demo before the first read");
            controller.Refresh();
            Assert.IsTrue(source.IsReady, "the demo facility is ready at once");
            Assert.IsTrue(source.IsDemo, "the cards are marked Demo");
            Assert.AreEqual(0, liveMade, "no backend is ever made");
            Assert.AreEqual(2, source.OptionCount);
            var ramp = source.GetOption(0);
            Assert.AreEqual(ClientFacilityVocabulary.ExtraRamp, ramp.StructureType);
            Assert.AreEqual(180000L, ramp.DurationMs);
            Assert.IsFalse(source.TryGetConstructionAnchor(out _));
            Assert.AreEqual(0f, source.ConstructionProgress);

            source.BeginPlacement(ClientFacilityVocabulary.ExtraRamp);
            Assert.AreEqual(LogistiCore.UI.FacilityPlacementValidity.Valid, source.PlacementValidity);
            var results = new List<LogistiCore.UI.FacilityBuildResult>();
            source.Place(results.Add);
            Assert.AreEqual(1, results.Count);
            Assert.IsTrue(results[0].Ok, results[0].ErrorCode);

            Assert.IsTrue(source.TryGetConstruction(out var construction));
            Assert.AreEqual(ClientFacilityVocabulary.ExtraRamp, construction.StructureType);
            Assert.AreEqual(180000L, construction.RemainingMs, "a real-time 3 minute construction");
            Assert.IsTrue(source.TryGetConstructionAnchor(out var anchor), "the HUD hangs its label here");
            Assert.Greater(anchor.y, 0f);
            Assert.AreEqual(0f, source.ConstructionProgress, 1e-4f);

            controller.Tick(120f);
            Assert.AreEqual(2f / 3f, source.ConstructionProgress, 0.01f);
            Assert.IsTrue(source.TryGetConstruction(out construction));
            Assert.AreEqual(60000L, construction.RemainingMs, 50L);

            // Three minutes later on the device clock the demo has finished it; the reward is claimed locally.
            clock.Now = Start.AddMinutes(3);
            controller.Tick(61f);
            controller.Refresh();
            Assert.IsTrue(source.TryGetConstruction(out construction));
            Assert.IsTrue(construction.Claimable);
            results.Clear();
            source.ClaimCompletion(results.Add);
            Assert.IsTrue(results[0].Ok, results[0].ErrorCode);
            Assert.IsFalse(source.TryGetConstructionAnchor(out _));
            Assert.AreEqual(3, controller.State.Capacity.LoadingDocks, "the third ramp docks trucks");
        }

        [Test]
        public void ColdRoomSite_IsItsOwnSlot()
        {
            var state = F.Parse(F.ReadyState());
            var cold = new ClientFacilityStructure(
                F.ColdRoomId, ClientFacilityVocabulary.ColdRoom, 1, 0, FacilityV3Layout.ColdRoomSlot,
                ClientFacilityVocabulary.UnderConstruction, "", "", "", false);
            Assert.AreEqual(FacilityV3Layout.ColdRoomSlot, FacilityBuildController.SiteRect(state, cold));
        }

        // ----- Models -----

        [Test]
        public void Ghost_IsTheStructureOnItsSlot_InATransparentMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                Assert.Ignore("URP Unlit is not loaded");
            var material = new Material(shader);
            var root = new GameObject("GhostTest").transform;
            try
            {
                FacilityBuildMaterials.MakeTransparent(material);
                Assert.IsTrue(FacilityBuildMaterials.IsTransparent(material));
                Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, material.renderQueue);

                var layout = FacilityPlotLayout.Default;
                var ramp = FacilityV3Layout.Ramp(3);
                FacilityV3Layout.TryGetWing(3, out var wing);
                var offset = layout.RectCenter(wing) - layout.RectCenter(ramp);
                var renderers = FacilityStructureModels.BuildGhost(
                    ClientFacilityVocabulary.ExtraRamp, root, layout.CellSize, ramp.W, ramp.H, true, offset, wing.W, wing.H, material);
                Assert.AreEqual(2, renderers.Length, "the dock and its wing");
                foreach (var renderer in renderers)
                    Assert.AreSame(material, renderer.sharedMaterial);
                Assert.IsNotNull(root.Find("Wing"));
                Assert.Less(Vector3.Distance(offset, root.Find("Wing").localPosition), 1e-4f);

                var cold = new GameObject("Cold").transform;
                cold.SetParent(root, false);
                var coldRenderers = FacilityStructureModels.BuildGhost(
                    ClientFacilityVocabulary.ColdRoom, cold, layout.CellSize, 4, 6, false, Vector3.zero, 0, 0, material);
                Assert.AreEqual(1, coldRenderers.Length);
                Assert.AreEqual(FacilityStructureModels.ColdRoomHeight, coldRenderers[0].transform.localScale.y, 1e-4f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root.gameObject);
                UnityEngine.Object.DestroyImmediate(material);
            }
        }

        /// <summary>
        /// Visual identity step 7: inside the scaffold a wall rises with the backend's construction progress. Nothing
        /// shows before the first course; at 50 % it is half as tall, standing on the foundation; at 100 % it is whole.
        /// </summary>
        [Test]
        public void ConstructionSite_WallRisesWithTheProgress()
        {
            var root = new GameObject("RiseTest").transform;
            try
            {
                FacilityStructureModels.BuildConstructionSite(root, 2f, 4, 8, new FacilityBuildMaterials());
                var rise = root.Find(FacilityStructureModels.RiseName);
                Assert.IsNotNull(rise, "the rising wall");
                Assert.IsNull(rise.GetComponent<Collider>());

                FacilityStructureModels.PoseRise(rise, 0f);
                Assert.IsFalse(rise.gameObject.activeSelf, "nothing built yet");
                FacilityStructureModels.PoseRise(rise, 0.5f);
                Assert.IsTrue(rise.gameObject.activeSelf);
                Assert.AreEqual(FacilityStructureModels.RiseHeight * 0.5f, rise.localScale.y, 1e-4f);
                Assert.AreEqual(FacilityStructureModels.FoundationTop, rise.localPosition.y - rise.localScale.y * 0.5f, 1e-4f, "stands on the foundation");
                FacilityStructureModels.PoseRise(rise, 1.4f);
                Assert.AreEqual(FacilityStructureModels.RiseHeight, rise.localScale.y, 1e-4f, "never past whole");
                Assert.Less(FacilityStructureModels.FoundationTop + FacilityStructureModels.RiseHeight, FacilityStructureModels.ScaffoldHeight, "under the scaffold's top rail");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root.gameObject);
            }
        }

        /// <summary>
        /// Visual identity step 7: a just-placed site comes down onto its place and settles in about 0.3 s, easing out;
        /// one long frame does not swallow the movement, and it ends exactly in place.
        /// </summary>
        [Test]
        public void PlacedSite_SettlesInAboutAThirdOfASecond()
        {
            var host = new GameObject("SettleHost");
            var site = new GameObject("Site").transform;
            try
            {
                site.position = new Vector3(3f, 0f, -2f);
                var mode = host.AddComponent<FacilityBuildMode>();
                mode.BeginSettle(site);
                Assert.IsTrue(mode.Settling);
                Assert.AreEqual(FacilityBuildMode.SettleLift, site.position.y, 1e-4f, "starts a little above its place");
                Assert.Greater(site.localScale.x, 1f);

                mode.StepSettle(1f);
                Assert.IsTrue(mode.Settling, "one long frame moves it one step only");
                var steps = 1;
                var last = site.position.y;
                while (mode.Settling && steps < 100)
                {
                    mode.StepSettle(1f / 60f);
                    steps++;
                    Assert.LessOrEqual(site.position.y, last + 1e-5f, "only ever comes down");
                    last = site.position.y;
                }

                Assert.IsFalse(mode.Settling);
                var seconds = FacilityBuildMode.SettleMaxStep + (steps - 1) / 60f;
                Assert.AreEqual(FacilityBuildMode.SettleSeconds, seconds, 1f / 30f, "about 0.3 s");
                Assert.AreEqual(new Vector3(3f, 0f, -2f), site.position, "in place");
                Assert.AreEqual(Vector3.one, site.localScale);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(site.gameObject);
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ConstructionSite_HasScaffoldBarriersAndTape()
        {
            var root = new GameObject("SiteTest").transform;
            try
            {
                FacilityStructureModels.BuildConstructionSite(root, 2f, 4, 8, new FacilityBuildMaterials());
                Assert.IsNotNull(root.Find("Foundation"));
                Assert.IsNotNull(root.Find("PostA"), "scaffold");
                Assert.IsNotNull(root.Find("Barrier0"), "barriers");
                Assert.IsNotNull(root.Find("TapeNorth"), "construction tape");
                Assert.Less(root.childCount, 40, "low poly");
                foreach (Transform child in root)
                    Assert.IsNull(child.GetComponent<Collider>(), child.name);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root.gameObject);
            }
        }
    }
}
