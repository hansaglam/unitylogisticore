using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>Where one yard truck is in its visit. Inactive trucks are off site and hidden.</summary>
    public enum FacilityYardTruckState
    {
        Inactive = 0,

        /// <summary>Driving in from the gate to its waiting slot.</summary>
        ToQueue = 1,

        /// <summary>Standing at its waiting slot.</summary>
        Queued = 2,

        /// <summary>Moving up from its waiting slot to the next one.</summary>
        MoveUp = 3,

        /// <summary>Driving to its ramp, from the gate or from the first waiting slot, and backing on.</summary>
        ToDock = 4,

        /// <summary>At the ramp while the ramp's forklift loads it.</summary>
        Docked = 5,

        /// <summary>Loaded and driving off site.</summary>
        Departing = 6
    }

    /// <summary>
    /// The facility's trucks, ramps and waiting slots as a plain simulation: as many trucks dock at once as there
    /// are active ramps (<see cref="RampCount"/>, 1..<see cref="MaxRamps"/>; the facility read's
    /// capacity.loadingDocks), and up to one more truck per ramp waits in the waiting slots, first come first
    /// served. When a ramp frees, the truck at the first waiting slot drives to it and the others move up a slot.
    /// <list type="bullet">
    /// <item>A new truck enters at most every <see cref="FacilityLoopTimings.ArrivalGapSeconds"/>: straight to the
    /// lowest free ramp when nobody waits, else to the next waiting slot when every ramp is taken.</item>
    /// <item>A ramp stays free for <see cref="FacilityLoopTimings.FreeSeconds"/> after a truck leaves before it takes
    /// the next one. Each ramp has its own forklift; the truck leaves when its last pallet is in.</item>
    /// <item>A contract never has two trucks on site at once (demo shipments excepted).</item>
    /// </list>
    /// Time only moves through <see cref="Step"/>, which lands every transition at its exact time, so stepping 1 s
    /// once or 0.1 s ten times ends in the same state. Presentation only: no economy value is decided here; the
    /// shipments come from an <see cref="IFacilityShipmentSource"/>.
    /// <para>
    /// HUD contract (shared shape): <see cref="DockState"/>, <see cref="LoadProgress"/> and <see cref="ActiveShipment"/>
    /// describe the focus truck (<see cref="FocusTruck"/>): the one truck at a ramp that the HUD labels. Focus stays on
    /// a truck until it leaves, then moves to the docked truck with the most load, else the one arriving with the most
    /// progress, else one departing. Per-ramp and per-truck data are available too.
    /// </para>
    /// Nothing here allocates after construction, as long as the shipment source does not.
    /// </summary>
    public sealed class FacilityTruckYard
    {
        public const int MaxRamps = 5;
        public const int DefaultRamps = 2;

        /// <summary>One truck per ramp plus one per waiting slot.</summary>
        public const int MaxTrucks = MaxRamps * 2;

        /// <summary>Longer steps are cut to this, so a long pause does not run hundreds of trucks at once.</summary>
        public const float MaxStepSeconds = 60f;

        const int MaxTransitionsPerStep = 4096;

        sealed class Truck
        {
            public FacilityYardTruckState State;
            public float Elapsed;
            public FacilityShipment Shipment;
            public int Ramp = -1;
            public int Slot = -1;
            public int FromSlot = -1;
        }

        sealed class Ramp
        {
            public int Truck = -1;
            public float FreeElapsed;
            public FacilityForklift Forklift;
        }

        readonly FacilityLoopTimings _timings;
        readonly Truck[] _trucks = new Truck[MaxTrucks];
        readonly Ramp[] _ramps = new Ramp[MaxRamps];
        readonly int[] _queue = new int[MaxRamps];
        IFacilityShipmentSource _source;
        int _queueCount;
        int _rampCount;
        float _gateElapsed;
        int _trucksServed;
        int _focus = -1;

        public FacilityTruckYard(FacilityLoopTimings timings, IFacilityShipmentSource source, int rampCount = DefaultRamps)
        {
            _timings = timings ?? throw new ArgumentNullException(nameof(timings));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            for (var i = 0; i < MaxTrucks; i++)
                _trucks[i] = new Truck();
            for (var i = 0; i < MaxRamps; i++)
                _ramps[i] = new Ramp { Forklift = new FacilityForklift(timings) };
            _rampCount = ClampRamps(rampCount);
            // The first truck enters as soon as the first ramp has been free for FreeSeconds.
            _gateElapsed = timings.ArrivalGapSeconds;
        }

        /// <summary>Raised after a ramp's state changes: ramp index and new state.</summary>
        public event Action<int, FacilityDockState> DockStateChanged;

        /// <summary>Raised when the last pallet is in and the truck starts to leave.</summary>
        public event Action<FacilityShipment> LoadCompleted;

        /// <summary>Raised when a truck has left the site.</summary>
        public event Action<FacilityShipment> TruckDeparted;

        /// <summary>Raised when a truck joins or leaves the waiting line.</summary>
        public event Action QueueChanged;

        public FacilityLoopTimings Timings => _timings;

        public IFacilityShipmentSource ShipmentSource => _source;

        /// <summary>Active ramps (= waiting slots).</summary>
        public int RampCount => _rampCount;

        /// <summary>Waiting slots: always one per active ramp.</summary>
        public int QueueSlotCount => _rampCount;

        /// <summary>Trucks in the waiting line, including those still driving to or between waiting slots.</summary>
        public int QueueCount => _queueCount;

        /// <summary>Trucks that have loaded and left since the yard started.</summary>
        public int TrucksServed => _trucksServed;

        /// <summary>Seconds the gate has waited since the last truck entered (capped at the arrival gap).</summary>
        public float GateElapsed => _gateElapsed;

        // ----- Focus (the HUD's truck) -----

        /// <summary>The truck the HUD labels, or -1 when no truck is at a ramp.</summary>
        public int FocusTruck => _focus;

        /// <summary>The focus truck's ramp, or -1.</summary>
        public int FocusRamp => _focus >= 0 ? _trucks[_focus].Ramp : -1;

        public FacilityDockState DockState => _focus >= 0 ? RampState(_trucks[_focus].Ramp) : FacilityDockState.Free;

        /// <summary>0..1 of the focus truck's load; see <see cref="RampLoadProgress"/>.</summary>
        public float LoadProgress => _focus >= 0 ? RampLoadProgress(_trucks[_focus].Ramp) : 0f;

        /// <summary>The focus truck's shipment; null when no truck is at a ramp.</summary>
        public FacilityShipment ActiveShipment => _focus >= 0 ? _trucks[_focus].Shipment : null;

        /// <summary>Whole cargo units of the focus truck loaded so far; all of them only at 1.</summary>
        public int LoadedUnits => _focus >= 0 ? RampLoadedUnits(_trucks[_focus].Ramp) : 0;

        /// <summary>The focus ramp's forklift, or the first ramp's when no truck is at a ramp.</summary>
        public FacilityForklift Forklift => RampForklift(FocusRamp >= 0 ? FocusRamp : 0);

        // ----- Ramps -----

        public FacilityDockState RampState(int ramp)
        {
            if (!ValidRamp(ramp) || _ramps[ramp].Truck < 0)
                return FacilityDockState.Free;

            switch (_trucks[_ramps[ramp].Truck].State)
            {
                case FacilityYardTruckState.ToDock:
                    return FacilityDockState.Arriving;
                case FacilityYardTruckState.Docked:
                    return FacilityDockState.Docked;
                case FacilityYardTruckState.Departing:
                    return FacilityDockState.Departing;
                default:
                    return FacilityDockState.Free;
            }
        }

        /// <summary>The truck at or heading to a ramp, or -1.</summary>
        public int RampTruck(int ramp)
        {
            return ValidRamp(ramp) ? _ramps[ramp].Truck : -1;
        }

        public FacilityForklift RampForklift(int ramp)
        {
            return ValidRamp(ramp) ? _ramps[ramp].Forklift : null;
        }

        public FacilityShipment RampShipment(int ramp)
        {
            var truck = RampTruck(ramp);
            return truck >= 0 ? _trucks[truck].Shipment : null;
        }

        /// <summary>
        /// 0..1 of the truck at a ramp, rising as each pallet is set down: 0 while free or arriving, 1 while
        /// departing; it never falls during one truck's visit.
        /// </summary>
        public float RampLoadProgress(int ramp)
        {
            switch (RampState(ramp))
            {
                case FacilityDockState.Docked:
                    var forklift = _ramps[ramp].Forklift;
                    var loaded = forklift.PalletsDelivered + forklift.DropFraction;
                    return Mathf.Clamp01(loaded / _timings.PalletsPerTruck);
                case FacilityDockState.Departing:
                    return 1f;
                default:
                    return 0f;
            }
        }

        public int RampLoadedUnits(int ramp)
        {
            var shipment = RampShipment(ramp);
            if (shipment == null)
                return 0;

            var units = (int)Math.Floor((double)RampLoadProgress(ramp) * shipment.CargoUnits);
            return units > shipment.CargoUnits ? shipment.CargoUnits : units;
        }

        // ----- Trucks -----

        public FacilityYardTruckState TruckState(int truck)
        {
            return ValidTruck(truck) ? _trucks[truck].State : FacilityYardTruckState.Inactive;
        }

        public bool IsTruckActive(int truck)
        {
            return TruckState(truck) != FacilityYardTruckState.Inactive;
        }

        public FacilityShipment TruckShipment(int truck)
        {
            return ValidTruck(truck) ? _trucks[truck].Shipment : null;
        }

        /// <summary>The ramp a truck docks at or heads to, or -1 while it is not assigned one.</summary>
        public int TruckRamp(int truck)
        {
            return ValidTruck(truck) ? _trucks[truck].Ramp : -1;
        }

        /// <summary>The waiting slot a truck stands at or drives to, or -1 outside the waiting line.</summary>
        public int TruckSlot(int truck)
        {
            return ValidTruck(truck) ? _trucks[truck].Slot : -1;
        }

        /// <summary>For <see cref="FacilityYardTruckState.ToDock"/>: the waiting slot it left (0), or -1 from the gate.</summary>
        public int TruckFromSlot(int truck)
        {
            return ValidTruck(truck) ? _trucks[truck].FromSlot : -1;
        }

        /// <summary>Length of a truck's current state; Docked reports the planned load time, the forklift decides when it ends.</summary>
        public float TruckStateDuration(int truck)
        {
            return ValidTruck(truck) ? DurationOf(_trucks[truck]) : 0f;
        }

        /// <summary>0..1 through a truck's current state; Docked reports its ramp's load progress.</summary>
        public float TruckStateProgress(int truck)
        {
            if (!ValidTruck(truck))
                return 0f;

            var t = _trucks[truck];
            switch (t.State)
            {
                case FacilityYardTruckState.Inactive:
                case FacilityYardTruckState.Queued:
                    return 0f;
                case FacilityYardTruckState.Docked:
                    return RampLoadProgress(t.Ramp);
                default:
                    return Mathf.Clamp01(t.Elapsed / DurationOf(t));
            }
        }

        /// <summary>The truck at waiting-line position <paramref name="position"/> (0 = next to dock), or -1.</summary>
        public int QueueTruck(int position)
        {
            return position >= 0 && position < _queueCount ? _queue[position] : -1;
        }

        // ----- Control -----

        /// <summary>Replaces the shipment source; the next truck to enter takes its shipment from it.</summary>
        public void SetShipmentSource(IFacilityShipmentSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        /// <summary>
        /// Sets the active ramps (clamped to 1..<see cref="MaxRamps"/>). A ramp switched off finishes the truck it has;
        /// a waiting line longer than the new slot count keeps its trucks but takes no new ones until it is shorter.
        /// </summary>
        public void SetRampCount(int count)
        {
            var clamped = ClampRamps(count);
            if (clamped == _rampCount)
                return;
            _rampCount = clamped;
            Dispatch();
        }

        /// <summary>
        /// Advances the yard by <paramref name="deltaSeconds"/>. Zero, negative and NaN steps do nothing;
        /// steps above <see cref="MaxStepSeconds"/> are cut to it.
        /// </summary>
        public void Step(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f))
                return;

            var remaining = deltaSeconds > MaxStepSeconds ? MaxStepSeconds : deltaSeconds;
            Dispatch();
            for (var guard = 0; remaining > 0f && guard < MaxTransitionsPerStep; guard++)
            {
                var step = remaining;
                for (var i = 0; i < MaxTrucks; i++)
                {
                    var left = TimeLeft(_trucks[i]);
                    if (left < step)
                        step = left;
                }

                for (var r = 0; r < MaxRamps; r++)
                {
                    var ramp = _ramps[r];
                    var forkliftLeft = ramp.Forklift.TimeToNextTransition;
                    if (forkliftLeft < step)
                        step = forkliftLeft;
                    if (r < _rampCount && ramp.Truck < 0 && ramp.FreeElapsed < _timings.FreeSeconds)
                    {
                        var freeLeft = _timings.FreeSeconds - ramp.FreeElapsed;
                        if (freeLeft < step)
                            step = freeLeft;
                    }
                }

                if (_gateElapsed < _timings.ArrivalGapSeconds)
                {
                    var gateLeft = _timings.ArrivalGapSeconds - _gateElapsed;
                    if (gateLeft < step)
                        step = gateLeft;
                }

                if (step < 0f)
                    step = 0f;
                remaining -= step;
                Advance(step);
                CompleteDue();
                Dispatch();
            }
        }

        void Advance(float step)
        {
            for (var i = 0; i < MaxTrucks; i++)
            {
                var truck = _trucks[i];
                if (truck.State != FacilityYardTruckState.Inactive)
                    truck.Elapsed += step;
            }

            for (var r = 0; r < MaxRamps; r++)
            {
                var ramp = _ramps[r];
                ramp.Forklift.Advance(step);
                if (ramp.Truck < 0 && ramp.FreeElapsed < _timings.FreeSeconds)
                    ramp.FreeElapsed = Mathf.Min(_timings.FreeSeconds, ramp.FreeElapsed + step);
            }

            if (_gateElapsed < _timings.ArrivalGapSeconds)
                _gateElapsed = Mathf.Min(_timings.ArrivalGapSeconds, _gateElapsed + step);
        }

        void CompleteDue()
        {
            for (var r = 0; r < MaxRamps; r++)
            {
                var ramp = _ramps[r];
                if (ramp.Forklift.TimeToNextTransition > 0f)
                    continue;

                ramp.Forklift.CompleteState();
                if (ramp.Truck >= 0)
                {
                    var truck = _trucks[ramp.Truck];
                    if (truck.State == FacilityYardTruckState.Docked && ramp.Forklift.PalletsDelivered >= _timings.PalletsPerTruck)
                    {
                        Enter(ramp.Truck, FacilityYardTruckState.Departing);
                        RaiseRamp(r);
                        LoadCompleted?.Invoke(truck.Shipment);
                    }
                }
            }

            for (var i = 0; i < MaxTrucks; i++)
            {
                if (TimeLeft(_trucks[i]) > 0f)
                    continue;

                var truck = _trucks[i];
                switch (truck.State)
                {
                    case FacilityYardTruckState.ToQueue:
                    case FacilityYardTruckState.MoveUp:
                        Enter(i, FacilityYardTruckState.Queued);
                        break;
                    case FacilityYardTruckState.ToDock:
                        Enter(i, FacilityYardTruckState.Docked);
                        _ramps[truck.Ramp].Forklift.BeginLoading(_timings.PalletsPerTruck);
                        RaiseRamp(truck.Ramp);
                        break;
                    case FacilityYardTruckState.Departing:
                        Depart(i);
                        break;
                }
            }
        }

        void Depart(int index)
        {
            var truck = _trucks[index];
            var rampIndex = truck.Ramp;
            var shipment = truck.Shipment;
            truck.State = FacilityYardTruckState.Inactive;
            truck.Elapsed = 0f;
            truck.Shipment = null;
            truck.Ramp = -1;
            truck.Slot = -1;
            truck.FromSlot = -1;
            if (ValidRamp(rampIndex))
            {
                _ramps[rampIndex].Truck = -1;
                _ramps[rampIndex].FreeElapsed = 0f;
            }

            _trucksServed++;
            UpdateFocus();
            RaiseRamp(rampIndex);
            TruckDeparted?.Invoke(shipment);
        }

        /// <summary>Instant moves: the first waiting truck to a free ramp, a new truck from the gate, waiting trucks moving up.</summary>
        void Dispatch()
        {
            var queueChanged = false;

            // The first waiting truck takes the lowest free ramp once it stands at the first slot.
            if (_queueCount > 0)
            {
                var head = _queue[0];
                var truck = _trucks[head];
                var ramp = AvailableRamp();
                if (ramp >= 0 && truck.State == FacilityYardTruckState.Queued && truck.Slot == 0)
                {
                    RemoveQueueHead();
                    truck.FromSlot = 0;
                    truck.Slot = -1;
                    AssignRamp(head, ramp);
                    queueChanged = true;
                }
            }

            // The gate lets a truck in when the arrival gap has passed and there is room for it.
            if (_gateElapsed >= _timings.ArrivalGapSeconds)
            {
                var ramp = _queueCount == 0 ? AvailableRamp() : -1;
                var toQueue = ramp < 0 && AllRampsTaken() && _queueCount < _rampCount;
                if (ramp >= 0 || toQueue)
                {
                    var free = FreeTruck();
                    if (free >= 0)
                    {
                        var shipment = _source.Next();
                        _gateElapsed = 0f;
                        if (shipment != null && !IsOnSite(shipment))
                        {
                            var truck = _trucks[free];
                            truck.Shipment = shipment;
                            truck.FromSlot = -1;
                            if (ramp >= 0)
                            {
                                AssignRamp(free, ramp);
                            }
                            else
                            {
                                truck.Slot = _queueCount;
                                _queue[_queueCount++] = free;
                                Enter(free, FacilityYardTruckState.ToQueue);
                                queueChanged = true;
                            }
                        }
                    }
                }
            }

            // Waiting trucks standing behind an empty slot move up one slot.
            for (var position = 0; position < _queueCount; position++)
            {
                var index = _queue[position];
                var truck = _trucks[index];
                if (truck.State == FacilityYardTruckState.Queued && truck.Slot > position)
                {
                    truck.Slot--;
                    Enter(index, FacilityYardTruckState.MoveUp);
                }
            }

            if (queueChanged)
                QueueChanged?.Invoke();
        }

        void AssignRamp(int truckIndex, int rampIndex)
        {
            _ramps[rampIndex].Truck = truckIndex;
            _trucks[truckIndex].Ramp = rampIndex;
            Enter(truckIndex, FacilityYardTruckState.ToDock);
            UpdateFocus();
            RaiseRamp(rampIndex);
        }

        void RemoveQueueHead()
        {
            for (var i = 1; i < _queueCount; i++)
                _queue[i - 1] = _queue[i];
            _queueCount--;
            _queue[_queueCount] = -1;
        }

        int AvailableRamp()
        {
            for (var r = 0; r < _rampCount; r++)
            {
                var ramp = _ramps[r];
                if (ramp.Truck < 0 && ramp.FreeElapsed >= _timings.FreeSeconds)
                    return r;
            }

            return -1;
        }

        bool AllRampsTaken()
        {
            for (var r = 0; r < _rampCount; r++)
            {
                if (_ramps[r].Truck < 0)
                    return false;
            }

            return true;
        }

        int FreeTruck()
        {
            for (var i = 0; i < MaxTrucks; i++)
            {
                if (_trucks[i].State == FacilityYardTruckState.Inactive)
                    return i;
            }

            return -1;
        }

        bool IsOnSite(FacilityShipment shipment)
        {
            if (shipment.IsDemo)
                return false;

            for (var i = 0; i < MaxTrucks; i++)
            {
                var other = _trucks[i].Shipment;
                if (other != null && _trucks[i].State != FacilityYardTruckState.Inactive
                    && string.Equals(other.ContractId, shipment.ContractId, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        void Enter(int index, FacilityYardTruckState state)
        {
            var truck = _trucks[index];
            truck.State = state;
            truck.Elapsed = 0f;
        }

        void RaiseRamp(int ramp)
        {
            if (ValidRamp(ramp))
                DockStateChanged?.Invoke(ramp, RampState(ramp));
        }

        /// <summary>Keeps focus on a truck until it leaves, then picks the most advanced truck at a ramp.</summary>
        void UpdateFocus()
        {
            if (_focus >= 0 && _trucks[_focus].Ramp >= 0 && _trucks[_focus].State != FacilityYardTruckState.Inactive)
                return;

            _focus = -1;
            var bestRank = 0;
            var bestProgress = -1f;
            for (var r = 0; r < MaxRamps; r++)
            {
                var index = _ramps[r].Truck;
                if (index < 0)
                    continue;

                var rank = FocusRank(_trucks[index].State);
                var progress = TruckStateProgress(index);
                if (rank > bestRank || (rank == bestRank && progress > bestProgress))
                {
                    _focus = index;
                    bestRank = rank;
                    bestProgress = progress;
                }
            }
        }

        static int FocusRank(FacilityYardTruckState state)
        {
            switch (state)
            {
                case FacilityYardTruckState.Docked:
                    return 3;
                case FacilityYardTruckState.ToDock:
                    return 2;
                case FacilityYardTruckState.Departing:
                    return 1;
                default:
                    return 0;
            }
        }

        float TimeLeft(Truck truck)
        {
            switch (truck.State)
            {
                case FacilityYardTruckState.ToQueue:
                case FacilityYardTruckState.MoveUp:
                case FacilityYardTruckState.ToDock:
                case FacilityYardTruckState.Departing:
                    return Mathf.Max(0f, DurationOf(truck) - truck.Elapsed);
                default:
                    return float.PositiveInfinity;
            }
        }

        float DurationOf(Truck truck)
        {
            switch (truck.State)
            {
                case FacilityYardTruckState.ToQueue:
                    return _timings.ArriveSeconds;
                case FacilityYardTruckState.MoveUp:
                    return _timings.MoveUpSeconds;
                case FacilityYardTruckState.ToDock:
                    return truck.FromSlot >= 0 ? _timings.QueueToDockSeconds : _timings.ArriveSeconds;
                case FacilityYardTruckState.Docked:
                    return _timings.LoadSeconds;
                case FacilityYardTruckState.Departing:
                    return _timings.DepartSeconds;
                default:
                    return 0f;
            }
        }

        static int ClampRamps(int count)
        {
            return count < 1 ? 1 : count > MaxRamps ? MaxRamps : count;
        }

        static bool ValidRamp(int ramp)
        {
            return ramp >= 0 && ramp < MaxRamps;
        }

        static bool ValidTruck(int truck)
        {
            return truck >= 0 && truck < MaxTrucks;
        }
    }
}
