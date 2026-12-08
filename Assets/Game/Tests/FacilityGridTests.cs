using System;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    public class FacilityGridTests
    {
        const float Epsilon = 0.0001f;

        static FacilityGrid CreateGrid()
        {
            return new FacilityGrid(new Vector3(-10f, 0.5f, -6f), 2f, 10, 6);
        }

        [Test]
        public void Constructor_RejectsInvalidSizes()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityGrid(Vector3.zero, 0f, 4, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityGrid(Vector3.zero, -1f, 4, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityGrid(Vector3.zero, float.NaN, 4, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityGrid(Vector3.zero, 1f, 0, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityGrid(Vector3.zero, 1f, 4, -2));
        }

        [Test]
        public void Bounds_SpanTheCellsFromTheOrigin()
        {
            var grid = CreateGrid();

            Assert.AreEqual(60, grid.CellCount);
            Assert.AreEqual(new Vector2(-10f, -6f), grid.MinXZ);
            Assert.AreEqual(new Vector2(10f, 6f), grid.MaxXZ);
            var bounds = grid.WorldBounds;
            Assert.AreEqual(new Vector3(0f, 0.5f, 0f), bounds.center);
            Assert.AreEqual(new Vector3(20f, 0f, 12f), bounds.size);
        }

        [Test]
        public void WorldToCell_FloorsAndReportsOutsidePoints()
        {
            var grid = CreateGrid();

            Assert.AreEqual(new Vector2Int(0, 0), grid.WorldToCell(new Vector3(-10f, 0f, -6f)));
            Assert.AreEqual(new Vector2Int(0, 0), grid.WorldToCell(new Vector3(-8.01f, 3f, -4.01f)));
            Assert.AreEqual(new Vector2Int(1, 1), grid.WorldToCell(new Vector3(-8f, 0f, -4f)));
            Assert.AreEqual(new Vector2Int(9, 5), grid.WorldToCell(new Vector3(9.99f, 0f, 5.99f)));
            Assert.AreEqual(new Vector2Int(-1, -1), grid.WorldToCell(new Vector3(-10.01f, 0f, -6.01f)));

            Assert.IsTrue(grid.TryWorldToCell(new Vector3(0.1f, 0f, 0.1f), out var inside));
            Assert.AreEqual(new Vector2Int(5, 3), inside);
            Assert.IsFalse(grid.TryWorldToCell(new Vector3(10f, 0f, 0f), out _));
            Assert.IsFalse(grid.TryWorldToCell(new Vector3(0f, 0f, -6.5f), out _));
        }

        [Test]
        public void CellToWorld_RoundTripsThroughWorldToCell()
        {
            var grid = CreateGrid();
            for (var y = 0; y < grid.Depth; y++)
            {
                for (var x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    var center = grid.CellToWorld(cell);
                    Assert.AreEqual(cell, grid.WorldToCell(center));
                    Assert.AreEqual(0.5f, center.y, Epsilon);
                }
            }

            var corner = grid.CellCorner(new Vector2Int(2, 1));
            Assert.AreEqual(-6f, corner.x, Epsilon);
            Assert.AreEqual(-4f, corner.z, Epsilon);
            var middle = grid.FootprintCenter(new RectInt(0, 0, 2, 3));
            Assert.AreEqual(-8f, middle.x, Epsilon);
            Assert.AreEqual(-3f, middle.z, Epsilon);
        }

        [Test]
        public void Footprint_SwapsSizeWhenRotated()
        {
            var cell = new Vector2Int(3, 1);
            var size = new Vector2Int(4, 2);

            Assert.AreEqual(new RectInt(3, 1, 4, 2), FacilityGrid.Footprint(cell, size, rotated: false));
            Assert.AreEqual(new RectInt(3, 1, 2, 4), FacilityGrid.Footprint(cell, size, rotated: true));
        }

        [Test]
        public void CanPlace_RequiresTheWholeFootprintInsideTheGrid()
        {
            var grid = CreateGrid();

            Assert.IsTrue(grid.CanPlace(new RectInt(0, 0, 10, 6)));
            Assert.IsTrue(grid.CanPlace(new RectInt(8, 4, 2, 2)));
            Assert.IsFalse(grid.CanPlace(new RectInt(9, 4, 2, 2)));
            Assert.IsFalse(grid.CanPlace(new RectInt(8, 5, 2, 2)));
            Assert.IsFalse(grid.CanPlace(new RectInt(-1, 0, 2, 2)));
            Assert.IsFalse(grid.CanPlace(new RectInt(0, -1, 2, 2)));
            Assert.IsFalse(grid.CanPlace(new RectInt(2, 2, 0, 2)));
            Assert.IsFalse(grid.CanPlace(new RectInt(2, 2, 2, -1)));
        }

        [Test]
        public void Occupancy_BlocksOverlapsUntilReleased()
        {
            var grid = CreateGrid();
            var dock = new RectInt(1, 1, 3, 2);

            Assert.IsTrue(grid.TryOccupy(dock, 7));
            Assert.AreEqual(6, grid.OccupiedCount);
            Assert.AreEqual(7, grid.OccupantAt(new Vector2Int(3, 2)));
            Assert.IsFalse(grid.IsFree(new Vector2Int(1, 1)));
            Assert.IsTrue(grid.IsFree(new Vector2Int(4, 1)));
            Assert.IsFalse(grid.IsFree(new Vector2Int(-1, 0)));

            Assert.IsFalse(grid.CanPlace(new RectInt(3, 2, 2, 2)));
            Assert.IsFalse(grid.TryOccupy(new RectInt(3, 2, 2, 2), 8));
            Assert.AreEqual(FacilityGrid.Empty, grid.OccupantAt(new Vector2Int(4, 3)));
            Assert.IsTrue(grid.TryOccupy(new RectInt(4, 1, 2, 2), 8));
            Assert.AreEqual(10, grid.OccupiedCount);

            Assert.AreEqual(6, grid.Release(7));
            Assert.AreEqual(4, grid.OccupiedCount);
            Assert.IsTrue(grid.CanPlace(dock));
            Assert.AreEqual(0, grid.Release(7));
            Assert.AreEqual(0, grid.Release(FacilityGrid.Empty));

            grid.Clear();
            Assert.AreEqual(0, grid.OccupiedCount);
            Assert.IsTrue(grid.CanPlace(new RectInt(0, 0, 10, 6)));
        }

        [Test]
        public void Occupancy_RejectsInvalidIdsAndOutsideCells()
        {
            var grid = CreateGrid();

            Assert.Throws<ArgumentOutOfRangeException>(() => grid.TryOccupy(new RectInt(0, 0, 1, 1), FacilityGrid.Empty));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.TryOccupy(new RectInt(0, 0, 1, 1), -3));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.OccupantAt(new Vector2Int(10, 0)));
            Assert.IsFalse(grid.TryOccupy(new RectInt(9, 0, 2, 1), 1));
            Assert.AreEqual(0, grid.OccupiedCount);
        }

        [Test]
        public void Site_CentersTheGridOnItsPosition()
        {
            var origin = FacilitySite.OriginFor(new Vector3(4f, 1f, -2f), 2f, 24, 16);

            Assert.AreEqual(new Vector3(-20f, 1f, -18f), origin);
            Assert.AreEqual(50, FacilityGridView.LineCount(24, 24));
        }
    }
}
