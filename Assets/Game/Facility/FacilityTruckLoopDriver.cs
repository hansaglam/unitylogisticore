using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Plays the facility truck loop in the scene. Thin on purpose: the rules live in
    /// <see cref="FacilityTruckLoop"/> and the paths in <see cref="FacilityTruckRoute"/>; this component
    /// steps the loop each frame and puts the truck and forklift where the loop says.
    /// <para>
    /// HUD contract (shared shape): poll <see cref="DockState"/>, <see cref="LoadProgress"/>,
    /// <see cref="ActiveShipment"/> and <see cref="TruckTransform"/> (label it only while
    /// <see cref="IsTruckVisible"/>), or listen to the events on <see cref="Loop"/>. The loop exists from
    /// the first read of <see cref="Loop"/>, so a HUD can subscribe in its own Awake or Start.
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
        public const float DefaultStagingDistance = 8.8f;
        public const float DefaultTurnRadius = 4f;
        public const float DefaultTravelDistance = 44f;

        [SerializeField] FacilityTruckView truck;
        [SerializeField] FacilityForkliftView forklift;

        [Header("Route (the dock faces world -Z)")]
        [SerializeField] Vector3 dockedPosition;
        [SerializeField] float stagingDistance = DefaultStagingDistance;
        [SerializeField] float turnRadius = DefaultTurnRadius;
        [SerializeField] float travelDistance = DefaultTravelDistance;

        [Header("Forklift points")]
        [SerializeField] Vector3 forkliftPickup;
        [SerializeField] Vector3 forkliftDrop;

        [Header("Timings (seconds)")]
        [SerializeField] float freeSeconds = FacilityLoopTimings.DefaultFreeSeconds;
        [SerializeField] float arriveSeconds = FacilityLoopTimings.DefaultArriveSeconds;
        [SerializeField] float departSeconds = FacilityLoopTimings.DefaultDepartSeconds;
        [SerializeField] int palletsPerTruck = FacilityLoopTimings.DefaultPalletsPerTruck;
        [SerializeField] float pickSeconds = FacilityLoopTimings.DefaultPickSeconds;
        [SerializeField] float carrySeconds = FacilityLoopTimings.DefaultCarrySeconds;
        [SerializeField] float dropSeconds = FacilityLoopTimings.DefaultDropSeconds;

        [Header("Contracts")]
        [SerializeField] float refreshSeconds = FacilityContractRefresh.DefaultIntervalSeconds;

        static readonly System.Action RefreshContractReads = RequestContractReads;

        FacilityTruckLoop _loop;
        FacilityContractRefresh _refresh;
        FacilityTruckRoute _arrival;
        FacilityTruckRoute _departure;
        bool _truckShown;

        public FacilityTruckLoop Loop
        {
            get
            {
                EnsureLoop();
                return _loop;
            }
        }

        public FacilityDockState DockState => Loop.DockState;

        /// <summary>0..1 of the truck at the ramp; see <see cref="FacilityTruckLoop.LoadProgress"/>.</summary>
        public float LoadProgress => Loop.LoadProgress;

        public FacilityShipment ActiveShipment => Loop.ActiveShipment;

        /// <summary>The truck's root transform, for a label above it. Its object is inactive while the ramp is free.</summary>
        public Transform TruckTransform => truck == null ? null : truck.transform;

        public bool IsTruckVisible => truck != null && Loop.DockState != FacilityDockState.Free;

        public FacilityTruckView Truck => truck;

        public FacilityForkliftView Forklift => forklift;

        public Vector3 DockedPosition => dockedPosition;

        /// <summary>When the Facility refreshes the contract reads.</summary>
        public FacilityContractRefresh Refresh
        {
            get
            {
                EnsureLoop();
                return _refresh;
            }
        }

        /// <summary>Replaces the shipment source; the next truck to arrive takes its shipment from <paramref name="source"/>.</summary>
        public void SetShipmentSource(IFacilityShipmentSource source)
        {
            Loop.SetShipmentSource(source);
        }

        void Awake()
        {
            EnsureLoop();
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
            EnsureLoop();
            _refresh.RequestSoon();
        }

        /// <summary>
        /// Refreshes the contracts when due, steps the loop and moves the truck and forklift. Update calls it with
        /// the frame time. It allocates only when a read actually starts.
        /// </summary>
        internal void Tick(float deltaSeconds)
        {
            EnsureLoop();
            _refresh.Tick(deltaSeconds);
            _loop.Step(deltaSeconds);
            Apply();
        }

        void OnTruckDeparted(FacilityShipment shipment)
        {
            if (_loop.ShipmentSource is FacilityContractShipmentSource contracts)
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

        void EnsureLoop()
        {
            if (_loop != null)
                return;

            var timings = new FacilityLoopTimings(
                Seconds(freeSeconds),
                Seconds(arriveSeconds),
                Seconds(departSeconds),
                Mathf.Max(1, palletsPerTruck),
                Seconds(pickSeconds),
                Seconds(carrySeconds),
                Seconds(dropSeconds));
            _loop = new FacilityTruckLoop(timings, new FacilityContractShipmentSource());
            _loop.TruckDeparted += OnTruckDeparted;
            var interval = Mathf.Max(FacilityContractRefresh.DefaultMinGapSeconds, Seconds(refreshSeconds));
            _refresh = new FacilityContractRefresh(interval, FacilityContractRefresh.DefaultMinGapSeconds, RefreshContractReads);

            var staging = Distance(stagingDistance);
            var radius = Distance(turnRadius);
            var travel = Distance(travelDistance);
            _arrival = FacilityTruckRoute.Arrival(dockedPosition, staging, radius, travel);
            _departure = FacilityTruckRoute.Departure(dockedPosition, staging, radius, travel);
            _truckShown = truck != null && truck.gameObject.activeSelf;
        }

        void Apply()
        {
            if (truck != null)
            {
                var state = _loop.DockState;
                var show = state != FacilityDockState.Free;
                if (show != _truckShown)
                {
                    truck.gameObject.SetActive(show);
                    _truckShown = show;
                }

                if (show)
                {
                    Vector3 position;
                    Vector3 heading;
                    switch (state)
                    {
                        case FacilityDockState.Arriving:
                            _arrival.Sample(_loop.StateProgress, out position, out heading);
                            break;
                        case FacilityDockState.Departing:
                            _departure.Sample(_loop.StateProgress, out position, out heading);
                            break;
                        default:
                            position = dockedPosition;
                            heading = FacilityTruckRoute.DockedHeading;
                            break;
                    }

                    truck.transform.SetPositionAndRotation(position, FacilityTruckRoute.TruckRotation(heading));
                }
            }

            if (forklift != null)
                forklift.Apply(_loop.Forklift, forkliftPickup, forkliftDrop);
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
            refreshSeconds = Mathf.Max(FacilityContractRefresh.DefaultMinGapSeconds, Seconds(refreshSeconds));
            stagingDistance = Distance(stagingDistance);
            turnRadius = Distance(turnRadius);
            travelDistance = Distance(travelDistance);
        }
    }
}
