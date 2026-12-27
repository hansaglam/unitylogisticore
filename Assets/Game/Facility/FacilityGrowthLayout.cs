using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Where the facility's growth stages stand (<see cref="FacilityGrowth"/>), in yard metres (x east, y south from the
    /// plot's north-west corner): on verges, along the fence, on the free paving west of the waiting yard and on the roof,
    /// never on a lane, a waiting place, a ramp place or a walkers' loop. The editor's FacilitySceneSetup builds them.
    /// </summary>
    public static class FacilityGrowthLayout
    {
        public const int Flag = 1;
        public const int Garden = 2;
        public const int Entrance = 3;
        public const int RestCorner = 4;
        public const int SolarRoof = 5;

        /// <summary>The flag pole's foot at the building's corner; the flag blows west, away from the sign.</summary>
        public static readonly Vector2 FlagFoot = new Vector2(33.4f, 18.5f);
        public const float FlagHeight = 10.6f;

        /// <summary>The garden on the strip between the south fence and the side street: a shrub, a flower bed, a shrub …</summary>
        public const int Shrubs = 9;
        public const float ShrubWest = 10f;
        public const float ShrubPitch = 5.5f;
        public const float ShrubHeight = 1.2f;
        public const float GardenY = 49.6f;
        public static readonly Vector2 BedSize = new Vector2(3f, 0.95f);

        /// <summary>The gate's frame stands on the fence line, outside the barriers, and spans both lanes over every truck.</summary>
        public const float FrameNorth = 36.5f;
        public const float FrameSouth = 47.5f;
        public const float FrameClear = 5.4f;
        public const float FrameTop = 5.85f;

        /// <summary>
        /// Low lamps along the south fence, lighting the exit lane. Trucks swing out as far as 46.6 m when they pull out of a
        /// bay (27 December, <see cref="FacilityManoeuvre"/>), so the lamps stand beyond that.
        /// </summary>
        public const int LaneLamps = 8;
        public const float LaneLampWest = 9f;
        public const float LaneLampPitch = 9f;
        public const float LaneLampY = 47.4f;
        public const float LaneLampHeight = 1f;

        /// <summary>
        /// The drivers' pergola with its benches, long side along the south fence, at the garden's far end: inside the yard
        /// every free spot is on some truck's way, and a phone's tab bar covers the garden's gate end.
        /// </summary>
        public static readonly Vector2 RestMin = new Vector2(55.6f, 48.4f);
        public static readonly Vector2 RestMax = new Vector2(61.4f, 50.8f);
        public const float RestHeight = 2.7f;

        /// <summary>The panels on the roof's south slope, below the skylights.</summary>
        public const int Panels = 8;
        public const float PanelPitch = 2.85f;
        public static readonly Vector2 PanelSize = new Vector2(2.5f, 3.4f);

        public static Vector2 Shrub(int index) => new Vector2(ShrubWest + ShrubPitch * index, GardenY);

        /// <summary>The flower beds stand between the shrubs.</summary>
        public static Vector2 Bed(int index) => new Vector2(ShrubWest + ShrubPitch * (index + 0.5f), GardenY);

        public static Vector2 LaneLamp(int index) => new Vector2(LaneLampWest + LaneLampPitch * index, LaneLampY);

        /// <summary>A stage's middle and half size on the ground plan, the height it stands on and how high it reaches above that.</summary>
        public static void Place(int stage, out Vector2 center, out Vector2 half, out float foot, out float top)
        {
            foot = 0f;
            switch (stage)
            {
                case Flag:
                    center = FlagFoot;
                    half = new Vector2(0.6f, 0.6f);
                    top = FlagHeight;
                    return;
                case Garden:
                    center = new Vector2(ShrubWest + ShrubPitch * (Shrubs - 1) * 0.5f, GardenY);
                    half = new Vector2(ShrubPitch * (Shrubs - 1) * 0.5f + 0.8f, 0.8f);
                    top = ShrubHeight;
                    return;
                case Entrance:
                    center = new Vector2(0f, (FrameNorth + FrameSouth) * 0.5f);
                    half = new Vector2(0.25f, (FrameSouth - FrameNorth) * 0.5f);
                    top = FrameTop;
                    return;
                case RestCorner:
                    center = (RestMin + RestMax) * 0.5f;
                    half = (RestMax - RestMin) * 0.5f;
                    top = RestHeight;
                    return;
                default:
                    var building = FacilityV3Layout.Building;
                    var cell = FacilityPlotLayout.DefaultCellSize;
                    center = new Vector2((building.X + building.W * 0.5f) * cell, (building.Y + building.H * 0.5f) * cell);
                    half = new Vector2(building.W * cell * 0.5f, building.H * cell * 0.5f);
                    foot = FacilityStructureModels.WarehouseHeight - 0.5f;
                    top = 1f;
                    return;
            }
        }
    }
}
