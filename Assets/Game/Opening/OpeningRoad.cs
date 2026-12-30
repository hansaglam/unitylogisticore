using UnityEngine;

namespace LogistiCore.Opening
{
    /// <summary>
    /// The painted L with its foot made longer. The road picture has one vanishing point, so the same road further on is
    /// the same picture made bigger about that point: copies of the foot, each a step bigger and faded into the one before,
    /// then the painted end. All from one picture, cut into convex pieces.
    /// </summary>
    static class OpeningRoad
    {
        const float Size = 1000f;

        // Where along the foot (picture x of its lower front edge) a copy begins and ends, and how long it fades in.
        const float From = 470f;
        const float To = 640f;
        const float Fade = 60f;

        /// <summary>The wall is painted above this line, over everything.</summary>
        const float WallLine = 241f;

        /// <summary>The far edge's slope, seen from the vanishing point.</summary>
        const float FarSlope = 0.34224f;

        static readonly Vector2 FadeWay = new Vector2(0.522f, 1.257f);
        static readonly Vector2[] EndCut = Cut(To);

        // The piece being cut: room for a quad and every cut made on it.
        static readonly Vector2[] Piece = new Vector2[16];
        static readonly Vector2[] Spare = new Vector2[16];
        static int _corners;

        static Vector2 Vanish => OpeningTruck.Vanish;

        /// <summary>The road's lower front edge at a picture x.</summary>
        static float Front(float x) => 808f + 0.3805f * (x - 672f);

        static float Far(float x) => Vanish.y + FarSlope * (x - Vanish.x);

        /// <summary>A straight cut across the foot: its far end, its front edge, its bottom.</summary>
        static Vector2[] Cut(float x)
        {
            var k = (x - Vanish.x) / (672f - Vanish.x);
            var y = Front(x);
            return new[] { new Vector2(x + 176f * k + 40f, y - 73f * k - 16.6f), new Vector2(x, y), new Vector2(x, y + 230f) };
        }

        public static void Paint(OpeningSheet sheet, in OpeningPlacing placing, float longer, float alpha)
        {
            var end = EndCut;
            // The painted L up to the cut.
            Take(new Vector2(0f, WallLine), new Vector2(482f, WallLine), new Vector2(482f, Size), new Vector2(0f, Size));
            Add(sheet, placing, 1f, alpha, 0);
            Take(new Vector2(482f, Far(482f)), new Vector2(end[0].x + 1f, Far(end[0].x + 1f)), new Vector2(end[1].x + 1f, end[1].y), new Vector2(482f, Front(482f)));
            Add(sheet, placing, 1f, alpha, 0);
            Take(new Vector2(482f, Front(482f)), new Vector2(end[1].x + 1f, end[1].y), new Vector2(end[1].x + 1f, Size), new Vector2(482f, Size));
            Add(sheet, placing, 1f, alpha, 0);

            // The same road, further on.
            var grown = (To - Vanish.x + longer) / (To - Vanish.x);
            if (longer > 0f)
            {
                var step = (To - Vanish.x) / (From - Vanish.x);
                var copies = Mathf.CeilToInt(Mathf.Log(grown) / Mathf.Log(step));
                var scale = 1f;
                for (var i = 0; i < copies; i++)
                {
                    scale *= step;
                    Tile(sheet, placing, scale, From, true, grown / scale, alpha);
                }
            }

            Tile(sheet, placing, grown, To, false, 1f, alpha);

            Take(new Vector2(0f, 0f), new Vector2(Size, 0f), new Vector2(Size, WallLine), new Vector2(0f, WallLine));
            Add(sheet, placing, 1f, alpha, 0);
        }

