using System.Collections.Generic;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Leaving out the faces nobody can see (24 December, <see cref="FacilityUnseenFaces"/>) never changes the picture: a
    /// face goes only when neither the camera nor, for a shadow, the sun reaches it, and no look from the camera's height
    /// sees into one of our models.
    /// </summary>
    public sealed class FacilityUnseenFacesTests
    {
        readonly List<Object> _made = new List<Object>();
        Material _solid;

        [SetUp]
        public void SetUp()
        {
            _solid = Make(new Material(Shader.Find("Universal Render Pipeline/Simple Lit")));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _made)
            {
                if (item != null)
                    Object.DestroyImmediate(item);
            }

            _made.Clear();
        }

        T Make<T>(T item) where T : Object
        {
            _made.Add(item);
            return item;
        }

        MeshFilter Box(Transform parent, Vector3 center, Vector3 size, bool casts)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = center;
            item.transform.localScale = size;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _solid;
            renderer.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return item.GetComponent<MeshFilter>();
        }

        static int Triangles(MeshFilter filter)
        {
            return filter.sharedMesh.triangles.Length / 3;
        }

        static bool Has(MeshFilter filter, Vector3 normal)
        {
            foreach (var n in filter.sharedMesh.normals)
            {
                if (Vector3.Dot(n, normal) > 0.99f)
                    return true;
            }

            return false;
        }

        [Test]
        public void ABox_KeepsTheThreeSidesTheCameraSees_AndForAShadowTheOneTheSunSees()
        {
            var root = Make(new GameObject("Root"));
            var quiet = Box(root.transform, Vector3.up, Vector3.one, false);
            var casting = Box(root.transform, new Vector3(20f, 1f, 0f), Vector3.one, true);
            FacilityUnseenFaces.StripAlone(root);

            Assert.AreEqual(6, Triangles(quiet));
            foreach (var side in new[] { Vector3.left, Vector3.back, Vector3.up })
            {
                Assert.IsTrue(Has(quiet, side), "the camera sees " + side);
                Assert.IsTrue(Has(casting, side), "the camera sees " + side);
            }

            Assert.AreEqual(8, Triangles(casting));
            Assert.IsTrue(Has(casting, Vector3.right), "the sun's shadow needs its east side");
        }

        [Test]
        public void AFaceUnderAnotherBox_Goes_ButStaysWhenAStripOfItShows()
        {
            var root = Make(new GameObject("Root"));
            var covered = Box(root.transform, new Vector3(0f, 0.5f, 0f), Vector3.one, false);
            Box(root.transform, new Vector3(0f, 1.5f, 0f), Vector3.one, false);
            var peeping = Box(root.transform, new Vector3(20f, 0.5f, 0f), Vector3.one, false);
            Box(root.transform, new Vector3(20.01f, 1.5f, 0f), Vector3.one, false);
            FacilityUnseenFaces.StripAlone(root);
            Assert.IsFalse(Has(covered, Vector3.up), "nothing of its top shows");
            Assert.IsTrue(Has(peeping, Vector3.up), "one centimetre of its top shows");
        }

        [Test]
        public void SeeThroughAndTwoSidedThings_AreLeftAlone_AndHideNothing()
        {
            var root = Make(new GameObject("Root"));
            var glass = Make(new Material(_solid));
            glass.renderQueue = (int)RenderQueue.Transparent;
            var behind = Box(root.transform, new Vector3(0f, 0.5f, 0f), Vector3.one, false);
            var over = Box(root.transform, new Vector3(0f, 1.5f, 0f), Vector3.one, false);
            over.GetComponent<MeshRenderer>().sharedMaterial = glass;
            FacilityUnseenFaces.StripAlone(root);
            Assert.AreEqual(12, Triangles(over));
            Assert.IsTrue(Has(behind, Vector3.up), "seen through the glass");
        }

        [Test]
        public void TheGround_IsOneSquare_WithThePlanesSizeAndPicture()
        {
            var plane = Make(GameObject.CreatePrimitive(PrimitiveType.Plane)).GetComponent<MeshFilter>().sharedMesh;
            var ground = Make(FacilityUnseenFaces.Ground());
            Assert.AreEqual(2, ground.triangles.Length / 3);
            Assert.Less((plane.bounds.min - ground.bounds.min).magnitude, 1e-4f);
            Assert.Less((plane.bounds.max - ground.bounds.max).magnitude, 1e-4f);
            for (var i = 0; i < ground.vertexCount; i++)
            {
                var at = System.Array.FindIndex(plane.vertices, v => (v - ground.vertices[i]).sqrMagnitude < 1e-6f);
                Assert.GreaterOrEqual(at, 0);
                Assert.Less((plane.uv[at] - ground.uv[i]).magnitude, 1e-4f, "corner " + i);
            }
        }

        // ----- No look sees into a model -----

        struct Tri
        {
            public Vector3 A;
            public Vector3 AB;
            public Vector3 AC;
            public Vector3 Normal;
        }

        static List<Tri> Collect(GameObject model)
        {
            var list = new List<Tri>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var matrix = filter.transform.localToWorldMatrix;
                var vertices = filter.sharedMesh.vertices;
                var indexes = filter.sharedMesh.triangles;
                for (var i = 0; i < indexes.Length; i += 3)
                {
                    var a = matrix.MultiplyPoint3x4(vertices[indexes[i]]);
                    var ab = matrix.MultiplyPoint3x4(vertices[indexes[i + 1]]) - a;
                    var ac = matrix.MultiplyPoint3x4(vertices[indexes[i + 2]]) - a;
                    list.Add(new Tri { A = a, AB = ab, AC = ac, Normal = Vector3.Cross(ab, ac).normalized });
                }
            }

            return list;
        }

        /// <summary>The nearest surface along every ray must be an outside; an inside means a visible face was left out.</summary>
        static void AssertNoLookInside(List<Tri> model, Vector3 toCamera, string what)
        {
            const int rays = 26;
            var bounds = new Bounds(model[0].A, Vector3.zero);
            foreach (var t in model)
            {
                bounds.Encapsulate(t.A);
                bounds.Encapsulate(t.A + t.AB);
                bounds.Encapsulate(t.A + t.AC);
            }

            var right = Vector3.Cross(Vector3.up, toCamera).normalized;
            var up = Vector3.Cross(toCamera, right);
            var reach = bounds.extents.magnitude;
            var step = -toCamera;
            for (var i = 0; i < rays * rays; i++)
            {
                var x = ((i % rays + 0.37f) / rays * 2f - 1f) * reach;
                var y = ((i / rays + 0.61f) / rays * 2f - 1f) * reach;
                var from = bounds.center + right * x + up * y + toCamera * (reach * 2f);
                var front = float.PositiveInfinity;
                var back = float.PositiveInfinity;
                foreach (var t in model)
                {
                    var facing = Vector3.Dot(t.Normal, toCamera);
                    if (Mathf.Abs(facing) < 1e-3f)
                        continue;
                    var p = Vector3.Cross(step, t.AC);
                    var det = Vector3.Dot(t.AB, p);
                    if (Mathf.Abs(det) < 1e-9f)
                        continue;
                    var s = from - t.A;
                    var u = Vector3.Dot(s, p) / det;
                    if (u < 0f || u > 1f)
                        continue;
                    var q = Vector3.Cross(s, t.AB);
                    var v = Vector3.Dot(step, q) / det;
                    if (v < 0f || u + v > 1f)
                        continue;
                    var distance = Vector3.Dot(t.AC, q) / det;
                    if (facing > 0f)
                        front = Mathf.Min(front, distance);
                    else
                        back = Mathf.Min(back, distance);
                }

                Assert.IsFalse(back < front - 2e-3f, what + ": the camera looks into it at ray " + i);
            }
        }

        static IEnumerable<string> Slots => FacilityModelBlueprints.Slots;

        [TestCaseSource(nameof(Slots))]
        public void NoLookFromTheCamerasHeight_SeesIntoAModel(string slot)
        {
            var model = Make(FacilityModelBuilder.Instantiate(FacilityModelBlueprints.For(slot), new Dictionary<string, Material>()));
            if (slot == FacilityModelKit.RampDoor)
            {
                // The door's model is stretched to the opening, and squeezed while it rolls up.
                var width = FacilityStructureModels.DoorWidth(FacilityV3Layout.Ramp(1).W * FacilityPlotLayout.DefaultCellSize);
                var height = FacilityStructureModels.DoorHeight - FacilityStructureModels.DockHeight;
                foreach (var open in new[] { 0f, 0.3f, 0.6f })
                {
                    model.transform.localScale = new Vector3(width, height * (1f - open), FacilityStructureModels.DoorThickness);
                    AssertNoLookInside(Collect(model), FacilityUnseenFaces.ToCamera, slot + " open " + open);
                }

                return;
            }

            var triangles = Collect(model);
            if (slot == FacilityModelKit.WarehouseBase || slot == FacilityModelKit.Wing || slot == FacilityModelKit.Booth)
            {
                AssertNoLookInside(triangles, FacilityUnseenFaces.ToCamera, slot);
                return;
            }

            for (var yaw = 0; yaw < 360; yaw += 24)
                AssertNoLookInside(triangles, Quaternion.Euler(0f, yaw, 0f) * FacilityUnseenFaces.ToCamera, slot + " turned " + yaw);
        }
    }
}
