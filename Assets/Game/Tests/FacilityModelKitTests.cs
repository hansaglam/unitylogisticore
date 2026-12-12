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
    /// The model kit as the scene setup writes it (<see cref="FacilityModelKitSetup"/>): every slot gets a generated
    /// default prefab made from the primitives, the kit points each slot at it, and the scene is built from the kit. A
    /// model dropped into the slot folder replaces the default in the kit and in the scene, the trucks, forklift, workers
    /// and ramps keep working, and taking it away restores the defaults. The "with" case uses throwaway prefab models in a
    /// scratch folder, removed afterwards, and rebuilds the scene without them.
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
        static GameObject WriteProbeModel(string slot)
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            probe.transform.localScale = new Vector3(2f, 1f, 4f);
            var saved = PrefabUtility.SaveAsPrefabAsset(probe, ScratchFolder + "/" + slot + ".prefab");
            Object.DestroyImmediate(probe);
            return saved;
        }

        static void MakeScratch()
        {
            if (!AssetDatabase.IsValidFolder(ScratchFolder))
                AssetDatabase.CreateFolder("Assets/Game/Facility", "ModelKitTestScratch");
        }

        static void RemoveScratch()
        {
            FacilityModelKitSetup.Folder = null;
            if (AssetDatabase.IsValidFolder(ScratchFolder))
                AssetDatabase.DeleteAsset(ScratchFolder);
        }

        [TearDown]
        public void TearDown()
        {
            RemoveScratch();
        }

        [Test]
        public void WithoutDroppedModels_NoSlotHasAnOverride()
        {
            Assert.AreEqual(FacilityModelKitSetup.DefaultFolder, FacilityModelKitSetup.Folder);
            FacilityModelKitSetup.Folder = ScratchFolder + "/Missing";
            foreach (var slot in FacilityModelKit.Slots)
            {
                Assert.IsFalse(FacilityModelKitSetup.HasOverride(slot), slot);
                Assert.IsNull(FacilityModelKitSetup.LoadOverride(slot), slot);
            }
        }

        [Test]
        public void DefaultFit_AuthoredBoxesMatchTheSlotBoxes_SoDefaultsPlaceAtScaleOne()
        {
            foreach (var slot in FacilityModelKit.Slots)
            {
                FacilityModelKitSetup.DefaultFit(slot, out var fit, out var center, out var size);
                Vector3 boxCenter;
                Vector3 boxSize;
                if (!FacilityModelKit.TryGetBox(slot, out boxCenter, out boxSize))
                {
                    var footprint = FacilityModelKitSetup.DefaultFootprint(slot);
                    FacilityModelKit.BuildingBox(slot, footprint.x, footprint.y, out boxCenter, out boxSize);
                }

                Assert.Less(Vector3.Distance(boxCenter, center), 1e-5f, slot);
                Assert.Less(Vector3.Distance(boxSize, size), 1e-5f, slot);
                if (fit == FacilityModelFit.Stretch)
                    Assert.Less(Vector3.Distance(Vector3.one, FacilityModelSlot.StretchScale(size, boxSize)), 1e-5f, slot);
            }

            Assert.AreEqual(new Vector2(24f, 16f), FacilityModelKitSetup.DefaultFootprint(FacilityModelKit.WarehouseBase));
            Assert.AreEqual(new Vector2(8f, 12f), FacilityModelKitSetup.DefaultFootprint(FacilityModelKit.Wing));
            Assert.AreEqual(new Vector2(8f, 12f), FacilityModelKitSetup.DefaultFootprint(FacilityModelKit.ColdRoom));
        }

        [Test]
        public void SceneSetup_WritesADefaultPrefabForEverySlot_AndTheKitPointsAtThem()
        {
            RequireEditorReady();
            FacilitySceneSetup.EnsureAll(openScene: false);
            var kit = AssetDatabase.LoadAssetAtPath<FacilityModelKit>(FacilityModelKitSetup.KitPath);
            Assert.IsNotNull(kit, "the kit asset");
            foreach (var slot in FacilityModelKit.Slots)
            {
                // The default is always written; the kit points at it unless a model was dropped in (or built by
                // FacilityModelBuilder) for the slot.
                var generated = AssetDatabase.LoadAssetAtPath<GameObject>(FacilityModelKitSetup.DefaultPath(slot));
                Assert.IsNotNull(generated, slot);
                Assert.IsTrue(FacilityModelKitSetup.IsGenerated(generated), slot + " is a generated default");
                Assert.Greater(generated.GetComponentsInChildren<Renderer>(true).Length, 0, slot + " has primitives");
                Assert.AreEqual(0, generated.GetComponentsInChildren<Collider>(true).Length, slot + " has no colliders");

                var prefab = kit.Get(slot);
                Assert.IsNotNull(prefab, slot);
                var dropped = FacilityModelKitSetup.LoadOverride(slot);
                Assert.AreSame(dropped != null ? dropped : generated, prefab, slot);
            }
        }

        [Test]
        public void HandReplacedDefault_IsKept_UntilItIsRemoved()
        {
            RequireEditorReady();
            // A model dropped in (or built by FacilityModelBuilder, which writes Models/Pallet.prefab since cbc91a0)
            // rightly wins the slot over the default, so this checks the default rule with no dropped model, as the
            // scene test below does.
            FacilityModelKitSetup.Folder = ScratchFolder + "/Missing";
            FacilitySceneSetup.EnsureAll(openScene: false);
            var path = FacilityModelKitSetup.DefaultPath(FacilityModelKit.Pallet);
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var replaced = PrefabUtility.SaveAsPrefabAsset(probe, path);
                FacilitySceneSetup.EnsureAll(openScene: false);
                var kit = AssetDatabase.LoadAssetAtPath<FacilityModelKit>(FacilityModelKitSetup.KitPath);
                Assert.AreSame(replaced, kit.Get(FacilityModelKit.Pallet), "a file replaced by hand stays in the slot");
                Assert.IsFalse(FacilityModelKitSetup.IsGenerated(AssetDatabase.LoadAssetAtPath<GameObject>(path)), "and is not overwritten");
            }
            finally
            {
                Object.DestroyImmediate(probe);
                AssetDatabase.DeleteAsset(path);
                FacilitySceneSetup.EnsureAll(openScene: false);
            }

            Assert.IsTrue(FacilityModelKitSetup.IsGenerated(AssetDatabase.LoadAssetAtPath<GameObject>(path)), "regenerated once removed");
            // Point the kit back at the real models folder (built models included).
            FacilityModelKitSetup.Folder = null;
            FacilitySceneSetup.EnsureAll(openScene: false);
        }

        [Test]
        public void SceneSetup_WithEveryModelDropped_StillWiresTheYard_AndWithoutRestoresTheDefaults()
        {
            RequireEditorReady();
            MakeScratch();
            foreach (var slot in FacilityModelKit.Slots)
                WriteProbeModel(slot);
            FacilityModelKitSetup.Folder = ScratchFolder;
            try
            {
                FacilitySceneSetup.EnsureAll(openScene: false);
                var kit = AssetDatabase.LoadAssetAtPath<FacilityModelKit>(FacilityModelKitSetup.KitPath);
                foreach (var slot in FacilityModelKit.Slots)
                    Assert.AreEqual(ScratchFolder + "/" + slot + ".prefab", AssetDatabase.GetAssetPath(kit.Get(slot)), slot + ": the dropped model fills the slot");
                AssertScene(withModels: true);
            }
            finally
            {
                RemoveScratch();
            }

            // Without any dropped model (not even the low-poly ones FacilityModelBuilder writes into the models folder).
            FacilityModelKitSetup.Folder = ScratchFolder + "/Missing";
            try
            {
                FacilitySceneSetup.EnsureAll(openScene: false);
                AssertScene(withModels: false);
            }
            finally
            {
                FacilityModelKitSetup.Folder = null;
                FacilitySceneSetup.EnsureAll(openScene: false);
            }
        }

        static Transform Model(Transform anchor, string slot)
        {
            return anchor != null ? anchor.Find(FacilityModelKit.ModelPrefix + slot) : null;
        }

        /// <summary>The probe models have no children; the defaults are built of named primitives.</summary>
        static void AssertModel(Transform anchor, string slot, string primitive, bool withModels, string what)
        {
            var model = Model(anchor, slot);
            Assert.IsNotNull(model, what + ": " + slot + " model placed");
            Assert.AreEqual(!withModels, model.Find(primitive) != null, what + ": " + slot + " default primitives");
            var record = anchor.GetComponent<FacilityModelSlot>();
            Assert.IsNotNull(record, what + ": " + slot + " anchor records its slot");
            Assert.AreEqual(slot, record.Slot);
            Assert.AreSame(model, record.Model);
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
                FacilityBuildMode buildMode = null;
                Transform warehouse = null;
                Transform ramps = null;
                Transform fence = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    truck = truck != null ? truck : root.GetComponentInChildren<FacilityTruckView>(true);
                    forklift = forklift != null ? forklift : root.GetComponentInChildren<FacilityForkliftView>(true);
                    workers = workers != null ? workers : root.GetComponentInChildren<FacilityWorkers>(true);
                    loop = loop != null ? loop : root.GetComponentInChildren<FacilityTruckLoopDriver>(true);
                    buildMode = buildMode != null ? buildMode : root.GetComponentInChildren<FacilityBuildMode>(true);
                    if (root.name == "Warehouse")
                        warehouse = root.transform;
                    if (root.name == FacilitySceneSetup.StarterRampsName)
                        ramps = root.transform;
                    if (root.name == FacilitySceneSetup.FenceName)
                        fence = root.transform;
                }

                var what = withModels ? "with models" : "without models";
                Assert.IsNotNull(truck, what);
                Assert.AreEqual(2, truck.LiverySlotCount, what + ": the livery slots stay");
                AssertModel(truck.Cab, FacilityModelKit.TruckCab, "Body", withModels, what);
                AssertModel(truck.Trailer, FacilityModelKit.Trailer, "Body", withModels, what);
                Assert.AreEqual(withModels ? 0 : 8, truck.WheelCount, what + ": wheels found by name for the spin");

                Assert.IsNotNull(forklift, what);
                Assert.IsNotNull(forklift.Forks, what + ": the forks stay animated parts");
                Assert.IsNotNull(forklift.Pallet, what);
                AssertModel(forklift.transform.Find("Body"), FacilityModelKit.Forklift, "Counterweight", withModels, what);
                AssertModel(forklift.Pallet.transform, FacilityModelKit.Pallet, "Load", withModels, what);

                Assert.IsNotNull(workers, what);
                Assert.AreEqual(FacilityYardDecor.WorkerCount, workers.WorkerCount, what);
                AssertModel(workers.transform.GetChild(0).Find("Body"), FacilityModelKit.Worker, "Vest", withModels, what);

                Assert.IsNotNull(warehouse, what);
                AssertModel(warehouse, FacilityModelKit.WarehouseBase, "Walls", withModels, what);
                Assert.IsTrue(GameObjectUtility.AreStaticEditorFlagsSet(Model(warehouse, FacilityModelKit.WarehouseBase).gameObject, StaticEditorFlags.BatchingStatic), what + ": the building is batched");

                Assert.IsNotNull(ramps, what);
                foreach (Transform ramp in ramps)
                {
                    var door = ramp.Find("Door");
                    AssertModel(door, FacilityModelKit.RampDoor, "Leaf", withModels, what);
                    Assert.AreSame(door, ramp.GetComponent<FacilityDockDoor>().Door, what + ": the door animator drives the slot anchor");
                    Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(Model(door, FacilityModelKit.RampDoor).gameObject, StaticEditorFlags.BatchingStatic), what + ": the door moves");
                    var conveyor = ramp.Find(FacilityStructureModels.ConveyorName);
                    AssertModel(conveyor, FacilityModelKit.Conveyor, "Belt", withModels, what);
                    Assert.IsNotNull(conveyor.GetComponent<FacilityConveyor>(), what + ": the conveyor animator");
                    Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(Model(conveyor, FacilityModelKit.Conveyor).gameObject, StaticEditorFlags.BatchingStatic), what + ": the belt moves");
                }

                // The booth (13 December) stands in the fence, not merged with the decor: its slot anchor stays.
                Assert.IsNotNull(fence, what);
                AssertModel(fence.Find("Booth"), FacilityModelKit.Booth, "Walls", withModels, what);
                Assert.IsTrue(GameObjectUtility.AreStaticEditorFlagsSet(Model(fence.Find("Booth"), FacilityModelKit.Booth).gameObject, StaticEditorFlags.BatchingStatic), what + ": the booth is batched");

                Assert.IsNotNull(buildMode, what);
                Assert.AreEqual(FacilityModelKitSetup.KitPath, AssetDatabase.GetAssetPath(buildMode.ModelKit), what + ": built structures use the kit");

                Assert.IsNotNull(loop, what);
                Assert.AreSame(truck, loop.Truck, what);
                Assert.AreSame(forklift, loop.Forklift, what);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
