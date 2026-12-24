using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;

namespace LogistiCore.Facility
{
    /// <summary>
    /// A local stand-in for the facility callables, for playing the build flow with no session and no emulator: a demo
    /// Ankara facility on the v3.1 layout (<see cref="FacilityV3Layout"/>) with its two starter ramps, a catalog of
    /// demo-labelled numbers (the owner's 9 December prices and durations), real-time construction on the device clock,
    /// claim and a 50 % cancel refund. Clearly demo: <see cref="IsDemo"/> is true, the catalog version says demo, and it
    /// never calls a backend.
    /// <para>
    /// Results are built in the contract's shape (FACILITY_CONTRACT §0, §5) and go through the real parsers
    /// (<see cref="ClientFacilityParser"/>), so the build controller, the panel, the ghost and the construction site see
    /// exactly what they would see from the server. Completion is lazy as on the server (§6): a structure whose finish
    /// time has passed reads as completed and its effect counts; claiming only takes its XP. Nothing here decides an
    /// economy value for the game: the numbers are presentation for the demo and never leave the device.
    /// </para>
    /// Every call answers at once, exactly once, on the caller's thread. A repeated idempotency key with the same intent
    /// replays the first answer, as the server does.
    /// </summary>
    public sealed class FacilityDemoBuildBackend : IFacilityBuildBackend
    {
        public const string CatalogVersion = "demo_facility_v3_1";
        public const string RulesVersion = "demo_rules";
        public const string CityId = "ankara";
        public const string Currency = "LGC";
        public const int Scale = 2;

        /// <summary>The demo player's level: every tier is open so the whole flow can be tried.</summary>
        public const int DemoLevel = 10;

        /// <summary>The demo wallet, 250 000.00 LGC: enough to build everything once.</summary>
        public const long DemoStartBalanceMinor = 25000000L;

        public const int CancelRefundBps = 5000;
        public const int AdRefundBps = 10000;
        public const int AdDailyLimit = 3;
        public const int CompletionXp = 30;

        /// <summary>Demo catalog (owner's numbers, 9 December): extra ramp tiers 1..3 and the cold room.</summary>
        public static readonly DemoTier[] RampTiers =
        {
            new DemoTier(1, 3, 1550000L, 3L * 60000L),
            new DemoTier(2, 6, 3100000L, 15L * 60000L),
            new DemoTier(3, 9, 4650000L, 45L * 60000L)
        };

        public static readonly DemoTier ColdRoomTier = new DemoTier(1, 4, 2480000L, 20L * 60000L);

        public readonly struct DemoTier
        {
            public DemoTier(int ordinal, int requiredLevel, long priceMinor, long durationMs)
            {
                Ordinal = ordinal;
                RequiredLevel = requiredLevel;
                PriceMinor = priceMinor;
                DurationMs = durationMs;
            }

            public int Ordinal { get; }
            public int RequiredLevel { get; }
            public long PriceMinor { get; }
            public long DurationMs { get; }
        }

        sealed class Structure
        {
            public string Id;
            public string Type;
            public int Ordinal;
            public int Slot;
            public ClientFacilityRect Rect;
            public DateTime PlacedAt;
            public DateTime FinishAt;
            public long PriceMinor;
            public bool XpClaimed;
        }

        readonly Func<DateTime> _clock;
        readonly List<Structure> _structures = new List<Structure>();
        readonly Dictionary<string, Receipt> _receipts = new Dictionary<string, Receipt>(StringComparer.Ordinal);
        long _balance = DemoStartBalanceMinor;
        int _placementSeq;
        int _level = DemoLevel;
        int _xp;

        readonly struct Receipt
        {
            public Receipt(string intent, ClientCommandOutcome outcome)
            {
                Intent = intent;
                Outcome = outcome;
            }

            public string Intent { get; }
            public ClientCommandOutcome Outcome { get; }
        }

        public FacilityDemoBuildBackend()
            : this(null)
        {
        }

        /// <param name="utcClock">The clock, UTC; defaults to the device's. Tests pass a fake.</param>
        public FacilityDemoBuildBackend(Func<DateTime> utcClock)
        {
            _clock = utcClock ?? (() => DateTime.UtcNow);
        }

