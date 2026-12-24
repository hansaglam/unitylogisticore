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
        public void ReadyState_ParsesTheV3LayoutHintsAndRefunds()
        {
            Assert.IsTrue(ClientFacilityParser.TryParseState(F.BuildingState(), F.ServerTime, out var state));
            Assert.IsTrue(state.HasCompany && state.EconomyReady && state.FacilityReady);
            Assert.AreEqual(F.ServerTime, state.ServerTime);
            Assert.AreEqual("starter_46x24", state.PlotId);
            Assert.AreEqual(46, state.GridWidth);
            Assert.AreEqual(24, state.GridHeight);
            Assert.AreEqual(2, state.CellMeters);
            Assert.AreEqual("ankara", state.FacilityCityId);
            Assert.AreEqual(new ClientFacilityRect(17, 1, 12, 8), state.Building);
            Assert.AreEqual(new ClientFacilityRect(0, 19, 1, 4), state.Gate);
            Assert.AreEqual(ClientFacilityVocabulary.DockFaceSouth, state.DockFace);

            Assert.AreEqual(5, state.DockSlots.Length);
            Assert.IsTrue(state.DockSlots[0].IsFixed && state.DockSlots[0].HasRamp);
            Assert.IsTrue(state.DockSlots[1].IsFixed);
            Assert.AreEqual(ClientFacilityVocabulary.SlotUnderConstruction, state.DockSlots[2].State);
            Assert.IsFalse(state.DockSlots[2].HasRamp, "a ramp under construction takes no truck");
            Assert.AreEqual(ClientFacilityVocabulary.SlotEmpty, state.DockSlots[4].State);
            Assert.AreEqual(new ClientFacilityRect(30, 9, 2, 2), state.DockSlots[2].Ramp);
            Assert.AreEqual(new ClientFacilityRect(30, 11, 2, 8), state.DockSlots[2].Bay);
            Assert.AreEqual(new ClientFacilityRect(10, 11, 2, 8), state.DockSlots[2].Waiting);
            Assert.IsTrue(state.DockSlots[2].HasWing);
            Assert.AreEqual(new ClientFacilityRect(29, 3, 4, 6), state.DockSlots[2].Wing);
            Assert.IsFalse(state.DockSlots[0].HasWing, "a fixed slot stands on the base building");
            Assert.AreEqual(new ClientFacilityRect(13, 2, 4, 6), state.ColdRoomSlot.Rect);
            Assert.AreEqual(ClientFacilityVocabulary.SlotCompleted, state.ColdRoomSlot.State);
            Assert.AreEqual(4, state.ClosedZones.Length);
            Assert.AreEqual(ClientFacilityVocabulary.EntryLane, state.ClosedZones[0].ZoneId);
            Assert.AreEqual(new ClientFacilityRect(0, 19, 45, 2), state.ClosedZones[0].Rect);
            Assert.AreEqual(ClientFacilityVocabulary.ExitLane, state.ClosedZones[1].ZoneId);
            Assert.AreEqual(new ClientFacilityRect(0, 21, 45, 2), state.ClosedZones[1].Rect);

            Assert.AreEqual(2, state.Structures.Length);
            var ramp = state.Structures[0];
            Assert.AreEqual(F.RampId, ramp.StructureId);
            Assert.AreEqual(3, ramp.Slot);
            Assert.AreEqual(ClientFacilityVocabulary.UnderConstruction, ramp.Status);
            Assert.IsFalse(ramp.IsCompleted);
            Assert.AreEqual("", ramp.CompletedAt);
            var cold = state.Structures[1];
            Assert.AreEqual(ClientFacilityVocabulary.ColdRoom, cold.StructureType);
            Assert.AreEqual(0, cold.Slot, "the cold room has no dock slot");
            Assert.IsTrue(cold.IsCompleted);
            Assert.IsTrue(cold.XpClaimable);
            Assert.AreEqual(new ClientFacilityRect(13, 2, 4, 6), cold.Rect);

            Assert.IsTrue(state.Construction.Active);
            Assert.AreEqual(F.RampId, state.Construction.StructureId);
            Assert.AreEqual(555000L, state.Construction.RemainingMs);
            Assert.AreEqual(2, state.Capacity.LoadingDocks);
            Assert.AreEqual(2, state.Capacity.QueueSlots);
            Assert.IsTrue(state.Capacity.ColdRoom);

            Assert.IsTrue(state.TryGetNextBuild("extra_ramp", out var extra));
            Assert.AreEqual(2, extra.NextOrdinal);
            Assert.AreEqual(4, extra.Slot);
            Assert.AreEqual("3100000", extra.Price);
            Assert.AreEqual(900000L, extra.DurationMs);
            Assert.AreEqual(6, extra.RequiredLevel);
            Assert.AreEqual(1, extra.Effects.LoadingDocks);
            Assert.AreEqual(1, extra.Effects.QueueSlots);
            Assert.AreEqual(0, extra.Effects.ColdRoom);
            Assert.IsTrue(state.TryGetNextBuild("cold_room", out var coldRow));
            Assert.IsTrue(coldRow.LimitReached);
            Assert.AreEqual(0, coldRow.Slot);
            Assert.AreEqual(1, coldRow.Effects.ColdRoom);

            Assert.AreEqual(5000, state.CancelRefund.RefundBps);
            Assert.AreEqual(10000, state.CancelRefund.Ad.RefundBps);
            Assert.AreEqual(3, state.CancelRefund.Ad.RemainingToday);
            Assert.IsFalse(state.CancelRefund.Ad.VerificationAvailable);
            Assert.AreEqual("LGC", state.Currency);
            Assert.AreEqual(2, state.Scale);
        }

        [Test]
        public void ReadyState_NextColdRoomHasNoSlot()
        {
            Assert.IsTrue(ClientFacilityParser.TryParseState(F.ReadyState(), F.ServerTime, out var state));
            Assert.IsTrue(state.TryGetNextBuild("cold_room", out var cold));
            Assert.IsTrue(cold.HasNext);
            Assert.AreEqual(0, cold.Slot);
            var missing = F.ReadyState();
            NextBuildAt(missing, 1).Remove("slot");
            Assert.IsTrue(Parses(missing), "an absent slot reads as none");
            var withSlot = F.ReadyState();
            NextBuildAt(withSlot, 1)["slot"] = 3L;
            Assert.IsFalse(Parses(withSlot), "the cold room never has a dock slot");
        }

        static Dictionary<string, object> Bonus(object from, object to, object coldFrom, object coldTo)
        {
            return F.Map(
                "standard", F.Map("fromBps", from, "toBps", to),
                "coldChain", F.Map("fromBps", coldFrom, "toBps", coldTo));
        }

        [Test]
        public void DepotBonus_IsReadAsStated_AndNoneWhenTheServerHasNone()
        {
            var result = F.ReadyState();
            NextBuildAt(result, 0)["depotBonus"] = Bonus(1500L, 1700L, 500L, 700L);
            NextBuildAt(result, 1)["depotBonus"] = null;
            Assert.IsTrue(ClientFacilityParser.TryParseState(result, F.ServerTime, out var state));
            Assert.IsTrue(state.TryGetNextBuild("extra_ramp", out var ramp));
            Assert.IsTrue(ramp.DepotBonus.HasValue);
            Assert.AreEqual(1500, ramp.DepotBonus.StandardFromBps);
            Assert.AreEqual(1700, ramp.DepotBonus.StandardToBps);
            Assert.AreEqual(500, ramp.DepotBonus.ColdFromBps);
            Assert.AreEqual(700, ramp.DepotBonus.ColdToBps);
            Assert.IsTrue(state.TryGetNextBuild("cold_room", out var cold));
            Assert.IsFalse(cold.DepotBonus.HasValue);
            Assert.IsTrue(ClientFacilityParser.TryParseState(F.ReadyState(), F.ServerTime, out var older), "an older server states none");
            Assert.IsTrue(older.TryGetNextBuild("extra_ramp", out var plain));
            Assert.IsFalse(plain.DepotBonus.HasValue);
        }

        [Test]
        public void DemoServer_StatesADepotBonusForEveryNextBuild()
        {
            for (var ramps = 0; ramps <= 3; ramps++)
            {
                foreach (var room in new[] { false, true })
                {
                    var ramp = LogistiCore.UI.FacilityDemoBuildSource.DemoBonus(ramps, room, false);
                    var cold = LogistiCore.UI.FacilityDemoBuildSource.DemoBonus(ramps, room, true);
                    Assert.AreEqual(ramps < 3, ramp.HasValue);
                    Assert.AreEqual(!room, cold.HasValue);
                    if (ramp.HasValue)
                        Assert.IsTrue(ramp.StandardTo > ramp.StandardFrom && ramp.ColdTo > ramp.ColdFrom);
                    if (cold.HasValue)
                        Assert.IsTrue(cold.StandardTo == cold.StandardFrom && cold.ColdTo > cold.ColdFrom);
                }
            }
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
            yield return Case("grid too big", s => s["grid"] = F.Map("width", 65L, "height", 22L));
            yield return Case("grid as strings", s => s["grid"] = F.Map("width", "30", "height", "22"));
            yield return Case("grid as double", s => s["grid"] = F.Map("width", 30.0, "height", 22L));
            yield return Case("missing facilityCityId", s => s.Remove("facilityCityId"));
            yield return Case("missing cellMeters", s => s.Remove("cellMeters"));
            yield return Case("unknown dock face", s => s["dockFace"] = "north");
            yield return Case("building outside plot", s => s["building"] = F.Rect(25, 1, 12, 8));
            yield return Case("four dock slots", s => ((List<object>)s["dockSlots"]).RemoveAt(4));
            yield return Case("slots out of order", s => ((List<object>)s["dockSlots"]).Reverse());
            yield return Case("fixed slot after a free one", s => ((List<object>)s["dockSlots"])[2] = F.DockSlot(3, "fixed"));
            yield return Case("fixed flag without fixed state", s =>
                ((Dictionary<string, object>)((List<object>)s["dockSlots"])[0])["state"] = "completed");
            yield return Case("unknown slot state", s =>
                ((Dictionary<string, object>)((List<object>)s["dockSlots"])[4])["state"] = "demolished");
            yield return Case("ramp on the lane", s =>
                ((Dictionary<string, object>)((List<object>)s["dockSlots"])[4])["ramp"] = F.Rect(14, 19, 2, 2));
            yield return Case("ramp inside the building", s =>
                ((Dictionary<string, object>)((List<object>)s["dockSlots"])[4])["ramp"] = F.Rect(14, 7, 2, 2));
            yield return Case("missing cold room slot", s => s.Remove("coldRoomSlot"));
            yield return Case("cold room slot fixed state", s => ((Dictionary<string, object>)s["coldRoomSlot"])["state"] = "fixed");
            yield return Case("no closed zones", s => s["closedZones"] = F.Items());
            yield return Case("no truck lane", s => s["closedZones"] = F.Items(F.Map("zoneId", "dock_apron", "x", 5L, "y", 11L, "w", 12L, "h", 8L)));
            yield return Case("duplicate zone id", s => ((List<object>)s["closedZones"]).Add(
                F.Map("zoneId", "entry_lane", "x", 0L, "y", 19L, "w", 30L, "h", 2L)));
            yield return Case("v2 fixed and zones only", s =>
            {
                s.Remove("dockSlots");
                s["fixed"] = F.Items();
                s["zones"] = F.Map();
            });
            yield return Case("bad structure id", s => Structure(s)["structureId"] = "NOT-A-HASH");
            yield return Case("unknown structure type", s => Structure(s)["structureType"] = "silo");
            yield return Case("removed type waiting_area", s => Structure(s)["structureType"] = "waiting_area");
            yield return Case("removed type storage_section", s => Structure(s)["structureType"] = "storage_section");
            yield return Case("ramp without slot", s => Structure(s)["slot"] = null);
            yield return Case("ramp slot 6", s => Structure(s)["slot"] = 6L);
            yield return Case("structure outside plot", s => Structure(s)["x"] = 45L);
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
                ((Dictionary<string, object>)s["construction"])["structureId"] = F.ColdRoomId);
            yield return Case("negative remaining", s => ((Dictionary<string, object>)s["construction"])["remainingMs"] = -1L);
            yield return Case("missing capacity", s => s.Remove("capacity"));
            yield return Case("queue slots differ from ramps", s => s["capacity"] = F.Map("loadingDocks", 3L, "queueSlots", 2L, "coldRoom", true));
            yield return Case("six ramps", s => s["capacity"] = F.Map("loadingDocks", 6L, "queueSlots", 6L, "coldRoom", true));
            yield return Case("cold room as number", s => s["capacity"] = F.Map("loadingDocks", 2L, "queueSlots", 2L, "coldRoom", 1L));
            yield return Case("v2 capacity", s => s["capacity"] = F.Map("loadingDocks", 2L, "queueSlots", 2L, "storageUnits", 0L));
            yield return Case("unknown next type", s => NextBuild(s)["structureType"] = "silo");
            yield return Case("removed next type", s => NextBuild(s)["structureType"] = "waiting_area");
            yield return Case("next ramp without slot", s => NextBuild(s)["slot"] = null);
            yield return Case("number price", s => NextBuild(s)["price"] = 1550000L);
            yield return Case("zero price", s => NextBuild(s)["price"] = "0");
            yield return Case("limit with price", s => NextBuild(s)["limitReached"] = true);
            yield return Case("duplicate next type", s => ((List<object>)s["nextBuilds"]).Add(
                F.NextBuild("extra_ramp", 1, 3, "1", 1000, 1, F.Map())));
            yield return Case("negative effect", s => ((Dictionary<string, object>)NextBuild(s)["effects"])["loadingDocks"] = -1L);
            yield return Case("effect as string", s => ((Dictionary<string, object>)NextBuild(s)["effects"])["coldRoom"] = "1");
            yield return Case("bonus as number", s => NextBuild(s)["depotBonus"] = 1700L);
            yield return Case("bonus without cold cargo", s => ((Dictionary<string, object>)(NextBuild(s)["depotBonus"] = Bonus(1500L, 1700L, 500L, 700L))).Remove("coldChain"));
            yield return Case("bonus that falls", s => NextBuild(s)["depotBonus"] = Bonus(1700L, 1500L, 500L, 700L));
            yield return Case("bonus as string", s => NextBuild(s)["depotBonus"] = Bonus("1500", 1700L, 500L, 700L));
            yield return Case("bonus at the limit", s => NextBuildAt(s, 1)["depotBonus"] = Bonus(1500L, 1500L, 500L, 1500L));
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
            ((List<object>)result["nextBuilds"])[0] = F.LimitReached("extra_ramp", F.Map("loadingDocks", 1L, "queueSlots", 1L));
            Assert.IsTrue(ClientFacilityParser.TryParseState(result, F.ServerTime, out var state));
            Assert.IsTrue(state.TryGetNextBuild("extra_ramp", out var ramp));
            Assert.IsTrue(ramp.LimitReached);
            Assert.IsFalse(ramp.HasNext);
            Assert.AreEqual("", ramp.Price);
            Assert.AreEqual(0, ramp.Slot);
            Assert.IsFalse(state.TryGetTarget(ramp, out _), "no place when every slot is taken");

            NextBuildAt(result, 0)["slot"] = 5L;
            Assert.IsFalse(Parses(result), "a row without a tier has no slot");
            NextBuildAt(result, 0)["slot"] = null;
            NextBuildAt(result, 0)["locked"] = true;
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
            Assert.AreEqual(3, place.Slot);
            Assert.AreEqual(new ClientFacilityRect(30, 9, 2, 2), place.Rect);
            Assert.IsTrue(ClientFacilityParser.TryParsePlace(F.PlaceResult("cold_room"), out var coldPlace));
            Assert.AreEqual(0, coldPlace.Slot);
            Assert.AreEqual(new ClientFacilityRect(13, 2, 4, 6), coldPlace.Rect);

            Assert.IsTrue(ClientFacilityParser.TryParseCancel(F.CancelResult(F.RampId), out var cancel));
            Assert.AreEqual("775000", cancel.Refund);
            Assert.IsFalse(cancel.AdRefund);
            Assert.AreEqual(-1, cancel.AdRefundsRemainingToday);

            Assert.IsTrue(ClientFacilityParser.TryParseClaim(F.ClaimResult(F.ColdRoomId), out var claim));
            Assert.AreEqual(30, claim.Xp);
            Assert.AreEqual(3, claim.Level);

            Assert.IsTrue(ClientFacilityParser.TryParseProvision(
                F.Map("facilityReady", true, "offlineReady", true, "catalogVersion", "lc_dev_facility_v3", "rulesVersion", "lc_dev_offline_v4", "extra", 1L),
                out var provision));
            Assert.AreEqual("lc_dev_facility_v3", provision.CatalogVersion);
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
            place = F.PlaceResult();
            place.Remove("rect");
            Assert.IsFalse(ClientFacilityParser.TryParsePlace(place, out _), "the rect is nested and required");
            place = F.PlaceResult();
            place["slot"] = null;
            Assert.IsFalse(ClientFacilityParser.TryParsePlace(place, out _), "a ramp names its slot");
            place = F.PlaceResult("cold_room");
            place["slot"] = 3L;
            Assert.IsFalse(ClientFacilityParser.TryParsePlace(place, out _), "the cold room has none");
            place = F.PlaceResult("waiting_area");
            Assert.IsFalse(ClientFacilityParser.TryParsePlace(place, out _), "removed type");

            var cancel = F.CancelResult(F.RampId);
            cancel["adRefundsRemainingToday"] = 2L;
            Assert.IsFalse(ClientFacilityParser.TryParseCancel(cancel, out _), "remaining count only with an ad refund");
            cancel = F.CancelResult(F.RampId);
            cancel.Remove("adRefundsRemainingToday");
            Assert.IsFalse(ClientFacilityParser.TryParseCancel(cancel, out _));

            var claim = F.ClaimResult(F.ColdRoomId);
            claim["xp"] = "30";
            Assert.IsFalse(ClientFacilityParser.TryParseClaim(claim, out _));
            Assert.IsFalse(ClientFacilityParser.TryParseProvision(
                F.Map("facilityReady", false, "offlineReady", true, "catalogVersion", "v", "rulesVersion", "r"), out _));
        }

        // ----- Requests -----

        [Test]
        public void Requests_FollowTheAllowlists()
        {
            var place = ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1));
            Assert.IsTrue(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure, place));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.CancelConstruction, place));

            var withPrice = ClientFacilityRequests.PlacePayload("extra_ramp", 1);
            withPrice["price"] = "1550000";
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(
                ClientFacilityCallables.PlaceStructure, ClientValue.CommandRequest("key_1", withPrice)));
            var withCells = ClientFacilityRequests.PlacePayload("extra_ramp", 1);
            withCells["x"] = 10;
            withCells["y"] = 9;
            withCells["rotation"] = 0;
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(
                ClientFacilityCallables.PlaceStructure, ClientValue.CommandRequest("key_1", withCells)), "v3 sends no cells");
            Assert.IsTrue(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("cold_room", 1))));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("silo", 1))));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("waiting_area", 1))));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 0))));
            Assert.IsFalse(ClientFacilityRequests.TryValidateCommandRequest(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("bad key!", ClientFacilityRequests.PlacePayload("extra_ramp", 1))));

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
            Assert.AreEqual(46, outcome.State.GridWidth);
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
            var payload = ClientFacilityRequests.PlacePayload("extra_ramp", 1);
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
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1)), outcomes.Add);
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
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.StructurePayload(F.ColdRoomId)), o => outcome = o);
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
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1)), o => outcome = o);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault);
            Assert.AreEqual(0, calls);
        }

        [Test]
        public void LiveInvoker_CommandsStayOnHold()
        {
            BindLocal();
            Exception failure = null;
            ClientFacilityFunctionsInvoker.Command(ClientFacilityCallables.PlaceStructure,
                ClientValue.CommandRequest("key_1", ClientFacilityRequests.PlacePayload("extra_ramp", 1)),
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
            return NextBuildAt(state, 0);
        }

        static Dictionary<string, object> NextBuildAt(Dictionary<string, object> state, int index)
        {
            return (Dictionary<string, object>)((List<object>)state["nextBuilds"])[index];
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
