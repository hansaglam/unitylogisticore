using System;

namespace LogistiCore.UI
{
    /// <summary>
    /// Local demo data for the build panel while the facility build controller is developed
    /// separately. Every number here is a DEMO placeholder, not the server catalog: real prices,
    /// times, levels, effects and refund terms come from getMyFacilityState through the adapter. The
    /// panel marks it "Demo". It shows one structure of each state: selectable (waiting area), locked
    /// (extra ramp) and limit reached (warehouse section). Only the footprints follow the build table.
    /// Its placement check is fake on purpose: even rotation steps are fine, odd ones are not. It talks
    /// to no backend and moves no money.
    /// </summary>
    public sealed class FacilityDemoBuildSource : IFacilityBuildSource
    {
        public const string DemoCurrency = "LGC";
        public const int DemoScale = 2;
        public const int DemoLockedLevel = 99;
        public const string DemoStructureIdPrefix = "DEMO-BUILD-";

        readonly FacilityBuildOption[] _options;
        string _placing = string.Empty;
        int _rotationStep;
        FacilityBuildConstruction _construction;
        float _remainingSeconds;
        int _serial;

        public FacilityDemoBuildSource()
        {
            _options = new[]
            {
                new FacilityBuildOption(
                    FacilityBuildTypes.ExtraRamp,
                    1,
                    "100000",
                    DemoCurrency,
                    DemoScale,
                    30000,
                    DemoLockedLevel,
                    3,
                    2,
                    true,
                    false,
                    new[] { new FacilityBuildEffect(FacilityBuildTypes.EffectLoadingDocks, "1") }),
                new FacilityBuildOption(
                    FacilityBuildTypes.WaitingArea,
                    1,
                    "100000",
                    DemoCurrency,
                    DemoScale,
                    20000,
                    1,
                    4,
                    3,
                    false,
                    false,
                    new[]
                    {
                        new FacilityBuildEffect(FacilityBuildTypes.EffectQueueSlots, "1"),
                        new FacilityBuildEffect(FacilityBuildTypes.EffectArrivalPerHour, "1")
                    }),
                new FacilityBuildOption(
                    FacilityBuildTypes.StorageSection,
                    0,
                    string.Empty,
                    DemoCurrency,
                    DemoScale,
                    0,
                    0,
                    4,
                    4,
                    false,
                    true,
                    new[] { new FacilityBuildEffect(FacilityBuildTypes.EffectStorageUnits, "1") })
            };
        }

        public bool IsDemo => true;
        public bool IsReady => true;
        public int OptionCount => _options.Length;

        public int PlaceCalls { get; private set; }
        public int CancelCalls { get; private set; }
        public int ClaimCalls { get; private set; }
        public string PlacingType => _placing;
        public int RotationStep => _rotationStep;

        public FacilityBuildOption GetOption(int index)
        {
            return index >= 0 && index < _options.Length ? _options[index] : default;
        }

        public FacilityBuildCancelTerms CancelTerms => new FacilityBuildCancelTerms(5000, 10000, false, 0);

        public FacilityPlacementValidity PlacementValidity =>
            _placing.Length == 0
                ? FacilityPlacementValidity.Unknown
                : _rotationStep % 2 == 0 ? FacilityPlacementValidity.Valid : FacilityPlacementValidity.Invalid;

        public bool TryGetConstruction(out FacilityBuildConstruction construction)
        {
            construction = _construction;
            return !_construction.IsEmpty;
        }

        /// <summary>Counts the demo construction down; finished constructions wait for a claim.</summary>
        public void Advance(float seconds)
        {
            if (_construction.IsEmpty || !(seconds > 0f) || float.IsInfinity(seconds))
                return;

            var before = _construction.RemainingMs;
            _remainingSeconds = Math.Max(0f, _remainingSeconds - seconds);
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
            _rotationStep = 0;
        }

        public void RotatePlacement()
        {
            if (_placing.Length > 0)
                _rotationStep = (_rotationStep + 1) % 4;
        }

        public void EndPlacement()
        {
            _placing = string.Empty;
            _rotationStep = 0;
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
            else if (PlacementValidity != FacilityPlacementValidity.Valid)
                result = FacilityBuildResult.Failure("FACILITY_PLACEMENT_INVALID");
            else
            {
                _serial++;
                _remainingSeconds = option.DurationMs / 1000f;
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
                _remainingSeconds = 0f;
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
                _construction = default;
                result = FacilityBuildResult.Success;
            }

            done?.Invoke(result);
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
