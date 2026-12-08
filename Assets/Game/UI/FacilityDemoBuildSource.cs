using System;

namespace LogistiCore.UI
{
    /// <summary>
    /// Local demo data for the build panel when no backend facility state is ready (no emulator, or
    /// before the first read). Every number here is a DEMO placeholder, not the server catalog: it
    /// copies the UNAPPROVED CANDIDATE rows of FACILITY_CONTRACT v3 (extra ramp tier 1, cold room) so
    /// the cards look plausible, and the panel marks the tray "Demo · sample values" and every card
    /// "Demo value". Real prices, times, levels, effects and refund terms come from getMyFacilityState
    /// through the adapter, which replaces this as soon as it is ready. Both cards can be picked. There
    /// are no footprints (v3 places structures in fixed slots). Its placement check is fake on purpose:
    /// even rotation steps are fine, odd ones are not. It talks to no backend and moves no money.
    /// </summary>
    public sealed class FacilityDemoBuildSource : IFacilityBuildSource
    {
        public const string DemoCurrency = "LGC";
        public const int DemoScale = 2;
        public const string DemoStructureIdPrefix = "DEMO-BUILD-";

        /// <summary>Demo placeholder: extra ramp tier 1 (candidate 15,500.00 LGC, 10 min, level 3).</summary>
        public const string DemoRampPrice = "1550000";
        public const long DemoRampDurationMs = 600000;
        public const int DemoRampLevel = 3;

        /// <summary>Demo placeholder: cold room (candidate 24,800.00 LGC, 30 min, level 4).</summary>
        public const string DemoColdRoomPrice = "2480000";
        public const long DemoColdRoomDurationMs = 1800000;
        public const int DemoColdRoomLevel = 4;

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
                    DemoRampPrice,
                    DemoCurrency,
                    DemoScale,
                    DemoRampDurationMs,
                    DemoRampLevel,
                    0,
                    0,
                    false,
                    false,
                    new[]
                    {
                        new FacilityBuildEffect(FacilityBuildTypes.EffectLoadingDocks, "1"),
                        new FacilityBuildEffect(FacilityBuildTypes.EffectQueueSlots, "1")
                    }),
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
                    false,
                    new[] { new FacilityBuildEffect(FacilityBuildTypes.EffectColdRoom, "1") })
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
