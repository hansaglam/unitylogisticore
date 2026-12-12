using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Geometry of a route line: its centre path in map world units and the mesh the route shader extrudes to a
    /// constant pixel width. Each path point becomes two vertices (left and right side) carrying
    /// <list type="bullet">
    /// <item>uv0: distance along the path in world units, and the side (−1 or +1);</item>
    /// <item>uv1: the path direction at that point (the shader turns it into the screen-space normal);</item>
    /// <item>uv2.x: the share of the path reached (0 at the origin, 1 at the destination), which the shader's
    /// <c>_Fill</c> compares against to draw the line progressively.</item>
    /// </list>
    /// A route's mesh is filled once when its slot takes the route; drawing it in and moving along it only change
    /// shader values and a transform, so nothing is allocated per frame.
    /// </summary>
    public static class MapRouteMesh
    {
        /// <summary>Points of a curved path (the air arc and the sea bow).</summary>
        public const int CurvedPoints = 25;

        /// <summary>Points of a straight path (road, rail); a few so the fill head and the vehicle stay smooth.</summary>
        public const int StraightPoints = 2;

        /// <summary>Points a route slot holds: the longest İ2 network route (corridor polylines joined).</summary>
        public const int MaxPoints = MapRoadNetwork.MaxRoutePoints;

        /// <summary>
        /// Fills <paramref name="cumulative"/> with the distance reached at each of the first <paramref name="count"/>
        /// points of an already built path (a network route). Returns the total length.
        /// </summary>
        public static float Measure(Vector2[] points, float[] cumulative, int count)
        {
            if (points == null || cumulative == null || count < 1 || points.Length < count || cumulative.Length < count)
                return 0f;

            var total = 0f;
            cumulative[0] = 0f;
            for (var i = 1; i < count; i++)
            {
                total += Vector2.Distance(points[i - 1], points[i]);
                cumulative[i] = total;
            }

            return total;
        }

        public static int PointCount(float arc)
        {
            return Mathf.Abs(arc) > 0.0001f ? CurvedPoints : StraightPoints;
        }

        /// <summary>
        /// Fills <paramref name="points"/> (first <paramref name="count"/> entries) with the path from
        /// <paramref name="origin"/> to <paramref name="destination"/>, bowed by <paramref name="arc"/> × its length
        /// to the left of travel, and <paramref name="cumulative"/> with the distance reached at each point.
        /// Returns the total length.
        /// </summary>
        public static float Path(Vector2 origin, Vector2 destination, float arc, Vector2[] points, float[] cumulative, int count)
        {
            if (points == null || cumulative == null || count < 2 || points.Length < count || cumulative.Length < count)
                return 0f;

            var along = destination - origin;
            var length = along.magnitude;
            var normal = length > 0.0001f ? new Vector2(-along.y, along.x) / length : Vector2.zero;
            var control = (origin + destination) * 0.5f + normal * (arc * length);
            var total = 0f;
            for (var i = 0; i < count; i++)
            {
                var t = i / (float)(count - 1);
                var u = 1f - t;
                points[i] = u * u * origin + 2f * u * t * control + t * t * destination;
                if (i > 0)
                    total += Vector2.Distance(points[i - 1], points[i]);
                cumulative[i] = total;
            }

            return total;
        }

        /// <summary>
        /// The point at share <paramref name="share"/> (0–1) of the path's length, and the travel direction there.
        /// </summary>
        public static Vector2 PointAt(Vector2[] points, float[] cumulative, int count, float share, out Vector2 direction)
        {
            direction = Vector2.right;
            if (points == null || cumulative == null || count < 2)
                return points != null && points.Length > 0 ? points[0] : Vector2.zero;

            var total = cumulative[count - 1];
            if (total <= 0f)
                return points[0];

            var target = Mathf.Clamp01(share) * total;
            // First point at or past the target (binary search: a network route has hundreds of points).
            var low = 1;
            var high = count - 1;
            while (low < high)
            {
                var mid = (low + high) >> 1;
                if (cumulative[mid] < target)
                    low = mid + 1;
                else
                    high = mid;
            }

            var i = low;
            var a = points[i - 1];
            var b = points[i];
            var segment = cumulative[i] - cumulative[i - 1];
            var local = segment > 0f ? (target - cumulative[i - 1]) / segment : 0f;
            var step = b - a;
            if (step.sqrMagnitude > 1e-10f)
                direction = step.normalized;
            return a + step * Mathf.Clamp01(local);
        }

        /// <summary>
        /// Writes the strip for the path into <paramref name="mesh"/> through the caller's reusable lists (cleared
        /// first). <paramref name="z"/> is the line's depth in the map.
        /// </summary>
        public static void Fill(
            Mesh mesh,
            Vector2[] points,
            float[] cumulative,
            int count,
            float z,
            List<Vector3> vertices,
            List<Vector2> uv0,
            List<Vector2> uv1,
            List<Vector2> uv2,
            List<int> triangles)
        {
            if (mesh == null || points == null || cumulative == null || count < 2)
                return;

            vertices.Clear();
            uv0.Clear();
            uv1.Clear();
            uv2.Clear();
            triangles.Clear();
            Append(points, cumulative, count, z, vertices, uv0, uv1, uv2, triangles);
            Apply(mesh, z, vertices, uv0, uv1, uv2, triangles);
        }

        /// <summary>
        /// Adds one more strip to the lists (not cleared), so several separate lines can share a mesh — the road
        /// network's corridors. Strips don't connect: each has its own triangles.
        /// </summary>
        public static void Append(
            Vector2[] points,
            float[] cumulative,
            int count,
            float z,
            List<Vector3> vertices,
            List<Vector2> uv0,
            List<Vector2> uv1,
            List<Vector2> uv2,
            List<int> triangles)
        {
            if (points == null || cumulative == null || count < 2)
                return;

            var total = cumulative[count - 1];
            var start = vertices.Count;
            for (var i = 0; i < count; i++)
            {
                var p = points[i];
                var prev = points[i > 0 ? i - 1 : i];
                var next = points[i < count - 1 ? i + 1 : i];
                var tangent = next - prev;
                tangent = tangent.sqrMagnitude > 1e-10f ? tangent.normalized : Vector2.right;
                var share = total > 0f ? cumulative[i] / total : 0f;
                for (var side = -1; side <= 1; side += 2)
                {
                    vertices.Add(new Vector3(p.x, p.y, z));
                    uv0.Add(new Vector2(cumulative[i], side));
                    uv1.Add(tangent);
                    uv2.Add(new Vector2(share, 0f));
                }

                if (i == 0)
                    continue;
                var a = start + (i - 1) * 2;
                var b = start + i * 2;
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(a + 1);
                triangles.Add(a + 1);
                triangles.Add(b);
                triangles.Add(b + 1);
            }
        }

        /// <summary>Puts the lists into <paramref name="mesh"/> with bounds padded for the screen-space width.</summary>
        public static void Apply(
            Mesh mesh,
            float z,
            List<Vector3> vertices,
            List<Vector2> uv0,
            List<Vector2> uv1,
            List<Vector2> uv2,
            List<int> triangles)
        {
            if (mesh == null || vertices.Count == 0)
                return;

            var min = new Vector2(vertices[0].x, vertices[0].y);
            var max = min;
            for (var i = 1; i < vertices.Count; i++)
            {
                var v = vertices[i];
                min = Vector2.Min(min, new Vector2(v.x, v.y));
                max = Vector2.Max(max, new Vector2(v.x, v.y));
            }

            mesh.Clear();
            if (vertices.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetTriangles(triangles, 0, false);
            // The shader widens the strip by a few pixels in screen space; pad the bounds so it is never culled.
            var size = max - min;
            var pad = Mathf.Max(8f, Mathf.Max(size.x, size.y) * 0.25f);
            mesh.bounds = new Bounds(
                new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, z),
                new Vector3(size.x + pad * 2f, size.y + pad * 2f, 1f));
        }
    }
}
