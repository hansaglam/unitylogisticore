using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    public class FacilityTruckYardTests
    {
        const float Epsilon = 0.0001f;

        // Binary-exact durations, so steps can land right on the boundaries.
        // Load = 2 pallets * (0.5 + 1 + 0.5) + 1 trip back = 5 s.
        static FacilityLoopTimings ExactTimings(int pallets = 2)
        {
            return new FacilityLoopTimings(
                freeSeconds: 1f,
                arriveSeconds: 2f,
                departSeconds: 3f,
                palletsPerTruck: pallets,
                pickSeconds: 0.5f,
                carrySeconds: 1f,
                dropSeconds: 0.5f,
                arrivalGapSeconds: 1f,
                moveUpSeconds: 0.5f,
                queueToDockSeconds: 1.5f);
        }

        /// <summary>Hands out a new contract each call, so every truck carries its own id.</summary>
        sealed class Numbered : IFacilityShipmentSource
        {
            public int Calls;

            public FacilityShipment Next()
            {
                Calls++;
                return new FacilityShipment("C" + Calls, "cargo.general", "Ankara", "ankara", 10, isDemo: false);
            }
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

        sealed class SameContract : IFacilityShipmentSource
        {
            readonly FacilityShipment _shipment = new FacilityShipment("only", "cargo.general", "Bursa", "bursa", 5, isDemo: false);

            public FacilityShipment Next()
            {
                return _shipment;
            }
        }

        static void Run(FacilityTruckYard yard, float seconds, float step = 0.05f)
        {
            var steps = (int)Math.Round(seconds / step);
            for (var i = 0; i < steps; i++)
                yard.Step(step);
        }

        static int TrucksAtRamps(FacilityTruckYard yard)
        {
            var count = 0;
            for (var r = 0; r < FacilityTruckYard.MaxRamps; r++)
            {
                if (yard.RampTruck(r) >= 0)
                    count++;
            }

            return count;
        }

        static int ActiveTrucks(FacilityTruckYard yard)
        {
            var count = 0;
            for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
            {
                if (yard.IsTruckActive(t))
                    count++;
            }

            return count;
        }

        [Test]
        public void Timings_RejectInvalidValuesAndKeepTheOldDefaults()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 1f, 1f, 1, 1f, 1f, 1f, 0f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 1f, 1f, 1, 1f, 1f, 1f, 1f, float.NaN, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 1f, 1f, 1, 1f, 1f, 1f, 1f, 1f, -1f));
            var old = new FacilityLoopTimings(1f, 2f, 3f, 2, 0.5f, 1f, 0.5f);
            Assert.AreEqual(FacilityLoopTimings.DefaultArrivalGapSeconds, old.ArrivalGapSeconds);
            Assert.AreEqual(FacilityLoopTimings.DefaultMoveUpSeconds, old.MoveUpSeconds);
            Assert.AreEqual(FacilityLoopTimings.DefaultQueueToDockSeconds, old.QueueToDockSeconds);
            Assert.Throws<ArgumentNullException>(() => new FacilityTruckYard(null, new FakeFacilityContract()));
            Assert.Throws<ArgumentNullException>(() => new FacilityTruckYard(ExactTimings(), null));
        }

        [Test]
        public void Yard_StartsEmptyWithTwoRamps()
        {
            var yard = new FacilityTruckYard(ExactTimings(), new FakeFacilityContract());

            Assert.AreEqual(FacilityTruckYard.DefaultRamps, yard.RampCount);
            Assert.AreEqual(yard.RampCount, yard.QueueSlotCount);
            Assert.AreEqual(0, yard.QueueCount);
            Assert.AreEqual(FacilityDockState.Free, yard.DockState);
            Assert.IsNull(yard.ActiveShipment);
            Assert.AreEqual(-1, yard.FocusTruck);
            Assert.AreEqual(0, ActiveTrucks(yard));
            Assert.AreEqual(FacilityForkliftState.Idle, yard.Forklift.State);
        }

        [Test]
        public void RampCount_IsClampedToOneToFive()
        {
            var yard = new FacilityTruckYard(ExactTimings(), new FakeFacilityContract(), 9);
            Assert.AreEqual(FacilityTruckYard.MaxRamps, yard.RampCount);
            yard.SetRampCount(0);
            Assert.AreEqual(1, yard.RampCount);
            yard.SetRampCount(3);
            Assert.AreEqual(3, yard.RampCount);
            Assert.AreEqual(3, yard.QueueSlotCount);
        }

        [Test]
        public void FirstTrucks_GoStraightToTheRampsInOrder()
        {
            var yard = new FacilityTruckYard(ExactTimings(), new Numbered());

            yard.Step(0.75f);
            Assert.AreEqual(0, ActiveTrucks(yard), "the first ramp is free for FreeSeconds first");

            yard.Step(0.25f);
            Assert.AreEqual(FacilityDockState.Arriving, yard.RampState(0));
            Assert.AreEqual(FacilityDockState.Free, yard.RampState(1));
            Assert.AreEqual("C1", yard.RampShipment(0).ContractId);
            Assert.AreEqual(-1, yard.TruckFromSlot(yard.RampTruck(0)), "from the gate");
            Assert.AreEqual(yard.RampTruck(0), yard.FocusTruck);

            yard.Step(1f);
            Assert.AreEqual(FacilityDockState.Arriving, yard.RampState(1), "the next truck enters one arrival gap later");
            Assert.AreEqual("C2", yard.RampShipment(1).ContractId);
            Assert.AreEqual(0, yard.QueueCount);

            yard.Step(1f);
            Assert.AreEqual(FacilityDockState.Docked, yard.RampState(0));
            Assert.AreEqual(FacilityYardTruckState.ToQueue, yard.TruckState(yard.QueueTruck(0)), "both ramps taken: the third truck queues");
            Assert.AreEqual(0, yard.TruckSlot(yard.QueueTruck(0)));
            Assert.AreEqual(FacilityForkliftState.Picking, yard.RampForklift(0).State);
            Assert.AreEqual(FacilityForkliftState.Idle, yard.RampForklift(1).State, "each ramp has its own forklift");
        }

        [Test]
        public void Saturated_DocksOneTruckPerRampAndQueuesOnePerSlot([Values(2, 3, 4, 5)] int ramps)
        {
            // 20 pallets keep every ramp busy for minutes, so the yard fills up and stays full.
            var yard = new FacilityTruckYard(ExactTimings(20), new Numbered(), ramps);

            Run(yard, 40f);

            Assert.AreEqual(ramps, TrucksAtRamps(yard), "one truck per active ramp");
            for (var r = 0; r < ramps; r++)
                Assert.AreEqual(FacilityDockState.Docked, yard.RampState(r));
            for (var r = ramps; r < FacilityTruckYard.MaxRamps; r++)
                Assert.AreEqual(FacilityDockState.Free, yard.RampState(r), "inactive ramps stay empty");

            Assert.AreEqual(ramps, yard.QueueCount, "one waiting truck per waiting slot");
            Assert.AreEqual(ramps * 2, ActiveTrucks(yard));
            for (var p = 0; p < yard.QueueCount; p++)
            {
                var truck = yard.QueueTruck(p);
                Assert.AreEqual(FacilityYardTruckState.Queued, yard.TruckState(truck));
                Assert.AreEqual(p, yard.TruckSlot(truck), "the waiting line stands in slot order");
                Assert.AreEqual(-1, yard.TruckRamp(truck));
            }

            var calls = ((Numbered)yard.ShipmentSource).Calls;
            Run(yard, 10f);
            Assert.AreEqual(calls, ((Numbered)yard.ShipmentSource).Calls, "a full yard lets nobody in");
        }

        [Test]
        public void FreedRamp_TakesTheFirstWaitingTruckAndTheLineMovesUp([Values(2, 3, 4, 5)] int ramps)
        {
            var yard = new FacilityTruckYard(ExactTimings(), new Numbered(), ramps);
            var docked = new List<string>();
            var queued = new List<string>();
            yard.DockStateChanged += (ramp, state) =>
            {
                if (state == FacilityDockState.Arriving)
                    docked.Add(yard.RampShipment(ramp).ContractId);
            };
            yard.QueueChanged += () =>
            {
                var last = yard.QueueTruck(yard.QueueCount - 1);
                if (last >= 0 && yard.TruckState(last) == FacilityYardTruckState.ToQueue && !queued.Contains(yard.TruckShipment(last).ContractId))
                    queued.Add(yard.TruckShipment(last).ContractId);
            };

            var sawMoveUp = false;
            var maxQueue = 0;
            for (var i = 0; i < 4000; i++)
            {
                yard.Step(0.025f);
                Assert.LessOrEqual(yard.QueueCount, ramps);
                Assert.LessOrEqual(TrucksAtRamps(yard), ramps);
                maxQueue = Math.Max(maxQueue, yard.QueueCount);
                for (var p = 0; p < yard.QueueCount; p++)
                {
                    var truck = yard.QueueTruck(p);
                    Assert.GreaterOrEqual(yard.TruckSlot(truck), p, "a waiting truck never passes the one ahead");
                    if (yard.TruckState(truck) == FacilityYardTruckState.MoveUp)
                        sawMoveUp = true;
                }

                for (var r = 0; r < ramps; r++)
                {
                    var truck = yard.RampTruck(r);
                    if (truck >= 0 && yard.TruckState(truck) == FacilityYardTruckState.ToDock && yard.TruckFromSlot(truck) >= 0)
                        Assert.AreEqual(0, yard.TruckFromSlot(truck), "only the first waiting slot drives to a ramp");
                }
            }

            Assert.IsTrue(sawMoveUp, "the line moved up");
            Assert.AreEqual(ramps, maxQueue, "the line filled every slot");
            Assert.Greater(queued.Count, 0);
            Assert.Greater(yard.TrucksServed, ramps);

            // First come, first served: the queued contracts reach a ramp in the order they joined.
            var lastIndex = -1;
            for (var i = 0; i < queued.Count; i++)
            {
                var index = docked.IndexOf(queued[i]);
                if (index < 0)
                    continue;
                Assert.Greater(index, lastIndex, queued[i] + " docked out of order");
                lastIndex = index;
            }

            for (var i = 0; i < docked.Count; i++)
                Assert.AreEqual("C" + (i + 1), docked[i], "the gate's order is the dock order");
        }

        [Test]
        public void MoreRamps_ServeMoreTrucks()
        {
            var served = new int[FacilityTruckYard.MaxRamps + 1];
            for (var ramps = 2; ramps <= FacilityTruckYard.MaxRamps; ramps++)
            {
                var yard = new FacilityTruckYard(ExactTimings(4), new Numbered(), ramps);
                Run(yard, 120f);
                served[ramps] = yard.TrucksServed;
                if (ramps > 2)
                    Assert.Greater(served[ramps], served[ramps - 1], ramps + " ramps");
            }
        }

        [Test]
        public void AddingARamp_LetsTheFirstWaitingTruckDockThere()
        {
            var yard = new FacilityTruckYard(ExactTimings(20), new Numbered(), 2);
            Run(yard, 20f);
            Assert.AreEqual(2, yard.QueueCount);
            var head = yard.QueueTruck(0);

            yard.SetRampCount(3);
            yard.Step(0.01f);
            Assert.AreEqual(head, yard.RampTruck(2));
            Assert.AreEqual(FacilityYardTruckState.ToDock, yard.TruckState(head));
            Assert.AreEqual(0, yard.TruckFromSlot(head));
            Assert.AreEqual(FacilityYardTruckState.MoveUp, yard.TruckState(yard.QueueTruck(0)));
            Assert.AreEqual(0, yard.TruckSlot(yard.QueueTruck(0)));
            Assert.AreEqual(2, yard.QueueCount, "the freed slot takes a new truck from the gate");
            Assert.AreEqual(FacilityYardTruckState.ToQueue, yard.TruckState(yard.QueueTruck(1)));
            Assert.AreEqual(1, yard.TruckSlot(yard.QueueTruck(1)));
        }

        [Test]
        public void Focus_StaysOnOneTruckUntilItLeaves()
        {
            var yard = new FacilityTruckYard(ExactTimings(), new Numbered(), 2);
            yard.Step(1f);
            var first = yard.FocusTruck;
            Assert.AreEqual(yard.RampTruck(0), first);

            var departedFirst = false;
            yard.TruckDeparted += shipment => departedFirst |= shipment.ContractId == "C1";
            float previous = 0f;
            while (!departedFirst)
            {
                yard.Step(0.05f);
                if (departedFirst)
                    break;
                Assert.AreEqual(first, yard.FocusTruck, "focus does not jump to the other ramp");
                Assert.AreEqual("C1", yard.ActiveShipment.ContractId);
                Assert.GreaterOrEqual(yard.LoadProgress, previous, "load progress never falls during a visit");
                previous = yard.LoadProgress;
            }

            Assert.AreEqual(yard.RampTruck(1), yard.FocusTruck, "focus moves to the truck at the other ramp");
            Assert.AreEqual("C2", yard.ActiveShipment.ContractId);
        }

        [Test]
        public void Step_LandsTransitionsExactlyWhateverTheStepSize()
        {
            var coarse = new FacilityTruckYard(ExactTimings(), new Numbered(), 3);
            var fine = new FacilityTruckYard(ExactTimings(), new Numbered(), 3);

            for (var second = 0; second < 60; second++)
            {
                coarse.Step(1f);
                for (var i = 0; i < 8; i++)
                    fine.Step(0.125f);

                Assert.AreEqual(fine.TrucksServed, coarse.TrucksServed, "served at " + second);
                Assert.AreEqual(fine.QueueCount, coarse.QueueCount, "queue at " + second);
                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                {
                    Assert.AreEqual(fine.TruckState(t), coarse.TruckState(t), "truck " + t + " at " + second);
                    Assert.AreEqual(fine.TruckSlot(t), coarse.TruckSlot(t));
                    Assert.AreEqual(fine.TruckRamp(t), coarse.TruckRamp(t));
                    Assert.AreEqual(fine.TruckStateProgress(t), coarse.TruckStateProgress(t), 0.001f);
                }
            }
        }

        [Test]
        public void Step_IgnoresInvalidDeltasAndCapsLongOnes()
        {
            var yard = new FacilityTruckYard(ExactTimings(), new Numbered());
            yard.Step(0f);
            yard.Step(-1f);
            yard.Step(float.NaN);
            Assert.AreEqual(0, ActiveTrucks(yard));

            var capped = new FacilityTruckYard(ExactTimings(), new Numbered());
            var reference = new FacilityTruckYard(ExactTimings(), new Numbered());
            capped.Step(1000f);
            reference.Step(FacilityTruckYard.MaxStepSeconds);
            Assert.AreEqual(reference.TrucksServed, capped.TrucksServed);
            Assert.AreEqual(reference.QueueCount, capped.QueueCount);
        }

        [Test]
        public void Yard_WaitsWhileTheSourceHasNoShipment()
        {
            var source = new NoShipments();
            var yard = new FacilityTruckYard(ExactTimings(), source);
            yard.Step(3.5f);
            Assert.AreEqual(0, ActiveTrucks(yard));
            Assert.AreEqual(3, source.Calls, "asks again after every arrival gap");

            yard.SetShipmentSource(new FakeFacilityContract());
            yard.Step(1f);
            Assert.AreEqual(FacilityDockState.Arriving, yard.RampState(0));
            Assert.IsTrue(yard.ActiveShipment.IsDemo);
            Assert.Throws<ArgumentNullException>(() => yard.SetShipmentSource(null));
        }

        [Test]
        public void AContract_NeverHasTwoTrucksOnSite()
        {
            var yard = new FacilityTruckYard(ExactTimings(), new SameContract(), 3);
            for (var i = 0; i < 2000; i++)
            {
                yard.Step(0.05f);
                Assert.LessOrEqual(ActiveTrucks(yard), 1);
            }

            Assert.Greater(yard.TrucksServed, 1);
        }

        [Test]
        public void DemoShipments_MayRepeatOnSite()
        {
            var yard = new FacilityTruckYard(ExactTimings(20), new FakeFacilityContract(), 5);
            Run(yard, 40f);
            Assert.AreEqual(10, ActiveTrucks(yard), "the 4 demo shipments fill all 10 places");
        }

        [Test]
        public void LoadCompletedAndDepartedFireOncePerTruck()
        {
            var yard = new FacilityTruckYard(ExactTimings(), new Numbered(), 2);
            var loaded = new List<string>();
            var departed = new List<string>();
            yard.LoadCompleted += s => loaded.Add(s.ContractId);
            yard.TruckDeparted += s => departed.Add(s.ContractId);

            Run(yard, 60f);

            Assert.AreEqual(yard.TrucksServed, departed.Count);
            CollectionAssert.AllItemsAreUnique(departed);
            CollectionAssert.AllItemsAreUnique(loaded);
            for (var i = 0; i < departed.Count; i++)
                Assert.Contains(departed[i], loaded);
        }

        [Test]
        public void Step_DoesNotAllocate()
        {
            var yard = new FacilityTruckYard(ExactTimings(), new FakeFacilityContract(), 5);
            var changes = 0;
            yard.DockStateChanged += (ramp, state) => changes++;
            yard.QueueChanged += () => changes++;
            Run(yard, 30f);

            Assert.That(() =>
            {
                for (var i = 0; i < 2000; i++)
                    yard.Step(0.05f);
            }, Is.Not.AllocatingGCMemory());
            Assert.Greater(changes, 0);
        }

        [Test]
        public void OneRamp_KeepsTheSingleTruckSequenceTheHudFollows()
        {
            // The timeline of FacilityHudAdapterTests: free, arriving, docked, departing, free again.
            var timings = FacilityLoopTimings.Default;
            var yard = new FacilityTruckYard(timings, new FakeFacilityContract(), 1);
            Assert.AreEqual(FacilityDockState.Free, yard.DockState);
            yard.Step(timings.FreeSeconds + 0.5f);
            Assert.AreEqual(FacilityDockState.Arriving, yard.DockState);
            Assert.AreEqual("DEMO-0001", yard.ActiveShipment.ContractId);
            yard.Step(timings.ArriveSeconds);
            Assert.AreEqual(FacilityDockState.Docked, yard.DockState);
            yard.Step(timings.LoadSeconds * 0.5f);
            Assert.Greater(yard.LoadProgress, 0f);
            Assert.Less(yard.LoadProgress, 1f);
            yard.Step(timings.LoadSeconds * 0.5f);
            Assert.AreEqual(FacilityDockState.Departing, yard.DockState);
            Assert.AreEqual(1f, yard.LoadProgress);
            Assert.AreEqual(1, yard.QueueCount, "the next truck waits meanwhile");
            yard.Step(timings.DepartSeconds);
            Assert.AreEqual(FacilityDockState.Free, yard.DockState, "the ramp rests before the waiting truck comes");
            Assert.AreEqual(0f, yard.LoadProgress);
            Assert.IsNull(yard.ActiveShipment);

            // One cycle after the first arrival, the next demo shipment is arriving from the waiting slot.
            var fresh = new FacilityTruckYard(timings, new FakeFacilityContract(), 1);
            var contract = new FakeFacilityContract();
            fresh.Step(timings.FreeSeconds + 0.5f);
            for (var s = 0; s < 4; s++)
            {
                Assert.AreEqual(FacilityDockState.Arriving, fresh.DockState, "cycle " + s);
                Assert.AreEqual(contract.Next().ContractId, fresh.ActiveShipment.ContractId, "cycle " + s);
                fresh.Step(timings.CycleSeconds);
            }
        }

        [Test]
        public void TwoRamps_FillBothRampsThenBothWaitingSlots()
        {
            // The timeline of FacilityTruckLoopDriverTests.Driver_ShowsTheWaitingLineAndOneTruckPerRamp.
            var timings = FacilityLoopTimings.Default;
            var yard = new FacilityTruckYard(timings, new FakeFacilityContract());
            var guard = 0;
            while (yard.QueueCount < yard.RampCount && guard++ < 2000)
                yard.Step(0.25f);
            yard.Step(timings.ArriveSeconds);

            int docked = 0, queued = 0, active = 0;
            for (var i = 0; i < FacilityTruckYard.MaxTrucks; i++)
            {
                if (yard.IsTruckActive(i))
                    active++;
                if (yard.TruckState(i) == FacilityYardTruckState.Docked)
                    docked++;
                if (yard.TruckState(i) == FacilityYardTruckState.Queued)
                    queued++;
            }

            Assert.AreEqual(4, active);
            Assert.AreEqual(2, docked);
            Assert.AreEqual(2, queued);
        }
    }
}