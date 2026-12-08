using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Scene anchor for the facility placement grid. The grid is centered on this transform in world XZ
    /// and ignores its rotation and scale. The grid is built once on first use; moving the site afterwards
    /// does not move an existing grid.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilitySite : MonoBehaviour
    {
        public const float DefaultCellSize = 2f;
        public const int DefaultWidth = 24;
        public const int DefaultDepth = 16;

        [SerializeField] float cellSize = DefaultCellSize;
        [SerializeField] int width = DefaultWidth;
        [SerializeField] int depth = DefaultDepth;

        FacilityGrid _grid;

        public float CellSize => cellSize;
        public int Width => width;
        public int Depth => depth;

        public FacilityGrid Grid
        {
            get
            {
                if (_grid == null)
                    _grid = CreateGrid();

                return _grid;
            }
        }

        /// <summary>A fresh grid from the current settings and transform. Does not replace <see cref="Grid"/>.</summary>
        public FacilityGrid CreateGrid()
        {
            return new FacilityGrid(OriginFor(transform.position, cellSize, width, depth), cellSize, width, depth);
        }

        internal static Vector3 OriginFor(Vector3 center, float cellSize, int width, int depth)
        {
            return new Vector3(center.x - width * cellSize * 0.5f, center.y, center.z - depth * cellSize * 0.5f);
        }

        /// <summary>
        /// In play the site brings the shared top bar and tab bar (<see cref="FacilityShell"/>) into its scene.
        /// </summary>
        void Awake()
        {
            if (Application.isPlaying)
                FacilityShell.Ensure(gameObject.scene);
        }

        void OnValidate()
        {
            if (cellSize < 0.1f)
                cellSize = 0.1f;
            if (width < 1)
                width = 1;
            if (depth < 1)
                depth = 1;
        }
    }
}
