using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>One truck move: its path, the zones it claims, and the places it leaves and reaches (-1 off site).</summary>
    public sealed class FacilityYardMove
    {
        public FacilityYardMove(FacilityYardPath path, FacilityYardClaim claim, int fromPlace, int toPlace)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Claim = claim ?? throw new ArgumentNullException(nameof(claim));
            FromPlace = fromPlace;
            ToPlace = toPlace;
        }

        public FacilityYardPath Path { get; }
        public FacilityYardClaim Claim { get; }
        public int FromPlace { get; }
        public int ToPlace { get; }
        public float Duration => Path.Duration;
    }

    /// <summary>
    /// The truck moves of the v3.1 yard (FACILITY_CONTRACT §0.3), built once from the plot layout. Trucks come down the
    /// main road outside the gate, turn in on the entry lane and drive east; they back into a waiting place or a bay with
    /// a dock swing (<see cref="FacilitySwing"/>); from a waiting place they swing out forward onto the entry lane and
    /// drive on to a bay; loaded, they swing out forward onto the exit lane, drive west through the gate and leave down
    /// the main road. Parked trucks stand with the cab south and the trailer's rear at the back of their place.
    /// <para>
    /// Places: waiting place <c>s</c> (0-based, 0 = slot 1 next to the ramps) is place <c>s</c>; bay <c>r</c> (0 = dock
    /// slot 1) is place <see cref="FacilityV3Layout.MaxRamps"/> + r. Each move carries the zones it claims
    /// (<see cref="FacilityYardZones"/>) and each place the zones a truck parked there claims, so the yard
    /// (<see cref="FacilityTruckYard"/>) can start a move only when nothing else is in its way.
    /// </para>
    /// Yard space is metres, x east and y south from the plot's north-west corner; <see cref="ToWorld"/> maps it onto the
    /// facility world through the plot layout. Presentation only; sampling does not allocate.
    /// </summary>
    public sealed class FacilityYardRoutes
    {
        /// <summary>Distance from the truck root to the trailer's rear.</summary>
        public const float RearOverhang = 6f;

        /// <summary>Distance from the truck root to the front of the cab.</summary>
        public const float FrontOverhang = 8.8f;

        /// <summary>Half the truck's width: a 2.55 m truck plus a little.</summary>
        public const float HalfWidth = 1.3f;

        /// <summary>Farthest corner of the truck from its root.</summary>
        public const float CornerReach = 8.9f;

        /// <summary>Gap between a parked trailer's rear and the back of its place (the ramp edge at a bay).</summary>
        public const float DockGap = 0.1f;

        public const float DefaultForwardSpeed = 9f;
        public const float DefaultReverseSpeed = 3.2f;

        /// <summary>The main road's centre line, this far west of the plot's west edge.</summary>
        public const float RoadOffset = 8f;

        /// <summary>
        /// The trucks' line on the main road, this far west of the plot's west edge: the middle of the southbound lane, on
        /// the right as traffic drives (24 December; before, the road lay 2 m farther west with the trucks on its centre line).
        /// </summary>
        public const float TruckLaneOffset = 10f;

        /// <summary>The middle of the northbound lane, where the passing cars drive (<see cref="FacilityRoadTraffic"/>).</summary>
        public const float CarLaneOffset = 6f;

        /// <summary>Half the main road's width (one lane each way).</summary>
        public const float RoadHalfWidth = 4f;

        /// <summary>Radius of the turns between the main road and the lanes at the gate.</summary>
        public const float GateTurnRadius = TruckLaneOffset;

        /// <summary>Where trucks appear, north of the plot on the main road, and vanish, south of it.</summary>
        public const float SpawnNorth = 30f;
        public const float DespawnSouth = 36f;

        /// <summary>
        /// The painted turning area at the lanes' east end: a half circle of this radius that joins the two edge lines. Its
        /// centre (<see cref="TurnX"/>) lies past the reach of the trucks backing onto the active ramps.
        /// </summary>
        public const float TurnRadius = 4f;

        /// <summary>The turning area's centre with up to <see cref="NearTurnRamps"/> ramps, and with more.</summary>
        public const float NearTurnX = 74f;
        public const float FarTurnX = 86f;
        public const int NearTurnRamps = 3;

        /// <summary>Half the width of a parked truck's zone: the truck plus its claim margin.</summary>
        public const float PlaceZoneHalfWidth = 1.45f;

        /// <summary>Footprints marked per second of a move when its claim is built.</summary>
        public const float ClaimSamplesPerSecond = 160f;

        /// <summary>Margin added around a truck's footprint when marking its claim.</summary>
        public const float ClaimInflate = 0.1f;

        public const int MaxRamps = FacilityV3Layout.MaxRamps;
        public const int PlaceCount = MaxRamps * 2;

        /// <summary>
        /// Waiting places a visitor uses, from the ramps outwards: all but the one next to the gate, so the gate stays in clear
        /// view.
        /// </summary>
        public const int VisitorPlaces = MaxRamps - 1;

        /// <summary>
        /// How far behind the dock's edge the forklift stops to leave a pallet on the dock, metres: the pallet then stands
        /// clear of the dock leveler.
        /// </summary>
        public const float StageBehindEdge = 2.9f;

        // Dock swing shapes for the v3.1 layout (see FacilitySwing): rear offset on the lane, end offset, then the
        // rear-y, rear-x and turn exponents. Solved for at least 0.3 m clearance to neighbouring parked trucks.
        static readonly float[] BackInShape = { -5.8089f, 0.7531f, 2.1606f, 1.6704f, 0.4896f };
        static readonly float[] BackInGateSideShape = { -4.7141f, 0.8284f, 2.1501f, 1.6223f, 0.4785f };
        static readonly float[] DepartShape = { -5.9133f, 3.9854f, 1.3581f, 0.9577f, 0.8545f };

        readonly FacilityYardMove[] _arrive = new FacilityYardMove[PlaceCount];
        readonly FacilityYardMove[] _waitToBay = new FacilityYardMove[MaxRamps * MaxRamps];
        readonly FacilityYardMove[] _departure = new FacilityYardMove[MaxRamps];
        readonly FacilityYardMove[] _waitDeparture = new FacilityYardMove[VisitorPlaces];
        readonly ulong[][] _parkedClaims = new ulong[PlaceCount][];
        readonly Vector2[] _parked = new Vector2[PlaceCount];
        readonly Vector3[] _forkliftDrop = new Vector3[MaxRamps];
        readonly Vector3[] _forkliftPickup = new Vector3[MaxRamps];
        readonly Vector3[] _forkliftStage = new Vector3[MaxRamps];
        readonly Vector3[] _doors = new Vector3[MaxRamps];

        public FacilityYardRoutes(FacilityPlotLayout layout, float forwardSpeed = DefaultForwardSpeed, float reverseSpeed = DefaultReverseSpeed)
        {
            if (!(forwardSpeed > 0f) || float.IsInfinity(forwardSpeed))
                throw new ArgumentOutOfRangeException(nameof(forwardSpeed));
            if (!(reverseSpeed > 0f) || float.IsInfinity(reverseSpeed))
                throw new ArgumentOutOfRangeException(nameof(reverseSpeed));

            Layout = layout;
            ForwardSpeed = forwardSpeed;
            ReverseSpeed = reverseSpeed;
            var c = layout.CellSize;
            PlotWidth = FacilityV3Layout.GridWidth * c;
            PlotHeight = FacilityV3Layout.GridHeight * c;
            EntryLaneY = (FacilityV3Layout.EntryLane.Y + FacilityV3Layout.EntryLane.H * 0.5f) * c;
            ExitLaneY = (FacilityV3Layout.ExitLane.Y + FacilityV3Layout.ExitLane.H * 0.5f) * c;
            GateX = FacilityV3Layout.Gate.X * c;
            RoadX = GateX - RoadOffset;
            TruckLaneX = GateX - TruckLaneOffset;
            CarLaneX = GateX - CarLaneOffset;

            Zones = BuildZones(c);

            for (var place = 0; place < PlaceCount; place++)
            {
                var rect = PlaceRect(place);
                _parked[place] = new Vector2((rect.X + rect.W * 0.5f) * c, rect.Y * c + DockGap + RearOverhang);
                var bits = Zones.NewBits();
                Zones.Mark(FacilityYardBox.Truck(_parked[place], Vector2.up, ClaimInflate), bits);
                _parkedClaims[place] = bits;
            }

            for (var r = 0; r < MaxRamps; r++)
            {
                var ramp = FacilityV3Layout.Ramp(r + 1);
                var x = (ramp.X + ramp.W * 0.5f) * c;
                var face = ramp.Y * c;
                var edge = ramp.YMax * c;
                _doors[r] = ToWorld(new Vector2(x, face + FacilityStructureModels.GaugeAnchorOut), FacilityStructureModels.GaugeAnchorHeight);
                _forkliftDrop[r] = ToWorld(new Vector2(x, edge - 0.5f), FacilityStructureModels.DockHeight);
                _forkliftPickup[r] = ToWorld(new Vector2(x, edge - 6.5f), FacilityStructureModels.DockHeight);
                _forkliftStage[r] = ToWorld(new Vector2(x, edge - StageBehindEdge), FacilityStructureModels.DockHeight);
            }

            for (var place = 0; place < PlaceCount; place++)
                _arrive[place] = Move(ArrivePath(place), -1, place);

            for (var s = 0; s < MaxRamps; s++)
            {
                for (var r = 0; r < MaxRamps; r++)
                    _waitToBay[s * MaxRamps + r] = Move(WaitingToBayPath(s, r), s, BayPlace(r));
            }

            for (var r = 0; r < MaxRamps; r++)
                _departure[r] = Move(DeparturePath(BayPlace(r)), BayPlace(r), -1);

            for (var s = 0; s < VisitorPlaces; s++)
                _waitDeparture[s] = Move(DeparturePath(WaitingPlace(s)), WaitingPlace(s), -1);
        }

        public FacilityPlotLayout Layout { get; }

        public float ForwardSpeed { get; }
        public float ReverseSpeed { get; }

        /// <summary>Plot size in yard metres.</summary>
        public float PlotWidth { get; }
        public float PlotHeight { get; }

        /// <summary>Yard y of the entry lane's and the exit lane's centre lines.</summary>
        public float EntryLaneY { get; }
        public float ExitLaneY { get; }

        /// <summary>Yard x of the gate (the plot's west edge) and of the main road's centre line.</summary>
        public float GateX { get; }
        public float RoadX { get; }

        /// <summary>Yard x of the trucks' (southbound) lane and of the cars' (northbound) lane on the main road.</summary>
        public float TruckLaneX { get; }
        public float CarLaneX { get; }

        /// <summary>Yard x of the turning area's centre for <paramref name="ramps"/> active ramps.</summary>
        public static float TurnX(int ramps) => ramps <= NearTurnRamps ? NearTurnX : FarTurnX;

        public FacilityYardZones Zones { get; }

        public static int WaitingPlace(int slot) => Mathf.Clamp(slot, 0, MaxRamps - 1);

        public static int BayPlace(int ramp) => MaxRamps + Mathf.Clamp(ramp, 0, MaxRamps - 1);

        public static bool IsBay(int place) => place >= MaxRamps && place < PlaceCount;

        /// <summary>The backend cells of a place: a waiting place or a bay.</summary>
        public static ClientFacilityRect PlaceRect(int place)
        {
            return IsBay(place) ? FacilityV3Layout.Bay(place - MaxRamps + 1) : FacilityV3Layout.Waiting(Mathf.Clamp(place, 0, MaxRamps - 1) + 1);
        }

        /// <summary>Yard position of a parked truck's root at <paramref name="place"/>; its cab points south.</summary>
        public Vector2 ParkedRoot(int place) => _parked[Mathf.Clamp(place, 0, PlaceCount - 1)];

        /// <summary>The zones a truck parked at <paramref name="place"/> claims.</summary>
        public ulong[] ParkedClaim(int place) => _parkedClaims[Mathf.Clamp(place, 0, PlaceCount - 1)];

        public FacilityYardMove ArriveAt(int place) => _arrive[Mathf.Clamp(place, 0, PlaceCount - 1)];

        public FacilityYardMove GateToBay(int ramp) => _arrive[BayPlace(ramp)];

        public FacilityYardMove GateToWaiting(int slot) => _arrive[WaitingPlace(slot)];

        public FacilityYardMove WaitingToBay(int slot, int ramp)
        {
            return _waitToBay[Mathf.Clamp(slot, 0, MaxRamps - 1) * MaxRamps + Mathf.Clamp(ramp, 0, MaxRamps - 1)];
        }

        public FacilityYardMove Departure(int ramp) => _departure[Mathf.Clamp(ramp, 0, MaxRamps - 1)];

        /// <summary>A visitor's way off the site from waiting place <paramref name="slot"/> (0-based, below <see cref="VisitorPlaces"/>).</summary>
        public FacilityYardMove WaitingDeparture(int slot) => _waitDeparture[Mathf.Clamp(slot, 0, VisitorPlaces - 1)];

        /// <summary>World position of a truck docked at <paramref name="ramp"/> (0-based).</summary>
        public Vector3 Docked(int ramp) => ToWorld(ParkedRoot(BayPlace(ramp)));

        /// <summary>World position of a truck at waiting place <paramref name="slot"/> (0-based).</summary>
        public Vector3 Waiting(int slot) => ToWorld(ParkedRoot(WaitingPlace(slot)));

        /// <summary>
        /// World position of ramp <paramref name="ramp"/>'s (0-based; dock slot ramp + 1) gauge anchor: exactly the top
        /// centre of that slot's roll-up door, as <see cref="FacilityStructureModels.BuildRamp"/> places it (x at the
        /// ramp's centre, y <see cref="FacilityStructureModels.DoorHeight"/> above the plot, z in the door's plane
        /// <see cref="FacilityStructureModels.DoorInset"/> out from the dock face). The same for the starter slots and the
        /// wing slots 3..5, whose dock face is the same line.
        /// </summary>
        public Vector3 Door(int ramp) => _doors[Mathf.Clamp(ramp, 0, MaxRamps - 1)];

        public Vector3 ForkliftPickup(int ramp) => _forkliftPickup[Mathf.Clamp(ramp, 0, MaxRamps - 1)];

        public Vector3 ForkliftDrop(int ramp) => _forkliftDrop[Mathf.Clamp(ramp, 0, MaxRamps - 1)];

        /// <summary>Where the forklift stops to leave a pallet on the dock (<see cref="FacilityPalletErrands"/>).</summary>
        public Vector3 ForkliftStage(int ramp) => _forkliftStage[Mathf.Clamp(ramp, 0, MaxRamps - 1)];

        /// <summary>A yard point on the ground of the facility world (height <paramref name="height"/> above the plot).</summary>
        public Vector3 ToWorld(Vector2 yard, float height = 0f)
        {
            var origin = Layout.Origin;
            return new Vector3(origin.x + yard.x, origin.y + height, origin.z - yard.y);
        }

        /// <summary>A yard direction as a world direction on the ground.</summary>
        public static Vector3 ToWorldDirection(Vector2 yard)
        {
            return new Vector3(yard.x, 0f, -yard.y);
        }

        public Vector2 ToYard(Vector3 world)
        {
            var origin = Layout.Origin;
            return new Vector2(world.x - origin.x, origin.z - world.z);
        }

        /// <summary>World pose of a move after <paramref name="seconds"/>, with the cab's own heading (articulation).</summary>
        public void Pose(FacilityYardMove move, float seconds, out Vector3 position, out Vector3 heading, out Vector3 cabHeading)
        {
            move.Path.SampleSeconds(seconds, out var root, out var yardHeading, out var yardCab);
            position = ToWorld(root);
            heading = ToWorldDirection(yardHeading);
            cabHeading = ToWorldDirection(yardCab);
        }

        /// <summary>World pose of a move after <paramref name="seconds"/>.</summary>
        public void Pose(FacilityYardMove move, float seconds, out Vector3 position, out Vector3 heading)
        {
            move.Path.SampleSeconds(seconds, out var root, out var yardHeading);
            position = ToWorld(root);
            heading = ToWorldDirection(yardHeading);
        }

        // ----- Paths -----

        float PlaceX(int place)
        {
            var rect = PlaceRect(place);
            return (rect.X + rect.W * 0.5f) * Layout.CellSize;
        }

        float ParkedRearY(int place)
        {
            return PlaceRect(place).Y * Layout.CellSize + DockGap;
        }

        FacilitySwing BackIn(int place)
        {
            // The westmost waiting place has the fence, not a truck, on its west side: its swing keeps the rear farther east.
            var shape = place == WaitingPlace(MaxRamps - 1) ? BackInGateSideShape : BackInShape;
            return Swing(PlaceX(place), EntryLaneY, ParkedRearY(place), 1, shape);
        }

        FacilitySwing DepartSwing(int place)
        {
            return Swing(PlaceX(place), ExitLaneY, ParkedRearY(place), -1, DepartShape);
        }

        static FacilitySwing Swing(float x, float laneY, float rearY, int direction, float[] shape)
        {
            return new FacilitySwing(x, laneY, rearY, direction, shape[0], shape[1], shape[2], shape[3], shape[4]);
        }

        FacilityYardPath.Builder Builder(Vector2 start)
        {
            return new FacilityYardPath.Builder(start, ForwardSpeed, ReverseSpeed);
        }

        /// <summary>Down the main road, left through the gate onto the entry lane, east, and back into the place.</summary>
        FacilityYardPath ArrivePath(int place)
        {
            var swing = BackIn(place);
            swing.Pose(0f, out var swingStart, out _);
            var turnStart = new Vector2(TruckLaneX, EntryLaneY - GateTurnRadius);
            var builder = Builder(new Vector2(TruckLaneX, -SpawnNorth))
                .LineTo(turnStart)
                .ArcAround(new Vector2(GateX, EntryLaneY - GateTurnRadius), -90f)
                .LineTo(swingStart)
                .Swing(swing, false);
            return builder.LineTo(ParkedRoot(place), reverse: true).Build();
        }

        /// <summary>Forward out of the waiting place onto the entry lane, east past the bay, and back into it.</summary>
        FacilityYardPath WaitingToBayPath(int slot, int ramp)
        {
            var from = WaitingPlace(slot);
            var to = BayPlace(ramp);
            var outSwing = BackIn(from);
            var inSwing = BackIn(to);
            outSwing.Pose(1f, out var outStart, out _);
            inSwing.Pose(0f, out var inStart, out _);
            return Builder(ParkedRoot(from))
                .LineTo(outStart)
                .Swing(outSwing, true)
                .LineTo(inStart)
                .Swing(inSwing, false)
                .LineTo(ParkedRoot(to), reverse: true)
                .Build();
        }

        /// <summary>Forward out of the bay or waiting place onto the exit lane heading west, out through the gate and down the main road.</summary>
        FacilityYardPath DeparturePath(int place)
        {
            var swing = DepartSwing(place);
            swing.Pose(1f, out var swingStart, out _);
            return Builder(ParkedRoot(place))
                .LineTo(swingStart)
                .Swing(swing, true)
                .LineTo(new Vector2(GateX, ExitLaneY))
                .ArcAround(new Vector2(GateX, ExitLaneY + GateTurnRadius), -90f)
                .LineTo(new Vector2(TruckLaneX, PlotHeight + DespawnSouth))
                .Build();
        }

        FacilityYardMove Move(FacilityYardPath path, int from, int to)
        {
            return new FacilityYardMove(path, FacilityYardClaim.Build(path, Zones, ClaimInflate, ClaimSamplesPerSecond), from, to);
        }

        /// <summary>
        /// Zones: the strip of waiting places and bays (a narrow zone per place, one per gap), the lanes in 2 m columns
        /// (entry lane, then exit lane down to the fence) from the main road to the east fence, and the main road north and
        /// south of the gate in 4 m squares.
        /// </summary>
        FacilityYardZones BuildZones(float c)
        {
            var zones = new FacilityYardZones();
            var stripTop = FacilityV3Layout.WaitingYard.Y * c;
            var stripBottom = FacilityV3Layout.EntryLane.Y * c;
            var stripEast = FacilityV3Layout.DockApron.XMax * c;
            var xs = new float[PlaceCount * 2 + 2];
            xs[0] = GateX;
            var n = 1;
            for (var i = MaxRamps - 1; i >= 0; i--)
                AddPlaceEdges(xs, ref n, PlaceX(WaitingPlace(i)));
            for (var r = 0; r < MaxRamps; r++)
                AddPlaceEdges(xs, ref n, PlaceX(BayPlace(r)));
            xs[n] = stripEast;
            zones.AddGrid(xs, new[] { stripTop, stripBottom });

            var west = TruckLaneX - 14f;
            var bandBottom = PlotHeight;
            zones.AddGrid(FacilityYardZones.Edges(west, PlotWidth, 2f), new[] { stripBottom, (FacilityV3Layout.ExitLane.Y) * c, bandBottom });
            zones.AddGrid(FacilityYardZones.Edges(west, GateX, 4f), FacilityYardZones.Edges(-SpawnNorth - CornerReach - 2f, stripBottom, 4f));
            zones.AddGrid(FacilityYardZones.Edges(west, GateX, 4f), FacilityYardZones.Edges(bandBottom, PlotHeight + DespawnSouth + CornerReach + 2f, 4f));
            return zones;
        }

        static void AddPlaceEdges(float[] xs, ref int n, float x)
        {
            xs[n++] = x - PlaceZoneHalfWidth;
            xs[n++] = x + PlaceZoneHalfWidth;
        }
    }
}
