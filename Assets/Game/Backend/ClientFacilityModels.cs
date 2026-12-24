using System;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Facility build callables (docs/api-contracts/FACILITY_CONTRACT.md). They live here rather than in
    /// <see cref="ClientCallableCatalog"/> so the shared read/command sessions keep refusing them; the facility
    /// sessions in <c>ClientFacilitySessions.cs</c> are the only way to dispatch them.
    /// </summary>
    public static class ClientFacilityCallables
    {
        public const string GetMyFacilityState = "getMyFacilityState";
        public const string ProvisionCompanyStarterFacility = "provisionCompanyStarterFacility";
        public const string PlaceStructure = "placeStructure";
        public const string CancelConstruction = "cancelConstruction";
        public const string ClaimStructureCompletion = "claimStructureCompletion";

        public static bool IsRead(string name)
        {
            return name == GetMyFacilityState;
        }

        public static bool IsCommand(string name)
        {
            return name == ProvisionCompanyStarterFacility
                || name == PlaceStructure
                || name == CancelConstruction
                || name == ClaimStructureCompletion;
        }
    }

    /// <summary>Closed vocabularies of the facility contract (v3 layout, FACILITY_CONTRACT §0). Values outside them are malformed.</summary>
    public static class ClientFacilityVocabulary
    {
        public const string ExtraRamp = "extra_ramp";
        public const string ColdRoom = "cold_room";

        public const string UnderConstruction = "under_construction";
        public const string Completed = "completed";
        public const string Cancelled = "cancelled";

        /// <summary>Slot states (derived by the server): a starter ramp, a built one, one being built, or none yet.</summary>
        public const string SlotFixed = "fixed";
        public const string SlotCompleted = "completed";
        public const string SlotUnderConstruction = "under_construction";
        public const string SlotEmpty = "empty";

        public const string DockFaceSouth = "south";

        /// <summary>The closed zone every catalog has: the truck lane, where nothing may be placed.</summary>
        /// <summary>v3 (Gün 5) closed lane id; v3.1 replaced it with <see cref="EntryLane"/> and <see cref="ExitLane"/>.</summary>
        public const string TruckLane = "truck_lane";

        /// <summary>v3.1: the lane trucks drive in on, from the gate; closed to building, always present.</summary>
        public const string EntryLane = "entry_lane";

        /// <summary>v3.1: the lane trucks drive out on, to the gate; closed to building, always present.</summary>
        public const string ExitLane = "exit_lane";

        public const string EffectLoadingDocks = "loadingDocks";
        public const string EffectQueueSlots = "queueSlots";
        public const string EffectColdRoom = "coldRoom";

        public const string VerificationAvailable = "available";
        public const string VerificationUnavailable = "unavailable";

        /// <summary>Largest plot side the catalog allows.</summary>
        public const int MaxGridSide = 64;

        /// <summary>Dock slots in every v3 catalog; slot numbers are 1..this, in fill order.</summary>
        public const int DockSlotCount = 5;

        public static bool IsStructureType(string value)
        {
            return value == ExtraRamp || value == ColdRoom;
        }

        public static bool IsSlotState(string value)
        {
            return value == SlotFixed || value == SlotCompleted || value == SlotUnderConstruction || value == SlotEmpty;
        }

        /// <summary>structureId is a lowercase SHA-256 hex digest.</summary>
        public static bool IsStructureId(string value)
        {
            if (value == null || value.Length != 64)
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f'))
                    return false;
            }

            return true;
        }
    }

    /// <summary>A rectangle of plot cells: origin top-left, x right, y down, [x, x+w) × [y, y+h).</summary>
    public readonly struct ClientFacilityRect : IEquatable<ClientFacilityRect>
    {
        public ClientFacilityRect(int x, int y, int w, int h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public int X { get; }
        public int Y { get; }
        public int W { get; }
        public int H { get; }
        public int XMax => X + W;
        public int YMax => Y + H;

        public bool Overlaps(ClientFacilityRect other)
        {
            return X < other.XMax && other.X < XMax && Y < other.YMax && other.Y < YMax;
        }

        /// <summary>True when <paramref name="inner"/> lies entirely inside this rectangle.</summary>
        public bool Contains(ClientFacilityRect inner)
        {
            return inner.X >= X && inner.Y >= Y && inner.XMax <= XMax && inner.YMax <= YMax;
        }

        public bool ContainsCell(int x, int y)
        {
            return x >= X && y >= Y && x < XMax && y < YMax;
        }

        public bool Equals(ClientFacilityRect other)
        {
            return X == other.X && Y == other.Y && W == other.W && H == other.H;
        }

        public override bool Equals(object obj)
        {
            return obj is ClientFacilityRect other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((X * 397 ^ Y) * 397 ^ W) * 397 ^ H;
            }
        }

        public override string ToString()
        {
            return "(" + X + "," + Y + " " + W + "x" + H + ")";
        }
    }

    /// <summary>
    /// One of the five dock slots (FACILITY_CONTRACT §0.3): the ramp module on the building's dock face, the bay the
    /// docked truck stands in, the waiting place that belongs to it and, for an extra ramp's slot, the building wing it
    /// adds (v3.1). Slots fill in order 1..5.
    /// </summary>
    public readonly struct ClientFacilityDockSlot
    {
        public ClientFacilityDockSlot(int slot, ClientFacilityRect ramp, ClientFacilityRect bay, ClientFacilityRect waiting, bool isFixed, string state)
            : this(slot, ramp, bay, waiting, isFixed, state, false, default)
        {
        }

        public ClientFacilityDockSlot(
            int slot,
            ClientFacilityRect ramp,
            ClientFacilityRect bay,
            ClientFacilityRect waiting,
            bool isFixed,
            string state,
            bool hasWing,
            ClientFacilityRect wing)
        {
            Slot = slot;
            Ramp = ramp;
            Bay = bay;
            Waiting = waiting;
            IsFixed = isFixed;
            State = state ?? "";
            HasWing = hasWing;
            Wing = hasWing ? wing : default;
        }

        /// <summary>1..5.</summary>
        public int Slot { get; }
        public ClientFacilityRect Ramp { get; }
        public ClientFacilityRect Bay { get; }
        public ClientFacilityRect Waiting { get; }
        /// <summary>A starter ramp: never built, never removed.</summary>
        public bool IsFixed { get; }
        /// <summary>One of the <c>Slot*</c> values of <see cref="ClientFacilityVocabulary"/>.</summary>
        public string State { get; }
        /// <summary>A ramp stands here (fixed or built), so trucks can dock at it.</summary>
        public bool HasRamp => State == ClientFacilityVocabulary.SlotFixed || State == ClientFacilityVocabulary.SlotCompleted;

        /// <summary>True for an extra ramp's slot: <see cref="Wing"/> is the building wing it adds. Starter slots have none.</summary>
        public bool HasWing { get; }

        /// <summary>The building wing (v3.1 <c>wing</c>), drawn while the slot is under construction or built; default when <see cref="HasWing"/> is false.</summary>
        public ClientFacilityRect Wing { get; }
    }

    /// <summary>The cold room's place beside the building and whether it is built.</summary>
    public readonly struct ClientFacilityColdRoomSlot
    {
        public ClientFacilityColdRoomSlot(ClientFacilityRect rect, string state)
        {
            Rect = rect;
            State = state ?? "";
        }

        public ClientFacilityRect Rect { get; }
        /// <summary><see cref="ClientFacilityVocabulary.SlotCompleted"/>, <see cref="ClientFacilityVocabulary.SlotUnderConstruction"/> or <see cref="ClientFacilityVocabulary.SlotEmpty"/>.</summary>
        public string State { get; }
    }

    /// <summary>A zone closed to building, such as the truck lane.</summary>
    public readonly struct ClientFacilityClosedZone
    {
        public ClientFacilityClosedZone(string zoneId, ClientFacilityRect rect)
        {
            ZoneId = zoneId ?? "";
            Rect = rect;
        }

        public string ZoneId { get; }
        public ClientFacilityRect Rect { get; }
    }

    /// <summary>A placed structure with its effective (server-derived) status. Its place is the server's (§0.5).</summary>
    public readonly struct ClientFacilityStructure
    {
        public ClientFacilityStructure(
            string structureId,
            string structureType,
            int ordinal,
            int slot,
            ClientFacilityRect rect,
            string status,
            string placedAt,
            string finishAt,
            string completedAt,
            bool xpClaimable)
        {
            StructureId = structureId ?? "";
            StructureType = structureType ?? "";
            Ordinal = ordinal;
            Slot = slot;
            Rect = rect;
            Status = status ?? "";
            PlacedAt = placedAt ?? "";
            FinishAt = finishAt ?? "";
            CompletedAt = completedAt ?? "";
            XpClaimable = xpClaimable;
        }

        public string StructureId { get; }
        public string StructureType { get; }
        public int Ordinal { get; }
        /// <summary>The dock slot (1..5) of an extra ramp; 0 for the cold room.</summary>
        public int Slot { get; }
        public ClientFacilityRect Rect { get; }
        public int X => Rect.X;
        public int Y => Rect.Y;
        public int W => Rect.W;
        public int H => Rect.H;
        public string Status { get; }
        public string PlacedAt { get; }
        public string FinishAt { get; }
        /// <summary>Empty while under construction.</summary>
        public string CompletedAt { get; }
        public bool XpClaimable { get; }
        public bool IsCompleted => Status == ClientFacilityVocabulary.Completed;

        /// <summary>
        /// Completed and its completion claimed (the server no longer offers its XP). Only then does the client show it
        /// as built: a finished but unclaimed structure stays a construction site that is ready to claim.
        /// </summary>
        public bool IsClaimed => IsCompleted && !XpClaimable;
    }

    /// <summary>The single active construction, or none (<see cref="Active"/> false).</summary>
    public readonly struct ClientFacilityConstruction
    {
        public ClientFacilityConstruction(string structureId, string finishAt, long remainingMs)
        {
            Active = true;
            StructureId = structureId ?? "";
            FinishAt = finishAt ?? "";
            RemainingMs = remainingMs;
        }

        public bool Active { get; }
        public string StructureId { get; }
        public string FinishAt { get; }
        /// <summary>Milliseconds left at the read's serverTime.</summary>
        public long RemainingMs { get; }
    }

    /// <summary>Effective capacity: completed structures only (under construction ones do not count).</summary>
    public readonly struct ClientFacilityCapacity
    {
        public ClientFacilityCapacity(int loadingDocks, int queueSlots, bool coldRoom)
        {
            LoadingDocks = loadingDocks;
            QueueSlots = queueSlots;
            ColdRoom = coldRoom;
        }

        /// <summary>Ramps trucks can dock at: 2..5.</summary>
        public int LoadingDocks { get; }
        /// <summary>Waiting places; always equal to <see cref="LoadingDocks"/>.</summary>
        public int QueueSlots { get; }
        public bool ColdRoom { get; }
    }

    /// <summary>A structure type's effects as the server lists them (ids loadingDocks, queueSlots, coldRoom). Missing keys are zero.</summary>
    public readonly struct ClientFacilityEffects
    {
        public ClientFacilityEffects(int loadingDocks, int queueSlots, int coldRoom)
        {
            LoadingDocks = loadingDocks;
            QueueSlots = queueSlots;
            ColdRoom = coldRoom;
        }

        public int LoadingDocks { get; }
        public int QueueSlots { get; }
        public int ColdRoom { get; }
    }

    /// <summary>
    /// What one structure does to the depot bonus (FACILITY_CONTRACT §0.7 depotBonus), in basis points: for a normal load
    /// and for a cold one, without and with it. The backend computes it with the settlement's own rule; the client only
    /// shows it. Empty when the backend states none (an older server, or the limit is reached).
    /// </summary>
    public readonly struct ClientFacilityDepotBonus
    {
        public ClientFacilityDepotBonus(int standardFromBps, int standardToBps, int coldFromBps, int coldToBps)
        {
            HasValue = true;
            StandardFromBps = standardFromBps;
            StandardToBps = standardToBps;
            ColdFromBps = coldFromBps;
            ColdToBps = coldToBps;
        }

        public bool HasValue { get; }
        public int StandardFromBps { get; }
        public int StandardToBps { get; }
        public int ColdFromBps { get; }
        public int ColdToBps { get; }
    }

    /// <summary>
    /// The next tier of one structure type. Prices, durations, level locks and the slot are the server's; the client
    /// only shows them. When <see cref="LimitReached"/> is true there is no next tier and the tier fields are empty.
    /// </summary>
    public readonly struct ClientFacilityNextBuild
    {
        public ClientFacilityNextBuild(
            string structureType,
            int nextOrdinal,
            int slot,
            string price,
            long durationMs,
            int requiredLevel,
            bool locked,
            bool limitReached,
            ClientFacilityEffects effects,
            ClientFacilityDepotBonus depotBonus = default)
        {
            StructureType = structureType ?? "";
            NextOrdinal = nextOrdinal;
            Slot = slot;
            Price = price ?? "";
            DurationMs = durationMs;
            RequiredLevel = requiredLevel;
            Locked = locked;
            LimitReached = limitReached;
            Effects = effects;
            DepotBonus = depotBonus;
        }

        public string StructureType { get; }
        /// <summary>0 when the limit is reached.</summary>
        public int NextOrdinal { get; }
        /// <summary>The dock slot (3..5) the next extra ramp goes into; 0 for the cold room or when the limit is reached.</summary>
        public int Slot { get; }
        /// <summary>Decimal minor-unit string; empty when the limit is reached.</summary>
        public string Price { get; }
        public long DurationMs { get; }
        public int RequiredLevel { get; }
        public bool Locked { get; }
        public bool LimitReached { get; }
        public ClientFacilityEffects Effects { get; }
        public ClientFacilityDepotBonus DepotBonus { get; }
        public bool HasNext => !LimitReached && NextOrdinal > 0;
    }

    public readonly struct ClientFacilityAdRefund
    {
        public ClientFacilityAdRefund(int refundBps, int dailyLimit, int usedToday, int remainingToday, string verification)
        {
            RefundBps = refundBps;
            DailyLimit = dailyLimit;
            UsedToday = usedToday;
            RemainingToday = remainingToday;
            Verification = verification ?? "";
        }

        public int RefundBps { get; }
        public int DailyLimit { get; }
        public int UsedToday { get; }
        public int RemainingToday { get; }
        /// <summary><see cref="ClientFacilityVocabulary.VerificationAvailable"/> or <see cref="ClientFacilityVocabulary.VerificationUnavailable"/>.</summary>
        public string Verification { get; }
        public bool VerificationAvailable => Verification == ClientFacilityVocabulary.VerificationAvailable;
    }

    public readonly struct ClientFacilityCancelRefund
    {
        public ClientFacilityCancelRefund(int refundBps, ClientFacilityAdRefund ad)
        {
            RefundBps = refundBps;
            Ad = ad;
        }

        /// <summary>Refund in basis points without an ad.</summary>
        public int RefundBps { get; }
        public ClientFacilityAdRefund Ad { get; }
    }

    /// <summary>
    /// getMyFacilityState result (v3 layout, FACILITY_CONTRACT §0.7). When <see cref="FacilityReady"/> is false only the
    /// readiness flags (and, once the economy is ready, currency and scale) are meaningful; the arrays are empty.
    /// </summary>
    public sealed class ClientFacilityState
    {
        static readonly ClientFacilityDockSlot[] NoSlots = new ClientFacilityDockSlot[0];
        static readonly ClientFacilityClosedZone[] NoZones = new ClientFacilityClosedZone[0];
        static readonly ClientFacilityStructure[] NoStructures = new ClientFacilityStructure[0];
        static readonly ClientFacilityNextBuild[] NoBuilds = new ClientFacilityNextBuild[0];

        public ClientFacilityState(
            string serverTime,
            bool hasCompany,
            bool economyReady,
            bool facilityReady,
            string catalogVersion,
            string plotId,
            int gridWidth,
            int gridHeight,
            int cellMeters,
            string facilityCityId,
            ClientFacilityRect building,
            string dockFace,
            ClientFacilityRect gate,
            ClientFacilityDockSlot[] dockSlots,
            ClientFacilityColdRoomSlot coldRoomSlot,
            ClientFacilityClosedZone[] closedZones,
            ClientFacilityStructure[] structures,
            ClientFacilityConstruction construction,
            ClientFacilityCapacity capacity,
            ClientFacilityNextBuild[] nextBuilds,
            ClientFacilityCancelRefund cancelRefund,
            string currency,
            int scale)
        {
            ServerTime = serverTime ?? "";
            HasCompany = hasCompany;
            EconomyReady = economyReady;
            FacilityReady = facilityReady;
            CatalogVersion = catalogVersion ?? "";
            PlotId = plotId ?? "";
            GridWidth = gridWidth;
            GridHeight = gridHeight;
            CellMeters = cellMeters;
            FacilityCityId = facilityCityId ?? "";
            Building = building;
            DockFace = dockFace ?? "";
            Gate = gate;
            DockSlots = dockSlots ?? NoSlots;
            ColdRoomSlot = coldRoomSlot;
            ClosedZones = closedZones ?? NoZones;
            Structures = structures ?? NoStructures;
            Construction = construction;
            Capacity = capacity;
            NextBuilds = nextBuilds ?? NoBuilds;
            CancelRefund = cancelRefund;
            Currency = currency ?? "";
            Scale = scale;
        }

        /// <summary>A state for "not read yet / no facility": every flag false, nothing to place.</summary>
        public static ClientFacilityState Empty { get; } = NotReady("", false, false, "", 0);

        /// <summary>A state without a facility: only the readiness flags, currency and scale.</summary>
        public static ClientFacilityState NotReady(string serverTime, bool hasCompany, bool economyReady, string currency, int scale)
        {
            return new ClientFacilityState(
                serverTime, hasCompany, economyReady, false, "", "", 0, 0, 0, "", default, "", default, null, default, null,
                null, default, default, null, default, currency, scale);
        }

        public string ServerTime { get; }
        public bool HasCompany { get; }
        public bool EconomyReady { get; }
        public bool FacilityReady { get; }
        public string CatalogVersion { get; }
        public string PlotId { get; }
        public int GridWidth { get; }
        public int GridHeight { get; }
        public int CellMeters { get; }
        /// <summary>The facility's city: deliveries whose contract starts here earn the warehouse bonus (computed by the server).</summary>
        public string FacilityCityId { get; }
        public ClientFacilityRect Building { get; }
        public string DockFace { get; }
        /// <summary>The gate in the plot fence where the entry and exit lanes end (v3.1); the main road outside leads to it.</summary>
        public ClientFacilityRect Gate { get; }
        /// <summary>The five dock slots in slot order (1..5).</summary>
        public ClientFacilityDockSlot[] DockSlots { get; }
        public ClientFacilityColdRoomSlot ColdRoomSlot { get; }
        public ClientFacilityClosedZone[] ClosedZones { get; }
        public ClientFacilityStructure[] Structures { get; }
        public ClientFacilityConstruction Construction { get; }
        public ClientFacilityCapacity Capacity { get; }
        public ClientFacilityNextBuild[] NextBuilds { get; }
        public ClientFacilityCancelRefund CancelRefund { get; }
        public string Currency { get; }
        public int Scale { get; }

        public ClientFacilityRect Plot => new ClientFacilityRect(0, 0, GridWidth, GridHeight);

        public bool TryGetNextBuild(string structureType, out ClientFacilityNextBuild build)
        {
            for (var i = 0; i < NextBuilds.Length; i++)
            {
                if (NextBuilds[i].StructureType == structureType)
                {
                    build = NextBuilds[i];
                    return true;
                }
            }

            build = default;
            return false;
        }

        public bool TryGetStructure(string structureId, out ClientFacilityStructure structure)
        {
            for (var i = 0; i < Structures.Length; i++)
            {
                if (Structures[i].StructureId == structureId)
                {
                    structure = Structures[i];
                    return true;
                }
            }

            structure = default;
            return false;
        }

        /// <summary>The dock slot with number <paramref name="slot"/> (1..5).</summary>
        public bool TryGetDockSlot(int slot, out ClientFacilityDockSlot dockSlot)
        {
            for (var i = 0; i < DockSlots.Length; i++)
            {
                if (DockSlots[i].Slot == slot)
                {
                    dockSlot = DockSlots[i];
                    return true;
                }
            }

            dockSlot = default;
            return false;
        }

        /// <summary>
        /// True when dock slot <paramref name="slot"/> has a ramp the client shows as usable: a starter ramp, or an extra
        /// ramp the server reports completed whose completion has been claimed (<see cref="ClientFacilityStructure.IsClaimed"/>).
        /// A finished ramp that is not claimed yet is still a construction site. Does not allocate.
        /// </summary>
        public bool IsRampUsable(int slot)
        {
            if (!TryGetDockSlot(slot, out var dockSlot))
                return false;
            if (dockSlot.IsFixed || dockSlot.State == ClientFacilityVocabulary.SlotFixed)
                return true;
            if (dockSlot.State != ClientFacilityVocabulary.SlotCompleted)
                return false;

            for (var i = 0; i < Structures.Length; i++)
            {
                var structure = Structures[i];
                if (structure.StructureType == ClientFacilityVocabulary.ExtraRamp && structure.Slot == slot)
                    return structure.IsClaimed;
            }

            return true;
        }

        /// <summary>
        /// The ramps the facility shows as in use (gauges, waiting places, docking trucks): the leading dock slots
        /// 1, 2, … whose ramp is usable (<see cref="IsRampUsable"/>), never more than capacity.loadingDocks. Slots fill in
        /// order, so the count stops at the first slot without a usable ramp. Without dock slots (no facility) it is
        /// capacity.loadingDocks. Presentation only: the server's capacity stays the authority for the economy.
        /// Does not allocate.
        /// </summary>
        public int UsableRampCount
        {
            get
            {
                if (DockSlots.Length == 0)
                    return Capacity.LoadingDocks;

                var count = 0;
                for (var slot = 1; slot <= DockSlots.Length; slot++)
                {
                    if (!IsRampUsable(slot))
                        break;
                    count++;
                }

                return Capacity.LoadingDocks > 0 && count > Capacity.LoadingDocks ? Capacity.LoadingDocks : count;
            }
        }

        /// <summary>
        /// Where the next build of a type goes, as the server assigned it: the ramp rect of the next extra ramp's slot or
        /// the cold room slot. False when the type has no next tier or no place.
        /// </summary>
        public bool TryGetTarget(in ClientFacilityNextBuild build, out ClientFacilityRect rect)
        {
            rect = default;
            if (!FacilityReady || !build.HasNext)
                return false;
            switch (build.StructureType)
            {
                case ClientFacilityVocabulary.ExtraRamp:
                    if (!TryGetDockSlot(build.Slot, out var slot))
                        return false;
                    rect = slot.Ramp;
                    return true;
                case ClientFacilityVocabulary.ColdRoom:
                    rect = ColdRoomSlot.Rect;
                    return rect.W > 0 && rect.H > 0;
                default:
                    return false;
            }
        }
    }

    public readonly struct ClientFacilityPlaceResult
    {
        public ClientFacilityPlaceResult(
            string structureId,
            string structureType,
            int ordinal,
            string status,
            string placedAt,
            string finishAt,
            string price,
            string currency,
            int scale,
            string balance,
            string operationId,
            int slot,
            ClientFacilityRect rect)
        {
            StructureId = structureId ?? "";
            StructureType = structureType ?? "";
            Ordinal = ordinal;
            Slot = slot;
            Rect = rect;
            Status = status ?? "";
            PlacedAt = placedAt ?? "";
            FinishAt = finishAt ?? "";
            Price = price ?? "";
            Currency = currency ?? "";
            Scale = scale;
            Balance = balance ?? "";
            OperationId = operationId ?? "";
        }

        public string StructureId { get; }
        public string StructureType { get; }
        public int Ordinal { get; }
        /// <summary>The dock slot (3..5) of an extra ramp; 0 for the cold room.</summary>
        public int Slot { get; }
        /// <summary>The cells the server placed the structure on.</summary>
        public ClientFacilityRect Rect { get; }
        public string Status { get; }
        public string PlacedAt { get; }
        public string FinishAt { get; }
        public string Price { get; }
        public string Currency { get; }
        public int Scale { get; }
        /// <summary>Historical on replay; read the state again for the current balance.</summary>
        public string Balance { get; }
        public string OperationId { get; }
    }

    public readonly struct ClientFacilityCancelResult
    {
        public ClientFacilityCancelResult(
            string structureId,
            string refund,
            int refundBps,
            bool adRefund,
            int adRefundsRemainingToday,
            string currency,
            int scale,
            string balance,
            string operationId)
        {
            StructureId = structureId ?? "";
            Refund = refund ?? "";
            RefundBps = refundBps;
            AdRefund = adRefund;
            AdRefundsRemainingToday = adRefundsRemainingToday;
            Currency = currency ?? "";
            Scale = scale;
            Balance = balance ?? "";
            OperationId = operationId ?? "";
        }

        public string StructureId { get; }
        public string Refund { get; }
        public int RefundBps { get; }
        public bool AdRefund { get; }
        /// <summary>-1 when the cancel did not use an ad (the server sends null).</summary>
        public int AdRefundsRemainingToday { get; }
        public string Currency { get; }
        public int Scale { get; }
        public string Balance { get; }
        public string OperationId { get; }
    }

    public readonly struct ClientFacilityClaimResult
    {
        public ClientFacilityClaimResult(string structureId, string completedAt, int xp, int level, string operationId)
        {
            StructureId = structureId ?? "";
            CompletedAt = completedAt ?? "";
            Xp = xp;
            Level = level;
            OperationId = operationId ?? "";
        }

        public string StructureId { get; }
        public string CompletedAt { get; }
        public int Xp { get; }
        public int Level { get; }
        public string OperationId { get; }
    }

    public readonly struct ClientFacilityProvisionResult
    {
        public ClientFacilityProvisionResult(bool facilityReady, bool offlineReady, string catalogVersion, string rulesVersion)
        {
            FacilityReady = facilityReady;
            OfflineReady = offlineReady;
            CatalogVersion = catalogVersion ?? "";
            RulesVersion = rulesVersion ?? "";
        }

        public bool FacilityReady { get; }
        public bool OfflineReady { get; }
        public string CatalogVersion { get; }
        public string RulesVersion { get; }
    }
}
