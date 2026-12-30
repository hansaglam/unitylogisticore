using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LogistiCore.Opening
{
    enum OpeningBlend
    {
        Normal = 0,
        Add = 1,
        Screen = 2
    }

    /// <summary>The passes of OpeningPaint.shader, in its order.</summary>
    enum OpeningPass
    {
        Picture = 0,
        Flat = 1,
        Soft = 2,
        Dot = 3,
        Glow = 4,
        Gradient = 5,
        Letter = 6,
        Layer = 7,
        Globe = 8,
        Shrink = 9,
        Blur = 10
    }

    /// <summary>Where a drawing's own points go on the canvas.</summary>
    readonly struct OpeningPlacing
    {
        readonly Vector2 _x;
        readonly Vector2 _y;
        readonly Vector2 _origin;
        public readonly float Scale;

        OpeningPlacing(Vector2 x, Vector2 y, Vector2 origin, float scale)
        {
            _x = x;
            _y = y;
            _origin = origin;
            Scale = scale;
        }

        public static OpeningPlacing On(in OpeningScene scene)
        {
            var k = scene.RoadScale;
            return new OpeningPlacing(new Vector2(k, 0f), new Vector2(0f, k), scene.Anchor - scene.Follow * k, k);
        }

        public Vector2 Put(Vector2 p) => _x * p.x + _y * p.y + _origin;

        /// <summary>The same, then made <paramref name="along"/> long and <paramref name="across"/> thick round a canvas point.</summary>
        public OpeningPlacing Squashed(Vector2 centre, Vector2 direction, float along, float across)
        {
            var side = new Vector2(-direction.y, direction.x);
            Vector2 Turn(Vector2 v) => direction * (Vector2.Dot(v, direction) * along) + side * (Vector2.Dot(v, side) * across);
            return new OpeningPlacing(Turn(_x), Turn(_y), centre + Turn(_origin - centre), Scale);
        }
    }

    /// <summary>
    /// One frame's flat drawing: corners and faces in canvas pixels (y down), handed to the graphics card as one mesh.
    /// <see cref="Draw"/> closes what was added since the last call and writes its draw command, so what is added first
    /// is painted first. Nothing is allocated after construction.
    /// </summary>
    sealed class OpeningSheet : IDisposable
    {
        const int MaxCorners = 16384;
        const int MaxIndices = 49152;
        const int MaxDraws = 64;

        struct Vertex
        {
            public Vector3 Position;
            public Color32 Colour;
            public Vector4 Uv;
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4)
        };

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        readonly Vertex[] _corners = new Vertex[MaxCorners];
        readonly ushort[] _indices = new ushort[MaxIndices];
        readonly SubMeshDescriptor[] _draws = new SubMeshDescriptor[MaxDraws];
        readonly Material[] _materials;
        readonly Mesh _mesh;
        CommandBuffer _commands;
        int _count;
        int _indexCount;
        int _firstIndex;
        int _drawCount;

        public OpeningSheet(Shader paint)
        {
            _materials = new[]
            {
                Blend(paint, BlendMode.One, BlendMode.OneMinusSrcAlpha),
                Blend(paint, BlendMode.One, BlendMode.One),
                Blend(paint, BlendMode.One, BlendMode.OneMinusSrcColor)
            };
            _mesh = new Mesh { name = "Opening", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(MaxCorners, Layout);
            _mesh.SetIndexBufferParams(MaxIndices, IndexFormat.UInt16);
            // Not subMeshCount: it measures the corners at once, and nothing has been written into them yet.
            _mesh.SetSubMeshes(_draws, 0, MaxDraws, Quiet);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }

        static Material Blend(Shader shader, BlendMode source, BlendMode target)
        {
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat("_Source", (float)source);
            material.SetFloat("_Target", (float)target);
            return material;
        }

        public int Count => _count;

        /// <summary>Whether this frame asked for more than there is room for (the tests check it never does).</summary>
        public bool RanOut { get; private set; }

        public void Begin(CommandBuffer commands)
        {
            _commands = commands;
            _count = 0;
            _indexCount = 0;
            _firstIndex = 0;
            _drawCount = 0;
            RanOut = false;
        }

        /// <summary>Hands the frame's corners over; the commands may be run after this.</summary>
        public void End()
        {
            _commands = null;
            if (_drawCount == 0)
                return;
            _mesh.SetVertexBufferData(_corners, 0, 0, _count, 0, Quiet);
            _mesh.SetIndexBufferData(_indices, 0, 0, _indexCount, Quiet);
            // All at once, the unused ones empty: one by one they would share faces with the frame before.
            for (var i = _drawCount; i < MaxDraws; i++)
                _draws[i] = default;
            _mesh.SetSubMeshes(_draws, 0, MaxDraws, Quiet);
        }

        public int Corner(Vector2 position, Color colour, Vector4 uv = default)
        {
            if (_count >= MaxCorners)
            {
                RanOut = true;
                return MaxCorners - 1;
            }

            _corners[_count] = new Vertex { Position = position, Colour = colour, Uv = uv };
            return _count++;
        }

        public void Face(int a, int b, int c)
        {
            if (_indexCount + 3 > MaxIndices)
            {
                RanOut = true;
                return;
            }

            _indices[_indexCount++] = (ushort)a;
            _indices[_indexCount++] = (ushort)b;
            _indices[_indexCount++] = (ushort)c;
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour, Vector4 ua, Vector4 ub, Vector4 uc, Vector4 ud)
        {
            var first = Corner(a, colour, ua);
            Corner(b, colour, ub);
            Corner(c, colour, uc);
            Corner(d, colour, ud);
            Face(first, first + 1, first + 2);
            Face(first, first + 2, first + 3);
        }

        /// <summary>A quad that fades towards its sides; the alpha runs from the given colour's (a, d) to <paramref name="endAlpha"/> (b, c).</summary>
        public void SoftQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float softAlong, float softAcross, Color colour, float endAlpha)
        {
            var end = colour;
            end.a = endAlpha;
            var first = Corner(a, colour, new Vector4(0f, 0f, softAlong, softAcross));
            Corner(b, end, new Vector4(1f, 0f, softAlong, softAcross));
            Corner(c, end, new Vector4(1f, 1f, softAlong, softAcross));
            Corner(d, colour, new Vector4(0f, 1f, softAlong, softAcross));
            Face(first, first + 1, first + 2);
            Face(first, first + 2, first + 3);
        }

        /// <summary>A round spot (Dot: with a clean edge, so give it half a pixel more; Glow: fading to its rim).</summary>
        public void Disc(Vector2 centre, float radiusX, float radiusY, Color colour)
        {
            Quad(
                centre + new Vector2(-radiusX, -radiusY), centre + new Vector2(radiusX, -radiusY),
                centre + new Vector2(radiusX, radiusY), centre + new Vector2(-radiusX, radiusY), colour,
                new Vector4(-1f, -1f), new Vector4(1f, -1f), new Vector4(1f, 1f), new Vector4(-1f, 1f));
        }

        /// <summary>A rectangle whose uv runs over the whole of a layer's texture.</summary>
        public void Whole(float width, float height, Color colour)
        {
            Quad(new Vector2(0f, 0f), new Vector2(width, 0f), new Vector2(width, height), new Vector2(0f, height), colour,
                new Vector4(0f, 1f), new Vector4(1f, 1f), new Vector4(1f, 0f), new Vector4(0f, 0f));
        }

        /// <summary>Paints what was added since the last call.</summary>
        public void Draw(OpeningBlend blend, OpeningPass pass)
        {
            var length = _indexCount - _firstIndex;
            if (length <= 0)
                return;
            if (_drawCount >= MaxDraws)
            {
                RanOut = true;
                return;
            }

            _draws[_drawCount] = new SubMeshDescriptor(_firstIndex, length)
            {
                firstVertex = 0,
                vertexCount = _count,
                bounds = new Bounds(Vector3.zero, Vector3.one * 100000f)
            };
            _commands.DrawMesh(_mesh, Matrix4x4.identity, _materials[(int)blend], _drawCount, (int)pass);
            _drawCount++;
            _firstIndex = _indexCount;
        }

        public void Dispose()
        {
            for (var i = 0; i < _materials.Length; i++)
                Release(_materials[i]);
            Release(_mesh);
        }

        internal static void Release(UnityEngine.Object thing)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(thing);
            else
                UnityEngine.Object.DestroyImmediate(thing);
        }
    }
}
