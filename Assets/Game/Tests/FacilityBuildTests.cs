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
    /// Build mode without a scene: plot cell ↔ world mapping, the green/red ghost preview, and the controller's
    /// command flow against a fake backend (one command per action, no retry, error codes surfaced).
    /// </summary>
    public sealed class FacilityBuildTests
    {
        // ----- Cell <-> world mapping -----

        [Test]
        public void Layout_RoundTripsEveryCell()
        {
            var layout = FacilityPlotLayout.Default;
            for (var y = 0; y < FacilityV3Layout.GridHeight; y++)
            {
                for (var x = 0; x < FacilityV3Layout.GridWidth; x++)
                {
                    var world = layout.CellCenter(x, y);
                    Assert.AreEqual(new Vector2Int(x, y), layout.WorldToCell(world), "cell " + x + "," + y);
                    var plot = layout.WorldToPlot(world);
                    Assert.AreEqual(x + 0.5f, plot.x, 1e-4f);
                    Assert.AreEqual(y + 0.5f, plot.y, 1e-4f);
                }
            }
        }

        [Test]
        public void Layout_AxesAndExtents()
        {
            var layout = FacilityPlotLayout.Default;
            AssertNear(new Vector3(-45f, 0f, 23f), layout.CellCenter(0, 0));
            // Backend +x runs along world +X (east), backend +y along world -Z (south).
            AssertNear(new Vector3(-43f, 0f, 23f), layout.CellCenter(1, 0));
            AssertNear(new Vector3(-45f, 0f, 21f), layout.CellCenter(0, 1));
            AssertNear(new Vector3(-46f, 0f, 24f), layout.GridPoint(0, 0));
            AssertNear(new Vector3(46f, 0f, -24f), layout.GridPoint(46, 24));

            var plot = new ClientFacilityRect(0, 0, 46, 24);
            layout.RectWorldBounds(plot, out var min, out var max);
            Assert.AreEqual(new Vector2(-46f, -24f), min);
            Assert.AreEqual(new Vector2(46f, 24f), max);
        }

        [Test]
        public void Layout_BuildingIsTwentyFourBySixteenMetresWithTheDockFaceSouth()
        {
            var layout = FacilityPlotLayout.Default;
            var building = FacilityV3Layout.Building;
            AssertNear(new Vector3(0f, 0f, 14f), layout.RectCenter(building));
            AssertNear(new Vector3(24f, 0f, 16f), layout.RectWorldSize(building));

            // Every ramp sits against the dock face (Z = 6), 8 m apart, and its bay runs south to the entry lane (Z = -14).
            for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
            {
                layout.RectWorldBounds(FacilityV3Layout.Ramp(slot), out var rampMin, out var rampMax);
                Assert.AreEqual(6f, rampMax.y, 1e-4f, "ramp " + slot);
                if (slot > 1)
                {
                    layout.RectWorldBounds(FacilityV3Layout.Ramp(slot - 1), out var westMin, out _);
                    Assert.AreEqual(8f, rampMin.x - westMin.x, 1e-4f, "ramp pitch 4 cells");
                }

                layout.RectWorldBounds(FacilityV3Layout.Bay(slot), out var bayMin, out var bayMax);
                Assert.AreEqual(rampMin.y, bayMax.y, 1e-4f, "bay " + slot + " starts at the ramp edge");
                Assert.AreEqual(-14f, bayMin.y, 1e-4f, "bay " + slot + " opens to the entry lane");
            }

            // Slots 1 and 2 are on the base building; slots 3..5 each come with a wing east of it.
            layout.RectWorldBounds(building, out var buildingMin, out var buildingMax);
            for (var slot = 1; slot <= 2; slot++)
            {
                layout.RectWorldBounds(FacilityV3Layout.Ramp(slot), out var rampMin, out var rampMax);
                Assert.IsTrue(rampMin.x >= buildingMin.x && rampMax.x <= buildingMax.x, "slot " + slot + " on the base building");
            }

            for (var slot = 3; slot <= 5; slot++)
            {
                Assert.IsTrue(FacilityV3Layout.TryGetWing(slot, out var wing));
                layout.RectWorldBounds(wing, out var wingMin, out var wingMax);
                layout.RectWorldBounds(FacilityV3Layout.Ramp(slot), out var rampMin, out var rampMax);
                Assert.GreaterOrEqual(wingMin.x, buildingMax.x, "slot " + slot + "'s wing grows the building east");
                Assert.IsTrue(rampMin.x >= wingMin.x && rampMax.x <= wingMax.x, "slot " + slot + "'s ramp sits on its wing");
                Assert.AreEqual(rampMax.y, wingMin.y, 1e-4f, "the wing's south wall is the dock face");
            }

            layout.RectWorldBounds(FacilityV3Layout.EntryLane, out var laneMin, out var laneMax);
            Assert.AreEqual(new Vector2(-46f, -18f), laneMin);
            Assert.AreEqual(new Vector2(44f, -14f), laneMax);
            layout.RectWorldBounds(FacilityV3Layout.ExitLane, out var exitMin, out var exitMax);
            Assert.AreEqual(new Vector2(-46f, -22f), exitMin);
            Assert.AreEqual(new Vector2(44f, -18f), exitMax);
            layout.RectWorldBounds(FacilityV3Layout.Gate, out var gateMin, out var gateMax);
            Assert.AreEqual(-46f, gateMin.x, 1e-4f, "the lanes end at the gate on the west edge");
            Assert.AreEqual(exitMin.y, gateMin.y, 1e-4f);
            Assert.AreEqual(laneMax.y, gateMax.y, 1e-4f);
        }

        [Test]
        public void Layout_MatchesTheContractCells()
        {
            // FACILITY_CONTRACT §0.3 table, cell for cell.
            Assert.AreEqual(new ClientFacilityRect(17, 1, 12, 8), FacilityV3Layout.Building);
            Assert.AreEqual(new ClientFacilityRect(13, 2, 4, 6), FacilityV3Layout.ColdRoomSlot);
            Assert.AreEqual(new ClientFacilityRect(0, 19, 1, 4), FacilityV3Layout.Gate);
            Assert.AreEqual(new ClientFacilityRect(0, 19, 45, 2), FacilityV3Layout.EntryLane);
            Assert.AreEqual(new ClientFacilityRect(0, 21, 45, 2), FacilityV3Layout.ExitLane);
            Assert.AreEqual(new ClientFacilityRect(20, 11, 25, 8), FacilityV3Layout.DockApron);
            Assert.AreEqual(new ClientFacilityRect(2, 11, 18, 8), FacilityV3Layout.WaitingYard);
            var ramps = new[] { 22, 26, 30, 34, 38 };
            var waits = new[] { 18, 14, 10, 6, 2 };
            for (var i = 0; i < 5; i++)
            {
                Assert.AreEqual(new ClientFacilityRect(ramps[i], 9, 2, 2), FacilityV3Layout.Ramp(i + 1));
                Assert.AreEqual(new ClientFacilityRect(ramps[i], 11, 2, 8), FacilityV3Layout.Bay(i + 1));
                Assert.AreEqual(new ClientFacilityRect(waits[i], 11, 2, 8), FacilityV3Layout.Waiting(i + 1));
                Assert.AreEqual(i < 2, FacilityV3Layout.IsFixedSlot(i + 1));
                Assert.AreEqual(i >= 2, FacilityV3Layout.TryGetWing(i + 1, out var wing));
                if (i >= 2)
                    Assert.AreEqual(new ClientFacilityRect(29 + 4 * (i - 2), 3, 4, 6), wing);
            }

            // The read of the contract's sample state carries the same geometry.
            var state = F.Parse(F.ReadyState());
            Assert.AreEqual(FacilityV3Layout.GridWidth, state.GridWidth);
            Assert.AreEqual(FacilityV3Layout.GridHeight, state.GridHeight);
            Assert.AreEqual(FacilityV3Layout.Building, state.Building);
            Assert.AreEqual(FacilityV3Layout.ColdRoomSlot, state.ColdRoomSlot.Rect);
            for (var i = 0; i < 5; i++)
            {
                Assert.AreEqual(i + 1, state.DockSlots[i].Slot, "slots in order");
                Assert.AreEqual(FacilityV3Layout.Ramp(i + 1), state.DockSlots[i].Ramp);
                Assert.AreEqual(FacilityV3Layout.Bay(i + 1), state.DockSlots[i].Bay);
                Assert.AreEqual(FacilityV3Layout.Waiting(i + 1), state.DockSlots[i].Waiting);
            }

            var zones = FacilityV3Layout.ClosedZones();
            Assert.AreEqual(zones.Length, state.ClosedZones.Length);
            for (var i = 0; i < zones.Length; i++)
            {
                Assert.AreEqual(zones[i].ZoneId, state.ClosedZones[i].ZoneId);
                Assert.AreEqual(zones[i].Rect, state.ClosedZones[i].Rect);
            }
        }

        [Test]
        public void Layout_NothingBuildableTouchesAClosedZone()
        {
            var zones = FacilityV3Layout.ClosedZones();
            for (var z = 0; z < zones.Length; z++)
            {
                Assert.IsFalse(zones[z].Rect.Overlaps(FacilityV3Layout.Building), zones[z].ZoneId);
                Assert.IsFalse(zones[z].Rect.Overlaps(FacilityV3Layout.ColdRoomSlot), zones[z].ZoneId);
                for (var slot = 1; slot <= 5; slot++)
                    Assert.IsFalse(zones[z].Rect.Overlaps(FacilityV3Layout.Ramp(slot)), zones[z].ZoneId + " ramp " + slot);
            }

            for (var slot = 1; slot <= 5; slot++)
            {
                Assert.IsTrue(FacilityV3Layout.DockApron.Contains(FacilityV3Layout.Bay(slot)));
                Assert.IsTrue(FacilityV3Layout.WaitingYard.Contains(FacilityV3Layout.Waiting(slot)));
            }
        }

        [Test]
        public void PlotMeshes_BuildGridLinesAndZones()
        {
            var mesh = new Mesh();
            try
            {
                FacilityPlotMeshes.FillGridLines(mesh, FacilityPlotLayout.Default, 46, 24, 0.1f, 0.02f);
                Assert.AreEqual(FacilityPlotMeshes.GridLineCount(46, 24) * 4, mesh.vertexCount);
                var bounds = mesh.bounds;
                Assert.AreEqual(-46f, bounds.min.x, 0.1f);
                Assert.AreEqual(46f, bounds.max.x, 0.1f);
                Assert.AreEqual(-24f, bounds.min.z, 0.1f);
                Assert.AreEqual(24f, bounds.max.z, 0.1f);

                var closed = F.Parse(F.ReadyState()).ClosedZones;
                var rects = new ClientFacilityRect[closed.Length];
                for (var i = 0; i < closed.Length; i++)
                    rects[i] = closed[i].Rect;
                FacilityPlotMeshes.FillRects(mesh, FacilityPlotLayout.Default, rects, 0.1f, 0.02f);
                Assert.AreEqual(rects.Length * 4, mesh.vertexCount);
                Assert.Greater(mesh.normals[0].y, 0.9f, "zone quads face up");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        // ----- Ghost preview -----

        [Test]
        public void Preview_GreenOnlyOnTheAssignedPlace()
        {
            var state = F.Parse(F.ReadyState());
            Assert.IsTrue(state.TryGetNextBuild("extra_ramp", out var ramp));
            Assert.IsTrue(state.TryGetTarget(ramp, out var rampTarget));
            Assert.AreEqual(FacilityV3Layout.Ramp(3), rampTarget, "the first extra ramp goes into slot 3");
            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(state, "extra_ramp", R(30, 9, 2, 2)));
            Assert.AreEqual(FacilityPlacementVerdict.OutsideSlot, Preview(state, "extra_ramp", R(34, 9, 2, 2)), "slot 4 is not next");
            Assert.AreEqual(FacilityPlacementVerdict.Occupied, Preview(state, "extra_ramp", R(22, 9, 2, 2)), "a starter ramp");
            Assert.AreEqual(FacilityPlacementVerdict.Occupied, Preview(state, "extra_ramp", R(20, 5, 2, 2)), "the building");
            Assert.AreEqual(FacilityPlacementVerdict.ClosedZone, Preview(state, "extra_ramp", R(30, 11, 2, 2)), "the dock apron");
            Assert.AreEqual(FacilityPlacementVerdict.OutOfBounds, Preview(state, "extra_ramp", R(45, 0, 2, 2)));

            Assert.IsTrue(state.TryGetNextBuild("cold_room", out var cold));
            Assert.AreEqual(0, cold.Slot);
            Assert.IsTrue(state.TryGetTarget(cold, out var coldTarget));
            Assert.AreEqual(FacilityV3Layout.ColdRoomSlot, coldTarget);
            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(state, "cold_room", R(13, 2, 4, 6)));
            Assert.AreEqual(FacilityPlacementVerdict.OutsideSlot, Preview(state, "cold_room", R(12, 2, 4, 6)));

            Assert.AreEqual(FacilityPlacementVerdict.UnknownType, Preview(state, "waiting_area", R(19, 0, 4, 3)), "removed type");
            Assert.AreEqual(FacilityPlacementVerdict.UnknownType, Preview(state, "storage_section", R(0, 0, 4, 4)), "removed type");
            Assert.AreEqual(FacilityPlacementVerdict.NoFacility, Preview(ClientFacilityState.Empty, "extra_ramp", R(30, 9, 2, 2)));
            Assert.AreEqual(FacilityPlacementVerdict.NoFacility, Preview(null, "extra_ramp", R(30, 9, 2, 2)));
        }

        [Test]
        public void Preview_TheEntryAndExitLanesAreNeverValid()
        {
            var state = F.Parse(F.ReadyState());
            for (var x = 0; x < 46; x++)
            {
                for (var y = 18; y < 23; y++)
                {
                    // Any footprint that touches lane rows 19..22, whatever its size, for both types, queue or not.
                    var small = R(Mathf.Min(x, 44), y, 2, 2);
                    var cold = R(Mathf.Min(x, 42), Mathf.Min(y, 18), 4, 6);
                    foreach (var busy in new[] { false, true })
                    {
                        Assert.AreEqual(FacilityPlacementVerdict.ClosedZone,
                            FacilityPlacementPreview.Evaluate(state, "extra_ramp", small, busy), small.ToString());
                        if (cold.YMax > 19)
                            Assert.AreEqual(FacilityPlacementVerdict.ClosedZone,
                                FacilityPlacementPreview.Evaluate(state, "cold_room", cold, busy), cold.ToString());
                    }
                }
            }

            Assert.IsTrue(FacilityPlacementPreview.IsClosed(state, FacilityV3Layout.EntryLane));
            Assert.IsTrue(FacilityPlacementPreview.IsClosed(state, FacilityV3Layout.ExitLane));
            Assert.IsFalse(FacilityPlacementPreview.IsClosed(state, FacilityV3Layout.Ramp(3)));
        }

        [Test]
        public void Preview_PlacedStructuresQueueLocksAndLimits()
        {
            var building = F.Parse(F.BuildingState());
            Assert.IsTrue(building.TryGetNextBuild("extra_ramp", out var ramp));
            Assert.AreEqual(4, ramp.Slot, "slot 3 is taken by the ramp under construction");
            Assert.AreEqual(FacilityPlacementVerdict.Occupied, Preview(building, "extra_ramp", R(30, 9, 2, 2)), "under construction still occupies");
            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(building, "extra_ramp", R(34, 9, 2, 2)));
            Assert.AreEqual(FacilityPlacementVerdict.QueueBusy,
                FacilityPlacementPreview.Evaluate(building, "extra_ramp", R(34, 9, 2, 2), true));
            Assert.AreEqual(FacilityPlacementVerdict.LimitReached, Preview(building, "cold_room", R(13, 2, 4, 6)), "one cold room only");

            var locked = F.ReadyState();
            Row(locked, 1)["locked"] = true;
            Assert.AreEqual(FacilityPlacementVerdict.Locked, Preview(F.Parse(locked), "cold_room", R(13, 2, 4, 6)));
        }

        // ----- Controller -----

        [Test]
        public void Controller_SelectSnapsTheGhostToTheAssignedPlace()
        {
            var backend = Backend(F.ReadyState());
            var controller = Loaded(backend);
            var ghostEvents = 0;
            controller.GhostChanged += () => ghostEvents++;

            Assert.IsFalse(controller.Select("extra_ramp"), "selection needs build mode");
            controller.EnterBuildMode();
            Assert.IsTrue(controller.Select("extra_ramp"));
            Assert.AreEqual(new Vector2Int(30, 9), controller.GhostAnchor);
            Assert.AreEqual(FacilityV3Layout.Ramp(3), controller.GhostRect);
            Assert.IsTrue(controller.GhostValid);
            Assert.Greater(ghostEvents, 0);

            Assert.IsTrue(controller.Select("cold_room"));
            Assert.AreEqual(FacilityV3Layout.ColdRoomSlot, controller.GhostRect);
            Assert.IsTrue(controller.GhostValid);

            // Drag far outside: the anchor clamps so the footprint stays on the plot, and lands on closed zones.
            Assert.IsTrue(controller.MoveGhostCenterTo(new Vector2(40f, 40f)));
            Assert.AreEqual(new Vector2Int(38, 18), controller.GhostAnchor);
            Assert.AreEqual(FacilityPlacementVerdict.ClosedZone, controller.GhostVerdict);
            Assert.IsFalse(controller.MoveGhostCenterTo(new Vector2(40f, 40f)), "no move, no event");
            Assert.IsTrue(controller.MoveGhostCenterTo(new Vector2(15f, 20f)));
            Assert.AreEqual(FacilityPlacementVerdict.ClosedZone, controller.GhostVerdict, "the lanes");
            Assert.IsFalse(controller.GhostValid);
            Assert.IsTrue(controller.SnapGhostToTarget());
            Assert.IsTrue(controller.GhostValid);

            controller.ExitBuildMode();
            Assert.IsFalse(controller.HasGhost);
            Assert.AreEqual("", controller.Selection);
            Assert.AreEqual(0, backend.Commands, "moving the ghost never talks to the server");
        }

        [Test]
        public void Controller_GhostFollowsTheNextSlotAfterARead()
        {
            var ready = true;
            var backend = new FakeFacilityBackend
            {
                ReadReply = () => F.ReadOk(ready ? F.ReadyState() : F.BuildingState())
            };
            var controller = Loaded(backend);
            controller.EnterBuildMode();
            controller.Select("extra_ramp");
            Assert.AreEqual(FacilityV3Layout.Ramp(3), controller.GhostRect);

            ready = false;
            controller.Refresh();
            Assert.AreEqual(FacilityV3Layout.Ramp(4), controller.GhostRect);
            Assert.AreEqual(FacilityPlacementVerdict.QueueBusy, controller.GhostVerdict);
        }

        [Test]
        public void Controller_ConfirmSendsExactlyOnePlaceIntentThenReads()
        {
            var backend = Backend(F.ReadyState());
            backend.CommandReply = (callable, request) => F.CommandOk(F.PlaceResult());
            var controller = Loaded(backend, () => "key_place_1");
            controller.EnterBuildMode();
            controller.Select("extra_ramp");
            var readsBefore = backend.Reads;
            FacilityBuildCommandResult? finished = null;

            Assert.IsTrue(controller.Confirm(r => finished = r));
            Assert.AreEqual(1, backend.Commands);
            Assert.AreEqual(ClientFacilityCallables.PlaceStructure, backend.Callables[0]);
            var request = backend.Requests[0];
            Assert.AreEqual(3, request.Count);
            Assert.AreEqual(1, request["protocolVersion"]);
            Assert.AreEqual("key_place_1", request["idempotencyKey"]);
            var payload = (Dictionary<string, object>)request["payload"];
            CollectionAssert.AreEquivalent(new[] { "structureType", "ordinal" }, payload.Keys, "no cells, no rotation: the server places it");
            Assert.AreEqual("extra_ramp", payload["structureType"]);
            Assert.AreEqual(1, payload["ordinal"]);

            Assert.IsTrue(finished.HasValue);
            Assert.IsTrue(finished.Value.Ok);
            Assert.AreEqual(F.RampId, finished.Value.StructureId);
            Assert.AreEqual("1550000", finished.Value.Place.Price);
            Assert.AreEqual(3, finished.Value.Place.Slot);
            Assert.AreEqual(FacilityV3Layout.Ramp(3), finished.Value.Place.Rect);
            Assert.IsFalse(controller.IsBusy);
            Assert.IsFalse(controller.HasUnconfirmedCommand);
            Assert.AreEqual(readsBefore + 1, backend.Reads, "the state is read again after the command");
        }

        [Test]
        public void Controller_ServerError_IsSurfacedAndNeverRetried()
        {
            var backend = Backend(F.ReadyState());
            backend.CommandReply = (callable, request) =>
                F.CommandFailed(ClientCallableFault.NonRetryableCommand, "FACILITY_QUEUE_BUSY");
            var keys = 0;
            var controller = Loaded(backend, () => "key_" + ++keys);
            controller.EnterBuildMode();
            controller.Select("cold_room");
            var results = new List<FacilityBuildCommandResult>();
            controller.CommandFinished += results.Add;

            Assert.IsTrue(controller.Confirm());
            Assert.AreEqual(1, backend.Commands, "one transport call, no retry");
            Assert.AreEqual(1, results.Count);
            Assert.IsFalse(results[0].Ok);
            Assert.AreEqual("FACILITY_QUEUE_BUSY", results[0].DetailsCode);
            Assert.AreEqual("errors.facility_queue_busy", results[0].MessageKey);
            Assert.IsFalse(results[0].Uncertain);
            Assert.AreEqual("FACILITY_QUEUE_BUSY", controller.LastResult.DetailsCode);
            Assert.IsFalse(controller.HasUnconfirmedCommand);

            Assert.IsTrue(controller.Confirm(), "a new player action");
            Assert.AreEqual(2, backend.Commands);
            Assert.AreEqual("key_2", backend.Requests[1]["idempotencyKey"], "a definite rejection gets a fresh key");
        }

        [Test]
        public void Controller_LostResponse_ReusesTheKeyOnlyForTheSameIntent()
        {
            var backend = Backend(F.ReadyState());
            backend.CommandReply = (callable, request) => F.CommandFailed(ClientCallableFault.Timeout, "");
            var keys = 0;
            var controller = Loaded(backend, () => "key_" + ++keys);
            controller.EnterBuildMode();
            controller.Select("extra_ramp");

            Assert.IsTrue(controller.Confirm());
            Assert.AreEqual(1, backend.Commands);
            Assert.IsTrue(controller.LastResult.Uncertain);
            Assert.IsTrue(controller.HasUnconfirmedCommand);

            Assert.IsTrue(controller.Confirm(), "the player sends it again");
            Assert.AreEqual(2, backend.Commands);
            Assert.AreEqual("key_1", backend.Requests[1]["idempotencyKey"]);
            CollectionAssert.AreEquivalent(
                (Dictionary<string, object>)backend.Requests[0]["payload"],
                (Dictionary<string, object>)backend.Requests[1]["payload"]);

            Assert.IsTrue(controller.Select("cold_room"));
            Assert.IsTrue(controller.Confirm());
            Assert.AreEqual("key_2", backend.Requests[2]["idempotencyKey"], "a different intent is a new command");
        }

        [Test]
        public void Controller_UnreadableSuccess_IsUncertain()
        {
            var backend = Backend(F.ReadyState());
            backend.CommandReply = (callable, request) => F.CommandOk(F.Map("structureId", "broken"));
            var controller = Loaded(backend);
            controller.EnterBuildMode();
            controller.Select("extra_ramp");
            Assert.IsTrue(controller.Confirm());
            Assert.AreEqual(ClientCallableFault.MalformedResponse, controller.LastResult.Fault);
            Assert.IsTrue(controller.LastResult.Uncertain);
        }

        [Test]
        public void Controller_RefusesToSendRedBusyOrOutsideBuildMode()
        {
            var backend = Backend(F.ReadyState());
            backend.HoldCommands = true;
            var controller = Loaded(backend);
            Assert.IsFalse(controller.Confirm(), "not in build mode");

            controller.EnterBuildMode();
            Assert.IsFalse(controller.Confirm(), "nothing selected");
            controller.Select("extra_ramp");
            controller.MoveGhostTo(34, 9);
            Assert.AreEqual(FacilityPlacementVerdict.OutsideSlot, controller.GhostVerdict);
            Assert.IsFalse(controller.Confirm(), "red ghost");
            controller.MoveGhostTo(34, 19);
            Assert.AreEqual(FacilityPlacementVerdict.ClosedZone, controller.GhostVerdict);
            Assert.IsFalse(controller.Confirm(), "red on the lane");
            Assert.AreEqual(0, backend.Commands);

            controller.MoveGhostTo(30, 9);
            Assert.IsTrue(controller.Confirm());
            Assert.IsTrue(controller.IsBusy);
            Assert.AreEqual(FacilityBuildCommandKind.Place, controller.BusyKind);
            Assert.IsFalse(controller.Confirm(), "one command at a time");
            Assert.AreEqual(1, backend.Commands);

            backend.HeldCommand(F.CommandOk(F.PlaceResult()));
            Assert.IsFalse(controller.IsBusy);
        }

        [Test]
        public void Controller_IgnoresASecondAnswer()
        {
            var backend = Backend(F.ReadyState());
            backend.AnswerTwice = true;
            backend.CommandReply = (callable, request) => F.CommandOk(F.PlaceResult());
            var controller = Loaded(backend);
            var finished = 0;
            controller.CommandFinished += _ => finished++;
            controller.EnterBuildMode();
            controller.Select("extra_ramp");
            Assert.IsTrue(controller.Confirm());
            Assert.AreEqual(1, finished);
        }

        [Test]
        public void Controller_CountsDownAndReadsWhenTheConstructionEnds()
        {
            var backend = Backend(F.BuildingState());
            var controller = Loaded(backend);
            var readsBefore = backend.Reads;

            Assert.IsTrue(controller.IsConstructionActive);
            Assert.AreEqual(555000L, controller.RemainingMs(F.RampId));
            Assert.AreEqual(0L, controller.RemainingMs(F.ColdRoomId));
            Assert.AreEqual(0.075f, controller.ConstructionProgress(F.RampId), 0.001f, "45 s of 600 s");
            Assert.AreEqual(1f, controller.ConstructionProgress(F.ColdRoomId));
            Assert.IsFalse(controller.IsEffectivelyCompleted(F.RampId));

            controller.Tick(5f);
            Assert.AreEqual(550000L, controller.RemainingMs(F.RampId));
            controller.Tick(-3f);
            controller.Tick(float.NaN);
            controller.Tick(float.PositiveInfinity);
            Assert.AreEqual(550000L, controller.RemainingMs(F.RampId), "bad steps are ignored");

            controller.Tick(550f);
            Assert.AreEqual(0L, controller.RemainingMs(F.RampId));
            Assert.IsFalse(controller.IsConstructionActive);
            Assert.IsTrue(controller.IsEffectivelyCompleted(F.RampId));
            Assert.AreEqual(readsBefore, backend.Reads, "waits a moment past finishAt");

            controller.Tick(1.5f);
            Assert.AreEqual(readsBefore + 1, backend.Reads, "one read once the countdown is over");
            Assert.AreEqual(555000L, controller.RemainingMs(F.RampId), "the fake answers with the same state");
        }

        [Test]
        public void Controller_QueueBusyTurnsGreenWhenTheCountdownEnds()
        {
            var backend = Backend(F.BuildingState());
            var controller = Loaded(backend);
            controller.EnterBuildMode();
            Assert.IsTrue(controller.Select("extra_ramp"));
            Assert.AreEqual(FacilityPlacementVerdict.QueueBusy, controller.GhostVerdict);
            Assert.IsFalse(controller.Confirm());
            // Past the countdown but inside the grace before the follow-up read.
            controller.Tick(555.5f);
            Assert.AreEqual(FacilityPlacementVerdict.Valid, controller.GhostVerdict);
        }

        [Test]
        public void Controller_CancelClaimAndProvision()
        {
            var backend = Backend(F.BuildingState());
            backend.CommandReply = (callable, request) =>
            {
                var payload = (Dictionary<string, object>)request["payload"];
                if (callable == ClientFacilityCallables.CancelConstruction)
                    return F.CommandOk(F.CancelResult((string)payload["structureId"]));
                if (callable == ClientFacilityCallables.ClaimStructureCompletion)
                    return F.CommandOk(F.ClaimResult((string)payload["structureId"]));
                return F.CommandFailed(ClientCallableFault.NonRetryableCommand, "INVALID_ARGUMENT");
            };
            var controller = Loaded(backend);

            Assert.IsFalse(controller.CancelConstruction(F.ColdRoomId), "completed structures cannot be cancelled");
            Assert.IsFalse(controller.CancelConstruction("not-an-id"));
            Assert.IsFalse(controller.ClaimCompletion(F.RampId), "still building");
            Assert.AreEqual(0, backend.Commands);

            var balance = LogistiCore.Map.MapCompanyEconomyRead.RefreshRequests;
            Assert.IsTrue(controller.CancelConstruction(F.RampId));
            Assert.AreEqual(balance + 1, LogistiCore.Map.MapCompanyEconomyRead.RefreshRequests, "the refund is in the top bar at once");
            Assert.AreEqual(1, backend.Commands);
            var cancelPayload = (Dictionary<string, object>)backend.Requests[0]["payload"];
            Assert.AreEqual(1, cancelPayload.Count, "no adRewardId");
            Assert.AreEqual(F.RampId, cancelPayload["structureId"]);
            Assert.IsTrue(controller.LastResult.Ok);
            Assert.AreEqual("775000", controller.LastResult.Cancel.Refund);

            Assert.IsTrue(controller.ClaimCompletion(F.ColdRoomId));
            Assert.AreEqual(ClientFacilityCallables.ClaimStructureCompletion, backend.Callables[1]);
            Assert.AreEqual(30, controller.LastResult.Claim.Xp);
            Assert.AreEqual(balance + 2, LogistiCore.Map.MapCompanyEconomyRead.RefreshRequests, "and so is the experience");

            Assert.IsFalse(controller.ProvisionStarterFacility(), "the facility already exists");
            Assert.AreEqual(2, backend.Commands);

            var fresh = new FakeFacilityBackend
            {
                ReadReply = () => F.ReadOk(F.Map("hasCompany", true, "economyReady", true, "facilityReady", false, "currency", "LGC", "scale", 2L)),
                CommandReply = (callable, request) => F.CommandOk(F.Map(
                    "facilityReady", true, "offlineReady", true, "catalogVersion", "lc_dev_facility_v3", "rulesVersion", "lc_dev_offline_v4"))
            };
            var unprovisioned = Loaded(fresh);
            Assert.IsTrue(unprovisioned.ProvisionStarterFacility());
            Assert.AreEqual(ClientFacilityCallables.ProvisionCompanyStarterFacility, fresh.Callables[0]);
            Assert.AreEqual(0, ((Dictionary<string, object>)fresh.Requests[0]["payload"]).Count);
            Assert.IsTrue(unprovisioned.LastResult.Provision.FacilityReady);
        }

        [Test]
        public void Controller_ReadFailureKeepsTheLastGoodState()
        {
            var fail = false;
            var backend = new FakeFacilityBackend
            {
                ReadReply = () => fail
                    ? new ClientFacilityReadOutcome(ClientCallableFault.Timeout, null, 0)
                    : F.ReadOk(F.ReadyState())
            };
            var controller = new FacilityBuildController(backend);
            Assert.AreEqual(FacilityReadPhase.NotLoaded, controller.ReadPhase);
            controller.Refresh();
            Assert.AreEqual(FacilityReadPhase.Ready, controller.ReadPhase);
            var state = controller.State;

            fail = true;
            controller.Refresh();
            Assert.AreEqual(FacilityReadPhase.Ready, controller.ReadPhase);
            Assert.AreEqual(ClientCallableFault.Timeout, controller.ReadFault);
            Assert.AreSame(state, controller.State);

            var never = new FacilityBuildController(new FakeFacilityBackend());
            never.EnterBuildMode();
            Assert.AreEqual(FacilityReadPhase.Failed, never.ReadPhase, "entering build mode reads once");
            Assert.IsFalse(never.Select("extra_ramp"));
        }

        [Test]
        public void Controller_GhostUpdatesAndTicksDoNotAllocate()
        {
            var backend = Backend(F.ReadyState());
            var controller = Loaded(backend);
            controller.EnterBuildMode();
            controller.Select("cold_room");
            controller.GhostChanged += NoOp;
            var points = new[] { new Vector2(3f, 5f), new Vector2(10f, 6f), new Vector2(15f, 20f), new Vector2(40f, -5f) };
            controller.MoveGhostCenterTo(points[0]);

            Assert.That(() =>
            {
                for (var i = 0; i < 2000; i++)
                {
                    controller.MoveGhostCenterTo(points[i % points.Length]);
                    controller.Tick(0.016f);
                    var valid = controller.GhostValid;
                    var rect = controller.GhostRect;
                }
            }, Is.Not.AllocatingGCMemory());
        }

        // ----- Helpers -----

        static void NoOp()
        {
        }

        static FacilityPlacementVerdict Preview(ClientFacilityState state, string type, ClientFacilityRect rect)
        {
            return FacilityPlacementPreview.Evaluate(state, type, rect, false);
        }

        static ClientFacilityRect R(int x, int y, int w, int h)
        {
            return new ClientFacilityRect(x, y, w, h);
        }

        static Dictionary<string, object> Row(Dictionary<string, object> state, int index)
        {
            return (Dictionary<string, object>)((List<object>)state["nextBuilds"])[index];
        }

        static FakeFacilityBackend Backend(Dictionary<string, object> state)
        {
            var parsed = F.Parse(state);
            return new FakeFacilityBackend
            {
                ReadReply = () => new ClientFacilityReadOutcome(ClientCallableFault.None, parsed, 1)
            };
        }

        static FacilityBuildController Loaded(FakeFacilityBackend backend, System.Func<string> keys = null)
        {
            var controller = new FacilityBuildController(backend, keys);
            Assert.IsTrue(controller.Refresh());
            Assert.AreEqual(FacilityReadPhase.Ready, controller.ReadPhase);
            return controller;
        }

        static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.Less(Vector3.Distance(expected, actual), 1e-3f, "expected " + expected + " got " + actual);
        }
    }

    /// <summary>Records every read and command; answers immediately unless told to hold the answer.</summary>
    sealed class FakeFacilityBackend : IFacilityBuildBackend
    {
        public readonly List<string> Callables = new List<string>();
        public readonly List<IReadOnlyDictionary<string, object>> Requests = new List<IReadOnlyDictionary<string, object>>();
        public Func<ClientFacilityReadOutcome> ReadReply;
        public Func<string, IReadOnlyDictionary<string, object>, ClientCommandOutcome> CommandReply;
        public bool HoldCommands;
        public bool AnswerTwice;
        public Action<ClientCommandOutcome> HeldCommand;
        public int Reads;

        public int Commands => Callables.Count;

        public void ReadState(Action<ClientFacilityReadOutcome> completed)
        {
            Reads++;
            completed(ReadReply != null
                ? ReadReply()
                : new ClientFacilityReadOutcome(ClientCallableFault.TransportDisabled, null, 0));
        }

        public void Execute(string callable, IReadOnlyDictionary<string, object> request, Action<ClientCommandOutcome> completed)
        {
            Callables.Add(callable);
            Requests.Add(request);
            if (HoldCommands)
            {
                HeldCommand = completed;
                return;
            }

            var outcome = CommandReply != null
                ? CommandReply(callable, request)
                : FacilityBuildFixtures.CommandFailed(ClientCallableFault.TransportDisabled, "");
            completed(outcome);
            if (AnswerTwice)
                completed(outcome);
        }
    }
}
