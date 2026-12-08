using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Synthetic getMyFacilityState / command payloads shaped like FACILITY_CONTRACT §0 (the v3 30 × 22 plot with fixed
    /// slots) and §5, plus a fake build backend. Numbers are boxed as long, as the Functions SDK delivers them.
    /// The values are fixtures, not economy decisions.
    /// </summary>
    static class FacilityBuildFixtures
    {
        public const string ServerTime = "2026-12-09T10:00:45.000Z";
        public static readonly string RampId = new string('a', 64);
        public static readonly string ColdRoomId = new string('b', 64);
        public static readonly string OperationId = new string('c', 64);

        public static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>();
            for (var i = 0; i < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }

        public static List<object> Items(params object[] items)
        {
            return new List<object>(items);
        }

        public static Dictionary<string, object> Rect(long x, long y, long w, long h)
        {
            return Map("x", x, "y", y, "w", w, "h", h);
        }

        public static Dictionary<string, object> Envelope(object result, string serverTime = ServerTime)
        {
            return Map("protocolVersion", 1L, "serverTime", serverTime, "result", result);
        }

        /// <summary>Dock slot <paramref name="slot"/> (1..5) with the contract's §0.3 cells.</summary>
        public static Dictionary<string, object> DockSlot(long slot, string state)
        {
            return Map(
                "slot", slot,
                "ramp", Rect(4 + 2 * slot, 9, 2, 2),
                "bay", Rect(4 + 2 * slot, 11, 2, 8),
                "waiting", Rect(17 + 2 * slot, 11, 2, 8),
                "fixed", slot <= 2,
                "state", state);
        }

        /// <summary>A ready starter facility with nothing placed, every next build unlocked.</summary>
        public static Dictionary<string, object> ReadyState()
        {
            return Map(
                "hasCompany", true,
                "economyReady", true,
                "facilityReady", true,
                "catalogVersion", "lc_dev_facility_v3",
                "plotId", "starter_30x22",
                "grid", Map("width", 30L, "height", 22L),
                "cellMeters", 2L,
                "facilityCityId", "izmir",
                "building", Rect(5, 1, 12, 8),
                "dockFace", "south",
                "dockSlots", Items(
                    DockSlot(1, "fixed"), DockSlot(2, "fixed"), DockSlot(3, "empty"), DockSlot(4, "empty"), DockSlot(5, "empty")),
                "coldRoomSlot", Map("x", 1L, "y", 2L, "w", 4L, "h", 6L, "state", "empty"),
                "closedZones", Items(
                    Map("zoneId", "truck_lane", "x", 0L, "y", 19L, "w", 30L, "h", 2L),
                    Map("zoneId", "dock_apron", "x", 5L, "y", 11L, "w", 12L, "h", 8L),
                    Map("zoneId", "waiting_yard", "x", 19L, "y", 11L, "w", 10L, "h", 8L)),
                "structures", Items(),
                "construction", null,
                "capacity", Map("loadingDocks", 2L, "queueSlots", 2L, "coldRoom", false),
                "nextBuilds", Items(
                    NextBuild("extra_ramp", 1, 3, "1550000", 600000, 3, Map("loadingDocks", 1L, "queueSlots", 1L)),
                    NextBuild("cold_room", 1, null, "2480000", 1800000, 4, Map("coldRoom", 1L))),
                "cancelRefundBps", 5000L,
                "cancelRefund", Map(
                    "refundBps", 5000L,
                    "ad", Map("refundBps", 10000L, "dailyLimit", 3L, "usedToday", 0L, "remainingToday", 3L, "verification", "unavailable")),
                "speedUp", Map("altin", "deferred", "rewardedAd", "deferred"),
                "currency", "LGC",
                "scale", 2L);
        }

        public static Dictionary<string, object> NextBuild(
            string type, long ordinal, object slot, string price, long durationMs, long level, Dictionary<string, object> effects)
        {
            return Map(
                "structureType", type,
                "nextOrdinal", ordinal,
                "slot", slot,
                "price", price,
                "durationMs", durationMs,
                "requiredLevel", level,
                "locked", false,
                "limitReached", false,
                "effects", effects);
        }

        /// <summary>A next-build row with no tier left: every tier field null.</summary>
        public static Dictionary<string, object> LimitReached(string type, Dictionary<string, object> effects)
        {
            return Map(
                "structureType", type, "nextOrdinal", null, "slot", null, "price", null, "durationMs", null,
                "requiredLevel", null, "locked", false, "limitReached", true, "effects", effects);
        }

        public static Dictionary<string, object> RampUnderConstruction()
        {
            return Map(
                "structureId", RampId,
                "structureType", "extra_ramp",
                "ordinal", 1L,
                "slot", 3L,
                "x", 10L, "y", 9L, "w", 2L, "h", 2L,
                "status", "under_construction",
                "placedAt", "2026-12-09T10:00:00.000Z",
                "finishAt", "2026-12-09T10:10:00.000Z",
                "completedAt", null,
                "xpClaimable", false);
        }

        public static Dictionary<string, object> ColdRoomCompleted()
        {
            return Map(
                "structureId", ColdRoomId,
                "structureType", "cold_room",
                "ordinal", 1L,
                "slot", null,
                "x", 1L, "y", 2L, "w", 4L, "h", 6L,
                "status", "completed",
                "placedAt", "2026-12-09T09:00:00.000Z",
                "finishAt", "2026-12-09T09:30:00.000Z",
                "completedAt", "2026-12-09T09:30:00.000Z",
                "xpClaimable", true);
        }

        /// <summary>
        /// A ready state with the first extra ramp under construction on slot 3 (555 s left) and a completed cold room;
        /// the next ramp goes to slot 4 and the cold room has no tier left.
        /// </summary>
        public static Dictionary<string, object> BuildingState()
        {
            var state = ReadyState();
            state["structures"] = Items(RampUnderConstruction(), ColdRoomCompleted());
            state["construction"] = Map("structureId", RampId, "finishAt", "2026-12-09T10:10:00.000Z", "remainingMs", 555000L);
            state["dockSlots"] = Items(
                DockSlot(1, "fixed"), DockSlot(2, "fixed"), DockSlot(3, "under_construction"), DockSlot(4, "empty"), DockSlot(5, "empty"));
            state["coldRoomSlot"] = Map("x", 1L, "y", 2L, "w", 4L, "h", 6L, "state", "completed");
            state["capacity"] = Map("loadingDocks", 2L, "queueSlots", 2L, "coldRoom", true);
            state["nextBuilds"] = Items(
                NextBuild("extra_ramp", 2, 4, "3100000", 1200000, 6, Map("loadingDocks", 1L, "queueSlots", 1L)),
                LimitReached("cold_room", Map("coldRoom", 1L)));
            return state;
        }

        public static ClientFacilityState Parse(Dictionary<string, object> result)
        {
            Assert.IsTrue(ClientFacilityParser.TryParseState(result, ServerTime, out var state), "fixture parses");
            return state;
        }

        public static ClientFacilityReadOutcome ReadOk(Dictionary<string, object> result)
        {
            return new ClientFacilityReadOutcome(ClientCallableFault.None, Parse(result), 1);
        }

        public static Dictionary<string, object> PlaceResult(string type = "extra_ramp")
        {
            return Map(
                "structureId", RampId, "structureType", type, "ordinal", 1L, "status", "under_construction",
                "placedAt", "2026-12-09T10:00:00.000Z", "finishAt", "2026-12-09T10:10:00.000Z",
                "price", "1550000", "currency", "LGC", "scale", 2L, "balance", "2810000", "operationId", OperationId,
                "slot", type == "extra_ramp" ? (object)3L : null,
                "rect", type == "extra_ramp" ? Rect(10, 9, 2, 2) : Rect(1, 2, 4, 6));
        }

        public static Dictionary<string, object> CancelResult(string structureId)
        {
            return Map(
                "structureId", structureId, "status", "cancelled", "refund", "775000", "refundBps", 5000L,
                "adRefund", false, "adRefundsRemainingToday", null, "currency", "LGC", "scale", 2L,
                "balance", "3585000", "operationId", OperationId);
        }

        public static Dictionary<string, object> ClaimResult(string structureId)
        {
            return Map(
                "structureId", structureId, "status", "completed", "completedAt", "2026-12-09T09:05:00.000Z",
                "xp", 30L, "level", 3L, "operationId", OperationId);
        }

        public static ClientCommandOutcome CommandOk(object result)
        {
            return new ClientCommandOutcome(ClientCallableFault.None, new ClientEnvelope(1, ServerTime, result), "", 1);
        }

        public static ClientCommandOutcome CommandFailed(ClientCallableFault fault, string detailsCode)
        {
            return new ClientCommandOutcome(fault, default, detailsCode, 0);
        }
    }
}
