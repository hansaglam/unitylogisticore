using System.Collections.Generic;
using LogistiCore.EditorTools;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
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

        /// <summary>
        /// The busiest moment the game can show (24 December): five ramps with their wings and the cold room, as many trucks as
        /// the yard ever holds at once, the visitors among them, a loaded forklift on every ramp, the whole staff walking,
        /// both cars on the road, three trucks waiting at the gate (facility moments) and all five growth stages. All of it
        /// together stays inside the same budget as the scene.
        /// </summary>
        [Test]
        public void TheBusiestMoment_WithEveryTruckMomentAndGrowthStage_StaysInsideTheTriangleBudget()
        {
            if (EditorApplication.isPlaying)
                Assert.Ignore("Exit Play mode to run the facility scene budget test.");
            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && active.isDirty && !Application.isBatchMode)
                Assert.Ignore("Save the open scene to run the facility scene budget test.");

            var total = BusiestMoment(out var parts);
            Assert.LessOrEqual(total, MaxSceneTriangles, parts);
        }

        /// <summary>The triangles of the busiest moment, and what they are.</summary>
        internal static int BusiestMoment(out string what)
        {
            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                var now = new System.DateTime(2026, 12, 24, 10, 0, 0, System.DateTimeKind.Utc);
                var backend = new FacilityDemoBuildBackend(() => now);
                var controller = new FacilityBuildController(backend);
                var buildMode = FindRoot(scene, FacilityBuildMode.ObjectName).GetComponent<FacilityBuildMode>();
                buildMode.AttachForTests(controller);
                controller.Refresh();
                var step = 0;
                for (var i = 0; i < 4; i++)
                {
                    var cold = i == 3;
                    string id = null;
                    backend.Execute(ClientFacilityCallables.PlaceStructure, Command(++step, "structureType",
                        cold ? ClientFacilityVocabulary.ColdRoom : ClientFacilityVocabulary.ExtraRamp, "ordinal", cold ? 1L : i + 1L), o =>
                    {
                        Assert.IsTrue(o.Ok, o.DetailsCode);
                        Assert.IsTrue(ClientFacilityParser.TryParsePlace(o.Envelope.Result, out var place));
                        id = place.StructureId;
                    });
                    now = now.AddHours(3);
                    backend.Execute(ClientFacilityCallables.ClaimStructureCompletion, Command(++step, "structureId", id), o => Assert.IsTrue(o.Ok, o.DetailsCode));
                }

                controller.Refresh();
                buildMode.Appear.FinishAll();

                var growth = FindRoot(scene, FacilityGrowthView.ObjectName).GetComponent<FacilityGrowthView>();
                growth.Show(FacilityGrowth.StageCount);
                Assert.AreEqual(FacilityGrowth.StageCount, growth.Shown);

                var driver = FacilityShell.FindTruckLoop(scene);
                driver.Tick(0.05f);
                Assert.AreEqual(FacilityTruckYard.MaxRamps, driver.RampCount);

                var workers = FacilityShell.FindWorkers(scene);
                Assert.AreEqual(FacilityWorkers.MaxVisible, workers.VisibleCount, "the whole staff walks");
                foreach (var car in FindRoot(scene, FacilitySceneSetup.RoadTrafficName).GetComponentsInChildren<Transform>(true))
                    car.gameObject.SetActive(true);

                var standing = 0;
                var parts = new List<string>();
                foreach (var root in scene.GetRootGameObjects())
                {
                    // The trucks and forklifts are counted below, as many as there are at once.
                    if (root.GetComponentInChildren<FacilityTruckView>(true) != null || root.GetComponentInChildren<FacilityForkliftView>(true) != null)
                        continue;
                    var drawn = Drawn(root);
                    standing += drawn;
                    if (drawn > 0)
                        parts.Add(root.name + " " + drawn);
                }

                var together = MostTrucksTogether();
                Assert.That(together, Is.InRange(FacilityTruckYard.MaxRamps, FacilityTruckYard.MaxTrucks));
                driver.TruckView(0).gameObject.SetActive(true);
                var trucks = Drawn(driver.TruckView(0).gameObject) * together;

                var forklifts = 0;
                for (var ramp = 0; ramp < FacilityTruckYard.MaxRamps; ramp++)
                {
                    var forklift = driver.ForkliftView(ramp);
                    forklift.gameObject.SetActive(true);
                    // With its pallet on the forks.
                    foreach (var part in forklift.GetComponentsInChildren<Transform>(true))
                        part.gameObject.SetActive(true);
                    forklifts += Drawn(forklift.gameObject);
                }

                var waiting = FindRoot(scene, FacilityMomentView.TruckTemplateName);
                waiting.SetActive(true);
                var moments = Drawn(waiting) * ClientFacilityMoments.MaxMoments;

                Assert.Greater(trucks, 0);
                Assert.Greater(moments, 0);
                what = together + " trucks " + trucks + ", forklifts " + forklifts + ", moments " + moments + ", standing " + standing + ": " + string.Join(", ", parts);
                return standing + trucks + forklifts + moments;
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Contracts that turn up in heaps, with quiet times between them that bring the visitors in.</summary>
        sealed class Heaps
        {
            public MapJobsSnapshot Now;
            int _ids;

            public void Give(int count)
            {
                var rows = new List<MapJobsItem>(count);
                for (var i = 0; i < count; i++)
                {
                    rows.Add(new MapJobsItem("heap" + _ids++, MapJobContractStatus.Accepted, false, "istanbul", "ankara", "lc_dev_general_freight_v1",
                        "12", "synthetic_units", "600", "LGC", 2, "", MapJobDeliveryStatus.None, "", ""));
                }

                Now = new MapJobsSnapshot(MapJobsStatus.Ready, rows.ToArray(), "", MapJobCategory.Active, false);
            }
        }

        /// <summary>
        /// The most trucks a five-ramp yard has on site at once, the player's own and the visitors: an hour and a half of
        /// heaps of contracts, each turning up at another moment of the visitors' round.
        /// </summary>
        static int MostTrucksTogether()
        {
            var heaps = new Heaps();
            heaps.Give(0);
            var source = new FacilityContractShipmentSource(() => heaps.Now, new FakeFacilityContract(), () => "player_1", new FacilityServedSet());
            var yard = new FacilityTruckYard(FacilityLoopTimings.Default, source, FacilityTruckYard.MaxRamps);
            yard.TruckDeparted += source.MarkServed;
            var most = 0;
            const float step = 0.25f;
            var full = false;
            var left = 60f;
            for (var t = 0f; t < 5400f; t += step)
            {
                left -= step;
                if (left <= 0f)
                {
                    full = !full;
                    heaps.Give(full ? 12 : 0);
                    left = full ? 200f : 150f + 7f * ((int)(t / 350f) % 9);
                }

                yard.Step(step);
                var together = 0;
                for (var i = 0; i < FacilityTruckYard.MaxTrucks; i++)
                {
                    if (yard.IsTruckActive(i))
                        together++;
                }

                most = Mathf.Max(most, together);
            }

            return most;
        }

        static Dictionary<string, object> Command(int n, params object[] payload)
        {
            return new Dictionary<string, object>
            {
                { "protocolVersion", 1L }, { "idempotencyKey", "busiest_moment_" + n }, { "payload", FacilityBuildFixtures.Map(payload) }
            };
        }

        /// <summary>The triangles of everything switched on under <paramref name="root"/>.</summary>
        static int Drawn(GameObject root)
        {
            var triangles = 0;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                // A switched-off root still hands out its children (the gate truck's template, which is never drawn itself).
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || filter == null || filter.sharedMesh == null)
                    continue;
                for (var sub = 0; sub < filter.sharedMesh.subMeshCount; sub++)
                    triangles += (int)(filter.sharedMesh.GetIndexCount(sub) / 3);
            }

            return triangles;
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
