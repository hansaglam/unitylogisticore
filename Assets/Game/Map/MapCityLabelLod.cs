using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Which city names show at which zoom, and where their plates go (İ2: 81 cities). Every marker always shows;
    /// names follow the population tier: at the Türkiye framing only tiers 1–2 (and the player's facility city),
    /// tier 3 from <see cref="Tier3Share"/> of that framing, tier 4 from <see cref="Tier4Share"/>. A small
    /// hysteresis band keeps a name from blinking while the zoom rests near a threshold.
    /// <para>
    /// Plates are placed greedily in priority order (selected city, facility city, then tier, then population), so
    /// a bigger city always wins a collision and no two plates overlap. A plate keeps the side it had while that
    /// side stays clear (no jumping). Pure and allocation-free: the marker layer passes its own arrays.
    /// </para>
    /// </summary>
    public static class MapCityLabelLod
    {
        /// <summary>Camera size, as a share of the Türkiye framing, from which tier 3 names show.</summary>
        public const float Tier3Share = 0.78f;

        /// <summary>Camera size, as a share of the Türkiye framing, from which tier 4 names show (all 81).</summary>
        public const float Tier4Share = 0.56f;

        /// <summary>Share of a threshold the zoom must pass beyond it before the shown tiers change back.</summary>
        public const float Hysteresis = 0.06f;

        public const float ClearRadius = 21f;
        public const float MarkerGap = 6f;
        public const float StackComfort = 10f;
        public const float PlateGapX = 6f;
        public const float PlateGapY = 4f;

        /// <summary>
        /// The highest tier whose names show for a camera of <paramref name="orthographicSize"/>: 2, 3 or 4.
        /// <paramref name="previous"/> is the last answer (2 at start); it widens the band it is already in.
        /// </summary>
        public static int MaxTier(float orthographicSize, float turkeyFrame, int previous)
        {
            if (turkeyFrame <= 0.0001f)
                return 2;
            var t3 = turkeyFrame * Tier3Share;
            var t4 = turkeyFrame * Tier4Share;
            var show4 = orthographicSize <= t4 * (previous >= 4 ? 1f + Hysteresis : 1f - Hysteresis);
            if (show4)
                return 4;
            var show3 = orthographicSize <= t3 * (previous >= 3 ? 1f + Hysteresis : 1f - Hysteresis);
            return show3 ? 3 : 2;
        }

        /// <summary>True when a city of <paramref name="tier"/> may show its name at <paramref name="maxTier"/>.</summary>
        public static bool TierShows(int tier, bool facility, int maxTier)
        {
            return facility || tier <= maxTier;
        }

        /// <summary>
        /// Fills <paramref name="order"/> with the indices of <paramref name="cities"/> by label priority: the
        /// facility city first, then tier (1 first), then population (largest first), then plate order.
        /// </summary>
        public static void PriorityOrder(MapCity[] cities, string facilityCityId, int[] order)
        {
            var count = cities.Length < order.Length ? cities.Length : order.Length;
            var facility = MapCities.IndexOf(facilityCityId);
            for (var i = 0; i < count; i++)
                order[i] = i;

            // Insertion sort: 81 entries, run only when the facility city changes.
            for (var i = 1; i < count; i++)
            {
                var item = order[i];
                var j = i - 1;
                while (j >= 0 && Before(cities, facility, item, order[j]))
                {
                    order[j + 1] = order[j];
                    j--;
                }

                order[j + 1] = item;
            }
        }

        static bool Before(MapCity[] cities, int facility, int a, int b)
        {
            if (a == facility || b == facility)
                return a == facility && b != facility;
            if (cities[a].Tier != cities[b].Tier)
                return cities[a].Tier < cities[b].Tier;
            if (cities[a].Population != cities[b].Population)
                return cities[a].Population > cities[b].Population;
            return a < b;
        }

        /// <summary>
        /// Places every eligible label. <paramref name="eligible"/> marks the names that may show (tier, zoom,
        /// cluster, selection rules already applied) and <paramref name="half"/> their plate half sizes in screen
        /// pixels. Plates avoid each other, the viewport edge and the dots of other eligible cities.
        /// <paramref name="side"/> carries each plate's side between calls (−1 none, 0 above, 1 right, 2 left,
        /// 3 below). Results go to <paramref name="open"/> and <paramref name="center"/>.
        /// </summary>
        public static void Place(
            int count,
            Vector2[] screen,
            bool[] eligible,
            Vector2[] half,
            int selected,
            int[] order,
            Rect viewport,
            int[] side,
            bool[] open,
            Vector2[] center)
        {
            Place(count, screen, eligible, half, selected, order, viewport, side, open, center, null, 0);
        }

        /// <summary>
        /// As above, and no plate covers or sits under one of the first <paramref name="obstacleCount"/>
        /// <paramref name="obstacles"/> (screen rectangles of map controls, such as the bottom-left transport button
        /// and its open list; owner fb8 6: it covered İzmir). A plate that would touch one takes another side, or
        /// hides like any other collision; the selected city's name may still be pushed inside the viewport.
        /// </summary>
        public static void Place(
            int count,
            Vector2[] screen,
            bool[] eligible,
            Vector2[] half,
            int selected,
            int[] order,
            Rect viewport,
            int[] side,
            bool[] open,
            Vector2[] center,
            Rect[] obstacles,
            int obstacleCount)
        {
            Place(count, screen, eligible, half, selected, order, viewport, side, open, center, obstacles, obstacleCount, ClearRadius, null);
        }

        /// <summary>
        /// As above with the dots' own size (visual identity step 6: small dots, names without plates): a name
        /// keeps <paramref name="clearRadius"/> pixels from the centre of another city's dot and starts
        /// <paramref name="reach"/>[i] pixels from the centre of its own (a selected city's rings need more room
        /// than a quiet dot). The rules are the same ones: priority order, no overlap, the viewport, the obstacles.
        /// <paramref name="home"/> is the player's own city (-1 for none): with a road event right on it, its name steps
        /// one icon further out instead of hiding.
        /// </summary>
        public static void Place(
            int count,
            Vector2[] screen,
            bool[] eligible,
            Vector2[] half,
            int selected,
            int[] order,
            Rect viewport,
            int[] side,
            bool[] open,
            Vector2[] center,
            Rect[] obstacles,
            int obstacleCount,
            float clearRadius,
            float[] reach,
            int home = -1)
        {
            for (var i = 0; i < count; i++)
                open[i] = false;

            if (obstacles == null || obstacleCount < 0)
                obstacleCount = 0;
            else if (obstacleCount > obstacles.Length)
                obstacleCount = obstacles.Length;
            var blocks = new Obstacles(obstacles, obstacleCount, clearRadius, reach);
            if (selected >= 0 && selected < count && eligible[selected])
                PlaceOne(selected, true, count, screen, eligible, half, viewport, side, open, center, blocks);

            for (var n = 0; n < count; n++)
            {
                var i = order[n];
                if (i == selected || i < 0 || i >= count || !eligible[i])
                    continue;
                PlaceOne(i, false, count, screen, eligible, half, viewport, side, open, center, blocks);
                if (i == home && !open[i] && reach != null)
                    PlaceFurther(i, count, screen, eligible, half, viewport, open, center, blocks);
            }

            for (var i = 0; i < count; i++)
            {
                if (!open[i])
                    side[i] = -1;
            }
        }

        /// <summary>
        /// Owner, 21 Dec: a city name that would sit under the floating tab bar or the top chips is hidden; its dot
        /// stays. Closes every open name (the selected one too) whose rectangle overlaps one of the first
        /// <paramref name="chromeCount"/> <paramref name="chrome"/> rectangles, in screen pixels. A name that only
        /// touches an edge stays, so a view whose names were clear is left as it was. The next placement opens the
        /// name again once the map has moved it clear. Returns how many were hidden. No allocation.
        /// </summary>
        public static int HideUnderChrome(int count, bool[] open, Vector2[] center, Vector2[] half, int[] side, Rect[] chrome, int chromeCount)
        {
            if (open == null || center == null || half == null || chrome == null)
                return 0;
            if (chromeCount > chrome.Length)
                chromeCount = chrome.Length;

            var hidden = 0;
            for (var i = 0; i < count && i < open.Length; i++)
            {
                if (!open[i])
                    continue;

                var c = center[i];
                var h = half[i];
                for (var o = 0; o < chromeCount; o++)
                {
                    var rect = chrome[o];
                    if (rect.width <= 0f || rect.height <= 0f)
                        continue;
                    if (c.x + h.x <= rect.xMin || c.x - h.x >= rect.xMax || c.y + h.y <= rect.yMin || c.y - h.y >= rect.yMax)
                        continue;

                    open[i] = false;
                    if (side != null && i < side.Length)
                        side[i] = -1;
                    hidden++;
                    break;
                }
            }

            return hidden;
        }

        static void PlaceOne(
            int i,
            bool selected,
            int count,
            Vector2[] screen,
            bool[] eligible,
            Vector2[] half,
            Rect viewport,
            int[] side,
            bool[] open,
            Vector2[] center,
            Obstacles blocks)
        {
            var h = half[i];
            var held = side[i];
            var placed = false;
            var at = screen[i];
            var sideReach = blocks.Reach != null ? blocks.Reach[i] : ClearRadius + MarkerGap;
            var aboveReach = blocks.Reach != null ? blocks.Reach[i] : AboveReach;
            var above = Anchor(screen[i], h, 0, sideReach, aboveReach);
            var aboveClear = Clear(i, above, h, viewport, count, screen, eligible, open, center, half, blocks);
            var aboveStacked = aboveClear && Stacked(i, above, h, count, screen, eligible);
            // A name with its own reach (the plateless names of visual identity step 6) may also sit on a diagonal
            // of its dot, as the last choice; the old plates keep their four sides.
            var sides = blocks.Reach != null ? SideCount : 4;
            if (held >= 0 && held < sides)
            {
                var heldCenter = Anchor(screen[i], h, held, sideReach, aboveReach);
                var heldStacked = held == 0 && Stacked(i, heldCenter, h, count, screen, eligible);
                if (!heldStacked && Clear(i, heldCenter, h, viewport, count, screen, eligible, open, center, half, blocks))
                {
                    at = heldCenter;
                    placed = true;
                }
            }

            if (!placed && aboveClear && !aboveStacked)
            {
                at = above;
                held = 0;
                placed = true;
            }

            if (!placed && Inside(above, h, viewport))
            {
                for (var s = 1; s < 4; s++)
                {
                    var candidate = Anchor(screen[i], h, s, sideReach, aboveReach);
                    if (!Clear(i, candidate, h, viewport, count, screen, eligible, open, center, half, blocks))
                        continue;
                    at = candidate;
                    held = s;
                    placed = true;
                    break;
                }
            }

            if (!placed && aboveClear)
            {
                at = above;
                held = 0;
                placed = true;
            }

            // Boxed in on all four sides (Gaziantep between Adana, Kahramanmaraş and Şanlıurfa): a diagonal, under
            // the same rules as any other place (inside the viewport, off every dot, name and control).
            for (var s = 4; !placed && s < sides; s++)
            {
                var candidate = Anchor(screen[i], h, s, sideReach, aboveReach);
                if (!Clear(i, candidate, h, viewport, count, screen, eligible, open, center, half, blocks))
                    continue;
                at = candidate;
                held = s;
                placed = true;
            }

            if (!placed && selected)
            {
                at = Anchor(screen[i], h, 0, sideReach, aboveReach);
                at.x = Mathf.Clamp(at.x, viewport.xMin + h.x, viewport.xMax - h.x);
                at.y = Mathf.Clamp(at.y, viewport.yMin + h.y, viewport.yMax - h.y);
                held = 0;
                placed = true;
            }

            if (!placed)
            {
                side[i] = -1;
                return;
            }

            side[i] = held;
            open[i] = true;
            center[i] = at;
        }

        /// <summary>How much further out the player's own city may stand its name, in shares of its reach.</summary>
        const float FurtherStep = 0.75f;
        const int FurtherSteps = 3;

        /// <summary>The nearest clear place a little further from the dot, under the same rules as any other.</summary>
        static void PlaceFurther(int i, int count, Vector2[] screen, bool[] eligible, Vector2[] half, Rect viewport, bool[] open, Vector2[] center, Obstacles blocks)
        {
            for (var step = 1; step <= FurtherSteps; step++)
            {
                var reach = blocks.Reach[i] * (1f + FurtherStep * step);
                for (var s = 0; s < SideCount; s++)
                {
                    var candidate = Anchor(screen[i], half[i], s, reach, reach);
                    if (!Clear(i, candidate, half[i], viewport, count, screen, eligible, open, center, half, blocks))
                        continue;
                    open[i] = true;
                    center[i] = candidate;
                    return;
                }
            }
        }

        /// <summary>How far above its dot's centre a plate's lower edge sits with the plates' own sizes.</summary>
        public const float AboveReach = 22f;

        public static Vector2 Anchor(Vector2 marker, Vector2 half, int side)
        {
            return Anchor(marker, half, side, ClearRadius + MarkerGap, AboveReach);
        }

        /// <summary>Sides a name can take: 0 above, 1 right, 2 left, 3 below, then the diagonals 4 upper right, 5 lower right, 6 upper left, 7 lower left.</summary>
        public const int SideCount = 8;

        /// <summary>How much of its reach a diagonal name keeps on each axis: its near corner sits about one reach from the dot's centre.</summary>
        public const float DiagonalShare = 0.7071f;

        /// <summary>The centre of a name on <paramref name="side"/> of its dot, its near edge that far from the dot's centre.</summary>
        public static Vector2 Anchor(Vector2 marker, Vector2 half, int side, float sideReach, float aboveReach)
        {
            if (side >= 4 && side < SideCount)
            {
                var reach = sideReach * DiagonalShare;
                var x = side == 4 || side == 5 ? marker.x + half.x + reach : marker.x - half.x - reach;
                var y = side == 4 || side == 6 ? marker.y + half.y + reach : marker.y - half.y - reach;
                return new Vector2(x, y);
            }

            if (side == 1)
                return new Vector2(marker.x + half.x + sideReach, marker.y);
            if (side == 2)
                return new Vector2(marker.x - half.x - sideReach, marker.y);
            if (side == 3)
                return new Vector2(marker.x, marker.y - half.y - sideReach);
            return new Vector2(marker.x, marker.y + aboveReach + half.y);
        }

        public static bool Inside(Vector2 center, Vector2 half, Rect viewport)
        {
            return center.x - half.x >= viewport.xMin && center.y - half.y >= viewport.yMin &&
                   center.x + half.x <= viewport.xMax && center.y + half.y <= viewport.yMax;
        }

        /// <summary>True when two open plates overlap (with the same gaps the placement keeps).</summary>
        public static bool Overlap(Vector2 a, Vector2 aHalf, Vector2 b, Vector2 bHalf)
        {
            var delta = a - b;
            return Mathf.Abs(delta.x) < aHalf.x + bHalf.x + PlateGapX &&
                   Mathf.Abs(delta.y) < aHalf.y + bHalf.y + PlateGapY;
        }

        static bool Clear(
            int index,
            Vector2 at,
            Vector2 h,
            Rect viewport,
            int count,
            Vector2[] screen,
            bool[] eligible,
            bool[] open,
            Vector2[] center,
            Vector2[] half,
            Obstacles blocks)
        {
            var plate = new Rect(at.x - h.x, at.y - h.y, h.x * 2f, h.y * 2f);
            if (plate.xMin < viewport.xMin || plate.yMin < viewport.yMin || plate.xMax > viewport.xMax || plate.yMax > viewport.yMax)
                return false;

            for (var o = 0; o < blocks.Count; o++)
            {
                if (HitsObstacle(at, h, blocks.Rects[o]))
                    return false;
            }

            for (var i = 0; i < count; i++)
            {
                if (i == index || !eligible[i])
                    continue;
                if (RectHitsCircle(plate, screen[i], blocks.ClearRadius))
                    return false;
            }

            for (var i = 0; i < count; i++)
            {
                if (open[i] && Overlap(at, h, center[i], half[i]))
                    return false;
            }

            return true;
        }

        /// <summary>True when a plate at <paramref name="at"/> touches <paramref name="obstacle"/> (with the plate gaps).</summary>
        public static bool HitsObstacle(Vector2 at, Vector2 half, Rect obstacle)
        {
            if (obstacle.width <= 0f || obstacle.height <= 0f)
                return false;
            return at.x + half.x + PlateGapX > obstacle.xMin && at.x - half.x - PlateGapX < obstacle.xMax &&
                   at.y + half.y + PlateGapY > obstacle.yMin && at.y - half.y - PlateGapY < obstacle.yMax;
        }

        readonly struct Obstacles
        {
            public readonly Rect[] Rects;
            public readonly int Count;
            public readonly float ClearRadius;
            public readonly float[] Reach;

            public Obstacles(Rect[] rects, int count, float clearRadius, float[] reach)
            {
                Rects = rects;
                Count = rects == null ? 0 : count;
                ClearRadius = clearRadius;
                Reach = reach;
            }
        }

        static bool Stacked(int index, Vector2 at, Vector2 h, int count, Vector2[] screen, bool[] eligible)
        {
            var plateTop = at.y + h.y;
            var plateBottom = at.y - h.y;
            var comfort = h.y + h.y + StackComfort;
            for (var i = 0; i < count; i++)
            {
                if (i == index || !eligible[i])
                    continue;

                var marker = screen[i];
                if (marker.x < at.x - h.x - 12f || marker.x > at.x + h.x + 12f)
                    continue;

                var gap = marker.y > plateTop ? marker.y - plateTop : (marker.y < plateBottom ? plateBottom - marker.y : 0f);
                if (gap < comfort)
                    return true;
            }

            return false;
        }

        static bool RectHitsCircle(Rect rect, Vector2 c, float radius)
        {
            var x = c.x < rect.xMin ? rect.xMin : (c.x > rect.xMax ? rect.xMax : c.x);
            var y = c.y < rect.yMin ? rect.yMin : (c.y > rect.yMax ? rect.yMax : c.y);
            var dx = c.x - x;
            var dy = c.y - y;
            return dx * dx + dy * dy < radius * radius;
        }
    }
}
