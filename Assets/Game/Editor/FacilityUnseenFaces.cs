using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Takes out the faces nobody can ever see, so the facility keeps its look on fewer triangles (24 December,
    /// docs/design/performans-butcesi.md). The camera never turns and always looks down at
    /// <see cref="FacilityCameraRig.DefaultPitch"/>, and the sun stands higher than that, so:
    /// <list type="bullet">
    /// <item>a model (<see cref="StripModel"/>) loses the faces that no look from above reaches, whichever way it is turned:
    /// undersides, and faces inside or against its other parts;</item>
    /// <item>what stands in the scene for good (<see cref="StripStanding"/>) also loses the faces turned away from the camera
    /// or behind other standing things, except those the sun needs for a shadow.</item>
    /// </list>
    /// A face stays as soon as one point of it is in view, so the picture does not change.
    /// </summary>
    public static class FacilityUnseenFaces
    {
        /// <summary>Towards the facility's camera, which never turns.</summary>
        public static Vector3 ToCamera => Quaternion.Euler(FacilityCameraRig.DefaultPitch, FacilityCameraRig.DefaultYaw, 0f) * Vector3.back;

        /// <summary>Towards the sun of a light setting.</summary>
        public static Vector3 ToSun(in FacilityLight light) => Quaternion.Euler(light.SunEuler) * Vector3.back;

        /// <summary>
        /// Every place the facility's sun shines from: today only the blue hour's. A day and night cycle adds its own here and
        /// the setup writes the models and the scene again, so its shadows are whole too.
        /// </summary>
        public static Vector3[] ToSuns => new[] { ToSun(FacilityLight.BlueHour) };

        /// <summary>The looks that matter to a building, which stands one way for good: the camera's, and the suns' for its shadow.</summary>
        public static Vector3[] OnBuildings
        {
            get
            {
                var suns = ToSuns;
                var looks = new Vector3[suns.Length + 1];
                looks[0] = ToCamera;
                Array.Copy(suns, 0, looks, 1, suns.Length);
                return looks;
            }
        }

        /// <summary>
        /// Unity's cube without the faces a block of the fixed structures never shows (<see cref="FacilityStructureModels.Block"/>):
        /// its underside, the north and the east side; a block that casts a shadow keeps every side but the one below.
        /// </summary>
        internal static Mesh Box(bool casts)
        {
            return Only(PrimitiveMesh(PrimitiveType.Cube), n => n.y > 0.5f || (n.y > -0.5f && (casts || n.x < -0.5f || n.z < -0.5f)));
        }

        /// <summary>Unity's cylinder without its two ends, which lie against the conveyor's rails.</summary>
        internal static Mesh Roller()
        {
            return Only(PrimitiveMesh(PrimitiveType.Cylinder), n => Mathf.Abs(n.y) < 0.5f);
        }

        /// <summary>
        /// Unity's cylinder, standing and never turning, from the camera: its top and the half of its round towards it (the
        /// cold room's fans, which lie in their housing).
        /// </summary>
        internal static Mesh SeenRound()
        {
            var toCamera = ToCamera;
            return Only(PrimitiveMesh(PrimitiveType.Cylinder), n => n.y > 0.5f || (n.y > -0.5f && n.x * toCamera.x + n.z * toCamera.z > 0f));
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var primitive = GameObject.CreatePrimitive(type);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(primitive);
            return mesh;
        }

        /// <summary>Unity's 10 by 10 plane as one square: the ground is flat and lit per pixel, its 200 triangles add nothing.</summary>
        internal static Mesh Ground()
        {
            var plane = new Mesh { name = "FacilityGround" };
            plane.vertices = new[] { new Vector3(-5f, 0f, -5f), new Vector3(-5f, 0f, 5f), new Vector3(5f, 0f, 5f), new Vector3(5f, 0f, -5f) };
            // Unity's plane runs its picture from +X, +Z back to −X, −Z.
            plane.uv = new[] { new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f) };
            plane.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            plane.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            plane.RecalculateBounds();
            return plane;
        }

        static Mesh Only(Mesh mesh, Predicate<Vector3> keeps)
        {
            var vertices = mesh.vertices;
            var indexes = mesh.triangles;
            var kept = new List<int>();
            for (var i = 0; i + 2 < indexes.Length; i += 3)
            {
                if (!keeps(Triangle.Of(vertices[indexes[i]], vertices[indexes[i + 1]], vertices[indexes[i + 2]]).Normal))
                    continue;
                kept.Add(indexes[i]);
                kept.Add(indexes[i + 1]);
                kept.Add(indexes[i + 2]);
            }

            return Part(mesh, new[] { kept });
        }

        internal struct Triangle
        {
            public Vector3 A;
            public Vector3 B;
            public Vector3 C;
            public Vector3 Normal;

            public static Triangle Of(Vector3 a, Vector3 b, Vector3 c)
            {
                return new Triangle { A = a, B = b, C = c, Normal = Vector3.Cross(b - a, c - a).normalized };
            }
        }

        /// <summary>How far a face must turn towards a look to be drawn for it.</summary>
        const float Facing = 1e-3f;

        /// <summary>What stands less than this in front of a face, metres, does not hide it.</summary>
        const float DepthTolerance = 3e-4f;

        /// <summary>Spacing of the points a face is checked at, metres, and the most points along one of its edges.</summary>
        const float PointSpacing = 0.05f;
        const int MaxPointsAlong = 28;

        /// <summary>The points along a face's edges lie this far inside it, metres: narrow strips left in view show there first.</summary>
        const float EdgeInset = 0.002f;

        /// <summary>
        /// A shadow is drawn from faces pushed a little inwards (the shadow's normal bias), so a face just behind another's
        /// edge still shapes it: for a sun a face counts this far past its own edges, metres.
        /// </summary>
        const float ShadowReach = 0.05f;

        /// <summary>One look at the scene, straight along <see cref="_toEye"/>, with what may stand in the way.</summary>
        internal sealed class Look
        {
            const int MaxCells = 128;

            readonly Vector3 _toEye;
            readonly Vector3 _right;
            readonly Vector3 _up;
            readonly List<Vector4> _corners = new List<Vector4>();
            readonly List<Vector4> _others = new List<Vector4>();
            readonly List<Vector4> _bounds = new List<Vector4>();
            readonly List<int>[] _cells;
            readonly Vector2 _min;
            readonly Vector2 _cell;
            readonly int _columns;
            readonly int _rows;

            /// <summary>A sun's look (<see cref="ShadowReach"/>).</summary>
            public readonly bool Sun;

            public Look(Vector3 toEye, IReadOnlyList<Triangle> blockers, bool sun = false)
            {
                Sun = sun;
                _toEye = toEye.normalized;
                _right = Vector3.Cross(Mathf.Abs(_toEye.y) > 0.99f ? Vector3.forward : Vector3.up, _toEye).normalized;
                _up = Vector3.Cross(_toEye, _right);
                _min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                foreach (var t in blockers)
                {
                    // A face turned away is not drawn, so it hides nothing.
                    if (Vector3.Dot(t.Normal, _toEye) <= Facing)
                        continue;
                    var a = Flat(t.A);
                    var b = Flat(t.B);
                    var c = Flat(t.C);
                    // Two corners in one entry, the third with the two depths left in another.
                    _corners.Add(new Vector4(a.x, a.y, b.x, b.y));
                    _others.Add(new Vector4(c.x, c.y, 0f, 0f));
                    _depths.Add(new Vector3(a.z, b.z, c.z));
                    var box = new Vector4(Mathf.Min(a.x, b.x, c.x), Mathf.Min(a.y, b.y, c.y), Mathf.Max(a.x, b.x, c.x), Mathf.Max(a.y, b.y, c.y));
                    _bounds.Add(box);
                    _min = Vector2.Min(_min, new Vector2(box.x, box.y));
                    max = Vector2.Max(max, new Vector2(box.z, box.w));
                }

                if (_bounds.Count == 0)
                {
                    _cells = Array.Empty<List<int>>();
                    return;
                }

                var along = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(_bounds.Count)), 1, MaxCells);
                _columns = along;
                _rows = along;
                _cell = new Vector2(Mathf.Max(1e-4f, (max.x - _min.x) / along), Mathf.Max(1e-4f, (max.y - _min.y) / along));
                _cells = new List<int>[_columns * _rows];
                for (var i = 0; i < _bounds.Count; i++)
                {
                    var box = _bounds[i];
                    for (var y = Row(box.y); y <= Row(box.w); y++)
                    {
                        for (var x = Column(box.x); x <= Column(box.z); x++)
                            (_cells[y * _columns + x] ?? (_cells[y * _columns + x] = new List<int>())).Add(i);
                    }
                }
            }

            readonly List<Vector3> _depths = new List<Vector3>();

            int Column(float x) => Mathf.Clamp((int)((x - _min.x) / _cell.x), 0, _columns - 1);

            int Row(float y) => Mathf.Clamp((int)((y - _min.y) / _cell.y), 0, _rows - 1);

            Vector3 Flat(Vector3 p) => new Vector3(Vector3.Dot(p, _right), Vector3.Dot(p, _up), Vector3.Dot(p, _toEye));

            public bool Faces(in Triangle t) => Vector3.Dot(t.Normal, _toEye) > Facing;

            /// <summary>Whether something stands between <paramref name="point"/> and the eye.</summary>
            public bool Hides(Vector3 point)
            {
                if (_cells.Length == 0)
                    return false;
                var p = Flat(point);
                if (p.x < _min.x || p.y < _min.y || p.x > _min.x + _cell.x * _columns || p.y > _min.y + _cell.y * _rows)
                    return false;
                var cell = _cells[Row(p.y) * _columns + Column(p.x)];
                if (cell == null)
                    return false;
                for (var k = 0; k < cell.Count; k++)
                {
                    var i = cell[k];
                    var box = _bounds[i];
                    if (p.x < box.x || p.x > box.z || p.y < box.y || p.y > box.w)
                        continue;
                    var ab = _corners[i];
                    var c = _others[i];
                    var area = (ab.z - ab.x) * (c.y - ab.y) - (c.x - ab.x) * (ab.w - ab.y);
                    if (Mathf.Abs(area) < 1e-10f)
                        continue;
                    var v = ((p.x - ab.x) * (c.y - ab.y) - (c.x - ab.x) * (p.y - ab.y)) / area;
                    var w = ((ab.z - ab.x) * (p.y - ab.y) - (p.x - ab.x) * (ab.w - ab.y)) / area;
                    if (v < 0f || w < 0f || v + w > 1f)
                        continue;
                    var depth = _depths[i];
                    if (depth.x + (depth.y - depth.x) * v + (depth.z - depth.x) * w > p.z + DepthTolerance)
                        return true;
                }

                return false;
            }
        }

        /// <summary>The camera's height, the sun's, and two steeper ones.</summary>
        static readonly float[] Heights = { FacilityCameraRig.DefaultPitch, FacilityLight.BlueHour.SunEuler.x, 58f, 75f };

        /// <summary>The looks from above that reach a model however it is turned: the camera's height and the sun's, all the way round, and from the top.</summary>
        static List<Look> FromAbove(IReadOnlyList<Triangle> blockers)
        {
            var looks = new List<Look> { new Look(Vector3.up, blockers) };
            foreach (var height in Heights)
            {
                for (var turn = 0; turn < 360; turn += 15)
                    looks.Add(new Look(Quaternion.Euler(-height, turn, 0f) * Vector3.forward, blockers, height != FacilityCameraRig.DefaultPitch));
            }

            return looks;
        }

        static List<Look> From(IReadOnlyList<Vector3> toEyes, IReadOnlyList<Triangle> blockers)
        {
            var looks = new List<Look>(toEyes.Count);
            var suns = ToSuns;
            for (var i = 0; i < toEyes.Count; i++)
                looks.Add(new Look(toEyes[i], blockers, Array.IndexOf(suns, toEyes[i]) >= 0));
            return looks;
        }

        /// <summary>Looks from every side: what turns over (a wheel) shows each of its faces upwards some time.</summary>
        static List<Look> FromEverywhere(IReadOnlyList<Triangle> blockers)
        {
            var looks = new List<Look> { new Look(Vector3.up, blockers), new Look(Vector3.down, blockers) };
            for (var height = -75; height <= 75; height += 15)
            {
                for (var turn = 0; turn < 360; turn += 15)
                    looks.Add(new Look(Quaternion.Euler(-height, turn, 0f) * Vector3.forward, blockers));
            }

            return looks;
        }

        static bool InView(in Triangle t, IReadOnlyList<Look> looks, List<Vector3> points)
        {
            points.Clear();
            for (var i = 0; i < looks.Count; i++)
            {
                if (!looks[i].Faces(t))
                    continue;
                if (points.Count == 0)
                    Points(t, points);
                for (var k = 0; k < points.Count; k++)
                {
                    if (!looks[i].Hides(points[k]))
                        return true;
                }

                if (looks[i].Sun && (Past(t.A, t.B, t.C, looks[i]) || Past(t.B, t.C, t.A, looks[i]) || Past(t.C, t.A, t.B, looks[i])))
                    return true;
            }

            return false;
        }

        /// <summary>Whether a sun reaches the strip <see cref="ShadowReach"/> past the edge from <paramref name="a"/> to <paramref name="b"/>.</summary>
        static bool Past(Vector3 a, Vector3 b, Vector3 inside, Look look)
        {
            var along = b - a;
            var outward = Vector3.ProjectOnPlane(a - inside, along).normalized * ShadowReach;
            var n = Mathf.Clamp(Mathf.CeilToInt(along.magnitude / PointSpacing), 3, MaxPointsAlong * 2);
            for (var i = 0; i <= n; i++)
            {
                if (!look.Hides(a + along * (i / (float)n) + outward))
                    return true;
            }

            return false;
        }

        /// <summary>Points spread over a triangle, its middle first, then along its edges, then its inside.</summary>
        static void Points(in Triangle t, List<Vector3> points)
        {
            var middle = (t.A + t.B + t.C) / 3f;
            points.Add(middle);
            AlongEdge(t.A, t.B, middle, points);
            AlongEdge(t.B, t.C, middle, points);
            AlongEdge(t.C, t.A, middle, points);
            var longest = Mathf.Max((t.B - t.A).magnitude, (t.C - t.B).magnitude, (t.A - t.C).magnitude);
            var n = Mathf.Clamp(Mathf.CeilToInt(longest / PointSpacing), 3, MaxPointsAlong);
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n - i; j++)
                    points.Add(t.A + (t.B - t.A) * ((i + 0.33f) / n) + (t.C - t.A) * ((j + 0.33f) / n));
            }
        }

        static void AlongEdge(Vector3 from, Vector3 to, Vector3 middle, List<Vector3> points)
        {
            var n = Mathf.Clamp(Mathf.CeilToInt((to - from).magnitude / PointSpacing), 3, MaxPointsAlong * 2);
            for (var i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)n);
                points.Add(Vector3.MoveTowards(p, middle, EdgeInset));
            }
        }

        // ----- Models -----

        /// <summary>Groups that spin about their own X axis carry this name (<see cref="FacilityModelGroup"/>).</summary>
        const string WheelPrefix = "Wheel";
        const string SteeredPrefix = "WheelFront";

        /// <summary>
        /// Deletes the faces of a model's ProBuilder meshes that no look from above can reach, however the model is turned
        /// and however its wheels stand; a model that always stands the same way keeps only what <paramref name="onlyFrom"/>
        /// reaches. Every group is checked against itself, a wheel's inner side against the body too.
        /// Returns how many triangles went.
        /// </summary>
        public static int StripModel(GameObject model, params Vector3[] onlyFrom)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));
            var root = model.transform;
            var meshes = model.GetComponentsInChildren<ProBuilderMesh>(true);
            var body = new List<Triangle>();
            foreach (var mesh in meshes)
            {
                if (!IsWheel(mesh))
                    Collect(mesh, root.worldToLocalMatrix * mesh.transform.localToWorldMatrix, body);
            }

            var gone = 0;
            var points = new List<Vector3>();
            foreach (var mesh in meshes)
            {
                var place = root.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
                var own = new List<Triangle>();
                Collect(mesh, place, own);
                var wheel = IsWheel(mesh);
                var looks = wheel ? FromEverywhere(own) : onlyFrom.Length == 0 ? FromAbove(own) : From(onlyFrom, own);
                var outward = wheel ? Mathf.Sign(place.GetColumn(3).x) : 0f;
                List<Look> round = null;
                var unseen = new List<Face>();
                var positions = mesh.positions;
                foreach (var face in mesh.faces)
                {
                    var seen = false;
                    var inner = wheel;
                    var indexes = face.indexes;
                    for (var i = 0; i + 2 < indexes.Count && !seen; i += 3)
                    {
                        var t = Triangle.Of(place.MultiplyPoint3x4(positions[indexes[i]]), place.MultiplyPoint3x4(positions[indexes[i + 1]]), place.MultiplyPoint3x4(positions[indexes[i + 2]]));
                        seen = InView(t, looks, points);
                        inner &= t.Normal.x * outward < -0.99f;
                    }

                    if (seen && inner)
                    {
                        round ??= FromAbove(body);
                        seen = InnerSideInView(mesh, face, place, round, points);
                    }

                    if (!seen)
                    {
                        unseen.Add(face);
                        gone += indexes.Count / 3;
                    }
                }

                if (unseen.Count == 0 || unseen.Count == mesh.faces.Count)
                    continue;
                mesh.DeleteFaces(unseen);
                mesh.ToMesh();
                mesh.Refresh();
            }

            return gone;
        }

        static bool IsWheel(ProBuilderMesh mesh)
        {
            return mesh.name.StartsWith(WheelPrefix, StringComparison.Ordinal);
        }

        static void Collect(ProBuilderMesh mesh, Matrix4x4 place, List<Triangle> into)
        {
            var positions = mesh.positions;
            foreach (var face in mesh.faces)
            {
                var indexes = face.indexes;
                for (var i = 0; i + 2 < indexes.Count; i += 3)
                    into.Add(Triangle.Of(place.MultiplyPoint3x4(positions[indexes[i]]), place.MultiplyPoint3x4(positions[indexes[i + 1]]), place.MultiplyPoint3x4(positions[indexes[i + 2]])));
            }
        }

        /// <summary>Whether a wheel's face towards the body comes into view past the body, at any spin and any steering angle.</summary>
        static bool InnerSideInView(ProBuilderMesh wheel, Face face, Matrix4x4 place, IReadOnlyList<Look> looks, List<Vector3> points)
        {
            var steer = wheel.name.StartsWith(SteeredPrefix, StringComparison.Ordinal) ? FacilityTruckView.MaxSteerDegrees : 0f;
            var positions = wheel.positions;
            var indexes = face.indexes;
            for (var turned = -1; turned <= 1; turned++)
            {
                if (steer <= 0f && turned != 0)
                    continue;
                for (var spin = 0; spin < 360; spin += 12)
                {
                    var stand = place * Matrix4x4.Rotate(Quaternion.Euler(0f, steer * turned, 0f) * Quaternion.Euler(spin, 0f, 0f));
                    for (var i = 0; i + 2 < indexes.Count; i += 3)
                    {
                        var t = Triangle.Of(stand.MultiplyPoint3x4(positions[indexes[i]]), stand.MultiplyPoint3x4(positions[indexes[i + 1]]), stand.MultiplyPoint3x4(positions[indexes[i + 2]]));
                        if (InView(t, looks, points))
                            return true;
                    }
                }
            }

            return false;
        }

        // ----- What stands in the scene -----

        /// <summary>
        /// Gives every batching-static renderer of the scene a mesh of only the faces the camera can see, and for a shadow
        /// caster also those a sun shines on. Two-sided and see-through materials are left alone and hide nothing; so are
        /// ProBuilder models (their component rebuilds its mesh, and <see cref="StripModel"/> already went over them). The
        /// meshes live in the scene file, equal ones shared. Returns how many triangles went.
        /// </summary>
        public static int StripStanding(Scene scene, Vector3 toCamera, IReadOnlyList<Vector3> toSuns, Func<Transform, bool> comesAndGoes)
        {
            var renderers = new List<MeshRenderer>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (GameObjectUtility.AreStaticEditorFlagsSet(renderer.gameObject, StaticEditorFlags.BatchingStatic))
                        renderers.Add(renderer);
                }
            }

            return Strip(renderers, toCamera, toSuns, comesAndGoes);
        }

        /// <summary>The same for one thing that always stands the same way but comes and goes, checked against itself only (its meshes are merged, not ProBuilder's).</summary>
        public static int StripAlone(GameObject thing)
        {
            return Strip(new List<MeshRenderer>(thing.GetComponentsInChildren<MeshRenderer>(true)), ToCamera, ToSuns, null);
        }

        static int Strip(List<MeshRenderer> renderers, Vector3 toCamera, IReadOnlyList<Vector3> toSuns, Func<Transform, bool> comesAndGoes)
        {
            var standing = new List<Triangle>();
            var casting = new List<Triangle>();
            foreach (var renderer in renderers)
            {
                if (!IsSolid(renderer) || (comesAndGoes != null && comesAndGoes(renderer.transform)))
                    continue;
                var from = standing.Count;
                Collect(renderer, standing);
                if (renderer.shadowCastingMode != ShadowCastingMode.Off)
                    casting.AddRange(standing.GetRange(from, standing.Count - from));
            }

            var camera = new[] { new Look(toCamera, standing) };
            var suns = new Look[toSuns.Count];
            for (var i = 0; i < suns.Length; i++)
                suns[i] = new Look(toSuns[i], casting, sun: true);

            var gone = 0;
            var shared = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var points = new List<Vector3>();
            foreach (var renderer in renderers)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (!IsSolid(renderer) || filter == null || filter.sharedMesh == null || renderer.GetComponent<ProBuilderMesh>() != null)
                    continue;
                var mesh = filter.sharedMesh;
                var casts = renderer.shadowCastingMode != ShadowCastingMode.Off;
                var matrix = renderer.transform.localToWorldMatrix;
                var vertices = mesh.vertices;
                var kept = new List<int>[mesh.subMeshCount];
                var all = 0;
                var left = 0;
                var key = new System.Text.StringBuilder(mesh.GetInstanceID().ToString());
                for (var sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    kept[sub] = new List<int>();
                    var indexes = mesh.GetIndices(sub);
                    for (var i = 0; i + 2 < indexes.Length; i += 3)
                    {
                        all++;
                        var t = Triangle.Of(matrix.MultiplyPoint3x4(vertices[indexes[i]]), matrix.MultiplyPoint3x4(vertices[indexes[i + 1]]), matrix.MultiplyPoint3x4(vertices[indexes[i + 2]]));
                        if (!InView(t, camera, points) && !(casts && InView(t, suns, points)))
                            continue;
                        kept[sub].Add(indexes[i]);
                        kept[sub].Add(indexes[i + 1]);
                        kept[sub].Add(indexes[i + 2]);
                        key.Append(',').Append(sub).Append(':').Append(i);
                        left++;
                    }
                }

                // Something the camera never sees at all keeps its mesh: nothing to win by an empty one.
                if (left == all || left == 0)
                    continue;
                gone += all - left;
                var name = key.ToString();
                if (!shared.TryGetValue(name, out var seen))
                {
                    seen = Part(mesh, kept);
                    shared.Add(name, seen);
                }

                filter.sharedMesh = seen;
            }

            return gone;
        }

        static readonly int CullId = Shader.PropertyToID("_Cull");

        static bool IsSolid(MeshRenderer renderer)
        {
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null || material.renderQueue > (int)RenderQueue.GeometryLast
                    || material.IsKeywordEnabled("_ALPHATEST_ON")
                    || (material.HasProperty(CullId) && Mathf.RoundToInt(material.GetFloat(CullId)) != (int)CullMode.Back))
                    return false;
            }

            return true;
        }

        static void Collect(MeshRenderer renderer, List<Triangle> into)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null)
                return;
            var matrix = renderer.transform.localToWorldMatrix;
            var vertices = mesh.vertices;
            for (var sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var indexes = mesh.GetIndices(sub);
                for (var i = 0; i + 2 < indexes.Length; i += 3)
                    into.Add(Triangle.Of(matrix.MultiplyPoint3x4(vertices[indexes[i]]), matrix.MultiplyPoint3x4(vertices[indexes[i + 1]]), matrix.MultiplyPoint3x4(vertices[indexes[i + 2]])));
            }
        }

        /// <summary>A copy of <paramref name="mesh"/> with only the given triangles and the vertices they use.</summary>
        internal static Mesh Part(Mesh mesh, IReadOnlyList<List<int>> triangles)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var uv = mesh.uv;
            var at = new Dictionary<int, int>();
            var order = new List<int>();
            foreach (var list in triangles)
            {
                foreach (var index in list)
                {
                    if (at.ContainsKey(index))
                        continue;
                    at.Add(index, order.Count);
                    order.Add(index);
                }
            }

            T[] Take<T>(T[] from)
            {
                if (from == null || from.Length != vertices.Length)
                    return null;
                var to = new T[order.Count];
                for (var i = 0; i < to.Length; i++)
                    to[i] = from[order[i]];
                return to;
            }

            var part = new Mesh { name = mesh.name, indexFormat = order.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            part.vertices = Take(vertices);
            part.normals = Take(normals);
            part.tangents = Take(tangents);
            part.uv = Take(uv);
            part.subMeshCount = triangles.Count;
            for (var sub = 0; sub < triangles.Count; sub++)
            {
                var indexes = new int[triangles[sub].Count];
                for (var i = 0; i < indexes.Length; i++)
                    indexes[i] = at[triangles[sub][i]];
                part.SetTriangles(indexes, sub);
            }

            part.RecalculateBounds();
            return part;
        }
    }
}
