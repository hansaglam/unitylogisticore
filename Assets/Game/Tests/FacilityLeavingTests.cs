using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// A loaded truck leaves in order (2 January 2027): the last trip is over, the door comes down behind it, the headlights
    /// come on, and only then it pulls out. Waiting and loading trucks stand in the dark.
    /// </summary>
    public class FacilityLeavingTests
    {
        const float Step = 1f / 60f;

        static FacilityLoopTimings Timings(float ready)
        {
            return new FacilityLoopTimings(1f, 2, 0.5f, 1f, 0.5f, 1f, 12f, 6f, readySeconds: ready);
        }

        [Test]
        public void ALoadedTruck_WaitsForTheForkliftAndTheDoor_ThenLeavesWithItsLightsOn()
        {
            var ready = FacilityTruckLoopDriver.ReadySecondsFor(1f);
            var yard = new FacilityTruckYard(Timings(ready), new FakeFacilityContract(), 1);
            var openness = 0f;
            var stood = 0f;
            var lit = 0f;
            var left = 0;
            var before = FacilityDockState.Free;
            for (var tick = 0; tick < 60 * 120 && left < 3; tick++)
            {
                openness = FacilityDockDoor.Step(openness, FacilityDockDoor.WantsOpen(yard, 0), Step);
                yard.Step(Step);
                var truck = yard.RampTruck(0);
                var state = yard.RampState(0);
                if (state == FacilityDockState.Docked && yard.IsTruckLoaded(truck))
                {
                    stood += Step;
                    lit += yard.TruckLightsOn(truck) ? Step : 0f;
                }
                else if (state == FacilityDockState.Docked)
                {
                    Assert.IsFalse(yard.TruckLightsOn(truck), "dark while it is loaded");
                }

                if (state == FacilityDockState.Departing && before == FacilityDockState.Docked)
                {
                    Assert.AreEqual(FacilityForkliftState.Idle, yard.RampForklift(0).State, "the forklift is back inside");
                    Assert.LessOrEqual(openness, 0f, "the door is down");
                    // Longer only while another truck is in its way.
                    Assert.GreaterOrEqual(stood, ready - 0.05f);
                    Assert.AreEqual(stood - (ready - FacilityLoopTimings.LightsBeforeLeaving), lit, 0.05f, "the lights come on just before");
                    Assert.IsTrue(yard.TruckLightsOn(truck), "and stay on for the drive");
                    left++;
                    stood = lit = 0f;
                }

                before = state;
            }

            Assert.AreEqual(3, left);
        }

        [TestCase(2)]
        [TestCase(5)]
        public void NothingSetsOff_IntoTheWayOfATruckThatGetsReady(int ramps)
        {
            var ready = FacilityTruckLoopDriver.ReadySecondsFor(1f);
            var yard = new FacilityTruckYard(Timings(ready), new FakeFacilityContract(), ramps);
            var states = new FacilityYardTruckState[FacilityTruckYard.MaxTrucks];
            var since = new float[FacilityTruckYard.MaxTrucks];
            var left = 0;
            for (var tick = 0; tick < 60 * 240; tick++)
            {
                var getsReady = false;
                for (var t = 0; t < states.Length; t++)
                    getsReady |= since[t] > Step && since[t] < ready - 2f * Step;
                yard.Step(Step);
                for (var t = 0; t < states.Length; t++)
                {
                    var now = yard.TruckState(t);
                    var moves = now == FacilityYardTruckState.ToQueue || now == FacilityYardTruckState.ToDock;
                    Assert.IsFalse(getsReady && moves && now != states[t], "truck " + t + " at " + tick * Step + " s");
                    left += now == FacilityYardTruckState.Departing && states[t] != now ? 1 : 0;
                    states[t] = now;
                    since[t] = yard.IsShutIn(t) ? since[t] + Step : 0f;
                }
            }

            Assert.Greater(left, 3, "and they all get away");
        }

        [TestCase(2)]
        [TestCase(5)]
        public void TheYard_StaysAsBusyAsBefore(int ramps)
        {
            int Left(float ready)
            {
                var d = FacilityLoopTimings.Default;
                var timings = new FacilityLoopTimings(d.FreeSeconds, d.PalletsPerTruck, d.PickSeconds, d.CarrySeconds, d.DropSeconds, d.ArrivalGapSeconds, d.ForwardSpeed, d.ReverseSpeed, readySeconds: ready);
                var yard = new FacilityTruckYard(timings, new FakeFacilityContract(), ramps);
                var left = 0;
                var was = new FacilityYardTruckState[FacilityTruckYard.MaxTrucks];
                for (var tick = 0; tick < 20 * 1200; tick++)
                {
                    yard.Step(0.05f);
                    for (var t = 0; t < was.Length; t++)
                    {
                        left += yard.TruckState(t) == FacilityYardTruckState.Departing && was[t] != FacilityYardTruckState.Departing ? 1 : 0;
                        was[t] = yard.TruckState(t);
                    }
                }

                return left;
            }

            var before = Left(0f);
            var now = Left(FacilityTruckLoopDriver.ReadySecondsFor(FacilityLoopTimings.Default.CarrySeconds));
            TestContext.WriteLine(ramps + " ramps, trucks that left in 20 minutes: " + before + " before, " + now + " now");
            Assert.GreaterOrEqual(now, before * 0.85f);
        }

        [Test]
        public void OneLongStep_EndsWhereManyShortOnesDo()
        {
            var ready = FacilityTruckLoopDriver.ReadySecondsFor(1f);
            var fine = new FacilityTruckYard(Timings(ready), new FakeFacilityContract(), 2);
            var coarse = new FacilityTruckYard(Timings(ready), new FakeFacilityContract(), 2);
            for (var round = 0; round < 12; round++)
            {
                for (var i = 0; i < 28; i++)
                    fine.Step(0.25f);
                coarse.Step(7f);
                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                {
                    Assert.AreEqual(coarse.TruckState(t), fine.TruckState(t), "round " + round + " truck " + t);
                    Assert.AreEqual(coarse.TruckElapsed(t), fine.TruckElapsed(t), 0.02f, "round " + round + " truck " + t);
                }
            }
        }

        [Test]
        public void WithoutAReadyTime_TheDoorStaysUpUntilTheTruckIsGone()
        {
            var yard = new FacilityTruckYard(Timings(0f), new FakeFacilityContract(), 1);
            var seen = false;
            for (var tick = 0; tick < 60 * 60; tick++)
            {
                yard.Step(Step);
                if (yard.RampState(0) != FacilityDockState.Docked)
                    continue;
                seen = true;
                Assert.IsTrue(FacilityDockDoor.WantsOpen(yard, 0));
            }

            Assert.IsTrue(seen);
        }

        [Test]
        public void AReadyTime_IsNeverNegative()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Timings(-0.1f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Timings(float.NaN));
        }
    }
}
