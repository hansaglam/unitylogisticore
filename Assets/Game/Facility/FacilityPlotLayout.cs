using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Maps the backend build plot (FACILITY_CONTRACT §0.2: origin top-left, cell x east, cell y south) onto the facility
    /// world. Presentation only: the server owns every placement decision.
    /// <para>
    /// Backend +x runs along world +X and backend +y along world −Z, so north is world +Z and the plot reads like a map
    /// from above. Plot cell (0, 0)'s outer (north-west) corner is <see cref="Origin"/>; cell (x, y) covers world
    /// X ∈ [Origin.x + x·c, Origin.x + (x+1)·c] and Z ∈ [Origin.z − (y+1)·c, Origin.z − y·c] with c = <see cref="CellSize"/>.
    /// </para>
    /// <para>
    /// With the defaults (origin (−46, 0, 24), 2 m cells, the v3.1 plot of 46 × 24 cells) the plot spans world X −46..46
    /// and Z −24..24, centered on the world origin. The base building {17,1,12,8} stands at X −12..12, Z 6..22 with its
    /// dock face (south) towards world −Z; the entry lane {0,19,45,2} runs east along Z −18..−14 and the exit lane
    /// {0,21,45,2} along Z −22..−18, from the west gate (the editor's FacilitySceneSetup builds the scene from these
    /// numbers).
    /// </para>
    /// <para>
    /// A structure model is authored in local space with its footprint width (backend x) along local +X and its height
    /// (backend y) along local −Z, centered on the footprint, so its south side is local −Z. v3 has no rotations.
    /// </para>
    /// Nothing here allocates.
    /// </summary>
    public readonly struct FacilityPlotLayout
    {
        public const float DefaultCellSize = 2f;
        public const int DefaultPlotWidth = FacilityV3Layout.GridWidth;
        public const int DefaultPlotHeight = FacilityV3Layout.GridHeight;

        /// <summary>World position of plot cell (0, 0)'s outer corner in the generated facility scene.</summary>
        public static readonly Vector3 DefaultOrigin = new Vector3(-46f, 0f, 24f);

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
            return new Vector3(Origin.x + x * CellSize, Origin.y, Origin.z - y * CellSize);
        }

        /// <summary>World position of a continuous plot point (cell units, see <see cref="WorldToPlot"/>).</summary>
        public Vector3 PlotPoint(float x, float y)
        {
            return new Vector3(Origin.x + x * CellSize, Origin.y, Origin.z - y * CellSize);
        }

        public Vector3 CellCenter(int x, int y)
        {
            return PlotPoint(x + 0.5f, y + 0.5f);
        }

        public Vector3 RectCenter(ClientFacilityRect rect)
        {
            return PlotPoint(rect.X + rect.W * 0.5f, rect.Y + rect.H * 0.5f);
        }

        /// <summary>World size of a cell rectangle: backend width along X, backend height along Z (Y is 0).</summary>
        public Vector3 RectWorldSize(ClientFacilityRect rect)
        {
            return new Vector3(rect.W * CellSize, 0f, rect.H * CellSize);
        }

        /// <summary>World min/max corners (XZ) of a cell rectangle.</summary>
        public void RectWorldBounds(ClientFacilityRect rect, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(Origin.x + rect.X * CellSize, Origin.z - rect.YMax * CellSize);
            max = new Vector2(Origin.x + rect.XMax * CellSize, Origin.z - rect.Y * CellSize);
        }

        /// <summary>World Z of the horizontal grid line at backend row <paramref name="y"/> (e.g. a rect's south edge at YMax).</summary>
        public float RowZ(float y)
        {
            return Origin.z - y * CellSize;
        }

        /// <summary>World X of the vertical grid line at backend column <paramref name="x"/>.</summary>
        public float ColumnX(float x)
        {
            return Origin.x + x * CellSize;
        }

        /// <summary>Continuous plot coordinates of a world point: (1.5, 0.5) is the center of cell (1, 0).</summary>
        public Vector2 WorldToPlot(Vector3 world)
        {
            return new Vector2((world.x - Origin.x) / CellSize, (Origin.z - world.z) / CellSize);
        }

        /// <summary>The plot cell under a world point. It may lie outside the plot.</summary>
        public Vector2Int WorldToCell(Vector3 world)
        {
            var plot = WorldToPlot(world);
            return new Vector2Int(Mathf.FloorToInt(plot.x), Mathf.FloorToInt(plot.y));
        }

        /// <summary>Local size of a model on a footprint of <paramref name="w"/> × <paramref name="h"/> cells.</summary>
        public Vector3 ModelSize(int w, int h, float height)
        {
            return new Vector3(w * CellSize, height, h * CellSize);
        }
    }
}
