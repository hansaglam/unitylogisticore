using System;
using System.Threading;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>Where one yard truck is in its visit. Inactive trucks are off site and hidden.</summary>
    public enum FacilityYardTruckState
    {
        Inactive = 0,

        /// <summary>Driving in from the main road to its waiting place.</summary>
        ToQueue = 1,

        /// <summary>Standing at its waiting place.</summary>
        Queued = 2,

        /// <summary>Driving to its ramp, from the main road or from a waiting place, and backing on: the docking manoeuvre.</summary>
        ToDock = 4,

        /// <summary>At the ramp while the ramp's forklift loads it, and, loaded, until its way out is clear.</summary>
        Docked = 5,

        /// <summary>Loaded and driving off site.</summary>
        Departing = 6
    }

    /// <summary>
    /// The facility's trucks, ramps and waiting places as a plain simulation on the v3.1 yard
    /// (<see cref="FacilityYardRoutes"/>): as many trucks dock at once as there are active ramps
    /// (<see cref="RampCount"/>, 1..<see cref="MaxRamps"/>; the facility read's capacity.loadingDocks), and up to one more
    /// truck per ramp waits at the waiting places, first come first served.
    /// <list type="bullet">
    /// <item>Trucks never touch: a move starts only when every zone it will cross is free of the other trucks — the rest
    /// of their moves and the places they stand at (<see cref="FacilityYardClaim"/>). Waiting places keep a fixed 4 m gap.</item>
    /// <item>Only one truck performs the docking manoeuvre at a time (<see cref="DockingCount"/> ≤ 1); the others wait at
    /// their waiting place or at the gate.</item>
    /// <item>A loaded truck leaves before anything else starts moving, so it is never stuck behind arrivals.</item>
    /// <item>A new truck enters at most every <see cref="FacilityLoopTimings.ArrivalGapSeconds"/>: straight to the lowest
    /// ready ramp when nobody waits and nobody docks, else to the free waiting place nearest the ramps. Waiting trucks keep
    /// their place; the one that came first docks first, at the ramp that has been free longest.</item>
    /// <item>A ramp stays free for <see cref="FacilityLoopTimings.FreeSeconds"/> after its truck has pulled out before it
    /// takes the next one. Each ramp has its own forklift; the truck is loaded when its last pallet is in.</item>
    /// <item>With more active ramps a truck takes more pallets (<see cref="FacilityLoopTimings.PalletsFor"/>), so several
    /// load at once and a big yard is busier.</item>
    /// <item>A contract never has two trucks on site at once (demo shipments excepted).</item>
    /// <item>The player's own trucks that wait for work (<see cref="HomeTrucks"/>) stand at the ramps, one each. A contract
    /// that turns up is loaded onto one of them; one that gets a job without it (accepted and sent off on the map) takes its
    /// last pallet and leaves, and one that is back from a job drives in and backs onto a free ramp.</item>
    /// <item>While the yard is quiet (<see cref="IsQuiet"/>: signed in, no contract waits to leave) a visitor
    /// (<see cref="IsVisitor"/>) drives in now and then, stands at a waiting place and leaves. It is scenery: no shipment, never
    /// at a ramp, not in the waiting line, not counted as served. The player's own trucks go first: a visitor sets off only
    /// while none of them is on site or waits outside, and where it stands it is in nobody's way. With a visitor there at
    /// most <see cref="MaxBesideVisitors"/> trucks are on site.</item>
    /// </list>
    /// Time only moves through <see cref="Step"/>, which lands every transition at its exact time, so stepping 1 s once or
    /// 0.1 s ten times ends in the same state. Presentation only: no economy value is decided here; the shipments come
    /// from an <see cref="IFacilityShipmentSource"/>.
    /// <para>
    /// HUD contract (shared shape): <see cref="DockState"/>, <see cref="LoadProgress"/> and <see cref="ActiveShipment"/>
    /// describe the focus truck (<see cref="FocusTruck"/>); per-ramp data (<see cref="RampState"/>,
    /// <see cref="RampLoadProgress"/>) drives each ramp's gauge.
    /// </para>
    /// Nothing here allocates after construction, as long as the shipment source does not.
    /// </summary>
    public sealed class FacilityTruckYard
    {
        public const int MaxRamps = FacilityYardRoutes.MaxRamps;
        public const int DefaultRamps = 2;

        /// <summary>One truck per ramp plus one per waiting place.</summary>
        public const int MaxTrucks = MaxRamps * 2;

        /// <summary>
        /// Trucks at most on site while a visitor stands there: the player's next one waits outside until one has left. A
        /// visitor stays until the player's trucks are gone, so without this a rush of contracts would draw more trucks at
        /// once than the scene's triangle budget has room for.
        /// </summary>
        public const int MaxBesideVisitors = 8;

        /// <summary>With this many active ramps or more two visitors may be on site at once.</summary>
        public const int BusyVisitorRamps = 4;

        /// <summary>Longer steps are cut to this, so a long pause does not run hundreds of trucks at once.</summary>
        public const float MaxStepSeconds = 60f;

        const int MaxTransitionsPerStep = 8192;

        /// <summary>Elapsed time this close to a claim chunk's end counts as past it, so float sums of steps agree.</summary>
        const float ChunkTolerance = 0.0001f;

        sealed class Truck
        {
            public FacilityYardTruckState State;
            public float Elapsed;
            public FacilityShipment Shipment;
            public FacilityYardMove Move;
            public int Chunk;
            public int Ramp = -1;
            public int Slot = -1;
            public int FromSlot = -1;
            public bool Loaded;
            public long LoadedOrder;

            /// <summary>Seconds a loaded truck still stands before it may pull out.</summary>
            public float Ready;

            /// <summary>Scenery: it carries no shipment and never docks.</summary>
            public bool Visitor;

            /// <summary>The player's own truck that waits for work: no shipment yet, its forklift not loading.</summary>
            public bool Home;

            /// <summary>A home truck that got work: it is loaded as soon as the ramp's forklift is back inside.</summary>
            public bool Called;

            /// <summary>It left for a job of the map's: one last pallet, no shipment to show.</summary>
            public bool Sent;

            /// <summary>Pallets that fill it, set as its loading starts (<see cref="FacilityLoopTimings.PalletsFor"/>).</summary>
            public int Pallets = 1;
        }

        sealed class Ramp
        {
            public int Truck = -1;
            public float FreeElapsed;
            public long FreedOrder;
            public FacilityForklift Forklift;

            /// <summary>Seconds the forklift still hurries.</summary>
            public float Hurry;
        }

        static readonly object RoutesLock = new object();
        static FacilityYardRoutes _sharedRoutes;

        readonly FacilityLoopTimings _timings;
        readonly FacilityYardRoutes _routes;
        readonly Truck[] _trucks = new Truck[MaxTrucks];
        readonly Ramp[] _ramps = new Ramp[MaxRamps];
        readonly int[] _queue = new int[MaxTrucks];
        readonly int[] _slotTruck = new int[MaxRamps];
        IFacilityShipmentSource _source;
        int _queueCount;
        int _rampCount;
        float _gateElapsed;
        int _trucksServed;
        int _focus = -1;
        long _loadedCounter;
        long _freedCounter;
        bool _blocked;
        float _visitorWait;
        int _visitorTurn;
        int _home;

        public FacilityTruckYard(FacilityLoopTimings timings, IFacilityShipmentSource source, int rampCount = DefaultRamps, FacilityYardRoutes routes = null)
        {
            _timings = timings ?? throw new ArgumentNullException(nameof(timings));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _routes = routes ?? DefaultRoutes(timings);
            for (var i = 0; i < MaxTrucks; i++)
                _trucks[i] = new Truck();
            for (var i = 0; i < MaxRamps; i++)
                _ramps[i] = new Ramp { Forklift = new FacilityForklift(timings), FreeElapsed = timings.FreeSeconds };
            for (var i = 0; i < MaxRamps; i++)
                _slotTruck[i] = -1;
            _rampCount = ClampRamps(rampCount);
            _gateElapsed = timings.ArrivalGapSeconds;
        }

        /// <summary>
        /// Works the shared routes out behind the map, on a thread of its own, so the first opening of the Facility does not
        /// stop for it (25 December: it held one frame for 2.2 s in a Windows development build). They are plain arithmetic
        /// and touch nothing of Unity's scene. A Facility opened sooner waits only for what is left.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void PrepareRoutes()
        {
            var work = new Thread(() => DefaultRoutes(FacilityLoopTimings.Default))
            {
                IsBackground = true,
                Name = "Facility routes",
                Priority = System.Threading.ThreadPriority.BelowNormal
            };
            work.Start();
        }

        /// <summary>The routes on the default plot layout for these speeds, built once and shared (they never change).</summary>
        internal static FacilityYardRoutes DefaultRoutes(FacilityLoopTimings timings)
        {
            lock (RoutesLock)
            {
                var shared = _sharedRoutes;
                if (shared != null && shared.ForwardSpeed == timings.ForwardSpeed && shared.ReverseSpeed == timings.ReverseSpeed
                    && shared.Layout.Origin == FacilityPlotLayout.DefaultOrigin && shared.Layout.CellSize == FacilityPlotLayout.DefaultCellSize)
                    return shared;
                shared = new FacilityYardRoutes(FacilityPlotLayout.Default, timings.ForwardSpeed, timings.ReverseSpeed);
                _sharedRoutes = shared;
                return shared;
            }
        }

        /// <summary>Raised after a ramp's state changes: ramp index and new state.</summary>
        public event Action<int, FacilityDockState> DockStateChanged;

        /// <summary>Raised when the last pallet is in.</summary>
        public event Action<FacilityShipment> LoadCompleted;

        /// <summary>Raised when a truck has left the site.</summary>
        public event Action<FacilityShipment> TruckDeparted;

        /// <summary>Raised when a truck joins or leaves the waiting line.</summary>
        public event Action QueueChanged;

        public FacilityLoopTimings Timings => _timings;

        public FacilityYardRoutes Routes => _routes;

        public IFacilityShipmentSource ShipmentSource => _source;

        /// <summary>Active ramps (= waiting places).</summary>
        public int RampCount => _rampCount;

        /// <summary>Waiting places: always one per active ramp.</summary>
        public int QueueSlotCount => _rampCount;

        /// <summary>Trucks in the waiting line, including those still driving to their waiting place.</summary>
        public int QueueCount => _queueCount;

        /// <summary>Trucks that have left since the yard started.</summary>
        public int TrucksServed => _trucksServed;

        /// <summary>Seconds the gate has waited since the last truck entered (capped at the arrival gap).</summary>
        public float GateElapsed => _gateElapsed;

        /// <summary>Trucks performing the docking manoeuvre now: never more than one.</summary>
        public int DockingCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < MaxTrucks; i++)
                {
                    if (_trucks[i].State == FacilityYardTruckState.ToDock)
                        count++;
                }

                return count;
            }
        }

        // ----- Visitors (scenery) -----

        /// <summary>
        /// True while the player's yard has nothing to do: someone is signed in, their contract list is known, none of it waits
        /// to leave and no truck of theirs is on site. Only then does scenery move. Does not allocate.
        /// </summary>
        public bool IsQuiet
        {
            get
            {
                for (var i = 0; i < MaxTrucks; i++)
                {
                    if (_trucks[i].State != FacilityYardTruckState.Inactive && !_trucks[i].Visitor && !Waits(_trucks[i]) && !StandsBy(_trucks[i]))
                        return false;
                }

                return _source is FacilityContractShipmentSource contracts && contracts.NothingWaiting;
            }
        }

        /// <summary>
        /// Seconds until the player's contracts are read again, kept by the caller (infinite when it does not know). A visitor
        /// sets off only when its whole drive is over before that, so a contract that turns up never finds one on the lanes.
        /// </summary>
        public float NextReadIn { get; set; } = float.PositiveInfinity;

        /// <summary>Whether a truck on site is scenery: it has no shipment, so there is nothing to show about it.</summary>
        public bool IsVisitor(int truck)
        {
            return ValidTruck(truck) && _trucks[truck].Visitor;
        }

        /// <summary>Visitors on site now.</summary>
        public int VisitorCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < MaxTrucks; i++)
                {
                    if (_trucks[i].Visitor)
                        count++;
                }

                return count;
            }
        }

        /// <summary>Visitors at most on site at once with <paramref name="ramps"/> active ramps.</summary>
        public static int MaxVisitors(int ramps) => ramps >= BusyVisitorRamps ? 2 : 1;

        // ----- The player's own waiting trucks -----

        /// <summary>
        /// How many of the player's trucks wait for work and so stand here: at the ramps, and those beyond the ramps at the
        /// waiting places, from where the first moves up when a ramp is free. The caller keeps it from the fleet read; the yard
        /// never makes one up. Applied on the next <see cref="Step"/>: one too many leaves with its last pallet, a missing one
        /// drives in.
        /// </summary>
        public int HomeTrucks
        {
            get => _home;
            set => _home = value < 0 ? 0 : value > MaxTrucks ? MaxTrucks : value;
        }

        /// <summary>Whether a ramp's forklift is out on its dock, so a truck cannot be loaded there yet (the forklifts' errands).</summary>
        internal Func<int, bool> ForkliftAway { get; set; }

        /// <summary>The player's truck stands at ramp <paramref name="ramp"/> and waits for work.</summary>
        public bool IsWaitingAt(int ramp)
        {
            return ValidRamp(ramp) && _ramps[ramp].Truck >= 0 && Waits(_trucks[_ramps[ramp].Truck]);
        }

        /// <summary>The player's truck stands at ramp <paramref name="ramp"/> and is not being loaded: it waits for work, or for the forklift.</summary>
        public bool IsHomeAt(int ramp)
        {
            if (!ValidRamp(ramp) || _ramps[ramp].Truck < 0)
                return false;
            var truck = _trucks[_ramps[ramp].Truck];
            return truck.State == FacilityYardTruckState.Docked && truck.Home;
        }

        static bool Waits(Truck truck)
        {
            return truck.Home && !truck.Called && truck.State == FacilityYardTruckState.Docked;
        }

        /// <summary>The player's truck stands at a waiting place because every ramp is taken.</summary>
        static bool StandsBy(Truck truck)
        {
            return truck.Home && truck.State == FacilityYardTruckState.Queued;
        }

        /// <summary>A truck with a shipment is in the waiting line: none of the player's idle trucks gets in its way.</summary>
        bool WorkQueued()
        {
            for (var q = 0; q < _queueCount; q++)
            {
                if (!_trucks[_queue[q]].Home)
                    return true;
            }

            return false;
        }

        /// <summary>Home trucks without work, those still driving in included.</summary>
        int HomeCount()
        {
            var count = 0;
            for (var i = 0; i < MaxTrucks; i++)
            {
                if (_trucks[i].Home && !_trucks[i].Called && _trucks[i].State != FacilityYardTruckState.Inactive)
                    count++;
            }

            return count;
        }

        /// <summary>
        /// Puts the player's waiting trucks at the free ramps at once, the rest at the waiting places nearest them, so the yard
        /// opens with them in place. Returns how many it placed.
        /// </summary>
        public int BeginHome()
        {
            var placed = 0;
            for (var r = 0; r < _rampCount && HomeCount() < _home; r++)
            {
                if (_ramps[r].Truck >= 0 || !IsClear(_routes.ParkedClaim(FacilityYardRoutes.BayPlace(r)), -1))
                    continue;
                var index = FreeTruck();
                if (index < 0)
                    break;
                var truck = _trucks[index];
                truck.Home = true;
                truck.Shipment = null;
                truck.Ramp = r;
                truck.FromSlot = -1;
                truck.Move = null;
                _ramps[r].Truck = index;
                Enter(index, FacilityYardTruckState.Docked);
                RaiseRamp(r);
                placed++;
            }

            while (HomeCount() < _home && AllRampsTaken() && !WorkQueued())
            {
                var slot = FreeSlot();
                var index = slot >= 0 && IsClear(_routes.ParkedClaim(FacilityYardRoutes.WaitingPlace(slot)), -1) ? FreeTruck() : -1;
                if (index < 0)
                    break;
                StandBy(index, slot);
                Enter(index, FacilityYardTruckState.Queued);
                placed++;
            }

            return placed;
        }

        /// <summary>Takes a free truck as one of the player's for waiting place <paramref name="slot"/>, last in the line.</summary>
        void StandBy(int index, int slot)
        {
            var truck = _trucks[index];
            truck.Home = true;
            truck.Shipment = null;
            truck.Slot = slot;
            truck.FromSlot = -1;
            truck.Move = null;
            _slotTruck[slot] = index;
            _queue[_queueCount++] = index;
        }

        /// <summary>
        /// A contract that waits goes onto a truck that stands there; a truck that got its job on the map leaves with its last
        /// pallet. Loading starts once the ramp's forklift is back inside.
        /// </summary>
        void CallHomeTrucks()
        {
            var spare = -1;
            for (var r = 0; r < MaxRamps; r++)
            {
                if (!IsWaitingAt(r))
                    continue;
                if (_source is FacilityContractShipmentSource contracts && contracts.TryNextBackendShipment(out var shipment)
                    && shipment != null && !IsOnSite(shipment))
                {
                    _trucks[_ramps[r].Truck].Shipment = shipment;
                    _trucks[_ramps[r].Truck].Called = true;
                }
                else
                {
                    spare = spare < 0 ? r : spare;
                }
            }

            if (spare >= 0 && HomeCount() > _home)
            {
                var leaving = _trucks[_ramps[spare].Truck];
                leaving.Called = true;
                leaving.Sent = true;
            }

            for (var r = 0; r < MaxRamps; r++)
            {
                if (_ramps[r].Truck < 0)
                    continue;
                var truck = _trucks[_ramps[r].Truck];
                if (!truck.Home || !truck.Called || truck.State != FacilityYardTruckState.Docked
                    || _ramps[r].Forklift.State != FacilityForkliftState.Idle || (ForkliftAway != null && ForkliftAway(r)))
                    continue;
                truck.Home = false;
                truck.Called = false;
                truck.Pallets = truck.Sent ? 1 : _timings.PalletsFor(_rampCount);
                _ramps[r].Forklift.BeginLoading(truck.Pallets);
                UpdateFocus();
                RaiseRamp(r);
            }
        }

        /// <summary>
        /// One of the player's trucks is back from its job: it drives in and backs onto the ramp that has been free longest, or
        /// stands at the waiting place nearest the ramps when all are taken. Returns whether the waiting line changed.
        /// </summary>
        bool DispatchHome()
        {
            if (_gateElapsed < _timings.ArrivalGapSeconds || DockingCount > 0 || HomeCount() >= _home || WorkQueued()
                || !(_source is FacilityContractShipmentSource contracts) || !contracts.NothingWaiting)
                return false;
            // With a free ramp the one that already waits here moves up first.
            var ramp = _queueCount == 0 ? AvailableRamp() : -1;
            var slot = ramp < 0 && AllRampsTaken() ? FreeSlot() : -1;
            if (ramp < 0 && slot < 0)
                return false;
            var move = ramp >= 0 ? _routes.GateToBay(ramp) : _routes.GateToWaiting(slot);
            if (!IsClear(move, -1))
            {
                _blocked = true;
                return false;
            }

            var index = FreeTruck();
            if (index < 0)
                return false;
            _gateElapsed = 0f;
            if (slot >= 0)
            {
                StandBy(index, slot);
                Start(index, FacilityYardTruckState.ToQueue, move);
                return true;
            }

            _trucks[index].Home = true;
            _trucks[index].Shipment = null;
            _trucks[index].FromSlot = -1;
            AssignRamp(index, ramp, move);
            return false;
        }

        /// <summary>Takes the player's waiting trucks off the site at once (signed out). Returns how many.</summary>
        public int RemoveHomeTrucks()
        {
            _home = 0;
            var removed = 0;
            for (var i = 0; i < MaxTrucks; i++)
            {
                var truck = _trucks[i];
                if (truck.State == FacilityYardTruckState.Inactive || !(truck.Home || truck.Sent))
                    continue;
                LeaveLine(i);
                if (truck.State == FacilityYardTruckState.Docked)
                    _ramps[truck.Ramp].Forklift.Reset();
                Clear(i);
                removed++;
            }

            return removed;
        }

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

        /// <summary>The truck at, heading to or pulling out of a ramp, or -1.</summary>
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
        /// 0..1 of the truck at a ramp, rising as each pallet is set down: 0 while free or arriving, 1 once loaded and
        /// while pulling out; it never falls during one truck's visit.
        /// </summary>
        public float RampLoadProgress(int ramp)
        {
            switch (RampState(ramp))
            {
                case FacilityDockState.Docked:
                    var truck = _trucks[_ramps[ramp].Truck];
                    if (truck.Loaded)
                        return 1f;
                    if (truck.Home)
                        return 0f;
                    var forklift = _ramps[ramp].Forklift;
                    var loaded = forklift.PalletsDelivered + forklift.DropFraction;
                    // Sent off from the map: all but the last pallet were in already.
                    var whole = truck.Sent ? Mathf.Max(1, _timings.PalletsFor(_rampCount)) : truck.Pallets;
                    return Mathf.Clamp01((whole - truck.Pallets + loaded) / whole);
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

        /// <summary>The waiting place (0-based) a truck stands at or drives to, or -1 outside the waiting line.</summary>
        public int TruckSlot(int truck)
        {
            return ValidTruck(truck) ? _trucks[truck].Slot : -1;
        }

        /// <summary>For <see cref="FacilityYardTruckState.ToDock"/>: the waiting place it left, or -1 from the gate.</summary>
        public int TruckFromSlot(int truck)
        {
            return ValidTruck(truck) ? _trucks[truck].FromSlot : -1;
        }

        /// <summary>The move a driving truck follows; null while it stands or is off site.</summary>
        public FacilityYardMove TruckMove(int truck)
        {
            return ValidTruck(truck) && IsMoving(_trucks[truck].State) ? _trucks[truck].Move : null;
        }

        /// <summary>Seconds into the truck's current state.</summary>
        public float TruckElapsed(int truck)
        {
            return ValidTruck(truck) ? _trucks[truck].Elapsed : 0f;
        }

        /// <summary>True once a docked truck's last pallet is in (it leaves when its way out is clear).</summary>
        public bool IsTruckLoaded(int truck)
        {
            return ValidTruck(truck) && _trucks[truck].Loaded;
        }

        /// <summary>
        /// Whether a loaded truck at its ramp has no more use for the door: the yard gives it time to get ready
        /// (<see cref="FacilityLoopTimings.ReadySeconds"/>), so the door comes down before it pulls out, and stays down when its
        /// way is not clear yet.
        /// </summary>
        public bool IsShutIn(int truck)
        {
            return _timings.ReadySeconds > 0f && ValidTruck(truck) && _trucks[truck].State == FacilityYardTruckState.Docked && _trucks[truck].Loaded;
        }

        /// <summary>Whether a truck drives with its headlights on: while it moves, and just before a loaded one pulls out. Parked and waiting trucks are dark.</summary>
        public bool TruckLightsOn(int truck)
        {
            if (!ValidTruck(truck))
                return false;
            var t = _trucks[truck];
            return IsMoving(t.State) || (t.State == FacilityYardTruckState.Docked && t.Loaded && t.Ready <= FacilityLoopTimings.LightsBeforeLeaving);
        }

        /// <summary>Length of a truck's current state; Docked reports the planned load time, the forklift decides when it ends.</summary>
        public float TruckStateDuration(int truck)
        {
            if (!ValidTruck(truck))
                return 0f;
            var t = _trucks[truck];
            if (IsMoving(t.State))
                return t.Move.Duration;
            return t.State == FacilityYardTruckState.Docked ? _timings.LoadSecondsFor(t.Pallets) : 0f;
        }

        /// <summary>0..1 through a truck's current state; Docked reports its ramp's load progress.</summary>
        public float TruckStateProgress(int truck)
        {
            if (!ValidTruck(truck))
                return 0f;

            var t = _trucks[truck];
            if (IsMoving(t.State))
                return Mathf.Clamp01(t.Elapsed / t.Move.Duration);
            return t.State == FacilityYardTruckState.Docked ? RampLoadProgress(t.Ramp) : 0f;
        }

        /// <summary>Where a truck is now: on its move, or standing at its place (cab south).</summary>
        public void TruckPose(int truck, out Vector3 position, out Vector3 heading)
        {
            TruckPose(truck, out position, out heading, out _);
        }

        /// <summary>
        /// Where a truck is now, with the cab's own heading: on a move the cab turns about the kingpin
        /// (<see cref="FacilityYardPath"/>); standing, it is in line with the trailer.
        /// </summary>
        public void TruckPose(int truck, out Vector3 position, out Vector3 heading, out Vector3 cabHeading)
        {
            heading = FacilityTruckRoute.DockedHeading;
            cabHeading = heading;
            if (!ValidTruck(truck))
            {
                position = _routes.Docked(0);
                return;
            }

            var t = _trucks[truck];
            switch (t.State)
            {
                case FacilityYardTruckState.ToQueue:
                case FacilityYardTruckState.ToDock:
                case FacilityYardTruckState.Departing:
                    _routes.Pose(t.Move, t.Elapsed, out position, out heading, out cabHeading);
                    return;
                case FacilityYardTruckState.Queued:
                    position = _routes.Waiting(t.Slot);
                    return;
                default:
                    position = _routes.Docked(Mathf.Max(0, t.Ramp));
                    return;
            }
        }

        /// <summary>A truck's footprint in yard space now as one box with the cab in line (for tests and debugging).</summary>
        public FacilityYardBox TruckBox(int truck)
        {
            TruckPose(truck, out var position, out var heading);
            return FacilityYardBox.Truck(_routes.ToYard(position), new Vector2(heading.x, -heading.z));
        }

        /// <summary>A truck's articulated footprint in yard space now: the trailer's box and the cab's (for tests and debugging).</summary>
        public void TruckBoxes(int truck, out FacilityYardBox trailer, out FacilityYardBox cab)
        {
            TruckPose(truck, out var position, out var heading, out var cabHeading);
            var root = _routes.ToYard(position);
            var yardHeading = new Vector2(heading.x, -heading.z);
            trailer = FacilityYardBox.Trailer(root, yardHeading);
            cab = FacilityYardBox.Cab(root, yardHeading, new Vector2(cabHeading.x, -cabHeading.z));
        }

        /// <summary>The truck at waiting-line position <paramref name="position"/> (0 = first to dock), or -1.</summary>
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
        /// trucks at waiting places that are switched off stay until they dock, but no new truck goes there.
        /// New trucks are sent on the next <see cref="Step"/>, not here: the caller may still be wiring the yard (its
        /// shipment source), and a truck sent now would take whatever source is set at that moment.
        /// </summary>
        public void SetRampCount(int count)
        {
            var clamped = ClampRamps(count);
            if (clamped == _rampCount)
                return;
            _rampCount = clamped;
        }

        /// <summary>
        /// Puts a truck at the free ramp <paramref name="ramp"/> (0-based) at once, with <paramref name="palletsLoaded"/> of
        /// its pallets in and the forklift at the next one, so the yard opens mid-work instead of empty; the next truck may
        /// enter right away. Its shipment comes from the shipment source like any other truck's. False when the ramp is
        /// taken or not active, when a truck on its way would cross it, or when there is no shipment.
        /// </summary>
        public bool BeginDocked(int ramp, int palletsLoaded)
        {
            if (!ValidRamp(ramp) || ramp >= _rampCount || _ramps[ramp].Truck >= 0
                || !IsClear(_routes.ParkedClaim(FacilityYardRoutes.BayPlace(ramp)), -1))
                return false;
            var free = FreeTruck();
            if (free < 0 || !TakeShipment(free))
                return false;

            _gateElapsed = _timings.ArrivalGapSeconds;
            _ramps[ramp].Truck = free;
            var truck = _trucks[free];
            truck.Ramp = ramp;
            truck.FromSlot = -1;
            truck.Move = null;
            Enter(free, FacilityYardTruckState.Docked);
            BeginLoading(truck);
            var forklift = _ramps[ramp].Forklift;
            var target = Mathf.Clamp(palletsLoaded, 0, truck.Pallets - 1);
            // Four states a pallet: pick, carry, drop, return. The last pass ends with the next pallet being picked.
            for (var guard = 0; guard < truck.Pallets * 4
                && (forklift.PalletsDelivered < target || forklift.State == FacilityForkliftState.Returning); guard++)
                forklift.CompleteState();
            UpdateFocus();
            RaiseRamp(ramp);
            return true;
        }

        /// <summary>
        /// Puts a visitor at its waiting place at once, <paramref name="stood"/> seconds into its stay, so a quiet yard does not
        /// open empty. False unless the yard is quiet (<see cref="IsQuiet"/>) and has no visitor yet.
        /// </summary>
        public bool BeginVisitor(float stood)
        {
            if (VisitorCount > 0 || !IsQuiet)
                return false;
            var index = AddVisitor(VisitorSlot());
            if (index < 0)
                return false;
            Enter(index, FacilityYardTruckState.Queued);
            _trucks[index].Elapsed = Mathf.Clamp(stood, 0f, FacilityLoopTimings.VisitorStaySeconds);
            return true;
        }

        /// <summary>A truck stands at ramp <paramref name="ramp"/> (0-based) with pallets still to come.</summary>
        public bool CanHurry(int ramp)
        {
            if (!ValidRamp(ramp) || _ramps[ramp].Truck < 0)
                return false;
            var truck = _trucks[_ramps[ramp].Truck];
            return truck.State == FacilityYardTruckState.Docked && !truck.Loaded && !truck.Home;
        }

        /// <summary>
        /// The player's tap: the ramp's forklift works <see cref="FacilityLoopTimings.HurryRate"/> times as fast for the next
        /// <see cref="FacilityLoopTimings.HurrySeconds"/>; another tap starts that time again. False when nothing is loading there.
        /// </summary>
        public bool Hurry(int ramp)
        {
            if (!CanHurry(ramp))
                return false;
            _ramps[ramp].Hurry = FacilityLoopTimings.HurrySeconds;
            _ramps[ramp].Forklift.Rate = FacilityLoopTimings.HurryRate;
            return true;
        }

        /// <summary>The docked truck's forklift starts; how much it loads depends on the ramps active now.</summary>
        void BeginLoading(Truck truck)
        {
            truck.Pallets = _timings.PalletsFor(_rampCount);
            _ramps[truck.Ramp].Forklift.BeginLoading(truck.Pallets);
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
                    var truck = _trucks[i];
                    if (!IsMoving(truck.State))
                        continue;
                    var left = truck.Move.Duration - truck.Elapsed;
                    if (left < step)
                        step = left;
                    // Claims shrink at chunk boundaries: stop there when someone waits for them or a ramp waits to free.
                    if ((_blocked || (truck.State == FacilityYardTruckState.Departing && truck.Ramp >= 0)) && truck.Chunk < FacilityYardClaim.Chunks - 1)
                    {
                        var boundary = ChunkEnd(truck) - truck.Elapsed;
                        if (boundary < step)
                            step = boundary;
                    }
                }

                for (var i = 0; i < MaxTrucks; i++)
                {
                    if (_trucks[i].Ready > 0f && _trucks[i].Ready < step)
                        step = _trucks[i].Ready;
                    if (!_trucks[i].Visitor || _trucks[i].State != FacilityYardTruckState.Queued)
                        continue;
                    var stay = FacilityLoopTimings.VisitorStaySeconds - _trucks[i].Elapsed;
                    if (stay > 0f && stay < step)
                        step = stay;
                }

                if (_visitorWait > 0f && _visitorWait < step)
                    step = _visitorWait;

                for (var r = 0; r < MaxRamps; r++)
                {
                    var ramp = _ramps[r];
                    var forkliftLeft = ramp.Forklift.TimeToNextTransition;
                    if (forkliftLeft < step)
                        step = forkliftLeft;
                    if (ramp.Hurry > 0f && ramp.Hurry < step)
                        step = ramp.Hurry;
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

        /// <summary>When the truck's current claim chunk ends: its claim shrinks then.</summary>
        static float ChunkEnd(Truck truck)
        {
            return (truck.Chunk + 1) * truck.Move.Duration / FacilityYardClaim.Chunks;
        }

        void Advance(float step)
        {
            for (var i = 0; i < MaxTrucks; i++)
            {
                var truck = _trucks[i];
                if (truck.State != FacilityYardTruckState.Inactive)
                    truck.Elapsed += step;
                if (truck.Ready > 0f)
                    truck.Ready = Mathf.Max(0f, truck.Ready - step);
            }

            for (var r = 0; r < MaxRamps; r++)
            {
                var ramp = _ramps[r];
                ramp.Forklift.Advance(step);
                if (ramp.Hurry > 0f)
                {
                    ramp.Hurry = Mathf.Max(0f, ramp.Hurry - step);
                    if (ramp.Hurry <= 0f)
                        ramp.Forklift.Rate = 1f;
                }

                if (ramp.Truck < 0 && ramp.FreeElapsed < _timings.FreeSeconds)
                    ramp.FreeElapsed = Mathf.Min(_timings.FreeSeconds, ramp.FreeElapsed + step);
            }

            if (_gateElapsed < _timings.ArrivalGapSeconds)
                _gateElapsed = Mathf.Min(_timings.ArrivalGapSeconds, _gateElapsed + step);
            if (_visitorWait > 0f)
                _visitorWait = Mathf.Max(0f, _visitorWait - step);
            NextReadIn -= step;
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
                    if (truck.State == FacilityYardTruckState.Docked && !truck.Loaded
                        && ramp.Forklift.PalletsDelivered >= truck.Pallets)
                    {
                        truck.Loaded = true;
                        truck.LoadedOrder = ++_loadedCounter;
                        truck.Ready = _timings.ReadySeconds;
                        RaiseRamp(r);
                        if (truck.Shipment != null)
                            LoadCompleted?.Invoke(truck.Shipment);
                    }
                }
            }

            for (var i = 0; i < MaxTrucks; i++)
            {
                var truck = _trucks[i];
                if (!IsMoving(truck.State))
                    continue;

                while (truck.Chunk < FacilityYardClaim.Chunks - 1 && truck.Elapsed >= ChunkEnd(truck) - ChunkTolerance)
                    truck.Chunk++;

                // A departing truck gives its ramp back once its way out no longer crosses the bay.
                if (truck.State == FacilityYardTruckState.Departing && truck.Ramp >= 0
                    && !truck.Move.Claim.RemainingIntersectsFrom(truck.Chunk, _routes.ParkedClaim(FacilityYardRoutes.BayPlace(truck.Ramp))))
                    ReleaseRamp(i);

                if (truck.Elapsed < truck.Move.Duration)
                    continue;

                switch (truck.State)
                {
                    case FacilityYardTruckState.ToQueue:
                        Enter(i, FacilityYardTruckState.Queued);
                        if (!truck.Visitor)
                            QueueChanged?.Invoke();
                        break;
                    case FacilityYardTruckState.ToDock:
                        Enter(i, FacilityYardTruckState.Docked);
                        if (!truck.Home)
                            BeginLoading(truck);
                        RaiseRamp(truck.Ramp);
                        break;
                    case FacilityYardTruckState.Departing:
                        Depart(i);
                        break;
                }
            }
        }

        void ReleaseRamp(int index)
        {
            var truck = _trucks[index];
            var rampIndex = truck.Ramp;
            truck.Ramp = -1;
            if (ValidRamp(rampIndex) && _ramps[rampIndex].Truck == index)
            {
                _ramps[rampIndex].Truck = -1;
                _ramps[rampIndex].FreeElapsed = 0f;
                _ramps[rampIndex].FreedOrder = ++_freedCounter;
            }

            UpdateFocus();
            RaiseRamp(rampIndex);
        }

        void Depart(int index)
        {
            var shipment = _trucks[index].Shipment;
            var visitor = _trucks[index].Visitor;
            Clear(index);
            _visitorWait = FacilityLoopTimings.VisitorGapSeconds;
            // A visitor, or the player's truck on its way to a job of the map's: no contract of this yard was served.
            if (visitor || shipment == null)
                return;
            _trucksServed++;
            TruckDeparted?.Invoke(shipment);
        }

        /// <summary>Takes a truck off the site and gives its ramp back.</summary>
        void Clear(int index)
        {
            if (_trucks[index].Ramp >= 0)
                ReleaseRamp(index);

            var truck = _trucks[index];
            truck.State = FacilityYardTruckState.Inactive;
            truck.Elapsed = 0f;
            truck.Shipment = null;
            truck.Move = null;
            truck.Slot = -1;
            truck.FromSlot = -1;
            truck.Loaded = false;
            truck.Ready = 0f;
            truck.Visitor = false;
            truck.Home = false;
            truck.Called = false;
            truck.Sent = false;
            UpdateFocus();
        }

        /// <summary>
        /// Starts every move that may start now, in priority order: loaded trucks leave, then one truck docks (the first in
        /// the waiting line, or one from the gate when nobody waits), then a new truck drives to a waiting place, then, in a
        /// quiet yard, a visitor.
        /// </summary>
        void Dispatch()
        {
            _blocked = false;
            CallHomeTrucks();
            var departurePending = DispatchDepartures();
            if (departurePending)
                return;

            var queueChanged = DispatchHome();
            queueChanged |= DispatchDocking();
            queueChanged |= DispatchToQueue();
            if (queueChanged)
                QueueChanged?.Invoke();
            DispatchVisitors();
        }

        /// <summary>
        /// A visitor whose stay is over leaves, else a new one drives in when the gap has passed. Both only while the yard is
        /// quiet and stays so for the drive (<see cref="NextReadIn"/>), so a visitor is never in front of the player's own
        /// truck; one that stands when their contract turns up stays where it is until their trucks are gone.
        /// </summary>
        void DispatchVisitors()
        {
            var leaving = -1;
            var count = 0;
            for (var i = 0; i < MaxTrucks; i++)
            {
                var truck = _trucks[i];
                if (!truck.Visitor)
                    continue;
                count++;
                if (truck.State == FacilityYardTruckState.Queued && truck.Elapsed >= FacilityLoopTimings.VisitorStaySeconds
                    && (leaving < 0 || truck.Elapsed > _trucks[leaving].Elapsed))
                    leaving = i;
            }

            if (leaving < 0 && (_visitorWait > 0f || count >= MaxVisitors(_rampCount)))
                return;
            if (!IsQuiet)
                return;

            if (leaving >= 0)
            {
                var truck = _trucks[leaving];
                var exit = _routes.WaitingDeparture(truck.Slot);
                if (exit.Duration > NextReadIn)
                    return;
                if (!IsClear(exit, leaving))
                {
                    _blocked = true;
                    return;
                }

                _slotTruck[truck.Slot] = -1;
                truck.Slot = -1;
                Start(leaving, FacilityYardTruckState.Departing, exit);
                return;
            }

            var slot = VisitorSlot();
            if (slot < 0)
                return;
            var move = _routes.GateToWaiting(slot);
            if (move.Duration > NextReadIn)
                return;
            if (!IsClear(move, -1))
            {
                _blocked = true;
                return;
            }

            var index = AddVisitor(slot);
            if (index >= 0)
                Start(index, FacilityYardTruckState.ToQueue, move);
        }

        /// <summary>Takes a free truck as a visitor for waiting place <paramref name="slot"/>; its index, or -1.</summary>
        int AddVisitor(int slot)
        {
            var index = slot >= 0 ? FreeTruck() : -1;
            if (index < 0)
                return -1;
            var truck = _trucks[index];
            truck.Visitor = true;
            truck.Shipment = null;
            truck.Slot = slot;
            truck.FromSlot = -1;
            _slotTruck[slot] = index;
            _visitorTurn++;
            _visitorWait = FacilityLoopTimings.VisitorGapSeconds;
            return index;
        }

        /// <summary>
        /// The next visitor's waiting place, or -1: they take turns, starting away from the ramps, where the player's own
        /// trucks wait last.
        /// </summary>
        int VisitorSlot()
        {
            var places = Mathf.Min(_rampCount, FacilityYardRoutes.VisitorPlaces);
            for (var i = 0; i < places; i++)
            {
                var slot = places - 1 - (_visitorTurn + i) % places;
                if (_slotTruck[slot] < 0)
                    return slot;
            }

            return -1;
        }

        /// <summary>
        /// Loaded trucks leave in the order they finished; returns true while one still waits for its way out or gets ready
        /// (nothing else sets off into its way in those seconds).
        /// </summary>
        bool DispatchDepartures()
        {
            var pending = false;
            while (true)
            {
                var next = -1;
                for (var i = 0; i < MaxTrucks; i++)
                {
                    var t = _trucks[i];
                    pending |= t.Ready > 0f;
                    if (t.State == FacilityYardTruckState.Docked && t.Loaded && !(t.Ready > 0f) && (next < 0 || t.LoadedOrder < _trucks[next].LoadedOrder))
                        next = i;
                }

                if (next < 0)
                    return pending;

                var move = _routes.Departure(_trucks[next].Ramp);
                if (!IsClear(move, next))
                {
                    _blocked = true;
                    return true;
                }

                Start(next, FacilityYardTruckState.Departing, move);
                RaiseRamp(_trucks[next].Ramp);
                pending = false;
            }
        }

        bool DispatchDocking()
        {
            if (DockingCount > 0)
                return false;
            var ramp = AvailableRamp();
            if (ramp < 0)
                return false;

            if (_queueCount > 0)
            {
                var head = _queue[0];
                var truck = _trucks[head];
                if (truck.State != FacilityYardTruckState.Queued)
                    return false;
                var move = _routes.WaitingToBay(truck.Slot, ramp);
                if (!IsClear(move, head))
                {
                    _blocked = true;
                    return false;
                }

                RemoveFromQueue(0);
                _slotTruck[truck.Slot] = -1;
                truck.FromSlot = truck.Slot;
                truck.Slot = -1;
                AssignRamp(head, ramp, move);
                return true;
            }

            // The player's own trucks that stand here are loaded first; no other drives in for the same contract.
            if (_gateElapsed < _timings.ArrivalGapSeconds || HomeCount() > 0)
                return false;
            var gateMove = _routes.GateToBay(ramp);
            if (!IsClear(gateMove, -1))
            {
                _blocked = true;
                return false;
            }

            var free = FreeTruck();
            if (free < 0 || !TakeShipment(free))
                return false;
            _trucks[free].FromSlot = -1;
            AssignRamp(free, ramp, gateMove);
            return false;
        }

        /// <summary>
        /// A new truck drives to the free waiting place nearest the ramps when it cannot go straight to a ramp: every ramp
        /// is taken, another truck is docking now, or trucks already wait (they go first).
        /// </summary>
        bool DispatchToQueue()
        {
            if (_gateElapsed < _timings.ArrivalGapSeconds || (!AllRampsTaken() && DockingCount == 0 && _queueCount == 0))
                return false;
            // A ramp is ready and nobody docks: the waiting line moves first, a new truck would only cross its way.
            if ((_queueCount > 0 && DockingCount == 0 && AvailableRamp() >= 0) || HomeCount() > 0)
                return false;
            var slot = FreeSlot();
            if (slot < 0)
                return false;
            var move = _routes.GateToWaiting(slot);
            if (!IsClear(move, -1))
            {
                _blocked = true;
                return false;
            }

            var free = FreeTruck();
            if (free < 0 || !TakeShipment(free))
                return false;
            var truck = _trucks[free];
            truck.Slot = slot;
            truck.FromSlot = -1;
            _slotTruck[slot] = free;
            _queue[_queueCount++] = free;
            Start(free, FacilityYardTruckState.ToQueue, move);
            return true;
        }

        /// <summary>
        /// Gives the trucks on site that still carry a demo shipment and have not finished loading the player's waiting
        /// contracts instead: the focus truck first (the HUD's card), then the trucks at the ramps, then the waiting line.
        /// So after sign-in the facility switches to the player's contracts without waiting for the demo trucks to leave.
        /// Works only with a <see cref="FacilityContractShipmentSource"/>; a contract already on site is not handed out
        /// twice, and departing or loaded trucks keep their load. Presentation only. Returns the trucks changed.
        /// </summary>
        public int AdoptBackendShipments()
        {
            if (!(_source is FacilityContractShipmentSource contracts))
                return 0;

            var changed = 0;
            if (_focus >= 0 && TryAdopt(contracts, _focus))
                changed++;
            for (var r = 0; r < MaxRamps; r++)
            {
                var index = _ramps[r].Truck;
                if (index >= 0 && TryAdopt(contracts, index))
                    changed++;
            }

            for (var q = 0; q < _queueCount; q++)
            {
                if (TryAdopt(contracts, _queue[q]))
                    changed++;
            }

            return changed;
        }

        /// <summary>
        /// Takes the trucks that carry a demo shipment off the site at once, wherever they are: a signed-in player's yard
        /// shows only their own contracts. They do not count as served. Returns the trucks taken away.
        /// </summary>
        public int RemoveDemoTrucks()
        {
            return Remove(visitors: false);
        }

        /// <summary>Takes the visitors off the site at once: signed out, the demo has the yard to itself. Returns how many.</summary>
        public int RemoveVisitors()
        {
            return Remove(visitors: true);
        }

        int Remove(bool visitors)
        {
            var removed = 0;
            for (var i = 0; i < MaxTrucks; i++)
            {
                var truck = _trucks[i];
                if (truck.State == FacilityYardTruckState.Inactive || truck.Visitor != visitors)
                    continue;
                if (!visitors && (truck.Shipment == null || !truck.Shipment.IsDemo))
                    continue;

                LeaveLine(i);
                if (truck.State == FacilityYardTruckState.Docked)
                    _ramps[truck.Ramp].Forklift.Reset();
                Clear(i);
                removed++;
            }

            if (removed > 0 && !visitors)
                QueueChanged?.Invoke();
            return removed;
        }

        /// <summary>Gives up a truck's place in the waiting line, if it has one.</summary>
        void LeaveLine(int index)
        {
            for (var q = _queueCount - 1; q >= 0; q--)
            {
                if (_queue[q] == index)
                    RemoveFromQueue(q);
            }

            var slot = _trucks[index].Slot;
            if (slot >= 0 && _slotTruck[slot] == index)
                _slotTruck[slot] = -1;
        }

        bool TryAdopt(FacilityContractShipmentSource contracts, int index)
        {
            var truck = _trucks[index];
            if (truck.Shipment == null || !truck.Shipment.IsDemo || truck.Loaded)
                return false;
            switch (truck.State)
            {
                case FacilityYardTruckState.ToQueue:
                case FacilityYardTruckState.Queued:
                case FacilityYardTruckState.ToDock:
                case FacilityYardTruckState.Docked:
                    break;
                default:
                    return false;
            }

            if (!contracts.TryNextBackendShipment(out var shipment) || shipment == null || IsOnSite(shipment))
                return false;
            truck.Shipment = shipment;
            return true;
        }

        /// <summary>Takes the next shipment for a truck at the gate; the gate waits a full gap after every try.</summary>
        bool TakeShipment(int truckIndex)
        {
            var shipment = _source.Next();
            _gateElapsed = 0f;
            if (shipment == null || IsOnSite(shipment))
                return false;
            _trucks[truckIndex].Shipment = shipment;
            return true;
        }

        /// <summary>True when no other truck's standing place or rest of its move shares a zone with <paramref name="claim"/>.</summary>
        bool IsClear(ulong[] claim, int self)
        {
            for (var i = 0; i < MaxTrucks; i++)
            {
                if (i == self)
                    continue;
                var t = _trucks[i];
                switch (t.State)
                {
                    case FacilityYardTruckState.Queued:
                        if (FacilityYardZones.Intersects(claim, _routes.ParkedClaim(FacilityYardRoutes.WaitingPlace(t.Slot))))
                            return false;
                        break;
                    case FacilityYardTruckState.Docked:
                        if (FacilityYardZones.Intersects(claim, _routes.ParkedClaim(FacilityYardRoutes.BayPlace(t.Ramp))))
                            return false;
                        break;
                    case FacilityYardTruckState.ToQueue:
                    case FacilityYardTruckState.ToDock:
                    case FacilityYardTruckState.Departing:
                        if (t.Move.Claim.RemainingIntersectsFrom(t.Chunk, claim))
                            return false;
                        break;
                }
            }

            return true;
        }

        /// <summary>
        /// True when a truck may set off on <paramref name="move"/> now: nobody stands on its way, and no truck under way is
        /// ever on the same ground at the same time (<see cref="FacilityYardClaim.Meet"/>).
        /// </summary>
        bool IsClear(FacilityYardMove move, int self)
        {
            for (var i = 0; i < MaxTrucks; i++)
            {
                if (i == self)
                    continue;
                var t = _trucks[i];
                switch (t.State)
                {
                    case FacilityYardTruckState.Queued:
                        if (FacilityYardZones.Intersects(move.Claim.Full, _routes.ParkedClaim(FacilityYardRoutes.WaitingPlace(t.Slot))))
                            return false;
                        break;
                    case FacilityYardTruckState.Docked:
                        if (FacilityYardZones.Intersects(move.Claim.Full, _routes.ParkedClaim(FacilityYardRoutes.BayPlace(t.Ramp))))
                            return false;
                        break;
                    case FacilityYardTruckState.ToQueue:
                    case FacilityYardTruckState.ToDock:
                    case FacilityYardTruckState.Departing:
                        if (FacilityYardClaim.Meet(move, ParkedClaimOrNull(move.ToPlace), t.Move, ParkedClaimOrNull(t.Move.ToPlace), t.Chunk))
                            return false;
                        break;
                }
            }

            return true;
        }

        ulong[] ParkedClaimOrNull(int place)
        {
            return place >= 0 ? _routes.ParkedClaim(place) : null;
        }

        void AssignRamp(int truckIndex, int rampIndex, FacilityYardMove move)
        {
            _ramps[rampIndex].Truck = truckIndex;
            _trucks[truckIndex].Ramp = rampIndex;
            Start(truckIndex, FacilityYardTruckState.ToDock, move);
            UpdateFocus();
            RaiseRamp(rampIndex);
        }

        void Start(int index, FacilityYardTruckState state, FacilityYardMove move)
        {
            var truck = _trucks[index];
            truck.Move = move;
            Enter(index, state);
        }

        void RemoveFromQueue(int position)
        {
            for (var i = position + 1; i < _queueCount; i++)
                _queue[i - 1] = _queue[i];
            _queueCount--;
            _queue[_queueCount] = -1;
        }

        /// <summary>The ready ramp that has been free longest (never used first, lowest slot first), or -1.</summary>
        int AvailableRamp()
        {
            var best = -1;
            for (var r = 0; r < _rampCount; r++)
            {
                var ramp = _ramps[r];
                if (ramp.Truck < 0 && ramp.FreeElapsed >= _timings.FreeSeconds && (best < 0 || ramp.FreedOrder < _ramps[best].FreedOrder))
                    best = r;
            }

            return best;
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

        /// <summary>The free active waiting place nearest the ramps, or -1.</summary>
        int FreeSlot()
        {
            for (var s = 0; s < _rampCount; s++)
            {
                if (_slotTruck[s] < 0)
                    return s;
            }

            return -1;
        }

        int FreeTruck()
        {
            var free = -1;
            var here = 0;
            var visited = false;
            for (var i = 0; i < MaxTrucks; i++)
            {
                visited |= _trucks[i].Visitor;
                if (_trucks[i].State != FacilityYardTruckState.Inactive)
                    here++;
                else if (free < 0)
                    free = i;
            }

            return visited && here >= MaxBesideVisitors ? -1 : free;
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
            truck.Chunk = 0;
        }

        void RaiseRamp(int ramp)
        {
            if (ValidRamp(ramp))
                DockStateChanged?.Invoke(ramp, RampState(ramp));
        }

        /// <summary>Keeps focus on a truck until it leaves its ramp, then picks the most advanced truck at a ramp.</summary>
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
                if (index < 0 || _trucks[index].Shipment == null)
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

        static bool IsMoving(FacilityYardTruckState state)
        {
            return state == FacilityYardTruckState.ToQueue || state == FacilityYardTruckState.ToDock || state == FacilityYardTruckState.Departing;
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
