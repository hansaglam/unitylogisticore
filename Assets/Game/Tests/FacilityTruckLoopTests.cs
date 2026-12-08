using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    public class FacilityTruckLoopTests
    {
        const float Epsilon = 0.0001f;

        // Binary-exact durations, so steps can land right on the boundaries.
        // Load = 2 pallets * (0.5 + 1 + 0.5) + 1 trip back = 5 s.
        static FacilityLoopTimings ExactTimings()
        {
            return new FacilityLoopTimings(
                freeSeconds: 1f,
                arriveSeconds: 2f,
                departSeconds: 3f,
                palletsPerTruck: 2,
                pickSeconds: 0.5f,
                carrySeconds: 1f,
                dropSeconds: 0.5f);
        }

        static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.Less(Vector3.Distance(expected, actual), Epsilon, "expected " + expected + " but was " + actual);
        }

        static FacilityTruckLoop CreateLoop()
        {
            return new FacilityTruckLoop(ExactTimings(), new FakeFacilityContract());
        }

        sealed class NoShipments : IFacilityShipmentSource
        {
            public int Calls;

            public FacilityShipment Next()
            {
                Calls++;
                return null;
            }
        }

        [Test]
        public void Timings_RejectInvalidValues()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(0f, 1f, 1f, 1, 1f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, -1f, 1f, 1, 1f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 1f, float.NaN, 1, 1f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 1f, 1f, 0, 1f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 1f, 1f, 1, float.PositiveInfinity, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 1f, 1f, 1, 1f, 0.01f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 1f, 1f, 1, 1f, 1f, 0f));
            Assert.Throws<ArgumentNullException>(() => new FacilityTruckLoop(null, new FakeFacilityContract()));
            Assert.Throws<ArgumentNullException>(() => new FacilityTruckLoop(ExactTimings(), null));
        }

        [Test]
        public void Timings_LoadCountsEveryTripAndTheReturnsBetweenPallets()
        {
            var timings = ExactTimings();

            Assert.AreEqual(5f, timings.LoadSeconds, Epsilon);
            Assert.AreEqual(1f + 2f + 5f + 3f, timings.CycleSeconds, Epsilon);
            Assert.Greater(FacilityLoopTimings.Default.CycleSeconds, 0f);
        }

        [Test]
        public void Loop_StartsFreeWithAnIdleForklift()
        {
            var loop = CreateLoop();

            Assert.AreEqual(FacilityDockState.Free, loop.DockState);
            Assert.IsNull(loop.ActiveShipment);
            Assert.AreEqual(0f, loop.LoadProgress);
            Assert.AreEqual(0, loop.LoadedUnits);
            Assert.AreEqual(0, loop.TrucksServed);
            Assert.AreEqual(FacilityForkliftState.Idle, loop.Forklift.State);
        }

        [Test]
        public void Loop_RunsTheFullCycleInOrder()
        {
            var loop = CreateLoop();
            var dock = new List<FacilityDockState>();
            var forklift = new List<FacilityForkliftState>();
            var events = new List<string>();
            loop.DockStateChanged += state => dock.Add(state);
            loop.Forklift.StateChanged += state => forklift.Add(state);
            loop.LoadCompleted += shipment => events.Add("loaded " + shipment.ContractId);
            loop.TruckDeparted += shipment => events.Add("departed " + shipment.ContractId);

            // One cycle is 11 s; stop halfway through the next free time.
            for (var i = 0; i < 115; i++)
                loop.Step(0.1f);

            CollectionAssert.AreEqual(
                new[] { FacilityDockState.Arriving, FacilityDockState.Docked, FacilityDockState.Departing, FacilityDockState.Free },
                dock);
            CollectionAssert.AreEqual(
                new[]
                {
                    FacilityForkliftState.Picking, FacilityForkliftState.ToTruck, FacilityForkliftState.Dropping, FacilityForkliftState.Returning,
                    FacilityForkliftState.Picking, FacilityForkliftState.ToTruck, FacilityForkliftState.Dropping, FacilityForkliftState.Returning,
                    FacilityForkliftState.Idle
                },
                forklift);
            CollectionAssert.AreEqual(new[] { "loaded DEMO-0001", "departed DEMO-0001" }, events);
            Assert.AreEqual(1, loop.TrucksServed);
        }

        [Test]
        public void Loop_ChangesStateAtTheConfiguredTimes()
        {
            var loop = CreateLoop();

            loop.Step(0.75f);
            Assert.AreEqual(FacilityDockState.Free, loop.DockState);
            Assert.AreEqual(0.75f, loop.StateProgress, Epsilon);
            loop.Step(0.25f);
            Assert.AreEqual(FacilityDockState.Arriving, loop.DockState);
            Assert.AreEqual(0f, loop.StateElapsed, Epsilon);
            Assert.IsNotNull(loop.ActiveShipment);

            loop.Step(1f);
            Assert.AreEqual(FacilityDockState.Arriving, loop.DockState);
            Assert.AreEqual(0.5f, loop.StateProgress, Epsilon);
            Assert.AreEqual(0f, loop.LoadProgress);
            loop.Step(1f);
            Assert.AreEqual(FacilityDockState.Docked, loop.DockState);
            Assert.AreEqual(FacilityForkliftState.Picking, loop.Forklift.State);

            // Pallet 1: pick 0.5, carry 1, drop 0.5 (progress rises to 0.5 across the drop).
            loop.Step(1.5f);
            Assert.AreEqual(FacilityForkliftState.Dropping, loop.Forklift.State);
            Assert.AreEqual(0f, loop.LoadProgress, Epsilon);
            loop.Step(0.25f);
            Assert.AreEqual(0.25f, loop.LoadProgress, Epsilon);
            loop.Step(0.25f);
            Assert.AreEqual(FacilityForkliftState.Returning, loop.Forklift.State);
            Assert.AreEqual(0.5f, loop.LoadProgress, Epsilon);

            // Back 1, pallet 2 pick 0.5, carry 1, drop 0.5: 3 s, docked 5 s in all.
            loop.Step(2.75f);
            Assert.AreEqual(FacilityDockState.Docked, loop.DockState);
            Assert.AreEqual(0.75f, loop.LoadProgress, Epsilon);
            loop.Step(0.25f);
            Assert.AreEqual(FacilityDockState.Departing, loop.DockState);
            Assert.AreEqual(1f, loop.LoadProgress);
            Assert.AreEqual(loop.ActiveShipment.CargoUnits, loop.LoadedUnits);
            Assert.AreEqual(FacilityForkliftState.Returning, loop.Forklift.State);

            loop.Step(1f);
            Assert.AreEqual(FacilityForkliftState.Idle, loop.Forklift.State, "the forklift is back during departure");
            loop.Step(1.75f);
            Assert.AreEqual(FacilityDockState.Departing, loop.DockState);
            loop.Step(0.25f);
            Assert.AreEqual(FacilityDockState.Free, loop.DockState);
            Assert.IsNull(loop.ActiveShipment);
            Assert.AreEqual(0f, loop.LoadProgress);
        }

        [Test]
        public void LoadProgress_IsMonotonicAndClampedForEveryTruck()
        {
            var loop = new FacilityTruckLoop(FacilityLoopTimings.Default, new FakeFacilityContract());
            var previous = 0f;
            var reachedFull = 0;
            loop.DockStateChanged += state =>
            {
                if (state == FacilityDockState.Arriving)
                    previous = 0f;
                if (state == FacilityDockState.Departing && loop.LoadProgress >= 1f)
                    reachedFull++;
            };

            // Three cycles and one second, short of the fourth truck's free time.
            var steps = Mathf.CeilToInt((FacilityLoopTimings.Default.CycleSeconds * 3f + 1f) / 0.05f);
            for (var i = 0; i < steps; i++)
            {
                loop.Step(0.05f);
                var progress = loop.LoadProgress;
                Assert.GreaterOrEqual(progress, 0f);
                Assert.LessOrEqual(progress, 1f);
                if (loop.DockState == FacilityDockState.Arriving || loop.DockState == FacilityDockState.Free)
                    Assert.AreEqual(0f, progress);
                if (loop.DockState == FacilityDockState.Departing)
                    Assert.AreEqual(1f, progress);
                if (loop.DockState != FacilityDockState.Free)
                {
                    Assert.GreaterOrEqual(progress, previous, "progress fell at step " + i);
                    previous = progress;
                }

                Assert.LessOrEqual(loop.LoadedUnits, loop.ActiveShipment == null ? 0 : loop.ActiveShipment.CargoUnits);
            }

            Assert.AreEqual(3, loop.TrucksServed);
            Assert.AreEqual(3, reachedFull);
        }

        [Test]
        public void Loop_RepeatsWithTheNextDemoShipment()
        {
            var contract = new FakeFacilityContract();
            var loop = new FacilityTruckLoop(ExactTimings(), contract);
            var arrived = new List<string>();
            loop.DockStateChanged += state =>
            {
                if (state == FacilityDockState.Arriving)
                    arrived.Add(loop.ActiveShipment.ContractId);
            };

            var cycles = contract.Count + 1;
            loop.Step(ExactTimings().CycleSeconds * cycles + 0.5f);

            Assert.AreEqual(cycles, loop.TrucksServed);
            Assert.AreEqual(FacilityDockState.Free, loop.DockState);
            Assert.AreEqual(cycles, arrived.Count);
            Assert.AreEqual("DEMO-0001", arrived[0]);
            Assert.AreEqual("DEMO-0002", arrived[1]);
            Assert.AreEqual("DEMO-0001", arrived[contract.Count], "the demo contract cycles");
        }

        [Test]
        public void Step_LandsTransitionsExactlyWhateverTheStepSize()
        {
            var fine = CreateLoop();
            var coarse = CreateLoop();
            var odd = CreateLoop();

            for (var i = 0; i < 8 * 37; i++)
                fine.Step(0.125f);
            for (var i = 0; i < 37; i++)
                coarse.Step(1f);
            odd.Step(30f);
            odd.Step(7f);

            foreach (var loop in new[] { coarse, odd })
            {
                Assert.AreEqual(fine.DockState, loop.DockState);
                Assert.AreEqual(fine.TrucksServed, loop.TrucksServed);
                Assert.AreEqual(fine.Forklift.State, loop.Forklift.State);
                Assert.AreEqual(fine.Forklift.PalletsDelivered, loop.Forklift.PalletsDelivered);
                Assert.AreEqual(fine.StateElapsed, loop.StateElapsed, 0.001f);
                Assert.AreEqual(fine.LoadProgress, loop.LoadProgress, 0.001f);
            }
        }

        [Test]
        public void Step_IgnoresInvalidDeltasAndCapsLongOnes()
        {
            var loop = CreateLoop();
            loop.Step(0.5f);

            loop.Step(0f);
            loop.Step(-3f);
            loop.Step(float.NaN);
            loop.Step(float.NegativeInfinity);
            Assert.AreEqual(FacilityDockState.Free, loop.DockState);
            Assert.AreEqual(0.5f, loop.StateElapsed, Epsilon);

            var capped = CreateLoop();
            capped.Step(float.PositiveInfinity);
            var reference = CreateLoop();
            reference.Step(FacilityTruckLoop.MaxStepSeconds);
            Assert.AreEqual(reference.TrucksServed, capped.TrucksServed);
            Assert.AreEqual(reference.DockState, capped.DockState);
            Assert.AreEqual(reference.StateElapsed, capped.StateElapsed, Epsilon);
        }

        [Test]
        public void Loop_StaysFreeWhileTheSourceHasNoShipment()
        {
            var source = new NoShipments();
            var loop = new FacilityTruckLoop(ExactTimings(), source);
            var changes = 0;
            loop.DockStateChanged += _ => changes++;

            loop.Step(3.5f);

            Assert.AreEqual(FacilityDockState.Free, loop.DockState);
            Assert.AreEqual(0, changes);
            Assert.AreEqual(3, source.Calls, "asks again after every free time");
            Assert.AreEqual(0.5f, loop.StateElapsed, Epsilon);

            loop.SetShipmentSource(new FakeFacilityContract());
            loop.Step(0.5f);
            Assert.AreEqual(FacilityDockState.Arriving, loop.DockState);
            Assert.IsTrue(loop.ActiveShipment.IsDemo);
            Assert.Throws<ArgumentNullException>(() => loop.SetShipmentSource(null));
        }

        [Test]
        public void Step_DoesNotAllocate()
        {
            var loop = new FacilityTruckLoop(FacilityLoopTimings.Default, new FakeFacilityContract());
            var changes = 0;
            loop.DockStateChanged += _ => changes++;
            loop.Forklift.StateChanged += _ => changes++;
            loop.LoadCompleted += _ => changes++;
            loop.TruckDeparted += _ => changes++;

            // Warm up every code path once (JIT, first event invocations).
            for (var i = 0; i < 2000; i++)
                loop.Step(0.05f);

            Assert.That(() =>
            {
                for (var i = 0; i < 2000; i++)
                {
                    loop.Step(0.05f);
                    var progress = loop.LoadProgress + loop.StateProgress + loop.LoadedUnits;
                    if (progress < 0f)
                        changes--;
                }
            }, Is.Not.AllocatingGCMemory());
            Assert.Greater(changes, 0);
        }

        [Test]
        public void Forklift_RejectsLoadingWhileBusy()
        {
            var forklift = new FacilityForklift(ExactTimings());

            Assert.Throws<ArgumentOutOfRangeException>(() => forklift.BeginLoading(0));
            forklift.BeginLoading(1);
            Assert.AreEqual(FacilityForkliftState.Picking, forklift.State);
            Assert.AreEqual(0, forklift.PalletsRemaining);
            Assert.Throws<InvalidOperationException>(() => forklift.BeginLoading(1));
        }

        [Test]
        public void Forklift_PoseMovesBetweenPickupAndDropWithTheForks()
        {
            var pickup = new Vector3(-4f, 1.2f, 4f);
            var drop = new Vector3(-4f, 1.2f, -0.6f);

            FacilityForklift.Pose(FacilityForkliftState.Idle, 0.7f, pickup, drop, out var position, out var lift);
            AssertNear(pickup, position);
            Assert.AreEqual(0f, lift);

            FacilityForklift.Pose(FacilityForkliftState.Picking, 0.5f, pickup, drop, out position, out lift);
            AssertNear(pickup, position);
            Assert.AreEqual(0.5f, lift, Epsilon);

            FacilityForklift.Pose(FacilityForkliftState.ToTruck, 0f, pickup, drop, out position, out lift);
            AssertNear(pickup, position);
            Assert.AreEqual(1f, lift);
            FacilityForklift.Pose(FacilityForkliftState.ToTruck, 0.5f, pickup, drop, out position, out _);
            Assert.AreEqual(1.7f, position.z, Epsilon);
            FacilityForklift.Pose(FacilityForkliftState.ToTruck, 2f, pickup, drop, out position, out _);
            AssertNear(drop, position);

            FacilityForklift.Pose(FacilityForkliftState.Dropping, 1f, pickup, drop, out position, out lift);
            AssertNear(drop, position);
            Assert.AreEqual(0f, lift, Epsilon);

            FacilityForklift.Pose(FacilityForkliftState.Returning, 1f, pickup, drop, out position, out lift);
            AssertNear(pickup, position);
            Assert.AreEqual(0f, lift);

            Assert.IsFalse(FacilityForklift.IsCarryingIn(FacilityForkliftState.Idle));
            Assert.IsTrue(FacilityForklift.IsCarryingIn(FacilityForkliftState.Picking));
            Assert.IsTrue(FacilityForklift.IsCarryingIn(FacilityForkliftState.ToTruck));
            Assert.IsTrue(FacilityForklift.IsCarryingIn(FacilityForkliftState.Dropping));
            Assert.IsFalse(FacilityForklift.IsCarryingIn(FacilityForkliftState.Returning));
        }

        [Test]
        public void FakeContract_HandsOutLabelledDemoShipmentsInTurn()
        {
            var contract = new FakeFacilityContract();
            Assert.Greater(contract.Count, 1);

            var first = contract.Next();
            for (var i = 0; i < contract.Count; i++)
            {
                var shipment = i == 0 ? first : contract.Next();
                Assert.IsTrue(shipment.IsDemo);
                StringAssert.StartsWith(FakeFacilityContract.ContractIdPrefix, shipment.ContractId);
                Assert.IsFalse(string.IsNullOrEmpty(shipment.CargoKey));
                Assert.IsFalse(string.IsNullOrEmpty(shipment.DestinationLabel));
                Assert.IsFalse(string.IsNullOrEmpty(shipment.DestinationCityId), "demo trucks go to map cities");
                Assert.Greater(shipment.CargoUnits, 0);
            }

            Assert.AreSame(first, contract.Next(), "the list wraps without allocating new shipments");
        }

        [Test]
        public void Shipment_RejectsMissingData()
        {
            Assert.Throws<ArgumentException>(() => new FacilityShipment("", "cargo.general", "Ankara", 1, true));
            Assert.Throws<ArgumentException>(() => new FacilityShipment("DEMO-1", null, "Ankara", 1, true));
            Assert.Throws<ArgumentException>(() => new FacilityShipment("DEMO-1", "cargo.general", "", 1, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityShipment("DEMO-1", "cargo.general", "Ankara", 0, true));
            Assert.AreEqual(string.Empty, new FacilityShipment("DEMO-1", "cargo.general", "Ankara", 1, true).DestinationCityId);
            Assert.AreEqual("ankara", new FacilityShipment("DEMO-1", "cargo.general", "Ankara", "ankara", 1, true).DestinationCityId);
            Assert.Throws<ArgumentException>(() => new FakeFacilityContract(new FacilityShipment[0]));
            Assert.Throws<ArgumentException>(() => new FakeFacilityContract(new FacilityShipment[] { null }));
        }
    }
}
