using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Builds the build-mode overlay meshes in world space (the owning objects sit at the world origin with no
    /// rotation or scale): plot grid lines and flat zone rectangles. Called when the plot or the selection
    /// changes, never per frame.
    /// </summary>
    public static class FacilityPlotMeshes
    {
        public static int GridLineCount(int width, int height)
        {
            return width + 1 + height + 1;
        }

        /// <summary>Thin quads along every cell edge of a <paramref name="width"/> × <paramref name="height"/> plot.</summary>
        public static void FillGridLines(Mesh mesh, FacilityPlotLayout layout, int width, int height, float lineWidth, float lift)
        {
            if (mesh == null)
                return;
            mesh.Clear();
            if (width <= 0 || height <= 0)
                return;

            var lines = GridLineCount(width, height);
            var vertices = new Vector3[lines * 4];
            var triangles = new int[lines * 6];
            var half = Mathf.Max(0.001f, lineWidth) * 0.5f;
            var line = 0;

            // Lines of constant backend x run along world X (across the plot's backend y extent).
            for (var x = 0; x <= width; x++)
            {
                var a = layout.GridPoint(x, 0);
                var b = layout.GridPoint(x, height);
                Quad(vertices, triangles, line++, a, b, half, lift);
            }

            for (var y = 0; y <= height; y++)
            {
                var a = layout.GridPoint(0, y);
                var b = layout.GridPoint(width, y);
                Quad(vertices, triangles, line++, a, b, half, lift);
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        /// <summary>One flat quad per rectangle, inset by <paramref name="inset"/> world units on every side.</summary>
        public static void FillRects(Mesh mesh, FacilityPlotLayout layout, ClientFacilityRect[] rects, float inset, float lift)
        {
            if (mesh == null)
                return;
            mesh.Clear();
            if (rects == null || rects.Length == 0)
                return;

            var vertices = new Vector3[rects.Length * 4];
            var triangles = new int[rects.Length * 6];
            for (var i = 0; i < rects.Length; i++)
            {
                layout.RectWorldBounds(rects[i], out var min, out var max);
                var y = layout.Origin.y + lift;
                var x0 = Mathf.Min(min.x + inset, (min.x + max.x) * 0.5f);
                var x1 = Mathf.Max(max.x - inset, (min.x + max.x) * 0.5f);
                var z0 = Mathf.Min(min.y + inset, (min.y + max.y) * 0.5f);
                var z1 = Mathf.Max(max.y - inset, (min.y + max.y) * 0.5f);
                var v = i * 4;
                vertices[v] = new Vector3(x0, y, z0);
                vertices[v + 1] = new Vector3(x0, y, z1);
                vertices[v + 2] = new Vector3(x1, y, z1);
                vertices[v + 3] = new Vector3(x1, y, z0);
                var t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        static void Quad(Vector3[] vertices, int[] triangles, int index, Vector3 a, Vector3 b, float half, float lift)
        {
            // A line is degenerate on one axis; growing it by half a width on every side gives its quad.
            var minX = Mathf.Min(a.x, b.x) - half;
            var maxX = Mathf.Max(a.x, b.x) + half;
            var minZ = Mathf.Min(a.z, b.z) - half;
            var maxZ = Mathf.Max(a.z, b.z) + half;

            var y = a.y + lift;
            var v = index * 4;
            // Clockwise seen from above so the quad faces up.
            vertices[v] = new Vector3(minX, y, minZ);
            vertices[v + 1] = new Vector3(minX, y, maxZ);
            vertices[v + 2] = new Vector3(maxX, y, maxZ);
            vertices[v + 3] = new Vector3(maxX, y, minZ);
            var t = index * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }
    }
}
