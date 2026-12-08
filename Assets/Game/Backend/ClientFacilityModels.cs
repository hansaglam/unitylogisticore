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

    /// <summary>Closed vocabularies of the facility contract. Values outside them are malformed.</summary>
    public static class ClientFacilityVocabulary
    {
        public const string ExtraRamp = "extra_ramp";
        public const string WaitingArea = "waiting_area";
        public const string StorageSection = "storage_section";

        public const string ZoneDock = "dock";
        public const string ZoneYard = "yard";
        public const string ZoneStorage = "storage";

        public const string FixedBuilding = "building";
        public const string FixedRamp = "ramp";

        public const string UnderConstruction = "under_construction";
        public const string Completed = "completed";
        public const string Cancelled = "cancelled";

        public const string VerificationAvailable = "available";
        public const string VerificationUnavailable = "unavailable";

        /// <summary>Largest plot side the catalog allows.</summary>
        public const int MaxGridSide = 32;

        public static bool IsStructureType(string value)
        {
            return value == ExtraRamp || value == WaitingArea || value == StorageSection;
        }

        public static bool IsZone(string value)
        {
            return value == ZoneDock || value == ZoneYard || value == ZoneStorage;
        }

        public static bool IsRotation(int value)
        {
            return value == 0 || value == 90 || value == 180 || value == 270;
        }

        /// <summary>A footprint turned by 90 or 270 degrees swaps width and height (contract §3).</summary>
        public static bool SwapsAxes(int rotation)
        {
            return rotation == 90 || rotation == 270;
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

    public readonly struct ClientFacilityFixed
    {
        public ClientFacilityFixed(string fixedId, string type, ClientFacilityRect rect)
        {
            FixedId = fixedId ?? "";
            Type = type ?? "";
            Rect = rect;
        }

        public string FixedId { get; }
        /// <summary><see cref="ClientFacilityVocabulary.FixedBuilding"/> or <see cref="ClientFacilityVocabulary.FixedRamp"/>.</summary>
        public string Type { get; }
        public ClientFacilityRect Rect { get; }
    }

    /// <summary>A placed structure with its effective (server-derived) status.</summary>
    public readonly struct ClientFacilityStructure
    {
        public ClientFacilityStructure(
            string structureId,
            string structureType,
            int ordinal,
            int x,
            int y,
            int rotation,
            int w,
            int h,
            string status,
            string placedAt,
            string finishAt,
            string completedAt,
            bool xpClaimable)
        {
            StructureId = structureId ?? "";
            StructureType = structureType ?? "";
            Ordinal = ordinal;
            X = x;
            Y = y;
            Rotation = rotation;
            W = w;
            H = h;
            Status = status ?? "";
            PlacedAt = placedAt ?? "";
            FinishAt = finishAt ?? "";
            CompletedAt = completedAt ?? "";
            XpClaimable = xpClaimable;
        }

        public string StructureId { get; }
        public string StructureType { get; }
        public int Ordinal { get; }
        public int X { get; }
        public int Y { get; }
        public int Rotation { get; }
        /// <summary>Width of the rotated footprint, as the server reports it.</summary>
        public int W { get; }
        /// <summary>Height of the rotated footprint, as the server reports it.</summary>
        public int H { get; }
        public string Status { get; }
        public string PlacedAt { get; }
        public string FinishAt { get; }
        /// <summary>Empty while under construction.</summary>
        public string CompletedAt { get; }
        public bool XpClaimable { get; }
        public bool IsCompleted => Status == ClientFacilityVocabulary.Completed;
        public ClientFacilityRect Rect => new ClientFacilityRect(X, Y, W, H);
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

    public readonly struct ClientFacilityCapacity
    {
        public ClientFacilityCapacity(int loadingDocks, int queueSlots, int storageUnits)
        {
            LoadingDocks = loadingDocks;
            QueueSlots = queueSlots;
            StorageUnits = storageUnits;
        }

        public int LoadingDocks { get; }
        public int QueueSlots { get; }
        public int StorageUnits { get; }
    }

    /// <summary>A structure type's effects as the server lists them. Missing keys are zero.</summary>
    public readonly struct ClientFacilityEffects
    {
        public ClientFacilityEffects(
            int loadingDocks,
            int rampLoadsPerHour,
            int queueSlots,
            int arrivalPerHour,
            int storageUnits,
            string feePerLoadBonus)
        {
            LoadingDocks = loadingDocks;
            RampLoadsPerHour = rampLoadsPerHour;
            QueueSlots = queueSlots;
            ArrivalPerHour = arrivalPerHour;
            StorageUnits = storageUnits;
            FeePerLoadBonus = string.IsNullOrEmpty(feePerLoadBonus) ? "0" : feePerLoadBonus;
        }

        public int LoadingDocks { get; }
        public int RampLoadsPerHour { get; }
        public int QueueSlots { get; }
        public int ArrivalPerHour { get; }
        public int StorageUnits { get; }
        /// <summary>Decimal minor-unit string in the state's currency and scale.</summary>
        public string FeePerLoadBonus { get; }
    }

    /// <summary>
    /// The next tier of one structure type. Prices, durations and level locks are the server's; the client only
    /// shows them. When <see cref="LimitReached"/> is true there is no next tier and the tier fields are empty.
    /// </summary>
    public readonly struct ClientFacilityNextBuild
    {
        readonly int[] _allowedRotations;

        public ClientFacilityNextBuild(
            string structureType,
            string zone,
            int nextOrdinal,
            string price,
            long durationMs,
            int requiredLevel,
            int w,
            int h,
            int[] allowedRotations,
            bool locked,
            bool limitReached,
            ClientFacilityEffects effects)
        {
            StructureType = structureType ?? "";
            Zone = zone ?? "";
            NextOrdinal = nextOrdinal;
            Price = price ?? "";
            DurationMs = durationMs;
            RequiredLevel = requiredLevel;
            W = w;
            H = h;
            _allowedRotations = allowedRotations ?? new int[0];
            Locked = locked;
            LimitReached = limitReached;
            Effects = effects;
        }

        public string StructureType { get; }
        public string Zone { get; }
        /// <summary>0 when the limit is reached.</summary>
        public int NextOrdinal { get; }
        /// <summary>Decimal minor-unit string; empty when the limit is reached.</summary>
        public string Price { get; }
        public long DurationMs { get; }
        public int RequiredLevel { get; }
        /// <summary>Footprint width at rotation 0.</summary>
        public int W { get; }
        /// <summary>Footprint height at rotation 0.</summary>
        public int H { get; }
        public int AllowedRotationCount => _allowedRotations != null ? _allowedRotations.Length : 0;
        public bool Locked { get; }
        public bool LimitReached { get; }
        public ClientFacilityEffects Effects { get; }
        public bool HasNext => !LimitReached && NextOrdinal > 0;

        public int AllowedRotation(int index)
        {
            return _allowedRotations[index];
        }

        public bool AllowsRotation(int rotation)
        {
            if (_allowedRotations == null)
                return false;
            for (var i = 0; i < _allowedRotations.Length; i++)
            {
                if (_allowedRotations[i] == rotation)
                    return true;
            }

            return false;
        }

        /// <summary>The rotated footprint anchored at its top-left cell.</summary>
        public ClientFacilityRect Footprint(int x, int y, int rotation)
        {
            return ClientFacilityVocabulary.SwapsAxes(rotation)
                ? new ClientFacilityRect(x, y, H, W)
                : new ClientFacilityRect(x, y, W, H);
        }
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
    /// getMyFacilityState result. When <see cref="FacilityReady"/> is false only the readiness flags (and,
    /// once the economy is ready, currency and scale) are meaningful; the arrays are empty.
    /// </summary>
    public sealed class ClientFacilityState
    {
        static readonly ClientFacilityFixed[] NoFixed = new ClientFacilityFixed[0];
        static readonly ClientFacilityRect[] NoRects = new ClientFacilityRect[0];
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
            ClientFacilityFixed[] fixedStructures,
            ClientFacilityRect[] dockZones,
            ClientFacilityRect[] yardZones,
            ClientFacilityRect[] storageZones,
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
            Fixed = fixedStructures ?? NoFixed;
            DockZones = dockZones ?? NoRects;
            YardZones = yardZones ?? NoRects;
            StorageZones = storageZones ?? NoRects;
            Structures = structures ?? NoStructures;
            Construction = construction;
            Capacity = capacity;
            NextBuilds = nextBuilds ?? NoBuilds;
            CancelRefund = cancelRefund;
            Currency = currency ?? "";
            Scale = scale;
        }

        /// <summary>A state for "not read yet / no facility": every flag false, nothing to place.</summary>
        public static ClientFacilityState Empty { get; } = new ClientFacilityState(
            "", false, false, false, "", "", 0, 0, null, null, null, null, null, default, default, null, default, "", 0);

        public string ServerTime { get; }
        public bool HasCompany { get; }
        public bool EconomyReady { get; }
        public bool FacilityReady { get; }
        public string CatalogVersion { get; }
        public string PlotId { get; }
        public int GridWidth { get; }
        public int GridHeight { get; }
        public ClientFacilityFixed[] Fixed { get; }
        public ClientFacilityRect[] DockZones { get; }
        public ClientFacilityRect[] YardZones { get; }
        public ClientFacilityRect[] StorageZones { get; }
        public ClientFacilityStructure[] Structures { get; }
        public ClientFacilityConstruction Construction { get; }
        public ClientFacilityCapacity Capacity { get; }
        public ClientFacilityNextBuild[] NextBuilds { get; }
        public ClientFacilityCancelRefund CancelRefund { get; }
        public string Currency { get; }
        public int Scale { get; }

        public ClientFacilityRect Plot => new ClientFacilityRect(0, 0, GridWidth, GridHeight);

        /// <summary>The zone rectangles of <paramref name="zone"/>, or an empty array for an unknown zone.</summary>
        public ClientFacilityRect[] ZonesFor(string zone)
        {
            switch (zone)
            {
                case ClientFacilityVocabulary.ZoneDock:
                    return DockZones;
                case ClientFacilityVocabulary.ZoneYard:
                    return YardZones;
                case ClientFacilityVocabulary.ZoneStorage:
                    return StorageZones;
                default:
                    return NoRects;
            }
        }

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
            string operationId)
        {
            StructureId = structureId ?? "";
            StructureType = structureType ?? "";
            Ordinal = ordinal;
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
