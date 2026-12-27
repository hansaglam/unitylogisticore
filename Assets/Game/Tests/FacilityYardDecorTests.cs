using System.Collections.Generic;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility's decor and scenery stay off the trucks' ground: the parked trucks and trailers of other companies,
    /// the pallet stacks, the walking workers' loops, the guard, the trees and the booth inside the gate never touch a
    /// truck move (sampled footprints), a parked truck, a zone trucks claim, the building, its wings, ramps or the cold
    /// room's place. Yard metres throughout (x east, y south from the plot's north-west corner).
    /// </summary>
    public class FacilityYardDecorTests
    {
        const float SampleSeconds = 0.05f;

        /// <summary>Least gap between a decor piece and a truck at any moment of any move, metres.</summary>
        internal const float MoveClearance = 0.5f;

        static FacilityYardRoutes _routes;
        static List<FacilityYardBox> _structures;

        static FacilityYardRoutes Routes => _routes ?? (_routes = new FacilityYardRoutes(FacilityPlotLayout.Default));

        static List<FacilityYardBox> Structures => _structures ?? (_structures = FacilityYardTrafficTests.Structures(Routes));

        /// <summary>Every truck footprint of every move, sampled, plus the trucks parked at every place.</summary>
        static List<FacilityYardBox> TruckFootprints(FacilityYardRoutes routes)
        {
            var moves = new List<FacilityYardMove>();
            for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
                moves.Add(routes.ArriveAt(place));
            for (var s = 0; s < FacilityYardRoutes.MaxRamps; s++)
            {
                for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
                    moves.Add(routes.WaitingToBay(s, r));
            }

            for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
                moves.Add(routes.Departure(r));
            for (var s = 0; s < FacilityYardRoutes.VisitorPlaces; s++)
                moves.Add(routes.WaitingDeparture(s));

            var boxes = new List<FacilityYardBox>();
            foreach (var move in moves)
            {
                var steps = Mathf.CeilToInt(move.Duration / SampleSeconds);
                for (var i = 0; i <= steps; i++)
                {
                    move.Path.SampleSeconds(move.Duration * i / steps, out var root, out var heading, out var cab);
                    boxes.Add(FacilityYardBox.Trailer(root, heading));
                    boxes.Add(FacilityYardBox.Cab(root, heading, cab));
                }
            }

            for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
                boxes.Add(FacilityYardBox.Truck(routes.ParkedRoot(place), Vector2.up));
            return boxes;
        }

        static List<FacilityYardBox> _footprints;

        internal static List<FacilityYardBox> Footprints => _footprints ?? (_footprints = TruckFootprints(Routes));

        /// <summary>
        /// Clear of every sampled truck footprint, and (with <paramref name="offZones"/>) off the ground the trucks' claims
        /// cover. The exit lane's claim zones reach the south fence, so the guard by the booth checks footprints only.
        /// </summary>
        static void AssertClearOfTrucks(FacilityYardBox box, string what, bool offZones = true)
        {
            var routes = Routes;
            box.Corners(out var a, out var b, out var c, out var d);
            if (offZones)
            {
                foreach (var corner in new[] { a, b, c, d, box.Center })
                    Assert.IsFalse(routes.Zones.Covers(corner), what + " stands on the trucks' ground at " + corner);
            }

            var footprints = Footprints;
            for (var i = 0; i < footprints.Count; i++)
                Assert.GreaterOrEqual(footprints[i].Gap(box), MoveClearance, what + " is in a truck's path near " + footprints[i].Center);
        }

        static void AssertClearOfStructures(FacilityYardBox box, float clearance, string what)
        {
            var structures = Structures;
            for (var s = 0; s < structures.Count; s++)
                Assert.GreaterOrEqual(structures[s].Gap(box), clearance, what + " touches structure " + s);
        }

        static void AssertInsidePlot(FacilityYardBox box, string what)
        {
            var routes = Routes;
            var half = box.HalfExtents;
            Assert.Greater(box.Center.x - half.x, FacilityYardScenery.FenceHalf, what + " inside the west fence");
            Assert.Less(box.Center.x + half.x, routes.PlotWidth - FacilityYardScenery.FenceHalf, what + " inside the east fence");
            Assert.Greater(box.Center.y - half.y, FacilityYardScenery.FenceHalf, what + " inside the north fence");
            Assert.Less(box.Center.y + half.y, routes.PlotHeight - FacilityYardScenery.FenceHalf, what + " inside the south fence");
        }

        static IEnumerable<FacilityYardBox> DecorBoxes()
        {
            for (var i = 0; i < FacilityYardDecor.VehicleCount; i++)
                yield return FacilityYardDecor.Vehicle(i).Box;
            for (var i = 0; i < FacilityYardDecor.PalletStackCount; i++)
                yield return FacilityYardDecor.PalletStack(i).Box;
            for (var i = 0; i < FacilityYardDecor.ContainerCount; i++)
            {
                if (FacilityYardDecor.Container(i).Level == 0)
                    yield return FacilityYardDecor.Container(i).Box;
            }

            for (var i = 0; i < FacilityYardDecor.EmptyTrailerCount; i++)
                yield return FacilityYardDecor.EmptyTrailerBox(FacilityYardDecor.EmptyTrailer(i));
        }

        [Test]
        public void ContainersAndEmptyTrailers_StandInTheEastMargin_ClearOfTheTrucksAndTheTurningArea()
        {
            var routes = Routes;
            Assert.GreaterOrEqual(FacilityYardDecor.ContainerCount, 2);
            Assert.GreaterOrEqual(FacilityYardDecor.EmptyTrailerCount, 1);
            var wings = 0f;
            for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
            {
                if (FacilityV3Layout.TryGetWing(slot, out var wing))
                    wings = Mathf.Max(wings, wing.XMax * routes.Layout.CellSize);
            }

            void Check(FacilityYardBox box, string what)
            {
                AssertInsidePlot(box, what);
                AssertClearOfTrucks(box, what);
                AssertClearOfStructures(box, 0.3f, what);
                Assert.Greater(box.Center.x - box.HalfExtents.x, wings, what + " leaves the places of the extra ramps free");
                // It hides ground to its north-east only, and the lanes lie to its south.
                Assert.Less(box.Center.y + box.HalfExtents.y, FacilityV3Layout.EntryLane.Y * routes.Layout.CellSize, what + " north of the lanes");
            }

            for (var i = 0; i < FacilityYardDecor.ContainerCount; i++)
            {
                var container = FacilityYardDecor.Container(i);
                Check(container.Box, "container " + i);
                Assert.That(container.Livery, Is.InRange(0, FacilityYardDecor.ContainerColors - 1));
                if (container.Level == 0)
                    continue;
                var below = false;
                for (var j = 0; j < FacilityYardDecor.ContainerCount; j++)
                    below |= FacilityYardDecor.Container(j).Level == container.Level - 1 && FacilityYardDecor.Container(j).Center == container.Center;
                Assert.IsTrue(below, "container " + i + " stands on another one");
            }

            for (var i = 0; i < FacilityYardDecor.EmptyTrailerCount; i++)
                Check(FacilityYardDecor.EmptyTrailerBox(FacilityYardDecor.EmptyTrailer(i)), "empty trailer " + i);
        }

        [Test]
        public void ParkedVehicles_StandInTheLot_ClearOfEveryTruckAndStructure()
        {
            Assert.GreaterOrEqual(FacilityYardDecor.VehicleCount, 3, "a few trucks and trailers of other companies");
            var liveries = new HashSet<int>();
            var trailers = 0;
            for (var i = 0; i < FacilityYardDecor.VehicleCount; i++)
            {
                var vehicle = FacilityYardDecor.Vehicle(i);
                var box = vehicle.Box;
                liveries.Add(vehicle.Livery);
                if (!vehicle.HasCab)
                    trailers++;
                AssertInsidePlot(box, "vehicle " + i);
                AssertClearOfTrucks(box, "vehicle " + i);
                AssertClearOfStructures(box, 0.3f, "vehicle " + i);
                var half = box.HalfExtents;
                Assert.GreaterOrEqual(box.Center.x - half.x, FacilityYardDecor.LotLineX(0), "vehicle " + i + " in the lot");
                Assert.LessOrEqual(box.Center.x + half.x, FacilityYardDecor.LotLineX(FacilityYardDecor.LotPlaces), "vehicle " + i + " in the lot");
                Assert.GreaterOrEqual(box.Center.y - half.y, FacilityYardDecor.LotNorth);
                Assert.LessOrEqual(box.Center.y + half.y, FacilityYardDecor.LotSouth);
            }

            Assert.AreEqual(FacilityYardDecor.VehicleCount, liveries.Count, "every company in its own colours");
            Assert.Greater(trailers, 0, "a lone trailer too");
        }

        [Test]
        public void ParkedVehicles_MixTrucksTrailersAndAVan_EachFromItsModelSlot()
        {
            var kinds = new HashSet<FacilityDecorVehicleKind>();
            var curtains = 0;
            for (var i = 0; i < FacilityYardDecor.VehicleCount; i++)
            {
                var vehicle = FacilityYardDecor.Vehicle(i);
                kinds.Add(vehicle.Kind);
                if (vehicle.Curtain)
                    curtains++;
                Assert.That(vehicle.Livery, Is.InRange(0, FacilityYardDecor.LiveryCount - 1), "vehicle " + i);
                if (vehicle.Kind == FacilityDecorVehicleKind.Van)
                {
                    Assert.IsFalse(vehicle.Curtain, "a van has no trailer");
                    Assert.IsFalse(vehicle.HasCab);
                    var half = vehicle.Box.HalfExtents;
                    Assert.AreEqual(FacilityYardDecor.VanHalfWidth, half.x, 1e-4f);
                    Assert.AreEqual(FacilityYardDecor.VanHalfLength, half.y, 1e-4f);
                }
            }

            CollectionAssert.AreEquivalent(
                new[] { FacilityDecorVehicleKind.Truck, FacilityDecorVehicleKind.Trailer, FacilityDecorVehicleKind.Van }, kinds,
                "trucks, a lone trailer and a van of other companies");
            Assert.Greater(curtains, 0, "a curtain-sided trailer among them");
            Assert.Less(curtains, FacilityYardDecor.VehicleCount, "and box trailers");
            Assert.AreEqual(FacilityYardDecor.LiveryCount, FacilityYardDecor.VehicleCount, "one colour pair per company");

            // The old constructor still means a truck or a lone box trailer.
            Assert.AreEqual(FacilityDecorVehicleKind.Truck, new FacilityDecorVehicle(Vector2.zero, true, 0).Kind);
            Assert.AreEqual(FacilityDecorVehicleKind.Trailer, new FacilityDecorVehicle(Vector2.zero, false, 0).Kind);
            Assert.IsFalse(new FacilityDecorVehicle(Vector2.zero, FacilityDecorVehicleKind.Van, 0, true).Curtain);
        }

        [Test]
        public void Trees_ComeInThreeShapes_EachFromItsModelSlot()
        {
            var counts = new Dictionary<FacilityTreeKind, int>();
            for (var i = 0; i < FacilityYardDecor.TreeCount; i++)
            {
                var tree = FacilityYardDecor.Tree(i);
                counts[tree.Kind] = counts.TryGetValue(tree.Kind, out var n) ? n + 1 : 1;
                Assert.IsTrue(FacilityModelKit.IsSlot(tree.Slot), tree.Slot);
                Assert.AreEqual(tree.Kind == FacilityTreeKind.Conifer, tree.Conifer);
            }

            Assert.AreEqual(3, counts.Count, "round, conifer and poplar");
            Assert.Greater(counts[FacilityTreeKind.Round], counts[FacilityTreeKind.Poplar], "poplars here and there");
            Assert.AreEqual(FacilityModelKit.TreeRound, new FacilityDecorTree(Vector2.zero, 1f, FacilityTreeKind.Round, false).Slot);
            Assert.AreEqual(FacilityModelKit.TreeConifer, new FacilityDecorTree(Vector2.zero, 1f, true, false).Slot);
            Assert.AreEqual(FacilityModelKit.TreePoplar, new FacilityDecorTree(Vector2.zero, 1f, FacilityTreeKind.Poplar, true).Slot);
        }

        [Test]
        public void PalletStacks_StayOffTheTrucksGround()
        {
            Assert.GreaterOrEqual(FacilityYardDecor.PalletStackCount, 3);
            for (var i = 0; i < FacilityYardDecor.PalletStackCount; i++)
            {
                var box = FacilityYardDecor.PalletStack(i).Box;
                Assert.That(FacilityYardDecor.PalletStack(i).Layers, Is.InRange(1, 3));
                AssertInsidePlot(box, "pallets " + i);
                AssertClearOfTrucks(box, "pallets " + i);
                AssertClearOfStructures(box, 0.2f, "pallets " + i);
            }
        }

        [Test]
        public void DecorPieces_DoNotOverlapEachOther()
        {
            var boxes = new List<FacilityYardBox>(DecorBoxes());
            for (var a = 0; a < boxes.Count; a++)
            {
                for (var b = a + 1; b < boxes.Count; b++)
                    Assert.GreaterOrEqual(boxes[a].Gap(boxes[b]), 0.1f, "decor " + a + " and " + b);
            }
        }

        [Test]
        public void WorkerLoops_NeverCrossATruckPath_OrWalkIntoAnything()
        {
            Assert.GreaterOrEqual(FacilityYardDecor.WorkerCount, 3, "a few walking workers");
            var decor = new List<FacilityYardBox>(DecorBoxes());
            for (var l = 0; l < FacilityYardDecor.LoopCount; l++)
            {
                var loop = new FacilityWorkerLoop(FacilityYardDecor.WorkerLoop(l));
                Assert.Greater(loop.Length, 8f, "loop " + l + " is a short walk, not a spot");
                Assert.Less(loop.Length, 120f, "loop " + l + " is short");
                for (var d = 0f; d < loop.Length; d += 0.5f)
                {
                    loop.Sample(d, out var position, out _);
                    var box = new FacilityYardBox(position, Vector2.right, FacilityYardDecor.WorkerHalfSize, FacilityYardDecor.WorkerHalfSize);
                    var what = "loop " + l + " at " + position;
                    AssertInsidePlot(box, what);
                    AssertClearOfTrucks(box, what);
                    AssertClearOfStructures(box, 0.2f, what);
                    for (var i = 0; i < decor.Count; i++)
                        Assert.GreaterOrEqual(decor[i].Gap(box), 0.2f, what + " walks into decor " + i);
                }
            }

            for (var w = 0; w < FacilityYardDecor.WorkerCount; w++)
            {
                Assert.That(FacilityYardDecor.WorkerLoopOf(w), Is.InRange(0, FacilityYardDecor.LoopCount - 1));
                Assert.That(FacilityYardDecor.WorkerPhase(w), Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Guard_StandsByTheBoothInsideTheGate_OffTheLanes()
        {
            var c = FacilityPlotLayout.DefaultCellSize;
            var guard = FacilityYardDecor.GuardSpot(c);
            var box = new FacilityYardBox(guard, Vector2.right, FacilityYardDecor.WorkerHalfSize, FacilityYardDecor.WorkerHalfSize);
            AssertInsidePlot(box, "guard");
            AssertClearOfTrucks(box, "guard", offZones: false);
            var booth = FacilityYardScenery.Box(FacilityYardScenery.BoothIndex, c);
            Assert.Less(booth.Gap(box), 0.6f, "next to the booth");
            Assert.Greater(booth.Gap(box), 0f);
        }

        [Test]
        public void Booth_StandsInsideTheGate_NextToTheBarrier_ClearOfEveryTruck()
        {
            var c = FacilityPlotLayout.DefaultCellSize;
            var booth = FacilityYardScenery.Box(FacilityYardScenery.BoothIndex, c);
            AssertInsidePlot(booth, "booth");
            var footprints = Footprints;
            for (var i = 0; i < footprints.Count; i++)
                Assert.GreaterOrEqual(footprints[i].Gap(booth), MoveClearance, "booth in a truck's path near " + footprints[i].Center);

            var half = booth.HalfExtents;
            var gateX = FacilityV3Layout.Gate.X * c;
            Assert.Less(booth.Center.x - half.x - gateX, 1f, "right inside the gate, not out by the road");
            var gateBottom = FacilityV3Layout.Gate.YMax * c;
            var gateTop = FacilityV3Layout.Gate.Y * c;
            Assert.That(booth.Center.y, Is.InRange(gateTop - 6f, gateBottom + 6f), "at the gate");

            var barrier = FacilityYardScenery.Box(FacilityYardScenery.ExitBarrierIndex, c);
            Assert.Less(barrier.Gap(booth), 0.5f, "beside the exit barrier");
            AssertInsidePlot(barrier, "exit barrier");
            for (var i = 0; i < footprints.Count; i++)
                Assert.Greater(footprints[i].Gap(barrier), 0.3f, "the exit barrier's post is clear of the trucks");
        }

        [Test]
        public void Trees_GrowInClustersOutsideTheFence_OffTheRoad()
        {
            var routes = Routes;
            Assert.Greater(FacilityYardDecor.TreeCount, 30, "a green surround");
            var conifers = 0;
            for (var i = 0; i < FacilityYardDecor.TreeCount; i++)
            {
                var tree = FacilityYardDecor.Tree(i);
                if (tree.Conifer)
                    conifers++;
                var crown = 1.6f * tree.Scale;
                var box = new FacilityYardBox(tree.Position, Vector2.right, crown, crown);
                var p = tree.Position;
                var outside = p.x + crown < -FacilityYardScenery.FenceHalf - 1f || p.x - crown > routes.PlotWidth + 1f
                    || p.y + crown < -1f || p.y - crown > routes.PlotHeight + 1f;
                Assert.IsTrue(outside, "tree " + i + " at " + p + " outside the plot");
                box.Corners(out var a, out var b, out var c, out var d);
                foreach (var corner in new[] { a, b, c, d, p })
                    Assert.IsFalse(routes.Zones.Covers(corner), "tree " + i + " off the main road and the gate");
                Assert.That(tree.Scale, Is.InRange(0.7f, 1.4f));

                var nearest = float.MaxValue;
                for (var j = 0; j < FacilityYardDecor.TreeCount; j++)
                {
                    if (j != i)
                        nearest = Mathf.Min(nearest, Vector2.Distance(p, FacilityYardDecor.Tree(j).Position));
                }

                Assert.Greater(nearest, 1.8f, "tree " + i + " does not grow inside another");
                Assert.Less(nearest, 8f, "tree " + i + " stands in a cluster, not alone in a row");
            }

            Assert.Greater(conifers, 0);
            Assert.Less(conifers, FacilityYardDecor.TreeCount);
        }

        [Test]
        public void WorkerLoop_SamplesByDistanceAroundTheCorners()
        {
            var loop = new FacilityWorkerLoop(new[] { new Vector2(0f, 0f), new Vector2(4f, 0f), new Vector2(4f, 2f), new Vector2(0f, 2f) });
            Assert.AreEqual(12f, loop.Length, 1e-4f);
            loop.Sample(1f, out var p, out var h);
            Assert.AreEqual(new Vector2(1f, 0f), p);
            Assert.AreEqual(new Vector2(1f, 0f), h);
            loop.Sample(5f, out p, out h);
            Assert.AreEqual(4f, p.x, 1e-4f);
            Assert.AreEqual(1f, p.y, 1e-4f);
            Assert.AreEqual(new Vector2(0f, 1f), h);
            loop.Sample(11f, out p, out h);
            Assert.AreEqual(0f, p.x, 1e-4f);
            Assert.AreEqual(1f, p.y, 1e-4f, "the last side runs back to the first corner");
            Assert.AreEqual(new Vector2(0f, -1f), h);
            loop.Sample(13f, out p, out _);
            Assert.AreEqual(1f, p.x, 1e-4f, "wraps");
            loop.Sample(-1f, out p, out _);
            Assert.AreEqual(0f, p.x, 1e-4f);
            Assert.AreEqual(1f, p.y, 1e-4f);
        }

        [Test]
        public void GrassTexture_IsGreen_Repeatable_AndTilesWithoutASeam()
        {
            const int size = FacilityGroundTextures.GrassSize;
            var a = FacilityGroundTextures.GrassPixels(size);
            var b = FacilityGroundTextures.GrassPixels(size);
            Assert.AreEqual(size * size, a.Length);
            CollectionAssert.AreEqual(a, b, "the same tile every run");

            var greenish = 0;
            foreach (var p in a)
            {
                if (p.g > p.r && p.g > p.b)
                    greenish++;
            }

            Assert.Greater(greenish, a.Length * 0.95f, "grass");

            // A step across the tile's edge changes the colour no more than steps inside it do.
            float Step(Color32 p, Color32 q) => Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b);
            float inside = 0f, across = 0f, insideY = 0f, acrossY = 0f;
            for (var i = 0; i < size; i++)
            {
                inside += Step(a[i * size + size / 2], a[i * size + size / 2 - 1]);
                across += Step(a[i * size], a[i * size + size - 1]);
                insideY += Step(a[(size / 2) * size + i], a[(size / 2 - 1) * size + i]);
                acrossY += Step(a[i], a[(size - 1) * size + i]);
            }

            Assert.Less(across, inside * 1.6f + 1f, "no seam left and right");
            Assert.Less(acrossY, insideY * 1.6f + 1f, "no seam top and bottom");
        }

        [Test]
        public void WorkerBob_StaysSmallAndAboveTheGround()
        {
            for (var t = 0f; t < 3f; t += 0.01f)
                Assert.That(FacilityWorkers.Bob(t), Is.InRange(0f, FacilityWorkers.BobHeight));
        }

        [Test]
        public void SlotMarkings_ShowOneWaitingPlacePerActiveRamp()
        {
            for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
            {
                var shown = 0;
                for (var slot = 0; slot < FacilityV3Layout.MaxRamps; slot++)
                {
                    if (FacilityTruckLoopDriver.SlotMarkingVisible(slot, ramps))
                    {
                        shown++;
                        Assert.Less(slot, ramps, "slot " + (slot + 1) + " shows only once its ramp is active");
                    }
                }

                Assert.AreEqual(ramps, shown, ramps + " ramps show " + ramps + " waiting places");
            }

            Assert.IsFalse(FacilityTruckLoopDriver.SlotMarkingVisible(-1, 5));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void RunningYard_UsesOnlyTheVisibleWaitingPlaces(int ramps)
        {
            var yard = new FacilityTruckYard(new FacilityLoopTimings(0.5f, 2, 0.4f, 0.6f, 0.4f, 1.5f), new FakeFacilityContract(), ramps);
            var usedSlots = new bool[FacilityV3Layout.MaxRamps];
            for (var tick = 0; tick < 6000; tick++)
            {
                yard.Step(0.05f);
                for (var i = 0; i < FacilityTruckYard.MaxTrucks; i++)
                {
                    if (!yard.IsTruckActive(i))
                        continue;
                    var slot = yard.TruckSlot(i);
                    if (slot < 0)
                        continue;
                    usedSlots[slot] = true;
                    Assert.IsTrue(FacilityTruckLoopDriver.SlotMarkingVisible(slot, ramps), "truck " + i + " waits at hidden waiting place " + (slot + 1));
                }
            }

            Assert.IsTrue(usedSlots[0], "trucks do wait");
        }
    }
}
