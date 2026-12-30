using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Opening
{
    /// <summary>
    /// The opening's plane as a small solid, made from numbers: x to the nose, y up, z to the right wing, half a length
    /// long. Every corner carries which part it belongs to (<see cref="Body"/>…), and OpeningPlane.shader paints the parts
    /// in the truck's colours, unfolds the wings and draws the dark line round it.
    /// </summary>
    static class OpeningPlane
    {
        const int Body = 0;
        const int Wing = 1;
        const int Engine = 2;
        const int Fin = 3;
        const int Tail = 4;
        const int EngineFace = 5;

        /// <summary>One cut through a wing, a tail plane or the fin.</summary>
        struct Cut
        {
            public float At;
            public float Front;
            public float Back;
            public float Height;
            public float Thick;

            public Cut(float at, float front, float back, float height, float thick)
            {
                At = at;
                Front = front;
                Back = back;
                Height = height;
                Thick = thick;
            }
        }

        sealed class Builder
        {
            public readonly List<Vector3> Points = new List<Vector3>(4096);
            public readonly List<Vector3> Normals = new List<Vector3>(4096);
            public readonly List<Vector2> Parts = new List<Vector2>(4096);
            public readonly List<int> Faces = new List<int>(16384);

            void Add(Vector3 point, Vector3 normal, int part)
            {
                Points.Add(point);
                Normals.Add(normal);
                Parts.Add(new Vector2(part, 0f));
            }

            /// <summary>A face, turned so that it looks where its corners' normals point.</summary>
            void Face(int a, int b, int c)
            {
                var normal = Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]);
                if (Vector3.Dot(normal, Normals[a] + Normals[b] + Normals[c]) < 0f)
                {
                    var swap = b;
                    b = c;
                    c = swap;
                }

                Faces.Add(a);
                Faces.Add(b);
                Faces.Add(c);
            }

            static Vector3 Middle(Vector3[] ring)
            {
                var sum = Vector3.zero;
                for (var i = 0; i < ring.Length; i++)
                    sum += ring[i];
                return sum / ring.Length;
            }

            /// <summary>A smooth skin over closed rings of points.</summary>
            public void Skin(IReadOnlyList<Vector3[]> rings, int part)
            {
                var first = Points.Count;
                var around = rings[0].Length;
                for (var i = 0; i < rings.Count; i++)
                {
                    var ring = rings[i];
                    var next = rings[Mathf.Min(rings.Count - 1, i + 1)];
                    var before = rings[Mathf.Max(0, i - 1)];
                    var middle = Middle(ring);
                    for (var j = 0; j < around; j++)
                    {
                        // Made bigger first: at the very tip the edges are too short for Unity's own normalizing.
                        var normal = Vector3.Cross((next[j] - before[j]) * 1000f, (ring[(j + 1) % around] - ring[(j + around - 1) % around]) * 1000f).normalized;
                        if (Vector3.Dot(normal, ring[j] - middle) < 0f)
                            normal = -normal;
                        Add(ring[j], normal, part);
                    }
                }

                for (var i = 0; i < rings.Count - 1; i++)
                {
                    for (var j = 0; j < around; j++)
                    {
                        var k = (j + 1) % around;
                        var a = first + i * around + j;
                        var b = first + (i + 1) * around + j;
                        var c = first + (i + 1) * around + k;
                        var d = first + i * around + k;
                        Face(a, b, c);
                        Face(a, c, d);
                    }
                }
            }

            /// <summary>Closes a ring with a flat face.</summary>
            public void Cap(Vector3[] ring, int part, Vector3 normal)
            {
                var first = Points.Count;
                Add(Middle(ring), normal, part);
                for (var i = 0; i < ring.Length; i++)
                    Add(ring[i], normal, part);
                for (var i = 0; i < ring.Length; i++)
                    Face(first, first + 1 + i, first + 1 + (i + 1) % ring.Length);
            }

            /// <summary>A flat lens that gets thinner towards its tip: a wing, a tail plane or the fin.</summary>
            public void Blade(int part, float side, params Cut[] cuts)
            {
                const int around = 18;
                var rings = new Vector3[cuts.Length][];
                for (var i = 0; i < cuts.Length; i++)
                {
                    var cut = cuts[i];
                    rings[i] = new Vector3[around];
                    for (var j = 0; j < around; j++)
                    {
                        var a = j / (float)around * 2f * Mathf.PI;
                        var x = (cut.Front + cut.Back) / 2f + Mathf.Cos(a) * (cut.Front - cut.Back) / 2f;
                        var thick = Mathf.Sin(a) * cut.Thick * (1f + 0.35f * Mathf.Cos(a));
                        rings[i][j] = part == Fin ? new Vector3(x, cut.At, thick) : new Vector3(x, cut.Height + thick, cut.At * side);
                    }
                }

                Skin(rings, part);
                Cap(rings[cuts.Length - 1], part, part == Fin ? Vector3.up : new Vector3(0f, 0f, side));
            }
        }

        static Vector3[] Ring(float x, float radius, float y, float z, int around)
        {
            var ring = new Vector3[around];
            for (var i = 0; i < around; i++)
            {
                var a = i / (float)around * 2f * Mathf.PI;
                ring[i] = new Vector3(x, y + Mathf.Cos(a) * radius, z + Mathf.Sin(a) * radius);
            }

            return ring;
        }

        public static Mesh Build()
        {
            var builder = new Builder();
            BuildBody(builder);
            for (var side = -1f; side <= 1f; side += 2f)
            {
                builder.Blade(Wing, side,
                    new Cut(0.1f, 0.30f, -0.2f, -0.075f, 0.034f), new Cut(0.3f, 0.17f, -0.21f, -0.058f, 0.028f),
                    new Cut(0.55f, 0f, -0.27f, -0.034f, 0.02f), new Cut(0.8f, -0.17f, -0.345f, -0.008f, 0.013f),
                    new Cut(0.9f, -0.24f, -0.38f, 0.004f, 0.011f), new Cut(0.955f, -0.30f, -0.41f, 0.035f, 0.009f),
                    new Cut(0.975f, -0.36f, -0.44f, 0.1f, 0.006f));
                builder.Blade(Tail, side,
                    new Cut(0.02f, -0.68f, -0.92f, 0.105f, 0.02f), new Cut(0.2f, -0.79f, -0.965f, 0.115f, 0.014f),
                    new Cut(0.37f, -0.9f, -1.01f, 0.125f, 0.007f));
                BuildEngine(builder, side);
            }

            builder.Blade(Fin, 1f,
                new Cut(0.09f, -0.56f, -0.95f, 0f, 0.022f), new Cut(0.2f, -0.70f, -0.965f, 0f, 0.019f),
                new Cut(0.42f, -0.86f, -1.035f, 0f, 0.012f), new Cut(0.47f, -0.92f, -1.05f, 0f, 0.007f));

            var mesh = new Mesh { name = "Opening plane", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(builder.Points);
            mesh.SetNormals(builder.Normals);
            mesh.SetUVs(0, builder.Parts);
            mesh.SetTriangles(builder.Faces, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            mesh.UploadMeshData(true);
            return mesh;
        }

        static void BuildBody(Builder builder)
        {
            const float radius = 0.155f;
            var rings = new List<Vector3[]>();
            for (var i = 0; i <= 16; i++)
                rings.Add(BodyRing(1f - 0.34f * (1f - Mathf.Cos(i / 16f * Mathf.PI / 2f)), radius));
            for (var i = 1; i <= 30; i++)
                rings.Add(BodyRing(0.66f - 1.66f * i / 30f, radius));
            builder.Skin(rings, Body);
        }

        static Vector3[] BodyRing(float x, float full)
        {
            var radius = full;
            var y = 0f;
            if (x > 0.66f)
            {
                var q = (x - 0.66f) / 0.34f;
                radius = full * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q));
                y = -0.035f * q * q;
            }
            else if (x < -0.3f)
            {
                var q = (-0.3f - x) / 0.7f;
                radius = full * (1f - 0.88f * Mathf.Pow(q, 1.7f));
                y = 0.1f * Mathf.Pow(q, 1.6f);
            }

            return Ring(x, Mathf.Max(0.0008f, radius), y, 0f, 40);
        }

        static void BuildEngine(Builder builder, float side)
        {
            const float y = -0.142f;
            var z = 0.37f * side;
            builder.Skin(new[]
            {
                Ring(0.335f, 0.058f, y, z, 24), Ring(0.35f, 0.066f, y, z, 24), Ring(0.34f, 0.076f, y, z, 24), Ring(0.28f, 0.083f, y, z, 24),
                Ring(0.16f, 0.082f, y, z, 24), Ring(0.06f, 0.066f, y, z, 24), Ring(-0.01f, 0.048f, y, z, 24)
            }, Engine);
            builder.Cap(Ring(0.325f, 0.06f, y, z, 24), EngineFace, Vector3.right);
            builder.Cap(Ring(-0.008f, 0.047f, y, z, 24), EngineFace, Vector3.left);
        }
    }
}
