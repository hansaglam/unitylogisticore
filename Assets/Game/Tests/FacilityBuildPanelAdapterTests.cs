using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools.Constraints;
using F = LogistiCore.Tests.FacilityBuildFixtures;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The build panel's source on top of the real build controller: backend values passed through unchanged,
    /// the ghost verdict as validity, one controller command per intent with done called once, error codes
    /// surfaced, the ad cancel never sent, and the shell choosing the adapter over the demo. Fake backend only.
    /// </summary>
    public sealed class FacilityBuildPanelAdapterTests
    {
        Scene _scene;

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
            LogistiCore.Map.MapCompanyStore.ClearTrusted();
        }

        // ----- Read mapping -----

        [Test]
        public void Options_PassTheBackendRowsThrough()
        {
            var adapter = Adapter(F.ReadyState(), out _, out _);
            Assert.IsFalse(adapter.IsDemo);
            Assert.IsTrue(adapter.IsReady);
            Assert.AreEqual(2, adapter.OptionCount, "v3 builds only extra ramps and the cold room");

            var ramp = adapter.GetOption(0);
            Assert.AreEqual("extra_ramp", ramp.StructureType);
            Assert.AreEqual(1, ramp.NextOrdinal);
            Assert.AreEqual("1550000", ramp.PriceMinor);
            Assert.AreEqual("LGC", ramp.Currency);
            Assert.AreEqual(2, ramp.Scale);
            Assert.AreEqual(180000L, ramp.DurationMs, "ramp tier 1: 3 minutes");
            Assert.AreEqual(3, ramp.RequiredLevel);
            Assert.AreEqual(2, ramp.Width, "the assigned slot's ramp: 2 x 2 cells");
            Assert.AreEqual(2, ramp.Height);
            Assert.IsFalse(ramp.Locked);
            Assert.IsFalse(ramp.LimitReached);
            Assert.AreEqual(2, ramp.Effects.Length);
            Assert.AreEqual(ClientFacilityVocabulary.EffectLoadingDocks, ramp.Effects[0].Id);
            Assert.AreEqual(FacilityBuildTypes.EffectLoadingDocks, ramp.Effects[0].Id);
            Assert.AreEqual("1", ramp.Effects[0].Value);
            Assert.AreEqual(ClientFacilityVocabulary.EffectQueueSlots, ramp.Effects[1].Id);
            Assert.AreEqual("1", ramp.Effects[1].Value);

            var cold = adapter.GetOption(1);
            Assert.AreEqual("cold_room", cold.StructureType);
            Assert.AreEqual("2480000", cold.PriceMinor);
            Assert.AreEqual(4, cold.Width);
            Assert.AreEqual(6, cold.Height);
            Assert.AreEqual(1, cold.Effects.Length);
            Assert.AreEqual(ClientFacilityVocabulary.EffectColdRoom, cold.Effects[0].Id);
            Assert.AreEqual("1", cold.Effects[0].Value);

            Assert.AreEqual(default(FacilityBuildOption).StructureType, adapter.GetOption(7).StructureType);
        }

        [Test]
        public void Options_LockAndLimitPassThrough()
        {
            var state = F.ReadyState();
            Row(state, 0)["locked"] = true;
            ((List<object>)state["nextBuilds"])[1] = F.LimitReached("cold_room", F.Map("coldRoom", 1L));
            var adapter = Adapter(state, out _, out _);
            Assert.IsTrue(adapter.GetOption(0).Locked);
            Assert.IsFalse(adapter.GetOption(0).CanSelect);
            Assert.IsTrue(adapter.GetOption(1).LimitReached);
            Assert.AreEqual("", adapter.GetOption(1).PriceMinor);
            Assert.AreEqual(0, adapter.GetOption(1).NextOrdinal);
        }

        [Test]
        public void NotLoaded_IsNotReadyAndEmpty()
        {
            var adapter = new FacilityBuildPanelAdapter(new FacilityBuildController(new FakeFacilityBackend()));
            Assert.IsFalse(adapter.IsReady);
            Assert.AreEqual(0, adapter.OptionCount);
            Assert.IsFalse(adapter.TryGetConstruction(out _));
            Assert.AreEqual(0, adapter.CancelTerms.RefundBps);
            Assert.IsFalse(adapter.CancelTerms.AdAvailable);
            Assert.AreEqual(FacilityPlacementValidity.Unknown, adapter.PlacementValidity);
        }

        [Test]
        public void Options_AreCachedPerStateAndRebuiltOnANewRead()
        {
            var adapter = Adapter(F.ReadyState(), out var controller, out var backend);
            var first = adapter.GetOption(0).Effects;
            Assert.AreSame(first, adapter.GetOption(0).Effects, "same read, same arrays");

            var next = F.Parse(F.BuildingState());
            backend.ReadReply = () => new ClientFacilityReadOutcome(ClientCallableFault.None, next, 1);
            controller.Refresh();
            Assert.AreNotSame(first, adapter.GetOption(0).Effects, "a new read rebuilds the options");
        }

        [Test]
        public void Construction_CountsDownAndBecomesClaimable()
        {
            var adapter = Adapter(F.BuildingState(), out var controller, out _);
            Assert.IsTrue(adapter.TryGetConstruction(out var building));
            Assert.AreEqual(F.RampId, building.StructureId);
            Assert.AreEqual("extra_ramp", building.StructureType);
            Assert.AreEqual(555000L, building.RemainingMs);
            Assert.IsFalse(building.Claimable);
            Assert.AreEqual("", building.RefundMinor, "the backend does not state the refund amount");

            controller.Tick(5f);
            Assert.IsTrue(adapter.TryGetConstruction(out building));
            Assert.AreEqual(550000L, building.RemainingMs);

            controller.Tick(550f);
            Assert.IsTrue(adapter.TryGetConstruction(out building));
            Assert.IsTrue(building.IsFinished);
            Assert.IsTrue(building.Claimable);

            var claimableOnly = F.ReadyState();
            claimableOnly["structures"] = F.Items(F.ColdRoomCompleted());
            adapter = Adapter(claimableOnly, out _, out _);
            Assert.IsTrue(adapter.TryGetConstruction(out var done));
            Assert.AreEqual(F.ColdRoomId, done.StructureId);
            Assert.AreEqual(0L, done.RemainingMs);
            Assert.IsTrue(done.Claimable);

            Assert.IsFalse(Adapter(F.ReadyState(), out _, out _).TryGetConstruction(out _));
        }

        [Test]
        public void CancelTerms_ComeFromTheRead()
        {
            var terms = Adapter(F.ReadyState(), out _, out _).CancelTerms;
            Assert.AreEqual(5000, terms.RefundBps);
            Assert.AreEqual(10000, terms.AdRefundBps);
            Assert.IsFalse(terms.AdAvailable, "verification unavailable");
            Assert.AreEqual(3, terms.AdRemainingToday);

            var state = F.ReadyState();
            var ad = (Dictionary<string, object>)((Dictionary<string, object>)state["cancelRefund"])["ad"];
            ad["verification"] = "available";
            ad["usedToday"] = 1L;
            ad["remainingToday"] = 2L;
            terms = Adapter(state, out _, out _).CancelTerms;
            Assert.IsTrue(terms.AdAvailable);
            Assert.AreEqual(2, terms.AdRemainingToday);
            Assert.IsTrue(terms.AdUsable);
        }

        // ----- Placement preview -----

        [Test]
        public void Placement_DrivesBuildModeAndReportsTheVerdict()
        {
            var adapter = Adapter(F.ReadyState(), out var controller, out var backend);
            Assert.AreEqual(FacilityPlacementValidity.Unknown, adapter.PlacementValidity);

            adapter.BeginPlacement("extra_ramp");
            Assert.IsTrue(controller.IsBuildMode);
            Assert.AreEqual("extra_ramp", controller.Selection);
            Assert.AreEqual(FacilityPlacementValidity.Valid, adapter.PlacementValidity);

            controller.MoveGhostTo(10, 19);
            Assert.AreEqual(FacilityPlacementValidity.Invalid, adapter.PlacementValidity, "the entry lane");

            adapter.EndPlacement();
            Assert.IsFalse(controller.IsBuildMode);
            Assert.IsFalse(controller.HasGhost);
            Assert.AreEqual(FacilityPlacementValidity.Unknown, adapter.PlacementValidity);
            Assert.AreEqual(0, backend.Commands, "preview never sends a command");
        }

        [Test]
        public void Validity_MapsEveryVerdict()
        {
            Assert.AreEqual(FacilityPlacementValidity.Unknown, FacilityBuildPanelAdapter.ToValidity(false, FacilityPlacementVerdict.Valid));
            Assert.AreEqual(FacilityPlacementValidity.Valid, FacilityBuildPanelAdapter.ToValidity(true, FacilityPlacementVerdict.Valid));
            Assert.AreEqual(FacilityPlacementValidity.Unknown, FacilityBuildPanelAdapter.ToValidity(true, FacilityPlacementVerdict.NoFacility));
            Assert.AreEqual(FacilityPlacementValidity.Unknown, FacilityBuildPanelAdapter.ToValidity(true, FacilityPlacementVerdict.UnknownType));
            var invalid = new[]
            {
                FacilityPlacementVerdict.LimitReached, FacilityPlacementVerdict.Locked, FacilityPlacementVerdict.NoSlot,
                FacilityPlacementVerdict.OutOfBounds, FacilityPlacementVerdict.ClosedZone, FacilityPlacementVerdict.Occupied,
                FacilityPlacementVerdict.QueueBusy, FacilityPlacementVerdict.OutsideSlot
            };
            for (var i = 0; i < invalid.Length; i++)
                Assert.AreEqual(FacilityPlacementValidity.Invalid, FacilityBuildPanelAdapter.ToValidity(true, invalid[i]), invalid[i].ToString());
        }

        // ----- Intents -----

        [Test]
        public void Place_SendsOneCommandAndCallsDoneOnce()
        {
            var adapter = Adapter(F.ReadyState(), out _, out var backend);
            backend.CommandReply = (callable, request) => F.CommandOk(F.PlaceResult());
            adapter.BeginPlacement("extra_ramp");
            var results = new List<FacilityBuildResult>();
            adapter.Place(results.Add);
            Assert.AreEqual(1, backend.Commands);
            Assert.AreEqual(ClientFacilityCallables.PlaceStructure, backend.Callables[0]);
            Assert.AreEqual(1, results.Count);
            Assert.IsTrue(results[0].Ok);
        }

        [Test]
        public void Place_SurfacesTheBackendCode()
        {
            var adapter = Adapter(F.ReadyState(), out _, out var backend);
            backend.CommandReply = (callable, request) =>
                F.CommandFailed(ClientCallableFault.NonRetryableCommand, "FACILITY_CELL_OCCUPIED");
            adapter.BeginPlacement("cold_room");
            var results = new List<FacilityBuildResult>();
            adapter.Place(results.Add);
            Assert.AreEqual(1, backend.Commands, "no retry");
            Assert.AreEqual(1, results.Count);
            Assert.IsFalse(results[0].Ok);
            Assert.AreEqual("FACILITY_CELL_OCCUPIED", results[0].ErrorCode);
            Assert.AreEqual("errors.facility_cell_occupied", results[0].MessageKey);

            backend.CommandReply = (callable, request) => F.CommandFailed(ClientCallableFault.Timeout, "");
            results.Clear();
            adapter.Place(results.Add);
            Assert.AreEqual(FacilityBuildPanelAdapter.ResponseLostCode, results[0].ErrorCode);

            backend.CommandReply = (callable, request) => F.CommandFailed(ClientCallableFault.TransportDisabled, "");
            results.Clear();
            adapter.Place(results.Add);
            Assert.AreEqual(FacilityBuildPanelAdapter.UnavailableCode, results[0].ErrorCode);
        }

        [Test]
        public void Place_RefusedLocallyNeverSends()
        {
            var adapter = Adapter(F.ReadyState(), out var controller, out var backend);
            var results = new List<FacilityBuildResult>();
            adapter.Place(results.Add);
            Assert.AreEqual(1, results.Count);
            Assert.AreEqual("FACILITY_PLACEMENT_INVALID", results[0].ErrorCode, "no ghost");

            adapter.BeginPlacement("extra_ramp");
            controller.MoveGhostTo(22, 9);
            results.Clear();
            adapter.Place(results.Add);
            Assert.AreEqual("FACILITY_CELL_OCCUPIED", results[0].ErrorCode);
            Assert.AreEqual(0, backend.Commands);

            var building = Adapter(F.BuildingState(), out var busyController, out var busyBackend);
            building.BeginPlacement("extra_ramp");
            results.Clear();
            building.Place(results.Add);
            Assert.AreEqual("FACILITY_QUEUE_BUSY", results[0].ErrorCode);
            Assert.AreEqual(0, busyBackend.Commands);
        }

        [Test]
        public void Place_WhileACommandIsPendingIsRefusedAndTheFirstAnswersOnce()
        {
            var adapter = Adapter(F.ReadyState(), out _, out var backend);
            backend.HoldCommands = true;
            adapter.BeginPlacement("extra_ramp");
            var first = new List<FacilityBuildResult>();
            var second = new List<FacilityBuildResult>();
            adapter.Place(first.Add);
            adapter.Place(second.Add);
            Assert.AreEqual(1, backend.Commands);
            Assert.AreEqual(0, first.Count);
            Assert.AreEqual(1, second.Count);
            Assert.AreEqual(FacilityBuildPanelAdapter.BusyCode, second[0].ErrorCode);

            backend.HeldCommand(F.CommandOk(F.PlaceResult()));
            backend.HeldCommand(F.CommandOk(F.PlaceResult()));
            Assert.AreEqual(1, first.Count, "done once");
            Assert.IsTrue(first[0].Ok);
        }

        [Test]
        public void Cancel_WithAdNeverSends()
        {
            var adapter = Adapter(F.BuildingState(), out _, out var backend);
            var results = new List<FacilityBuildResult>();
            adapter.CancelConstruction(true, results.Add);
            Assert.AreEqual(0, backend.Commands);
            Assert.AreEqual(1, results.Count);
            Assert.AreEqual("AD_VERIFICATION_UNAVAILABLE", results[0].ErrorCode);
            Assert.AreEqual("errors.ad_verification_unavailable", results[0].MessageKey);
        }

        [Test]
        public void Cancel_SendsOneCommandForTheActiveConstruction()
        {
            var adapter = Adapter(F.BuildingState(), out _, out var backend);
            backend.CommandReply = (callable, request) => F.CommandOk(F.CancelResult(F.RampId));
            var results = new List<FacilityBuildResult>();
            adapter.CancelConstruction(false, results.Add);
            Assert.AreEqual(1, backend.Commands);
            Assert.AreEqual(ClientFacilityCallables.CancelConstruction, backend.Callables[0]);
            var payload = (Dictionary<string, object>)backend.Requests[0]["payload"];
            Assert.AreEqual(1, payload.Count);
            Assert.AreEqual(F.RampId, payload["structureId"]);
            Assert.AreEqual(1, results.Count);
            Assert.IsTrue(results[0].Ok);

            var idle = Adapter(F.ReadyState(), out _, out var idleBackend);
            results.Clear();
            idle.CancelConstruction(false, results.Add);
            Assert.AreEqual(0, idleBackend.Commands);
            Assert.AreEqual("CONSTRUCTION_NOT_ACTIVE", results[0].ErrorCode);
        }

        [Test]
        public void Claim_SendsOneCommandOnlyWhenClaimable()
        {
            var results = new List<FacilityBuildResult>();
            var building = Adapter(F.BuildingState(), out _, out var buildingBackend);
            building.ClaimCompletion(results.Add);
            Assert.AreEqual(0, buildingBackend.Commands);
            Assert.AreEqual("CONSTRUCTION_NOT_FINISHED", results[0].ErrorCode);

            var state = F.ReadyState();
            state["structures"] = F.Items(F.ColdRoomCompleted());
            var adapter = Adapter(state, out _, out var backend);
            backend.CommandReply = (callable, request) => F.CommandOk(F.ClaimResult(F.ColdRoomId));
            results.Clear();
            adapter.ClaimCompletion(results.Add);
            Assert.AreEqual(1, backend.Commands);
            Assert.AreEqual(ClientFacilityCallables.ClaimStructureCompletion, backend.Callables[0]);
            Assert.AreEqual(F.ColdRoomId, ((Dictionary<string, object>)backend.Requests[0]["payload"])["structureId"]);
            Assert.AreEqual(1, results.Count);
            Assert.IsTrue(results[0].Ok);
        }

        [Test]
        public void Claim_TakesTheTopBarLevelAsTheLevelBefore()
        {
            // 12 Dec decision: the level before is the top bar's last getMyEconomyState level, taken when the claim is sent.
            var state = F.ReadyState();
            state["structures"] = F.Items(F.ColdRoomCompleted());
            var adapter = Adapter(state, out _, out var backend);
            backend.CommandReply = (callable, request) => F.CommandOk(F.ClaimResult(F.ColdRoomId));
            LogistiCore.Map.MapCompanyStore.TryApplyTrusted(new ClientEconomyState(true, true, "co_a", "100000", "LGC", 2, 40, 2, "cfg", "rules"));
            var results = new List<FacilityBuildResult>();
            adapter.ClaimCompletion(results.Add);
            Assert.AreEqual(1, results.Count);
            Assert.IsTrue(results[0].HasClaimReward);
            Assert.AreEqual(2, results[0].LevelBefore, "the top bar's level");
            Assert.AreEqual(3, results[0].LevelAfter, "the claim result's level");
            Assert.IsTrue(RewardMoments.LeveledUp(results[0].LevelBefore, results[0].LevelAfter), "the popup celebrates");
        }

        [Test]
        public void Claim_WithoutATrustedTopBarLevel_ShowsNoLevelUp()
        {
            var state = F.ReadyState();
            state["structures"] = F.Items(F.ColdRoomCompleted());
            var adapter = Adapter(state, out _, out var backend);
            backend.CommandReply = (callable, request) => F.CommandOk(F.ClaimResult(F.ColdRoomId));
            LogistiCore.Map.MapCompanyStore.ClearTrusted();
            var results = new List<FacilityBuildResult>();
            adapter.ClaimCompletion(results.Add);
            Assert.AreEqual(1, results.Count);
            Assert.IsTrue(results[0].HasClaimReward, "construction complete still shows");
            Assert.AreEqual(FacilityBuildPanelAdapter.UnknownLevel, results[0].LevelBefore);
            Assert.IsFalse(RewardMoments.LeveledUp(results[0].LevelBefore, results[0].LevelAfter));
        }

        [Test]
        public void TopBarLevel_IsUnknownWithoutATrustedPositiveLevel()
        {
            Assert.AreEqual(4, FacilityBuildPanelAdapter.TopBarLevel(true, 4));
            Assert.AreEqual(FacilityBuildPanelAdapter.UnknownLevel, FacilityBuildPanelAdapter.TopBarLevel(false, 4), "no trusted read");
            Assert.AreEqual(FacilityBuildPanelAdapter.UnknownLevel, FacilityBuildPanelAdapter.TopBarLevel(true, 0), "economy not ready");
        }

        [Test]
        public void PolledGetters_DoNotAllocate()
        {
            var adapter = Adapter(F.BuildingState(), out var controller, out _);
            adapter.BeginPlacement("extra_ramp");
            adapter.GetOption(0);

            Assert.That(() =>
            {
                for (var i = 0; i < 1000; i++)
                {
                    var count = adapter.OptionCount;
                    for (var o = 0; o < count; o++)
                        adapter.GetOption(o);
                    adapter.TryGetConstruction(out _);
                    var terms = adapter.CancelTerms;
                    var validity = adapter.PlacementValidity;
                    var ready = adapter.IsReady;
                    controller.Tick(0.016f);
                }
            }, Is.Not.AllocatingGCMemory());
        }

        // ----- Shell wiring -----

        [Test]
        public void Shell_BindsTheAdapterWhenTheSceneHasBuildMode()
        {
            _scene = TestScenes.NewAdditive();
            var buildObject = new GameObject(FacilityBuildMode.ObjectName);
            SceneManager.MoveGameObjectToScene(buildObject, _scene);
            var buildMode = buildObject.AddComponent<FacilityBuildMode>();

            var shell = Shell();
            Assert.IsNull(shell.BuildPanel.Source);
            shell.BindSourceIfUnbound();
            var adapter = shell.BuildPanel.Source as FacilityBuildPanelAdapter;
            Assert.IsNotNull(adapter, "the build controller's adapter, not the demo");
            Assert.IsTrue(shell.BuildPanel.Source.IsDemo, "no session: the build controller runs its local demo backend");
            Assert.AreSame(buildMode.Controller, adapter.Controller);

            shell.BindSourceIfUnbound();
            Assert.AreSame(adapter, shell.BuildPanel.Source, "a bound source is kept");
        }

        [Test]
        public void Shell_FallsBackToTheDemoWithoutBuildMode()
        {
            _scene = TestScenes.NewAdditive();
            var shell = Shell();
            shell.BindSourceIfUnbound();
            Assert.IsNotNull(shell.BuildPanel.Source);
            Assert.IsTrue(shell.BuildPanel.Source.IsDemo);
        }

        [Test]
        public void Shell_IgnoresADisabledBuildMode()
        {
            _scene = TestScenes.NewAdditive();
            var buildObject = new GameObject(FacilityBuildMode.ObjectName);
            SceneManager.MoveGameObjectToScene(buildObject, _scene);
            buildObject.AddComponent<FacilityBuildMode>().enabled = false;
            Assert.IsNull(FacilityShell.FindBuildMode(_scene));

            var shell = Shell();
            shell.BindSourceIfUnbound();
            Assert.IsTrue(shell.BuildPanel.Source.IsDemo);
        }

        // ----- Helpers -----

        FacilityShell Shell()
        {
            var shell = FacilityShell.Ensure(_scene);
            Assert.IsNotNull(shell);
            shell.BuildIfNeeded();
            Assert.IsNotNull(shell.BuildPanel);
            return shell;
        }

        static FacilityBuildPanelAdapter Adapter(
            Dictionary<string, object> state,
            out FacilityBuildController controller,
            out FakeFacilityBackend backend)
        {
            var parsed = F.Parse(state);
            backend = new FakeFacilityBackend
            {
                ReadReply = () => new ClientFacilityReadOutcome(ClientCallableFault.None, parsed, 1)
            };
            controller = new FacilityBuildController(backend);
            Assert.IsTrue(controller.Refresh());
            return new FacilityBuildPanelAdapter(controller);
        }

        static Dictionary<string, object> Row(Dictionary<string, object> state, int index)
        {
            return (Dictionary<string, object>)((List<object>)state["nextBuilds"])[index];
        }
    }
}