        public bool IsDemo => true;

        /// <summary>The demo wallet in minor units.</summary>
        public long BalanceMinor => _balance;

        /// <summary>Reads made, for tests.</summary>
        public int ReadCount { get; private set; }

        /// <summary>Commands answered, replays included, for tests.</summary>
        public int CommandCount { get; private set; }

        public void ReadState(Action<ClientFacilityReadOutcome> completed)
        {
            if (completed == null)
                return;
            ReadCount++;
            var now = Now();
            var serverTime = Iso(now);
            if (!ClientFacilityParser.TryParseState(StateResult(now), serverTime, out var state))
            {
                completed(new ClientFacilityReadOutcome(ClientCallableFault.MalformedResponse, null, 1));
                return;
            }

            completed(new ClientFacilityReadOutcome(ClientCallableFault.None, state, 1));
        }

        public void Execute(string callable, IReadOnlyDictionary<string, object> request, Action<ClientCommandOutcome> completed)
        {
            if (completed == null)
                return;
            CommandCount++;
            if (request == null
                || !request.TryGetValue("idempotencyKey", out var keyRaw) || !(keyRaw is string key) || !ClientValue.IsSafeIdempotencyKey(key)
                || !request.TryGetValue("payload", out var payloadRaw) || !ClientValue.TryMap(payloadRaw, out var payload))
            {
                completed(Fail("INVALID_ARGUMENT"));
                return;
            }

            var intent = callable + "|" + Intent(payload);
            if (_receipts.TryGetValue(key, out var receipt))
            {
                completed(receipt.Intent == intent ? receipt.Outcome : Fail("IDEMPOTENCY_CONFLICT"));
                return;
            }

            ClientCommandOutcome outcome;
            switch (callable)
            {
                case ClientFacilityCallables.PlaceStructure:
                    outcome = Place(payload);
                    break;
                case ClientFacilityCallables.CancelConstruction:
                    outcome = Cancel(payload);
                    break;
                case ClientFacilityCallables.ClaimStructureCompletion:
                    outcome = Claim(payload);
                    break;
                default:
                    // The demo facility exists from the start; provisioning and anything else is refused.
                    outcome = Fail("FAILED_PRECONDITION");
                    break;
            }

            _receipts[key] = new Receipt(intent, outcome);
            completed(outcome);
        }

        // ----- Commands -----

        ClientCommandOutcome Place(System.Collections.IDictionary payload)
        {
            if (payload.Count != 2
                || !ClientValue.TryString(ClientValue.Get(payload, "structureType"), out var type)
                || !ClientFacilityVocabulary.IsStructureType(type)
                || !ClientValue.TryInt(ClientValue.Get(payload, "ordinal"), out var ordinal))
                return Fail("INVALID_ARGUMENT");

            var now = Now();
            var count = Count(type);
            var tiers = type == ClientFacilityVocabulary.ExtraRamp ? RampTiers : new[] { ColdRoomTier };
            if (count >= tiers.Length)
                return Fail("FACILITY_LIMIT_REACHED");
            if (ordinal != count + 1)
                return Fail("FACILITY_STALE");
            var tier = tiers[count];
            if (tier.RequiredLevel > _level)
                return Fail("FACILITY_LOCKED");
            if (ActiveConstruction(now) != null)
                return Fail("FACILITY_QUEUE_BUSY");
            if (_balance < tier.PriceMinor)
                return Fail("INSUFFICIENT_FUNDS");

            _placementSeq++;
            var slot = type == ClientFacilityVocabulary.ExtraRamp ? FacilityV3Layout.FixedRamps + ordinal : 0;
            var structure = new Structure
            {
                Id = DemoId('a', _placementSeq),
                Type = type,
                Ordinal = ordinal,
                Slot = slot,
                Rect = slot > 0 ? FacilityV3Layout.Ramp(slot) : FacilityV3Layout.ColdRoomSlot,
                PlacedAt = now,
                FinishAt = now.AddMilliseconds(tier.DurationMs),
                PriceMinor = tier.PriceMinor
            };
            _structures.Add(structure);
            _balance -= tier.PriceMinor;

            var result = Map(
                "structureId", structure.Id,
                "structureType", type,
                "ordinal", (long)ordinal,
                "status", ClientFacilityVocabulary.UnderConstruction,
                "placedAt", Iso(structure.PlacedAt),
                "finishAt", Iso(structure.FinishAt),
                "price", Minor(tier.PriceMinor),
                "currency", Currency,
                "scale", (long)Scale,
                "balance", Minor(_balance),
                "operationId", DemoId('c', _placementSeq),
                "slot", slot > 0 ? (object)(long)slot : null,
                "rect", RectMap(structure.Rect));
            return Ok(now, result);
        }

