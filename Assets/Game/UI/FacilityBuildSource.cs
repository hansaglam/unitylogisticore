using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Where the ghost of the selected structure stands, as the facility grid judges it. It is a
    /// preview hint only: the backend decides when the placement is sent.
    /// </summary>
    public enum FacilityPlacementValidity
    {
        Unknown = 0,
        Valid = 1,
        Invalid = 2
    }

    /// <summary>
    /// Structure type ids, effect ids and their display keys and icons. The ids are the backend's
    /// (FACILITY_CONTRACT v3: only <see cref="ExtraRamp"/> and <see cref="ColdRoom"/> can be built;
    /// effects <see cref="EffectLoadingDocks"/>, <see cref="EffectQueueSlots"/>, <see cref="EffectColdRoom"/>).
    /// The panel never derives a rule from them.
    /// </summary>
    public static class FacilityBuildTypes
    {
        public const string ExtraRamp = "extra_ramp";
        public const string ColdRoom = "cold_room";

        public const string EffectLoadingDocks = "loadingDocks";
        public const string EffectQueueSlots = "queueSlots";

        /// <summary>A yes/no effect: the facility gains its cold room. Its line has no number.</summary>
        public const string EffectColdRoom = "coldRoom";

        // v2 effect ids. FACILITY_CONTRACT v3 no longer sends them; they stay only so an older state
        // still reads, and are shown with their old lines if they ever come.
        public const string EffectRampLoadsPerHour = "rampLoadsPerHour";
        public const string EffectArrivalPerHour = "arrivalPerHour";
        public const string EffectStorageUnits = "storageUnits";

        /// <summary>A money effect (v2): its value is minor units in the option's currency and scale.</summary>
        public const string EffectFeePerLoadBonus = "feePerLoadBonus";

        /// <summary>The Ops key of a structure's name; empty for an unknown type.</summary>
        public static string NameKey(string structureType)
        {
            switch (structureType)
            {
                case ExtraRamp:
                    return OpsContent.BuildStructureExtraRamp;
                case ColdRoom:
                    return OpsContent.BuildStructureColdRoom;
                default:
                    return string.Empty;
            }
        }

        public static string Icon(string structureType)
        {
            switch (structureType)
            {
                case ExtraRamp:
                    return UiIcons.Warehouse;
                case ColdRoom:
                    return UiIcons.ColdChain;
                default:
                    return UiIcons.Warehouse;
            }
        }

        /// <summary>The Ops key of an effect line ("+{0} ramp"); empty for an unknown effect.</summary>
        public static string EffectKey(string effectId)
        {
            switch (effectId)
            {
                case EffectLoadingDocks:
                    return OpsContent.BuildEffectLoadingDocks;
                case EffectQueueSlots:
                    return OpsContent.BuildEffectQueueSlots;
                case EffectColdRoom:
                    return OpsContent.BuildEffectColdRoom;
                case EffectRampLoadsPerHour:
                    return OpsContent.BuildEffectRampLoadsPerHour;
                case EffectArrivalPerHour:
                    return OpsContent.BuildEffectArrivalPerHour;
                case EffectStorageUnits:
                    return OpsContent.BuildEffectStorageUnits;
                case EffectFeePerLoadBonus:
                    return OpsContent.BuildEffectFeePerLoadBonus;
                default:
                    return string.Empty;
            }
        }
    }

    /// <summary>
    /// One effect of a structure as the backend states it: an effect id and its value as a decimal
    /// string (a count, or minor units for <see cref="FacilityBuildTypes.EffectFeePerLoadBonus"/>).
    /// </summary>
    public readonly struct FacilityBuildEffect
    {
        public readonly string Id;
        public readonly string Value;

        public FacilityBuildEffect(string id, string value)
        {
            Id = id ?? string.Empty;
            Value = value ?? string.Empty;
        }
    }

    /// <summary>
    /// What a structure does to the depot bonus, in basis points as the backend states them: a normal load and a cold one,
    /// without and with the structure. The default is none: the card then has no bonus line.
    /// </summary>
    public readonly struct FacilityBuildDepotBonus : IEquatable<FacilityBuildDepotBonus>
    {
        public readonly bool HasValue;
        public readonly int StandardFrom;
        public readonly int StandardTo;
        public readonly int ColdFrom;
        public readonly int ColdTo;

        public FacilityBuildDepotBonus(int standardFrom, int standardTo, int coldFrom, int coldTo)
        {
            HasValue = true;
            StandardFrom = standardFrom;
            StandardTo = standardTo;
            ColdFrom = coldFrom;
            ColdTo = coldTo;
        }

        public bool Equals(FacilityBuildDepotBonus other)
        {
            return HasValue == other.HasValue
                && StandardFrom == other.StandardFrom
                && StandardTo == other.StandardTo
                && ColdFrom == other.ColdFrom
                && ColdTo == other.ColdTo;
        }

        public override bool Equals(object obj) => obj is FacilityBuildDepotBonus other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(HasValue, StandardFrom, StandardTo, ColdFrom, ColdTo);
    }

    /// <summary>
    /// The next build of one structure type, as display data from the backend (getMyFacilityState
    /// nextBuilds). Price is minor units as a decimal string with the backend's currency and scale;
    /// the duration is milliseconds. Locked and LimitReached are the backend's presentation hints.
    /// Nothing here is computed on the client.
    /// </summary>
    public readonly struct FacilityBuildOption
    {
        public readonly string StructureType;
        public readonly int NextOrdinal;
        public readonly string PriceMinor;
        public readonly string Currency;
        public readonly int Scale;
        public readonly long DurationMs;
        public readonly int RequiredLevel;
        public readonly int Width;
        public readonly int Height;
        public readonly bool Locked;
        public readonly bool LimitReached;
        public readonly FacilityBuildEffect[] Effects;

        /// <summary>The dock slot (3..5) the next extra ramp goes into, as the backend states it; 0 when it has none.</summary>
        public readonly int Slot;

        public readonly FacilityBuildDepotBonus DepotBonus;

        public FacilityBuildOption(
            string structureType,
            int nextOrdinal,
            string priceMinor,
            string currency,
            int scale,
            long durationMs,
            int requiredLevel,
            int width,
            int height,
            bool locked,
            bool limitReached,
            FacilityBuildEffect[] effects,
            int slot = 0,
            FacilityBuildDepotBonus depotBonus = default)
        {
            StructureType = structureType ?? string.Empty;
            NextOrdinal = nextOrdinal < 0 ? 0 : nextOrdinal;
            PriceMinor = priceMinor ?? string.Empty;
            Currency = currency ?? string.Empty;
            Scale = scale;
            DurationMs = durationMs < 0 ? 0 : durationMs;
            RequiredLevel = requiredLevel < 0 ? 0 : requiredLevel;
            Width = width < 0 ? 0 : width;
            Height = height < 0 ? 0 : height;
            Locked = locked;
            LimitReached = limitReached;
            Effects = effects ?? Array.Empty<FacilityBuildEffect>();
            Slot = slot < 0 ? 0 : slot;
            DepotBonus = depotBonus;
        }

        /// <summary>True when the player may pick it to place (the backend still decides).</summary>
        public bool CanSelect => !Locked && !LimitReached && !string.IsNullOrEmpty(StructureType);
    }

    /// <summary>
    /// The facility's one active construction. RemainingMs is the backend's remaining time, kept
    /// counting down by the source; 0 means finished. Claimable is true once it is finished and its
    /// completion has not been claimed. RefundMinor is the cancel refund in minor units only when the
    /// backend states it; empty otherwise (the panel then shows the refund share alone).
    /// </summary>
    public readonly struct FacilityBuildConstruction
    {
        public readonly string StructureId;
        public readonly string StructureType;
        public readonly long RemainingMs;
        public readonly bool Claimable;
        public readonly string RefundMinor;
        public readonly string Currency;
        public readonly int Scale;

        public FacilityBuildConstruction(
            string structureId,
            string structureType,
            long remainingMs,
            bool claimable,
            string refundMinor,
            string currency,
            int scale)
        {
            StructureId = structureId ?? string.Empty;
            StructureType = structureType ?? string.Empty;
            RemainingMs = remainingMs < 0 ? 0 : remainingMs;
            Claimable = claimable;
            RefundMinor = refundMinor ?? string.Empty;
            Currency = currency ?? string.Empty;
            Scale = scale;
        }

        public bool IsEmpty => string.IsNullOrEmpty(StructureId);
        public bool IsFinished => RemainingMs <= 0;
    }

    /// <summary>
    /// The backend's cancel terms (getMyFacilityState cancelRefund): refund shares in basis points,
    /// whether the rewarded-ad refund can be used at all (server verification available) and how many
    /// ad refunds are left today.
    /// </summary>
    public readonly struct FacilityBuildCancelTerms
    {
        public readonly int RefundBps;
        public readonly int AdRefundBps;
        public readonly bool AdAvailable;
        public readonly int AdRemainingToday;

        public FacilityBuildCancelTerms(int refundBps, int adRefundBps, bool adAvailable, int adRemainingToday)
        {
            RefundBps = refundBps < 0 ? 0 : refundBps;
            AdRefundBps = adRefundBps < 0 ? 0 : adRefundBps;
            AdAvailable = adAvailable;
            AdRemainingToday = adRemainingToday < 0 ? 0 : adRemainingToday;
        }

        /// <summary>The ad option can be sent: verification is available and today's limit is not used up.</summary>
        public bool AdUsable => AdAvailable && AdRemainingToday > 0;
    }

    /// <summary>
    /// The outcome of one build intent: success, or the backend's details code (e.g.
    /// FACILITY_QUEUE_BUSY). The panel shows <see cref="MessageKey"/> from the Ops table.
    /// </summary>
    public readonly struct FacilityBuildResult
    {
        public readonly bool Ok;
        public readonly string ErrorCode;

        /// <summary>True for a confirmed claimStructureCompletion that carried its progression (reward popup).</summary>
        public readonly bool HasClaimReward;

        /// <summary>XP the claim credited (the backend catalog tier's xp); -1 when the source does not know it.</summary>
        public readonly int XpGained;

        /// <summary>The company level the source last read before the claim; -1 when unknown.</summary>
        public readonly int LevelBefore;

        /// <summary>The claim result's level; -1 when absent.</summary>
        public readonly int LevelAfter;

        FacilityBuildResult(bool ok, string errorCode, bool hasClaimReward = false, int xpGained = -1, int levelBefore = -1, int levelAfter = -1)
        {
            Ok = ok;
            ErrorCode = errorCode ?? string.Empty;
            HasClaimReward = hasClaimReward;
            XpGained = xpGained;
            LevelBefore = levelBefore;
            LevelAfter = levelAfter;
        }

        public static FacilityBuildResult Success => new FacilityBuildResult(true, string.Empty);

        /// <summary>
        /// A confirmed construction claim with backend values for the reward popup: the tier's XP from the
        /// facility catalog, the level read before the claim and the claim result's level.
        /// </summary>
        public static FacilityBuildResult Claimed(int xpGained, int levelBefore, int levelAfter)
        {
            return new FacilityBuildResult(true, string.Empty, true, xpGained, levelBefore, levelAfter);
        }

        public static FacilityBuildResult Failure(string errorCode)
        {
            return new FacilityBuildResult(false, errorCode);
        }

        /// <summary>errors.&lt;code&gt;, the backend's messageKey; empty on success.</summary>
        public string MessageKey => Ok ? string.Empty : ClientCallableErrors.MessageKey(ErrorCode);
    }

    /// <summary>
    /// What the build panel reads and the intents it sends. The facility simulation's build
    /// controller provides it through an adapter at merge time; until then
    /// <see cref="FacilityDemoBuildSource"/> stands in. Placement preview calls (begin, end) only show
    /// the ghost in the place the server assigns; there is no rotation. Place, cancel and claim are player intents: each call sends
    /// one command and calls <c>done</c> exactly once, possibly before it returns. The panel never
    /// retries them.
    /// </summary>
    public interface IFacilityBuildSource
    {
        /// <summary>True when the data is local demo data rather than the backend's.</summary>
        bool IsDemo { get; }

        /// <summary>False while the facility state has not been read yet.</summary>
        bool IsReady { get; }

        int OptionCount { get; }
        FacilityBuildOption GetOption(int index);

        bool TryGetConstruction(out FacilityBuildConstruction construction);
        FacilityBuildCancelTerms CancelTerms { get; }

        void BeginPlacement(string structureType);
        void EndPlacement();
        FacilityPlacementValidity PlacementValidity { get; }

        void Place(Action<FacilityBuildResult> done);
        void CancelConstruction(bool withAd, Action<FacilityBuildResult> done);
        void ClaimCompletion(Action<FacilityBuildResult> done);

        /// <summary>
        /// The world point above the slot under construction (the top centre of its site), where the
        /// HUD hangs the construction label; false when nothing is being built or the slot is unknown.
        /// The default keeps a source that predates the label compiling.
        /// </summary>
        bool TryGetConstructionAnchor(out Vector3 worldPosition)
        {
            worldPosition = default;
            return false;
        }

        /// <summary>
        /// Progress of the active construction, 0..1, from the server's start and end times (the
        /// source's own countdown between reads); 0 when nothing is being built.
        /// </summary>
        float ConstructionProgress => 0f;
    }
}
