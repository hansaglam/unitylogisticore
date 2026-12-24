using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>What a parked decor vehicle is.</summary>
    public enum FacilityDecorVehicleKind
    {
        /// <summary>A cab with its trailer.</summary>
        Truck = 0,

        /// <summary>A lone trailer standing on its legs.</summary>
        Trailer = 1,

        /// <summary>A delivery van (13 December).</summary>
        Van = 2
    }

    /// <summary>A decorative vehicle parked "by another company": a whole truck, a lone trailer or a van. No logic.</summary>
    public readonly struct FacilityDecorVehicle
    {
        public FacilityDecorVehicle(Vector2 root, bool hasCab, int livery)
            : this(root, hasCab ? FacilityDecorVehicleKind.Truck : FacilityDecorVehicleKind.Trailer, livery, false)
        {
        }

        public FacilityDecorVehicle(Vector2 root, FacilityDecorVehicleKind kind, int livery, bool curtain)
        {
            Root = root;
            Kind = kind;
            Livery = livery;
            Curtain = curtain && kind != FacilityDecorVehicleKind.Van;
        }

        /// <summary>Yard position of the vehicle's root (the trailer's centre, as for the yard's trucks, or the van's centre); the front points south.</summary>
        public Vector2 Root { get; }

        public FacilityDecorVehicleKind Kind { get; }

        /// <summary>True for a cab with its trailer; false for a lone trailer or a van.</summary>
        public bool HasCab => Kind == FacilityDecorVehicleKind.Truck;

        /// <summary>True when the trailer is curtain-sided (the CurtainTrailer model slot) instead of a box trailer.</summary>
        public bool Curtain { get; }

        /// <summary>Colour pair index, 0..<see cref="FacilityYardDecor.LiveryCount"/>−1 (cab or van colour and trailer colour).</summary>
        public int Livery { get; }

        /// <summary>The footprint: a whole truck as the yard's trucks have it, the trailer alone, or the van.</summary>
        public FacilityYardBox Box
        {
            get
            {
                switch (Kind)
                {
                    case FacilityDecorVehicleKind.Truck:
                        return FacilityYardBox.Truck(Root, Vector2.up);
                    case FacilityDecorVehicleKind.Van:
                        return new FacilityYardBox(Root, Vector2.up, FacilityYardDecor.VanHalfLength, FacilityYardDecor.VanHalfWidth);
                    default:
                        return new FacilityYardBox(Root, Vector2.up, FacilityYardDecor.TrailerHalfLength, FacilityYardRoutes.HalfWidth);
                }
            }
        }
    }

    /// <summary>A stack of loaded pallets: its centre in the yard and how many pallets high.</summary>
    public readonly struct FacilityPalletStack
    {
        public FacilityPalletStack(Vector2 center, int layers)
        {
            Center = center;
            Layers = layers;
        }

        public Vector2 Center { get; }
        public int Layers { get; }

        public FacilityYardBox Box => new FacilityYardBox(Center, Vector2.right, FacilityYardDecor.PalletHalfSize, FacilityYardDecor.PalletHalfSize);
    }

    /// <summary>A 20-foot container of the east margin: its centre in the yard, its place in the stack (0 on the ground) and its colour.</summary>
    public readonly struct FacilityDecorContainer
    {
        public FacilityDecorContainer(Vector2 center, int level, int livery)
        {
            Center = center;
            Level = level;
            Livery = livery;
        }

        public Vector2 Center { get; }
        public int Level { get; }

        /// <summary>Colour index, 0..<see cref="FacilityYardDecor.ContainerColors"/>−1.</summary>
        public int Livery { get; }

        /// <summary>The footprint: its long side runs east–west.</summary>
        public FacilityYardBox Box => new FacilityYardBox(Center, Vector2.right, FacilityYardDecor.ContainerLength * 0.5f, FacilityYardDecor.ContainerWidth * 0.5f);
    }

    /// <summary>The low-poly tree shapes (each its own model slot).</summary>
    public enum FacilityTreeKind
    {
        Round = 0,
        Conifer = 1,
        Poplar = 2
    }

    /// <summary>A tree outside the plot: where, how big, which low-poly shape and which of the two greens.</summary>
    public readonly struct FacilityDecorTree
    {
        public FacilityDecorTree(Vector2 position, float scale, bool conifer, bool dark)
            : this(position, scale, conifer ? FacilityTreeKind.Conifer : FacilityTreeKind.Round, dark)
        {
        }

        public FacilityDecorTree(Vector2 position, float scale, FacilityTreeKind kind, bool dark)
        {
            Position = position;
            Scale = scale;
            Kind = kind;
            Dark = dark;
        }

        public Vector2 Position { get; }
        public float Scale { get; }
        public FacilityTreeKind Kind { get; }
        public bool Conifer => Kind == FacilityTreeKind.Conifer;
        public bool Dark { get; }

        /// <summary>The model slot of this tree's shape.</summary>
        public string Slot
        {
            get
            {
                switch (Kind)
                {
                    case FacilityTreeKind.Conifer: return FacilityModelKit.TreeConifer;
                    case FacilityTreeKind.Poplar: return FacilityModelKit.TreePoplar;
                    default: return FacilityModelKit.TreeRound;
                }
            }
        }
    }

    /// <summary>
    /// The facility's decor, in yard metres (x east, y south from the plot's north-west corner): a white-lined parking
    /// lot in the west yard with trucks and trailers "from other companies", pallet stacks, containers and empty trailers
    /// in the east margin, the loops the yard workers walk, the gate guard's spot and tree clusters outside the fence. All of it stays off the trucks' ground (the zones
    /// of <see cref="FacilityYardRoutes"/>: waiting places, bays, lanes, the main road), off the building, its wings,
    /// ramps and the cold room's place, and inside the plot (trees outside it); the traffic tests check every truck path
    /// against it. FACILITY_CONTRACT §0.3 leaves the west yard (cells x 1..12, y 1..10), the strip north of the wings and
    /// the east margin to decor.
    /// <para>
    /// Static data; the editor's FacilitySceneSetup builds the static decor from it (batched) and
    /// <see cref="FacilityWorkers"/> walks the workers along <see cref="WorkerLoop"/>.
    /// </para>
    /// </summary>
    public static class FacilityYardDecor
    {
        public const float TrailerHalfLength = 6f;
        public const float PalletHalfSize = 0.6f;
        public const float PalletLayerHeight = 1f;

        /// <summary>Cab (or van) and trailer colour pairs for the parked vehicles.</summary>
        /// <summary>Paints of the trucks that are not the player's: the parked ones and the visitors of a quiet yard.</summary>
        public static readonly Color PaintBlue = new Color(0.18f, 0.34f, 0.66f);
        public static readonly Color PaintGreen = new Color(0.22f, 0.48f, 0.30f);

        public const int LiveryCount = 5;

        /// <summary>A parked van's footprint half size: 5.6 m long, 2.1 m wide (<see cref="FacilityModelKit.VanSize"/>).</summary>
        public const float VanHalfLength = 2.8f;
        public const float VanHalfWidth = 1.05f;

        /// <summary>The parking lot: places 4 m wide between white lines, from <see cref="LotWest"/> east.</summary>
        public const float LotWest = 4f;
        public const float LotPlaceWidth = 4f;
        public const int LotPlaces = 5;
        public const float LotNorth = 3f;
        public const float LotSouth = 19.5f;

        /// <summary>Where a parked vehicle's trailer rear stands, just inside the lot's back line.</summary>
        public const float LotRearY = LotNorth + 0.6f;

        /// <summary>A 20-foot container, metres.</summary>
        public const float ContainerLength = 6.06f;
        public const float ContainerWidth = 2.44f;
        public const float ContainerHeight = 2.6f;
        public const int ContainerColors = 3;

        /// <summary>A walking worker's footprint half size, for the clearance checks.</summary>
        public const float WorkerHalfSize = 0.35f;

        public const float WorkerSpeed = 1.2f;

        static readonly FacilityDecorVehicle[] Vehicles =
        {
            new FacilityDecorVehicle(LotRoot(0), FacilityDecorVehicleKind.Truck, 0, false),
            new FacilityDecorVehicle(LotRoot(1), FacilityDecorVehicleKind.Trailer, 1, true),
            new FacilityDecorVehicle(LotRoot(2), FacilityDecorVehicleKind.Truck, 2, true),
            new FacilityDecorVehicle(LotRoot(4), FacilityDecorVehicleKind.Truck, 3, false),
            // A courier's van in the free place, in front of the pallets at its back.
            new FacilityDecorVehicle(new Vector2(LotPlaceX(3), VanRootY), FacilityDecorVehicleKind.Van, 4, false)
        };

        /// <summary>The van's centre: its rear 1.8 m clear of the pallets at the back of lot place 3.</summary>
        const float VanRootY = 8.4f + VanHalfLength;

        static readonly FacilityPalletStack[] Pallets =
        {
            // The free lot place, at its back.
            new FacilityPalletStack(new Vector2(17.2f, 4.6f), 2),
            new FacilityPalletStack(new Vector2(18.6f, 4.6f), 3),
            new FacilityPalletStack(new Vector2(17.2f, 6.0f), 1),
            // Before the cold room's place, against the building's front.
            new FacilityPalletStack(new Vector2(28.0f, 17.2f), 2),
            new FacilityPalletStack(new Vector2(29.4f, 17.2f), 1),
            new FacilityPalletStack(new Vector2(31.6f, 17.2f), 3),
            // The east margin, north of the containers.
            new FacilityPalletStack(new Vector2(83.2f, 1.3f), 3),
            new FacilityPalletStack(new Vector2(84.6f, 1.3f), 2),
            new FacilityPalletStack(new Vector2(86.0f, 1.3f), 1),
            new FacilityPalletStack(new Vector2(87.4f, 1.3f), 2)
        };

        /// <summary>
        /// Containers in the east margin's north end, the higher stack behind the lower one as the camera sees them. No
        /// truck claims this ground, and what they hide lies north-east of the plot, never a lane.
        /// </summary>
        static readonly FacilityDecorContainer[] Containers =
        {
            new FacilityDecorContainer(new Vector2(88f, 3.9f), 0, 0),
            new FacilityDecorContainer(new Vector2(88f, 3.9f), 1, 2),
            new FacilityDecorContainer(new Vector2(88f, 6.9f), 0, 1)
        };

        /// <summary>Empty flatbed trailers parked south of the containers, their fronts to the south: the trailers' centres.</summary>
        static readonly Vector2[] EmptyTrailers =
        {
            new Vector2(86.9f, 15.6f),
            new Vector2(90f, 15.6f)
        };

        static readonly Vector2[][] Loops =
        {
            // Around the parking lot.
            new[] { new Vector2(2.6f, 1.5f), new Vector2(25.2f, 1.5f), new Vector2(25.2f, 20.6f), new Vector2(2.6f, 20.6f) },
            // Before the cold room's place, up to the building's corner: farther on a tipped pallet may lie
            // (FacilityMomentView.PalletSpot).
            new[] { new Vector2(26.6f, 19.3f), new Vector2(34.6f, 19.3f), new Vector2(34.6f, 20.9f), new Vector2(26.6f, 20.9f) },
            // North of the wings.
            new[] { new Vector2(60.0f, 3.0f), new Vector2(81.2f, 3.0f), new Vector2(81.2f, 4.8f), new Vector2(60.0f, 4.8f) },
            // Along the containers and the empty trailers in the east margin.
            new[] { new Vector2(82.7f, 3.4f), new Vector2(84.4f, 3.4f), new Vector2(84.4f, 20.4f), new Vector2(82.7f, 20.4f) }
        };

        /// <summary>
        /// Which loop each walking worker follows, and where on it (0..1 of its length) the worker starts. The order is
        /// the order they appear in as staff is hired (<see cref="FacilityWorkers.VisibleFor"/>): the first walks the
        /// building's front, in the start view; walkers sharing a loop start apart on it.
        /// </summary>
        static readonly int[] WorkerLoops = { 1, 0, 2, 3, 0, 1, 2, 3 };
        static readonly float[] WorkerPhases = { 0.3f, 0f, 0.7f, 0.1f, 0.5f, 0.8f, 0.2f, 0.6f };

        /// <summary>Tree clusters outside the fence: centre (x, y) and radius in yard metres, and how many trees.</summary>
        static readonly Vector4[] Clusters =
        {
            new Vector4(8f, -9f, 5f, 5f),
            new Vector4(30f, -14f, 7f, 7f),
            new Vector4(55f, -8f, 5f, 4f),
            new Vector4(78f, -12f, 6f, 6f),
            new Vector4(101f, -6f, 5f, 4f),
            new Vector4(104f, 14f, 6f, 5f),
            new Vector4(108f, 36f, 5f, 4f),
            // Between the neighbours' depots (FacilitySurroundings), south of the side street and west of the main road.
            new Vector4(8f, 67f, 5f, 5f),
            new Vector4(26f, 68f, 6f, 6f),
            new Vector4(42f, 66f, 4.2f, 5f),
            new Vector4(66f, 88f, 5f, 4f),
            new Vector4(100f, 90f, 6f, 5f),
            new Vector4(-31f, -25f, 4f, 3f),
            new Vector4(-32f, 57f, 4f, 3f),
            new Vector4(44f, 84f, 5f, 4f)
        };

        static FacilityDecorTree[] _trees;

        public static int VehicleCount => Vehicles.Length;
        public static FacilityDecorVehicle Vehicle(int index) => Vehicles[index];

        public static int PalletStackCount => Pallets.Length;
        public static FacilityPalletStack PalletStack(int index) => Pallets[index];

        public static int ContainerCount => Containers.Length;
        public static FacilityDecorContainer Container(int index) => Containers[index];

        public static int EmptyTrailerCount => EmptyTrailers.Length;
        public static Vector2 EmptyTrailer(int index) => EmptyTrailers[index];

        /// <summary>The footprint of an empty trailer standing at <paramref name="root"/>.</summary>
        public static FacilityYardBox EmptyTrailerBox(Vector2 root) => new FacilityYardBox(root, Vector2.up, TrailerHalfLength, FacilityYardRoutes.HalfWidth);

        public static int LoopCount => Loops.Length;

        /// <summary>The closed walking loop <paramref name="index"/>: corners in order; the last joins the first.</summary>
        public static Vector2[] WorkerLoop(int index) => Loops[index];

        public static int WorkerCount => WorkerLoops.Length;
        public static int WorkerLoopOf(int worker) => WorkerLoops[worker];
        public static float WorkerPhase(int worker) => WorkerPhases[worker];

        /// <summary>The gate guard's spot, beside the booth inside the gate.</summary>
        public static Vector2 GuardSpot(float cellSize)
        {
            var booth = FacilityYardScenery.Box(FacilityYardScenery.BoothIndex, cellSize);
            return new Vector2(booth.Center.x + booth.HalfExtents.x + 0.5f, booth.Center.y);
        }

        /// <summary>The white lines of the parking lot: x of each line between places.</summary>
        public static float LotLineX(int index) => LotWest + LotPlaceWidth * index;

        /// <summary>Centre x of lot place <paramref name="place"/> (0 westmost).</summary>
        public static float LotPlaceX(int place) => LotWest + LotPlaceWidth * (place + 0.5f);

        static Vector2 LotRoot(int place)
        {
            return new Vector2(LotPlaceX(place), LotRearY + FacilityYardRoutes.RearOverhang);
        }

        public static int TreeCount => Trees().Length;
        public static FacilityDecorTree Tree(int index) => Trees()[index];

        /// <summary>The trees, laid out once: each cluster as a sunflower spiral with a deterministic jitter.</summary>
        static FacilityDecorTree[] Trees()
        {
            if (_trees != null)
                return _trees;

            var count = 0;
            for (var c = 0; c < Clusters.Length; c++)
                count += (int)Clusters[c].w;

            var trees = new FacilityDecorTree[count];
            var n = 0;
            for (var c = 0; c < Clusters.Length; c++)
            {
                var cluster = Clusters[c];
                var size = (int)cluster.w;
                for (var i = 0; i < size; i++)
                {
                    var angle = i * 2.39996f + c * 1.3f;
                    var r = cluster.z * Mathf.Sqrt((i + 0.5f) / size);
                    var jitter = Hash(c * 31 + i);
                    var position = new Vector2(cluster.x + Mathf.Cos(angle) * r, cluster.y + Mathf.Sin(angle) * r);
                    trees[n++] = new FacilityDecorTree(position, 0.8f + 0.5f * jitter, TreeKindOf(c, i), (i & 1) == 1);
                }
            }

            _trees = trees;
            return trees;
        }

        /// <summary>
        /// Which shape tree <paramref name="index"/> of cluster <paramref name="cluster"/> takes: every third a conifer (as
        /// before), the rest mostly round with a poplar here and there.
        /// </summary>
        static FacilityTreeKind TreeKindOf(int cluster, int index)
        {
            if ((cluster + index) % 3 == 0)
                return FacilityTreeKind.Conifer;
            return (cluster * 7 + index) % 4 == 1 ? FacilityTreeKind.Poplar : FacilityTreeKind.Round;
        }

        /// <summary>A repeatable 0..1 value for an integer.</summary>
        static float Hash(int value)
        {
            unchecked
            {
                var h = (uint)value * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
