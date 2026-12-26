using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>Every free truck and driver can take a job: the backend lists who can go, the picker shows that list.</summary>
    public sealed class MapFleetJobsTests
    {
        const string NewTruck = "demo_shop_truck_0";
        const string NewDriver = "demo_shop_driver_1";
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            Clear();
            MapSceneSetup.EnsureLocalization();
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.Turkish));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
            LocaleService.TrySelect(LocaleCodes.English);
            Clear();
        }

        static void Clear()
        {
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapFleetStore.ClearOverride();
            MapFleetStore.ClearTrusted();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsEquipmentSelection.ForgetPreferred();
            MapShopDemo.Reset();
        }

        [Test]
        public void Read_KeepsTheBackendsListAndNeverFailsOnIt()
        {
            var row = new Dictionary<string, object> { { "contractId", "job_a" }, { "status", "accepted" } };
            Assert.IsNull(Read(row).EligibleAssets, "an older backend says nothing");
            Assert.IsFalse(ClientStoreBridge.Jobs(Page(row)).Items[0].EligiblePresent);

            row["eligibleAssets"] = new object[] { Asset("truck_b", "truck"), Asset("driver_b", "driver"), Asset("x", "boat"), "junk" };
            var item = ClientStoreBridge.Jobs(Page(row)).Items[0];
            Assert.AreEqual(2, item.Eligible.Length);
            Assert.IsTrue(item.IsEligible(MapFleetKind.Truck, "truck_b"));
            Assert.IsFalse(item.IsEligible(MapFleetKind.Driver, "truck_b"));
            Assert.IsTrue(item.WithDelivery("", MapJobDeliveryStatus.None, "", "").EligiblePresent);

            row["eligibleAssets"] = new object[0];
            Assert.AreEqual(OpsContent.JobsNoFreeTruck, MapDispatch.NeedEquipmentKey(ClientStoreBridge.Jobs(Page(row)).Items[0]));
            row["eligibleAssets"] = new object[] { Asset("truck_b", "truck") };
            Assert.AreEqual(OpsContent.JobsNoFreeDriver, MapDispatch.NeedEquipmentKey(ClientStoreBridge.Jobs(Page(row)).Items[0]));
        }

        [Test]
        public void Rows_FollowTheBackendsListOverTheFleetRead()
        {
            var item = new MapJobsItem("job_a", MapJobContractStatus.Accepted, false, "tr-06-ankara", "tr-42-konya", "", "", "", "", "LGC", 2,
                "", MapJobDeliveryStatus.None, "", "", "",
                eligible: new[] { new MapJobCandidate("new_truck", MapFleetKind.Truck), new MapJobCandidate("free_driver", MapFleetKind.Driver) });
            // new_truck is not in the older fleet read yet; free_truck is at home but the backend did not list it.
            var fleet = MapFleetSnapshot.Fixture(MapFleetStatus.Ready, new[]
            {
                MapFleetFixtures.Truck("free_truck", "c", true, false, MapFleetAssetStatus.Operational),
                MapFleetFixtures.Truck("out_truck", "c", false, true, MapFleetAssetStatus.Operational),
                MapFleetFixtures.Driver("free_driver", "d", true, false)
            });
            Assert.IsTrue(MapJobsCandidateJoin.TryResolve(item, fleet, out var slots));
            Assert.AreEqual("new_truck,free_driver,free_truck,out_truck", string.Join(",", Array.ConvertAll(slots, slot => slot.AssetId)));
            Assert.AreEqual("True,True,False,False", string.Join(",", Array.ConvertAll(slots, slot => slot.Selectable.ToString())));
            Assert.IsTrue(slots[2].Unsuited);
            Assert.IsTrue(slots[3].Assigned);
            Assert.IsFalse(MapJobsEquipmentSelection.TrySelect(item, fleet, MapFleetKind.Truck, "free_truck"));
            Assert.IsTrue(MapJobsEquipmentSelection.TrySelect(item, fleet, MapFleetKind.Truck, "new_truck"));
        }

        [Test]
        [JobsListScreen]
        public void Picker_FirstFreePairIsPickedOneTapChangesItAndTheOneOutSaysWhy()
        {
            MapDispatchDemo.Begin();
            OwnerFeedback2Tests.Depart(MapDispatchDemo.JobKayseri);
            var view = Buy();
            view.Select(MapDispatchDemo.JobYalova);
            Assert.IsTrue(view.TryAccept());
            Assert.AreEqual(MapDispatchDemo.TruckB, MapJobsEquipmentSelection.TruckId, "the first free truck");
            Assert.AreEqual(6, view.EquipmentRowCount, "three trucks, three drivers");
            var away = Row(view, MapDispatchDemo.PlateA);
            Assert.AreEqual("Yolda", view.EquipmentMetaText(away));
            Assert.IsFalse(view.EquipmentSelectInteractable(away));
            Assert.IsFalse(view.TrySelectEquipment(away));
            var bought = Row(view, "06 LX 005");
            Assert.IsTrue(view.TrySelectEquipment(bought));
            Assert.AreEqual(NewTruck, MapJobsEquipmentSelection.TruckId);
            Assert.AreEqual(MapDispatchDemo.DriverB, MapJobsEquipmentSelection.DriverId, "any truck with any driver");
            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobYalova));
            var road = MapDispatch.Road.Items;
            Assert.AreEqual(2, road.Length);
            Assert.AreEqual(MapDispatchDemo.TruckA, Array.Find(road, x => x.ContractId == MapDispatchDemo.JobKayseri).TruckId);
            Assert.AreEqual(NewTruck, Array.Find(road, x => x.ContractId == MapDispatchDemo.JobYalova).TruckId);
        }

        [Test]
        public void FindJob_OpensWithTheNewTruckAndDriverPicked()
        {
            MapDispatchDemo.Begin();
            var view = Buy();
            MapJobsEquipmentSelection.Prefer(NewTruck, NewDriver);
            view.SetCategory(MapJobCategory.Available);
            view.Select(MapDispatchDemo.JobAntalya);
            Assert.IsTrue(view.TryAccept());
            Assert.AreEqual(NewTruck, MapJobsEquipmentSelection.TruckId);
            Assert.AreEqual(NewDriver, MapJobsEquipmentSelection.DriverId);
            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobAntalya));
            view.SetCategory(MapJobCategory.Available);
            view.Select(MapDispatchDemo.JobYalova);
            Assert.IsTrue(view.TryAccept());
            Assert.AreEqual(MapDispatchDemo.TruckA, MapJobsEquipmentSelection.TruckId, "it left: the first free truck again");
        }

        [Test]
        public void AcceptedJob_WhoseTruckLeftTakesAnotherAndWithNoneFreeSaysSo()
        {
            MapDispatchDemo.Begin();
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobCankiri));
            OwnerFeedback2Tests.Depart(MapDispatchDemo.JobKayseri);
            Sync(MapDispatchDemo.JobYalova);
            Assert.AreEqual(MapDispatchDemo.TruckB, MapJobsEquipmentSelection.TruckId, "not locked to the truck that left");
            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobYalova));

            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobAntalya));
            Assert.AreEqual("NO_AVAILABLE_TRUCK", MapDispatch.Code);
            Assert.AreEqual(OpsContent.JobsNoFreeTruck, MapDispatch.MessageKey);
            Assert.AreEqual(MapJobContractStatus.Offered, Job(MapDispatchDemo.JobAntalya).ContractStatus);
            Sync(MapDispatchDemo.JobCankiri);
            Assert.IsFalse(MapDispatch.TryStart(MapDispatchDemo.JobCankiri));
            Assert.AreEqual(OpsContent.JobsNoFreeTruck, MapDispatch.MessageKey);
        }

        [Test]
        public void DemoServer_RefusesABusyOrUnknownTruck()
        {
            MapDispatchDemo.Begin();
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            OwnerFeedback2Tests.Depart(MapDispatchDemo.JobKayseri);
            Assert.AreEqual("EQUIPMENT_BUSY", Start(MapDispatchDemo.TruckA, MapDispatchDemo.DriverB));
            Assert.AreEqual("CONTRACT_INELIGIBLE", Start(NewTruck, MapDispatchDemo.DriverB), "not bought");
            Assert.AreEqual("CONTRACT_INELIGIBLE", Start(MapDispatchDemo.DriverB, MapDispatchDemo.TruckB));
            Assert.AreEqual(1, MapDispatch.Road.Items.Length);
            Assert.AreEqual(OpsContent.JobsEquipmentBusy, MapDispatch.ErrorKey("EQUIPMENT_BUSY"));
        }

        [Test]
        public void Answer_IsAReasonTheServerGave()
        {
            foreach (var code in new[] { "NO_AVAILABLE_TRUCK", "NO_AVAILABLE_DRIVER", "EQUIPMENT_BUSY", "CONTRACT_INELIGIBLE" })
                Assert.IsTrue(OpsContent.IsAnswer(code), code);
            foreach (var code in new[] { "", null, "INTERNAL", "RETRY_LATER" })
                Assert.IsFalse(OpsContent.IsAnswer(code), code);
        }

        static string Start(string truck, string driver)
        {
            var code = "?";
            MapDispatchDemo.Source.Start(MapDispatchDemo.JobYalova, truck, driver, "", "", result => code = result.Code);
            return code;
        }

        MapJobsView Buy()
        {
            Assert.IsTrue(MapShopDemo.TryBuy(MapShopDemo.Shop().Offers[0].OfferId, out var receipt));
            Assert.AreEqual(NewTruck, receipt.TruckId);
            Assert.AreEqual(NewDriver, receipt.DriverId);
            _root = new GameObject("FleetJobsRoot", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)_root.transform;
            root.sizeDelta = new Vector2(1280f, 720f);
            var view = MapJobsView.Attach(root);
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            return view;
        }

        static int Row(MapJobsView view, string name)
        {
            for (var i = 0; i < view.EquipmentRowCount; i++)
            {
                if (view.EquipmentKindText(i) == name)
                    return i;
            }

            Assert.Fail(name);
            return -1;
        }

        static MapJobsItem Job(string id)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(id, out var item));
            return item;
        }

        static void Sync(string id)
        {
            MapJobsEquipmentSelection.Sync(Job(id), MapDispatch.Jobs, MapDispatch.Fleet);
        }

        static Dictionary<string, object> Asset(string id, string kind)
        {
            return new Dictionary<string, object> { { "assetId", id }, { "kind", kind } };
        }

        static ClientContractPage Page(Dictionary<string, object> row)
        {
            var result = new Dictionary<string, object> { { "items", new object[] { row } } };
            Assert.IsTrue(ClientReadParser.TryContracts(result, out var page));
            return page;
        }

        static ClientContractRow Read(Dictionary<string, object> row)
        {
            return Page(row).Items[0];
        }
    }
}
