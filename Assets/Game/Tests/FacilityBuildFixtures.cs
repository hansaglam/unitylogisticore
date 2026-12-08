using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Synthetic getMyFacilityState / command payloads shaped like FACILITY_CONTRACT §3, §5 and §7 (the starter
    /// 12 × 12 plot), plus a fake build backend. Numbers are boxed as long, as the Functions SDK delivers them.
    /// The values are fixtures, not economy decisions.
    /// </summary>
    static class FacilityBuildFixtures
    {
        public const string ServerTime = "2026-12-09T10:00:45.000Z";
        public static readonly string RampId = new string('a', 64);
        public static readonly string WaitingId = new string('b', 64);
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

        /// <summary>A ready starter facility with nothing placed, every next build unlocked.</summary>
        public static Dictionary<string, object> ReadyState()
        {
            return Map(
                "hasCompany", true,
                "economyReady", true,
                "facilityReady", true,
                "catalogVersion", "lc_dev_facility_v2",
                "plotId", "starter_12x12",
                "grid", Map("width", 12L, "height", 12L),
                "fixed", Items(
                    Map("fixedId", "starter_building", "type", "building", "x", 0L, "y", 4L, "w", 5L, "h", 4L),
                    Map("fixedId", "starter_ramp", "type", "ramp", "x", 5L, "y", 5L, "w", 3L, "h", 2L)),
                "zones", Map(
                    "dock", Items(Rect(5, 0, 3, 12)),
                    "yard", Items(Rect(8, 0, 4, 12)),
                    "storage", Items(Rect(0, 0, 5, 4), Rect(0, 8, 5, 4))),
                "structures", Items(),
                "construction", null,
                "capacity", Map("loadingDocks", 1L, "queueSlots", 0L, "storageUnits", 0L),
                "nextBuilds", Items(
                    NextBuild("extra_ramp", "dock", 1, "1550000", 600000, 3, 3, 2, Items(0L, 180L),
                        Map("loadingDocks", 1L, "rampLoadsPerHour", 6L)),
                    NextBuild("waiting_area", "yard", 1, "930000", 300000, 1, 4, 3, Items(0L, 90L, 180L, 270L),
                        Map("queueSlots", 2L, "arrivalPerHour", 3L)),
                    NextBuild("storage_section", "storage", 1, "2480000", 1800000, 4, 4, 4, Items(0L, 90L, 180L, 270L),
                        Map("storageUnits", 50L, "feePerLoadBonus", "10000"))),
                "cancelRefundBps", 5000L,
                "cancelRefund", Map(
                    "refundBps", 5000L,
                    "ad", Map("refundBps", 10000L, "dailyLimit", 3L, "usedToday", 0L, "remainingToday", 3L, "verification", "unavailable")),
                "speedUp", Map("altin", "deferred", "rewardedAd", "deferred"),
                "currency", "LGC",
                "scale", 2L);
        }

        public static Dictionary<string, object> NextBuild(
            string type, string zone, long ordinal, string price, long durationMs, long level, long w, long h,
            List<object> rotations, Dictionary<string, object> effects)
        {
            return Map(
                "structureType", type,
                "nextOrdinal", ordinal,
                "price", price,
                "durationMs", durationMs,
                "requiredLevel", level,
                "w", w,
                "h", h,
                "allowedRotations", rotations,
                "zone", zone,
                "locked", false,
                "limitReached", false,
                "effects", effects);
        }

        public static Dictionary<string, object> RampUnderConstruction()
        {
            return Map(
                "structureId", RampId,
                "structureType", "extra_ramp",
                "ordinal", 1L,
                "x", 5L, "y", 0L, "rotation", 0L, "w", 3L, "h", 2L,
                "status", "under_construction",
                "placedAt", "2026-12-09T10:00:00.000Z",
                "finishAt", "2026-12-09T10:10:00.000Z",
                "completedAt", null,
                "xpClaimable", false);
        }

        public static Dictionary<string, object> WaitingCompleted()
        {
            return Map(
                "structureId", WaitingId,
                "structureType", "waiting_area",
                "ordinal", 1L,
                "x", 8L, "y", 0L, "rotation", 90L, "w", 3L, "h", 4L,
                "status", "completed",
                "placedAt", "2026-12-09T09:00:00.000Z",
                "finishAt", "2026-12-09T09:05:00.000Z",
                "completedAt", "2026-12-09T09:05:00.000Z",
                "xpClaimable", true);
        }

        /// <summary>A ready state with the ramp under construction (555 s left) and a completed waiting area.</summary>
        public static Dictionary<string, object> BuildingState()
        {
            var state = ReadyState();
            state["structures"] = Items(RampUnderConstruction(), WaitingCompleted());
            state["construction"] = Map("structureId", RampId, "finishAt", "2026-12-09T10:10:00.000Z", "remainingMs", 555000L);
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
                "price", "1550000", "currency", "LGC", "scale", 2L, "balance", "2810000", "operationId", OperationId);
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
