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
            for (var y = 0; y < 12; y++)
            {
                for (var x = 0; x < 12; x++)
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
            AssertNear(new Vector3(7f, 0f, 11f), layout.CellCenter(0, 0));
            // Backend +x runs along world -Z, backend +y along world -X.
            AssertNear(new Vector3(7f, 0f, 9f), layout.CellCenter(1, 0));
            AssertNear(new Vector3(5f, 0f, 11f), layout.CellCenter(0, 1));
            AssertNear(new Vector3(8f, 0f, 12f), layout.GridPoint(0, 0));
            AssertNear(new Vector3(-16f, 0f, -12f), layout.GridPoint(12, 12));

            var plot = new ClientFacilityRect(0, 0, 12, 12);
            layout.RectWorldBounds(plot, out var min, out var max);
            Assert.AreEqual(new Vector2(-16f, -12f), min);
            Assert.AreEqual(new Vector2(8f, 12f), max);
        }

        [Test]
        public void Layout_FixedStructuresSitOnTheSceneWarehouseAndDock()
        {
            var layout = FacilityPlotLayout.Default;
            var building = new ClientFacilityRect(0, 4, 5, 4);
            AssertNear(new Vector3(-4f, 0f, 7f), layout.RectCenter(building));
            AssertNear(new Vector3(8f, 0f, 10f), layout.RectWorldSize(building));

            // The starter ramp bay is centered on the truck's docking line X = -4, in front of the warehouse wall at Z = 2.
            var ramp = new ClientFacilityRect(5, 5, 3, 2);
            var center = layout.RectCenter(ramp);
            Assert.AreEqual(-4f, center.x, 1e-4f);
            layout.RectWorldBounds(ramp, out var min, out var max);
            Assert.AreEqual(2f, max.y, 1e-4f);
            Assert.AreEqual(-4f, min.y, 1e-4f);
        }

        [Test]
        public void Layout_ModelRotationMatchesTheRotatedFootprint()
        {
            var layout = FacilityPlotLayout.Default;
            Assert.AreEqual(180f, FacilityPlotLayout.StructureYaw(0), 1e-4f);
            Assert.AreEqual(270f, FacilityPlotLayout.StructureYaw(90), 1e-4f);
            Assert.AreEqual(0f, FacilityPlotLayout.StructureYaw(180), 1e-4f);
            Assert.AreEqual(90f, FacilityPlotLayout.StructureYaw(270), 1e-4f);

            // Local +Z (the footprint width) follows backend +x = world -Z at rotation 0, backend +y = world -X at 90.
            AssertNear(new Vector3(0f, 0f, -1f), FacilityPlotLayout.StructureRotation(0) * Vector3.forward);
            AssertNear(new Vector3(-1f, 0f, 0f), FacilityPlotLayout.StructureRotation(90) * Vector3.forward);

            var builds = F.Parse(F.ReadyState()).NextBuilds;
            for (var b = 0; b < builds.Length; b++)
            {
                for (var r = 0; r < 4; r++)
                {
                    var rotation = r * 90;
                    var model = layout.ModelSize(builds[b].W, builds[b].H, 1f);
                    var turned = FacilityPlotLayout.StructureRotation(rotation) * model;
                    var expected = layout.RectWorldSize(builds[b].Footprint(0, 0, rotation));
                    Assert.AreEqual(expected.x, Mathf.Abs(turned.x), 1e-3f, builds[b].StructureType + " " + rotation);
                    Assert.AreEqual(expected.z, Mathf.Abs(turned.z), 1e-3f, builds[b].StructureType + " " + rotation);
                }
            }
        }

        [Test]
        public void PlotMeshes_BuildGridLinesAndZones()
        {
            var mesh = new Mesh();
            try
            {
                FacilityPlotMeshes.FillGridLines(mesh, FacilityPlotLayout.Default, 12, 12, 0.1f, 0.02f);
                Assert.AreEqual(FacilityPlotMeshes.GridLineCount(12, 12) * 4, mesh.vertexCount);
                var bounds = mesh.bounds;
                Assert.AreEqual(-16f, bounds.min.x, 0.1f);
                Assert.AreEqual(8f, bounds.max.x, 0.1f);
                Assert.AreEqual(-12f, bounds.min.z, 0.1f);
                Assert.AreEqual(12f, bounds.max.z, 0.1f);

                var zones = F.Parse(F.ReadyState()).StorageZones;
                FacilityPlotMeshes.FillRects(mesh, FacilityPlotLayout.Default, zones, 0.1f, 0.02f);
                Assert.AreEqual(zones.Length * 4, mesh.vertexCount);
                Assert.Greater(mesh.normals[0].y, 0.9f, "zone quads face up");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        // ----- Ghost preview -----

        [Test]
        public void Preview_ZonesBoundsOverlapRotation()
        {
            var state = F.Parse(F.ReadyState());
            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(state, "extra_ramp", 5, 0, 0));
            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(state, "extra_ramp", 5, 9, 180));
            Assert.AreEqual(FacilityPlacementVerdict.Occupied, Preview(state, "extra_ramp", 5, 4, 0), "touches the starter ramp");
            Assert.AreEqual(FacilityPlacementVerdict.OutOfBounds, Preview(state, "extra_ramp", 5, 11, 0));
            Assert.AreEqual(FacilityPlacementVerdict.OutsideZone, Preview(state, "extra_ramp", 8, 0, 0), "a ramp in the yard");
            Assert.AreEqual(FacilityPlacementVerdict.OutsideZone, Preview(state, "extra_ramp", 4, 0, 0), "half outside the dock strip");
            Assert.AreEqual(FacilityPlacementVerdict.RotationNotAllowed, Preview(state, "extra_ramp", 5, 0, 90));

            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(state, "waiting_area", 8, 0, 0));
            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(state, "waiting_area", 8, 0, 90), "3 x 4 when turned");
            Assert.AreEqual(FacilityPlacementVerdict.OutOfBounds, Preview(state, "waiting_area", 9, 0, 0), "4 wide from x 9 leaves the plot");

            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(state, "storage_section", 0, 0, 0));
            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(state, "storage_section", 1, 8, 270));
            Assert.AreEqual(FacilityPlacementVerdict.OutsideZone, Preview(state, "storage_section", 0, 1, 0), "crosses into the building rows");

            Assert.AreEqual(FacilityPlacementVerdict.UnknownType, Preview(state, "silo", 0, 0, 0));
            Assert.AreEqual(FacilityPlacementVerdict.NoFacility, Preview(ClientFacilityState.Empty, "extra_ramp", 5, 0, 0));
            Assert.AreEqual(FacilityPlacementVerdict.NoFacility, Preview(null, "extra_ramp", 5, 0, 0));
        }

        [Test]
        public void Preview_PlacedStructuresQueueLocksAndLimits()
        {
            var building = F.Parse(F.BuildingState());
            Assert.AreEqual(FacilityPlacementVerdict.Occupied, Preview(building, "extra_ramp", 5, 1, 0), "under construction still occupies");
            Assert.AreEqual(FacilityPlacementVerdict.Occupied, Preview(building, "waiting_area", 8, 2, 0), "completed waiting area");
            Assert.AreEqual(FacilityPlacementVerdict.Valid, Preview(building, "waiting_area", 8, 4, 0));
            Assert.AreEqual(FacilityPlacementVerdict.QueueBusy,
                FacilityPlacementPreview.Evaluate(building, "waiting_area", 8, 4, 0, true));

            var locked = F.ReadyState();
            Row(locked, 2)["locked"] = true;
            Assert.AreEqual(FacilityPlacementVerdict.Locked, Preview(F.Parse(locked), "storage_section", 0, 0, 0));

            var full = F.ReadyState();
            var row = Row(full, 2);
            row["nextOrdinal"] = null;
            row["price"] = null;
            row["durationMs"] = null;
            row["requiredLevel"] = null;
            row["limitReached"] = true;
            Assert.AreEqual(FacilityPlacementVerdict.LimitReached, Preview(F.Parse(full), "storage_section", 0, 0, 0));
        }

        [Test]
        public void Preview_FindsTheFirstFreeAnchorInTheZone()
        {
            var state = F.Parse(F.BuildingState());
            Assert.IsTrue(state.TryGetNextBuild("extra_ramp", out var ramp));
            Assert.IsTrue(FacilityPlacementPreview.TryFindFreeAnchor(state, ramp, 0, out var x, out var y));
            Assert.AreEqual(5, x);
            Assert.AreEqual(2, y, "rows 0-1 hold the ramp under construction");
            Assert.IsTrue(state.TryGetNextBuild("waiting_area", out var waiting));
            Assert.IsTrue(FacilityPlacementPreview.TryFindFreeAnchor(state, waiting, 0, out x, out y));
            Assert.AreEqual(new Vector2Int(8, 4), new Vector2Int(x, y));
        }

        // ----- Controller -----

        [Test]
        public void Controller_SelectRotateAndDragTheGhost()
        {
            var backend = Backend(F.ReadyState());
            var controller = Loaded(backend);
            var ghostEvents = 0;
            controller.GhostChanged += () => ghostEvents++;

            Assert.IsFalse(controller.Select("extra_ramp"), "selection needs build mode");
            controller.EnterBuildMode();
            Assert.IsTrue(controller.Select("extra_ramp"));
            Assert.AreEqual(new Vector2Int(5, 0), controller.GhostAnchor);
            Assert.AreEqual(0, controller.Rotation);
            Assert.IsTrue(controller.GhostValid);
            Assert.Greater(ghostEvents, 0);

            Assert.IsTrue(controller.Rotate());
            Assert.AreEqual(180, controller.Rotation);
            Assert.IsTrue(controller.Rotate());
            Assert.AreEqual(0, controller.Rotation, "ramps turn 0 <-> 180 only");

            Assert.IsTrue(controller.Select("waiting_area"));
            Assert.AreEqual(new ClientFacilityRect(8, 0, 4, 3), controller.GhostRect);
            Assert.IsTrue(controller.Rotate());
            Assert.AreEqual(90, controller.Rotation);
            Assert.AreEqual(3, controller.GhostRect.W);
            Assert.AreEqual(4, controller.GhostRect.H);

            // Drag far outside: the anchor clamps so the footprint stays on the plot.
            Assert.IsTrue(controller.MoveGhostCenterTo(new Vector2(40f, 40f)));
            Assert.AreEqual(new Vector2Int(9, 8), controller.GhostAnchor);
            Assert.IsFalse(controller.MoveGhostCenterTo(new Vector2(40f, 40f)), "no move, no event");
            Assert.IsTrue(controller.MoveGhostCenterTo(new Vector2(2.5f, 2.5f)));
            Assert.AreEqual(FacilityPlacementVerdict.OutsideZone, controller.GhostVerdict);
            Assert.IsFalse(controller.GhostValid);

            controller.ExitBuildMode();
            Assert.IsFalse(controller.HasGhost);
            Assert.AreEqual("", controller.Selection);
            Assert.AreEqual(0, backend.Commands, "moving the ghost never talks to the server");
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
            CollectionAssert.AreEquivalent(new[] { "structureType", "ordinal", "x", "y", "rotation" }, payload.Keys);
            Assert.AreEqual("extra_ramp", payload["structureType"]);
            Assert.AreEqual(1, payload["ordinal"]);
            Assert.AreEqual(5, payload["x"]);
            Assert.AreEqual(0, payload["y"]);
            Assert.AreEqual(0, payload["rotation"]);

            Assert.IsTrue(finished.HasValue);
            Assert.IsTrue(finished.Value.Ok);
            Assert.AreEqual(F.RampId, finished.Value.StructureId);
            Assert.AreEqual("1550000", finished.Value.Place.Price);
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
            controller.Select("waiting_area");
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

            Assert.IsTrue(controller.MoveGhostTo(5, 9));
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
            controller.MoveGhostTo(8, 0);
            Assert.AreEqual(FacilityPlacementVerdict.OutsideZone, controller.GhostVerdict);
            Assert.IsFalse(controller.Confirm(), "red ghost");
            Assert.AreEqual(0, backend.Commands);

            controller.MoveGhostTo(5, 0);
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
            Assert.AreEqual(0L, controller.RemainingMs(F.WaitingId));
            Assert.AreEqual(0.075f, controller.ConstructionProgress(F.RampId), 0.001f, "45 s of 600 s");
            Assert.AreEqual(1f, controller.ConstructionProgress(F.WaitingId));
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
            Assert.IsTrue(controller.Select("waiting_area"));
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

            Assert.IsFalse(controller.CancelConstruction(F.WaitingId), "completed structures cannot be cancelled");
            Assert.IsFalse(controller.CancelConstruction("not-an-id"));
            Assert.IsFalse(controller.ClaimCompletion(F.RampId), "still building");
            Assert.AreEqual(0, backend.Commands);

            Assert.IsTrue(controller.CancelConstruction(F.RampId));
            Assert.AreEqual(1, backend.Commands);
            var cancelPayload = (Dictionary<string, object>)backend.Requests[0]["payload"];
            Assert.AreEqual(1, cancelPayload.Count, "no adRewardId");
            Assert.AreEqual(F.RampId, cancelPayload["structureId"]);
            Assert.IsTrue(controller.LastResult.Ok);
            Assert.AreEqual("775000", controller.LastResult.Cancel.Refund);

            Assert.IsTrue(controller.ClaimCompletion(F.WaitingId));
            Assert.AreEqual(ClientFacilityCallables.ClaimStructureCompletion, backend.Callables[1]);
            Assert.AreEqual(30, controller.LastResult.Claim.Xp);

            Assert.IsFalse(controller.ProvisionStarterFacility(), "the facility already exists");
            Assert.AreEqual(2, backend.Commands);

            var fresh = new FakeFacilityBackend
            {
                ReadReply = () => F.ReadOk(F.Map("hasCompany", true, "economyReady", true, "facilityReady", false, "currency", "LGC", "scale", 2L)),
                CommandReply = (callable, request) => F.CommandOk(F.Map(
                    "facilityReady", true, "offlineReady", true, "catalogVersion", "lc_dev_facility_v2", "rulesVersion", "lc_dev_offline_v2"))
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
            controller.Select("waiting_area");
            controller.GhostChanged += NoOp;
            var points = new[] { new Vector2(9.5f, 1.5f), new Vector2(10f, 6f), new Vector2(2f, 2f), new Vector2(40f, -5f) };
            controller.MoveGhostCenterTo(points[0]);

            Assert.That(() =>
            {
                for (var i = 0; i < 2000; i++)
                {
                    controller.MoveGhostCenterTo(points[i % points.Length]);
                    controller.Tick(0.016f);
                    var valid = controller.GhostValid;
                    var rect = controller.GhostRect;
                    if (i % 500 == 0)
                        controller.Rotate();
                }
            }, Is.Not.AllocatingGCMemory());
        }

        // ----- Helpers -----

        static void NoOp()
        {
        }

        static FacilityPlacementVerdict Preview(ClientFacilityState state, string type, int x, int y, int rotation)
        {
            return FacilityPlacementPreview.Evaluate(state, type, x, y, rotation, false);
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
