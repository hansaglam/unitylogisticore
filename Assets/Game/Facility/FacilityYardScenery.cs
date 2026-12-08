using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The fixed scenery trucks must keep clear of, in yard metres (x east, y south from the plot's north-west corner):
    /// the plot fence with its opening at the gate, and the gate booth beside the main road. The editor's
    /// FacilitySceneSetup builds these pieces from the same boxes, and the traffic tests check every truck path against them.
    /// </summary>
    public static class FacilityYardScenery
    {
        /// <summary>Half the fence's thickness.</summary>
        public const float FenceHalf = 0.1f;

        public const int Count = 7;

        public const int BoothIndex = 6;

        /// <summary>
        /// Scenery box <paramref name="index"/>: 0 north fence, 1 east fence, 2 south fence, 3 west fence north of the gate,
        /// 4 west fence south of the gate, 5 the gate's barrier post north of the opening, 6 the gate booth west of the road.
        /// </summary>
        public static FacilityYardBox Box(int index, float cellSize)
        {
            var w = FacilityV3Layout.GridWidth * cellSize;
            var h = FacilityV3Layout.GridHeight * cellSize;
            var gateTop = FacilityV3Layout.Gate.Y * cellSize;
            var gateBottom = FacilityV3Layout.Gate.YMax * cellSize;
            var roadX = FacilityV3Layout.Gate.X * cellSize - FacilityYardRoutes.RoadOffset;
            switch (index)
            {
                case 0:
                    return Rect(0f, -FenceHalf, w, FenceHalf);
                case 1:
                    return Rect(w - FenceHalf, 0f, w + FenceHalf, h);
                case 2:
                    return Rect(0f, h - FenceHalf, w, h + FenceHalf);
                case 3:
                    return Rect(-FenceHalf, 0f, FenceHalf, gateTop);
                case 4:
                    return Rect(-FenceHalf, gateBottom, FenceHalf, h);
                case 5:
                    return Rect(-0.6f, gateTop - 1.2f, 0f, gateTop);
                default:
                    var west = roadX - FacilityYardRoutes.RoadHalfWidth - 4.5f;
                    return Rect(west, gateTop - 3f, west + 3f, gateTop);
            }
        }

        static FacilityYardBox Rect(float x0, float y0, float x1, float y1)
        {
            return FacilityYardBox.Rect(new Vector2(x0, y0), new Vector2(x1, y1));
        }
    }
}
