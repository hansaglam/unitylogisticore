using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using F = LogistiCore.Tests.FacilityBuildFixtures;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 6 owner findings: (A) an extra ramp counts as a ramp only once its completion is claimed, on the server's
    /// read and on the local demo; (B) signing in while the facility is open switches the build backend and the trucks
    /// from the demo to the player's data; (C) each ramp gauge's anchor is exactly the top centre of its own door.
    /// No backend call is made.
    /// </summary>
    public class FacilityClaimAndSessionTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);

        // ----- A: finished but unclaimed ramps -----

        static Dictionary<string, object> ExtraRamp(string id, long slot, string status, bool xpClaimable)
        {
            var done = status == "completed";
            return F.Map(
                "structureId", id,
                "structureType", "extra_ramp",
                "ordinal", slot - 2,
                "slot", slot,
                "x", 18 + 4 * slot, "y", 9L, "w", 2L, "h", 2L,
                "status", status,
                "placedAt", "2026-12-09T10:00:00.000Z",
                "finishAt", "2026-12-09T10:03:00.000Z",
                "completedAt", done ? "2026-12-09T10:03:00.000Z" : null,
                "xpClaimable", xpClaimable);
        }

        /// <summary>The owner's emulator account: two starter ramps and extra ramp #1 on slot 3 finished, not claimed.</summary>
        static Dictionary<string, object> FinishedUnclaimedState(bool claimed)
        {
            var state = F.ReadyState();
            state["dockSlots"] = F.Items(
                F.DockSlot(1, "fixed"), F.DockSlot(2, "fixed"), F.DockSlot(3, "completed"), F.DockSlot(4, "empty"), F.DockSlot(5, "empty"));
            state["structures"] = F.Items(ExtraRamp(F.RampId, 3, "completed", !claimed));
            // The server's capacity counts the ramp from finishAt (FACILITY_CONTRACT §5.3, §6).
            state["capacity"] = F.Map("loadingDocks", 3L, "queueSlots", 3L, "coldRoom", false);
            state["nextBuilds"] = F.Items(
                F.NextBuild("extra_ramp", 2, 4, "3100000", 900000, 6, F.Map("loadingDocks", 1L, "queueSlots", 1L)),
                F.NextBuild("cold_room", 1, null, "2480000", 1200000, 4, F.Map("coldRoom", 1L)));
            return state;
        }

        [Test]
        public void FinishedUnclaimedRamp_IsNotAUsableRamp_UntilClaimed()
        {
            var unclaimed = F.Parse(FinishedUnclaimedState(false));
            Assert.AreEqual(3, unclaimed.Capacity.LoadingDocks, "the server already counts it");
            Assert.IsTrue(unclaimed.TryGetDockSlot(3, out var slot) && slot.State == ClientFacilityVocabulary.SlotCompleted);
            Assert.IsTrue(unclaimed.IsRampUsable(1) && unclaimed.IsRampUsable(2), "starter ramps");
            Assert.IsFalse(unclaimed.IsRampUsable(3), "finished, not claimed: still a construction site");
            Assert.IsFalse(unclaimed.Structures[0].IsClaimed);
            Assert.AreEqual(2, unclaimed.UsableRampCount);
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(unclaimed), "no gauge, waiting place or truck for ramp 3");

            var claimed = F.Parse(FinishedUnclaimedState(true));
            Assert.IsTrue(claimed.IsRampUsable(3));
            Assert.IsTrue(claimed.Structures[0].IsClaimed);
            Assert.AreEqual(3, claimed.UsableRampCount);
            Assert.AreEqual(3, FacilityTruckLoopDriver.RampCountFor(claimed));
        }

        [Test]
        public void UsableRamps_StopAtTheFirstSlotThatIsNotUsable()
        {
            var state = F.ReadyState();
            state["dockSlots"] = F.Items(
                F.DockSlot(1, "fixed"), F.DockSlot(2, "fixed"), F.DockSlot(3, "completed"), F.DockSlot(4, "completed"), F.DockSlot(5, "under_construction"));
            var claimedFour = new string('d', 64);
            var building = new string('e', 64);
            state["structures"] = F.Items(
                ExtraRamp(F.RampId, 3, "completed", true),
                ExtraRamp(claimedFour, 4, "completed", false),
                ExtraRamp(building, 5, "under_construction", false));
            state["capacity"] = F.Map("loadingDocks", 4L, "queueSlots", 4L, "coldRoom", false);
            var parsed = F.Parse(state);

            Assert.IsFalse(parsed.IsRampUsable(3));
            Assert.IsTrue(parsed.IsRampUsable(4), "claimed");
            Assert.IsFalse(parsed.IsRampUsable(5), "under construction");
            Assert.AreEqual(2, parsed.UsableRampCount, "slots fill in order: slot 3 unclaimed keeps 4 out of the yard too");
            Assert.AreEqual(2, F.Parse(F.ReadyState()).UsableRampCount);
            Assert.AreEqual(0, ClientFacilityState.Empty.UsableRampCount);
        }

        [Test]
        public void Controller_ShowsAFinishedRampBuiltOnlyAfterTheClaim()
        {
            var backend = new FakeFacilityBackend
            {
                ReadReply = () => F.ReadOk(FinishedUnclaimedState(false)),
                CommandReply = (callable, request) => F.CommandOk(F.ClaimResult(F.RampId))
            };
            var controller = new FacilityBuildController(backend);
            Assert.IsTrue(controller.Refresh());

            Assert.IsTrue(controller.IsEffectivelyCompleted(F.RampId), "the countdown is over");
            Assert.IsFalse(controller.IsBuilt(F.RampId), "but the site stays until the claim");
            Assert.IsFalse(controller.IsBuilt("unknown"));

            backend.ReadReply = () => F.ReadOk(FinishedUnclaimedState(true));
            Assert.IsTrue(controller.ClaimCompletion(F.RampId));
            Assert.IsTrue(controller.LastResult.Ok);
            Assert.IsTrue(controller.IsBuilt(F.RampId), "the read after the claim shows it built");
        }

        [Test]
        public void Demo_FinishedRampCountsOnlyAfterItsClaim()
        {
            var now = Start;
            var demo = new FacilityDemoBuildBackend(() => now);
            var controller = new FacilityBuildController(demo);
            controller.Refresh();
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(controller.State));

            var request = ClientValue.CommandRequest(
                "demo-key-0001-0000-0000-000000000000", ClientFacilityRequests.PlacePayload(ClientFacilityVocabulary.ExtraRamp, 1));
            ClientCommandOutcome placed = default;
            demo.Execute(ClientFacilityCallables.PlaceStructure, request, o => placed = o);
            Assert.IsTrue(placed.Ok, placed.DetailsCode);
            Assert.IsTrue(ClientFacilityParser.TryParsePlace(placed.Envelope.Result, out var place));

            now = Start.AddMinutes(3);
            controller.Refresh();
            Assert.AreEqual(3, controller.State.Capacity.LoadingDocks, "the demo counts it like the server");
            Assert.IsFalse(controller.IsBuilt(place.StructureId));
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(controller.State), "not a ramp before the claim");

            Assert.IsTrue(controller.ClaimCompletion(place.StructureId));
            Assert.IsTrue(controller.LastResult.Ok, controller.LastResult.DetailsCode);
            Assert.IsTrue(controller.IsBuilt(place.StructureId));
            Assert.AreEqual(3, FacilityTruckLoopDriver.RampCountFor(controller.State), "a ramp after the claim");
        }

        // ----- B: signing in while the facility is open -----

        /// <summary>Holds every read until the test answers it.</summary>
        sealed class HeldReads : IFacilityBuildBackend
        {
            public readonly List<Action<ClientFacilityReadOutcome>> Pending = new List<Action<ClientFacilityReadOutcome>>();

            public void ReadState(Action<ClientFacilityReadOutcome> completed)
            {
                Pending.Add(completed);
            }

            public void Execute(string callable, IReadOnlyDictionary<string, object> request, Action<ClientCommandOutcome> completed)
            {
                completed(F.CommandFailed(ClientCallableFault.TransportDisabled, ""));
            }
        }

        [Test]
        public void Session_RebindsOnlyWhenTheSessionChanged()
        {
            var ready = false;
            var live = new FakeFacilityBackend { ReadReply = () => F.ReadOk(FinishedUnclaimedState(false)) };
            var demo = new FakeFacilityBackend { ReadReply = () => F.ReadOk(F.ReadyState()) };
            var session = new FacilitySessionBuildBackend(() => ready, () => live, () => demo);

            Assert.IsFalse(session.Rebind(), "nothing chosen yet");
            session.ReadState(_ => { });
            Assert.AreSame(demo, session.Chosen);
            Assert.IsFalse(session.Rebind(), "still signed out");

            ready = true;
            Assert.IsTrue(session.Rebind(), "signed in after the demo was chosen");
            Assert.IsNull(session.Chosen);
            session.ReadState(_ => { });
            Assert.AreSame(live, session.Chosen);
            Assert.IsFalse(session.Rebind());

            ready = false;
            Assert.IsTrue(session.Rebind(), "signed out");
            session.ReadState(_ => { });
            Assert.AreSame(demo, session.Chosen);

            // A live backend that could not be made: the demo stands in, and no rebind loop follows while signed in.
            var noLive = new FacilitySessionBuildBackend(() => true, () => null, () => demo);
            noLive.ReadState(_ => { });
            Assert.AreSame(demo, noLive.Chosen);
            Assert.IsFalse(noLive.Rebind());
        }

        [Test]
        public void Controller_RebindDropsTheDemoAndReadsTheServer()
        {
            var ready = false;
            var live = new FakeFacilityBackend { ReadReply = () => F.ReadOk(FinishedUnclaimedState(false)) };
            var demo = new FacilityDemoBuildBackend(() => Start);
            var controller = new FacilityBuildController(new FacilitySessionBuildBackend(() => ready, () => live, () => demo));
            controller.Refresh();
            Assert.IsTrue(controller.IsDemo);
            Assert.AreEqual(FacilityDemoBuildBackend.CatalogVersion, controller.State.CatalogVersion);
            controller.EnterBuildMode();
            Assert.IsTrue(controller.Select(ClientFacilityVocabulary.ExtraRamp));

            Assert.IsFalse(controller.RebindBackend(), "signed out: nothing changes");
            Assert.AreEqual(0, live.Reads);

            var changes = 0;
            controller.StateChanged += () => changes++;
            ready = true;
            Assert.IsTrue(controller.RebindBackend());
            Assert.IsFalse(controller.IsDemo);
            Assert.AreEqual(1, live.Reads, "one read from the server, no command");
            Assert.AreEqual(0, live.Commands);
            Assert.AreEqual(FacilityReadPhase.Ready, controller.ReadPhase);
            Assert.AreEqual(F.RampId, controller.State.Structures[0].StructureId, "the server's facility, not the demo's");
            Assert.IsFalse(controller.HasGhost, "the demo's ghost is dropped");
            Assert.IsFalse(controller.HasLastResult);
            Assert.Greater(changes, 0);
            Assert.IsFalse(controller.RebindBackend(), "once per change");
        }

        [Test]
        public void Controller_IgnoresAReadThatWasInFlightOnTheOldBackend()
        {
            var ready = false;
            var demo = new HeldReads();
            var live = new HeldReads();
            var controller = new FacilityBuildController(new FacilitySessionBuildBackend(() => ready, () => live, () => demo));
            Assert.IsTrue(controller.Refresh());
            Assert.AreEqual(1, demo.Pending.Count);

            ready = true;
            Assert.IsTrue(controller.RebindBackend());
            Assert.AreEqual(1, live.Pending.Count, "the new backend is read at once");

            demo.Pending[0](F.ReadOk(F.ReadyState()));
            Assert.AreEqual(FacilityReadPhase.Loading, controller.ReadPhase, "the old answer is ignored");
            Assert.IsFalse(controller.State.FacilityReady);

            live.Pending[0](F.ReadOk(FinishedUnclaimedState(false)));
            Assert.AreEqual(FacilityReadPhase.Ready, controller.ReadPhase);
            Assert.AreEqual(1, controller.State.Structures.Length);
        }

        [Test]
        public void Controller_RebindWaitsForTheCommandInFlight()
        {
            var ready = false;
            var live = new FakeFacilityBackend { ReadReply = () => F.ReadOk(F.ReadyState()) };
            var demo = new FakeFacilityBackend { ReadReply = () => F.ReadOk(FinishedUnclaimedState(false)), HoldCommands = true };
            var controller = new FacilityBuildController(new FacilitySessionBuildBackend(() => ready, () => live, () => demo));
            controller.Refresh();
            Assert.IsTrue(controller.ClaimCompletion(F.RampId));
            Assert.IsTrue(controller.IsBusy);

            ready = true;
            Assert.IsFalse(controller.RebindBackend(), "not while a command is in flight");
            Assert.AreEqual(0, live.Reads);

            demo.HeldCommand(F.CommandOk(F.ClaimResult(F.RampId)));
            Assert.IsFalse(controller.IsBusy);
            Assert.AreEqual(1, live.Reads, "rebound once the command finished");
            Assert.AreEqual(0, controller.State.Structures.Length, "the server's facility");
            Assert.AreEqual(1, demo.Commands, "the command was sent once and not again");
        }

        [Test]
        public void Signal_IsRaisedByTheMapReadsAfterAuthChanges()
        {
            var signal = new FacilitySessionSignal();
            Assert.IsFalse(signal.Consume());
            signal.Attach();
            try
            {
                Assert.IsTrue(signal.Consume(), "checks once on attach");
                Assert.IsFalse(signal.Consume());

                MapJobsContractsRead.SignOut();
                Assert.IsTrue(signal.Consume(), "the contracts read reported");
                MapCompanyEconomyRead.SignOut();
                Assert.IsTrue(signal.Consume(), "the economy read (the top bar's) reported");
                MapRoadDeliveriesRead.SignOut();
                Assert.IsTrue(signal.Consume(), "the deliveries read reported");
            }
            finally
            {
                signal.Detach();
            }

            MapJobsContractsRead.SignOut();
            Assert.IsFalse(signal.Consume(), "detached");
        }

        sealed class Store
        {
            public MapJobsSnapshot Snapshot = MapJobsSnapshot.Loading();

            public MapJobsSnapshot Read()
            {
                return Snapshot;
            }
        }

        static MapJobsSnapshot ColdContract()
        {
            var item = new MapJobsItem(
                "contract_ankara_antalya", MapJobContractStatus.Accepted, false, "ankara", "antalya", "lc_dev_general_freight_v1",
                "12", "synthetic_units", "600", "LGC", 2, "", MapJobDeliveryStatus.None, "", "", coldChain: true);
            return new MapJobsSnapshot(MapJobsStatus.Ready, new[] { item }, "", MapJobCategory.Active, false);
        }

        static FacilityLoopTimings Quick()
        {
            return new FacilityLoopTimings(1f, 2, 0.5f, 1f, 0.5f, 1f, 12f, 6f);
        }

        [Test]
        public void Yard_TrucksOnSiteTakeThePlayersContractAfterSignIn()
        {
            var store = new Store();
            var source = new FacilityContractShipmentSource(store.Read, new FakeFacilityContract());
            var yard = new FacilityTruckYard(Quick(), source, 2);
            for (var i = 0; i < 2000 && yard.FocusTruck < 0; i++)
                yard.Step(0.05f);
            Assert.GreaterOrEqual(yard.FocusTruck, 0, "a truck is at a ramp");
            Assert.IsTrue(yard.ActiveShipment.IsDemo, "signed out: demo trucks");
            Assert.AreEqual(0, yard.AdoptBackendShipments(), "no contracts read yet");

            store.Snapshot = ColdContract();
            Assert.AreEqual(1, yard.AdoptBackendShipments(), "one waiting contract, one truck");
            Assert.IsFalse(yard.ActiveShipment.IsDemo, "the card shows the player's contract");
            Assert.AreEqual("contract_ankara_antalya", yard.ActiveShipment.ContractId);
            Assert.IsTrue(yard.ActiveShipment.ColdChain);
            Assert.AreEqual(0, yard.AdoptBackendShipments(), "a contract on site is not handed out twice");

            var onSite = 0;
            for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
            {
                var shipment = yard.TruckShipment(t);
                if (shipment != null && shipment.ContractId == "contract_ankara_antalya")
                    onSite++;
            }

            Assert.AreEqual(1, onSite);

            var demoOnly = new FacilityTruckYard(Quick(), new FakeFacilityContract(), 2);
            demoOnly.Step(1f);
            Assert.AreEqual(0, demoOnly.AdoptBackendShipments(), "only a contract source can adopt");
        }

        // ----- C: the gauge anchor is the top centre of each door -----

        [Test]
        public void DoorAnchor_IsTheTopCentreOfEachSlotsDoor()
        {
            var layout = FacilityPlotLayout.Default;
            var routes = new FacilityYardRoutes(layout);
            for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
            {
                var ramp = FacilityV3Layout.Ramp(slot);
                var centre = layout.RectCenter(ramp);
                var faceZ = centre.z + ramp.H * layout.CellSize * 0.5f;
                var expected = new Vector3(centre.x, layout.Origin.y + FacilityStructureModels.DoorHeight, faceZ - FacilityStructureModels.DoorInset);
                var door = routes.Door(slot - 1);
                Assert.Less(Vector3.Distance(expected, door), 1e-4f, "slot " + slot + ": expected " + expected + " got " + door);
            }

            Assert.AreEqual(FacilityStructureModels.DoorHeight, FacilityStructureModels.GaugeAnchorHeight);
            Assert.AreEqual(FacilityStructureModels.DoorInset, FacilityStructureModels.GaugeAnchorOut);
        }

        /// <summary>The anchor against the built door model itself, for the starter slots and the wing slots 3..5.</summary>
        [Test]
        public void DoorAnchor_MatchesTheDoorModelAtEverySlot()
        {
            var layout = FacilityPlotLayout.Default;
            var routes = new FacilityYardRoutes(layout);
            var roots = new List<GameObject>();
            try
            {
                for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
                {
                    var rect = FacilityV3Layout.Ramp(slot);
                    var root = new GameObject("Ramp " + slot);
                    roots.Add(root);
                    root.transform.position = layout.RectCenter(rect);
                    FacilityStructureModels.BuildRamp(root.transform, layout.CellSize, rect.W, rect.H, new FacilityBuildMaterials());
                    var door = root.transform.Find("Door");
                    Assert.IsNotNull(door, "slot " + slot);
                    var bounds = door.GetComponent<Renderer>().bounds;
                    var topCentre = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                    var anchor = routes.Door(slot - 1);
                    Assert.Less(Vector3.Distance(topCentre, anchor), 1e-3f, "slot " + slot + ": door top " + topCentre + " anchor " + anchor);
                }
            }
            finally
            {
                foreach (var root in roots)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
