using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Maps the backend build plot (FACILITY_CONTRACT §3: origin top-left, cell x to the right, cell y down)
    /// onto the facility world. Presentation only: the server owns every placement decision.
    /// <para>
    /// The mapping is a rotation, not a mirror. Backend +x (from the starter building towards the dock and
    /// the yard) runs along world -Z, towards the road the trucks come in on; backend +y runs along world -X.
    /// Plot cell (0, 0)'s outer corner is <see cref="Origin"/>; cell (x, y) covers world
    /// X ∈ [Origin.x − (y+1)·c, Origin.x − y·c] and Z ∈ [Origin.z − (x+1)·c, Origin.z − x·c] with c = <see cref="CellSize"/>.
    /// </para>
    /// <para>
    /// With the defaults (origin (8, 0, 12), 2 m cells, 12 × 12 plot) the plot spans world X −16..8 and
    /// Z −12..12: the starter building {0,4,5,4} is the warehouse at X −8..0, Z 2..12, and the starter ramp
    /// {5,5,3,2} is the loading dock bay in front of it at X −6..−2, Z −4..2, on the truck's docking line
    /// X = −4 (the editor's FacilitySceneSetup builds the scene from these numbers).
    /// </para>
    /// <para>
    /// A structure model is authored in local space with its rotation-0 footprint width (backend x) along
    /// local +Z and its height (backend y) along local +X, centered on the footprint. <see cref="StructureRotation"/>
    /// turns it so local +Z follows backend +x: yaw 180° at rotation 0, plus the rotation (clockwise as seen on the
    /// backend plot, x towards y). A 90° or 270° turn then covers the swapped footprint, as the contract says.
    /// </para>
    /// Nothing here allocates.
    /// </summary>
    public readonly struct FacilityPlotLayout
    {
        public const float DefaultCellSize = 2f;
        public const int DefaultPlotSide = 12;

        /// <summary>World position of plot cell (0, 0)'s outer corner in the generated facility scene.</summary>
        public static readonly Vector3 DefaultOrigin = new Vector3(8f, 0f, 12f);

        public FacilityPlotLayout(Vector3 origin, float cellSize)
        {
            Origin = origin;
            CellSize = cellSize > 0.01f ? cellSize : DefaultCellSize;
        }

        public static FacilityPlotLayout Default => new FacilityPlotLayout(DefaultOrigin, DefaultCellSize);

        public Vector3 Origin { get; }
        public float CellSize { get; }

        /// <summary>World position of the grid point at the corner shared by cells (x−1..x, y−1..y).</summary>
        public Vector3 GridPoint(int x, int y)
        {
            return new Vector3(Origin.x - y * CellSize, Origin.y, Origin.z - x * CellSize);
        }

        public Vector3 CellCenter(int x, int y)
        {
            return new Vector3(Origin.x - (y + 0.5f) * CellSize, Origin.y, Origin.z - (x + 0.5f) * CellSize);
        }

        public Vector3 RectCenter(ClientFacilityRect rect)
        {
            return new Vector3(
                Origin.x - (rect.Y + rect.H * 0.5f) * CellSize,
                Origin.y,
                Origin.z - (rect.X + rect.W * 0.5f) * CellSize);
        }

        /// <summary>World size of a cell rectangle: backend height along X, backend width along Z (Y is 0).</summary>
        public Vector3 RectWorldSize(ClientFacilityRect rect)
        {
            return new Vector3(rect.H * CellSize, 0f, rect.W * CellSize);
        }

        /// <summary>World min/max corners (XZ) of a cell rectangle.</summary>
        public void RectWorldBounds(ClientFacilityRect rect, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(Origin.x - rect.YMax * CellSize, Origin.z - rect.XMax * CellSize);
            max = new Vector2(Origin.x - rect.Y * CellSize, Origin.z - rect.X * CellSize);
        }

        /// <summary>Continuous plot coordinates of a world point: (1.5, 0.5) is the center of cell (1, 0).</summary>
        public Vector2 WorldToPlot(Vector3 world)
        {
            return new Vector2((Origin.z - world.z) / CellSize, (Origin.x - world.x) / CellSize);
        }

        /// <summary>The plot cell under a world point. It may lie outside the plot.</summary>
        public Vector2Int WorldToCell(Vector3 world)
        {
            var plot = WorldToPlot(world);
            return new Vector2Int(Mathf.FloorToInt(plot.x), Mathf.FloorToInt(plot.y));
        }

        /// <summary>Model yaw for a backend rotation (see the class summary).</summary>
        public static float StructureYaw(int rotation)
        {
            var yaw = (180f + rotation) % 360f;
            return yaw < 0f ? yaw + 360f : yaw;
        }

        public static Quaternion StructureRotation(int rotation)
        {
            return Quaternion.Euler(0f, StructureYaw(rotation), 0f);
        }

        /// <summary>Local size of a model with a rotation-0 footprint of <paramref name="w"/> × <paramref name="h"/> cells.</summary>
        public Vector3 ModelSize(int w, int h, float height)
        {
            return new Vector3(h * CellSize, height, w * CellSize);
        }
    }
}