        ClientCommandOutcome Cancel(System.Collections.IDictionary payload)
        {
            if (!ClientValue.TryString(ClientValue.Get(payload, "structureId"), out var id))
                return Fail("INVALID_ARGUMENT");
            if (payload.Contains("adRewardId"))
                return Fail("AD_VERIFICATION_UNAVAILABLE");
            if (payload.Count != 1)
                return Fail("INVALID_ARGUMENT");

            var now = Now();
            var index = IndexOf(id);
            if (index < 0 || now >= _structures[index].FinishAt)
                return Fail("CONSTRUCTION_NOT_ACTIVE");

            var structure = _structures[index];
            _structures.RemoveAt(index);
            var refund = structure.PriceMinor * CancelRefundBps / 10000L;
            _balance += refund;
            var result = Map(
                "structureId", id,
                "status", ClientFacilityVocabulary.Cancelled,
                "refund", Minor(refund),
                "refundBps", (long)CancelRefundBps,
                "adRefund", false,
                "adRefundsRemainingToday", null,
                "currency", Currency,
                "scale", (long)Scale,
                "balance", Minor(_balance),
                "operationId", DemoId('d', ++_placementSeq));
            return Ok(now, result);
        }

        ClientCommandOutcome Claim(System.Collections.IDictionary payload)
        {
            if (payload.Count != 1 || !ClientValue.TryString(ClientValue.Get(payload, "structureId"), out var id))
                return Fail("INVALID_ARGUMENT");

            var now = Now();
            var index = IndexOf(id);
            if (index < 0)
                return Fail("FAILED_PRECONDITION");
            var structure = _structures[index];
            if (now < structure.FinishAt)
                return Fail("CONSTRUCTION_NOT_FINISHED");
            if (structure.XpClaimed)
                return Fail("FAILED_PRECONDITION");

            structure.XpClaimed = true;
            _xp += CompletionXp;
            var result = Map(
                "structureId", id,
                "status", ClientFacilityVocabulary.Completed,
                "completedAt", Iso(structure.FinishAt),
                "xp", (long)CompletionXp,
                "level", (long)_level,
                "operationId", DemoId('e', ++_placementSeq));
            return Ok(now, result);
        }

        // ----- The read -----

