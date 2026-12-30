using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Opening
{
    /// <summary>
    /// The painted truck as a small solid on the painted road. The road picture has one vanishing point, so a place on the
    /// road is (forward, left to right, up) and <see cref="Project"/> turns it into a picture point; the truck's picture is
    /// cut into flat faces, and each face's corners know their place, so the truck can come down the wall of the L, round
    /// the bend and drive on without a second picture.
    /// </summary>
    static class OpeningTruck
    {
        struct Corner
        {
            public Vector2 Picture;
            public Vector3 Place;
        }

        /// <summary>The road picture's vanishing point.</summary>
        public static readonly Vector2 Vanish = new Vector2(-2607f, -440f);

        static readonly Vector2 Corner0 = new Vector2(314.5f, 643f);
        static readonly Vector2 Across = new Vector2(0.694f, -0.277f);
        const float Up = 0.923f;
        static readonly float Depth = 0.72f / (Corner0.x - Vanish.x);
        const float Bend = 150f;
        const float BendLength = Mathf.PI * Bend / 2f;

        // The truck's own sheet: the picture from (392, 448) of the 1000-pixel painting, and its closed doors beside it.
        static readonly Vector2 SheetFrom = new Vector2(392f, 448f);
        static readonly Vector2 SheetSize = new Vector2(560f, 320f);
        static readonly Rect Doors = new Rect(400f, 8f, 150f, 160f);

        static readonly Corner[] Corners;
        static readonly int[] Faces;
        static readonly Corner[] Rear = new Corner[4];
        static readonly float RearWheel = Solve(new Vector2(471f, 700f), 0f).x;
        static readonly float Wheelbase = Solve(new Vector2(622f, 757f), 0f).x - RearWheel;
        static readonly Vector3 LeftLamp;
        static readonly Vector3 RightLamp;
        static readonly Vector2[] Points;

        static OpeningTruck()
        {
            var names = new List<char>();
            var corners = new List<Corner>();

            void Near(char name, float x, float y)
            {
                var p = new Vector2(150f + x / 2f, 400f + y / 2f);
                names.Add(name);
                corners.Add(new Corner { Picture = p, Place = Solve(p, 0f) });
            }

            void Far(char name, float x, float y, char beside)
            {
                var p = new Vector2(150f + x / 2f, 400f + y / 2f);
                var forward = corners[names.IndexOf(beside)].Place.x;
                names.Add(name);
                corners.Add(new Corner { Picture = p, Place = SolveAt(p, forward) });
            }

            Near('a', 497f, 154f);
            Near('b', 870f, 276f);
            Near('c', 868f, 575f);
            Near('d', 497f, 447f);
            Near('e', 868f, 745f);
            Near('i', 497f, 600f);
            Near('p', 904f, 298f);
            Near('q', 1017f, 417f);
            Near('r', 1042f, 530f);
            Near('s', 1030f, 622f);
            Near('t', 1050f, 745f);
            Far('A', 706f, 107f, 'a');
            Far('B', 1084f, 220f, 'b');
            Far('m', 1114f, 246f, 'p');
            Far('Q', 1224f, 362f, 'q');
            Far('R', 1252f, 470f, 'r');
            Far('S', 1248f, 570f, 's');
            Far('T', 1246f, 672f, 't');
            Corners = corners.ToArray();
            Points = new Vector2[Corners.Length];

            const string faces = "aBbaABbBmbmppmQpQqqQRqRrrRSrSssSTsTtabcacddcedeibpcpqcqrcrscstesec";
            Faces = new int[faces.Length];
            for (var i = 0; i < faces.Length; i++)
                Faces[i] = names.IndexOf(faces[i]);

            var top = corners[names.IndexOf('a')].Place;
            var bottom = corners[names.IndexOf('d')].Place;
            var far = corners[names.IndexOf('A')].Place;
            var rise = far.z - top.z;
            Rear[0] = new Corner { Picture = new Vector2(Doors.xMin, Doors.yMin), Place = top };
            Rear[1] = new Corner { Picture = new Vector2(Doors.xMax, Doors.yMin), Place = new Vector3(top.x, far.y, top.z + rise) };
            Rear[2] = new Corner { Picture = new Vector2(Doors.xMax, Doors.yMax), Place = new Vector3(bottom.x, far.y, bottom.z + rise * 0.6f) };
            Rear[3] = new Corner { Picture = new Vector2(Doors.xMin, Doors.yMax), Place = bottom };

            LeftLamp = Solve(new Vector2(150f + 531f, 400f + 324f), 6f);
            RightLamp = SolveAt(new Vector2(150f + 612f, 400f + 301f), corners[names.IndexOf('s')].Place.x);
        }

        /// <summary>A place on the road (forward, across, up) as a point of the road picture.</summary>
        static Vector2 Project(float forward, float across, float up)
        {
            var g = Mathf.Exp(Depth * forward);
            return new Vector2(
                Vanish.x + (Corner0.x + across * Across.x - Vanish.x) * g,
                Vanish.y + (Corner0.y + across * Across.y - up * Up - Vanish.y) * g);
        }

        static Vector3 Solve(Vector2 point, float across)
        {
            var g = (point.x - Vanish.x) / (Corner0.x + across * Across.x - Vanish.x);
            return new Vector3(
                Mathf.Log(g) / Depth,
                across,
                (Corner0.y + across * Across.y - Vanish.y - (point.y - Vanish.y) / g) / Up);
        }

        static Vector3 SolveAt(Vector2 point, float forward)
        {
            var g = Mathf.Exp(Depth * forward);
            return Solve(point, ((point.x - Vanish.x) / g + Vanish.x - Corner0.x) / Across.x);
        }

        /// <summary>The road's own line: down the wall, round the bend, along the foot. x forward, y up.</summary>
        static Vector2 Road(float s)
        {
            if (s <= 0f)
                return new Vector2(0f, Bend - s);
            if (s < BendLength)
                return new Vector2(Bend - Bend * Mathf.Cos(s / Bend), Bend - Bend * Mathf.Sin(s / Bend));
            return new Vector2(Bend + s - BendLength, 0f);
        }

        /// <summary>Both axles on the road: where the rear one is, and which way the truck points.</summary>
        static void Stand(float s, out Vector2 at, out Vector2 heading)
        {
            at = Road(s);
            var front = s + Wheelbase;
            for (var i = 0; i < 8; i++)
                front += Wheelbase - (Road(front) - at).magnitude;
            heading = (Road(front) - at) / Wheelbase;
        }

        static Vector2 Put(Vector3 place, Vector2 at, Vector2 heading)
        {
            var ahead = place.x - RearWheel;
            return Project(at.x + ahead * heading.x - place.z * heading.y, place.y, at.y + ahead * heading.y + place.z * heading.x);
        }

        /// <summary>The truck's middle on the road picture.</summary>
        public static Vector2 Middle(float s)
        {
            Stand(s, out var at, out var heading);
            return Put(new Vector3(RearWheel + Wheelbase / 2f, 76f, 78f), at, heading);
        }

        static float Area(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        static Vector4 Sheet(Vector2 picture) => new Vector4(picture.x / SheetSize.x, 1f - picture.y / SheetSize.y, -9f, 0f);

        /// <summary>The truck's shadow and its lamps' light on the road, under the truck.</summary>
        public static void PaintGround(OpeningSheet sheet, float s, in OpeningPlacing placing, float alpha)
        {
            Stand(s, out var at, out var heading);
            const float soft = 15f;
            var from = RearWheel - 52f;
            var to = RearWheel + Wheelbase + 42f;
            var a = placing.Put(Put(new Vector3(from - soft, 2f - soft, 1f), at, heading));
            var b = placing.Put(Put(new Vector3(to + soft, 2f - soft, 1f), at, heading));
            var c = placing.Put(Put(new Vector3(to + soft, 150f + soft, 1f), at, heading));
            var d = placing.Put(Put(new Vector3(from - soft, 150f + soft, 1f), at, heading));
            sheet.SoftQuad(a, b, c, d, 2f * soft / (to - from + 2f * soft), 2f * soft / (148f + 2f * soft),
                new Color(0.275f, 0.094f, 0.016f, 0.5f * alpha), 0.5f * alpha);
            sheet.Draw(OpeningBlend.Normal, OpeningPass.Soft);

            const float reach = 300f;
            Vector2 Lit(float ahead, float across, in OpeningPlacing put)
            {
                var p = Road(s + ahead);
                return put.Put(Project(p.x, across, p.y));
            }

            sheet.SoftQuad(
                Lit(Wheelbase + 22f, 12f, placing), Lit(Wheelbase + reach, -28f, placing),
                Lit(Wheelbase + reach, 187f, placing), Lit(Wheelbase + 22f, 143f, placing),
                0.16f, 0.32f, new Color(1f, 0.933f, 0.706f, 0.62f * alpha), 0f);
            sheet.Draw(OpeningBlend.Add, OpeningPass.Soft);
        }

        /// <summary>
        /// The truck's faces that look at us. <paramref name="sweepFrom"/> and <paramref name="sweepAlong"/> place the light
        /// that runs over it: a point's share is its distance along that line.
        /// </summary>
        public static void Paint(OpeningSheet sheet, float s, in OpeningPlacing placing, float alpha, bool swept, Vector2 sweepFrom, Vector2 sweepAlong)
        {
            Stand(s, out var at, out var heading);
            var colour = new Color(1f, 1f, 1f, alpha);

            Vector4 Skin(Vector2 picture, Vector2 point)
            {
                var uv = Sheet(picture);
                if (swept)
                    uv.z = Vector2.Dot(point - sweepFrom, sweepAlong);
                return uv;
            }

            var r0 = Put(Rear[0].Place, at, heading);
            var r1 = Put(Rear[1].Place, at, heading);
            var r2 = Put(Rear[2].Place, at, heading);
            if (Area(r0, r1, r2) >= 0f)
            {
                r0 = placing.Put(r0);
                r1 = placing.Put(r1);
                r2 = placing.Put(r2);
                var r3 = placing.Put(Put(Rear[3].Place, at, heading));
                var first = sheet.Corner(r0, colour, Skin(Rear[0].Picture, r0));
                sheet.Corner(r1, colour, Skin(Rear[1].Picture, r1));
                sheet.Corner(r2, colour, Skin(Rear[2].Picture, r2));
                sheet.Corner(r3, colour, Skin(Rear[3].Picture, r3));
                sheet.Face(first, first + 1, first + 2);
                sheet.Face(first, first + 2, first + 3);
            }

            for (var i = 0; i < Corners.Length; i++)
                Points[i] = Put(Corners[i].Place, at, heading);
            var start = sheet.Count;
            for (var i = 0; i < Corners.Length; i++)
            {
                var p = placing.Put(Points[i]);
                sheet.Corner(p, colour, Skin(Corners[i].Picture - SheetFrom, p));
            }

            for (var i = 0; i < Faces.Length; i += 3)
            {
                int a = Faces[i], b = Faces[i + 1], c = Faces[i + 2];
                if (Area(Corners[a].Picture, Corners[b].Picture, Corners[c].Picture) * Area(Points[a], Points[b], Points[c]) > 0f)
                    sheet.Face(start + a, start + b, start + c);
            }
        }

        /// <summary>The two lamps' glow, over the truck.</summary>
        public static void PaintLamps(OpeningSheet sheet, float s, in OpeningPlacing placing, float alpha)
        {
            Stand(s, out var at, out var heading);
            var facing = Mathf.Max(0f, heading.x) * alpha;
            if (facing <= 0.2f)
                return;
            var radius = 46f * placing.Scale;
            sheet.Disc(placing.Put(Put(LeftLamp, at, heading)), radius, radius, new Color(1f, 0.92f, 0.69f, 0.75f * facing));
            sheet.Disc(placing.Put(Put(RightLamp, at, heading)), radius, radius, new Color(1f, 0.92f, 0.69f, 0.5f * facing));
            sheet.Draw(OpeningBlend.Add, OpeningPass.Glow);
        }
    }
}
