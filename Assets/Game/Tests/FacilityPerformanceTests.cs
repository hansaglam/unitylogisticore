using System.Collections.Generic;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day-9 performance budget (docs/design/performans-butcesi.md): the per-frame paths the audit changed allocate
    /// nothing and do no repeated work, and the generated Facility scene stays inside its renderer, shadow caster and
    /// collider budget with its standing scenery static-batched.
    /// </summary>
    public class FacilityPerformanceTests
    {
        /// <summary>Renderers in the generated scene (9 Dec baseline: 463).</summary>
        public const int MaxSceneRenderers = 600;

        /// <summary>Renderers that cast shadows (9 Dec baseline: 235); flat markings and small parts cast none.</summary>
        public const int MaxShadowCasters = 300;

        /// <summary>Mesh triangles of all scene renderers (cubes, a few cylinders, the ground plane; baseline about 7k).</summary>
        public const int MaxSceneTriangles = 20000;

        const float Step = 1f / 60f;

        readonly List<Object> _made = new List<Object>();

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

        GameObject Make(string name)
        {
            var item = new GameObject(name);
            _made.Add(item);
            return item;
        }

        // ----- Per-frame paths -----

        [Test]
        public void DockDoor_WithoutAMatchingRamp_LooksAgainOncePerSecond_AndDoesNotAllocate()
        {
            var driver = Make("TruckLoop").AddComponent<FacilityTruckLoopDriver>();
            var ramp = Make("Ramp");
            FacilityStructureModels.BuildRamp(ramp.transform, FacilityPlotLayout.DefaultCellSize, 2, 2, new FacilityBuildMaterials());
            var door = ramp.GetComponent<FacilityDockDoor>();
            ramp.transform.position = new Vector3(500f, 0f, 500f);
            door.Bind(driver, -1);

            door.Tick(Step);
            Assert.AreEqual(-1, door.Ramp, "far from every ramp");

            // Moved onto ramp 1 within the second: not scanned again yet.
            var offset = door.Door.position - ramp.transform.position;
            ramp.transform.position = driver.Routes.Door(0) - new Vector3(offset.x, 0f, offset.z);
            door.Tick(Step);
            Assert.AreEqual(-1, door.Ramp, "no ramp scan every frame");

            door.Tick(1f);
            Assert.AreEqual(0, door.Ramp, "found on the next once-a-second look");

            ramp.transform.position = new Vector3(500f, 0f, 500f);
            door.Bind(driver, -1);
            door.Tick(Step);
            Assert.That(() =>
            {
                for (var i = 0; i < 300; i++)
                    door.Tick(Step);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void BuildMode_Tick_ChecksCompletionOncePerRead_AndDoesNotAllocate()
        {
            var buildMode = Make("BuildMode").AddComponent<FacilityBuildMode>();
            var controller = buildMode.Controller;
            Assert.IsNotNull(controller);

            buildMode.Tick(Step);
            var afterFirst = buildMode.CompletionSyncCount;
            Assert.AreEqual(1, afterFirst, "the first frame checks the current read");

            Assert.That(() =>
            {
                for (var i = 0; i < 600; i++)
                    buildMode.Tick(Step);
            }, Is.Not.AllocatingGCMemory());
            Assert.AreEqual(afterFirst, buildMode.CompletionSyncCount, "the same read is not checked again every frame");
        }

        [Test]
        public void GateBarriers_DoNotAllocatePerFrame()
        {
            var driver = Make("TruckLoop").AddComponent<FacilityTruckLoopDriver>();
            var fence = Make("Fence");
            var entry = new GameObject("BarrierArm").transform;
            entry.SetParent(fence.transform, false);
            var exit = new GameObject("ExitBarrierArm").transform;
            exit.SetParent(fence.transform, false);
            var barriers = fence.AddComponent<FacilityGateBarriers>();
            barriers.Configure(driver, entry, exit, FacilityPlotLayout.DefaultCellSize);

            // Warm up: the first ticks build the yard, its pools and the barrier geometry.
            for (var i = 0; i < 120; i++)
            {
                driver.Tick(0.05f);
                barriers.Tick(0.05f);
            }

            Assert.That(() =>
            {
                for (var i = 0; i < 600; i++)
                    barriers.Tick(Step);
            }, Is.Not.AllocatingGCMemory());
        }

        // ----- Generated scene budget -----

        [Test]
        public void FacilityScene_StaysInsideTheRendererShadowAndColliderBudget()
        {
            if (EditorApplication.isPlaying)
                Assert.Ignore("Exit Play mode to run the facility scene budget test.");
            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && active.isDirty && !Application.isBatchMode)
                Assert.Ignore("Save the open scene to run the facility scene budget test.");

            FacilitySceneSetup.EnsureAll(openScene: false);
            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                var renderers = 0;
                var casters = 0;
                var triangles = 0;
                var colliders = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    colliders += root.GetComponentsInChildren<Collider>(true).Length;
                    foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        renderers++;
                        if (renderer.shadowCastingMode != ShadowCastingMode.Off)
                            casters++;
                        var filter = renderer.GetComponent<MeshFilter>();
                        var mesh = filter != null ? filter.sharedMesh : null;
                        if (mesh == null)
                            continue;
                        for (var sub = 0; sub < mesh.subMeshCount; sub++)
                            triangles += (int)(mesh.GetIndexCount(sub) / 3);
                    }
                }

                Assert.AreEqual(0, colliders, "nothing in the facility uses physics: taps use a plane raycast");
                Assert.LessOrEqual(renderers, MaxSceneRenderers, "renderers");
                Assert.LessOrEqual(casters, MaxShadowCasters, "shadow casters");
                Assert.LessOrEqual(triangles, MaxSceneTriangles, "triangles");

                foreach (var name in new[] { FacilitySceneSetup.DecorName, FacilitySceneSetup.YardName, FacilitySceneSetup.MainRoadName })
                {
                    var root = FindRoot(scene, name);
                    Assert.IsNotNull(root, name);
                    foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                        Assert.IsTrue((flags & StaticEditorFlags.BatchingStatic) != 0, name + "/" + renderer.name + " is static-batched");
                    }
                }

                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        foreach (var material in renderer.sharedMaterials)
                        {
                            if (material != null)
                                Assert.IsTrue(AssetDatabase.Contains(material), renderer.name + " uses a material asset (no instance)");
                        }
                    }
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static GameObject FindRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                    return root;
            }

            return null;
        }
    }
}