        /// <summary>getMyFacilityState's result for the demo facility at <paramref name="now"/> (§0.7).</summary>
        internal Dictionary<string, object> StateResult(DateTime now)
        {
            var rampsDone = 0;
            var coldDone = false;
            var structures = new List<object>(_structures.Count);
            Structure active = null;
            for (var i = 0; i < _structures.Count; i++)
            {
                var s = _structures[i];
                var done = now >= s.FinishAt;
                if (done && s.Type == ClientFacilityVocabulary.ExtraRamp)
                    rampsDone++;
                if (done && s.Type == ClientFacilityVocabulary.ColdRoom)
                    coldDone = true;
                if (!done)
                    active = s;
                structures.Add(Map(
                    "structureId", s.Id,
                    "structureType", s.Type,
                    "ordinal", (long)s.Ordinal,
                    "slot", s.Slot > 0 ? (object)(long)s.Slot : null,
                    "x", (long)s.Rect.X, "y", (long)s.Rect.Y, "w", (long)s.Rect.W, "h", (long)s.Rect.H,
                    "status", done ? ClientFacilityVocabulary.Completed : ClientFacilityVocabulary.UnderConstruction,
                    "placedAt", Iso(s.PlacedAt),
                    "finishAt", Iso(s.FinishAt),
                    "completedAt", done ? Iso(s.FinishAt) : null,
                    "xpClaimable", done && !s.XpClaimed));
            }

            var dockSlots = new List<object>(FacilityV3Layout.MaxRamps);
            for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
                dockSlots.Add(DockSlotMap(slot, SlotState(slot, now)));

            var closed = new List<object>();
            var zones = FacilityV3Layout.ClosedZones();
            for (var i = 0; i < zones.Length; i++)
            {
                var r = zones[i].Rect;
                closed.Add(Map("zoneId", zones[i].ZoneId, "x", (long)r.X, "y", (long)r.Y, "w", (long)r.W, "h", (long)r.H));
            }

            var cold = FacilityV3Layout.ColdRoomSlot;
            var coldStructure = Find(ClientFacilityVocabulary.ColdRoom);
            var coldState = coldStructure == null
                ? ClientFacilityVocabulary.SlotEmpty
                : now >= coldStructure.FinishAt ? ClientFacilityVocabulary.SlotCompleted : ClientFacilityVocabulary.SlotUnderConstruction;
            var docks = FacilityV3Layout.FixedRamps + rampsDone;

            var result = Map(
                "hasCompany", true,
                "economyReady", true,
                "facilityReady", true,
                "catalogVersion", CatalogVersion,
                "plotId", FacilityV3Layout.PlotId,
                "grid", Map("width", (long)FacilityV3Layout.GridWidth, "height", (long)FacilityV3Layout.GridHeight),
                "cellMeters", (long)FacilityV3Layout.CellMeters,
                "facilityCityId", CityId,
                "building", RectMap(FacilityV3Layout.Building),
                "dockFace", ClientFacilityVocabulary.DockFaceSouth,
                "gate", RectMap(FacilityV3Layout.Gate),
                "dockSlots", dockSlots,
                "coldRoomSlot", Map("x", (long)cold.X, "y", (long)cold.Y, "w", (long)cold.W, "h", (long)cold.H, "state", coldState),
                "closedZones", closed,
                "structures", structures,
                "construction", active == null
                    ? null
                    : Map("structureId", active.Id, "finishAt", Iso(active.FinishAt), "remainingMs", RemainingMs(active, now)),
                "capacity", Map("loadingDocks", (long)docks, "queueSlots", (long)docks, "coldRoom", coldDone),
                "nextBuilds", new List<object>
                {
                    NextBuild(ClientFacilityVocabulary.ExtraRamp, RampTiers, Map("loadingDocks", 1L, "queueSlots", 1L)),
                    NextBuild(ClientFacilityVocabulary.ColdRoom, new[] { ColdRoomTier }, Map("coldRoom", 1L))
                },
                "cancelRefundBps", (long)CancelRefundBps,
                "cancelRefund", Map(
                    "refundBps", (long)CancelRefundBps,
                    "ad", Map(
                        "refundBps", (long)AdRefundBps,
                        "dailyLimit", (long)AdDailyLimit,
                        "usedToday", 0L,
                        "remainingToday", (long)AdDailyLimit,
                        "verification", ClientFacilityVocabulary.VerificationUnavailable)),
                "speedUp", Map("altin", "deferred", "rewardedAd", "deferred"),
                "currency", Currency,
                "scale", (long)Scale);
            return result;
        }

        Dictionary<string, object> NextBuild(string type, DemoTier[] tiers, Dictionary<string, object> effects)
        {
            var count = Count(type);
            if (count >= tiers.Length)
            {
                return Map(
                    "structureType", type, "nextOrdinal", null, "slot", null, "price", null, "durationMs", null,
                    "requiredLevel", null, "locked", false, "limitReached", true, "effects", effects, "depotBonus", null);
            }

            var tier = tiers[count];
            var bonus = LogistiCore.UI.FacilityDemoBuildSource.DemoBonus(
                Count(ClientFacilityVocabulary.ExtraRamp),
                Count(ClientFacilityVocabulary.ColdRoom) > 0,
                type == ClientFacilityVocabulary.ColdRoom);
            var slot = type == ClientFacilityVocabulary.ExtraRamp ? (object)(long)(FacilityV3Layout.FixedRamps + count + 1) : null;
            return Map(
                "structureType", type,
                "nextOrdinal", (long)(count + 1),
                "slot", slot,
                "price", Minor(tier.PriceMinor),
                "durationMs", tier.DurationMs,
                "requiredLevel", (long)tier.RequiredLevel,
                "locked", tier.RequiredLevel > _level,
                "limitReached", false,
                "effects", effects,
                "depotBonus", Map(
                    "standard", Map("fromBps", (long)bonus.StandardFrom, "toBps", (long)bonus.StandardTo),
                    "coldChain", Map("fromBps", (long)bonus.ColdFrom, "toBps", (long)bonus.ColdTo)));
        }

