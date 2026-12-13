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
            for (var i = 0; i < count; i++)
                open[i] = false;

            if (obstacles == null || obstacleCount < 0)
                obstacleCount = 0;
            else if (obstacleCount > obstacles.Length)
                obstacleCount = obstacles.Length;
            var blocks = new Obstacles(obstacles, obstacleCount);
            if (selected >= 0 && selected < count && eligible[selected])
                PlaceOne(selected, true, count, screen, eligible, half, viewport, side, open, center, blocks);

            for (var n = 0; n < count; n++)
            {
                var i = order[n];
                if (i == selected || i < 0 || i >= count || !eligible[i])
                    continue;
                PlaceOne(i, false, count, screen, eligible, half, viewport, side, open, center, blocks);
            }

            for (var i = 0; i < count; i++)
            {
                if (!open[i])
                    side[i] = -1;
            }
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
            var above = Anchor(screen[i], h, 0);
            var aboveClear = Clear(i, above, h, viewport, count, screen, eligible, open, center, half, blocks);
            var aboveStacked = aboveClear && Stacked(i, above, h, count, screen, eligible);
            if (held >= 0 && held < 4)
            {
                var heldCenter = Anchor(screen[i], h, held);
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
                    var candidate = Anchor(screen[i], h, s);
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

            if (!placed && selected)
            {
                at = Anchor(screen[i], h, 0);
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

        public static Vector2 Anchor(Vector2 marker, Vector2 half, int side)
        {
            if (side == 1)
                return new Vector2(marker.x + half.x + ClearRadius + MarkerGap, marker.y);
            if (side == 2)
                return new Vector2(marker.x - half.x - ClearRadius - MarkerGap, marker.y);
            if (side == 3)
                return new Vector2(marker.x, marker.y - half.y - ClearRadius - MarkerGap);
            return new Vector2(marker.x, marker.y + 16f + half.y + 6f);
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
                if (RectHitsCircle(plate, screen[i], ClearRadius))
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

            public Obstacles(Rect[] rects, int count)
            {
                Rects = rects;
                Count = rects == null ? 0 : count;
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
