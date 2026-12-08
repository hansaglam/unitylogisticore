using LogistiCore.Facility;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>The thin scene driver: it puts the truck and forklift where the loop says and exposes the HUD shape.</summary>
    public class FacilityTruckLoopDriverTests
    {
        static readonly Vector3 Docked = new Vector3(-4f, 0f, -7.2f);
        static readonly Vector3 Pickup = new Vector3(-4f, 1.2f, 4f);
        static readonly Vector3 Drop = new Vector3(-4f, 1.2f, -0.6f);

        GameObject _truck;
        GameObject _forklift;
        GameObject _driver;

        [SetUp]
        public void SetUp()
        {
            // The loop reads the shared Jobs read model; without trusted data it runs on the demo contract.
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            FacilityServedSet.Session.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            if (_driver != null)
                Object.DestroyImmediate(_driver);
            if (_forklift != null)
                Object.DestroyImmediate(_forklift);
            if (_truck != null)
                Object.DestroyImmediate(_truck);
        }

        FacilityTruckLoopDriver CreateDriver()
        {
            _truck = new GameObject("Truck");
            var truck = _truck.AddComponent<FacilityTruckView>();

            _forklift = new GameObject("Forklift");
            var pallet = new GameObject("Pallet");
            pallet.transform.SetParent(_forklift.transform, false);
            pallet.SetActive(false);
            var forklift = _forklift.AddComponent<FacilityForkliftView>();
            var forkliftSettings = new SerializedObject(forklift);
            forkliftSettings.FindProperty("pallet").objectReferenceValue = pallet;
            forkliftSettings.ApplyModifiedPropertiesWithoutUndo();

            _driver = new GameObject("TruckLoop");
            var driver = _driver.AddComponent<FacilityTruckLoopDriver>();
            var settings = new SerializedObject(driver);
            settings.FindProperty("truck").objectReferenceValue = truck;
            settings.FindProperty("forklift").objectReferenceValue = forklift;
            settings.FindProperty("dockedPosition").vector3Value = Docked;
            settings.FindProperty("forkliftPickup").vector3Value = Pickup;
            settings.FindProperty("forkliftDrop").vector3Value = Drop;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return driver;
        }

        static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.Less(Vector3.Distance(expected, actual), 0.001f, "expected " + expected + " but was " + actual);
        }

        [Test]
        public void Driver_ExposesTheSharedShapeOnTheDemoContract()
        {
            var driver = CreateDriver();

            Assert.IsNotNull(driver.Loop);
            Assert.AreSame(driver.Loop, driver.Loop);
            Assert.AreEqual(FacilityDockState.Free, driver.DockState);
            Assert.AreEqual(0f, driver.LoadProgress);
            Assert.IsNull(driver.ActiveShipment);
            Assert.AreSame(_truck.transform, driver.TruckTransform);
            Assert.IsFalse(driver.IsTruckVisible);

            driver.Tick(0f);
            Assert.IsFalse(_truck.activeSelf, "no truck while the ramp is free");
            AssertNear(Pickup, _forklift.transform.position);
        }

        [Test]
        public void Driver_MovesTheTruckAndForkliftThroughTheLoop()
        {
            var driver = CreateDriver();
            var timings = driver.Loop.Timings;

            driver.Tick(timings.FreeSeconds);
            Assert.AreEqual(FacilityDockState.Arriving, driver.DockState);
            Assert.IsTrue(_truck.activeSelf);
            Assert.IsTrue(driver.IsTruckVisible);
            Assert.IsTrue(driver.ActiveShipment.IsDemo);
            var entry = FacilityTruckRoute.Arrival(
                Docked,
                FacilityTruckLoopDriver.DefaultStagingDistance,
                FacilityTruckLoopDriver.DefaultTurnRadius,
                FacilityTruckLoopDriver.DefaultTravelDistance).Start;
            AssertNear(entry, _truck.transform.position);

            driver.Tick(timings.ArriveSeconds);
            Assert.AreEqual(FacilityDockState.Docked, driver.DockState);
            AssertNear(Docked, _truck.transform.position);
            Assert.Less(Quaternion.Angle(Quaternion.identity, _truck.transform.rotation), 0.01f);
            Assert.AreEqual(FacilityForkliftState.Picking, driver.Loop.Forklift.State);

            driver.Tick(timings.PickSeconds + timings.CarrySeconds * 0.5f);
            Assert.AreEqual(FacilityForkliftState.ToTruck, driver.Loop.Forklift.State);
            AssertNear(Vector3.Lerp(Pickup, Drop, 0.5f), _forklift.transform.position);
            Assert.IsTrue(driver.Forklift.Pallet.activeSelf, "the pallet shows while carried");

            driver.Tick(timings.LoadSeconds);
            Assert.AreEqual(FacilityDockState.Departing, driver.DockState);
            Assert.AreEqual(1f, driver.LoadProgress);
        }
    }
}
