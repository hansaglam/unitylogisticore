using LogistiCore.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace LogistiCore.Map
{
    /// <summary>
    /// Zoom windows, placement and collision for sea and ocean names. Zoom follows the same log2 orthographic
    /// scale as country labels, but it does not use the Türkiye city-label handoff. Water names yield to country
    /// names, city markers and plates, route lines, the grey road network, road-event icons and the HUD viewport.
    /// <para>
    /// Seas around Türkiye (owner decision, 13 Dec): the big seas (<see cref="MapWaterCatalog.WaterSize.Big"/>)
    /// sit in the middle of the visible part of a lane through the sea, letter-spaced so the name spans about
    /// <see cref="LaneShare"/> of it; the medium (Aegean) and small (Marmara) names sit on spots between the
    /// islands. On overlap a name tries its other positions and lanes or spots in catalog order, then hides at
    /// that zoom. Placement is pure screen maths over caller-owned arrays: deterministic and allocation-free.
    /// </para>
    /// </summary>
    public static class MapWaterLabels
    {
        public const int Capacity = 12;
        public const float WorldZoom = 2f;
        public const float GlyphFactor = 0.70f;
        public const float LineFactor = 1.08f;
        public const float LabelPad = 6f;
        public const float FontScale = 0.88f;
        public const float BlockerPad = 6f;
        public const float ViewportInset = 10f;

        /// <summary>Font size factors by size class: big seas are larger, Marmara smaller.</summary>
        public const float BigFont = 1.18f;
        public const float MediumFont = 1f;
        public const float SmallFont = 0.84f;

        /// <summary>A big sea's name aims at this share of its lane's visible length.</summary>
        public const float LaneShare = 0.6f;

        /// <summary>A big sea's name never takes more than this share of the visible lane.</summary>
        public const float LaneFit = 0.92f;

        /// <summary>Letter spacing between glyphs of a big sea's name, in ems of its own font.</summary>
        public const float TrackMin = 0.12f;
        public const float TrackMax = 1.6f;

        /// <summary>Medium names (the Aegean) are lightly spaced, in ems.</summary>
        public const float MediumTrack = 0.06f;

        public enum Reject : byte
        {
            Shown = 0,
            Scope = 1,
            Zoom = 2,
            Offscreen = 3,
            Viewport = 4,
            Blocker = 5,
            Occupied = 6,
            Unnamed = 7,
            Route = 8
        }

        /// <summary>
        /// Route and road polylines in screen pixels (delivery routes, the route preview and the grey road pieces in
        /// view, <see cref="MapWaterRoadLines"/>; a hit rejects with <see cref="Reject.Route"/>): line <c>j</c> is <c>Points[Start[j] .. Start[j] + Length[j] - 1]</c>
        /// with bounds <c>Bounds[j]</c>. A name keeps <see cref="Pad"/> pixels from every segment.
        /// <c>StateRoad[j]</c> (optional; null means none) marks a grey state-road (devlet yolu) piece: it blocks
        /// every name except those that pass state roads (<see cref="PassesStateRoads"/>, Marmara only).
        /// </summary>
        public struct Lines
        {
            public Vector2[] Points;
            public int[] Start;
            public int[] Length;
            public Rect[] Bounds;
            public bool[] StateRoad;
            public int Count;
            public float Pad;
        }

        static readonly int MarmaraIndex = MapWaterCatalog.IndexOf("marmara_sea");

        /// <summary>
        /// True for the one name grey state roads do not block (owner decision, 13 Dec): the Sea of Marmara, whose
        /// small basin is ringed by state roads on a phone. Motorways, routes and every other blocker still block
        /// it; every other sea keeps clear of both road classes.
        /// </summary>
        public static bool PassesStateRoads(int index)
        {
            return index >= 0 && index == MarmaraIndex;
        }

        public const int PlaceSlots = MapWaterCatalog.MaxPlaces;

        /// <summary>
        /// Where along the visible lane a blocked big-sea name tries next (share of the free length, tight spacing):
        /// near the middle first, then toward the ends. A grey road or a route crossing the middle moves the name
        /// along instead of hiding it.
        /// </summary>
        static readonly float[] LaneShares = { 0.35f, 0.65f, 0.2f, 0.8f, 0.05f, 0.95f };

        /// <summary>
        /// When every position on the lane itself is blocked, the positions are tried again this many line heights
        /// to either side of the lane (still inside the map): a name that grazes a coastal road steps off it.
        /// </summary>
        static readonly float[] LaneShifts = { 0f, 0.6f, -0.6f };

        /// <summary>
        /// A blocked medium or small name (spots) tries these shifts of its label, as shares of its width (x) and
        /// line height (y): west, east, south, north. The spot stays inside the label, between the islands.
        /// </summary>
        static readonly Vector2[] SpotShifts = { Vector2.zero, new Vector2(-0.4f, 0f), new Vector2(0.4f, 0f), new Vector2(0f, -0.45f), new Vector2(0f, 0.45f) };

        /// <summary>Positions on one lane line: the middle plus <see cref="LaneShares"/>.</summary>
        public const int LanePositions = 7;

        static Reject[] _reasons = new Reject[32];
        static float[] _tracking = new float[32];
        static int[] _place = new int[32];
        static int[] _position = new int[32];
        static Vector2[] _worldFrom;
        static Vector2[] _worldTo;

        public static Reject ReasonOf(int index)
        {
            if (index < 0 || index >= _reasons.Length)
                return Reject.Offscreen;
            return _reasons[index];
        }

        /// <summary>Letter spacing, in screen pixels between glyphs, of the last placement of a water name.</summary>
        public static float TrackingOf(int index)
        {
            return index >= 0 && index < _tracking.Length ? _tracking[index] : 0f;
        }

        /// <summary>Which of the entry's places (lane or spot, catalog order) the last placement used, or −1.</summary>
        public static int PlaceOf(int index)
        {
            return index >= 0 && index < _place.Length ? _place[index] : -1;
        }

        /// <summary>
        /// Position along a lane of the last placement: 0 the middle, then <see cref="LaneShares"/> in order
        /// (1 and 2 near the middle, 3 and 4 toward the ends, 5 and 6 at the ends; odd toward the lane's start),
        /// plus <see cref="LanePositions"/> for each step to the side of the lane. For a spot: 0 on the spot,
        /// 1–4 shifted west, east, south or north.
        /// </summary>
        public static int PositionOf(int index)
        {
            return index >= 0 && index < _position.Length ? _position[index] : -1;
        }

        public static float Zoom(float orthographicSize, float worldSize)
        {
            if (orthographicSize < 0.0001f || worldSize < 0.0001f)
                return 0f;

            return WorldZoom + Mathf.Log(worldSize / orthographicSize, 2f);
        }

        public static float HoldZoom(float previousZoom, float previousSize, float size, float rawZoom)
        {
            return MapCountryLabels.HoldZoom(previousZoom, previousSize, size, rawZoom);
        }

        public static bool Shows(in MapWaterCatalog.Entry entry, float zoom, MapScope scope)
        {
            if (!MapWaterCatalog.InScope(entry, scope))
                return false;
            if (zoom + 0.0001f < entry.MinZoom)
                return false;
            return zoom <= entry.MaxZoom + 0.0001f;
        }

        public static float SizeFactor(MapWaterCatalog.WaterSize size)
        {
            switch (size)
            {
                case MapWaterCatalog.WaterSize.Big:
                    return BigFont;
                case MapWaterCatalog.WaterSize.Small:
                    return SmallFont;
                default:
                    return MediumFont;
            }
        }

        /// <summary>The canvas font size of an entry: the base water size scaled by its size class.</summary>
        public static int FontSize(int baseSize, MapWaterCatalog.WaterSize size)
        {
            var scaled = Mathf.RoundToInt(baseSize * SizeFactor(size));
            return scaled < 12 ? 12 : scaled;
        }

        public static string Name(in MapWaterCatalog.Entry entry, string locale)
        {
            if (string.IsNullOrEmpty(entry.Key))
                return string.Empty;

            var database = LocalizationSettings.StringDatabase;
            var available = LocalizationSettings.AvailableLocales;
            if (database == null || available == null)
                return string.Empty;

            var identifier = new LocaleIdentifier(LocaleCodes.NormalizeSelection(locale));
            var selected = available.GetLocale(identifier);
            var table = selected != null ? database.GetTable(MapContent.Table, selected) as StringTable : null;

            if (table == null)
                return string.Empty;

            var item = table.GetEntry(entry.Key);
            if (item == null)
                return string.Empty;

            var text = item.GetLocalizedString();
            return string.IsNullOrWhiteSpace(text) ? string.Empty : text;
        }

        public static float Width(string name, float glyph)
        {
            if (string.IsNullOrEmpty(name) || glyph < 0.01f)
                return 8f;

            return name.Length * glyph + LabelPad;
        }

        /// <summary>Glyphs that take letter spacing: every character but whitespace.</summary>
        public static int Glyphs(string name)
        {
            if (string.IsNullOrEmpty(name))
                return 0;

            var count = 0;
            for (var i = 0; i < name.Length; i++)
            {
                if (!char.IsWhiteSpace(name[i]))
                    count++;
            }

            return count;
        }

        /// <summary>
        /// Projects every entry's places to screen pixels into flat arrays of
        /// <c>MapWaterCatalog.All.Length * PlaceSlots</c> (entry <c>i</c>, place <c>k</c> at <c>i * PlaceSlots + k</c>).
        /// Unused slots are NaN.
        /// </summary>
        public static void ProjectPlaces(
            Vector2 cameraCenter,
            float unitsPerPixel,
            float screenWidth,
            float screenHeight,
            Vector2[] from,
            Vector2[] to)
        {
            var waters = MapWaterCatalog.All;
            var slots = waters.Length * PlaceSlots;
            if (from == null || to == null || from.Length < slots || to.Length < slots)
                return;

            EnsureWorld();
            for (var i = 0; i < slots; i++)
            {
                var a = _worldFrom[i];
                if (float.IsNaN(a.x))
                {
                    from[i] = new Vector2(float.NaN, float.NaN);
                    to[i] = from[i];
                    continue;
                }

                from[i] = MapMarkerLod.ToScreen(a, cameraCenter, unitsPerPixel, screenWidth, screenHeight);
                to[i] = MapMarkerLod.ToScreen(_worldTo[i], cameraCenter, unitsPerPixel, screenWidth, screenHeight);
            }
        }

        static void EnsureWorld()
        {
            var waters = MapWaterCatalog.All;
            var slots = waters.Length * PlaceSlots;
            if (_worldFrom != null && _worldFrom.Length == slots)
                return;

            var from = new Vector2[slots];
            var to = new Vector2[slots];
            for (var i = 0; i < waters.Length; i++)
            {
                var places = waters[i].Places;
                for (var k = 0; k < PlaceSlots; k++)
                {
                    var slot = i * PlaceSlots + k;
                    if (k >= places.Length
                        || !MapProjection.TryProject(places[k].FromLatitude, places[k].FromLongitude, out from[slot])
                        || !MapProjection.TryProject(places[k].ToLatitude, places[k].ToLongitude, out to[slot]))
                    {
                        from[slot] = new Vector2(float.NaN, float.NaN);
                        to[slot] = from[slot];
                    }
                }
            }

            _worldTo = to;
            _worldFrom = from;
        }

        /// <summary>
        /// Chooses the water names to show. <paramref name="from"/> and <paramref name="to"/> hold every entry's
        /// places in screen pixels (see <see cref="ProjectPlaces"/>). <paramref name="glyph"/> and
        /// <paramref name="line"/> are the base size's glyph advance and line height in screen pixels; an entry's
        /// size class scales both. <paramref name="measured"/> optionally holds each name's natural width in screen
        /// pixels at its own size (padding included). Results: <paramref name="chosen"/> entry indices and
        /// <paramref name="occupied"/> label rectangles (collision gaps included), plus <see cref="TrackingOf"/>,
        /// <see cref="PlaceOf"/>, <see cref="PositionOf"/> and <see cref="ReasonOf"/> per entry.
        /// </summary>
        public static int Choose(
            float zoom,
            MapScope scope,
            Vector2[] from,
            Vector2[] to,
            string[] names,
            float glyph,
            float[] measured,
            float line,
            Rect viewport,
            Rect[] blockers,
            int blockerCount,
            in Lines lines,
            int[] chosen,
            Rect[] occupied)
        {
            if (chosen == null || occupied == null)
                return 0;

            var waters = MapWaterCatalog.All;
            if (_reasons.Length < waters.Length)
            {
                _reasons = new Reject[waters.Length];
                _tracking = new float[waters.Length];
                _place = new int[waters.Length];
                _position = new int[waters.Length];
            }

            for (var i = 0; i < waters.Length; i++)
            {
                _reasons[i] = Reject.Scope;
                _tracking[i] = 0f;
                _place[i] = -1;
                _position[i] = -1;
            }

            var count = 0;
            var limit = chosen.Length < occupied.Length ? chosen.Length : occupied.Length;
            if (limit > Capacity)
                limit = Capacity;

            var hole = Inset(viewport, ViewportInset);
            for (var rank = 0; rank <= 3 && count < limit; rank++)
            {
                for (var i = 0; i < waters.Length && count < limit; i++)
                {
                    var entry = waters[i];
                    if (entry.Rank != rank)
                        continue;
                    if (!Shows(entry, zoom, scope))
                    {
                        _reasons[i] = MapWaterCatalog.InScope(entry, scope) ? Reject.Zoom : Reject.Scope;
                        continue;
                    }

                    var name = names != null && i < names.Length ? names[i] : null;
                    if (string.IsNullOrEmpty(name))
                    {
                        _reasons[i] = Reject.Unnamed;
                        continue;
                    }

                    var factor = SizeFactor(entry.Size);
                    var lineHeight = line * factor;
                    var em = glyph / GlyphFactor * factor;
                    var natural = measured != null && i < measured.Length && measured[i] > 1f
                        ? measured[i]
                        : Width(name, glyph * factor);
                    var gaps = Glyphs(name) - 1;
                    if (gaps < 1)
                        gaps = 1;

                    var reason = Reject.Offscreen;
                    var placed = false;
                    var passStateRoads = PassesStateRoads(i);
                    var places = entry.Places;
                    for (var k = 0; k < places.Length && k < PlaceSlots && !placed; k++)
                    {
                        var slot = i * PlaceSlots + k;
                        if (from == null || to == null || slot >= from.Length || slot >= to.Length)
                            break;

                        var a = from[slot];
                        var b = to[slot];
                        if (float.IsNaN(a.x) || float.IsNaN(a.y) || float.IsNaN(b.x) || float.IsNaN(b.y))
                            continue;

                        Reject why;
                        Rect bounds;
                        float tracking;
                        int position;
                        placed = places[k].IsLane
                            ? TryLane(a, b, hole, natural, gaps, em, lineHeight, entry.Rank, occupied, count, blockers, blockerCount, lines, passStateRoads, out bounds, out tracking, out position, out why)
                            : TrySpot(a, hole, natural, gaps, entry.Size == MapWaterCatalog.WaterSize.Medium ? MediumTrack * em : 0f, lineHeight, entry.Rank, occupied, count, blockers, blockerCount, lines, passStateRoads, out bounds, out tracking, out position, out why);
                        if (placed)
                        {
                            chosen[count] = i;
                            occupied[count] = bounds;
                            _tracking[i] = tracking;
                            _place[i] = k;
                            _position[i] = position;
                            _reasons[i] = Reject.Shown;
                            count++;
                        }
                        else if (Progress(why) > Progress(reason))
                        {
                            reason = why;
                        }
                    }

                    if (!placed)
                        _reasons[i] = reason;
                }
            }

            return count;
        }

        static bool TryLane(
            Vector2 a,
            Vector2 b,
            Rect hole,
            float natural,
            int gaps,
            float em,
            float lineHeight,
            int rank,
            Rect[] occupied,
            int occupiedCount,
            Rect[] blockers,
            int blockerCount,
            in Lines lines,
            bool passStateRoads,
            out Rect bounds,
            out float tracking,
            out int position,
            out Reject why)
        {
            bounds = default;
            tracking = 0f;
            position = -1;
            why = Reject.Offscreen;

            // The whole label must fit vertically, so the lane is clipped to the hole less half a line.
            var halfHeight = lineHeight * 0.5f + MapCountryLabels.CollisionGapY;
            var inner = new Rect(
                hole.xMin + MapCountryLabels.CollisionGapX,
                hole.yMin + halfHeight,
                hole.width - MapCountryLabels.CollisionGapX * 2f,
                hole.height - halfHeight * 2f);
            if (inner.width < 8f || inner.height < 0f || !Clip(a, b, inner, out var t0, out var t1))
                return false;

            var p0 = a + (b - a) * t0;
            var p1 = a + (b - a) * t1;
            var length = (p1 - p0).magnitude;
            var tight = TrackMin * em;
            var wide = (length * LaneShare - natural) / gaps;
            if (wide < tight)
                wide = tight;
            if (wide > TrackMax * em)
                wide = TrackMax * em;

            why = Reject.Viewport;
            var normal = length < 0.01f ? Vector2.up : new Vector2(-(p1.y - p0.y), p1.x - p0.x) / length;
            for (var shift = 0; shift < LaneShifts.Length; shift++)
            {
                var offset = normal * (LaneShifts[shift] * lineHeight);
                for (var pass = 0; pass < 2 + LaneShares.Length; pass++)
                {
                    var spacing = pass == 0 ? wide : tight;
                    if (pass == 1 && wide - tight < 0.01f)
                        continue;

                    var width = natural + spacing * gaps;
                    if (width > length * LaneFit)
                    {
                        if (pass == 0)
                            continue;
                        why = Reject.Viewport;
                        return false;
                    }

                    var free = length - width;
                    if (pass >= 2 && free < 2f)
                        break;

                    var share = pass < 2 ? 0.5f : LaneShares[pass - 2];
                    var along = length < 0.01f ? 0.5f : (width * 0.5f + free * share) / length;
                    var center = p0 + (p1 - p0) * along + offset;
                    var candidate = MapCountryLabels.LabelRect(center, width, lineHeight);
                    if (shift > 0 && !Inside(candidate, hole))
                        continue;

                    var blocked = Blocked(candidate, rank, occupied, occupiedCount, blockers, blockerCount, lines, passStateRoads);
                    if (blocked == Reject.Shown)
                    {
                        bounds = candidate;
                        tracking = spacing;
                        position = (pass < 2 ? 0 : pass - 1) + shift * LanePositions;
                        why = Reject.Shown;
                        return true;
                    }

                    if (Progress(blocked) > Progress(why))
                        why = blocked;
                }
            }

            return false;
        }

        static bool TrySpot(
            Vector2 point,
            Rect hole,
            float natural,
            int gaps,
            float spacing,
            float lineHeight,
            int rank,
            Rect[] occupied,
            int occupiedCount,
            Rect[] blockers,
            int blockerCount,
            in Lines lines,
            bool passStateRoads,
            out Rect bounds,
            out float tracking,
            out int position,
            out Reject why)
        {
            bounds = default;
            tracking = 0f;
            position = -1;
            if (!hole.Contains(point))
            {
                why = Reject.Offscreen;
                return false;
            }

            var width = natural + spacing * gaps;
            why = Reject.Viewport;
            for (var shift = 0; shift < SpotShifts.Length; shift++)
            {
                var at = point + new Vector2(SpotShifts[shift].x * width, SpotShifts[shift].y * lineHeight);
                var candidate = MapCountryLabels.LabelRect(at, width, lineHeight);
                if (!TryFitViewport(ref candidate, hole, lineHeight * 2.4f))
                    continue;

                var blocked = Blocked(candidate, rank, occupied, occupiedCount, blockers, blockerCount, lines, passStateRoads);
                if (blocked == Reject.Shown)
                {
                    bounds = candidate;
                    tracking = spacing;
                    position = shift;
                    why = Reject.Shown;
                    return true;
                }

                if (Progress(blocked) > Progress(why))
                    why = blocked;
            }

            return false;
        }

        static bool Inside(Rect bounds, Rect hole)
        {
            return bounds.xMin >= hole.xMin - 0.01f && bounds.xMax <= hole.xMax + 0.01f
                && bounds.yMin >= hole.yMin - 0.01f && bounds.yMax <= hole.yMax + 0.01f;
        }

        static Reject Blocked(Rect bounds, int rank, Rect[] occupied, int occupiedCount, Rect[] blockers, int blockerCount, in Lines lines, bool passStateRoads)
        {
            if (Hits(bounds, occupied, occupiedCount, 0f))
                return Reject.Occupied;
            if (Hits(bounds, blockers, blockerCount, rank == 0 ? BlockerPad : 0f))
                return Reject.Blocker;
            if (HitsLines(bounds, lines, passStateRoads))
                return Reject.Route;
            return Reject.Shown;
        }

        static int Progress(Reject reason)
        {
            switch (reason)
            {
                case Reject.Viewport:
                    return 1;
                case Reject.Occupied:
                    return 2;
                case Reject.Blocker:
                case Reject.Route:
                    return 3;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// Clips segment <paramref name="a"/>–<paramref name="b"/> to <paramref name="rect"/> (Liang–Barsky).
        /// <paramref name="t0"/> and <paramref name="t1"/> are the kept share of the segment. A point segment is
        /// kept when it is inside.
        /// </summary>
        public static bool Clip(Vector2 a, Vector2 b, Rect rect, out float t0, out float t1)
        {
            t0 = 0f;
            t1 = 1f;
            var dx = b.x - a.x;
            var dy = b.y - a.y;
            if (!ClipEdge(-dx, a.x - rect.xMin, ref t0, ref t1))
                return false;
            if (!ClipEdge(dx, rect.xMax - a.x, ref t0, ref t1))
                return false;
            if (!ClipEdge(-dy, a.y - rect.yMin, ref t0, ref t1))
                return false;
            if (!ClipEdge(dy, rect.yMax - a.y, ref t0, ref t1))
                return false;
            return t0 <= t1;
        }

        static bool ClipEdge(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 1e-6f)
                return q >= 0f;

            var r = q / p;
            if (p < 0f)
            {
                if (r > t1)
                    return false;
                if (r > t0)
                    t0 = r;
            }
            else
            {
                if (r < t0)
                    return false;
                if (r < t1)
                    t1 = r;
            }

            return true;
        }

        /// <summary>True when any route segment comes within the lines' pad of <paramref name="bounds"/>.</summary>
        public static bool HitsLines(Rect bounds, in Lines lines)
        {
            return HitsLines(bounds, lines, false);
        }

        /// <summary>
        /// As <see cref="HitsLines(Rect, in Lines)"/>; with <paramref name="passStateRoads"/> the lines marked
        /// <c>StateRoad</c> are left out (the Marmara name).
        /// </summary>
        public static bool HitsLines(Rect bounds, in Lines lines, bool passStateRoads)
        {
            if (lines.Points == null || lines.Start == null || lines.Length == null || lines.Count <= 0)
                return false;

            var pad = lines.Pad > 0f ? lines.Pad : 0f;
            var grown = new Rect(bounds.xMin - pad, bounds.yMin - pad, bounds.width + pad * 2f, bounds.height + pad * 2f);
            for (var j = 0; j < lines.Count && j < lines.Start.Length && j < lines.Length.Length; j++)
            {
                if (lines.Bounds != null && j < lines.Bounds.Length && !MapCountryLabels.Overlaps(grown, lines.Bounds[j]))
                    continue;
                if (passStateRoads && lines.StateRoad != null && j < lines.StateRoad.Length && lines.StateRoad[j])
                    continue;

                var start = lines.Start[j];
                var end = start + lines.Length[j];
                if (start < 0 || end > lines.Points.Length)
                    continue;
                if (lines.Length[j] == 1 && grown.Contains(lines.Points[start]))
                    return true;

                for (var p = start + 1; p < end; p++)
                {
                    if (Clip(lines.Points[p - 1], lines.Points[p], grown, out _, out _))
                        return true;
                }
            }

            return false;
        }

        static Rect Inset(Rect viewport, float inset)
        {
            var pad = inset < 0f ? 0f : inset;
            var width = viewport.width - pad * 2f;
            if (width < 8f)
                return viewport;
            return new Rect(viewport.xMin + pad, viewport.yMin, width, viewport.height);
        }

        static bool TryFitViewport(ref Rect bounds, Rect viewport, float maxNudge)
        {
            var dx = 0f;
            var dy = 0f;
            if (bounds.xMin < viewport.xMin)
                dx = viewport.xMin - bounds.xMin;
            else if (bounds.xMax > viewport.xMax)
                dx = viewport.xMax - bounds.xMax;
            if (bounds.yMin < viewport.yMin)
                dy = viewport.yMin - bounds.yMin;
            else if (bounds.yMax > viewport.yMax)
                dy = viewport.yMax - bounds.yMax;
            if (dx * dx + dy * dy > maxNudge * maxNudge)
                return false;

            bounds.x += dx;
            bounds.y += dy;
            return bounds.xMin >= viewport.xMin - 0.01f && bounds.xMax <= viewport.xMax + 0.01f
                && bounds.yMin >= viewport.yMin - 0.01f && bounds.yMax <= viewport.yMax + 0.01f;
        }

        static bool Hits(Rect bounds, Rect[] rects, int count, float pad)
        {
            if (rects == null)
                return false;

            var limit = count < rects.Length ? count : rects.Length;
            for (var i = 0; i < limit; i++)
            {
                var other = rects[i];
                if (pad > 0.01f)
                    other = new Rect(other.xMin - pad, other.yMin - pad, other.width + pad * 2f, other.height + pad * 2f);
                if (MapCountryLabels.Overlaps(bounds, other))
                    return true;
            }

            return false;
        }
    }
}
