using System;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The truck loop fed from the player's accepted contracts (fake Jobs read model data, no emulator), with the
    /// local demo contract as the fallback.
    /// </summary>
    public class FacilityContractShipmentSourceTests
    {
        const string GeneralFreight = "lc_dev_general_freight_v1";

        GameObject _driver;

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

        static MapJobsItem Row(
            string contractId,
            MapJobContractStatus status = MapJobContractStatus.Accepted,
            string origin = "istanbul",
            string destination = "ankara",
            string cargo = GeneralFreight,
            string quantity = "12",
            MapJobDeliveryStatus delivery = MapJobDeliveryStatus.None,
            bool expired = false,
            bool cold = false)
        {
            return new MapJobsItem(
                contractId,
                status,
                expired,
                origin,
                destination,
                cargo,
                quantity,
                "synthetic_units",
                "600",
                "LGC",
                2,
                delivery == MapJobDeliveryStatus.None ? "" : "delivery_" + contractId,
                delivery,
                "",
                "",
                coldChain: cold);
        }

        static MapJobsSnapshot Ready(params MapJobsItem[] rows)
        {
            return new MapJobsSnapshot(MapJobsStatus.Ready, rows, "", MapJobCategory.Active, false);
        }

        sealed class Store
        {
            public MapJobsSnapshot Snapshot;

            public MapJobsSnapshot Read()
            {
                return Snapshot;
            }
        }

        static FacilityContractShipmentSource Source(Store store)
        {
            return new FacilityContractShipmentSource(store.Read, new FakeFacilityContract());
        }

        [Test]
        public void Next_MapsAnAcceptedContractFromBackendValuesOnly()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a", destination: "izmir", quantity: "40")) };
            var source = Source(store);

            var shipment = source.Next();

            Assert.AreEqual("contract_a", shipment.ContractId);
            Assert.AreEqual(GeneralFreight, shipment.CargoKey);
            Assert.AreEqual("izmir", shipment.DestinationCityId);
            Assert.AreEqual("izmir", shipment.DestinationLabel, "the label is only a fallback; the city id is localized");
            Assert.AreEqual(40, shipment.CargoUnits);
            Assert.IsFalse(shipment.IsDemo);
            Assert.AreEqual("contract_a", source.LastContractId);
            Assert.IsTrue(source.HasBackendShipment());
            Assert.AreSame(shipment, source.Next(), "the same contract reuses its shipment");
        }

        [Test]
        public void Next_TakesContractsInTurnInTheReadModelOrder()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a"), Row("contract_b"), Row("contract_c")) };
            var source = Source(store);

            Assert.AreEqual("contract_a", source.Next().ContractId);
            Assert.AreEqual("contract_b", source.Next().ContractId);
            Assert.AreEqual("contract_c", source.Next().ContractId);
            Assert.AreEqual("contract_a", source.Next().ContractId, "wraps to the first");

            // contract_b's truck left (its delivery started): the turn moves on past it.
            store.Snapshot = Ready(
                Row("contract_a"),
                Row("contract_b", MapJobContractStatus.InProgress, delivery: MapJobDeliveryStatus.Active),
                Row("contract_c"));
            Assert.AreEqual("contract_c", source.Next().ContractId);
            Assert.AreEqual("contract_a", source.Next().ContractId);

            // The last one served disappeared from the page: start again from the top.
            store.Snapshot = Ready(Row("contract_d"), Row("contract_e"));
            Assert.AreEqual("contract_d", source.Next().ContractId);
        }

        [Test]
        public void Next_SkipsContractsThatAreNotWaitingDomesticRoadLoads()
        {
            var store = new Store
            {
                Snapshot = Ready(
                    Row("offered", MapJobContractStatus.Offered),
                    Row("expired", MapJobContractStatus.Offered, expired: true),
                    Row("in_progress", MapJobContractStatus.InProgress),
                    Row("completed", MapJobContractStatus.Completed),
                    Row("failed", MapJobContractStatus.Failed),
                    Row("unknown_status", MapJobContractStatus.Unknown),
                    Row("started", delivery: MapJobDeliveryStatus.Active),
                    Row("delivered", delivery: MapJobDeliveryStatus.Completed),
                    Row("abroad", destination: "hamburg"),
                    Row("from_abroad", origin: "rotterdam"),
                    Row("no_cargo", cargo: ""),
                    Row("no_quantity", quantity: ""),
                    Row("zero", quantity: "0"),
                    Row("negative", quantity: "-3"),
                    Row("fraction", quantity: "1.5"),
                    Row("text", quantity: "many"),
                    Row("waiting", destination: "trabzon", quantity: "7"))
            };
            var source = Source(store);

            for (var i = 0; i < 3; i++)
            {
                var shipment = source.Next();
                Assert.AreEqual("waiting", shipment.ContractId, "only the waiting domestic contract docks");
                Assert.AreEqual(7, shipment.CargoUnits);
                Assert.IsFalse(shipment.IsDemo);
            }
        }

        [Test]
        public void Next_FallsBackToTheDemoWithoutTrustedDataOrWaitingContracts()
        {
            var cases = new[]
            {
                MapJobsSnapshot.Unconfigured(),
                MapJobsSnapshot.Loading(),
                MapJobsSnapshot.Error(),
                new MapJobsSnapshot(MapJobsStatus.Empty, null, "", MapJobCategory.Available, false),
                MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[] { Row("fixture") }),
                Ready(Row("offered", MapJobContractStatus.Offered), Row("started", delivery: MapJobDeliveryStatus.Active)),
                default
            };

            for (var c = 0; c < cases.Length; c++)
            {
                var store = new Store { Snapshot = cases[c] };
                var source = Source(store);
                Assert.IsFalse(source.HasBackendShipment(), "case " + c);
                var first = source.Next();
                Assert.IsTrue(first.IsDemo, "case " + c);
                Assert.AreEqual("DEMO-0001", first.ContractId, "case " + c);
                Assert.AreEqual("DEMO-0002", source.Next().ContractId, "the demo keeps its own order, case " + c);
                Assert.AreEqual(string.Empty, source.LastContractId, "case " + c);
            }
        }

        [Test]
        public void Next_SwitchesBetweenDemoAndContractsAsTheDataChanges()
        {
            var store = new Store { Snapshot = MapJobsSnapshot.Loading() };
            var source = Source(store);

            Assert.IsTrue(source.Next().IsDemo);
            store.Snapshot = Ready(Row("contract_a"));
            Assert.AreEqual("contract_a", source.Next().ContractId);
            store.Snapshot = Ready(Row("contract_a", MapJobContractStatus.InProgress, delivery: MapJobDeliveryStatus.Active));
            Assert.IsTrue(source.Next().IsDemo, "no contract waits any more");
        }

        [Test]
        public void SignedIn_NoDemoTruckEverComes_WhateverTheReadSays()
        {
            var uid = "player";
            var store = new Store { Snapshot = MapJobsSnapshot.Loading() };
            var source = new FacilityContractShipmentSource(store.Read, new FakeFacilityContract(), () => uid, new FacilityServedSet());
            var cases = new[]
            {
                MapJobsSnapshot.Loading(),
                MapJobsSnapshot.Error(),
                new MapJobsSnapshot(MapJobsStatus.Empty, null, "", MapJobCategory.Available, false),
                Ready(Row("offered", MapJobContractStatus.Offered), Row("started", delivery: MapJobDeliveryStatus.Active))
            };
            foreach (var snapshot in cases)
            {
                store.Snapshot = snapshot;
                Assert.IsNull(source.Next(), snapshot.Status.ToString());
                Assert.IsFalse(source.UsesFallback);
            }

            store.Snapshot = Ready(Row("contract_a"));
            Assert.AreEqual("contract_a", source.Next().ContractId);
            source.MarkServed(source.Next());
            Assert.IsNull(source.Next(), "its truck left: the yard is empty, not made up");

            uid = string.Empty;
            store.Snapshot = MapJobsSnapshot.Unconfigured();
            Assert.IsTrue(source.UsesFallback);
            Assert.IsTrue(source.Next().IsDemo, "signed out: the demo again");
        }

        [Test]
        public void SigningIn_ClearsTheDemoTrucks_AndTheCardSaysThereIsNoShipment()
        {
            var uid = string.Empty;
            var store = new Store { Snapshot = MapJobsSnapshot.Unconfigured() };
            var driver = CreateDriver();
            driver.SetShipmentSource(new FacilityContractShipmentSource(store.Read, new FakeFacilityContract(), () => uid, new FacilityServedSet()));
            var adapter = new FacilityHudAdapter(driver);
            for (var i = 0; i < 2000 && driver.ActiveShipment == null; i++)
                driver.Tick(0.05f);
            Assert.IsTrue(adapter.IsDemo);

            uid = "player";
            store.Snapshot = new MapJobsSnapshot(MapJobsStatus.Empty, null, "", MapJobCategory.Available, false);
            driver.Session.Raise();
            for (var i = 0; i < 400; i++)
            {
                driver.Tick(0.05f);
                Assert.IsFalse(adapter.TryGetShipment(out _));
                Assert.IsFalse(adapter.IsDemo);
            }

            store.Snapshot = Ready(Row("contract_a"));
            for (var i = 0; i < 2000 && driver.ActiveShipment == null; i++)
                driver.Tick(0.05f);
            Assert.AreEqual("contract_a", driver.ActiveShipment.ContractId, "the player's first contract brings its truck");
            Assert.IsFalse(adapter.IsDemo);
        }

        [Test]
        public void TryUnits_AcceptsOnlyPositiveWholeNumbers()
        {
            Assert.IsTrue(FacilityContractShipmentSource.TryUnits("1", out var one));
            Assert.AreEqual(1, one);
            Assert.IsTrue(FacilityContractShipmentSource.TryUnits("9007199254740991", out var big));
            Assert.AreEqual(int.MaxValue, big, "display amount is capped, never wrapped");

            foreach (var bad in new[] { null, "", "0", "-1", "+1", " 1", "1 ", "1.0", "1e3", "abc", "1,000" })
            {
                Assert.IsFalse(FacilityContractShipmentSource.TryUnits(bad, out var units), bad ?? "null");
                Assert.AreEqual(0, units);
            }
        }

        [Test]
        public void Constructor_RejectsMissingParts()
        {
            Assert.Throws<ArgumentNullException>(() => new FacilityContractShipmentSource(null, new FakeFacilityContract()));
            Assert.Throws<ArgumentNullException>(() => new FacilityContractShipmentSource(() => default, null));
        }

        [Test]
        public void Loop_LoadsBackendContractsWithoutAllocatingPerStep()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a", quantity: "18"), Row("contract_b", destination: "bursa")) };
            var source = Source(store);
            var loop = new FacilityTruckYard(FacilityLoopTimings.Default, source);
            var served = 0;
            loop.TruckDeparted += shipment =>
            {
                if (!shipment.IsDemo)
                    served++;
            };

            // Warm up: both contracts get their shipment objects, every path runs once.
            for (var i = 0; i < 4000; i++)
                loop.Step(0.05f);
            Assert.Greater(served, 1);

            Assert.That(() =>
            {
                for (var i = 0; i < 4000; i++)
                {
                    loop.Step(0.05f);
                    if (!source.HasBackendShipment())
                        served = -1;
                }
            }, Is.Not.AllocatingGCMemory());
            Assert.Greater(served, 1);
        }

        [Test]
        public void Loop_ShowsTheBackendQuantityAsLoadedUnits()
        {
            var store = new Store { Snapshot = Ready(Row("contract_a", quantity: "18")) };
            var loop = new FacilityTruckYard(FacilityLoopTimings.Default, Source(store), 1);
            var timings = loop.Timings;

            for (var i = 0; i < 20000 && loop.DockState != FacilityDockState.Departing; i++)
                loop.Step(0.05f);
            Assert.AreEqual(FacilityDockState.Departing, loop.DockState);
            Assert.AreEqual("contract_a", loop.ActiveShipment.ContractId);
            Assert.AreEqual(18, loop.LoadedUnits);
        }

        [Test]
        public void ColdChain_IsCarriedFromTheContractRowToTheHudShipment()
        {
            var store = new Store { Snapshot = Ready(Row("contract_cold", cold: true), Row("contract_dry")) };
            var source = Source(store);

            var cold = source.Next();
            Assert.AreEqual("contract_cold", cold.ContractId);
            Assert.IsTrue(cold.ColdChain);
            Assert.IsTrue(FacilityHudAdapter.ToHud(cold).ColdChain, "the HUD card shows the cold mark");
            var dry = source.Next();
            Assert.AreEqual("contract_dry", dry.ContractId);
            Assert.IsFalse(dry.ColdChain, "an absent flag reads as false");
            Assert.IsFalse(FacilityHudAdapter.ToHud(dry).ColdChain);

            Assert.AreSame(cold, source.Next(), "same row, same cached shipment");

            // The backend flips the flag on a refresh: the shipment is rebuilt rather than served stale.
            store.Snapshot = Ready(Row("contract_cold", cold: false), Row("contract_dry"));
            var refreshed = source.Next();
            Assert.AreEqual("contract_dry", refreshed.ContractId);
            refreshed = source.Next();
            Assert.AreEqual("contract_cold", refreshed.ContractId);
            Assert.AreNotSame(cold, refreshed);
            Assert.IsFalse(refreshed.ColdChain);
        }

        [Test]
        public void ColdChain_OneDemoShipmentIsColdAndTheRestAreNot()
        {
            var demo = new FakeFacilityContract();
            var coldCount = 0;
            for (var i = 0; i < demo.Count; i++)
            {
                var shipment = demo.Next();
                Assert.IsTrue(shipment.IsDemo);
                Assert.AreEqual(shipment.CargoKey == FakeFacilityContract.CargoFood, shipment.ColdChain, shipment.ContractId);
                Assert.AreEqual(shipment.ColdChain, FacilityHudAdapter.ToHud(shipment).ColdChain);
                if (shipment.ColdChain)
                    coldCount++;
            }

            Assert.AreEqual(1, coldCount, "the food demo truck carries cold cargo");
            Assert.IsFalse(new FacilityShipment("C-1", FakeFacilityContract.CargoGeneral, "Ankara", "ankara", 3, isDemo: false).ColdChain,
                "the older constructors default to dry cargo");
        }

        [Test]
        public void Adapter_MapsBackendCargoAndCityAndDropsTheDemoMark()
        {
            Assert.AreEqual(OpsContent.JobsCargoGeneralFreight, FacilityHudAdapter.OpsCargoKey(GeneralFreight));
            Assert.AreEqual(string.Empty, FacilityHudAdapter.OpsCargoKey("synthetic_cargo"), "unknown cargo shows the unknown-cargo line");

            var driver = CreateDriver();
            driver.Yard.SetRampCount(1);
            var adapter = new FacilityHudAdapter(driver);
            var store = new Store { Snapshot = Ready(Row("contract_a", destination: "antalya", quantity: "9")) };
            driver.SetShipmentSource(Source(store));
            Assert.IsFalse(adapter.IsDemo, "a waiting contract will dock next");

            driver.Tick(driver.Yard.Timings.FreeSeconds + 0.5f);
            Assert.IsTrue(adapter.TryGetShipment(out var shipment));
            Assert.AreEqual("contract_a", shipment.ContractId);
            Assert.AreEqual(OpsContent.JobsCargoGeneralFreight, shipment.CargoKey);
            Assert.AreEqual(MapContent.CityKey("antalya"), shipment.DestinationKey);
            Assert.AreEqual(9, shipment.Amount);
            Assert.IsFalse(adapter.IsDemo);

            store.Snapshot = MapJobsSnapshot.Unconfigured();
            for (var i = 0; i < 20000 && driver.Yard.TrucksServed == 0; i++)
                driver.Tick(0.05f);
            for (var i = 0; i < 20000 && (driver.ActiveShipment == null || driver.ActiveShipment.ContractId == "contract_a"); i++)
                driver.Tick(0.05f);
            Assert.IsTrue(adapter.IsDemo, "signed out: the next truck is a demo truck");
        }

        [Test]
        public void Driver_ReadsContractsByDefaultWithTheDemoAsFallback()
        {
            var driver = CreateDriver();

            var source = driver.Yard.ShipmentSource as FacilityContractShipmentSource;
            Assert.IsNotNull(source);
            Assert.IsInstanceOf<FakeFacilityContract>(source.Fallback);
            Assert.IsFalse(source.HasBackendShipment(), "no trusted Jobs data in edit mode");

            Assert.IsTrue(MapJobsStore.TryApplyTrusted(Ready(Row("contract_store", destination: "adana"))));
            Assert.IsTrue(source.HasBackendShipment());
            Assert.AreEqual("contract_store", source.Next().ContractId, "reads MapJobsStore");
        }

        FacilityTruckLoopDriver CreateDriver()
        {
            _driver = new GameObject("TruckLoop");
            return _driver.AddComponent<FacilityTruckLoopDriver>();
        }
    }
}