        /// <summary>
        /// One copy of the foot from <paramref name="start"/> on, bigger by <paramref name="scale"/>. A middle copy ends at
        /// the picture's cut, and all of them at the road's end, which is <paramref name="limit"/> times that cut in the
        /// copy's own picture.
        /// </summary>
        static void Tile(OpeningSheet sheet, in OpeningPlacing placing, float scale, float start, bool middle, float limit, float alpha)
        {
            var begin = start - Fade;
            var last = Mathf.Min(1f, limit);
            var side = middle ? Vanish.x + (To - Vanish.x) * last + (limit < 1f ? 1f / scale : 0f) : Size;

            // The front, below the road's lower edge.
            for (var part = 0; part < 2; part++)
            {
                var a = part == 0 ? begin : start;
                var b = part == 0 ? start : side;
                if (b <= a)
                    continue;
                Take(new Vector2(a, Front(a)), new Vector2(b, Front(b)), new Vector2(b, Size), new Vector2(a, Size));
                Keep(new Vector2(1f, 0f), side);
                Add(sheet, placing, scale, alpha, part == 0 ? 1 : 0, begin);
            }

            // The road itself; its joint lies across the road.
            for (var part = 0; part < 2; part++)
            {
                if (middle)
                    Take(new Vector2(0f, Far(0f)), new Vector2(Size, Far(Size)), new Vector2(Size, Front(Size)), new Vector2(0f, Front(0f)));
                else
                    Take(new Vector2(0f, 0f), new Vector2(Size, 0f), new Vector2(Size, Front(Size)), new Vector2(0f, Front(0f)));
                var zero = Vector2.Dot(new Vector2(begin, Front(begin)), FadeWay);
                Keep(-FadeWay, -(zero + part * Fade));
                if (part == 0)
                    Keep(FadeWay, zero + Fade);
                if (middle)
                {
                    var p = Vanish + (EndCut[0] - Vanish) * last;
                    var q = Vanish + (EndCut[1] - Vanish) * last;
                    var way = q - p;
                    var right = new Vector2(-way.y, way.x);
                    if (right.x < 0f)
                        right = -right;
                    Keep(right, Vector2.Dot(right, p) + right.x / scale);
                }

                Add(sheet, placing, scale, alpha, part == 0 ? 2 : 0, begin);
            }
        }

        static void Take(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            Piece[0] = a;
            Piece[1] = b;
            Piece[2] = c;
            Piece[3] = d;
            _corners = 4;
        }

        /// <summary>Cuts away what lies past a line: keeps points with dot(point, way) up to <paramref name="most"/>.</summary>
        static void Keep(Vector2 way, float most)
        {
            var kept = 0;
            for (var i = 0; i < _corners; i++)
            {
                var a = Piece[i];
                var b = Piece[(i + 1) % _corners];
                var da = Vector2.Dot(a, way) - most;
                var db = Vector2.Dot(b, way) - most;
                if (da <= 0f)
                    Spare[kept++] = a;
                if (da < 0f != db < 0f && da != db && kept < Spare.Length)
                    Spare[kept++] = a + (b - a) * (da / (da - db));
            }

            for (var i = 0; i < kept; i++)
                Piece[i] = Spare[i];
            _corners = kept;
        }

        /// <summary>Adds the piece. <paramref name="fade"/>: 0 solid, 1 fading in along x, 2 fading in across the road.</summary>
        static void Add(OpeningSheet sheet, in OpeningPlacing placing, float scale, float alpha, int fade, float begin = 0f)
        {
            if (_corners < 3)
                return;
            var first = sheet.Count;
            for (var i = 0; i < _corners; i++)
            {
                var p = Piece[i];
                var share = fade == 0 ? 1f
                    : fade == 1 ? Mathf.Clamp01((p.x - begin) / Fade)
                    : Mathf.Clamp01((Vector2.Dot(p, FadeWay) - Vector2.Dot(new Vector2(begin, Front(begin)), FadeWay)) / Fade);
                sheet.Corner(placing.Put(Vanish + (p - Vanish) * scale), new Color(1f, 1f, 1f, alpha * share),
                    new Vector4(p.x / Size, 1f - p.y / Size, -9f, 0f));
            }

            for (var i = 1; i < _corners - 1; i++)
                sheet.Face(first, first + i, first + i + 1);
        }
    }
}
