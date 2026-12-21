using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// v2.0 map limits (owner, 21 Dec): the player moves the map only around Türkiye. The rectangle runs from the
    /// far Aegean shore (23°E) to the Caspian's west shore (49°E), and from just south of Cyprus (34°N) to the middle
    /// of the Black Sea (44°N), in the map's Web Mercator projection. The view never shows past it: the farthest zoom
    /// fits the rectangle's limiting side for the screen's aspect, and a pan eases into the edge instead of stopping
    /// dead. Pure and allocation-free.
    /// </summary>
    public static class MapPlayArea
    {
        public const double MinLongitude = 23d;
        public const double MaxLongitude = 49d;
        public const double MinLatitude = 34d;
        public const double MaxLatitude = 44d;

        /// <summary>A pan slows down within this share of the visible half extent from the edge…</summary>
        public const float SoftZoneShare = 0.12f;

        /// <summary>…to no less than this share of its speed, so it still reaches the edge and rests there.</summary>
        public const float SoftFloor = 0.18f;

        public static void Bounds(out Vector2 min, out Vector2 max)
        {
            MapFrames.ProjectedBounds(MinLatitude, MaxLatitude, MinLongitude, MaxLongitude, out min, out max);
        }

        /// <summary>
        /// The farthest zoom: the orthographic size that fits the rectangle's limiting side. The other side then
        /// shows less than the rectangle, never more.
        /// </summary>
        public static float MaximumOrthographicSize(float aspect)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            Bounds(out var min, out var max);
            var halfHeight = (max.y - min.y) * 0.5f;
            var forWidth = (max.x - min.x) * 0.5f / aspect;
            var size = halfHeight < forWidth ? halfHeight : forWidth;
            return size < 0.0001f ? 0.0001f : size;
        }

        /// <summary>The nearest centre at which the view (<paramref name="size"/>, <paramref name="aspect"/>) stays inside.</summary>
        public static Vector2 Clamp(Vector2 center, float size, float aspect)
        {
            Bounds(out var min, out var max);
            return MapViewMath.ClampCenter(center, size, aspect, min, max);
        }

        /// <summary>True when the whole view lies inside the rectangle (within <paramref name="tolerance"/> world units).</summary>
        public static bool Contains(Vector2 center, float size, float aspect, float tolerance)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            Bounds(out var min, out var max);
            var halfWidth = size * aspect;
            return center.x - halfWidth >= min.x - tolerance && center.x + halfWidth <= max.x + tolerance
                && center.y - size >= min.y - tolerance && center.y + size <= max.y + tolerance;
        }

        /// <summary>
        /// One pan step from <paramref name="from"/> towards <paramref name="to"/> inside the travel rectangle
        /// (<paramref name="min"/>, <paramref name="max"/>): within <see cref="SoftZoneShare"/> of the visible half
        /// extent from an edge the step shrinks with the room left (never below <see cref="SoftFloor"/>), and it
        /// never passes the edge. Moving away from an edge is never slowed.
        /// </summary>
        public static Vector2 SoftPan(Vector2 from, Vector2 to, float size, float aspect, Vector2 min, Vector2 max)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            var halfWidth = size * aspect;
            return new Vector2(
                SoftAxis(from.x, to.x, min.x + halfWidth, max.x - halfWidth, halfWidth * SoftZoneShare),
                SoftAxis(from.y, to.y, min.y + size, max.y - size, size * SoftZoneShare));
        }

        /// <summary>
        /// A zoom-out from <paramref name="size"/> towards <paramref name="wanted"/> that slows down in the last
        /// <see cref="SoftZoneShare"/> before <paramref name="farthest"/> and stops there. A zoom-in is unchanged.
        /// </summary>
        public static float SoftZoomOut(float size, float wanted, float farthest)
        {
            if (wanted <= size)
                return wanted;
            if (size >= farthest)
                return farthest;
            var zone = farthest * SoftZoneShare;
            var room = farthest - size;
            var step = wanted - size;
            if (zone > 0f && room < zone)
                step *= Mathf.Max(SoftFloor, room / zone);
            var next = size + step;
            return next > farthest ? farthest : next;
        }

        static float SoftAxis(float from, float to, float lo, float hi, float zone)
        {
            if (lo > hi)
                return (lo + hi) * 0.5f;
            if (from < lo)
                from = lo;
            else if (from > hi)
                from = hi;

            var step = to - from;
            if (step > 0f)
            {
                var room = hi - from;
                if (zone > 0f && room < zone)
                    step *= Mathf.Max(SoftFloor, room / zone);
                var next = from + step;
                return next > hi ? hi : next;
            }

            if (step < 0f)
            {
                var room = from - lo;
                if (zone > 0f && room < zone)
                    step *= Mathf.Max(SoftFloor, room / zone);
                var next = from + step;
                return next < lo ? lo : next;
            }

            return from;
        }
    }
}
