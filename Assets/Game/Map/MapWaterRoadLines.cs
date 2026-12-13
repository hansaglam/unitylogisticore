using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The grey road network (<see cref="MapRoadNetworkLayer"/>: motorway and state-road corridors) as lines the
    /// sea names keep clear of (owner decision, 13 Dec). Built once: every corridor of <see cref="MapRoadNetwork"/>
    /// is projected to map world units and cut into short pieces of at most <see cref="PieceSegments"/> segments,
    /// each with its world bounds. A pose then appends only the pieces that reach into the screen as screen
    /// polylines to <see cref="MapWaterLabels.Lines"/>, so the names treat them like delivery routes (same pad).
    /// Each piece keeps its road class: state-road pieces are marked in <c>Lines.StateRoad</c>, so the Marmara name
    /// passes them while motorways still block it (owner decision, 13 Dec). Engine-free and allocation-free after construction.
    /// </summary>
    public sealed class MapWaterRoadLines
    {
        /// <summary>The most segments in one piece; short pieces keep the in-view test and the collision test tight.</summary>
        public const int PieceSegments = 12;

        readonly Vector2[] _world;
        readonly int[] _start;
        readonly int[] _length;
        readonly Rect[] _bounds;
        readonly bool[] _stateRoad;

        /// <summary>The road network of <see cref="MapRoadNetwork"/> (all corridors, both road classes).</summary>
        public MapWaterRoadLines()
            : this(NetworkLines(), NetworkStateRoads())
        {
        }

        /// <summary>Custom world polylines (tests), all motorways.</summary>
        internal MapWaterRoadLines(Vector2[][] worldLines)
            : this(worldLines, null)
        {
        }

        /// <summary>
        /// Custom world polylines (tests); <paramref name="stateRoads"/>[i] marks line i a state road (null: none).
        /// </summary>
        internal MapWaterRoadLines(Vector2[][] worldLines, bool[] stateRoads)
        {
            var points = 0;
            var pieces = 0;
            for (var i = 0; i < worldLines.Length; i++)
            {
                var count = worldLines[i] != null ? worldLines[i].Length : 0;
                if (count < 2)
                    continue;
                var segments = count - 1;
                var cut = (segments + PieceSegments - 1) / PieceSegments;
                pieces += cut;
                points += segments + cut;
            }

            _world = new Vector2[points];
            _start = new int[pieces];
            _length = new int[pieces];
            _bounds = new Rect[pieces];
            _stateRoad = new bool[pieces];
            var at = 0;
            var piece = 0;
            for (var i = 0; i < worldLines.Length; i++)
            {
                var line = worldLines[i];
                if (line == null || line.Length < 2)
                    continue;

                for (var first = 0; first < line.Length - 1; first += PieceSegments)
                {
                    var last = first + PieceSegments < line.Length - 1 ? first + PieceSegments : line.Length - 1;
                    _start[piece] = at;
                    _length[piece] = last - first + 1;
                    _stateRoad[piece] = stateRoads != null && i < stateRoads.Length && stateRoads[i];
                    var min = line[first];
                    var max = line[first];
                    for (var p = first; p <= last; p++)
                    {
                        _world[at] = line[p];
                        min = Vector2.Min(min, line[p]);
                        max = Vector2.Max(max, line[p]);
                        at++;
                    }

                    _bounds[piece] = new Rect(min, max - min);
                    piece++;
                }
            }
        }

        /// <summary>Pieces (polylines) in all; the most entries one pose can append.</summary>
        public int PieceCount => _start.Length;

        /// <summary>Points in all; the most points one pose can write.</summary>
        public int PointCount => _world.Length;

        /// <summary>
        /// True when the grey lines show for a camera of <paramref name="orthographicSize"/> on a screen of
        /// <paramref name="aspect"/> (the layer's rule: country scale and closer). They do not block names otherwise.
        /// </summary>
        public static bool Shows(float orthographicSize, float aspect)
        {
            MapFrames.Turkey(out var min, out var max);
            MapViewMath.Fit(min, max, aspect, MapFrames.TurkeyFocusPadding, out _, out var frame);
            return MapRoadNetworkLayer.ShowsAt(orthographicSize, frame);
        }

        /// <summary>
        /// Appends the pieces that reach into the screen (grown by <c>lines.Pad</c>) as screen polylines at entry
        /// <c>lines.Count</c>, writing points from <paramref name="pointOffset"/>, and raises <c>lines.Count</c>.
        /// The caller checks <see cref="Shows"/>. The arrays need room for <see cref="PieceCount"/> more entries
        /// and <see cref="PointCount"/> points; pieces that do not fit are left out. Returns the pieces appended.
        /// </summary>
        public int Append(Vector2 center, float units, int width, int height, ref MapWaterLabels.Lines lines, int pointOffset)
        {
            if (lines.Points == null || lines.Start == null || lines.Length == null || lines.Bounds == null)
                return 0;

            var scale = units < 0.000001f ? 1f : units;
            var w = width < 1 ? 1f : width;
            var h = height < 1 ? 1f : height;
            var pad = (lines.Pad > 0f ? lines.Pad : 0f) * scale;
            var halfX = w * 0.5f * scale + pad;
            var halfY = h * 0.5f * scale + pad;
            var view = new Rect(center.x - halfX, center.y - halfY, halfX * 2f, halfY * 2f);
            var entry = lines.Count < 0 ? 0 : lines.Count;
            var at = pointOffset < 0 ? 0 : pointOffset;
            var appended = 0;
            for (var piece = 0; piece < _start.Length; piece++)
            {
                if (!MapCountryLabels.Overlaps(view, _bounds[piece]))
                    continue;

                var count = _length[piece];
                if (entry >= lines.Start.Length || entry >= lines.Length.Length || entry >= lines.Bounds.Length
                    || at + count > lines.Points.Length)
                    break;

                var first = _start[piece];
                var minX = float.MaxValue;
                var minY = float.MaxValue;
                var maxX = float.MinValue;
                var maxY = float.MinValue;
                for (var p = 0; p < count; p++)
                {
                    var screen = MapMarkerLod.ToScreen(_world[first + p], center, units, width, height);
                    lines.Points[at + p] = screen;
                    if (screen.x < minX)
                        minX = screen.x;
                    if (screen.y < minY)
                        minY = screen.y;
                    if (screen.x > maxX)
                        maxX = screen.x;
                    if (screen.y > maxY)
                        maxY = screen.y;
                }

                lines.Start[entry] = at;
                lines.Length[entry] = count;
                lines.Bounds[entry] = new Rect(minX, minY, maxX - minX, maxY - minY);
                if (lines.StateRoad != null && entry < lines.StateRoad.Length)
                    lines.StateRoad[entry] = _stateRoad[piece];
                entry++;
                at += count;
                appended++;
            }

            lines.Count = entry;
            return appended;
        }

        /// <summary>State-road pieces in all (the rest are motorways).</summary>
        public int StateRoadPieceCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _stateRoad.Length; i++)
                {
                    if (_stateRoad[i])
                        count++;
                }

                return count;
            }
        }

        static bool[] NetworkStateRoads()
        {
            var edges = MapRoadNetwork.Edges;
            var stateRoads = new bool[edges.Length];
            for (var e = 0; e < edges.Length; e++)
                stateRoads[e] = !edges[e].Motorway;
            return stateRoads;
        }

        static Vector2[][] NetworkLines()
        {
            var edges = MapRoadNetwork.Edges;
            var lines = new Vector2[edges.Length][];
            for (var e = 0; e < edges.Length; e++)
            {
                var edge = edges[e];
                if (edge.Count < 2)
                    continue;
                var points = new Vector2[edge.Count];
                for (var p = 0; p < edge.Count; p++)
                {
                    var lonLat = MapRoadNetwork.EdgePoint(edge, p);
                    points[p] = MapProjection.Project(lonLat.y, lonLat.x);
                }

                lines[e] = points;
            }

            return lines;
        }
    }
}
