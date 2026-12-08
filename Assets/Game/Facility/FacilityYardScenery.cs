using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The fixed scenery trucks must keep clear of, in yard metres (x east, y south from the plot's north-west corner):
    /// the plot fence with its opening at the gate, the gate's two barrier posts and the security booth just inside the
    /// gate, south of the exit lane beside the exit barrier. The editor's FacilitySceneSetup builds these pieces from the
    /// same boxes, and the traffic tests check every truck path against them.
    /// <para>
    /// The booth stands south of the lanes because the strip north of the entry lane inside the gate is where a truck
    /// backing into waiting place 5 swings; south of the exit lane only the fence is near.
    /// </para>
    /// </summary>
    public static class FacilityYardScenery
    {
        /// <summary>Half the fence's thickness.</summary>
        public const float FenceHalf = 0.1f;

        public const int Count = 8;

        /// <summary>The entry barrier's post, outside the fence north of the gate opening.</summary>
        public const int EntryBarrierIndex = 5;

        /// <summary>The exit barrier's post, just inside the gate south of the exit lane.</summary>
        public const int ExitBarrierIndex = 6;

        public const int BoothIndex = 7;

        /// <summary>The booth's footprint, metres: along the fence (x) and across it (y).</summary>
        public const float BoothWidth = 2.6f;
        public const float BoothDepth = 1.6f;

        /// <summary>
        /// Scenery box <paramref name="index"/>: 0 north fence, 1 east fence, 2 south fence, 3 west fence north of the gate,
        /// 4 west fence south of the gate, 5 the entry barrier's post north of the opening, 6 the exit barrier's post
        /// inside the gate south of the exit lane, 7 the security booth beside it, inside the fence.
        /// </summary>
        public static FacilityYardBox Box(int index, float cellSize)
        {
            var w = FacilityV3Layout.GridWidth * cellSize;
            var h = FacilityV3Layout.GridHeight * cellSize;
            var gateTop = FacilityV3Layout.Gate.Y * cellSize;
            var gateBottom = FacilityV3Layout.Gate.YMax * cellSize;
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
                case EntryBarrierIndex:
                    return Rect(-0.6f, gateTop - 1.2f, 0f, gateTop);
                case ExitBarrierIndex:
                    return Rect(FenceHalf + 0.1f, gateBottom + 0.2f, FenceHalf + 0.5f, gateBottom + 1f);
                default:
                    var west = FenceHalf + 0.7f;
                    return Rect(west, gateBottom + 0.2f, west + BoothWidth, gateBottom + 0.2f + BoothDepth);
            }
        }

        static FacilityYardBox Rect(float x0, float y0, float x1, float y1)
        {
            return FacilityYardBox.Rect(new Vector2(x0, y0), new Vector2(x1, y1));
        }
    }
}
