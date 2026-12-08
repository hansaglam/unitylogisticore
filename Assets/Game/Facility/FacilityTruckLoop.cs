using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The loading ramp's truck loop as a plain state machine: Free, Arriving, Docked (the forklift loads
    /// the truck), Departing, then Free again for the next truck. Time only moves through
    /// <see cref="Step"/>, which lands every transition at its exact time, so stepping 1 s once or
    /// 0.1 s ten times ends in the same state. Presentation only: the shipment comes from an
    /// <see cref="IFacilityShipmentSource"/> and no economy value is decided here.
    /// <para>
    /// HUD contract (shared shape): poll <see cref="DockState"/>, <see cref="LoadProgress"/> and
    /// <see cref="ActiveShipment"/>, or listen to <see cref="DockStateChanged"/>, <see cref="LoadCompleted"/>
    /// and <see cref="TruckDeparted"/>. Events fire inside <see cref="Step"/>, after the state changed.
    /// </para>
    /// Nothing here allocates after construction, as long as the shipment source does not.
    /// </summary>
    public sealed class FacilityTruckLoop
    {
        /// <summary>Longer steps are cut to this, so a long pause does not run hundreds of trucks at once.</summary>
        public const float MaxStepSeconds = 60f;

        const int MaxTransitionsPerStep = 4096;

        readonly FacilityLoopTimings _timings;
        readonly FacilityForklift _forklift;
        IFacilityShipmentSource _source;
        FacilityShipment _shipment;
        float _elapsed;
        int _trucksServed;

        public FacilityTruckLoop(FacilityLoopTimings timings, IFacilityShipmentSource source)
        {
            _timings = timings ?? throw new ArgumentNullException(nameof(timings));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _forklift = new FacilityForklift(timings);
        }

        /// <summary>Raised after every ramp state change, with the new state.</summary>
        public event Action<FacilityDockState> DockStateChanged;

        /// <summary>Raised when the last pallet is in and the truck starts to leave.</summary>
        public event Action<FacilityShipment> LoadCompleted;

        /// <summary>Raised when the truck has left the site and the ramp is free.</summary>
        public event Action<FacilityShipment> TruckDeparted;

        public FacilityLoopTimings Timings => _timings;

        /// <summary>Where the next truck's shipment comes from.</summary>
        public IFacilityShipmentSource ShipmentSource => _source;

        public FacilityForklift Forklift => _forklift;

        public FacilityDockState DockState { get; private set; } = FacilityDockState.Free;

        /// <summary>The shipment of the truck arriving, docked or departing; null while the ramp is free.</summary>
        public FacilityShipment ActiveShipment => _shipment;

        /// <summary>Trucks that have loaded and left since the loop started.</summary>
        public int TrucksServed => _trucksServed;

        public float StateElapsed => _elapsed;

        /// <summary>Length of the current state in seconds. Docked reports the planned <see cref="FacilityLoopTimings.LoadSeconds"/>; the forklift decides when it ends.</summary>
        public float StateDuration
        {
            get
            {
                switch (DockState)
                {
                    case FacilityDockState.Arriving:
                        return _timings.ArriveSeconds;
                    case FacilityDockState.Docked:
                        return _timings.LoadSeconds;
                    case FacilityDockState.Departing:
                        return _timings.DepartSeconds;
                    default:
                        return _timings.FreeSeconds;
                }
            }
        }

        /// <summary>0..1 through the current state. While docked it is <see cref="LoadProgress"/>.</summary>
        public float StateProgress
        {
            get
            {
                if (DockState == FacilityDockState.Docked)
                    return LoadProgress;

                return Mathf.Clamp01(_elapsed / StateDuration);
            }
        }

        /// <summary>
        /// 0..1 of the truck at the ramp, rising as each pallet is set down. 0 while free or arriving,
        /// 1 while departing; it never falls during one truck's visit.
        /// </summary>
        public float LoadProgress
        {
            get
            {
                switch (DockState)
                {
                    case FacilityDockState.Docked:
                        var loaded = _forklift.PalletsDelivered + _forklift.DropFraction;
                        return Mathf.Clamp01(loaded / _timings.PalletsPerTruck);
                    case FacilityDockState.Departing:
                        return 1f;
                    default:
                        return 0f;
                }
            }
        }

        /// <summary>Whole cargo units loaded so far, from <see cref="LoadProgress"/>; all of them only at 1.</summary>
        public int LoadedUnits
        {
            get
            {
                if (_shipment == null)
                    return 0;

                var units = (int)Math.Floor((double)LoadProgress * _shipment.CargoUnits);
                return units > _shipment.CargoUnits ? _shipment.CargoUnits : units;
            }
        }

        /// <summary>Replaces the shipment source; the next truck to arrive takes its shipment from it.</summary>
        public void SetShipmentSource(IFacilityShipmentSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        /// <summary>
        /// Advances the loop by <paramref name="deltaSeconds"/>. Zero, negative and NaN steps do nothing;
        /// steps above <see cref="MaxStepSeconds"/> are cut to it.
        /// </summary>
        public void Step(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f))
                return;

            var remaining = deltaSeconds > MaxStepSeconds ? MaxStepSeconds : deltaSeconds;
            for (var guard = 0; remaining > 0f && guard < MaxTransitionsPerStep; guard++)
            {
                var dockLeft = DockState == FacilityDockState.Docked
                    ? float.PositiveInfinity
                    : Mathf.Max(0f, StateDuration - _elapsed);
                var forkliftLeft = _forklift.TimeToNextTransition;

                var step = remaining;
                if (dockLeft < step)
                    step = dockLeft;
                if (forkliftLeft < step)
                    step = forkliftLeft;

                var dockDue = dockLeft <= step;
                var forkliftDue = forkliftLeft <= step;

                _elapsed += step;
                _forklift.Advance(step);
                remaining -= step;

                if (forkliftDue)
                {
                    _forklift.CompleteState();
                    if (DockState == FacilityDockState.Docked && _forklift.PalletsDelivered >= _timings.PalletsPerTruck)
                        Enter(FacilityDockState.Departing);
                }

                if (dockDue)
                    CompleteDockState();
            }
        }

        void CompleteDockState()
        {
            switch (DockState)
            {
                case FacilityDockState.Free:
                    var shipment = _source.Next();
                    if (shipment == null)
                    {
                        // Nothing to load yet: stay free and ask again after another free time.
                        _elapsed = 0f;
                        return;
                    }

                    _shipment = shipment;
                    Enter(FacilityDockState.Arriving);
                    break;
                case FacilityDockState.Arriving:
                    Enter(FacilityDockState.Docked);
                    break;
                case FacilityDockState.Departing:
                    Enter(FacilityDockState.Free);
                    break;
            }
        }

        void Enter(FacilityDockState state)
        {
            DockState = state;
            _elapsed = 0f;

            switch (state)
            {
                case FacilityDockState.Docked:
                    _forklift.BeginLoading(_timings.PalletsPerTruck);
                    DockStateChanged?.Invoke(state);
                    break;
                case FacilityDockState.Departing:
                    DockStateChanged?.Invoke(state);
                    LoadCompleted?.Invoke(_shipment);
                    break;
                case FacilityDockState.Free:
                    var departed = _shipment;
                    _shipment = null;
                    _trucksServed++;
                    DockStateChanged?.Invoke(state);
                    TruckDeparted?.Invoke(departed);
                    break;
                default:
                    DockStateChanged?.Invoke(state);
                    break;
            }
        }
    }
}
