using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Where on its corridor a road event stands: on the real pass or bridge of a named corridor, else half way along the
    /// road as it is drawn (by length, not by its number of points: a corridor drawn with two points has no middle one).
    /// The server names the corridor; this only finds the place on the map. Every place lies on the drawn road.
    /// </summary>
    public static class MapRoadEventSpot
    {
        public const int MaxPoints = 256;

        static readonly Vector2[] Points = new Vector2[MaxPoints];
        static readonly float[] Along = new float[MaxPoints];

        // The mountain passes and the Istanbul bridges, longitude and latitude.
        static readonly Dictionary<string, Vector2> Places = new Dictionary<string, Vector2>(System.StringComparer.Ordinal)
        {
            { "e-81-14", new Vector2(31.42f, 40.77f) },
            { "e-37-18", new Vector2(33.72f, 41.05f) },
            { "e-42-07", new Vector2(31.78f, 37.17f) },
            { "e-70-33", new Vector2(33.28f, 36.92f) },
            { "e-pozanti-01", new Vector2(34.78f, 37.26f) },
            { "e-08-75", new Vector2(42.45f, 41.20f) },
            { "e-04-25", new Vector2(42.42f, 39.87f) },
            { "e-61-29", new Vector2(39.40f, 40.64f) },
            { "e-69-25", new Vector2(40.50f, 40.03f) },
            { "e-29-24", new Vector2(39.47f, 39.90f) },
            { "e-28-58", new Vector2(38.42f, 40.43f) },
            { "e-65-30", new Vector2(44.00f, 38.15f) },
            { "e-34-gebze", new Vector2(29.03f, 41.05f) }
        };

        /// <summary>The map position of an event on <paramref name="edgeId"/>; false for a corridor the map does not know.</summary>
        public static bool TryPlace(string edgeId, out Vector2 world)
        {
            world = Vector2.zero;
            if (!Read(edgeId, out var count))
                return false;
            world = MapRouteMesh.PointAt(Points, Along, count, Share(edgeId, count), out _);
            return true;
        }

        /// <summary>
        /// The drawn road an event on <paramref name="edgeId"/> covers, its whole corridor as the server counts it: writes
        /// the points and the distance reached at each. Returns their number, or 0.
        /// </summary>
        public static int Stretch(string edgeId, Vector2[] points, float[] along)
        {
            if (points == null || along == null || points.Length < MaxPoints || along.Length < MaxPoints || !Read(edgeId, out var count))
                return 0;
            System.Array.Copy(Points, points, count);
            System.Array.Copy(Along, along, count);
            return count;
        }

        static bool Read(string edgeId, out int count)
        {
            count = 0;
            if (!MapRoadNetwork.TryGetEdge(edgeId, out var edge) || edge.Count < 2)
                return false;
            count = Mathf.Min(edge.Count, MaxPoints);
            for (var i = 0; i < count; i++)
                Points[i] = World(MapRoadNetwork.EdgePoint(edge, count == edge.Count ? i : Mathf.RoundToInt(i * (edge.Count - 1) / (float)(count - 1))));
            MapRouteMesh.Measure(Points, Along, count);
            return true;
        }

        static Vector2 World(Vector2 lonLat)
        {
            return MapProjection.Project(lonLat.y, lonLat.x);
        }

        /// <summary>The place of an event as a share of its corridor's length: the nearest point to its pass, or the middle.</summary>
        static float Share(string edgeId, int count)
        {
            var total = Along[count - 1];
            if (total <= 0f || !Places.TryGetValue(edgeId, out var lonLat))
                return 0.5f;
            var place = World(lonLat);
            var best = float.MaxValue;
            var share = 0.5f;
            for (var i = 1; i < count; i++)
            {
                var step = Points[i] - Points[i - 1];
                var t = step.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector2.Dot(place - Points[i - 1], step) / step.sqrMagnitude) : 0f;
                var distance = (Points[i - 1] + step * t - place).sqrMagnitude;
                if (distance >= best)
                    continue;
                best = distance;
                share = (Along[i - 1] + step.magnitude * t) / total;
            }

            return share;
        }
    }
}
