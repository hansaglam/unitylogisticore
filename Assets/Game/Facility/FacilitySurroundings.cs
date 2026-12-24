using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>A neighbour's depot: its footprint in yard metres and how high its walls stand.</summary>
    public readonly struct FacilityDepot
    {
        public FacilityDepot(Vector2 min, Vector2 max, float eaves)
        {
            Min = min;
            Max = max;
            Eaves = eaves;
        }

        /// <summary>The footprint's north-west and south-east corners.</summary>
        public Vector2 Min { get; }
        public Vector2 Max { get; }

        /// <summary>Height of the walls; the low roof rises <see cref="FacilitySurroundings.DepotRoofRise"/> above it.</summary>
        public float Eaves { get; }

        public Vector2 Center => (Min + Max) * 0.5f;
        public Vector2 Size => Max - Min;
        public float Top => Eaves + FacilitySurroundings.DepotRoofRise;
        public FacilityYardBox Box => FacilityYardBox.Rect(Min, Max);
    }

    /// <summary>A street lamp: its post's foot and the arm that carries the lamp over the street, in yard metres.</summary>
    public readonly struct FacilityStreetLamp
    {
        public FacilityStreetLamp(Vector2 foot, Vector2 toStreet)
        {
            Foot = foot;
            ToStreet = toStreet;
        }

        public Vector2 Foot { get; }

        /// <summary>Which way the arm points: a unit vector along x or y.</summary>
        public Vector2 ToStreet { get; }

        /// <summary>The ground under the lamp, where its light falls.</summary>
        public Vector2 LightCenter => Foot + ToStreet * FacilitySurroundings.LampArm;
    }

    /// <summary>
    /// The quarter round the plot (24 December), in yard metres (x east, y south from the plot's north-west corner): a side
    /// street along the south fence that joins the main road, neighbours' depots across both streets, and street lamps. All
    /// of it is scenery: no truck drives there, nothing can be tapped, and it stays darker than the ramps. The camera looks
    /// north-east from above, so whatever stands south or west of the yard can hide the ground behind it: every piece stands
    /// far enough back to keep the lanes, the turning area and the main road in sight (<see cref="HiddenReach"/>). The
    /// editor's FacilitySceneSetup builds it as static, merged scenery.
    /// </summary>
    public static class FacilitySurroundings
    {
        /// <summary>The side street's north and south edge.</summary>
        public const float StreetNorth = 52f;
        public const float StreetSouth = 57f;

        /// <summary>Width of the footways along the side street.</summary>
        public const float FootwayWidth = 0.9f;

        public const float DepotRoofRise = 1.5f;

        public const float LampHeight = 6f;
        public const float LampArm = 2.2f;

        /// <summary>Size of a lamp's light on the ground.</summary>
        public const float LampLightSize = 11f;

        /// <summary>
        /// How far (metres along x and along y) a thing of height 1 hides the ground north-east of it from the Facility
        /// camera: a height of h hides h × this.
        /// </summary>
        public const float HiddenReach = 1f / 0.8165f;

        static readonly FacilityDepot[] Depots =
        {
            // Across the side street, south of the yard.
            new FacilityDepot(new Vector2(53f, 62.5f), new Vector2(75f, 73.5f), 5f),
            new FacilityDepot(new Vector2(87f, 63f), new Vector2(111f, 76f), 5.6f),
            // Across the main road, west of the gate.
            new FacilityDepot(new Vector2(-44f, 18f), new Vector2(-25f, 40f), 5.4f),
            new FacilityDepot(new Vector2(-42f, -16f), new Vector2(-25f, 4f), 4.8f)
        };

        /// <summary>The asphalt round the neighbours' depots: north-west and south-east corners.</summary>
        static readonly Vector4[] Yards =
        {
            new Vector4(48f, 59f, 79f, 82f),
            new Vector4(83f, 59f, 118f, 84f),
            new Vector4(-49f, 11f, -18f, 45f)
        };

        static readonly FacilityStreetLamp[] Lamps =
        {
            new FacilityStreetLamp(new Vector2(14f, StreetSouth + 0.6f), Vector2.down),
            new FacilityStreetLamp(new Vector2(34f, StreetSouth + 0.6f), Vector2.down),
            new FacilityStreetLamp(new Vector2(54f, StreetSouth + 0.6f), Vector2.down),
            new FacilityStreetLamp(new Vector2(74f, StreetSouth + 0.6f), Vector2.down),
            new FacilityStreetLamp(new Vector2(94f, StreetSouth + 0.6f), Vector2.down),
            new FacilityStreetLamp(new Vector2(-13.2f, -16f), Vector2.right),
            new FacilityStreetLamp(new Vector2(-13.2f, 4f), Vector2.right),
            new FacilityStreetLamp(new Vector2(-13.2f, 24f), Vector2.right)
        };

        public static int DepotCount => Depots.Length;
        public static FacilityDepot Depot(int index) => Depots[index];

        public static int YardCount => Yards.Length;

        /// <summary>A neighbour's yard: x and y of its north-west corner, then of its south-east corner.</summary>
        public static Vector4 Yard(int index) => Yards[index];

        public static int LampCount => Lamps.Length;
        public static FacilityStreetLamp Lamp(int index) => Lamps[index];

        /// <summary>True when yard point <paramref name="p"/> is on the side street or its footways, <paramref name="margin"/> metres round them.</summary>
        public static bool OnSideStreet(Vector2 p, float margin)
        {
            return p.y > StreetNorth - FootwayWidth - margin && p.y < StreetSouth + FootwayWidth + margin;
        }
    }
}
