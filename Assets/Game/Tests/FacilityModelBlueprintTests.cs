using System;
using System.Linq;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Our own low-poly models (12 December, <see cref="FacilityModelBlueprints"/> built by <see cref="FacilityModelBuilder"/>
    /// with ProBuilder): each fills its slot box at the unchanged footprints, stands on the ground, has the moving parts
    /// the views look for by name, uses only the shared palette materials, keeps the dock face clear in front of the ramp
    /// doors and stays inside the triangle and renderer budget. The last test builds the prefabs into a scratch folder.
    /// </summary>
    public class FacilityModelBlueprintTests
    {
        const float Tolerance = 1e-3f;

        /// <summary>Where the cab's chassis rails end, cab-local: under the trailer's nose (the primitive default's too).</summary>
        const float CabChassisEnd = 3.8f;

        /// <summary>Where the forklift's forks hang, body-local z (FacilitySceneSetup): the mast stays behind them.</summary>
        const float ForkliftForksAt = -0.62f;

        static FacilityModelBlueprint For(string slot)
        {
            var blueprint = FacilityModelBlueprints.For(slot);
            Assert.IsNotNull(blueprint, slot);
            return blueprint;
        }

        /// <summary>Triangles of a part as ProBuilder builds it (a quad is two triangles, a cylinder has caps).</summary>
        static int Triangles(FacilityModelPart part)
        {
            switch (part.Shape)
            {
                case FacilityModelShape.Gable:
                    return 8;
                case FacilityModelShape.Cylinder:
                    return Math.Max(6, part.Sides) * 4;
                case FacilityModelShape.Plate:
                    return 2;
                case FacilityModelShape.Column:
                    return Math.Max(FacilityModelPart.MinUprightSides, part.Sides) * 4;
                case FacilityModelShape.Cone:
                    return Math.Max(FacilityModelPart.MinUprightSides, part.Sides) * 2;
                default:
                    return 12;
            }
        }

        static int Triangles(FacilityModelBlueprint blueprint)
        {
            return blueprint.Groups.Sum(g => g.Parts.Sum(Triangles));
        }

        [Test]
        public void TheSlotBoxesAndFootprints_AreUnchanged()
        {
            Assert.AreEqual(new Vector3(0f, 1.85f, 0.6f), FacilityModelKit.CabCenter);
            Assert.AreEqual(new Vector3(2.5f, 3.7f, 3.6f), FacilityModelKit.CabSize);
            Assert.AreEqual(new Vector3(0f, 0f, -7.6f), FacilityModelKit.CabOffset);
            Assert.AreEqual(new Vector3(0f, 2f, 0f), FacilityModelKit.TrailerCenter);
            Assert.AreEqual(new Vector3(2.5f, 4f, 12f), FacilityModelKit.TrailerSize);
            Assert.AreEqual(new Vector3(0f, 1.1f, 0.5f), FacilityModelKit.ForkliftCenter);
            Assert.AreEqual(new Vector3(1.2f, 2.2f, 1.6f), FacilityModelKit.ForkliftSize);
            Assert.AreEqual(Vector3.one, FacilityModelKit.RampDoorSize);
            Assert.AreEqual(new Vector2(24f, 16f), FacilityModelKitSetup.DefaultFootprint(FacilityModelKit.WarehouseBase));
            Assert.AreEqual(new Vector2(8f, 12f), FacilityModelKitSetup.DefaultFootprint(FacilityModelKit.Wing));
        }

        [Test]
        public void EveryBuiltSlot_HasABlueprint_AndTheRestDoNot()
        {
            CollectionAssert.AreEquivalent(
                new[]
                {
                    FacilityModelKit.WarehouseBase, FacilityModelKit.Wing, FacilityModelKit.RampDoor, FacilityModelKit.TruckCab, FacilityModelKit.Trailer, FacilityModelKit.Forklift,
                    FacilityModelKit.Pallet, FacilityModelKit.CurtainTrailer, FacilityModelKit.Van, FacilityModelKit.TreeRound, FacilityModelKit.TreeConifer, FacilityModelKit.TreePoplar, FacilityModelKit.Booth
                },
                FacilityModelBlueprints.Slots);
            CollectionAssert.AreEquivalent(new[] { FacilityModelKit.Worker, FacilityModelKit.ColdRoom, FacilityModelKit.Conveyor },
                FacilityModelKit.Slots.Except(FacilityModelBlueprints.Slots), "the slots still on their primitive defaults");
            foreach (var slot in FacilityModelKit.Slots)
            {
                var blueprint = FacilityModelBlueprints.For(slot);
                Assert.AreEqual(FacilityModelBlueprints.IsBuilt(slot), blueprint != null, slot);
                if (blueprint == null)
                    continue;
                Assert.AreEqual(slot, blueprint.Slot);
                FacilityModelKit.TryGetBox(slot, out var center, out var size);
                if (slot != FacilityModelKit.WarehouseBase && slot != FacilityModelKit.Wing)
                {
                    Assert.AreEqual(center, blueprint.BoxCenter, slot + ": authored for its slot box");
                    Assert.AreEqual(size, blueprint.BoxSize, slot);
                }

                Assert.Greater(blueprint.PartCount, 0, slot);
            }
        }

        [Test]
        public void Vehicles_AreAuthoredInTheirBoxes_OnTheGround()
        {
            foreach (var slot in new[] { FacilityModelKit.TruckCab, FacilityModelKit.Trailer, FacilityModelKit.Forklift })
            {
                var blueprint = For(slot);
                Assert.AreEqual(FacilityModelFit.AsAuthored, blueprint.Fit, slot);
                var bounds = blueprint.Bounds;
                var box = new Bounds(blueprint.BoxCenter, blueprint.BoxSize);
                Assert.AreEqual(0f, bounds.min.y, Tolerance, slot + " stands on the ground");
                Assert.LessOrEqual(bounds.max.y, box.max.y + Tolerance, slot + " no taller than its box");
                // The forklift's mast stands just ahead of its box, behind the animated forks (as on the primitive default).
                var front = slot == FacilityModelKit.Forklift ? ForkliftForksAt : box.min.z;
                Assert.GreaterOrEqual(bounds.min.z, front - Tolerance, slot + " front inside its box");
                // The cab's chassis runs back under the trailer's nose, as on the primitive default.
                var back = slot == FacilityModelKit.TruckCab ? CabChassisEnd : box.max.z;
                Assert.LessOrEqual(bounds.max.z, back + Tolerance, slot + " back inside its box");
                // Wheels and mirrors stand a little outside, as on the primitive defaults.
                Assert.LessOrEqual(bounds.max.x, box.max.x + 0.1f, slot);
                Assert.GreaterOrEqual(bounds.min.x, box.min.x - 0.1f, slot);
            }

            Assert.AreEqual(-1.2f, For(FacilityModelKit.TruckCab).Bounds.min.z, Tolerance, "the cab's face stays where the truck footprint ends");
            Assert.AreEqual(6f, For(FacilityModelKit.Trailer).Bounds.max.z, Tolerance, "the trailer's rear at the dock");
        }

        [Test]
        public void Vehicles_HaveTheMovingPartsTheViewsLookFor()
        {
            var cab = For(FacilityModelKit.TruckCab);
            Assert.AreEqual(4, cab.Groups.Count(g => g.Name.StartsWith("Wheel", StringComparison.Ordinal)));
            Assert.AreEqual(2, cab.Groups.Count(g => g.Name.StartsWith("WheelFront", StringComparison.Ordinal)), "the front wheels steer");
            Assert.AreEqual(4, For(FacilityModelKit.Trailer).Groups.Count(g => g.Name.StartsWith("Wheel", StringComparison.Ordinal)));

            var forklift = For(FacilityModelKit.Forklift);
            Assert.AreEqual(4, forklift.Groups.Count(g => g.Name.StartsWith("Wheel", StringComparison.Ordinal)));
            Assert.IsNotNull(forklift.Find("Mast"));
            Assert.IsNotNull(forklift.Find("Beacon"));
            Assert.AreEqual(FacilityModelBlueprints.MastPivot, forklift.Find("Mast").Pivot);

            foreach (var slot in new[] { FacilityModelKit.TruckCab, FacilityModelKit.Trailer, FacilityModelKit.Forklift })
            {
                foreach (var wheel in For(slot).Groups.Where(g => g.Name.StartsWith("Wheel", StringComparison.Ordinal)))
                {
                    var tyre = wheel.Parts[0];
                    Assert.AreEqual(FacilityModelShape.Cylinder, tyre.Shape, slot + " " + wheel.Name);
                    Assert.AreEqual(wheel.Pivot, tyre.Center, slot + " " + wheel.Name + ": it spins about its hub");
                    Assert.AreEqual(tyre.Size.y * 0.5f, wheel.Pivot.y, Tolerance, slot + " " + wheel.Name + ": on the ground");
                }
            }
        }

        [Test]
        public void TheCabsExhaustStack_IsWhereTheEffectsPuff()
        {
            // FacilityEffects emits the exhaust at FacilityEffects.ExhaustStack in the cab's space: the top of our stack.
            var stack = For(FacilityModelKit.TruckCab).Find("Body").Parts
                .Where(p => p.Material == FacilityModelBlueprints.Machine)
                .OrderByDescending(p => p.Bounds.max.y)
                .First();
            var top = new Vector3(stack.Center.x, stack.Bounds.max.y, stack.Center.z);
            Assert.AreEqual(0f, Vector3.Distance(FacilityEffects.ExhaustStack, top), 0.1f, "the exhaust leaves the stack's top");
        }

        [Test]
        public void Buildings_FillTheirBoxAtTheDefaultFootprint()
        {
            foreach (var slot in new[] { FacilityModelKit.WarehouseBase, FacilityModelKit.Wing })
            {
                var blueprint = For(slot);
                Assert.AreEqual(FacilityModelFit.Stretch, blueprint.Fit, slot);
                var footprint = FacilityModelKitSetup.DefaultFootprint(slot);
                FacilityModelKit.BuildingBox(slot, footprint.x, footprint.y, out var center, out var size);
                Assert.AreEqual(center, blueprint.BoxCenter, slot);
                Assert.AreEqual(size, blueprint.BoxSize, slot);
                var bounds = blueprint.Bounds;
                var box = new Bounds(center, size);
                Assert.AreEqual(0f, bounds.min.y, Tolerance, slot + " on the ground");
                Assert.AreEqual(box.max.y, bounds.max.y, 0.01f, slot + " the ridge at the box top");
                Assert.LessOrEqual(bounds.max.x, box.max.x + Tolerance, slot);
                Assert.GreaterOrEqual(bounds.min.x, box.min.x - Tolerance, slot);
                Assert.LessOrEqual(bounds.max.z, box.max.z + Tolerance, slot);
                // The dock face's sign and the personnel door's canopy stand out, still inside the box.
                Assert.GreaterOrEqual(bounds.min.z, box.min.z - Tolerance, slot);
            }
        }

        [Test]
        public void Buildings_KeepTheDockFaceClear_InFrontOfTheRampDoors()
        {
            Check(FacilityModelKit.WarehouseBase, FacilityModelBlueprints.BaseDoorCenters());
            Check(FacilityModelKit.Wing, new[] { FacilityModelBlueprints.WingDoorCenter() });

            void Check(string slot, float[] doors)
            {
                var footprint = FacilityModelKitSetup.DefaultFootprint(slot);
                var face = -footprint.y * 0.5f;
                var clear = FacilityModelBlueprints.DoorClearHalfWidth(FacilityV3Layout.Ramp(1).W * FacilityPlotLayout.DefaultCellSize);
                foreach (var part in For(slot).Groups.SelectMany(g => g.Parts))
                {
                    var b = part.Bounds;
                    if (b.min.z >= face - Tolerance || part.Shape == FacilityModelShape.Gable)
                        continue;
                    if (b.max.y <= FacilityStructureModels.DockHeight || b.min.y >= FacilityModelBlueprints.DoorClearHeight)
                        continue;
                    foreach (var door in doors)
                        Assert.IsTrue(b.max.x <= door - clear || b.min.x >= door + clear, slot + ": a " + part.Material + " part at x " + b.center.x + " stands in front of the door at x " + door);
                }
            }
        }

        [Test]
        public void TheDoorLeaf_FillsItsUnitBox_WithRibsOnTheYardSide()
        {
            var blueprint = For(FacilityModelKit.RampDoor);
            Assert.AreEqual(FacilityModelFit.Stretch, blueprint.Fit);
            var bounds = blueprint.Bounds;
            Assert.AreEqual(-0.5f, bounds.min.x, Tolerance);
            Assert.AreEqual(0.5f, bounds.max.x, Tolerance);
            Assert.AreEqual(-0.5f, bounds.min.y, Tolerance);
            Assert.AreEqual(0.5f, bounds.max.y, Tolerance);
            Assert.AreEqual(0.5f, bounds.max.z, Tolerance, "nothing on the building side");
            Assert.Less(bounds.min.z, -0.5f, "ribs on the yard side");
        }

        [Test]
        public void EveryPart_UsesASharedPaletteMaterial()
        {
            foreach (var slot in FacilityModelBlueprints.Slots)
            {
                foreach (var part in For(slot).Groups.SelectMany(g => g.Parts))
                {
                    CollectionAssert.Contains(FacilityModelBlueprints.Materials, part.Material, slot);
                    Assert.Greater(part.Size.x, 0f, slot);
                    Assert.Greater(part.Size.y, 0f, slot);
                    Assert.Greater(part.Size.z, 0f, slot);
                }
            }
        }

        [Test]
        public void TheModels_StayInsideTheTriangleAndRendererBudget()
        {
            // performans-butcesi.md: 20k triangles and 600 renderers for the whole scene. A full yard shows five trucks,
            // five forklifts, the warehouse, three wings and five doors.
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.TruckCab)), 900);
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.Trailer)), 700);
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.Forklift)), 700);
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.WarehouseBase)), 1500);
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.Wing)), 800);
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.RampDoor)), 200);
            var fullYard = 5 * (Triangles(For(FacilityModelKit.TruckCab)) + Triangles(For(FacilityModelKit.Trailer)) + Triangles(For(FacilityModelKit.Forklift)) + Triangles(For(FacilityModelKit.RampDoor)))
                + Triangles(For(FacilityModelKit.WarehouseBase)) + 3 * Triangles(For(FacilityModelKit.Wing));
            Assert.LessOrEqual(fullYard, 14000, "room left for the ground, decor and workers");

            // One renderer per group: fewer than the primitive defaults' blocks.
            Assert.LessOrEqual(For(FacilityModelKit.TruckCab).Groups.Count, 5);
            Assert.LessOrEqual(For(FacilityModelKit.Trailer).Groups.Count, 5);
            Assert.LessOrEqual(For(FacilityModelKit.Forklift).Groups.Count, 7);
            Assert.AreEqual(1, For(FacilityModelKit.WarehouseBase).Groups.Count);
            Assert.AreEqual(1, For(FacilityModelKit.Wing).Groups.Count);
            Assert.AreEqual(1, For(FacilityModelKit.RampDoor).Groups.Count);
        }

        // ----- Second round (13 December): pallet, parked vehicles, trees, booth -----

        static readonly string[] Trees = { FacilityModelKit.TreeRound, FacilityModelKit.TreeConifer, FacilityModelKit.TreePoplar };

        [Test]
        public void SceneryModels_StandOnTheGround_InsideTheirSlotBoxes()
        {
            foreach (var slot in new[] { FacilityModelKit.Pallet, FacilityModelKit.Booth }.Concat(Trees))
            {
                var blueprint = For(slot);
                var bounds = blueprint.Bounds;
                var box = new Bounds(blueprint.BoxCenter, blueprint.BoxSize);
                Assert.AreEqual(0f, bounds.min.y, Tolerance, slot + " on the ground");
                // They fill their box, so a stretch (or uniform) fit places them at scale 1, like the primitive defaults.
                Assert.AreEqual(box.max.y, bounds.max.y, 0.01f, slot + " up to the box top");
                Assert.AreEqual(box.min.x, bounds.min.x, 0.01f, slot);
                Assert.AreEqual(box.max.x, bounds.max.x, 0.01f, slot);
                Assert.AreEqual(box.min.z, bounds.min.z, 0.01f, slot);
                Assert.AreEqual(box.max.z, bounds.max.z, 0.01f, slot);
                Assert.AreEqual(1, blueprint.Groups.Count, slot + ": one renderer");
            }

            Assert.AreEqual(FacilityModelFit.Stretch, For(FacilityModelKit.Pallet).Fit, "stretched from its authored box: the stacks at scale 1, the forks a little smaller");
            var carried = FacilityModelSlot.StretchScale(FacilityModelKit.PalletSize, FacilityModelKit.CarriedPalletSize);
            Assert.That(carried.y / carried.x, Is.InRange(0.9f, 1.1f), "on the forks it keeps its proportions closely");
            foreach (var slot in Trees)
                Assert.AreEqual(FacilityModelFit.Stretch, For(slot).Fit, slot);
            Assert.AreEqual(FacilityModelFit.Stretch, For(FacilityModelKit.Booth).Fit);
        }

        [Test]
        public void ParkedVehicles_AreAuthoredInTheirBoxes_WithWheelsOnTheGround()
        {
            foreach (var slot in new[] { FacilityModelKit.CurtainTrailer, FacilityModelKit.Van })
            {
                var blueprint = For(slot);
                Assert.AreEqual(FacilityModelFit.AsAuthored, blueprint.Fit, slot);
                var bounds = blueprint.Bounds;
                var box = new Bounds(blueprint.BoxCenter, blueprint.BoxSize);
                Assert.AreEqual(0f, bounds.min.y, Tolerance, slot + " on the ground");
                Assert.LessOrEqual(bounds.max.y, box.max.y + Tolerance, slot);
                Assert.GreaterOrEqual(bounds.min.z, box.min.z - Tolerance, slot + " front inside its box (local −Z)");
                Assert.LessOrEqual(bounds.max.z, box.max.z + 0.1f, slot + " rear: bumper and lamps a little proud");
                Assert.LessOrEqual(bounds.max.x, box.max.x + 0.1f, slot);
                Assert.GreaterOrEqual(bounds.min.x, box.min.x - 0.1f, slot);
                var wheels = blueprint.Groups.Where(g => g.Name.StartsWith("Wheel", StringComparison.Ordinal)).ToList();
                Assert.AreEqual(4, wheels.Count, slot);
                foreach (var wheel in wheels)
                    Assert.AreEqual(wheel.Parts[0].Size.y * 0.5f, wheel.Pivot.y, Tolerance, slot + " " + wheel.Name + " on the ground");
            }

            Assert.AreEqual(6f, For(FacilityModelKit.CurtainTrailer).Bounds.max.z, Tolerance, "the curtain trailer's rear where the box trailer's is");
            Assert.AreEqual(FacilityModelKit.TrailerSize, For(FacilityModelKit.CurtainTrailer).BoxSize, "the trailer's box");
            Assert.AreEqual(FacilityYardDecor.VanHalfLength * 2f, FacilityModelKit.VanSize.z, Tolerance, "the van's model box is its decor footprint");
            Assert.AreEqual(FacilityYardDecor.VanHalfWidth * 2f, FacilityModelKit.VanSize.x, Tolerance);
        }

        [Test]
        public void SceneryModels_CarryThePaintTheSceneRecolours()
        {
            // FacilitySceneSetup repaints the player's cab paint (van) and trailer paint (curtain) in each company's colours,
            // and half the trees' foliage dark: the parts in those materials must be the big ones.
            Assert.AreEqual(FacilityModelBlueprints.Cab, Largest(FacilityModelKit.Van).Material, "the van's body is in the cab paint");
            Assert.AreEqual(FacilityModelBlueprints.TrailerPaint, Largest(FacilityModelKit.CurtainTrailer).Material, "the curtain is in the trailer paint");
            foreach (var slot in Trees)
            {
                Assert.IsTrue(For(slot).Groups.SelectMany(g => g.Parts).Any(p => p.Material == FacilityModelBlueprints.Foliage), slot);
                Assert.IsTrue(For(slot).Groups.SelectMany(g => g.Parts).Any(p => p.Material == FacilityModelBlueprints.Wood), slot + " has a trunk");
            }

            Assert.IsTrue(For(FacilityModelKit.Pallet).Groups.SelectMany(g => g.Parts).Any(p => p.Material == FacilityModelBlueprints.Cargo && p.Size.y > 0.5f), "a carton load on the pallet");

            FacilityModelPart Largest(string slot)
            {
                return For(slot).Groups.SelectMany(g => g.Parts).OrderByDescending(p => p.Size.x * p.Size.y * p.Size.z).First();
            }
        }

        [Test]
        public void TheBooth_KeepsItsWallsOnTheFootprintTrucksKeepClearOf_WindowToTheLanes()
        {
            var hx = FacilityYardScenery.BoothWidth * 0.5f;
            var hz = FacilityYardScenery.BoothDepth * 0.5f;
            var parts = For(FacilityModelKit.Booth).Groups.SelectMany(g => g.Parts).ToList();
            foreach (var part in parts.Where(p => p.Material != FacilityModelBlueprints.Roof))
            {
                var b = part.Bounds;
                Assert.GreaterOrEqual(b.min.x, -hx - Tolerance, part.Material);
                Assert.LessOrEqual(b.max.x, hx + Tolerance, part.Material);
                Assert.GreaterOrEqual(b.min.z, -hz - Tolerance, part.Material);
                Assert.LessOrEqual(b.max.z, hz + Tolerance, part.Material);
            }

            var roof = parts.Single(p => p.Material == FacilityModelBlueprints.Roof);
            Assert.GreaterOrEqual(roof.Bounds.min.y, 2.5f, "only the roof overhangs the footprint, above head height");
            Assert.IsTrue(parts.Any(p => p.Material == FacilityModelBlueprints.Glass && Mathf.Abs(p.Bounds.max.z - hz) < Tolerance && p.Size.x > 1.5f), "a window band towards the lanes (+Z)");
            Assert.IsTrue(parts.Any(p => p.Material == FacilityModelBlueprints.Dark && Mathf.Abs(p.Bounds.max.x - hx) < Tolerance), "the door on the east side (+X)");
        }

        [Test]
        public void SceneryModels_StayInsideTheTriangleBudget()
        {
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.Pallet)), 100);
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.Van)), 500);
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.CurtainTrailer)), 700);
            Assert.LessOrEqual(Triangles(For(FacilityModelKit.Booth)), 100);
            foreach (var slot in Trees)
                Assert.LessOrEqual(Triangles(For(slot)), 50, slot + ": a tree is about as cheap as the primitive one");

            // The whole decor with our models: every tree, every pallet layer, the parked vehicles and the booth.
            var decor = Triangles(For(FacilityModelKit.Booth));
            for (var i = 0; i < FacilityYardDecor.TreeCount; i++)
                decor += Triangles(For(FacilityYardDecor.Tree(i).Slot));
            for (var i = 0; i < FacilityYardDecor.PalletStackCount; i++)
                decor += FacilityYardDecor.PalletStack(i).Layers * Triangles(For(FacilityModelKit.Pallet));
            for (var i = 0; i < FacilityYardDecor.VehicleCount; i++)
            {
                var vehicle = FacilityYardDecor.Vehicle(i);
                if (vehicle.Kind == FacilityDecorVehicleKind.Van)
                {
                    decor += Triangles(For(FacilityModelKit.Van));
                    continue;
                }

                decor += Triangles(For(vehicle.Curtain ? FacilityModelKit.CurtainTrailer : FacilityModelKit.Trailer));
                if (vehicle.HasCab)
                    decor += Triangles(For(FacilityModelKit.TruckCab));
            }

            // performans-butcesi.md: 20k for the whole scene; the decor keeps under half of it.
            Assert.LessOrEqual(decor, 9500, "decor triangles");
        }
    }

    /// <summary>The model builder itself: needs the editor and ProBuilder (Unity Test Runner).</summary>
    public class FacilityModelBuilderTests
    {
        // ----- The builder (needs the editor and ProBuilder: Unity Test Runner) -----

        const string ScratchFolder = "Assets/Game/Facility/ModelBuilderTestScratch";

        [TearDown]
        public void TearDown()
        {
            FacilityModelBuilder.Folder = null;
            if (AssetDatabase.IsValidFolder(ScratchFolder))
                AssetDatabase.DeleteAsset(ScratchFolder);
        }

        [Test]
        public void Builder_WritesEachModelAsAPrefab_ThatTheKitPlacesInItsSlot()
        {
            FacilityModelBuilder.Folder = ScratchFolder;
            var materials = FacilityModelBuilder.LoadMaterials();
            foreach (var name in FacilityModelBlueprints.Materials)
                Assert.IsTrue(materials.ContainsKey(name) && materials[name] != null, name + " is a palette material the setup writes");
            foreach (var slot in FacilityModelBlueprints.Slots)
            {
                var prefab = FacilityModelBuilder.Build(slot, materials);
                Assert.IsNotNull(prefab, slot);
                Assert.AreEqual(ScratchFolder + "/" + slot + ".prefab", AssetDatabase.GetAssetPath(prefab));
                Assert.IsTrue(FacilityModelBuilder.IsBuilt(prefab), slot + " carries the builder's label");
                Assert.IsFalse(FacilityModelKitSetup.IsGenerated(prefab), slot + " is not a primitive default");
                var marker = prefab.GetComponent<FacilityModelPrefab>();
                Assert.IsNotNull(marker, slot);
                Assert.AreEqual(FacilityModelBlueprints.For(slot).Fit, marker.Fit, slot);
                Assert.AreEqual(0, prefab.GetComponentsInChildren<Collider>(true).Length, slot + ": no colliders");
                foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
                {
                    foreach (var material in renderer.sharedMaterials)
                        Assert.IsTrue(material != null && AssetDatabase.Contains(material), slot + ": only shared material assets");
                }

                // The kit places it: vehicles as authored, buildings stretched to their footprint.
                var kit = ScriptableObject.CreateInstance<FacilityModelKit>();
                var anchor = new GameObject("Anchor").transform;
                try
                {
                    kit.Set(slot, prefab);
                    FacilityModelKit.TryGetBox(slot, out var center, out var size);
                    if (slot == FacilityModelKit.WarehouseBase || slot == FacilityModelKit.Wing)
                    {
                        var footprint = FacilityModelKitSetup.DefaultFootprint(slot);
                        FacilityModelKit.BuildingBox(slot, footprint.x, footprint.y, out center, out size);
                    }

                    var model = FacilityModelSlot.Place(kit, slot, anchor, center, size);
                    Assert.IsNotNull(model, slot);
                    Assert.Greater(model.GetComponentsInChildren<MeshFilter>(true).Count(f => f.sharedMesh != null && f.sharedMesh.vertexCount > 0), 0, slot + " has meshes");
                }
                finally
                {
                    Object.DestroyImmediate(anchor.gameObject);
                    Object.DestroyImmediate(kit);
                }
            }
        }

        [Test]
        public void Builder_NeverOverwritesAHandMadeModel()
        {
            FacilityModelBuilder.Folder = ScratchFolder;
            AssetDatabase.CreateFolder("Assets/Game/Facility", "ModelBuilderTestScratch");
            var probe = new GameObject("HandMade");
            try
            {
                PrefabUtility.SaveAsPrefabAsset(probe, FacilityModelBuilder.PrefabPath(FacilityModelKit.TruckCab));
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }

            Assert.IsNull(FacilityModelBuilder.Build(FacilityModelKit.TruckCab, FacilityModelBuilder.LoadMaterials()));
            var kept = AssetDatabase.LoadAssetAtPath<GameObject>(FacilityModelBuilder.PrefabPath(FacilityModelKit.TruckCab));
            Assert.IsFalse(FacilityModelBuilder.IsBuilt(kept));
        }
    }
}
