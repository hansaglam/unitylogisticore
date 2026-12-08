using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility scene builds with or without optional models (<see cref="FacilityModelKit"/>): with no model files
    /// (the committed state) it builds the primitives; with a slot's model it places the model fitted to the slot's box and
    /// leaves that primitive out, and the trucks, forklift and workers keep working. The "with" case uses throwaway prefab
    /// models in a scratch folder, removed afterwards, and rebuilds the scene without them.
    /// </summary>
    public class FacilityModelKitTests
    {
        const string ScratchFolder = "Assets/Game/Facility/ModelKitTestScratch";

        static void RequireEditorReady()
        {
            if (EditorApplication.isPlaying)
                Assert.Ignore("Exit Play mode to run the facility model tests.");

            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && active.isDirty && !Application.isBatchMode)
                Assert.Ignore("Save the open scene to run the facility model tests.");
        }

        /// <summary>A throwaway "model": a 2 × 1 × 4 box with a collider, saved as the slot's prefab in the scratch folder.</summary>
        static void WriteProbeModel(string slot)
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            probe.transform.localScale = new Vector3(2f, 1f, 4f);
            PrefabUtility.SaveAsPrefabAsset(probe, ScratchFolder + "/" + slot + ".prefab");
            Object.DestroyImmediate(probe);
        }

        static void MakeScratch()
        {
            if (!AssetDatabase.IsValidFolder(ScratchFolder))
                AssetDatabase.CreateFolder("Assets/Game/Facility", "ModelKitTestScratch");
        }

        static void RemoveScratch()
        {
            FacilityModelKit.Folder = null;
            if (AssetDatabase.IsValidFolder(ScratchFolder))
                AssetDatabase.DeleteAsset(ScratchFolder);
        }

        [TearDown]
        public void TearDown()
        {
            RemoveScratch();
        }

        [Test]
        public void WithoutModels_EverySlotFallsBackToPrimitives()
        {
            Assert.AreEqual(FacilityModelKit.DefaultFolder, FacilityModelKit.Folder);
            FacilityModelKit.Folder = ScratchFolder + "/Missing";
            var parent = new GameObject("Parent");
            try
            {
                foreach (var slot in FacilityModelKit.Slots)
                {
                    Assert.IsFalse(FacilityModelKit.Has(slot), slot);
                    Assert.IsNull(FacilityModelKit.TryPlace(slot, parent.transform, Vector3.zero, Vector3.one, false), slot);
                }

                Assert.AreEqual(0, parent.transform.childCount, "nothing placed");
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void WithAModel_ItIsFittedIntoTheSlotBox_WithoutColliders()
        {
            RequireEditorReady();
            MakeScratch();
            WriteProbeModel(FacilityModelKit.TruckCab);
            FacilityModelKit.Folder = ScratchFolder;
            var parent = new GameObject("Parent");
            try
            {
                parent.transform.position = new Vector3(5f, 0f, -3f);
                var center = new Vector3(0f, 1.85f, 0.6f);
                var size = new Vector3(2.5f, 3.7f, 3.6f);
                var model = FacilityModelKit.TryPlace(FacilityModelKit.TruckCab, parent.transform, center, size, isStatic: false);
                Assert.IsNotNull(model);
                Assert.AreEqual(FacilityModelKit.ModelPrefix + FacilityModelKit.TruckCab, model.name);
                Assert.AreEqual(0, model.GetComponentsInChildren<Collider>(true).Length, "colliders removed");
                Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(model.gameObject, StaticEditorFlags.BatchingStatic), "a moving model is not static");

                var bounds = model.GetComponentInChildren<Renderer>().bounds;
                var boxMin = parent.transform.TransformPoint(center - size * 0.5f);
                var boxMax = parent.transform.TransformPoint(center + size * 0.5f);
                Assert.GreaterOrEqual(bounds.min.x, boxMin.x - 1e-3f);
                Assert.LessOrEqual(bounds.max.x, boxMax.x + 1e-3f);
                Assert.GreaterOrEqual(bounds.min.z, boxMin.z - 1e-3f);
                Assert.LessOrEqual(bounds.max.z, boxMax.z + 1e-3f);
                Assert.AreEqual(boxMin.y, bounds.min.y, 1e-3f, "stands on the box floor");
                Assert.AreEqual(parent.transform.TransformPoint(center).x, bounds.center.x, 1e-3f, "centred");
                Assert.AreEqual(parent.transform.TransformPoint(center).z, bounds.center.z, 1e-3f);
                Assert.AreEqual(size.z, bounds.size.z, 1e-3f, "uniformly scaled to the tightest side (4 m long probe into 3.6 m)");
                Assert.AreEqual(bounds.size.x * 2f, bounds.size.z, 1e-3f, "proportions kept");

                Assert.IsTrue(FacilityModelKit.Has(FacilityModelKit.TruckCab));
                Assert.IsFalse(FacilityModelKit.Has(FacilityModelKit.Trailer), "other slots stay primitives");
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void Fit_KeepsTheModelInsideTheBox()
        {
            Assert.AreEqual(0.5f, FacilityModelKit.Fit(new Vector3(2f, 2f, 2f), Vector3.one), 1e-5f);
            Assert.AreEqual(3f, FacilityModelKit.Fit(new Vector3(1f, 1f, 4f), new Vector3(3f, 3f, 12f)), 1e-5f);
            Assert.AreEqual(2f, FacilityModelKit.Fit(new Vector3(1f, 0f, 1f), new Vector3(2f, 5f, 2f)), 1e-5f, "a flat model ignores its zero side");
            Assert.AreEqual(1f, FacilityModelKit.Fit(Vector3.zero, Vector3.one), "an empty model keeps its scale");
        }

        [Test]
        public void SceneSetup_WithEveryModel_StillWiresTheYard_AndWithoutRestoresThePrimitives()
        {
            RequireEditorReady();
            MakeScratch();
            foreach (var slot in FacilityModelKit.Slots)
                WriteProbeModel(slot);
            FacilityModelKit.Folder = ScratchFolder;
            try
            {
                FacilitySceneSetup.EnsureAll(openScene: false);
                AssertScene(withModels: true);
            }
            finally
            {
                RemoveScratch();
                FacilitySceneSetup.EnsureAll(openScene: false);
            }

            AssertScene(withModels: false);
        }

        static void AssertScene(bool withModels)
        {
            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                FacilityTruckView truck = null;
                FacilityForkliftView forklift = null;
                FacilityWorkers workers = null;
                FacilityTruckLoopDriver loop = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    truck = truck != null ? truck : root.GetComponentInChildren<FacilityTruckView>(true);
                    forklift = forklift != null ? forklift : root.GetComponentInChildren<FacilityForkliftView>(true);
                    workers = workers != null ? workers : root.GetComponentInChildren<FacilityWorkers>(true);
                    loop = loop != null ? loop : root.GetComponentInChildren<FacilityTruckLoopDriver>(true);
                }

                var what = withModels ? "with models" : "without models";
                Assert.IsNotNull(truck, what);
                Assert.IsNotNull(truck.Cab, what);
                Assert.IsNotNull(truck.Trailer, what);
                Assert.AreEqual(2, truck.LiverySlotCount, what + ": the livery slots stay");
                Assert.AreEqual(withModels, truck.Cab.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.TruckCab) != null, what + ": cab model");
                Assert.AreEqual(!withModels, truck.Cab.Find("Body") != null, what + ": cab primitives");
                Assert.AreEqual(withModels, truck.Trailer.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.Trailer) != null, what + ": trailer model");
                Assert.AreEqual(!withModels, truck.Trailer.Find("Body") != null, what + ": trailer primitives");

                Assert.IsNotNull(forklift, what);
                Assert.IsNotNull(forklift.Forks, what + ": the forks stay animated primitives");
                Assert.IsNotNull(forklift.Pallet, what);
                Assert.AreEqual(withModels, forklift.transform.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.Forklift) != null, what + ": forklift model");
                Assert.AreEqual(!withModels, forklift.transform.Find("Body") != null, what + ": forklift primitives");

                Assert.IsNotNull(workers, what);
                Assert.AreEqual(FacilityYardDecor.WorkerCount, workers.WorkerCount, what);
                var body = workers.transform.GetChild(0).Find("Body");
                Assert.IsNotNull(body, what + ": the bobbing body");
                Assert.AreEqual(withModels, body.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.Worker) != null, what + ": worker model");
                Assert.AreEqual(!withModels, body.Find("Vest") != null, what + ": worker primitives");

                Assert.IsNotNull(loop, what);
                Assert.AreSame(truck, loop.Truck, what);
                Assert.AreSame(forklift, loop.Forklift, what);
                var models = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var part in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (part.name.StartsWith(FacilityModelKit.ModelPrefix, System.StringComparison.Ordinal))
                            models++;
                    }
                }

                if (withModels)
                    Assert.Greater(models, 0, what);
                else
                    Assert.AreEqual(0, models, "no model left in the scene " + what);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
