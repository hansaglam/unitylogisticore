using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// v2.0 map limits (owner, 21 Dec): the player moves the map only around Türkiye. The rectangle runs from 21°E
    /// (west of the Greek mainland) to 51°E (past the Caspian's west shore, so the Caspian shows when the map is
    /// moved east), and from 32.6°N (south of Cyprus, so all of Cyprus shows above the floating tab bar when the map
    /// is moved south, on every phone) to 45°N (the
    /// Black Sea's north part, so Karadeniz shows when the map is moved north), in the map's Web Mercator projection
    /// (owner's second request, 21 Dec: 2° wider each side; third request, 21 Dec: about 1° taller each way). The
    /// view never shows past it, and a pan eases into the edge instead of stopping dead. The farthest zoom leaves
    /// at least <see cref="FarthestPanRoom"/> to move on both axes and is never farther than before the area grew
    /// taller (<see cref="FarthestCap"/>), so the larger area is room to move, not a farther view. The opening view fits Türkiye with a little room
    /// inside the map the top chips and the floating tab bar leave free; it is framed in the first rectangle
    /// (<see cref="OpeningBounds"/>: 23-49°E, 34-44°N), so the larger area does not change it.
    /// Pure and allocation-free.
    /// </summary>
    public static class MapPlayArea
    {
        public const double MinLongitude = 21d;
        public const double MaxLongitude = 51d;
        public const double MinLatitude = 32.6d;
        public const double MaxLatitude = 45d;

        /// <summary>The first rectangle's west edge (23°E): the opening view is framed in it, as before.</summary>
        public const double OpeningMinLongitude = 23d;

        /// <summary>The first rectangle's east edge (49°E).</summary>
        public const double OpeningMaxLongitude = 49d;

        /// <summary>The first rectangle's south edge (34°N).</summary>
        public const double OpeningMinLatitude = 34d;

        /// <summary>The first rectangle's north edge (44°N).</summary>
        public const double OpeningMaxLatitude = 44d;

        /// <summary>
        /// World units the farthest view leaves free on each side of each axis (about a third of a degree of
        /// latitude): the farthest zoom never fills the rectangle's height or width, so the map still moves there.
        /// The phones' opening view (Türkiye clear of the top chips and the tab bar) is the closest the farthest
        /// zoom may come, which leaves this much room vertically.
        /// </summary>
        public const float FarthestPanRoom = 0.75f;

        /// <summary>Türkiye's extent times this fits the free map at the opening: a little room on every side.</summary>
        public const float OpeningMargin = 1.06f;

        /// <summary>Design points kept between Türkiye's frame and the top chips, and above the tab bar.</summary>
        public const float HudGapPoints = 4f;

        /// <summary>A pan slows down within this share of the visible half extent from the edge…</summary>
        public const float SoftZoneShare = 0.12f;

        /// <summary>…to no less than this share of its speed, so it still reaches the edge and rests there.</summary>
        public const float SoftFloor = 0.18f;

        public static void Bounds(out Vector2 min, out Vector2 max)
        {
            MapFrames.ProjectedBounds(MinLatitude, MaxLatitude, MinLongitude, MaxLongitude, out min, out max);
        }

        /// <summary>The first rectangle (23-49°E, 34-44°N) the opening view is framed in.</summary>
        public static void OpeningBounds(out Vector2 min, out Vector2 max)
        {
            MapFrames.ProjectedBounds(OpeningMinLatitude, OpeningMaxLatitude, OpeningMinLongitude, OpeningMaxLongitude, out min, out max);
        }

        /// <summary>
        /// The farthest zoom: the largest orthographic size that still leaves <see cref="FarthestPanRoom"/> on both
        /// sides of both axes for the screen's aspect (the lower bound on the room), and never farther than
        /// <see cref="FarthestCap"/>.
        /// </summary>
        public static float MaximumOrthographicSize(float aspect)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            Bounds(out var min, out var max);
            var forHeight = (max.y - min.y) * 0.5f - FarthestPanRoom;
            var forWidth = ((max.x - min.x) * 0.5f - FarthestPanRoom) / aspect;
            var size = forHeight < forWidth ? forHeight : forWidth;
            var cap = FarthestCap();
            size = size < cap ? size : cap;
            return size < 0.0001f ? 0.0001f : size;
        }

        /// <summary>
        /// The farthest zoom before the area grew taller (manager decision, 21 Dec, on the owner's "reasonable room
        /// left-right and up-down at the farthest view"): the first rectangle's height (34-44°N) less
        /// <see cref="FarthestPanRoom"/> on each side, 10.512 world units. The taller area then gives the farthest
        /// view room to move up and down instead of a farther view.
        /// </summary>
        public static float FarthestCap()
        {
            OpeningBounds(out var min, out var max);
            return (max.y - min.y) * 0.5f - FarthestPanRoom;
        }

        /// <summary>
        /// The opening view's farthest size, as before the area grew: the first rectangle's limiting side, its height
        /// less <see cref="FarthestPanRoom"/> (the farthest zoom of the 34-44°N area), and never farther than
        /// <see cref="MaximumOrthographicSize"/>.
        /// </summary>
        public static float OpeningMaximumSize(float aspect)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            OpeningBounds(out var min, out var max);
            var halfHeight = (max.y - min.y) * 0.5f - FarthestPanRoom;
            var forWidth = (max.x - min.x) * 0.5f / aspect;
            var size = halfHeight < forWidth ? halfHeight : forWidth;
            var farthest = MaximumOrthographicSize(aspect);
            size = size < farthest ? size : farthest;
            return size < 0.0001f ? 0.0001f : size;
        }

        /// <summary>
        /// World units the view (<paramref name="size"/>, <paramref name="aspect"/>) can still move from the
        /// rectangle's centre to either side: x is east-west, y is north-south.
        /// </summary>
        public static Vector2 PanRoom(float size, float aspect)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            Bounds(out var min, out var max);
            return new Vector2(
                Mathf.Max(0f, (max.x - min.x) * 0.5f - size * aspect),
                Mathf.Max(0f, (max.y - min.y) * 0.5f - size));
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
        /// The orthographic size for centring <paramref name="point"/> ("show on map"): <paramref name="size"/> when
        /// the view centred there stays inside the rectangle, otherwise the largest size at which it does, never
        /// below <paramref name="minimum"/> (then <see cref="Clamp"/> keeps the view inside, the point as near the
        /// centre as it can be). It only zooms in.
        /// </summary>
        public static float FocusSize(Vector2 point, float size, float aspect, float minimum)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            Bounds(out var min, out var max);
            var roomX = Mathf.Min(point.x - min.x, max.x - point.x) / aspect;
            var roomY = Mathf.Min(point.y - min.y, max.y - point.y);
            var fits = Mathf.Min(roomX, roomY);
            if (fits >= size)
                return size;
            return Mathf.Min(size, Mathf.Max(fits, minimum));
        }

        /// <summary>
        /// The map the HUD leaves free, in screen pixels: the safe area less the top chips' band
        /// (<see cref="UiMetrics.TopBand"/>, at most 34 % of the safe height, as <see cref="MapCommandLayout"/> keeps
        /// it) and the floating tab bar (<see cref="AppTabBarLayout"/>: 8 pt above the lower edge, 48 pt high), each
        /// with <see cref="HudGapPoints"/> more, and an 8 pt edge at the sides. <paramref name="point"/> is screen
        /// pixels per design point (<see cref="UiScale.Screen"/>; tests pass <see cref="UiScale.Factor(float)"/>).
        /// </summary>
        public static Rect FreeMap(float screenWidth, float screenHeight, Rect safeArea, float point)
        {
            var width = Mathf.Max(1f, screenWidth);
            var height = Mathf.Max(1f, screenHeight);
            var safe = safeArea.width < 1f || safeArea.height < 1f ? new Rect(0f, 0f, width, height) : safeArea;
            if (point < 1f)
                point = 1f;

            var edge = UiMetrics.Edge * point;
            var gap = HudGapPoints * point;
            Chrome(width, height, safe, point, out var topBand, out var tabBar);
            var top = topBand.yMin - gap;
            var bottom = tabBar.yMax + gap;
            var left = safe.xMin + edge;
            var right = safe.xMax - edge;
            if (top - bottom < 48f || right - left < 48f)
                return safe;
            return Rect.MinMaxRect(left, bottom, right, top);
        }

        /// <summary>
        /// The HUD that floats over the map, in screen pixels, as <see cref="FreeMap"/> leaves it out: the top chips'
        /// band (brand, region, level, wallet, settings: <see cref="UiMetrics.TopBand"/>, at most 34 % of the safe
        /// height, across the safe width and up to the screen's top) and the floating tab bar as
        /// <see cref="AppTabBarLayout"/> places it with the panel closed (<see cref="UiMetrics.TabBarWidth"/> by
        /// <see cref="UiMetrics.TabBarHeight"/>, centred in the safe area, 8 pt above the lower edge or on the safe
        /// area's edge). City names hide where they would sit under either (owner, 21 Dec). Pure, no allocation.
        /// </summary>
        public static void Chrome(float screenWidth, float screenHeight, Rect safeArea, float point, out Rect topBand, out Rect tabBar)
        {
            var width = Mathf.Max(1f, screenWidth);
            var height = Mathf.Max(1f, screenHeight);
            var safe = safeArea.width < 1f || safeArea.height < 1f ? new Rect(0f, 0f, width, height) : safeArea;
            if (point < 1f)
                point = 1f;

            var edge = UiMetrics.Edge * point;
            var band = Mathf.Min(UiMetrics.TopBand * point, safe.height * 0.34f);
            topBand = Rect.MinMaxRect(safe.xMin, safe.yMax - band, safe.xMax, Mathf.Max(safe.yMax, height));
            var barWidth = Mathf.Min(UiMetrics.TabBarWidth * point, Mathf.Max(1f, safe.width - edge * 2f));
            tabBar = new Rect(safe.xMin + (safe.width - barWidth) * 0.5f, Mathf.Max(safe.yMin, edge), barWidth, UiMetrics.TabBarHeight * point);
        }

        /// <summary>
        /// The opening view: Türkiye's extent (<see cref="MapFrames.Turkey"/>) times <see cref="OpeningMargin"/>
        /// fitted into <paramref name="free"/>, never farther than <see cref="OpeningMaximumSize"/>, and moved
        /// the least it needs to stay inside the first rectangle (<see cref="OpeningBounds"/>), which lies inside
        /// the play area: the same view as before the area was widened.
        /// </summary>
        public static void OpeningFrame(float aspect, float screenWidth, float screenHeight, Rect free, out Vector2 center, out float size)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            MapViewMath.FitInViewport(turkeyMin, turkeyMax, aspect, OpeningMargin, free, screenWidth, screenHeight, out center, out size);
            var farthest = OpeningMaximumSize(aspect);
            if (size > farthest)
            {
                // Too little room for the margin: keep Türkiye centred in the free map at the farthest zoom.
                size = farthest;
                if (screenWidth >= 1f && screenHeight >= 1f)
                {
                    var focus = (turkeyMin + turkeyMax) * 0.5f;
                    var nx = free.center.x / screenWidth;
                    var ny = free.center.y / screenHeight;
                    center = new Vector2(focus.x - (nx - 0.5f) * 2f * size * aspect, focus.y - (ny - 0.5f) * 2f * size);
                }
            }

            OpeningBounds(out var openMin, out var openMax);
            center = MapViewMath.ClampCenter(center, size, aspect, openMin, openMax);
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