        static Dictionary<string, object> DockSlotMap(int slot, string state)
        {
            return Map(
                "slot", (long)slot,
                "wing", FacilityV3Layout.TryGetWing(slot, out var wing) ? RectMap(wing) : null,
                "ramp", RectMap(FacilityV3Layout.Ramp(slot)),
                "bay", RectMap(FacilityV3Layout.Bay(slot)),
                "waiting", RectMap(FacilityV3Layout.Waiting(slot)),
                "fixed", FacilityV3Layout.IsFixedSlot(slot),
                "state", state);
        }

        string SlotState(int slot, DateTime now)
        {
            if (FacilityV3Layout.IsFixedSlot(slot))
                return ClientFacilityVocabulary.SlotFixed;
            for (var i = 0; i < _structures.Count; i++)
            {
                var s = _structures[i];
                if (s.Slot == slot)
                    return now >= s.FinishAt ? ClientFacilityVocabulary.SlotCompleted : ClientFacilityVocabulary.SlotUnderConstruction;
            }

            return ClientFacilityVocabulary.SlotEmpty;
        }

        // ----- Helpers -----

        DateTime Now()
        {
            var now = _clock();
            return now.Kind == DateTimeKind.Utc ? now : now.ToUniversalTime();
        }

        Structure ActiveConstruction(DateTime now)
        {
            for (var i = 0; i < _structures.Count; i++)
            {
                if (now < _structures[i].FinishAt)
                    return _structures[i];
            }

            return null;
        }

        Structure Find(string type)
        {
            for (var i = 0; i < _structures.Count; i++)
            {
                if (_structures[i].Type == type)
                    return _structures[i];
            }

            return null;
        }

        int Count(string type)
        {
            var count = 0;
            for (var i = 0; i < _structures.Count; i++)
            {
                if (_structures[i].Type == type)
                    count++;
            }

            return count;
        }

        int IndexOf(string id)
        {
            for (var i = 0; i < _structures.Count; i++)
            {
                if (_structures[i].Id == id)
                    return i;
            }

            return -1;
        }

        static long RemainingMs(Structure s, DateTime now)
        {
            var left = (long)Math.Ceiling((s.FinishAt - now).TotalMilliseconds);
            return left < 0L ? 0L : left;
        }

        static string Intent(System.Collections.IDictionary payload)
        {
            var keys = new List<string>();
            foreach (var key in payload.Keys)
                keys.Add(key as string ?? "");
            keys.Sort(StringComparer.Ordinal);
            var parts = new string[keys.Count];
            for (var i = 0; i < keys.Count; i++)
                parts[i] = keys[i] + "=" + Convert.ToString(payload[keys[i]], CultureInfo.InvariantCulture);
            return string.Join("&", parts);
        }

        static ClientCommandOutcome Ok(DateTime now, Dictionary<string, object> result)
        {
            return new ClientCommandOutcome(ClientCallableFault.None, new ClientEnvelope(1, Iso(now), result), "", 1);
        }

        static ClientCommandOutcome Fail(string code)
        {
            return new ClientCommandOutcome(ClientCallableErrors.FromDetailsCode(code), default, code, 1);
        }

        /// <summary>A structure-id-shaped demo id (64 lowercase hex), distinct per kind and sequence.</summary>
        static string DemoId(char kind, int seq)
        {
            return kind + seq.ToString("x63", CultureInfo.InvariantCulture);
        }

        static string Minor(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        internal static string Iso(DateTime utc)
        {
            return utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        static Dictionary<string, object> RectMap(ClientFacilityRect rect)
        {
            return Map("x", (long)rect.X, "y", (long)rect.Y, "w", (long)rect.W, "h", (long)rect.H);
        }

        static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>(pairs.Length / 2);
            for (var i = 0; i < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }
    }
}
