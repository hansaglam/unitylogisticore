using LogistiCore.Backend;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Plays the facility truck yard in the scene. Thin on purpose: the rules live in <see cref="FacilityTruckYard"/>
    /// and the paths in <see cref="FacilityYardRoutes"/>; this component steps the yard each frame and puts every truck
    /// and forklift where the yard says. As many trucks dock at once as there are usable ramps
    /// (<see cref="ClientFacilityState.UsableRampCount"/> of the facility read of <see cref="buildMode"/>: an extra ramp
    /// counts only once its completion is claimed; <see cref="DemoRampCount"/> before a read or without build mode),
    /// and one truck per ramp waits in the waiting yard.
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
    /// (<see cref="FacilityContractShipmentSource"/>, read only from the Jobs read model). Signed out, the local
    /// <see cref="FakeFacilityContract"/> demo stands in; signed in, no made-up delivery ever comes. The player's trucks that
    /// wait for work stand at the ramps, those beyond them at the waiting places (<see cref="FacilityHomeTrucks"/>). While nothing is loaded,
    /// scenery keeps the yard alive: a visitor's truck in another paint now and then
    /// (<see cref="FacilityTruckYard.IsVisitor"/>) and a forklift with a pallet behind a waiting truck
    /// (<see cref="FacilityPalletErrands"/>); the HUD shows neither.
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

        [Tooltip("Ramp count source: the facility read's usable ramps (starter ramps and claimed extra ramps). Optional.")]
        [SerializeField] FacilityBuildMode buildMode;

        [Tooltip("Per dock slot 1..5: its waiting place lines and its bay markings. Shown only for active ramps.")]
        [SerializeField] GameObject[] slotMarkings = System.Array.Empty<GameObject>();

        [Tooltip("Per dock slot 1..5: the painted place of a ramp still to be built (none for the starter ramps). Shown until its ramp is active.")]
        [SerializeField] GameObject[] slotPlaces = System.Array.Empty<GameObject>();

        [Tooltip("The painted turning area at the lanes' east end: near with up to 3 ramps, farther east with more.")]
        [SerializeField] GameObject nearTurn;
        [SerializeField] GameObject farTurn;

        [Header("Plot (backend x along world +X, y along world -Z)")]
        [SerializeField] Vector3 plotOrigin = FacilityPlotLayout.DefaultOrigin;
        [SerializeField] float cellSize = FacilityPlotLayout.DefaultCellSize;

        [Header("Timings (seconds) and speeds (metres per second)")]
        [SerializeField] float freeSeconds = FacilityLoopTimings.DefaultFreeSeconds;
        [SerializeField] int palletsPerTruck = FacilityLoopTimings.DefaultPalletsPerTruck;
        [SerializeField] float pickSeconds = FacilityLoopTimings.DefaultPickSeconds;
        [SerializeField] float carrySeconds = FacilityLoopTimings.DefaultCarrySeconds;
        [SerializeField] float dropSeconds = FacilityLoopTimings.DefaultDropSeconds;
        [SerializeField] float arrivalGapSeconds = FacilityLoopTimings.DefaultArrivalGapSeconds;
        [SerializeField] float forwardSpeed = FacilityLoopTimings.DefaultForwardSpeed;
        [SerializeField] float reverseSpeed = FacilityLoopTimings.DefaultReverseSpeed;

        [Header("Contracts")]
        [SerializeField] float refreshSeconds = FacilityContractRefresh.DefaultIntervalSeconds;

        static readonly System.Action RefreshContractReads = RequestContractReads;

        FacilityTruckYard _yard;
        FacilityPalletErrands _errands;
        FacilityContractRefresh _refresh;
        FacilityYardRoutes _routes;
        GameObject[] _standing;
        FacilityTruckView[] _trucks;
        FacilityForkliftView[] _forklifts;
        bool[] _truckShown;
        bool[] _forkliftShown;
        ClientFacilityState _rampSource;
        bool _opened;
        int _markedRamps = -1;
        bool _homeKnown;
        float _homeLook;
        readonly FacilitySessionSignal _session = new FacilitySessionSignal();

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

        /// <summary>The forklifts' errands in a quiet yard.</summary>
        public FacilityPalletErrands Errands
        {
            get
            {
                EnsureYard();
                return _errands;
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

        /// <summary>Pallets already in the truck that stands at ramp 1 when the facility opens.</summary>
        internal const int OpeningPallets = 2;

        /// <summary>With this many ramps or more a second truck is already at work when the facility opens, at ramp 3.</summary>
        internal const int BusyOpeningRamps = 4;
        const int BusyOpeningRamp = 2;
        const float BusyOpeningShare = 0.6f;

        /// <summary>How long the visitor already stands when a quiet facility opens, seconds: it leaves while the player looks on.</summary>
        internal const float OpeningVisitorSeconds = 6f;

        /// <summary>A contract read just asked for may still bring something within this many seconds: no visitor sets off.</summary>
        internal const float ReadSettleSeconds = 4f;

        void Awake()
        {
            EnsureYard();
            EnsureViews();
            // The first look shows a truck being loaded, not an empty yard; the next one is already on the road. With nothing
            // to load the player's own trucks stand at the ramps, and with none at home a visitor is there.
            if (Application.isPlaying)
            {
                var loading = _yard.BeginDocked(0, OpeningPallets);
                FollowHome(0f);
                if (!loading && !_yard.IsHomeAt(0))
                    _yard.BeginVisitor(OpeningVisitorSeconds);
            }

            Apply(0f);
        }

        /// <summary>The first facility read of a big facility: a second truck stands further along at ramp 3.</summary>
        void OpenBusy()
        {
            if (_yard.RampCount >= BusyOpeningRamps)
                _yard.BeginDocked(BusyOpeningRamp, Mathf.RoundToInt(_yard.Timings.PalletsFor(_yard.RampCount) * BusyOpeningShare));
            if (_homeKnown)
                _yard.BeginHome();
        }

        /// <summary>How often the fleet read is looked at for the trucks that wait here, seconds.</summary>
        const float HomeLookSeconds = 0.25f;

        /// <summary>Replaces the look at the fleet read (tests): the trucks that wait, and those that set off a moment ago.</summary>
        internal System.Func<FacilityHomeTrucks> HomeRead { get; set; }

        /// <summary>
        /// Keeps the yard's own trucks with the fleet read: the first time it is known they stand at their ramps at once, with
        /// one that set off a moment ago just leaving; after that they drive in and out.
        /// </summary>
        void FollowHome(float deltaSeconds)
        {
            _homeLook -= deltaSeconds;
            if (_homeLook > 0f)
                return;
            _homeLook = HomeLookSeconds;
            if (!(_yard.ShipmentSource is FacilityContractShipmentSource contracts) || contracts.UsesFallback)
                return;
            var home = HomeRead != null ? HomeRead() : FacilityHomeTrucks.Read();
            if (!home.Known)
                return;
            if (!_homeKnown)
            {
                _homeKnown = true;
                _yard.HomeTrucks = home.Waiting + home.JustLeft;
                _yard.BeginHome();
            }

            _yard.HomeTrucks = home.Waiting;
        }

        void OnEnable()
        {
            _session.Attach();
            RequestRefresh();
        }

        void OnDisable()
        {
            _session.Detach();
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
            AdoptOnSessionChange();
            FollowHome(deltaSeconds);
            _refresh.Tick(deltaSeconds);
            _yard.NextReadIn = _refresh.SecondsSinceLast < ReadSettleSeconds ? 0f : _refresh.SecondsToNext;
            _yard.Step(deltaSeconds);
            _errands.Step(deltaSeconds, _yard);
            Apply(deltaSeconds);
        }

        /// <summary>
        /// Whether dock slot <paramref name="slotIndex"/>'s (0-based) waiting place and bay markings show: only for the
        /// active ramps (one waiting place per ramp), so each built ramp reveals one more. The yard sends trucks only to
        /// these waiting places.
        /// </summary>
        internal static bool SlotMarkingVisible(int slotIndex, int rampCount)
        {
            return slotIndex >= 0 && slotIndex < rampCount;
        }

        /// <summary>The scene's per-slot markings (waiting place lines and bay markings), index = dock slot − 1.</summary>
        internal GameObject SlotMarking(int slotIndex)
        {
            return slotMarkings != null && slotIndex >= 0 && slotIndex < slotMarkings.Length ? slotMarkings[slotIndex] : null;
        }

        /// <summary>The painted number in a <c>slotPlaces</c> group: shown on the next ramp's place only.</summary>
        public const string PlaceNumberName = "Number";

        void ApplySlotMarkings()
        {
            var ramps = _yard.RampCount;
            if (ramps == _markedRamps || slotMarkings == null)
                return;

            _markedRamps = ramps;
            for (var i = 0; i < slotMarkings.Length; i++)
            {
                var marking = slotMarkings[i];
                var show = SlotMarkingVisible(i, ramps);
                if (marking != null && marking.activeSelf != show)
                    marking.SetActive(show);
            }

            for (var i = 0; i < slotPlaces.Length; i++)
            {
                var place = slotPlaces[i];
                if (place == null)
                    continue;
                var built = SlotMarkingVisible(i, ramps);
                if (place.activeSelf == built)
                    place.SetActive(!built);
                var number = place.transform.Find(PlaceNumberName);
                if (number != null)
                    number.gameObject.SetActive(i == ramps);
            }

            var far = ramps > FacilityYardRoutes.NearTurnRamps;
            if (nearTurn != null && nearTurn.activeSelf == far)
                nearTurn.SetActive(!far);
            if (farTurn != null && farTurn.activeSelf != far)
                farTurn.SetActive(far);
        }

        /// <summary>
        /// The ramp count for a facility read once the facility exists: its usable ramps
        /// (<see cref="ClientFacilityState.UsableRampCount"/>: the starter ramps and the extra ramps whose completion was
        /// claimed; a finished but unclaimed ramp is still a construction site), else the demo's.
        /// </summary>
        internal static int RampCountFor(ClientFacilityState state)
        {
            if (state == null || !state.FacilityReady)
                return DemoRampCount;
            var usable = state.UsableRampCount;
            return usable > 0 ? Mathf.Min(usable, FacilityTruckYard.MaxRamps) : DemoRampCount;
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
            if (_opened || state == null || !state.FacilityReady)
                return;
            _opened = true;
            OpenBusy();
        }

        /// <summary>The session signal for tests: raising it makes the next tick adopt backend shipments.</summary>
        internal FacilitySessionSignal Session => _session;

        /// <summary>
        /// After sign-in (or any refresh of the contract, delivery or economy reads) trucks still carrying a demo
        /// shipment take the player's waiting contracts (<see cref="FacilityTruckYard.AdoptBackendShipments"/>), and once
        /// signed in the demo trucks left over go, so the player's yard never shows a made-up delivery; signed out the visitors
        /// go. One flag check per frame; work only when it was raised.
        /// </summary>
        void AdoptOnSessionChange()
        {
            if (!_session.Consume())
                return;
            _yard.AdoptBackendShipments();
            if (!(_yard.ShipmentSource is FacilityContractShipmentSource contracts))
                return;
            if (contracts.UsesFallback)
            {
                _yard.RemoveVisitors();
                _yard.RemoveHomeTrucks();
                _homeKnown = false;
            }
            else
                _yard.RemoveDemoTrucks();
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
                Mathf.Max(1, palletsPerTruck),
                Seconds(pickSeconds),
                Seconds(carrySeconds),
                Seconds(dropSeconds),
                Seconds(arrivalGapSeconds),
                Speed(forwardSpeed),
                Speed(reverseSpeed),
                readySeconds: ReadySecondsFor(Seconds(carrySeconds)));
            var size = float.IsNaN(cellSize) || float.IsInfinity(cellSize) || cellSize <= 0f ? FacilityPlotLayout.DefaultCellSize : cellSize;
            var layout = new FacilityPlotLayout(plotOrigin, size);
            _routes = layout.Origin == FacilityPlotLayout.DefaultOrigin && layout.CellSize == FacilityPlotLayout.DefaultCellSize
                ? null
                : new FacilityYardRoutes(layout, timings.ForwardSpeed, timings.ReverseSpeed);
            _yard = new FacilityTruckYard(timings, new FacilityContractShipmentSource(), DemoRampCount, _routes);
            _routes = _yard.Routes;
            _yard.TruckDeparted += OnTruckDeparted;
            _errands = new FacilityPalletErrands(timings);
            _yard.ForkliftAway = _errands.IsOut;
            var interval = Mathf.Max(FacilityContractRefresh.DefaultMinGapSeconds, Seconds(refreshSeconds));
            _refresh = new FacilityContractRefresh(interval, FacilityContractRefresh.DefaultMinGapSeconds, RefreshContractReads);

        }

        /// <summary>A loaded truck waits for the forklift to drive back in and the door to come down behind it.</summary>
        internal static float ReadySecondsFor(float carrySeconds) => carrySeconds + FacilityDockDoor.RollSeconds + 0.3f;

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

                // The pallet an errand leaves on each dock.
                if (forklift.Pallet != null)
                {
                    _standing = new GameObject[_forklifts.Length];
                    for (var i = 0; i < _standing.Length; i++)
                    {
                        _standing[i] = Instantiate(forklift.Pallet, parent);
                        _standing[i].name = "StandingPallet " + (i + 1);
                        _standing[i].transform.position = _routes.ForkliftStage(i) + forklift.SetDownOffset;
                        _standing[i].SetActive(false);
                    }
                }
            }
        }

        /// <summary>Shows the yard: each active truck driven to its pose (<see cref="FacilityTruckView.Drive"/>, which adds the visual motion polish), each forklift at its ramp.</summary>
        void Apply(float deltaSeconds)
        {
            ApplySlotMarkings();
            if (_trucks != null)
            {
                for (var i = 0; i < _trucks.Length; i++)
                {
                    var show = _yard.IsTruckActive(i);
                    var appeared = show && !_truckShown[i];
                    if (show != _truckShown[i])
                    {
                        _trucks[i].gameObject.SetActive(show);
                        _truckShown[i] = show;
                        if (appeared)
                            Paint(i);
                    }

                    if (show)
                    {
                        _yard.TruckPose(i, out var position, out var heading, out var cabHeading);
                        _trucks[i].Drive(position, FacilityTruckRoute.TruckRotation(heading), FacilityTruckView.ArticulationDegrees(heading, cabHeading), deltaSeconds, appeared);
                        _trucks[i].ShowHeadlights(_yard.TruckLightsOn(i), deltaSeconds, appeared);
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

                    if (show && _errands.IsOut(r))
                    {
                        _errands.Pose(r, out var state, out var progress);
                        _forklifts[r].ApplyErrand(state, progress, _routes.ForkliftPickup(r), _routes.ForkliftStage(r));
                    }
                    else if (show)
                    {
                        _forklifts[r].Apply(_yard.RampForklift(r), _routes.ForkliftPickup(r), _routes.ForkliftDrop(r));
                    }

                    var stands = show && _errands.PalletStands(r);
                    if (_standing != null && _standing[r].activeSelf != stands)
                        _standing[r].SetActive(stands);
                }
            }
        }

        /// <summary>The player's trucks wear their own paint and rims; a visitor others, so it is not taken for a delivery.</summary>
        void Paint(int index)
        {
            var visitor = _yard.IsVisitor(index);
            var odd = _yard.TruckSlot(index) & 1;
            if (visitor)
                _trucks[index].SetCabPaint(odd == 0 ? FacilityYardDecor.PaintGreen : FacilityYardDecor.PaintBlue);
            else
                _trucks[index].ClearCabPaint();
            _trucks[index].SetRims(visitor ? 1 + odd : 0);
        }

        /// <summary>Where yard truck <paramref name="index"/> stands now and where its cab points.</summary>
        internal void Pose(int index, out Vector3 position, out Vector3 heading)
        {
            EnsureYard();
            _yard.TruckPose(index, out position, out heading);
        }

        // ----- Per-ramp data (the ramp gauges) -----

        /// <summary>Ramps shown with a gauge: the yard's active ramps (the read's usable ramps, 2 before a read).</summary>
        public int RampCount => Yard.RampCount;

        /// <summary>
        /// Ramp <paramref name="index"/> (0-based) for its gauge above the door: its stable number (1-based, the dock slot),
        /// its door in the world, whether a truck stands at it or is backing onto it, the docked truck's load 0..1, and
        /// whether that truck is still backing on. False outside 0..<see cref="RampCount"/>−1. Does not allocate.
        /// </summary>
        public bool TryGetRamp(int index, out FacilityRampInfo ramp)
        {
            var yard = Yard;
            if (index < 0 || index >= yard.RampCount)
            {
                ramp = default;
                return false;
            }

            var state = yard.RampState(index);
            ramp = new FacilityRampInfo(
                index + 1,
                _routes.Door(index),
                state == FacilityDockState.Docked || state == FacilityDockState.Arriving,
                state == FacilityDockState.Docked ? Mathf.Clamp01(yard.RampLoadProgress(index)) : 0f,
                state == FacilityDockState.Arriving,
                yard.IsHomeAt(index));
            return true;
        }

        static float Seconds(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? FacilityLoopTimings.MinSeconds
                : Mathf.Max(FacilityLoopTimings.MinSeconds, value);
        }

        static float Speed(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? FacilityLoopTimings.MinSpeed
                : Mathf.Max(FacilityLoopTimings.MinSpeed, value);
        }

        void OnValidate()
        {
            palletsPerTruck = Mathf.Max(1, palletsPerTruck);
            freeSeconds = Seconds(freeSeconds);
            pickSeconds = Seconds(pickSeconds);
            carrySeconds = Seconds(carrySeconds);
            dropSeconds = Seconds(dropSeconds);
            arrivalGapSeconds = Seconds(arrivalGapSeconds);
            forwardSpeed = Speed(forwardSpeed);
            reverseSpeed = Speed(reverseSpeed);
            refreshSeconds = Mathf.Max(FacilityContractRefresh.DefaultMinGapSeconds, Seconds(refreshSeconds));
            cellSize = cellSize > 0f ? cellSize : FacilityPlotLayout.DefaultCellSize;
        }
    }
}
