using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The model slots without the asset database (<see cref="FacilityModelKit"/>, <see cref="FacilityModelSlot"/>): a
    /// slot resolves to its prefab or to nothing (primitives), a custom model is fitted into the slot's fixed box (uniform,
    /// stretched or as authored), the ramp's door and conveyor come from their slots, a kit swap replaces a placed model,
    /// and the boxes stay inside the footprints the traffic tests check, so any model keeps the traffic valid.
    /// </summary>
    public class FacilityModelSlotTests
    {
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

        T Track<T>(T item) where T : Object
        {
            _made.Add(item);
            return item;
        }

        FacilityModelKit Kit()
        {
            return Track(ScriptableObject.CreateInstance<FacilityModelKit>());
        }

        /// <summary>A stand-in "prefab": a box of <paramref name="size"/> with a collider, inactive so it stays out of the way.</summary>
        GameObject Probe(string name, Vector3 size)
        {
            // Spawn resets the prefab root's scale (as authored models keep their size), so the size sits on a child.
            var root = new GameObject(name);
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            probe.transform.SetParent(root.transform, false);
            probe.transform.localScale = size;
            Track(root);
            return root;
        }

        GameObject Anchor(string name)
        {
            return Track(new GameObject(name));
        }

        static Bounds RendererBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        // ----- Resolution -----

        [Test]
        public void Slots_AreTheDocumentedSixteen_EachWithABox()
        {
            CollectionAssert.AreEqual(
                new[]
                {
                    "TruckCab", "Trailer", "Forklift", "Worker", "Pallet", "WarehouseBase", "Wing", "RampDoor", "ColdRoom", "Conveyor",
                    "CurtainTrailer", "Van", "TreeRound", "TreeConifer", "TreePoplar", "Booth"
                },
                FacilityModelKit.Slots);
            CollectionAssert.AllItemsAreUnique(FacilityModelKit.Slots);
            foreach (var slot in FacilityModelKit.Slots)
            {
                Assert.IsTrue(FacilityModelKit.IsSlot(slot), slot);
                Vector3 size;
                if (!FacilityModelKit.TryGetBox(slot, out _, out size))
                    FacilityModelKit.BuildingBox(slot, 8f, 12f, out _, out size);
                Assert.Greater(size.x, 0f, slot);
                Assert.Greater(size.y, 0f, slot);
                Assert.Greater(size.z, 0f, slot);
            }

            Assert.IsFalse(FacilityModelKit.IsSlot("Truck"));
        }

        [Test]
        public void Resolve_WithoutKitOrWithAnEmptySlot_IsNull_SoPrimitivesAreBuilt()
        {
            var kit = Kit();
            var anchor = Anchor("Anchor");
            foreach (var slot in FacilityModelKit.Slots)
            {
                Assert.IsNull(FacilityModelKit.Resolve(null, slot), slot);
                Assert.IsNull(FacilityModelKit.Resolve(kit, slot), slot);
                Assert.IsNull(FacilityModelSlot.Place(kit, slot, anchor.transform, Vector3.zero, Vector3.one), slot);
                Assert.IsNull(FacilityModelSlot.Place(null, slot, anchor.transform, Vector3.zero, Vector3.one), slot);
            }

            Assert.AreEqual(0, anchor.transform.childCount, "nothing placed");
            Assert.IsNull(anchor.GetComponent<FacilityModelSlot>());
        }

        [Test]
        public void Resolve_WithACustomPrefab_GivesThatPrefab_OnlyForItsSlot()
        {
            var kit = Kit();
            var cab = Probe("MyCab", Vector3.one);
            kit.Set(FacilityModelKit.TruckCab, cab);
            Assert.AreSame(cab, FacilityModelKit.Resolve(kit, FacilityModelKit.TruckCab));
            Assert.IsNull(kit.Get(FacilityModelKit.Trailer), "other slots stay empty");
            Assert.Throws<System.ArgumentException>(() => kit.Set("Truck", cab));
        }

        // ----- Fitting -----

        [Test]
        public void Place_Uniform_FitsTheModelIntoTheBox_OnItsFloor_WithoutColliders()
        {
            var probe = Probe("Probe", new Vector3(2f, 1f, 4f));
            var kit = Kit();
            kit.Set(FacilityModelKit.TruckCab, probe);
            var anchor = Anchor("Cab");
            anchor.transform.position = new Vector3(5f, 0f, -3f);
            var center = FacilityModelKit.CabCenter;
            var size = FacilityModelKit.CabSize;

            var model = FacilityModelSlot.Place(kit, FacilityModelKit.TruckCab, anchor.transform, center, size);
            Assert.IsNotNull(model);
            Assert.AreEqual(FacilityModelKit.ModelPrefix + FacilityModelKit.TruckCab, model.name);
            Assert.AreSame(anchor.transform, model.parent);
            Assert.AreEqual(0, model.GetComponentsInChildren<Collider>(true).Length, "colliders removed");

            var bounds = RendererBounds(model);
            var boxMin = anchor.transform.TransformPoint(center - size * 0.5f);
            var boxMax = anchor.transform.TransformPoint(center + size * 0.5f);
            Assert.GreaterOrEqual(bounds.min.x, boxMin.x - 1e-3f);
            Assert.LessOrEqual(bounds.max.x, boxMax.x + 1e-3f);
            Assert.GreaterOrEqual(bounds.min.z, boxMin.z - 1e-3f);
            Assert.LessOrEqual(bounds.max.z, boxMax.z + 1e-3f);
            Assert.AreEqual(boxMin.y, bounds.min.y, 1e-3f, "stands on the box floor");
            Assert.AreEqual(anchor.transform.TransformPoint(center).x, bounds.center.x, 1e-3f, "centred");
            Assert.AreEqual(size.z, bounds.size.z, 1e-3f, "scaled to the tightest side (4 m long probe into 3.6 m)");
            Assert.AreEqual(bounds.size.x * 2f, bounds.size.z, 1e-3f, "proportions kept");

            var record = anchor.GetComponent<FacilityModelSlot>();
            Assert.IsNotNull(record, "the anchor records its slot");
            Assert.AreEqual(FacilityModelKit.TruckCab, record.Slot);
            Assert.AreSame(probe, record.BuiltFrom);
            Assert.AreSame(model, record.Model);
            Assert.AreEqual(size, record.Size);
        }

        [Test]
        public void Place_Stretch_MakesABuildingFillItsFootprint()
        {
            var kit = Kit();
            kit.Set(FacilityModelKit.Wing, Probe("Wing", new Vector3(3f, 2f, 5f)));
            var anchor = Anchor("Wing");
            FacilityModelKit.BuildingBox(FacilityModelKit.Wing, 8f, 12f, out var center, out var size);

            var model = FacilityModelSlot.Place(kit, FacilityModelKit.Wing, anchor.transform, center, size);
            var bounds = RendererBounds(model);
            Assert.AreEqual(FacilityModelFit.Stretch, FacilityModelKit.DefaultFit(FacilityModelKit.Wing));
            Assert.Less(Vector3.Distance(size, bounds.size), 1e-3f, "fills the box on every axis");
            Assert.Less(Vector3.Distance(center, bounds.center), 1e-3f);
            Assert.AreEqual(0f, bounds.min.y, 1e-3f, "on the ground");
        }

        [Test]
        public void Place_HonoursTheMarker_AsAuthoredAndStretchFromTheAuthoredBox()
        {
            var authored = Probe("Authored", new Vector3(3f, 3f, 3f));
            authored.AddComponent<FacilityModelPrefab>().Configure(FacilityModelFit.AsAuthored, Vector3.zero, Vector3.zero, isGenerated: true);
            var kit = Kit();
            kit.Set(FacilityModelKit.Trailer, authored);
            var anchor = Anchor("Trailer");
            var model = FacilityModelSlot.Place(kit, FacilityModelKit.Trailer, anchor.transform, FacilityModelKit.TrailerCenter, FacilityModelKit.TrailerSize);
            Assert.AreEqual(Vector3.one, model.localScale, "as authored: no scale");
            Assert.AreEqual(Vector3.zero, model.localPosition);

            var stretched = Probe("Stretched", Vector3.one);
            stretched.AddComponent<FacilityModelPrefab>().Configure(FacilityModelFit.Stretch, new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 4f), isGenerated: false);
            kit.Set(FacilityModelKit.Conveyor, stretched);
            var belt = Anchor("Conveyor");
            var placed = FacilityModelSlot.Place(kit, FacilityModelKit.Conveyor, belt.transform, FacilityModelKit.ConveyorCenter, FacilityModelKit.ConveyorSize);
            var expected = FacilityModelSlot.StretchScale(new Vector3(2f, 1f, 4f), FacilityModelKit.ConveyorSize);
            Assert.Less(Vector3.Distance(expected, placed.localScale), 1e-5f, "box / authored box, per axis");
        }

        [Test]
        public void UniformAndStretchScale_KeepTheModelInsideTheBox()
        {
            Assert.AreEqual(0.5f, FacilityModelSlot.UniformScale(new Vector3(2f, 2f, 2f), Vector3.one), 1e-5f);
            Assert.AreEqual(3f, FacilityModelSlot.UniformScale(new Vector3(1f, 1f, 4f), new Vector3(3f, 3f, 12f)), 1e-5f);
            Assert.AreEqual(2f, FacilityModelSlot.UniformScale(new Vector3(1f, 0f, 1f), new Vector3(2f, 5f, 2f)), 1e-5f, "a flat model ignores its zero side");
            Assert.AreEqual(1f, FacilityModelSlot.UniformScale(Vector3.zero, Vector3.one), "an empty model keeps its scale");
            Assert.AreEqual(new Vector3(2f, 1f, 0.5f), FacilityModelSlot.StretchScale(new Vector3(1f, 2f, 4f), new Vector3(2f, 2f, 2f)));
            Assert.AreEqual(new Vector3(1f, 1f, 1f), FacilityModelSlot.StretchScale(Vector3.zero, new Vector3(2f, 2f, 2f)), "flat axes keep 1");
        }

        // ----- The ramp's slots -----

        [Test]
        public void Ramp_WithoutKit_BuildsThePrimitiveDoorAndConveyor()
        {
            var ramp = Anchor("Ramp");
            FacilityStructureModels.BuildRamp(ramp.transform, FacilityPlotLayout.DefaultCellSize, 2, 2, new FacilityBuildMaterials());
            Assert.IsNotNull(ramp.transform.Find("Door").GetComponent<Renderer>(), "the primitive leaf");
            Assert.IsNotNull(ramp.transform.Find("Slat1"));
            var conveyor = ramp.transform.Find(FacilityStructureModels.ConveyorName);
            Assert.IsNotNull(conveyor);
            var belt = conveyor.GetComponent<FacilityConveyor>();
            Assert.IsNotNull(belt, "the conveyor animator");
            Assert.IsNotNull(conveyor.Find("Belt"));
            Assert.IsNotNull(conveyor.Find("Roller0"));
            Assert.IsNotNull(conveyor.Find("Roller1"));
            Assert.IsNull(conveyor.GetComponent<FacilityModelSlot>(), "no slot model");
        }

        [Test]
        public void Ramp_WithKit_TakesTheDoorAndConveyorFromTheirSlots_AndTheDoorStillRollsUnderItsTopEdge()
        {
            var kit = Kit();
            var leaf = Probe("Leaf", Vector3.one);
            leaf.AddComponent<FacilityModelPrefab>().Configure(FacilityModelFit.Stretch, Vector3.zero, Vector3.one, isGenerated: false);
            kit.Set(FacilityModelKit.RampDoor, leaf);
            kit.Set(FacilityModelKit.Conveyor, Probe("Belt", new Vector3(1f, 1f, 3f)));

            var ramp = Anchor("Ramp");
            var layout = FacilityPlotLayout.Default;
            var rect = FacilityV3Layout.Ramp(1);
            ramp.transform.position = layout.RectCenter(rect);
            FacilityStructureModels.BuildRamp(ramp.transform, layout.CellSize, rect.W, rect.H, new FacilityBuildMaterials(), kit);

            var door = ramp.transform.Find("Door");
            Assert.IsNotNull(door);
            Assert.IsNull(door.GetComponent<Renderer>(), "the anchor has no renderer of its own");
            Assert.IsNotNull(door.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.RampDoor));
            Assert.IsNull(ramp.transform.Find("Slat1"), "no loose slats with a door model");
            var dockDoor = ramp.GetComponent<FacilityDockDoor>();
            Assert.AreSame(door, dockDoor.Door);
            Assert.AreEqual(0, FacilityDockDoor.RampAt(new FacilityYardRoutes(layout), door.position), "found as ramp 1 by its place");

            var shut = RendererBounds(door);
            var opening = FacilityStructureModels.DoorHeight - FacilityStructureModels.DockHeight;
            Assert.AreEqual(opening, shut.size.y, 1e-3f, "fills the opening");
            Assert.AreEqual(FacilityStructureModels.DoorWidth(rect.W * layout.CellSize), shut.size.x, 1e-3f);
            dockDoor.Apply(1f);
            var open = RendererBounds(door);
            Assert.AreEqual(shut.max.y, open.max.y, 1e-3f, "the top edge (the gauge anchor) stays");
            Assert.AreEqual(FacilityDockDoor.RolledHeight, open.size.y, 1e-3f, "rolled up under the drum");

            var conveyor = ramp.transform.Find(FacilityStructureModels.ConveyorName);
            Assert.IsNotNull(conveyor.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.Conveyor));
            Assert.IsNull(conveyor.Find("Belt"), "no primitives beside the model");
            Assert.IsNotNull(conveyor.GetComponent<FacilityConveyor>());
        }

        [Test]
        public void BuildingSlots_WithKit_ReplaceThePrimitives_AndKeepTheirFootprint()
        {
            var kit = Kit();
            kit.Set(FacilityModelKit.Wing, Probe("Wing", Vector3.one));
            kit.Set(FacilityModelKit.ColdRoom, Probe("Cold", Vector3.one));
            kit.Set(FacilityModelKit.WarehouseBase, Probe("Warehouse", Vector3.one));

            var wing = Anchor("Wing");
            FacilityStructureModels.BuildWing(wing.transform, 2f, 4, 6, new FacilityBuildMaterials(), kit);
            Assert.IsNull(wing.transform.Find("Walls"));
            FacilityModelKit.BuildingBox(FacilityModelKit.Wing, 8f, 12f, out _, out var wingBox);
            Assert.Less(Vector3.Distance(wingBox, RendererBounds(wing.transform).size), 1e-3f);

            var cold = Anchor("Cold");
            FacilityStructureModels.BuildCompleted(ClientFacilityVocabulary.ColdRoom, cold.transform, 2f, 4, 6, new FacilityBuildMaterials(), kit);
            Assert.IsNull(cold.transform.Find("RefrigerationUnit"));
            Assert.AreEqual(FacilityModelKit.ColdRoomTop, RendererBounds(cold.transform).size.y, 1e-3f);

            var warehouse = Anchor("Warehouse");
            FacilityStructureModels.BuildWarehouse(warehouse.transform, 24f, 16f, new FacilityBuildMaterials(), kit);
            var bounds = RendererBounds(warehouse.transform);
            Assert.AreEqual(24.6f, bounds.size.x, 1e-3f, "the 24 × 16 m building with its roof overhang");
            Assert.AreEqual(16.6f, bounds.size.z, 1e-3f);

            var plain = Anchor("Plain");
            FacilityStructureModels.BuildWarehouse(plain.transform, 24f, 16f, new FacilityBuildMaterials());
            Assert.AreEqual(24f, plain.transform.Find("Walls").localScale.x, 1e-4f, "primitives without a kit");
            Assert.Less(Vector3.Distance(bounds.size, RendererBounds(plain.transform).size), 1e-3f, "model and primitives share the box");
        }

        // ----- Swapping a model -----

        sealed class Listener : MonoBehaviour, IFacilityModelSlotListener
        {
            public int Calls;

            public void OnModelSlotRebuilt(FacilityModelSlot slot)
            {
                Calls++;
            }
        }

        [Test]
        public void Refresh_ReplacesTheModel_WhenTheKitNowHoldsAnotherPrefab()
        {
            var kit = Kit();
            var first = Probe("First", Vector3.one);
            // Workers keep their proportions (FacilityModelKit.DefaultFit): a probe shaped like the box fills it.
            var second = Probe("Second", FacilityModelKit.WorkerSize * 2f);
            kit.Set(FacilityModelKit.Worker, first);
            var root = Anchor("Worker");
            var listener = root.AddComponent<Listener>();
            var body = Anchor("Body");
            body.transform.SetParent(root.transform, false);
            FacilityModelSlot.Place(kit, FacilityModelKit.Worker, body.transform, FacilityModelKit.WorkerCenter, FacilityModelKit.WorkerSize);
            var record = body.GetComponent<FacilityModelSlot>();

            Assert.IsFalse(record.Refresh(), "same prefab: nothing to do");
            kit.Set(FacilityModelKit.Worker, second);
            Assert.IsTrue(record.Refresh(), "a new prefab in the slot");
            Assert.AreSame(second, record.BuiltFrom);
            Assert.AreEqual(1, body.transform.childCount, "the old model is gone");
            Assert.AreEqual(1, listener.Calls, "the parents hear about it (truck wheels, conveyor parts)");
            Assert.AreEqual(FacilityModelKit.WorkerSize.y, RendererBounds(record.Model).size.y, 1e-3f, "fitted into the same box");

            kit.Set(FacilityModelKit.Worker, null);
            Assert.IsFalse(record.Refresh(), "an emptied slot keeps the model it has");
        }

        // ----- Footprints: the boxes stay inside what the traffic rules use -----

        [Test]
        public void Footprints_AreUnchanged_AndEveryVehicleBoxStaysInsideIt()
        {
            Assert.AreEqual(6f, FacilityYardRoutes.RearOverhang, "truck footprint behind the root");
            Assert.AreEqual(8.8f, FacilityYardRoutes.FrontOverhang, "truck footprint ahead of the root");
            Assert.AreEqual(1.3f, FacilityYardRoutes.HalfWidth, "truck half width");

            // The truck's front is local −Z: the footprint spans z ∈ [−FrontOverhang, RearOverhang].
            var cabMin = FacilityModelKit.CabOffset + FacilityModelKit.CabCenter - FacilityModelKit.CabSize * 0.5f;
            var cabMax = FacilityModelKit.CabOffset + FacilityModelKit.CabCenter + FacilityModelKit.CabSize * 0.5f;
            Assert.GreaterOrEqual(cabMin.z, -FacilityYardRoutes.FrontOverhang - 1e-4f, "the cab's front");
            Assert.LessOrEqual(cabMax.x, FacilityYardRoutes.HalfWidth);
            var trailerMin = FacilityModelKit.TrailerCenter - FacilityModelKit.TrailerSize * 0.5f;
            var trailerMax = FacilityModelKit.TrailerCenter + FacilityModelKit.TrailerSize * 0.5f;
            Assert.LessOrEqual(trailerMax.z, FacilityYardRoutes.RearOverhang + 1e-4f, "the trailer's rear");
            Assert.GreaterOrEqual(trailerMin.z, -FacilityYardRoutes.FrontOverhang);
            Assert.LessOrEqual(trailerMax.x, FacilityYardRoutes.HalfWidth);

            // The forklift corridor the traffic tests check: ±0.65 m wide, 1.35 m behind the root.
            var forkliftMin = FacilityModelKit.ForkliftCenter - FacilityModelKit.ForkliftSize * 0.5f;
            var forkliftMax = FacilityModelKit.ForkliftCenter + FacilityModelKit.ForkliftSize * 0.5f;
            Assert.LessOrEqual(forkliftMax.x, 0.65f);
            Assert.GreaterOrEqual(forkliftMin.x, -0.65f);
            Assert.LessOrEqual(forkliftMax.z, 1.35f);
        }

        [Test]
        public void Conveyor_StaysOnTheDock_ClearOfTheForkliftPathAndTheDoor()
        {
            var lx = 2 * FacilityPlotLayout.DefaultCellSize;
            var lz = 2 * FacilityPlotLayout.DefaultCellSize;
            var position = FacilityStructureModels.ConveyorPosition(lx, lz);
            var size = FacilityModelKit.ConveyorSize;
            var east = position.x + size.x * 0.5f;
            var west = position.x - size.x * 0.5f;
            Assert.Less(east, -0.65f, "west of the forklift's ±0.65 m corridor through the door's middle");
            Assert.GreaterOrEqual(west, -lx * 0.5f, "on the dock");
            Assert.LessOrEqual(position.z + size.z * 0.5f, lz * 0.5f - FacilityStructureModels.DoorInset, "in front of the dock face");
            Assert.GreaterOrEqual(position.z - size.z * 0.5f, -lz * 0.5f + 0.7f, "clear of the leveler at the bay edge");
            Assert.AreEqual(FacilityStructureModels.DockHeight, position.y, 1e-5f, "on the dock floor");
        }

        [Test]
        public void Ghost_KeepsItsFootprintBoxes_WhateverTheModels()
        {
            // The ghost is drawn from the footprint, not from a model: same boxes as before the slots.
            var root = Anchor("Ghost").transform;
            var renderers = FacilityStructureModels.BuildGhost(ClientFacilityVocabulary.ColdRoom, root, 2f, 4, 6, false, Vector3.zero, 0, 0, null);
            Assert.AreEqual(1, renderers.Length);
            Assert.AreEqual(new Vector3(7.8f, FacilityStructureModels.ColdRoomHeight, 11.8f), renderers[0].transform.localScale);
        }
    }
}
