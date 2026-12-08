using System.Collections.Generic;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The day-7 yard animations against the running yard: the gate barriers are fully up whenever a truck's footprint
    /// reaches a lowered arm, the dock doors are fully up whenever the forklift drives through them, the forklift's path
    /// passes through its door opening and stays clear of the walking workers, and walkers sharing a loop never meet.
    /// Everything is sampled in yard space with the trucks' real footprints, as in <see cref="FacilityYardTrafficTests"/>.
    /// </summary>
    public class FacilityYardAnimationTests
    {
        const float Step = 0.05f;
        const int Ticks = 12000;

        sealed class Numbered : IFacilityShipmentSource
        {
            int _calls;

            public FacilityShipment Next()
            {
                _calls++;
                return new FacilityShipment("C" + _calls, "cargo.general", "Ankara", "ankara", 10, isDemo: false);
            }
        }

        static IEnumerable<object[]> Yards()
        {
            for (var ramps = 2; ramps <= FacilityTruckYard.MaxRamps; ramps++)
            {
                yield return new object[] { ramps, 0 };
                yield return new object[] { ramps, 1 };
            }
        }

        static FacilityLoopTimings TimingsFor(int variant)
        {
            return variant == 0
                ? FacilityLoopTimings.Default
                : new FacilityLoopTimings(0.5f, 2, 0.4f, 0.6f, 0.4f, 1.5f);
        }

        // ----- Gate barriers -----

        [Test]
        public void LoweredArms_LieAcrossTheirLanes_ClearOfTheFenceAndBooth()
        {
            var c = FacilityPlotLayout.DefaultCellSize;
            var entry = FacilityGateBarriers.LoweredBox(true, c);
            var exit = FacilityGateBarriers.LoweredBox(false, c);
            Assert.Greater(FacilityGateBarriers.ArmLength(true, c), 3f, "the entry arm spans its lane");
            Assert.Greater(FacilityGateBarriers.ArmLength(false, c), 3f, "the exit arm spans its lane");

            // Each arm covers most of its own lane and none of the other one.
            var entryTop = FacilityV3Layout.EntryLane.Y * c;
            var entryBottom = FacilityV3Layout.EntryLane.YMax * c;
            var exitTop = FacilityV3Layout.ExitLane.Y * c;
            var exitBottom = FacilityV3Layout.ExitLane.YMax * c;
            Assert.LessOrEqual(entry.Center.y - entry.HalfExtents.y, entryTop, "the entry arm starts north of the entry lane");
            Assert.Greater(entry.Center.y + entry.HalfExtents.y, entryBottom - 0.5f, "and reaches its far edge");
            Assert.LessOrEqual(entry.Center.y + entry.HalfExtents.y, exitTop, "but not into the exit lane");
            Assert.GreaterOrEqual(exit.Center.y + exit.HalfExtents.y, exitBottom, "the exit arm starts south of the exit lane");
            Assert.Less(exit.Center.y - exit.HalfExtents.y, exitTop + 0.5f, "and reaches its far edge");
            Assert.GreaterOrEqual(exit.Center.y - exit.HalfExtents.y, entryBottom, "but not into the entry lane");

            Assert.IsFalse(entry.Overlaps(exit), "the arms never cross");
            var booth = FacilityYardScenery.Box(FacilityYardScenery.BoothIndex, c);
            Assert.IsFalse(exit.Overlaps(booth), "the exit arm swings clear of the booth");
            Assert.IsFalse(entry.Overlaps(booth));
            for (var i = 0; i < 5; i++)
            {
                Assert.IsFalse(entry.Overlaps(FacilityYardScenery.Box(i, c)), "entry arm and fence " + i);
                Assert.IsFalse(exit.Overlaps(FacilityYardScenery.Box(i, c)), "exit arm and fence " + i);
            }
        }

        [Test]
        public void ArmRotation_LiesAlongTheLaneWhenDown_AndStandsUpWhenRaised()
        {
            foreach (var entry in new[] { true, false })
            {
                var along = FacilityYardRoutes.ToWorldDirection(FacilityGateBarriers.Direction(entry));
                var down = FacilityGateBarriers.ArmRotation(entry, 0f) * Vector3.forward;
                Assert.Less(Vector3.Distance(along, down), 1e-4f, (entry ? "entry" : "exit") + " arm lies along its lane");
                var up = FacilityGateBarriers.ArmRotation(entry, 1f) * Vector3.forward;
                Assert.Greater(up.y, 0.99f, "fully raised it stands almost upright");
                Assert.AreEqual(FacilityGateBarriers.RaisedAngle, Vector3.Angle(down, up), 0.01f);
            }

            Assert.AreEqual(1f, FacilityGateBarriers.Step(0.5f, true, 10f));
            Assert.AreEqual(0f, FacilityGateBarriers.Step(0.5f, false, 10f));
            Assert.AreEqual(0.5f, FacilityGateBarriers.Step(0.5f, true, 0f));
            Assert.AreEqual(0.5f + 0.1f / FacilityGateBarriers.RaiseSeconds, FacilityGateBarriers.Step(0.5f, true, 0.1f), 1e-5f);
        }

        [TestCaseSource(nameof(Yards))]
        public void Barriers_AreFullyUpWheneverATruckReachesALoweredArm_AndComeDownAfter(int ramps, int variant)
        {
            var yard = new FacilityTruckYard(TimingsFor(variant), new Numbered(), ramps);
            var c = FacilityPlotLayout.DefaultCellSize;
            var speed = yard.Routes.ForwardSpeed;
            var arms = new[] { true, false };
            var openness = new float[2];
            var raised = new bool[2];
            var loweredAfter = new bool[2];
            var boxes = new FacilityYardBox[2];
            var pivots = new Vector2[2];
            var radii = new float[2];
            var crossings = new int[2];
            for (var a = 0; a < 2; a++)
            {
                boxes[a] = FacilityGateBarriers.LoweredBox(arms[a], c);
                pivots[a] = FacilityGateBarriers.Pivot(arms[a], c);
                radii[a] = FacilityGateBarriers.OpenRadius(FacilityGateBarriers.ArmLength(arms[a], c), speed);
            }

            for (var tick = 0; tick < Ticks; tick++)
            {
                // The barriers read the yard one frame late (worst case of the Update order).
                for (var a = 0; a < 2; a++)
                    openness[a] = FacilityGateBarriers.Step(openness[a], FacilityGateBarriers.WantsOpen(yard, pivots[a], radii[a]), Step);
                yard.Step(Step);

                for (var a = 0; a < 2; a++)
                {
                    if (openness[a] >= 1f)
                        raised[a] = true;
                    else if (raised[a] && openness[a] <= 0f)
                        loweredAfter[a] = true;

                    var touched = false;
                    for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                    {
                        if (!yard.IsTruckActive(t) || !yard.TruckBox(t).Overlaps(boxes[a]))
                            continue;
                        touched = true;
                        Assert.GreaterOrEqual(openness[a], 1f,
                            (arms[a] ? "entry" : "exit") + " arm not up (" + openness[a] + ") under truck " + t + " (" + yard.TruckState(t) + ") at " + tick * Step + " s");
                    }

                    if (touched)
                        crossings[a]++;
                }
            }

            for (var a = 0; a < 2; a++)
            {
                var what = arms[a] ? "entry" : "exit";
                Assert.Greater(crossings[a], 0, "trucks pass the " + what + " arm");
                Assert.IsTrue(raised[a], "the " + what + " arm goes up");
                Assert.IsTrue(loweredAfter[a], "the " + what + " arm comes down again");
            }
        }

        // ----- Dock doors and the forklift -----

        [Test]
        public void DockDoor_WantsOpenForTheDockingTruckAndTheForklift()
        {
            var lead = FacilityDockDoor.OpenLeadSeconds;
            Assert.Greater(lead, FacilityDockDoor.RollSeconds, "up before the truck stands at the ramp");
            Assert.IsFalse(FacilityDockDoor.WantsOpen(FacilityDockState.Free, 0f, FacilityForkliftState.Idle));
            Assert.IsFalse(FacilityDockDoor.WantsOpen(FacilityDockState.Arriving, lead + 1f, FacilityForkliftState.Idle), "the truck is still far");
            Assert.IsTrue(FacilityDockDoor.WantsOpen(FacilityDockState.Arriving, lead, FacilityForkliftState.Idle), "the truck backs on");
            Assert.IsTrue(FacilityDockDoor.WantsOpen(FacilityDockState.Docked, 0f, FacilityForkliftState.Idle));
            Assert.IsFalse(FacilityDockDoor.WantsOpen(FacilityDockState.Departing, 0f, FacilityForkliftState.Idle), "rolls down after the truck");
            Assert.IsTrue(FacilityDockDoor.WantsOpen(FacilityDockState.Departing, 0f, FacilityForkliftState.Returning), "not on the forklift");
            Assert.IsTrue(FacilityDockDoor.WantsOpen(FacilityDockState.Free, 0f, FacilityForkliftState.Returning));
            Assert.IsFalse(FacilityDockDoor.WantsOpen(null, 0));

            var shut = FacilityDockDoor.DoorBlockHeight(0f);
            Assert.AreEqual(FacilityStructureModels.DoorHeight - FacilityStructureModels.DockHeight, shut, 1e-5f, "shut it fills the opening");
            Assert.AreEqual(FacilityDockDoor.RolledHeight, FacilityDockDoor.DoorBlockHeight(1f), 1e-5f);
            Assert.AreEqual(1f, FacilityDockDoor.Step(0.2f, true, FacilityDockDoor.RollSeconds));
            Assert.AreEqual(0f, FacilityDockDoor.Step(0.2f, false, FacilityDockDoor.RollSeconds));
        }

        [TestCaseSource(nameof(Yards))]
        public void DockDoors_AreFullyUpWheneverTheForkliftDrivesThrough_AndAtEveryDockedTruck(int ramps, int variant)
        {
            var yard = new FacilityTruckYard(TimingsFor(variant), new Numbered(), ramps);
            var openness = new float[ramps];
            var opened = new bool[ramps];
            var closedAfter = new bool[ramps];
            for (var tick = 0; tick < Ticks; tick++)
            {
                for (var r = 0; r < ramps; r++)
                    openness[r] = FacilityDockDoor.Step(openness[r], FacilityDockDoor.WantsOpen(yard, r), Step);
                yard.Step(Step);

                for (var r = 0; r < ramps; r++)
                {
                    var forklift = yard.RampForklift(r).State;
                    var through = forklift == FacilityForkliftState.ToTruck
                        || forklift == FacilityForkliftState.Dropping
                        || forklift == FacilityForkliftState.Returning;
                    var at = tick * Step + " s";
                    if (through)
                        Assert.GreaterOrEqual(openness[r], 1f, "ramp " + r + " door not up for the forklift (" + forklift + ") at " + at);
                    if (yard.RampState(r) == FacilityDockState.Docked)
                        Assert.GreaterOrEqual(openness[r], 1f, "ramp " + r + " door not up at the docked truck at " + at);
                    if (openness[r] >= 1f)
                        opened[r] = true;
                    else if (opened[r] && openness[r] <= 0f)
                        closedAfter[r] = true;
                }
            }

            for (var r = 0; r < ramps; r++)
            {
                Assert.IsTrue(opened[r], "ramp " + r + " door rolls up");
                Assert.IsTrue(closedAfter[r], "ramp " + r + " door rolls down again");
            }
        }

        /// <summary>The ground the forklift covers between its pickup and drop points, forks included, in yard space.</summary>
        static FacilityYardBox ForkliftCorridor(FacilityYardRoutes routes, int ramp)
        {
            var pickup = routes.ToYard(routes.ForkliftPickup(ramp));
            var drop = routes.ToYard(routes.ForkliftDrop(ramp));
            // The model faces south (world −Z): its back 1.35 m behind the root, the fork tips 1.72 m ahead of it.
            var north = Mathf.Min(pickup.y, drop.y) - 1.35f;
            var south = Mathf.Max(pickup.y, drop.y) + 1.72f;
            return FacilityYardBox.Rect(new Vector2(pickup.x - 0.65f, north), new Vector2(pickup.x + 0.65f, south));
        }

        [Test]
        public void ForkliftPath_PassesThroughItsDoorOpening_AndStaysClearOfTheWorkers()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            var c = routes.Layout.CellSize;
            var loops = new FacilityWorkerLoop[FacilityYardDecor.LoopCount];
            for (var l = 0; l < loops.Length; l++)
                loops[l] = new FacilityWorkerLoop(FacilityYardDecor.WorkerLoop(l));

            for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
            {
                var rect = FacilityV3Layout.Ramp(r + 1);
                var doorX = (rect.X + rect.W * 0.5f) * c;
                var face = rect.Y * c;
                var pickup = routes.ToYard(routes.ForkliftPickup(r));
                var drop = routes.ToYard(routes.ForkliftDrop(r));
                Assert.Less(pickup.y, face, "ramp " + r + ": the forklift picks up inside the building");
                Assert.Greater(drop.y, face, "ramp " + r + ": and drops at the truck, out through the door");
                var halfDoor = FacilityStructureModels.DoorWidth(rect.W * c) * 0.5f;
                Assert.LessOrEqual(Mathf.Abs(pickup.x - doorX) + 0.65f, halfDoor, "ramp " + r + ": the forklift fits through its door");
                Assert.AreEqual(pickup.x, drop.x, 1e-4f, "ramp " + r + ": straight through the door");

                var corridor = ForkliftCorridor(routes, r);
                for (var l = 0; l < loops.Length; l++)
                {
                    for (var d = 0f; d < loops[l].Length; d += 0.25f)
                    {
                        loops[l].Sample(d, out var position, out _);
                        var walker = new FacilityYardBox(position, Vector2.right, FacilityYardDecor.WorkerHalfSize, FacilityYardDecor.WorkerHalfSize);
                        Assert.IsFalse(corridor.Overlaps(walker), "ramp " + r + " forklift meets loop " + l + " at " + position);
                    }
                }
            }
        }

        [Test]
        public void Walkers_SharingALoop_NeverMeet_AndThePoolCoversTheVisibleMaximum()
        {
            Assert.AreEqual(FacilityWorkers.MaxVisible, FacilityYardDecor.WorkerCount, "one walker per visible place");
            var loops = new FacilityWorkerLoop[FacilityYardDecor.LoopCount];
            for (var l = 0; l < loops.Length; l++)
                loops[l] = new FacilityWorkerLoop(FacilityYardDecor.WorkerLoop(l));

            for (var t = 0f; t < 120f; t += 0.25f)
            {
                for (var a = 0; a < FacilityYardDecor.WorkerCount; a++)
                {
                    for (var b = a + 1; b < FacilityYardDecor.WorkerCount; b++)
                    {
                        if (FacilityYardDecor.WorkerLoopOf(a) != FacilityYardDecor.WorkerLoopOf(b))
                            continue;
                        var loop = loops[FacilityYardDecor.WorkerLoopOf(a)];
                        loop.Sample(FacilityYardDecor.WorkerPhase(a) * loop.Length + t * FacilityYardDecor.WorkerSpeed, out var pa, out _);
                        loop.Sample(FacilityYardDecor.WorkerPhase(b) * loop.Length + t * FacilityYardDecor.WorkerSpeed, out var pb, out _);
                        Assert.Greater(Vector2.Distance(pa, pb), 1.5f, "walkers " + a + " and " + b + " meet at " + t + " s");
                    }
                }
            }
        }

        [Test]
        public void VisibleWalkers_FollowTheHiredCount_CappedForPerformance()
        {
            Assert.AreEqual(0, FacilityWorkers.VisibleFor(-3));
            Assert.AreEqual(0, FacilityWorkers.VisibleFor(0));
            Assert.AreEqual(2, FacilityWorkers.VisibleFor(2));
            Assert.AreEqual(FacilityWorkers.MaxVisible, FacilityWorkers.VisibleFor(FacilityWorkers.MaxVisible));
            Assert.AreEqual(FacilityWorkers.MaxVisible, FacilityWorkers.VisibleFor(16), "16 hired still shows the cap");
            Assert.LessOrEqual(FacilityWorkers.MaxVisible, 8, "at most 8 walkers (mobile performance)");
        }
    }
}
