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

        sealed class TwoContracts : IFacilityShipmentSource
        {
            readonly FacilityShipment[] _shipments =
            {
                new FacilityShipment("a", "cargo.general", "Bursa", "bursa", 5, isDemo: false),
                new FacilityShipment("b", "cargo.general", "Ankara", "ankara", 5, isDemo: false)
            };

            int _next;

            public FacilityShipment Next()
            {
                return _shipments[_next++ % 2];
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

        /// <summary>
        /// A hurried ramp (25 Dec): its forklift alone works three times as fast for four seconds, however the time is cut into
        /// steps, and then at its own pace again. A ramp with nothing to load is not hurried.
        /// </summary>
        [Test]
        public void Hurry_MakesOneForkliftFasterForAWhile()
        {
            var calm = new FacilityTruckYard(Quick(40), new Numbered());
            var fast = new FacilityTruckYard(Quick(40), new Numbered());
            Assert.IsFalse(fast.Hurry(0), "nothing to load yet");
            Assert.IsFalse(fast.Hurry(-1));
            foreach (var yard in new[] { calm, fast })
            {
                Assert.IsTrue(yard.BeginDocked(0, 0));
                Assert.IsTrue(yard.BeginDocked(1, 0));
            }

            Assert.IsTrue(fast.CanHurry(0));
            Assert.IsTrue(fast.Hurry(0));
            for (var t = 0f; t < 1f; t += 0.02f)
            {
                calm.Step(0.02f);
                fast.Step(0.02f);
            }

            Assert.AreEqual(3f * calm.RampLoadProgress(0), fast.RampLoadProgress(0), 0.03f, "three times as far");
            Assert.AreEqual(calm.RampLoadProgress(1), fast.RampLoadProgress(1), 1e-4f, "the other ramp keeps its pace");

            // In one long step the four seconds end where they should: 4 × 3 seconds of work, then one second at its own pace.
            var stepped = new FacilityTruckYard(Quick(40), new Numbered());
            stepped.BeginDocked(0, 0);
            stepped.Hurry(0);
            var plain = new FacilityTruckYard(Quick(40), new Numbered());
            plain.BeginDocked(0, 0);
            for (var t = 0f; t < FacilityLoopTimings.HurrySeconds + 1f - 1e-4f; t += 0.1f)
                stepped.Step(0.1f);
            for (var t = 0f; t < FacilityLoopTimings.HurrySeconds * FacilityLoopTimings.HurryRate + 1f - 1e-3f; t += 0.1f)
                plain.Step(0.1f);
            Assert.AreEqual(plain.RampForklift(0).PalletsDelivered, stepped.RampForklift(0).PalletsDelivered);
            Assert.AreEqual(plain.RampLoadProgress(0), stepped.RampLoadProgress(0), 0.01f);
        }

        [Test]
        public void BeginDocked_LeavesABayAloneThatATruckOnItsWayCrosses()
        {
            var yard = new FacilityTruckYard(Quick(5), new Numbered(), 5);
            Assert.IsTrue(RunUntil(yard, () => yard.RampState(1) == FacilityDockState.Arriving));
            var truck = yard.RampTruck(1);
            for (var r = 2; r < 5; r++)
            {
                var crossed = FacilityYardZones.Intersects(yard.TruckMove(truck).Claim.Full, yard.Routes.ParkedClaim(FacilityYardRoutes.BayPlace(r)));
                Assert.AreEqual(!crossed, yard.BeginDocked(r, 1), "ramp " + (r + 1));
            }
        }

        [TestCase(2, 0.6f, 1f)]
        [TestCase(3, 1.05f, 2f)]
        [TestCase(4, 1.4f, 2.5f)]
        [TestCase(5, 2f, 3f)]
        public void ABiggerYard_LoadsMoreTrucksAtOnce_ButStaysCalm(int ramps, float least, float most)
        {
            var yard = new FacilityTruckYard(FacilityLoopTimings.Default, new Numbered(), ramps);
            Run(yard, 120f, 0.1f);
            var loading = 0;
            const int steps = 12000;
            for (var i = 0; i < steps; i++)
            {
                yard.Step(0.1f);
                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                {
                    if (yard.TruckState(t) == FacilityYardTruckState.Docked && !yard.IsTruckLoaded(t))
                        loading++;
                }
            }

            var average = loading / (float)steps;
            Assert.GreaterOrEqual(average, least);
            Assert.LessOrEqual(average, most);
        }

        [Test]
        public void ATruck_KeepsThePalletsItStartedWith_WhenARampIsAdded()
        {
            var yard = new FacilityTruckYard(Quick(4), new Numbered(), 2);
            Assert.IsTrue(yard.BeginDocked(0, 2));
            Assert.AreEqual(0.5f, yard.RampLoadProgress(0), 0.0001f);
            yard.SetRampCount(5);
            Assert.AreEqual(0.5f, yard.RampLoadProgress(0), 0.0001f, "the load never falls back");
            Assert.IsTrue(yard.BeginDocked(4, 0));
            var pallets = yard.Timings.PalletsFor(5);
            Assert.AreEqual(4 + 3 * FacilityLoopTimings.DefaultPalletsPerExtraRamp, pallets);
            Assert.IsTrue(RunUntil(yard, () => yard.RampForklift(4).PalletsDelivered == 1));
            Assert.AreEqual(1f / pallets, yard.RampLoadProgress(4), 0.0001f);
        }

        [Test]
        public void RemoveDemoTrucks_TakesOnlyDemoTrucksAway_WhereverTheyAre()
        {
            var yard = new FacilityTruckYard(Quick(40), new FakeFacilityContract(), 3);
            Assert.IsTrue(RunUntil(yard, () => yard.QueueCount >= 2 && ActiveTrucks(yard) >= 5));
            var real = new Numbered();
            yard.SetShipmentSource(real);
            var served = yard.TrucksServed;
            Assert.IsTrue(RunUntil(yard, () => real.Calls > 0));
            var own = 0;
            for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                own += yard.IsTruckActive(t) && !yard.TruckShipment(t).IsDemo ? 1 : 0;
            Assert.Greater(own, 0);

            Assert.Greater(yard.RemoveDemoTrucks(), 0);
            Assert.AreEqual(own, ActiveTrucks(yard), "the player's own trucks stay");
            Assert.AreEqual(0, yard.RemoveDemoTrucks());
            for (var q = 0; q < yard.QueueCount; q++)
                Assert.IsTrue(yard.IsTruckActive(yard.QueueTruck(q)), "no gap in the waiting line");
            Assert.IsTrue(RunUntil(yard, () => yard.TrucksServed >= served + 6), "the ramps, places and forklifts work on");
        }

        [Test]
        public void Timings_RejectInvalidValues()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(0f, 2, 1f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 0, 1f, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 2, float.NaN, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 2, 1f, 1f, 1f, 1f, 0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 2, 1f, 1f, 1f, 1f, 5f, float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityLoopTimings(1f, 2, 1f, 1f, 1f, 1f, 5f, 5f, -1));
            var timings = FacilityLoopTimings.Default;
            Assert.AreEqual(FacilityYardRoutes.DefaultForwardSpeed, timings.ForwardSpeed);
            Assert.AreEqual(FacilityYardRoutes.DefaultReverseSpeed, timings.ReverseSpeed);
            Assert.AreEqual(5 * (1f + 1.8f + 1f) + 4 * 1.8f, timings.LoadSeconds, 0.0001f);
            Assert.AreEqual(5, timings.PalletsFor(1));
            Assert.AreEqual(5, timings.PalletsFor(2), "the starter yard is as it was");
            Assert.AreEqual(8, timings.PalletsFor(3));
            Assert.AreEqual(14, timings.PalletsFor(5));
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

            Assert.Greater(last, 0.95f, "full, to within a step, when it sets off");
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
        public void TwoContracts_BringTwoTrucksAtMost_HoweverManyRampsThereAre()
        {
            var yard = new FacilityTruckYard(FacilityLoopTimings.Default, new TwoContracts(), 5);
            Assert.IsTrue(yard.BeginDocked(0, 2));
            Assert.IsTrue(yard.BeginDocked(2, 8));
            Assert.IsFalse(yard.BeginDocked(4, 1), "both contracts are on site");
            for (var i = 0; i < 8000; i++)
            {
                yard.Step(0.05f);
                Assert.LessOrEqual(ActiveTrucks(yard), 2);
                string seen = null;
                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                {
                    if (!yard.IsTruckActive(t))
                        continue;
                    Assert.AreNotEqual(seen, yard.TruckShipment(t).ContractId, "one truck per contract");
                    seen = yard.TruckShipment(t).ContractId;
                }
            }

            Assert.Greater(yard.TrucksServed, 2);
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
