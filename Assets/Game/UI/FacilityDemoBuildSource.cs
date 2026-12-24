using System;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Local demo data for the build panel when the scene has no build mode (no facility grid) or a
    /// bound real source is not ready yet. Every number here is a DEMO placeholder, not the server
    /// catalog: it copies the rows of FACILITY_CONTRACT v3 and the 9 December durations (extra ramp
    /// tiers 1–3: 3, 15 and 45 minutes at 1×, 2× and 3× the tier 1 price; cold room 24,800.00 LGC,
    /// 20 minutes) so the cards look plausible, and the panel marks the tray "Demo · sample values" and
    /// every card "Demo value". Real prices, times, levels, effects and refund terms come from
    /// getMyFacilityState through the adapter.
    /// <para>
    /// The build flow runs end to end on its own: placing never fails on placement (the server assigns
    /// the place; there is no rotation), the construction counts down in real time through
    /// <see cref="Advance"/>, a finished construction waits for its claim, and a claimed ramp moves the
    /// ramp card to its next tier until the 5-ramp limit. A second placement while one is running is
    /// refused with FACILITY_QUEUE_BUSY, as the backend would. It talks to no backend and moves no money.
    /// </para>
    /// </summary>
    public sealed class FacilityDemoBuildSource : IFacilityBuildSource
    {
        public const string DemoCurrency = "LGC";
        public const int DemoScale = 2;
        public const string DemoStructureIdPrefix = "DEMO-BUILD-";

        /// <summary>Demo placeholder: extra ramp tier 1 (15,500.00 LGC, 3 min, level 3).</summary>
        public const string DemoRampPrice = "1550000";
        public const long DemoRampDurationMs = 180000;
        public const int DemoRampLevel = 3;

        /// <summary>Extra ramps a facility can add (2 → 5 ramps).</summary>
        public const int DemoRampTiers = 3;

        /// <summary>Demo placeholder: cold room (24,800.00 LGC, 20 min, level 4).</summary>
        public const string DemoColdRoomPrice = "2480000";
        public const long DemoColdRoomDurationMs = 1200000;
        public const int DemoColdRoomLevel = 4;

        /// <summary>Where the construction label hangs by default: above the next ramp slot after two demo doors.</summary>
        public static readonly Vector3 DefaultAnchor = new Vector3(12f, 4.5f, 0f);

        static readonly string[] RampPrices = { DemoRampPrice, "3100000", "4650000" };
        /// <summary>Demo sample rows of the backend's depotBonus, by extra ramps placed; the cold rows are without a cold room.</summary>
        internal static readonly int[] DemoBonusBps = { 1500, 1700, 1900, 2100 };
        internal static readonly int[] DemoColdBonusBps = { 500, 700, 900, 1100 };

        static readonly long[] RampDurationsMs = { DemoRampDurationMs, 900000, 2700000 };

        FacilityBuildOption[] _options;
        string _placing = string.Empty;
        FacilityBuildConstruction _construction;
        long _durationMs;
        double _remainingSeconds;
        int _serial;
        int _rampsBuilt;
        bool _coldRoomBuilt;

        public FacilityDemoBuildSource()
        {
            Anchor = DefaultAnchor;
            RebuildOptions();
        }

        public bool IsDemo => true;
        public bool IsReady => true;
        public int OptionCount => _options.Length;

        public int PlaceCalls { get; private set; }
        public int CancelCalls { get; private set; }
        public int ClaimCalls { get; private set; }
        public string PlacingType => _placing;

        /// <summary>Extra ramps finished and claimed in this demo (0..<see cref="DemoRampTiers"/>).</summary>
        public int RampsBuilt => _rampsBuilt;
        public bool ColdRoomBuilt => _coldRoomBuilt;

        /// <summary>The world point the construction label hangs from while something is being built.</summary>
        public Vector3 Anchor { get; set; }

        public FacilityBuildOption GetOption(int index)
        {
            return index >= 0 && index < _options.Length ? _options[index] : default;
        }

        public FacilityBuildCancelTerms CancelTerms => new FacilityBuildCancelTerms(5000, 10000, false, 0);

        /// <summary>The server assigns the place, so the ghost is always on a valid spot while placing.</summary>
        public FacilityPlacementValidity PlacementValidity =>
            _placing.Length == 0 ? FacilityPlacementValidity.Unknown : FacilityPlacementValidity.Valid;

        public bool TryGetConstruction(out FacilityBuildConstruction construction)
        {
            construction = _construction;
            return !_construction.IsEmpty;
        }

        public bool TryGetConstructionAnchor(out Vector3 worldPosition)
        {
            worldPosition = Anchor;
            return !_construction.IsEmpty;
        }

        public float ConstructionProgress
        {
            get
            {
                if (_construction.IsEmpty || _durationMs <= 0)
                    return 0f;
                return Mathf.Clamp01(1f - (float)(_construction.RemainingMs / (double)_durationMs));
            }
        }

        /// <summary>Counts the demo construction down; finished constructions wait for a claim.</summary>
        public void Advance(float seconds)
        {
            if (_construction.IsEmpty || !(seconds > 0f) || float.IsInfinity(seconds))
                return;

            var before = _construction.RemainingMs;
            _remainingSeconds = Math.Max(0.0, _remainingSeconds - seconds);
            var remaining = (long)Math.Ceiling(_remainingSeconds * 1000.0);
            if (remaining == before)
                return;

            _construction = new FacilityBuildConstruction(
                _construction.StructureId,
                _construction.StructureType,
                remaining,
                remaining <= 0,
                string.Empty,
                DemoCurrency,
                DemoScale);
        }

        public void BeginPlacement(string structureType)
        {
            _placing = structureType ?? string.Empty;
        }

        public void EndPlacement()
        {
            _placing = string.Empty;
        }

        public void Place(Action<FacilityBuildResult> done)
        {
            PlaceCalls++;
            var option = Find(_placing);
            FacilityBuildResult result;
            if (string.IsNullOrEmpty(option.StructureType))
                result = FacilityBuildResult.Failure("FACILITY_STALE");
            else if (option.LimitReached)
                result = FacilityBuildResult.Failure("FACILITY_LIMIT_REACHED");
            else if (option.Locked)
                result = FacilityBuildResult.Failure("FACILITY_LOCKED");
            else if (!_construction.IsEmpty)
                result = FacilityBuildResult.Failure("FACILITY_QUEUE_BUSY");
            else
            {
                _serial++;
                _durationMs = option.DurationMs;
                _remainingSeconds = option.DurationMs / 1000.0;
                _construction = new FacilityBuildConstruction(
                    DemoStructureIdPrefix + _serial,
                    option.StructureType,
                    option.DurationMs,
                    false,
                    string.Empty,
                    DemoCurrency,
                    DemoScale);
                result = FacilityBuildResult.Success;
            }

            done?.Invoke(result);
        }

        public void CancelConstruction(bool withAd, Action<FacilityBuildResult> done)
        {
            CancelCalls++;
            FacilityBuildResult result;
            if (_construction.IsEmpty || _construction.IsFinished)
                result = FacilityBuildResult.Failure("CONSTRUCTION_NOT_ACTIVE");
            else if (withAd)
                result = FacilityBuildResult.Failure("AD_VERIFICATION_UNAVAILABLE");
            else
            {
                _construction = default;
                _remainingSeconds = 0.0;
                _durationMs = 0;
                result = FacilityBuildResult.Success;
            }

            done?.Invoke(result);
        }

        public void ClaimCompletion(Action<FacilityBuildResult> done)
        {
            ClaimCalls++;
            FacilityBuildResult result;
            if (_construction.IsEmpty)
                result = FacilityBuildResult.Failure("CONSTRUCTION_NOT_ACTIVE");
            else if (!_construction.IsFinished)
                result = FacilityBuildResult.Failure("CONSTRUCTION_NOT_FINISHED");
            else
            {
                if (_construction.StructureType == FacilityBuildTypes.ExtraRamp)
                    _rampsBuilt = Math.Min(DemoRampTiers, _rampsBuilt + 1);
                else if (_construction.StructureType == FacilityBuildTypes.ColdRoom)
                    _coldRoomBuilt = true;
                _construction = default;
                _durationMs = 0;
                RebuildOptions();
                result = FacilityBuildResult.Success;
            }

            done?.Invoke(result);
        }

        /// <summary>The demo rows for the next ramp, or for the cold room (<paramref name="cold"/>); none at the limit.</summary>
        internal static FacilityBuildDepotBonus DemoBonus(int ramps, bool coldRoom, bool cold)
        {
            if (cold ? coldRoom : ramps >= DemoRampTiers)
                return default;
            var next = cold ? ramps : ramps + 1;
            return new FacilityBuildDepotBonus(
                DemoBonusBps[ramps],
                DemoBonusBps[next],
                (coldRoom ? DemoBonusBps : DemoColdBonusBps)[ramps],
                (coldRoom || cold ? DemoBonusBps : DemoColdBonusBps)[next]);
        }

        void RebuildOptions()
        {
            var rampFull = _rampsBuilt >= DemoRampTiers;
            var tier = Math.Min(_rampsBuilt, DemoRampTiers - 1);
            _options = new[]
            {
                new FacilityBuildOption(
                    FacilityBuildTypes.ExtraRamp,
                    rampFull ? DemoRampTiers : _rampsBuilt + 1,
                    RampPrices[tier],
                    DemoCurrency,
                    DemoScale,
                    RampDurationsMs[tier],
                    DemoRampLevel,
                    0,
                    0,
                    false,
                    rampFull,
                    new[]
                    {
                        new FacilityBuildEffect(FacilityBuildTypes.EffectLoadingDocks, "1"),
                        new FacilityBuildEffect(FacilityBuildTypes.EffectQueueSlots, "1")
                    },
                    rampFull ? 0 : LogistiCore.Facility.FacilityV3Layout.FixedRamps + _rampsBuilt + 1,
                    DemoBonus(_rampsBuilt, _coldRoomBuilt, false)),
                new FacilityBuildOption(
                    FacilityBuildTypes.ColdRoom,
                    1,
                    DemoColdRoomPrice,
                    DemoCurrency,
                    DemoScale,
                    DemoColdRoomDurationMs,
                    DemoColdRoomLevel,
                    0,
                    0,
                    false,
                    _coldRoomBuilt,
                    new[] { new FacilityBuildEffect(FacilityBuildTypes.EffectColdRoom, "1") },
                    0,
                    DemoBonus(_rampsBuilt, _coldRoomBuilt, true))
            };
        }

        FacilityBuildOption Find(string structureType)
        {
            for (var i = 0; i < _options.Length; i++)
            {
                if (_options[i].StructureType == structureType)
                    return _options[i];
            }

            return default;
        }
    }
}
