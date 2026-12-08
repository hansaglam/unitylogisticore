using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Axis-aligned placement grid on the facility ground (world XZ).
    /// Cell (0, 0) starts at <see cref="Origin"/>; cell x grows along world +X and cell y along world +Z.
    /// A footprint is a <see cref="RectInt"/> in cell units where <c>y</c> means world Z.
    /// Occupancy is presentation-side only: the backend still validates every placement.
    /// Nothing here allocates after construction.
    /// </summary>
    public sealed class FacilityGrid
    {
        public const int Empty = 0;

        readonly int[] _cells;
        int _occupiedCount;

        public FacilityGrid(Vector3 origin, float cellSize, int width, int depth)
        {
            if (!(cellSize > 0f) || float.IsInfinity(cellSize))
                throw new ArgumentOutOfRangeException(nameof(cellSize));
            if (width <= 0)
                throw new ArgumentOutOfRangeException(nameof(width));
            if (depth <= 0)
                throw new ArgumentOutOfRangeException(nameof(depth));

            Origin = origin;
            CellSize = cellSize;
            Width = width;
            Depth = depth;
            _cells = new int[width * depth];
        }

        public Vector3 Origin { get; }
        public float CellSize { get; }
        public int Width { get; }
        public int Depth { get; }
        public int CellCount => _cells.Length;
        public int OccupiedCount => _occupiedCount;

        /// <summary>World XZ of the grid's minimum corner.</summary>
        public Vector2 MinXZ => new Vector2(Origin.x, Origin.z);

        /// <summary>World XZ of the grid's maximum corner.</summary>
        public Vector2 MaxXZ => new Vector2(Origin.x + Width * CellSize, Origin.z + Depth * CellSize);

        public Bounds WorldBounds
        {
            get
            {
                var size = new Vector3(Width * CellSize, 0f, Depth * CellSize);
                return new Bounds(Origin + size * 0.5f, size);
            }
        }

        public bool Contains(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Depth;
        }

        public bool Contains(RectInt footprint)
        {
            return footprint.width > 0
                && footprint.height > 0
                && footprint.xMin >= 0
                && footprint.yMin >= 0
                && footprint.xMax <= Width
                && footprint.yMax <= Depth;
        }

        /// <summary>The cell under a world point. The result may be outside the grid; see <see cref="Contains(Vector2Int)"/>.</summary>
        public Vector2Int WorldToCell(Vector3 world)
        {
            return new Vector2Int(
                Mathf.FloorToInt((world.x - Origin.x) / CellSize),
                Mathf.FloorToInt((world.z - Origin.z) / CellSize));
        }

        public bool TryWorldToCell(Vector3 world, out Vector2Int cell)
        {
            cell = WorldToCell(world);
            return Contains(cell);
        }

        /// <summary>World center of a cell, at the grid's ground height.</summary>
        public Vector3 CellToWorld(Vector2Int cell)
        {
            return new Vector3(
                Origin.x + (cell.x + 0.5f) * CellSize,
                Origin.y,
                Origin.z + (cell.y + 0.5f) * CellSize);
        }

        /// <summary>World position of a cell's minimum corner.</summary>
        public Vector3 CellCorner(Vector2Int cell)
        {
            return new Vector3(Origin.x + cell.x * CellSize, Origin.y, Origin.z + cell.y * CellSize);
        }

        /// <summary>World center of a footprint, at the grid's ground height.</summary>
        public Vector3 FootprintCenter(RectInt footprint)
        {
            return new Vector3(
                Origin.x + (footprint.x + footprint.width * 0.5f) * CellSize,
                Origin.y,
                Origin.z + (footprint.y + footprint.height * 0.5f) * CellSize);
        }

        /// <summary>A footprint of <paramref name="size"/> cells at <paramref name="cell"/>, turned a quarter when rotated.</summary>
        public static RectInt Footprint(Vector2Int cell, Vector2Int size, bool rotated)
        {
            return rotated
                ? new RectInt(cell.x, cell.y, size.y, size.x)
                : new RectInt(cell.x, cell.y, size.x, size.y);
        }

        /// <summary>Occupant id of a cell, or <see cref="Empty"/>.</summary>
        public int OccupantAt(Vector2Int cell)
        {
            if (!Contains(cell))
                throw new ArgumentOutOfRangeException(nameof(cell));

            return _cells[Index(cell.x, cell.y)];
        }

        public bool IsFree(Vector2Int cell)
        {
            return Contains(cell) && _cells[Index(cell.x, cell.y)] == Empty;
        }

        /// <summary>True when the footprint lies inside the grid and every cell in it is free.</summary>
        public bool CanPlace(RectInt footprint)
        {
            if (!Contains(footprint))
                return false;

            for (var y = footprint.yMin; y < footprint.yMax; y++)
            {
                for (var x = footprint.xMin; x < footprint.xMax; x++)
                {
                    if (_cells[Index(x, y)] != Empty)
                        return false;
                }
            }

            return true;
        }

        /// <summary>Marks the footprint with <paramref name="occupantId"/> when <see cref="CanPlace"/> allows it.</summary>
        public bool TryOccupy(RectInt footprint, int occupantId)
        {
            if (occupantId <= Empty)
                throw new ArgumentOutOfRangeException(nameof(occupantId));

            if (!CanPlace(footprint))
                return false;

            for (var y = footprint.yMin; y < footprint.yMax; y++)
            {
                for (var x = footprint.xMin; x < footprint.xMax; x++)
                    _cells[Index(x, y)] = occupantId;
            }

            _occupiedCount += footprint.width * footprint.height;
            return true;
        }

        /// <summary>Frees every cell held by <paramref name="occupantId"/>. Returns the number of cells freed.</summary>
        public int Release(int occupantId)
        {
            if (occupantId <= Empty)
                return 0;

            var freed = 0;
            for (var i = 0; i < _cells.Length; i++)
            {
                if (_cells[i] != occupantId)
                    continue;

                _cells[i] = Empty;
                freed++;
            }

            _occupiedCount -= freed;
            return freed;
        }

        public void Clear()
        {
            Array.Clear(_cells, 0, _cells.Length);
            _occupiedCount = 0;
        }

        int Index(int x, int y)
        {
            return y * Width + x;
        }
    }
}
