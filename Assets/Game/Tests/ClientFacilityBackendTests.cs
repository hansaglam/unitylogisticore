using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;
using F = LogistiCore.Tests.FacilityBuildFixtures;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Client facility backend access: strict getMyFacilityState and command result parsing, request allowlists,
    /// and the read/command sessions (gates, one invoke, never a retry). Fake transport only, no emulator.
    /// </summary>
    public sealed class ClientFacilityBackendTests
    {
        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientEmulatorLiveAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientFacilityFunctionsInvoker.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = null;
            SetUp();
        }

        // ----- getMyFacilityState -----

        [Test]
        public void ReadyState_ParsesGeometryHintsAndRefunds()
        {
            Assert.IsTrue(ClientFacilityParser.TryParseState(F.BuildingState(), F.ServerTime, out var state));
            Assert.IsTrue(state.HasCompany && state.EconomyReady && state.FacilityReady);
            Assert.AreEqual(F.ServerTime, state.ServerTime);
            Assert.AreEqual("starter_12x12", state.PlotId);
            Assert.AreEqual(12, state.GridWidth);
            Assert.AreEqual(12, state.GridHeight);
            Assert.AreEqual(2, state.Fixed.Length);
            Assert.AreEqual(new ClientFacilityRect(0, 4, 5, 4), state.Fixed[0].Rect);
            Assert.AreEqual(ClientFacilityVocabulary.FixedRamp, state.Fixed[1].Type);
            Assert.AreEqual(new ClientFacilityRect(5, 0, 3, 12), state.DockZones[0]);
            Assert.AreEqual(2, state.StorageZones.Length);
            Assert.AreSame(state.YardZones, state.ZonesFor("yard"));

            Assert.AreEqual(2, state.Structures.Length);
            var ramp = state.Structures[0];
            Assert.AreEqual(F.RampId, ramp.StructureId);
            Assert.AreEqual(ClientFacilityVocabulary.UnderConstruction, ramp.Status);
            Assert.IsFalse(ramp.IsCompleted);
            Assert.AreEqual("", ramp.CompletedAt);
            var waiting = state.Structures[1];
            Assert.IsTrue(waiting.IsCompleted);
            Assert.IsTrue(waiting.XpClaimable);
            Assert.AreEqual(new ClientFacilityRect(8, 0, 3, 4), waiting.Rect);

            Assert.IsTrue(state.Construction.Active);
            Assert.AreEqual(F.RampId, state.Construction.StructureId);
            Assert.AreEqual(555000L, state.Construction.RemainingMs);
            Assert.AreEqual(1, state.Capacity.LoadingDocks);

            Assert.IsTrue(state.TryGetNextBuild("storage_section", out var storage));
            Assert.AreEqual("storage", storage.Zone);
            Assert.AreEqual(1, storage.NextOrdinal);
            Assert.AreEqual("2480000", storage.Price);
            Assert.AreEqual(1800000L, storage.DurationMs);
            Assert.AreEqual(4, storage.RequiredLevel);
            Assert.AreEqual(50, storage.Effects.StorageUnits);
            Assert.AreEqual("10000", storage.Effects.FeePerLoadBonus);
            Assert.AreEqual(4, storage.AllowedRotationCount);
            Assert.IsTrue(state.TryGetNextBuild("extra_ramp", out var extra));
            Assert.IsTrue(extra.AllowsRotation(180));
            Assert.IsFalse(extra.AllowsRotation(90));
            Assert.AreEqual(1, extra.Effects.LoadingDocks);
            Assert.AreEqual("0", extra.Effects.FeePerLoadBonus);

            Assert.AreEqual(5000, state.CancelRefund.RefundBps);
            Assert.AreEqual(10000, state.CancelRefund.Ad.RefundBps);
            Assert.AreEqual(3, state.CancelRefund.Ad.RemainingToday);
            Assert.IsFalse(state.CancelRefund.Ad.VerificationAvailable);
            Assert.AreEqual("LGC", state.Currency);
            Assert.AreEqual(2, state.Scale);
        }

        [Test]
        public void ReadyState_ThroughEnvelope()
        {
            Assert.IsTrue(ClientEnvelope.TryParse(F.Envelope(F.ReadyState()), out var envelope, out _));
            Assert.IsTrue(ClientFacilityParser.TryParseState(envelope, out var state));
            Assert.AreEqual(F.ServerTime, state.ServerTime);
            Assert.IsFalse(state.Construction.Active);
            Assert.AreEqual(0, state.Structures.Length);
        }

        [Test]
        public void UnknownFields_AreTolerated()
        {
            var result = F.BuildingState();
            result["futureField"] = F.Map("anything", 1L);
            ((Dictionary<string, object>)result["grid"])["depth"] = 3L;
            ((Dictionary<string, object>)((List<object>)result["structures"])[0])["speedUps"] = F.Items();
            ((Dictionary<string, object>)((List<object>)result["nextBuilds"])[0])["badge"] = "new";
            ((Dictionary<string, object>)((Dictionary<string, object>)((List<object>)result["nextBuilds"])[0])["effects"])["futureEffect"] = 9L;
            ((Dictionary<string, object>)result["cancelRefund"])["note"] = "x";
            Assert.IsTrue(ClientFacilityParser.TryParseState(result, F.ServerTime, out var state));
            Assert.AreEqual(2, state.Structures.Length);
        }

        [Test]
        public void NotReadyStates_Parse()
        {
            Assert.IsTrue(ClientFacilityParser.TryParseState(
                F.Map("hasCompany", false, "economyReady", false, "facilityReady", false), F.ServerTime, out var none));
            Assert.IsFalse(none.HasCompany);
            Assert.AreEqual(0, none.NextBuilds.Length);

            Assert.IsTrue(ClientFacilityParser.TryParseState(
                F.Map("hasCompany", true, "economyReady", true, "facilityReady", false, "currency", "LGC", "scale", 2L),
                F.ServerTime, out var unprovisioned));
            Assert.IsTrue(unprovisioned.EconomyReady);
            Assert.IsFalse(unprovisioned.FacilityReady);
            Assert.AreEqual("LGC", unprovisioned.Currency);
        }

        [Test]
        public void NotReadyStates_RejectContradictions()
        {
            Assert.IsFalse(Parses(F.Map("hasCompany", false, "economyReady", true, "facilityReady", false, "currency", "LGC", "scale", 2L)));
            Assert.IsFalse(Parses(F.Map("hasCompany", true, "economyReady", false, "facilityReady", true)));
            Assert.IsFalse(Parses(F.Map("hasCompany", true, "economyReady", true, "facilityReady", false)), "economy ready needs currency");
            Assert.IsFalse(Parses(F.Map("hasCompany", true, "economyReady", false)));
            Assert.IsFalse(Parses(null));
            Assert.IsFalse(Parses("state"));
        }

        static IEnumerable<TestCaseData> MalformedStates()
        {
            yield return Case("missing grid", s => s.Remove("grid"));
            yield return Case("grid too big", s => s["grid"] = F.Map("width", 33L, "height", 12L));
            yield return Case("grid as strings", s => s["grid"] = F.Map("width", "12", "height", "12"));
            yield return Case("grid as double", s => s["grid"] = F.Map("width", 12.0, "height", 12L));
            yield return Case("no fixed", s => s["fixed"] = F.Items());
            yield return Case("fixed outside plot", s => s["fixed"] = F.Items(
                F.Map("fixedId", "starter_building", "type", "building", "x", 10L, "y", 4L, "w", 5L, "h", 4L)));
            yield return Case("fixed overlap", s => s["fixed"] = F.Items(
                F.Map("fixedId", "a", "type", "building", "x", 0L, "y", 4L, "w", 5L, "h", 4L),
                F.Map("fixedId", "b", "type", "ramp", "x", 4L, "y", 5L, "w", 3L, "h", 2L)));
            yield return Case("unknown fixed type", s => s["fixed"] = F.Items(
                F.Map("fixedId", "a", "type", "silo", "x", 0L, "y", 4L, "w", 5L, "h", 4L)));
            yield return Case("missing yard", s => ((Dictionary<string, object>)s["zones"]).Remove("yard"));
            yield return Case("zone outside plot", s => ((Dictionary<string, object>)s["zones"])["dock"] = F.Items(F.Rect(5, 1, 3, 12)));
            yield return Case("bad structure id", s => Structure(s)["structureId"] = "NOT-A-HASH");
            yield return Case("unknown structure type", s => Structure(s)["structureType"] = "silo");
            yield return Case("bad rotation", s => Structure(s)["rotation"] = 45L);
            yield return Case("structure outside plot", s => Structure(s)["x"] = 11L);
            yield return Case("unknown status", s => Structure(s)["status"] = "demolished");
            yield return Case("bad finishAt", s => Structure(s)["finishAt"] = "tomorrow");
            yield return Case("missing completedAt", s => Structure(s).Remove("completedAt"));
            yield return Case("completed without completedAt", s => Structure(s)["status"] = "completed");
            yield return Case("claimable while building", s => Structure(s)["xpClaimable"] = true);
            yield return Case("duplicate structure", s => s["structures"] = F.Items(F.RampUnderConstruction(), F.RampUnderConstruction()));
            yield return Case("missing construction", s => s.Remove("construction"));
            yield return Case("construction of unknown structure", s =>
                ((Dictionary<string, object>)s["construction"])["structureId"] = new string('d', 64));
            yield return Case("construction of completed structure", s =>
                ((Dictionary<string, object>)s["construction"])["structureId"] = F.WaitingId);
            yield return Case("negative remaining", s => ((Dictionary<string, object>)s["construction"])["remainingMs"] = -1L);
            yield return Case("missing capacity", s => s.Remove("capacity"));
            yield return Case("unknown next type", s => NextBuild(s)["structureType"] = "silo");
            yield return Case("unknown zone", s => NextBuild(s)["zone"] = "roof");
            yield return Case("number price", s => NextBuild(s)["price"] = 1550000L);
            yield return Case("zero price", s => NextBuild(s)["price"] = "0");
            yield return Case("bad rotations", s => NextBuild(s)["allowedRotations"] = F.Items(0L, 45L));
            yield return Case("duplicate rotations", s => NextBuild(s)["allowedRotations"] = F.Items(0L, 0L));
            yield return Case("no rotations", s => NextBuild(s)["allowedRotations"] = F.Items());
            yield return Case("limit with price", s => NextBuild(s)["limitReached"] = true);
            yield return Case("duplicate next type", s => ((List<object>)s["nextBuilds"]).Add(
                F.NextBuild("extra_ramp", "dock", 1, "1", 1000, 1, 3, 2, F.Items(0L), F.Map())));
            yield return Case("negative effect", s => ((Dictionary<string, object>)NextBuild(s)["effects"])["loadingDocks"] = -1L);
            yield return Case("fee as number", s => ((Dictionary<string, object>)NextBuild(s)["effects"])["feePerLoadBonus"] = 10000L);
            yield return Case("ad refund below base", s =>
                ((Dictionary<string, object>)((Dictionary<string, object>)s["cancelRefund"])["ad"])["refundBps"] = 100L);
            yield return Case("unknown verification", s =>
                ((Dictionary<string, object>)((Dictionary<string, object>)s["cancelRefund"])["ad"])["verification"] = "maybe");
            yield return Case("bad currency", s => s["currency"] = "LG");
            yield return Case("missing scale", s => s.Remove("scale"));
        }

        [TestCaseSource(nameof(MalformedStates))]
        public void MalformedState_IsRejected(Action<Dictionary<string, object>> breakIt)
        {
            var result = F.BuildingState();
            Assert.IsTrue(Parses(result), "baseline");
            result = F.BuildingState();
            breakIt(result);
            Assert.IsFalse(Parses(result));
        }

        [Test]
        public void LimitReachedRow_HasNoTier()
        {
            var result = F.ReadyState();
            var row = (Dictionary<string, object>)((List<object>)result["nextBuilds"])[2];
            row["nextOrdinal"] = null;
            row["price"] = null;
            row["durationMs"] = null;
            row["requiredLevel"] = null;
            row["limitReached"] = true;
            Assert.IsTrue(ClientFacilityParser.TryParseState(result, F.ServerTime, out var state));
            Assert.IsTrue(state.TryGetNextBuild("storage_section", out var storage));
            Assert.IsTrue(storage.LimitReached);
            Assert.IsFalse(storage.HasNext);
            Assert.AreEqual("", storage.Price);

            row["locked"] = true;
            Assert.IsFalse(Parses(result), "a row without a tier cannot be level-locked");
        }

        // ----- Command results -----

        [Test]
        public void CommandResults_Parse()
        {
            Assert.IsTrue(ClientFacilityParser.TryParsePlace(F.PlaceResult(), out var place));
            Assert.AreEqual(F.RampId, place.StructureId);
            Assert.AreEqual("1550000", place.Price);
            Assert.AreEqual("2810000", place.Balance);
            Assert.AreEqual(2, place.Scale);

            Assert.IsTrue(ClientFacilityParser.TryParseCancel(F.CancelResult(F.RampId), out var cancel));
            Assert.AreEqual("775000", cancel.Refund);
            Assert.IsFalse(cancel.AdRefund);
            Assert.AreEqual(-1, cancel.AdRefundsRemainingToday);

            Assert.IsTrue(ClientFacilityParser.TryParseClaim(F.ClaimResult(F.WaitingId), out var claim));
            Assert.AreEqual(30, claim.Xp);
            Assert.AreEqual(3, claim.Level);

            Assert.IsTrue(ClientFacilityParser.TryParseProvision(
                F.Map("facilityReady", true, "offlineReady", true, "catalogVersion", "lc_dev_facility_v2", "rulesVersion", "lc_dev_offline_v2", "extra", 1L),
                out var provision));
            Assert.AreEqual("lc_dev_facility_v2", provision.CatalogVersion);
        }

        [Test]
        public void CommandResults_RejectMalformed()
        {
            var place = F.PlaceResult();
            place["price"] = 1550000L;
            Assert.IsFalse(ClientFacilityParser.TryParsePlace(place, out _));
            place = F.PlaceResult();
            place["status"] = "completed";
            Assert.IsFalse(ClientFacilityParser.TryParsePlace(place, out _));
            place = F.PlaceResult();
            place.Remove("operationId");
            Assert.IsFalse(ClientFacilityParser.TryParsePlace(place, out _));

            var cancel = F.CancelResult(F.RampId);
            cancel["adRefundsRemainingToday"] = 2L;
            Assert.IsFalse(ClientFacilityParser.TryParseCancel(cancel, out _), "remaining count only with an ad refund");
            cancel = F.CancelResult(F.RampId);
            cancel.Remove("adRefundsRemainingToday");
            Assert.IsFalse(ClientFacilityParser.TryParseCancel(cancel, out _));

            var claim = F.ClaimResult(F.WaitingId);
            claim["xp"] = "30";
            Assert.IsFalse(ClientFacilityParser.TryParseClaim(claim, out _));
            Assert.IsFalse(ClientFacilityParser.TryParseProvision(
                F.Map("facilityReady", false, "offlineReady", true, "catalogVersion", "v", "rulesVersion", "r"), out _));
        }

        // ----- Requests -----

        [Test]
        public void Requests_FollowTheAllowlists()
        {
            var place = ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1, 5, 0, 0));
            Assert.IsTrue(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure, place));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.CancelConstruction, place));

            var withPrice = ClientFacilityRequests.PlacePayload("extra_ramp", 1, 5, 0, 0);
            withPrice["price"] = "1550000";
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(
                ClientFacilityCallables.PlaceStructure, ClientValue.CommandRequest("key_1", withPrice)));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1, 5, 0, 45))));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("silo", 1, 5, 0, 0))));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("bad key!", ClientFacilityRequests.PlacePayload("extra_ramp", 1, 5, 0, 0))));

            var cancel = ClientValue.CommandRequest("key_2", ClientFacilityRequests.StructurePayload(F.RampId));
            Assert.IsTrue(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.CancelConstruction, cancel));
            Assert.IsTrue(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.ClaimStructureCompletion, cancel));
            var withAd = ClientFacilityRequests.StructurePayload(F.RampId);
            withAd["adRewardId"] = "reward_1";
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(
                ClientFacilityCallables.CancelConstruction, ClientValue.CommandRequest("key_2", withAd)), "no ad refund yet");

            Assert.IsTrue(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.ProvisionCompanyStarterFacility,
                ClientValue.CommandRequest("key_3", ClientFacilityRequests.EmptyPayload())));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.ProvisionCompanyStarterFacility,
                ClientValue.CommandRequest("key_3", ClientFacilityRequests.StructurePayload(F.RampId))));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientCallableCatalog.AcceptContract, place));

            Assert.IsTrue(ClientFacilityRequests.TryValidateReadRequest(ClientFacilityRequests.ReadRequest()));
            Assert.IsFalse(ClientFacilityRequests.TryValidateReadRequest(ClientValue.ReadRequest(10)));
        }

        // ----- Sessions -----

        [Test]
        public void ReadSession_GatesThenReadsOnce()
        {
            var calls = 0;
            var session = new ClientFacilityReadSession();
            session.SetAsyncInvoker((name, payload, completed, failed) =>
            {
                calls++;
                Assert.AreEqual(ClientFacilityCallables.GetMyFacilityState, name);
                Assert.AreEqual(1, payload.Count);
                completed(F.Envelope(F.ReadyState()));
            });

            ClientFacilityReadOutcome outcome = default;
            session.ReadAsync(ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault);
            Assert.AreEqual(0, calls);

            ClientConnectionAuthorization.ApproveForTests();
            session.ReadAsync(ReadyStatus(), false, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.MissingAuth, outcome.Fault);
            Assert.AreEqual(0, calls);

            session.ReadAsync(ReadyStatus(), true, o => outcome = o);
            Assert.IsTrue(outcome.Ok);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(12, outcome.State.GridWidth);
        }

        [Test]
        public void ReadSession_MalformedAndDuplicate()
        {
            ClientConnectionAuthorization.ApproveForTests();
            Action<object> held = null;
            var session = new ClientFacilityReadSession();
            session.SetAsyncInvoker((name, payload, completed, failed) => held = completed);

            var outcomes = new List<ClientFacilityReadOutcome>();
            session.ReadAsync(ReadyStatus(), true, outcomes.Add);
            session.ReadAsync(ReadyStatus(), true, outcomes.Add);
            Assert.AreEqual(1, outcomes.Count);
            Assert.AreEqual(ClientCallableFault.DuplicateInFlight, outcomes[0].Fault);
            Assert.AreEqual(1, session.InvokeCount);

            var broken = F.ReadyState();
            broken.Remove("grid");
            held(F.Envelope(broken));
            Assert.AreEqual(2, outcomes.Count);
            Assert.AreEqual(ClientCallableFault.MalformedResponse, outcomes[1].Fault);
            Assert.IsNull(outcomes[1].State);
            Assert.IsFalse(session.InFlight);
        }

        [Test]
        public void CommandSession_InvalidPayload_NeverInvokes()
        {
            BindLocal();
            var calls = 0;
            var session = CommandSession(() => calls++, null);
            var payload = ClientFacilityRequests.PlacePayload("extra_ramp", 1, 5, 0, 0);
            payload["companyId"] = "someone";
            ClientCommandOutcome outcome = default;
            session.ExecuteAsync(ClientFacilityCallables.PlaceStructure, ReadyStatus(), true,
                ClientValue.CommandRequest("key_1", payload), o => outcome = o);
            Assert.AreEqual("INVALID_ARGUMENT", outcome.DetailsCode);
            Assert.AreEqual(0, calls);

            session.ExecuteAsync(ClientCallableCatalog.AcceptContract, ReadyStatus(), true,
                ClientValue.CommandRequest("key_1", ClientValue.AcceptContractPayload("c1")), o => outcome = o);
            Assert.AreEqual(ClientCallableFault.NonRetryableCommand, outcome.Fault);
            Assert.AreEqual(0, calls);
        }

        [Test]
        public void CommandSession_ServerError_IsSurfacedWithoutRetry()
        {
            BindLocal();
            var calls = 0;
            var session = CommandSession(() => calls++, new ClientCommandException("FACILITY_CELL_OCCUPIED"));
            var outcomes = new List<ClientCommandOutcome>();
            session.ExecuteAsync(ClientFacilityCallables.PlaceStructure, ReadyStatus(), true,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1, 5, 0, 0)), outcomes.Add);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, outcomes.Count);
            Assert.AreEqual("FACILITY_CELL_OCCUPIED", outcomes[0].DetailsCode);
            Assert.AreEqual(ClientCallableFault.NonRetryableCommand, outcomes[0].Fault);
            Assert.IsFalse(ClientCallableErrors.MayRetryCommand(outcomes[0].Fault));
        }

        [Test]
        public void CommandSession_TimeoutAndHold()
        {
            BindLocal();
            var calls = 0;
            var session = CommandSession(() => calls++, new TimeoutException());
            ClientCommandOutcome outcome = default;
            session.ExecuteAsync(ClientFacilityCallables.ClaimStructureCompletion, ReadyStatus(), true,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.StructurePayload(F.WaitingId)), o => outcome = o);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(ClientCallableFault.Timeout, outcome.Fault);
            Assert.IsTrue(ClientFacilityCommandFaults.IsUncertain(outcome.Fault));

            session = CommandSession(() => calls++, new ClientCommandException("LIVE_HOLD"));
            session.ExecuteAsync(ClientFacilityCallables.ProvisionCompanyStarterFacility, ReadyStatus(), true,
                ClientValue.CommandRequest("key_2", ClientFacilityRequests.EmptyPayload()), o => outcome = o);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault);
            Assert.AreEqual(2, calls);
        }

        [Test]
        public void CommandSession_SuccessEnvelopeAndInFlight()
        {
            BindLocal();
            Action<object> held = null;
            var session = new ClientFacilityCommandSession();
            session.SetAsyncInvoker((name, request, completed, failed) => held = completed);
            var outcomes = new List<ClientCommandOutcome>();
            var request = ClientValue.CommandRequest("key_1", ClientFacilityRequests.StructurePayload(F.RampId));
            session.ExecuteAsync(ClientFacilityCallables.CancelConstruction, ReadyStatus(), true, request, outcomes.Add);
            session.ExecuteAsync(ClientFacilityCallables.CancelConstruction, ReadyStatus(), true, request, outcomes.Add);
            Assert.AreEqual(ClientCallableFault.DuplicateInFlight, outcomes[0].Fault);
            Assert.AreEqual(1, session.InvokeCount);
            held(F.Envelope(F.CancelResult(F.RampId)));
            Assert.IsTrue(outcomes[1].Ok);
            Assert.IsTrue(ClientFacilityParser.TryParseCancel(outcomes[1].Envelope.Result, out var cancel));
            Assert.AreEqual(F.RampId, cancel.StructureId);
        }

        [Test]
        public void CommandSession_UnapprovedConnection_NeverInvokes()
        {
            var calls = 0;
            var session = CommandSession(() => calls++, null);
            ClientCommandOutcome outcome = default;
            session.ExecuteAsync(ClientFacilityCallables.PlaceStructure, ReadyStatus(), true,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1, 5, 0, 0)), o => outcome = o);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault);
            Assert.AreEqual(0, calls);
        }

        [Test]
        public void LiveInvoker_CommandsStayOnHold()
        {
            BindLocal();
            Exception failure = null;
            ClientFacilityFunctionsInvoker.Command(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1, 5, 0, 0)),
                _ => Assert.Fail("no live call"), e => failure = e);
            Assert.IsInstanceOf<ClientCommandException>(failure);
            Assert.AreEqual("LIVE_HOLD", ((ClientCommandException)failure).DetailsCode);
            Assert.AreEqual(1, ClientFacilityFunctionsInvoker.CommandDispatchAttempts);
            Assert.AreEqual(0, ClientFacilityFunctionsInvoker.CommandCallAsyncAttempts);

            failure = null;
            ClientFacilityFunctionsInvoker.Read(ClientFacilityCallables.PlaceStructure, ClientFacilityRequests.ReadRequest(),
                _ => Assert.Fail("not a read"), e => failure = e);
            Assert.IsInstanceOf<InvalidOperationException>(failure);
        }

        // ----- Helpers -----

        static TestCaseData Case(string name, Action<Dictionary<string, object>> breakIt)
        {
            return new TestCaseData(breakIt).SetName("MalformedState_IsRejected(" + name + ")");
        }

        static Dictionary<string, object> Structure(Dictionary<string, object> state)
        {
            return (Dictionary<string, object>)((List<object>)state["structures"])[0];
        }

        static Dictionary<string, object> NextBuild(Dictionary<string, object> state)
        {
            return (Dictionary<string, object>)((List<object>)state["nextBuilds"])[0];
        }

        static bool Parses(object result)
        {
            return ClientFacilityParser.TryParseState(result, F.ServerTime, out _);
        }

        static ClientFacilityCommandSession CommandSession(Action counted, Exception failWith)
        {
            var session = new ClientFacilityCommandSession();
            session.SetAsyncInvoker((name, request, completed, failed) =>
            {
                counted();
                if (failWith != null)
                    failed(failWith);
                else
                    completed(F.Envelope(F.PlaceResult()));
            });
            return session;
        }

        void BindLocal()
        {
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator,
                ClientProtocol.DemoProjectId,
                "local-app",
                "fake-api-key",
                "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort,
                ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin,
                ClientProtocol.FunctionsRegion);
            ClientJobsRuntime.BindForTests(ReadyStatus(), new ClientReadSession(), _settings);
        }

        static ClientBackendStatus ReadyStatus()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator,
                ClientConnectionDecision.ConnectToEmulator,
                ClientBackendPhase.Ready,
                "");
        }
    }
}
