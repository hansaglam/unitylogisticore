using LogistiCore.Backend;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Plays the facility truck yard in the scene. Thin on purpose: the rules live in <see cref="FacilityTruckYard"/>
    /// and the paths in <see cref="FacilityYardRoutes"/>; this component steps the yard each frame and puts every truck
    /// and forklift where the yard says. As many trucks dock at once as there are ramps
    /// (capacity.loadingDocks from the facility read of <see cref="buildMode"/>; <see cref="DemoRampCount"/> before a
    /// read or without build mode), and one truck per ramp waits in the waiting yard.
    /// <para>
    /// The scene holds one truck and one forklift; the driver clones them once into a pool of
    /// <see cref="FacilityTruckYard.MaxTrucks"/> trucks and <see cref="FacilityTruckYard.MaxRamps"/> forklifts, so
    /// nothing is created while the yard runs.
    /// </para>
    /// <para>
    /// HUD contract (shared shape): poll <see cref="DockState"/>, <see cref="LoadProgress"/>,
    /// <see cref="ActiveShipment"/> and <see cref="TruckTransform"/> (label it only while
    /// <see cref="IsTruckVisible"/>), or listen to the events on <see cref="Yard"/>. They describe the yard's focus
    /// truck. The yard exists from the first read of <see cref="Yard"/>, so a HUD can subscribe in its own Awake or Start.
    /// </para>
    /// Shipments come from the player's accepted contracts that wait to leave
    /// (<see cref="FacilityContractShipmentSource"/>, read only from the Jobs read model); with no signed-in
    /// data or no waiting contract it falls back to the local <see cref="FakeFacilityContract"/> demo.
    /// <see cref="SetShipmentSource"/> can replace the source.
    /// <para>
    /// While the Facility is open it refreshes the contracts itself through the map's read path
    /// (<see cref="MapJobsContractsRead.RequestTrustedRefresh"/>, plus <see cref="MapRoadDeliveriesRead.TryRefresh"/>
    /// for the delivery join), which keeps its auth, emulator and connection guards: on entering, every
    /// <see cref="FacilityContractRefresh.DefaultIntervalSeconds"/> seconds, and after each truck leaves
    /// (<see cref="Refresh"/>). Reads only; nothing is retried by this component. A contract whose truck left is
    /// marked served and does not dock again.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityTruckLoopDriver : MonoBehaviour
    {
        /// <summary>Ramps the yard runs before the facility read arrives, and in the demo.</summary>
        public const int DemoRampCount = FacilityTruckYard.DefaultRamps;

        [SerializeField] FacilityTruckView truck;
        [SerializeField] FacilityForkliftView forklift;

        [Tooltip("Ramp count source: the facility read's capacity.loadingDocks. Optional.")]
        [SerializeField] FacilityBuildMode buildMode;

        [Header("Plot (backend x along world +X, y along world -Z)")]
        [SerializeField] Vector3 plotOrigin = new Vector3(-30f, 0f, 22f);
        [SerializeField] float cellSize = FacilityPlotLayout.DefaultCellSize;
        [SerializeField] float turnRadius = FacilityYardRoutes.DefaultTurnRadius;
        [SerializeField] float offPlotDistance = FacilityYardRoutes.DefaultOffPlotDistance;

        [Header("Timings (seconds)")]
        [SerializeField] float freeSeconds = FacilityLoopTimings.DefaultFreeSeconds;
        [SerializeField] float arriveSeconds = FacilityLoopTimings.DefaultArriveSeconds;
        [SerializeField] float departSeconds = FacilityLoopTimings.DefaultDepartSeconds;
        [SerializeField] int palletsPerTruck = FacilityLoopTimings.DefaultPalletsPerTruck;
        [SerializeField] float pickSeconds = FacilityLoopTimings.DefaultPickSeconds;
        [SerializeField] float carrySeconds = FacilityLoopTimings.DefaultCarrySeconds;
        [SerializeField] float dropSeconds = FacilityLoopTimings.DefaultDropSeconds;
        [SerializeField] float arrivalGapSeconds = FacilityLoopTimings.DefaultArrivalGapSeconds;
        [SerializeField] float moveUpSeconds = FacilityLoopTimings.DefaultMoveUpSeconds;
        [SerializeField] float queueToDockSeconds = FacilityLoopTimings.DefaultQueueToDockSeconds;

        [Header("Contracts")]
        [SerializeField] float refreshSeconds = FacilityContractRefresh.DefaultIntervalSeconds;

        static readonly System.Action RefreshContractReads = RequestContractReads;

        FacilityTruckYard _yard;
        FacilityContractRefresh _refresh;
        FacilityYardRoutes _routes;
        FacilityTruckView[] _trucks;
        FacilityForkliftView[] _forklifts;
        bool[] _truckShown;
        bool[] _forkliftShown;
        ClientFacilityState _rampSource;

        public FacilityTruckYard Yard
        {
            get
            {
                EnsureYard();
                return _yard;
            }
        }

        /// <summary>The truck paths and stand points the driver uses.</summary>
        public FacilityYardRoutes Routes
        {
            get
            {
                EnsureYard();
                return _routes;
            }
        }

        public FacilityDockState DockState => Yard.DockState;

        /// <summary>0..1 of the focus truck at its ramp; see <see cref="FacilityTruckYard.LoadProgress"/>.</summary>
        public float LoadProgress => Yard.LoadProgress;

        public FacilityShipment ActiveShipment => Yard.ActiveShipment;

        /// <summary>
        /// The focus truck's root transform, for a label above it; the scene's truck while no truck is at a ramp
        /// (its object is then inactive or elsewhere: check <see cref="IsTruckVisible"/>).
        /// </summary>
        public Transform TruckTransform
        {
            get
            {
                var view = TruckView(Yard.FocusTruck);
                if (view == null)
                    view = truck;
                return view == null ? null : view.transform;
            }
        }

        public bool IsTruckVisible => truck != null && Yard.FocusTruck >= 0;

        /// <summary>The scene's truck: the template of the pool and pool truck 0.</summary>
        public FacilityTruckView Truck => truck;

        /// <summary>The scene's forklift: the template of the pool and ramp 0's forklift.</summary>
        public FacilityForkliftView Forklift => forklift;

        /// <summary>The view of yard truck <paramref name="index"/>, or null before the pool exists or without a truck.</summary>
        public FacilityTruckView TruckView(int index)
        {
            EnsureViews();
            return _trucks != null && index >= 0 && index < _trucks.Length ? _trucks[index] : null;
        }

        /// <summary>The forklift view of ramp <paramref name="ramp"/>, or null.</summary>
        public FacilityForkliftView ForkliftView(int ramp)
        {
            EnsureViews();
            return _forklifts != null && ramp >= 0 && ramp < _forklifts.Length ? _forklifts[ramp] : null;
        }

        /// <summary>When the Facility refreshes the contract reads.</summary>
        public FacilityContractRefresh Refresh
        {
            get
            {
                EnsureYard();
                return _refresh;
            }
        }

        /// <summary>Replaces the shipment source; the next truck to enter takes its shipment from <paramref name="source"/>.</summary>
        public void SetShipmentSource(IFacilityShipmentSource source)
        {
            Yard.SetShipmentSource(source);
        }

        void Awake()
        {
            EnsureYard();
            EnsureViews();
            Apply();
        }

        void OnEnable()
        {
            RequestRefresh();
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Asks for a contract refresh on the next tick the minimum gap allows (entering the Facility).</summary>
        internal void RequestRefresh()
        {
            EnsureYard();
            _refresh.RequestSoon();
        }

        /// <summary>
        /// Refreshes the contracts when due, follows the ramp count of the latest facility read, steps the yard and
        /// moves the trucks and forklifts. Update calls it with the frame time. It allocates only when a read
        /// actually starts (and once, the first time, to clone the pool).
        /// </summary>
        internal void Tick(float deltaSeconds)
        {
            EnsureYard();
            EnsureViews();
            FollowRampCount();
            _refresh.Tick(deltaSeconds);
            _yard.Step(deltaSeconds);
            Apply();
        }

        /// <summary>The ramp count for a facility read: capacity.loadingDocks once the facility exists, else the demo's.</summary>
        internal static int RampCountFor(ClientFacilityState state)
        {
            return state != null && state.FacilityReady && state.Capacity.LoadingDocks > 0
                ? Mathf.Min(state.Capacity.LoadingDocks, FacilityTruckYard.MaxRamps)
                : DemoRampCount;
        }

        void FollowRampCount()
        {
            if (buildMode == null)
                return;

            // Compared by reference: a new read is a new state object, so this is one check per frame.
            var state = buildMode.Controller.State;
            if (ReferenceEquals(state, _rampSource))
                return;

            _rampSource = state;
            _yard.SetRampCount(RampCountFor(state));
        }

        void OnTruckDeparted(FacilityShipment shipment)
        {
            if (_yard.ShipmentSource is FacilityContractShipmentSource contracts)
                contracts.MarkServed(shipment);
            _refresh.RequestSoon();
        }

        /// <summary>Starts the map's contract and delivery reads; they return at once when signed out or not allowed.</summary>
        static void RequestContractReads()
        {
            if (!Application.isPlaying)
                return;

            MapJobsContractsRead.RequestTrustedRefresh();
            MapRoadDeliveriesRead.TryRefresh();
        }

        void EnsureYard()
        {
            if (_yard != null)
                return;

            var timings = new FacilityLoopTimings(
                Seconds(freeSeconds),
                Seconds(arriveSeconds),
                Seconds(departSeconds),
                Mathf.Max(1, palletsPerTruck),
                Seconds(pickSeconds),
                Seconds(carrySeconds),
                Seconds(dropSeconds),
                Seconds(arrivalGapSeconds),
                Seconds(moveUpSeconds),
                Seconds(queueToDockSeconds));
            _yard = new FacilityTruckYard(timings, new FacilityContractShipmentSource(), DemoRampCount);
            _yard.TruckDeparted += OnTruckDeparted;
            var interval = Mathf.Max(FacilityContractRefresh.DefaultMinGapSeconds, Seconds(refreshSeconds));
            _refresh = new FacilityContractRefresh(interval, FacilityContractRefresh.DefaultMinGapSeconds, RefreshContractReads);

            var size = float.IsNaN(cellSize) || float.IsInfinity(cellSize) || cellSize <= 0f ? FacilityPlotLayout.DefaultCellSize : cellSize;
            _routes = new FacilityYardRoutes(new FacilityPlotLayout(plotOrigin, size), Distance(turnRadius), Distance(offPlotDistance));
        }

        /// <summary>Clones the scene's truck and forklift into the pools, once, the first time both are known.</summary>
        void EnsureViews()
        {
            if (_trucks == null && truck != null)
            {
                _trucks = new FacilityTruckView[FacilityTruckYard.MaxTrucks];
                _truckShown = new bool[_trucks.Length];
                _trucks[0] = truck;
                var parent = truck.transform.parent;
                for (var i = 1; i < _trucks.Length; i++)
                {
                    _trucks[i] = Instantiate(truck, parent);
                    _trucks[i].name = truck.name + " " + (i + 1);
                }

                for (var i = 0; i < _trucks.Length; i++)
                {
                    _trucks[i].gameObject.SetActive(false);
                    _truckShown[i] = false;
                }
            }

            if (_forklifts == null && forklift != null)
            {
                _forklifts = new FacilityForkliftView[FacilityTruckYard.MaxRamps];
                _forkliftShown = new bool[_forklifts.Length];
                _forklifts[0] = forklift;
                var parent = forklift.transform.parent;
                for (var i = 1; i < _forklifts.Length; i++)
                {
                    _forklifts[i] = Instantiate(forklift, parent);
                    _forklifts[i].name = forklift.name + " " + (i + 1);
                }

                for (var i = 0; i < _forklifts.Length; i++)
                {
                    _forkliftShown[i] = _forklifts[i].gameObject.activeSelf;
                }
            }
        }

        void Apply()
        {
            if (_trucks != null)
            {
                for (var i = 0; i < _trucks.Length; i++)
                {
                    var show = _yard.IsTruckActive(i);
                    if (show != _truckShown[i])
                    {
                        _trucks[i].gameObject.SetActive(show);
                        _truckShown[i] = show;
                    }

                    if (show)
                    {
                        Pose(i, out var position, out var heading);
                        _trucks[i].transform.SetPositionAndRotation(position, FacilityTruckRoute.TruckRotation(heading));
                    }
                }
            }

            if (_forklifts != null)
            {
                for (var r = 0; r < _forklifts.Length; r++)
                {
                    // Ramp 0's forklift always shows; the others while their ramp is active or still has a truck.
                    var show = r == 0 || r < _yard.RampCount || _yard.RampTruck(r) >= 0;
                    if (show != _forkliftShown[r])
                    {
                        _forklifts[r].gameObject.SetActive(show);
                        _forkliftShown[r] = show;
                    }

                    if (show)
                        _forklifts[r].Apply(_yard.RampForklift(r), _routes.ForkliftPickup(r), _routes.ForkliftDrop(r));
                }
            }
        }

        /// <summary>Where yard truck <paramref name="index"/> stands now and where its cab points.</summary>
        internal void Pose(int index, out Vector3 position, out Vector3 heading)
        {
            var progress = _yard.TruckStateProgress(index);
            switch (_yard.TruckState(index))
            {
                case FacilityYardTruckState.ToQueue:
                    _routes.GateToWaiting(_yard.TruckSlot(index)).Sample(progress, out position, out heading);
                    return;
                case FacilityYardTruckState.MoveUp:
                    _routes.MoveUp(_yard.TruckSlot(index)).Sample(progress, out position, out heading);
                    return;
                case FacilityYardTruckState.Queued:
                    position = _routes.Waiting(_yard.TruckSlot(index));
                    heading = FacilityTruckRoute.DockedHeading;
                    return;
                case FacilityYardTruckState.ToDock:
                    var route = _yard.TruckFromSlot(index) >= 0
                        ? _routes.WaitingToBay(_yard.TruckRamp(index))
                        : _routes.GateToBay(_yard.TruckRamp(index));
                    route.Sample(progress, out position, out heading);
                    return;
                case FacilityYardTruckState.Departing:
                    _routes.Departure(_yard.TruckRamp(index)).Sample(progress, out position, out heading);
                    return;
                default:
                    position = _routes.Docked(Mathf.Max(0, _yard.TruckRamp(index)));
                    heading = FacilityTruckRoute.DockedHeading;
                    return;
            }
        }

        static float Seconds(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? FacilityLoopTimings.MinSeconds
                : Mathf.Max(FacilityLoopTimings.MinSeconds, value);
        }

        static float Distance(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? FacilityTruckRoute.MinSegmentLength
                : Mathf.Max(FacilityTruckRoute.MinSegmentLength, value);
        }

        void OnValidate()
        {
            palletsPerTruck = Mathf.Max(1, palletsPerTruck);
            freeSeconds = Seconds(freeSeconds);
            arriveSeconds = Seconds(arriveSeconds);
            departSeconds = Seconds(departSeconds);
            pickSeconds = Seconds(pickSeconds);
            carrySeconds = Seconds(carrySeconds);
            dropSeconds = Seconds(dropSeconds);
            arrivalGapSeconds = Seconds(arrivalGapSeconds);
            moveUpSeconds = Seconds(moveUpSeconds);
            queueToDockSeconds = Seconds(queueToDockSeconds);
            refreshSeconds = Mathf.Max(FacilityContractRefresh.DefaultMinGapSeconds, Seconds(refreshSeconds));
            cellSize = cellSize > 0f ? cellSize : FacilityPlotLayout.DefaultCellSize;
            turnRadius = Distance(turnRadius);
            offPlotDistance = Distance(offPlotDistance);
        }
    }
}
