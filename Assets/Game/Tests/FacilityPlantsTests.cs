using System.Collections.Generic;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LogistiCore.Tests
{
    /// <summary>The Facility's painted trees, garden and grass edges (25 December): pictures facing a camera that never turns.</summary>
    public sealed class FacilityPlantsTests
    {
        static readonly Vector3 ToCamera = Quaternion.Euler(FacilityCameraRig.DefaultPitch, FacilityCameraRig.DefaultYaw, 0f) * Vector3.back;

        static List<FacilityPlants.Cell> Cells()
        {
            var cells = new List<FacilityPlants.Cell>();
            for (var i = 0; i < FacilityPlants.Conifers; i++)
                cells.Add(FacilityPlants.Conifer(i));
            for (var i = 0; i < FacilityPlants.Poplars; i++)
                cells.Add(FacilityPlants.Poplar(i));
            for (var i = 0; i < FacilityPlants.Rounds; i++)
                cells.Add(FacilityPlants.Round(i));
            for (var i = 0; i < FacilityPlants.ShrubKinds; i++)
                cells.Add(FacilityPlants.Shrub(i));
            for (var i = 0; i < FacilityPlants.FlowerKinds; i++)
                cells.Add(FacilityPlants.Flowers(i));
            return cells;
        }

        [Test]
        public void Pictures_LieOnTheSheet_ApartFromEachOther()
        {
            var cells = Cells();
            for (var i = 0; i < cells.Count; i++)
            {
                var a = cells[i].Pixels;
                Assert.GreaterOrEqual(a.xMin, 0);
                Assert.GreaterOrEqual(a.yMin, 0);
                Assert.LessOrEqual(a.xMax, FacilityPlants.SheetSize);
                Assert.LessOrEqual(a.yMax, FacilityPlants.SheetSize);
                for (var j = i + 1; j < cells.Count; j++)
                    Assert.IsFalse(a.Overlaps(cells[j].Pixels), "pictures " + i + " and " + j);
            }
        }

        [Test]
        public void ACard_FacesTheCamera_StandsOnItsFoot_AndClearsTheGround()
        {
            var parent = new GameObject("Plants").transform;
            try
            {
                var foot = new Vector3(12f, 0f, -7f);
                foreach (var cell in Cells())
                {
                    FacilityPlants.Card(parent, null, cell, foot, 1.3f, Color.white, Color.white);
                    var card = parent.GetChild(parent.childCount - 1);
                    var mesh = card.GetComponent<MeshFilter>().sharedMesh;
                    var lowest = float.MaxValue;
                    foreach (var vertex in mesh.vertices)
                        lowest = Mathf.Min(lowest, card.TransformPoint(vertex).y);
                    Assert.Greater(lowest, 0f, "nothing of the picture sinks into the ground");

                    var t = mesh.triangles;
                    var v = mesh.vertices;
                    for (var i = 0; i < t.Length; i += 3)
                    {
                        var normal = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized;
                        Assert.Greater(Vector3.Dot(normal, ToCamera), 0.999f, "square to the camera");
                    }

                    // On the screen the foot lies on the picture's middle line, as far up as the cell says.
                    var up = Quaternion.Euler(FacilityCameraRig.DefaultPitch, FacilityCameraRig.DefaultYaw, 0f) * Vector3.up;
                    var low = Vector3.Dot(card.TransformPoint(v[0]) - foot, up);
                    Assert.AreEqual(-cell.Below * 1.3f, low, 0.001f);
                }
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void TheScene_ShowsPaintedTrees_InOneSortedMesh_AndAGardenOfOneRenderer()
        {
            Assert.IsTrue(FacilityPlants.Painted, "the plants' sheet is committed");
            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && active.isDirty && !Application.isBatchMode)
                Assert.Ignore("Save the open scene to run the facility scene test.");
            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                MeshRenderer grove = null;
                MeshRenderer edges = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (renderer.sharedMaterial == null || renderer.sharedMaterial.name != "FacilityPlants")
                            continue;
                        if (renderer.name.StartsWith("Trees"))
                            grove = renderer;
                        else if (renderer.transform.parent.name == FacilitySceneSetup.GrassEdgesName)
                            edges = renderer;
                    }
                }

                Assert.IsNotNull(grove, "every tree in one renderer");
                Assert.IsNotNull(edges, "every grass edge in one renderer");
                var material = grove.sharedMaterial;
                Assert.Less(material.renderQueue, (int)RenderQueue.Transparent, "before the fence's wire and the lamps' light");
                Assert.AreEqual("LogistiCore/Facility Plants", material.shader.name, "it writes depth: a crown hides what is drawn after it and stands behind it");
                Assert.AreEqual(ShadowCastingMode.Off, grove.shadowCastingMode);

                // Two quads a tree: its shadow on the ground, then its picture, the farthest tree first.
                var mesh = grove.GetComponent<MeshFilter>().sharedMesh;
                var triangles = mesh.triangles;
                Assert.AreEqual(FacilityYardDecor.TreeCount * 4, triangles.Length / 3);
                var vertices = mesh.vertices;
                var before = float.MinValue;
                for (var tree = 0; tree < FacilityYardDecor.TreeCount; tree++)
                {
                    var near = Vector3.Dot(vertices[triangles[tree * 12 + 6]], ToCamera);
                    // Their lower edges reach out by different lengths, so neighbours at one depth may differ a little.
                    Assert.Greater(near, before - 1.2f, "tree " + tree + " comes after the ones behind it");
                    before = Mathf.Max(before, near);
                }

                var garden = FacilityShell.FindGrowth(scene).Stage(FacilityGrowthLayout.Garden).GetComponentsInChildren<MeshRenderer>(true);
                Assert.AreEqual(1, garden.Length, "shrubs, flowers, earth and shadows in one draw");
                var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
                FacilityGrowthLayout.Place(FacilityGrowthLayout.Garden, out var center, out var half, out _, out _);
                var bounds = garden[0].bounds;
                Assert.Less(bounds.max.x, routes.ToWorld(center + half).x + 1f, "inside the garden's strip");
                Assert.Greater(bounds.min.x, routes.ToWorld(center - half).x - 2f);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
