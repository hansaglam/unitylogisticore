using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The yard's dispatch rules on the v3.1 plot: trucks go to free ramps, wait at fixed waiting places when the ramps
    /// are busy, dock one at a time and first come first served, and leave before anything else moves. The traffic
    /// geometry (no overlaps for 2..5 ramps) is in <see cref="FacilityYardTrafficTests"/>.
    /// </summary>
    public class FacilityTruckYardTests
    {
        /// <summary>Quick timings: 2 pallets, short gaps and fast trucks, so a test sees many trucks.</summary>
        static FacilityLoopTimings Quick(int pallets = 2)
        {
            return new FacilityLoopTimings(
                freeSeconds: 1f,
                palletsPerTruck: pallets,
                pickSeconds: 0.5f,
                carrySeconds: 1f,
                dropSeconds: 0.5f,
                arrivalGapSeconds: 1f,
                forwardSpeed: 12f,
                reverseSpeed: 6f);
        }

        /// <summary>Pallets per truck that keep up to five ramps busy longer than the serial docking of the others.</summary>
        const int SaturatingPallets = 40;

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

        static bool RunUntil(FacilityTruckYard yard, Func<bool> done, float maxSeconds = 600f, float step = 0.05f)
        {
            for (var t = 0f; t < maxSeconds; t += step)
            {
                if (done())
                    return true;
                yard.Step(step);
            }

            return done();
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
        public void BeginDocked_OpensWithAPartlyLoadedTruck_AndTheNextOneMayComeAtOnce()
        {
            var source = new Numbered();
            var yard = new FacilityTruckYard(Quick(5), source);
            var raised = 0;
            yard.DockStateChanged += (ramp, state) => raised += ramp == 0 && state == FacilityDockState.Docked ? 1 : 0;
            Assert.IsTrue(yard.BeginDocked(0, 2));
            Assert.AreEqual(1, raised);
            Assert.AreEqual(FacilityDockState.Docked, yard.RampState(0));
            Assert.AreEqual(0.4f, yard.RampLoadProgress(0), 0.0001f, "2 of 5 pallets");
            Assert.AreEqual(FacilityForkliftState.Picking, yard.RampForklift(0).State, "the forklift is at the third");
            Assert.AreEqual("C1", yard.ActiveShipment.ContractId, "the card shows its shipment");
            Assert.IsFalse(yard.BeginDocked(0, 2), "the ramp is taken");
            Assert.IsFalse(yard.BeginDocked(4, 2), "ramp 5 is not active");
            Assert.AreEqual(1, source.Calls);

            yard.Step(0.05f);
            Assert.AreEqual(FacilityDockState.Arriving, yard.RampState(1), "the next truck is already on its way to ramp 2");
            Assert.IsTrue(RunUntil(yard, () => yard.TrucksServed == 3), "and the yard runs on as always");
            Assert.IsFalse(new FacilityTruckYard(Quick(), new NoShipments()).BeginDocked(0, 1), "no shipment, no truck");
        }

        [Test]
        public void Timings_RejectInvalidValues()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(0f, 2, 1f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 0, 1f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 2, float.NaN, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 2, 1f, 1f, 1f, 1f, 0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 2, 1f, 1f, 1f, 1f, 5f, float.PositiveInfinity));
            var timings = FacilityLoopTimings.Default;
            Assert.AreEqual(FacilityYardRoutes.DefaultForwardSpeed, timings.ForwardSpeed);
            Assert.AreEqual(FacilityYardRoutes.DefaultReverseSpeed, timings.ReverseSpeed);
            Assert.AreEqual(5 * (1f + 1.8f + 1f) + 4 * 1.8f, timings.LoadSeconds, 0.0001f);
        }

        [Test]
        public void Yard_StartsEmptyWithTwoRamps_AndTheFirstTruckEntersAtOnce()
        {
            var yard = new FacilityTruckYard(Quick(), new Numbered());
            Assert.AreEqual(FacilityTruckYard.DefaultRamps, yard.RampCount);
            Assert.AreEqual(0, ActiveTrucks(yard));
            Assert.AreEqual(FacilityDockState.Free, yard.DockState);

            yard.Step(0.1f);
            Assert.AreEqual(FacilityYardTruckState.ToDock, yard.TruckState(0));
            Assert.AreEqual(0, yard.TruckRamp(0));
            Assert.AreEqual(-1, yard.TruckFromSlot(0), "straight from the gate");
            Assert.AreEqual(FacilityDockState.Arriving, yard.RampState(0));
            Assert.AreEqual(1, yard.DockingCount);
        }

        [Test]
        public void RampCount_IsClampedToOneToFive()
        {
            var yard = new FacilityTruckYard(Quick(), new Numbered(), 0);
            Assert.AreEqual(1, yard.RampCount);
            yard.SetRampCount(9);
            Assert.AreEqual(FacilityTruckYard.MaxRamps, yard.RampCount);
            Assert.AreEqual(yard.RampCount, yard.QueueSlotCount, "one waiting place per ramp");
            yard.SetRampCount(-3);
            Assert.AreEqual(1, yard.RampCount);
        }

        [Test]
        public void WhenEveryRampIsTaken_TheNextWaitsAtTheWaitingPlaceNearestTheRamps_ThenDocksFromIt()
        {
            var yard = new FacilityTruckYard(Quick(6), new Numbered(), 1);
            Assert.IsTrue(RunUntil(yard, () => yard.IsTruckActive(1)));
            Assert.AreEqual(FacilityYardTruckState.ToQueue, yard.TruckState(1));
            Assert.AreEqual(0, yard.TruckSlot(1), "waiting place 1 is next to the ramps");
            Assert.AreEqual(1, yard.QueueCount);
            Assert.AreEqual(1, yard.QueueTruck(0));

            Assert.IsTrue(RunUntil(yard, () => yard.TruckState(1) == FacilityYardTruckState.ToDock));
            Assert.AreEqual(0, yard.TruckFromSlot(1));
            Assert.AreEqual(0, yard.TruckRamp(1));
            Assert.AreEqual(0, yard.QueueCount);
            Assert.AreNotEqual(FacilityYardTruckState.Docked, yard.TruckState(0), "the first truck has pulled out");
        }

        [Test]
        public void WhileOneTruckDocks_TheNextDoesNotStartDocking()
        {
            var yard = new FacilityTruckYard(Quick(), new Numbered(), 3);
            yard.Step(0.05f);
            Assert.AreEqual(FacilityYardTruckState.ToDock, yard.TruckState(0));
            while (yard.TruckState(0) == FacilityYardTruckState.ToDock)
            {
                for (var t = 1; t < FacilityTruckYard.MaxTrucks; t++)
                    Assert.AreNotEqual(FacilityYardTruckState.ToDock, yard.TruckState(t), "truck " + t);
                yard.Step(0.05f);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void Saturated_NeverDocksTwoAtOnce_AndKeepsTheLineFirstComeFirstServed(int ramps)
        {
            // Long loads keep every ramp busy, so trucks pile up at the waiting places (one per active ramp). On the v3.1
            // yard a gate-to-bay drive takes about 16 s and only one truck docks at a time, so a load must outlast the
            // docking of every other ramp: 40 pallets (about 2 minutes) saturates 2..5 ramps; 12 (35 s) left 3+ ramps
            // freeing up faster than trucks could back on, and the waiting places never filled.
            var yard = new FacilityTruckYard(Quick(SaturatingPallets), new Numbered(), ramps);
            var docked = new List<string>();
            var entered = new List<string>();
            // With 5 ramps all ten trucks are in use and a truck that leaves is reused by the next arrival in the same
            // step, so an entry is a new contract on a truck, not an inactive-to-active change.
            var lastContract = new string[FacilityTruckYard.MaxTrucks];
            var wasDocking = new bool[FacilityTruckYard.MaxTrucks];
            var maxQueue = 0;
            for (var i = 0; i < 12000; i++)
            {
                yard.Step(0.05f);
                Assert.LessOrEqual(yard.DockingCount, 1);
                Assert.LessOrEqual(yard.QueueCount, ramps);
                maxQueue = Math.Max(maxQueue, yard.QueueCount);
                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                {
                    var active = yard.IsTruckActive(t);
                    var contract = active ? yard.TruckShipment(t).ContractId : null;
                    if (active && contract != lastContract[t])
                        entered.Add(contract);
                    var docking = yard.TruckState(t) == FacilityYardTruckState.ToDock;
                    if (docking && !wasDocking[t])
                        docked.Add(yard.TruckShipment(t).ContractId);
                    lastContract[t] = contract;
                    wasDocking[t] = docking;
                }
            }

            Assert.AreEqual(ramps, maxQueue, "every waiting place gets used");
            Assert.Greater(docked.Count, ramps * 2);
            for (var i = 0; i < docked.Count; i++)
                Assert.AreEqual(entered[i], docked[i], "trucks dock in the order they came in");
        }

        [Test]
        public void ALoadedTruck_LeavesBeforeTheNextOneDocks()
        {
            var yard = new FacilityTruckYard(Quick(), new Numbered(), 1);
            Assert.IsTrue(RunUntil(yard, () => yard.IsTruckLoaded(0)));
            Assert.IsTrue(RunUntil(yard, () => yard.TruckState(0) != FacilityYardTruckState.Docked));
            Assert.AreEqual(FacilityYardTruckState.Departing, yard.TruckState(0));
            Assert.AreEqual(0, yard.DockingCount, "nobody backs in while the ramp's truck pulls out");
            Assert.AreEqual(1f, yard.RampLoadProgress(0));
        }

        [Test]
        public void AddingARamp_LetsTheFirstWaitingTruckDockThere()
        {
            var yard = new FacilityTruckYard(Quick(30), new Numbered(), 1);
            Assert.IsTrue(RunUntil(yard, () => yard.QueueCount == 1 && yard.TruckState(yard.QueueTruck(0)) == FacilityYardTruckState.Queued));
            var waiting = yard.QueueTruck(0);
            yard.SetRampCount(2);
            Assert.IsTrue(RunUntil(yard, () => yard.TruckState(waiting) == FacilityYardTruckState.ToDock, 60f));
            Assert.AreEqual(1, yard.TruckRamp(waiting));
        }

        [Test]
        public void LoadProgress_RisesPerPalletAndNeverFalls()
        {
            var yard = new FacilityTruckYard(Quick(4), new Numbered(), 1);
            Assert.IsTrue(RunUntil(yard, () => yard.RampState(0) == FacilityDockState.Docked));
            var last = 0f;
            while (yard.RampState(0) == FacilityDockState.Docked)
            {
                var progress = yard.RampLoadProgress(0);
                Assert.GreaterOrEqual(progress, last);
                Assert.LessOrEqual(progress, 1f);
                last = progress;
                yard.Step(0.05f);
            }

            Assert.AreEqual(1f, last);
            Assert.AreEqual(FacilityDockState.Departing, yard.RampState(0));
            Assert.AreEqual(1f, yard.RampLoadProgress(0));
        }

        [Test]
        public void Focus_StaysOnOneTruckUntilItLeavesItsRamp()
        {
            var yard = new FacilityTruckYard(Quick(), new Numbered(), 3);
            yard.Step(0.05f);
            var focus = yard.FocusTruck;
            Assert.AreEqual(0, focus);
            while (yard.TruckRamp(focus) >= 0)
            {
                Assert.AreEqual(focus, yard.FocusTruck);
                Assert.AreSame(yard.TruckShipment(focus), yard.ActiveShipment);
                yard.Step(0.05f);
            }

            Assert.AreNotEqual(focus, yard.FocusTruck);
        }

        [Test]
        public void Step_IgnoresInvalidDeltasAndCapsLongOnes()
        {
            var yard = new FacilityTruckYard(Quick(), new Numbered());
            yard.Step(0f);
            yard.Step(-1f);
            yard.Step(float.NaN);
            Assert.AreEqual(0, ActiveTrucks(yard));

            var capped = new FacilityTruckYard(Quick(), new Numbered());
            var reference = new FacilityTruckYard(Quick(), new Numbered());
            capped.Step(1000f);
            reference.Step(FacilityTruckYard.MaxStepSeconds);
            Assert.AreEqual(reference.TrucksServed, capped.TrucksServed);
            Assert.AreEqual(reference.QueueCount, capped.QueueCount);
        }

        [Test]
        public void Yard_WaitsWhileTheSourceHasNoShipment()
        {
            var source = new NoShipments();
            var yard = new FacilityTruckYard(Quick(), source);
            yard.Step(2.5f);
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
            var yard = new FacilityTruckYard(Quick(), new SameContract(), 3);
            for (var i = 0; i < 4000; i++)
            {
                yard.Step(0.05f);
                Assert.LessOrEqual(ActiveTrucks(yard), 1);
            }

            Assert.Greater(yard.TrucksServed, 1);
        }

        [Test]
        public void DemoShipments_MayRepeatOnSite()
        {
            var yard = new FacilityTruckYard(Quick(40), new FakeFacilityContract(), 3);
            Assert.IsTrue(RunUntil(yard, () => ActiveTrucks(yard) > new FakeFacilityContract().Count));
        }

        [Test]
        public void LoadCompletedAndDepartedFireOncePerTruck()
        {
            var yard = new FacilityTruckYard(Quick(), new Numbered(), 2);
            var loaded = new List<string>();
            var departed = new List<string>();
            yard.LoadCompleted += s => loaded.Add(s.ContractId);
            yard.TruckDeparted += s => departed.Add(s.ContractId);

            Run(yard, 300f);

            Assert.Greater(departed.Count, 2);
            Assert.AreEqual(yard.TrucksServed, departed.Count);
            CollectionAssert.AllItemsAreUnique(departed);
            CollectionAssert.AllItemsAreUnique(loaded);
            for (var i = 0; i < departed.Count; i++)
                Assert.Contains(departed[i], loaded);
        }

        [Test]
        public void RampsAreShared_AcrossTheDay()
        {
            var yard = new FacilityTruckYard(FacilityLoopTimings.Default, new Numbered(), 4);
            var used = new bool[4];
            for (var i = 0; i < 12000; i++)
            {
                yard.Step(0.05f);
                for (var r = 0; r < 4; r++)
                    used[r] |= yard.RampState(r) == FacilityDockState.Docked;
            }

            CollectionAssert.DoesNotContain(used, false, "a free ramp that waited longest takes the next truck");
        }

        [Test]
        public void Step_DoesNotAllocate()
        {
            var yard = new FacilityTruckYard(Quick(), new FakeFacilityContract(), 5);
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
    }
}
