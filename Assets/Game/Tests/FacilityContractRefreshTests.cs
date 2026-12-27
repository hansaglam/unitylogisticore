using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Facility refreshing its contracts (cadence and triggers) and not docking a contract again once its truck
    /// left (served set, reset on sign-out). Fake read-model data, no emulator.
    /// </summary>
    public class FacilityContractRefreshTests
    {
        const float Epsilon = 0.0001f;

        GameObject _driver;

        sealed class Store
        {
            public MapJobsSnapshot Snapshot;
            public string Uid = "player_1";

            public MapJobsSnapshot Read()
            {
                return Snapshot;
            }

            public string ReadUid()
            {
                return Uid;
            }
        }

        sealed class Counter
        {
            public int Calls;

            public void Refresh()
            {
                Calls++;
            }
        }

        [SetUp]
        public void SetUp()
        {
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            FacilityServedSet.Session.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            if (_driver != null)
                UnityEngine.Object.DestroyImmediate(_driver);
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            FacilityServedSet.Session.Clear();
        }

        static MapJobsItem Row(string contractId, string destination = "ankara")
        {
            return new MapJobsItem(
                contractId,
                MapJobContractStatus.Accepted,
                false,
                "istanbul",
                destination,
                "lc_dev_general_freight_v1",
                "12",
                "synthetic_units",
                "600",
                "LGC",
                2,
                "",
                MapJobDeliveryStatus.None,
                "",
                "");
        }

        static MapJobsSnapshot Ready(params MapJobsItem[] rows)
        {
            return new MapJobsSnapshot(MapJobsStatus.Ready, rows, "", MapJobCategory.Active, false);
        }

        static FacilityContractShipmentSource Source(Store store, FacilityServedSet served = null)
        {
            return new FacilityContractShipmentSource(store.Read, new FakeFacilityContract(), store.ReadUid, served ?? new FacilityServedSet());
        }

        // Refresh cadence and triggers.

        [Test]
        public void Refresh_ServesARequestOnTheNextTickAndMergesRepeats()
        {
            var counter = new Counter();
            var refresh = new FacilityContractRefresh(10f, 2f, counter.Refresh);

            refresh.Tick(0.1f);
            Assert.AreEqual(0, counter.Calls, "nothing asked yet");

            refresh.RequestSoon();
            refresh.RequestSoon();
            Assert.IsTrue(refresh.Pending);
            refresh.Tick(0.016f);
            Assert.AreEqual(1, counter.Calls, "entering refreshes at once");
            Assert.AreEqual(1, refresh.RefreshCount);
            Assert.IsFalse(refresh.Pending);
            Assert.AreEqual(0f, refresh.SecondsSinceLast);

            refresh.Tick(0.016f);
            Assert.AreEqual(1, counter.Calls, "two requests made one refresh");
        }

        [Test]
        public void Refresh_RunsPeriodicallyWithoutRequests()
        {
            var counter = new Counter();
            var refresh = new FacilityContractRefresh(10f, 2f, counter.Refresh);
            refresh.RequestSoon();
            refresh.Tick(0f);
            Assert.AreEqual(1, counter.Calls);

            for (var i = 0; i < 9; i++)
                refresh.Tick(1f);
            Assert.AreEqual(1, counter.Calls);
            refresh.Tick(1f);
            Assert.AreEqual(2, counter.Calls, "every interval");

            for (var i = 0; i < 40; i++)
                refresh.Tick(0.5f);
            Assert.AreEqual(4, counter.Calls, "20 s more is two more refreshes");

            refresh.Tick(1000f);
            Assert.AreEqual(5, counter.Calls, "a long pause refreshes once, not many times");
            refresh.Tick(0f);
            Assert.AreEqual(5, counter.Calls);
        }

        [Test]
        public void Refresh_KeepsTheMinimumGapAfterARefresh()
        {
            var counter = new Counter();
            var refresh = new FacilityContractRefresh(10f, 2f, counter.Refresh);
            refresh.RequestSoon();
            refresh.Tick(0f);

            refresh.Tick(0.5f);
            refresh.RequestSoon();
            refresh.Tick(1f);
            Assert.AreEqual(1, counter.Calls, "1.5 s after the last refresh is too soon");
            Assert.IsTrue(refresh.Pending);
            refresh.Tick(0.5f);
            Assert.AreEqual(2, counter.Calls, "served once the gap has passed");
            Assert.AreEqual(0f, refresh.SecondsSinceLast, Epsilon);
        }

        [Test]
        public void Refresh_IgnoresInvalidStepsAndRejectsBadSettings()
        {
            var counter = new Counter();
            var refresh = new FacilityContractRefresh(10f, 2f, counter.Refresh);
            refresh.RequestSoon();
            refresh.Tick(0f);

            refresh.Tick(-5f);
            refresh.Tick(float.NaN);
            refresh.Tick(float.PositiveInfinity);
            refresh.Tick(float.NegativeInfinity);
            Assert.AreEqual(0f, refresh.SecondsSinceLast);
            Assert.AreEqual(1, counter.Calls);

            Assert.Throws<ArgumentNullException>(() => new FacilityContractRefresh(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityContractRefresh(10f, 0f, counter.Refresh));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityContractRefresh(1f, 2f, counter.Refresh));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityContractRefresh(float.NaN, 2f, counter.Refresh));
            var defaults = new FacilityContractRefresh(counter.Refresh);
            Assert.AreEqual(FacilityContractRefresh.DefaultIntervalSeconds, defaults.IntervalSeconds);
            Assert.GreaterOrEqual(defaults.IntervalSeconds, 30f);
            Assert.LessOrEqual(defaults.IntervalSeconds, 60f);
        }

        [Test]
        public void Refresh_TickDoesNotAllocate()
        {
            var counter = new Counter();
            var refresh = new FacilityContractRefresh(10f, 2f, counter.Refresh);
            refresh.RequestSoon();
            refresh.Tick(0f);

            Assert.That(() =>
            {
                for (var i = 0; i < 10000; i++)
                {
                    refresh.Tick(0.05f);
                    if (i % 300 == 0)
                        refresh.RequestSoon();
                }
            }, Is.Not.AllocatingGCMemory());
            Assert.Greater(counter.Calls, 40);
        }

        // Served set.

        [Test]
        public void ServedSet_BelongsToOnePlayerAndEmptiesOnSignOut()
        {
            var served = new FacilityServedSet();
            Assert.IsFalse(served.Sync(""), "starts signed out");
            Assert.IsTrue(served.Sync("player_1"));
            served.Add("contract_a");
            served.Add("contract_a");
            served.Add("");
            served.Add(null);
            Assert.AreEqual(1, served.Count);
            Assert.IsTrue(served.Contains("contract_a"));
            Assert.IsFalse(served.Contains(null));
            Assert.IsFalse(served.Sync("player_1"), "same player keeps the set");
            Assert.AreEqual(1, served.Count);

            Assert.IsTrue(served.Sync(null), "sign-out");
            Assert.AreEqual(0, served.Count);
            Assert.AreEqual("", served.Uid);

            served.Sync("player_2");
            served.Add("contract_b");
            Assert.IsTrue(served.Sync("player_3"), "another player");
            Assert.IsFalse(served.Contains("contract_b"));

            served.Add("contract_c");
            served.Clear();
            Assert.AreEqual(0, served.Count);
            Assert.AreEqual("", served.Uid);
        }

        [Test]
        public void ServedSet_StaysSmall()
        {
            var served = new FacilityServedSet();
            for (var i = 0; i < FacilityServedSet.MaxCount + 10; i++)
                served.Add("contract_" + i);

            Assert.LessOrEqual(served.Count, FacilityServedSet.MaxCount);
            Assert.IsTrue(served.Contains("contract_" + (FacilityServedSet.MaxCount + 9)), "the newest is kept");
        }

        // No re-dock after departure.

        [Test]
        public void Source_DoesNotDockAServedContractAgain()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a"), Row("contract_b")) };
            var source = Source(store);

            var first = source.Next();
            Assert.AreEqual("contract_a", first.ContractId);
            source.MarkServed(first);
            var second = source.Next();
            Assert.AreEqual("contract_b", second.ContractId);
            source.MarkServed(second);

            Assert.IsFalse(source.HasBackendShipment(), "both trucks left");
            Assert.IsNull(source.Next(), "nothing waits: no truck, and never a made-up one for a signed-in player");
            Assert.AreEqual(2, source.Served.Count);
            Assert.IsNull(source.Next());

            store.Snapshot = Ready(Row("contract_a"), Row("contract_b"), Row("contract_c"));
            Assert.AreEqual("contract_c", source.Next().ContractId, "a newly accepted contract still docks");
        }

        [Test]
        public void Source_ForgetsServedContractsOnSignOutOrAnotherPlayer()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a")) };
            var source = Source(store);
            source.MarkServed(source.Next());
            Assert.IsNull(source.Next());

            store.Uid = "";
            store.Snapshot = MapJobsSnapshot.Unconfigured();
            var demo = source.Next();
            Assert.IsTrue(demo.IsDemo, "signed out: demo trucks, with the HUD's Demo mark");
            Assert.AreEqual(0, source.Served.Count, "sign-out empties the served set");
            source.MarkServed(demo);
            Assert.AreEqual(0, source.Served.Count, "demo trucks are not remembered");

            store.Uid = "player_1";
            store.Snapshot = Ready(Row("contract_a"));
            Assert.AreEqual("contract_a", source.Next().ContractId, "a new sign-in starts a new session");

            source.MarkServed(source.Next());
            store.Uid = "player_2";
            Assert.AreEqual("contract_a", source.Next().ContractId, "another player's session");
            Assert.AreEqual("player_2", source.Served.Uid);
        }

        [Test]
        public void Source_KeepsTheLastReadyListWhileARefreshLoads()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a"), Row("contract_b")) };
            var source = Source(store);
            Assert.AreEqual("contract_a", source.Next().ContractId);

            store.Snapshot = MapJobsSnapshot.Loading();
            Assert.IsTrue(source.HasBackendShipment(), "a refresh in flight does not hide the contracts");
            Assert.AreEqual("contract_b", source.Next().ContractId);

            store.Snapshot = MapJobsSnapshot.Error();
            Assert.IsNull(source.Next(), "a failed read brings no made-up truck");
            store.Snapshot = MapJobsSnapshot.Loading();
            Assert.IsNull(source.Next(), "no ready list to keep any more");

            store.Snapshot = Ready(Row("contract_a"));
            source.Next();
            store.Uid = "player_2";
            store.Snapshot = MapJobsSnapshot.Loading();
            Assert.IsNull(source.Next(), "another player's load never shows the previous player's list");
        }

        [Test]
        public void Loop_DocksEachContractOnceThenStandsEmptyUntilTheNextOne()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a"), Row("contract_b", "izmir")) };
            var source = Source(store);
            // One ramp, so the trucks dock one after another.
            var loop = new FacilityTruckYard(FacilityLoopTimings.Default, source, 1);
            loop.TruckDeparted += source.MarkServed;
            var arrived = new List<string>();
            loop.DockStateChanged += (ramp, state) =>
            {
                if (state == FacilityDockState.Arriving)
                    arrived.Add(loop.RampShipment(ramp).ContractId);
            };

            // One ramp: a truck docks, loads and pulls out in well under two minutes; time for five of them.
            var steps = Mathf.CeilToInt(120f * 5f / 0.05f);
            for (var i = 0; i < steps; i++)
                loop.Step(0.05f);

            CollectionAssert.AreEqual(new[] { "contract_a", "contract_b" }, arrived, "served contracts do not dock again, and no demo truck comes");
            Assert.AreEqual(2, loop.TrucksServed);
            for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                Assert.IsFalse(loop.IsTruckActive(t) && !loop.IsVisitor(t), "none of the player's trucks is left; a visitor may be passing by");

            store.Snapshot = Ready(Row("contract_a"), Row("contract_b", "izmir"), Row("contract_c"));
            for (var i = 0; i < steps; i++)
                loop.Step(0.05f);
            CollectionAssert.AreEqual(new[] { "contract_a", "contract_b", "contract_c" }, arrived, "the next accepted contract docks, once");
        }

        [Test]
        public void Loop_StillDoesNotAllocatePerStepWithServedContracts()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a"), Row("contract_b", "bursa")) };
            var source = Source(store);
            var loop = new FacilityTruckYard(FacilityLoopTimings.Default, source);
            loop.TruckDeparted += source.MarkServed;
            var counter = new Counter();
            var refresh = new FacilityContractRefresh(10f, 2f, counter.Refresh);
            loop.TruckDeparted += _ => refresh.RequestSoon();

            for (var i = 0; i < 4000; i++)
            {
                refresh.Tick(0.05f);
                loop.Step(0.05f);
            }

            Assert.AreEqual(2, source.Served.Count);

            Assert.That(() =>
            {
                for (var i = 0; i < 4000; i++)
                {
                    refresh.Tick(0.05f);
                    loop.Step(0.05f);
                    if (source.HasBackendShipment())
                        counter.Calls = -1000;
                }
            }, Is.Not.AllocatingGCMemory());
            Assert.Greater(counter.Calls, 0);
        }

        // Driver wiring.

        [Test]
        public void Driver_RefreshesOnEnterAndAfterATruckLeavesAndMarksItServed()
        {
            _driver = new GameObject("TruckLoop");
            var driver = _driver.AddComponent<FacilityTruckLoopDriver>();
            driver.Yard.SetRampCount(1);
            var store = new Store { Snapshot = Ready(Row("contract_a", "antalya")) };
            var source = Source(store);
            driver.SetShipmentSource(source);
            var timings = driver.Yard.Timings;

            Assert.AreEqual(FacilityContractRefresh.DefaultIntervalSeconds, driver.Refresh.IntervalSeconds, Epsilon);
            driver.Tick(0.01f);
            Assert.AreEqual(0, driver.Refresh.RefreshCount, "edit mode runs no OnEnable");
            driver.RequestRefresh();
            driver.Tick(0.01f);
            Assert.AreEqual(1, driver.Refresh.RefreshCount, "entering the Facility refreshes");

            var guard = 0;
            var lastRefreshes = driver.Refresh.RefreshCount;
            while (driver.Yard.TrucksServed == 0 && guard++ < 1000)
            {
                driver.Tick(0.5f);
                if (driver.Yard.TrucksServed == 0)
                    lastRefreshes = driver.Refresh.RefreshCount;
            }

            Assert.AreEqual(1, driver.Yard.TrucksServed);
            Assert.IsTrue(source.Served.Contains("contract_a"), "the departed contract is served");
            Assert.IsTrue(driver.Refresh.Pending, "a departure asks for fresh contracts");
            var refreshesBefore = driver.Refresh.RefreshCount;
            Assert.AreEqual(lastRefreshes, refreshesBefore, "the departure itself refreshed nothing yet");

            driver.Tick(0.5f);
            Assert.AreEqual(refreshesBefore + 1, driver.Refresh.RefreshCount);
            Assert.IsFalse(driver.Refresh.Pending);

            for (guard = 0; guard < 1000; guard++)
            {
                driver.Tick(0.25f);
                Assert.AreNotEqual(FacilityDockState.Arriving, driver.DockState, "contract_a does not dock again, and no demo truck comes");
            }

            store.Snapshot = Ready(Row("contract_a", "antalya"), Row("contract_b"));
            guard = 0;
            while (driver.DockState != FacilityDockState.Arriving && guard++ < 1000)
                driver.Tick(0.25f);
            Assert.AreEqual(FacilityDockState.Arriving, driver.DockState);
            Assert.AreEqual("contract_b", driver.ActiveShipment.ContractId, "the next contract brings its truck");
        }

        [Test]
        public void Driver_DefaultSourceRemembersServedContractsForTheSession()
        {
            _driver = new GameObject("TruckLoop");
            var driver = _driver.AddComponent<FacilityTruckLoopDriver>();
            var source = driver.Yard.ShipmentSource as FacilityContractShipmentSource;
            Assert.IsNotNull(source);
            Assert.AreSame(FacilityServedSet.Session, source.Served, "survives leaving and re-entering the Facility");
        }
    }
}
