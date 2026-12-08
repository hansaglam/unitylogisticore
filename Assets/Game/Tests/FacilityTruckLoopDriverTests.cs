using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using F = LogistiCore.Tests.FacilityBuildFixtures;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The thin scene driver: it clones the scene truck and forklift into pools, puts every yard truck where the yard
    /// says along the v3 routes, follows the ramp count of the facility read and exposes the HUD shape.
    /// </summary>
    public class FacilityTruckLoopDriverTests
    {
        GameObject _root;
        GameObject _truck;
        GameObject _forklift;
        GameObject _driver;

        [SetUp]
        public void SetUp()
        {
            // The yard reads the shared Jobs read model; without trusted data it runs on the demo contract.
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            FacilityServedSet.Session.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            if (_driver != null)
                Object.DestroyImmediate(_driver);
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        FacilityTruckLoopDriver CreateDriver()
        {
            _root = new GameObject("Site");
            _truck = new GameObject("Truck");
            _truck.transform.SetParent(_root.transform, false);
            var truck = _truck.AddComponent<FacilityTruckView>();

            _forklift = new GameObject("Forklift");
            _forklift.transform.SetParent(_root.transform, false);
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

            Assert.IsNotNull(driver.Yard);
            Assert.AreSame(driver.Yard, driver.Yard);
            Assert.AreEqual(FacilityTruckLoopDriver.DemoRampCount, driver.Yard.RampCount, "two starter ramps");
            Assert.AreEqual(FacilityDockState.Free, driver.DockState);
            Assert.AreEqual(0f, driver.LoadProgress);
            Assert.IsNull(driver.ActiveShipment);
            Assert.AreSame(_truck.transform, driver.TruckTransform);
            Assert.IsFalse(driver.IsTruckVisible);

            driver.Tick(0f);
            Assert.IsFalse(_truck.activeSelf, "no truck while the ramps are free");
            AssertNear(driver.Routes.ForkliftPickup(0), _forklift.transform.position);
        }

        [Test]
        public void Driver_PoolsOneTruckPerSlotAndOneForkliftPerRamp()
        {
            var driver = CreateDriver();
            driver.Tick(0f);

            Assert.AreEqual(FacilityTruckYard.MaxTrucks, _root.GetComponentsInChildren<FacilityTruckView>(true).Length);
            Assert.AreEqual(FacilityTruckYard.MaxRamps, _root.GetComponentsInChildren<FacilityForkliftView>(true).Length);
            Assert.AreSame(driver.Truck, driver.TruckView(0), "the scene truck is pool truck 0");
            Assert.AreSame(driver.Forklift, driver.ForkliftView(0));
            Assert.IsNull(driver.TruckView(FacilityTruckYard.MaxTrucks));
            for (var i = 1; i < FacilityTruckYard.MaxTrucks; i++)
                Assert.IsFalse(driver.TruckView(i).gameObject.activeSelf);

            // Two ramps: two forklifts show.
            Assert.IsTrue(driver.ForkliftView(1).gameObject.activeSelf);
            Assert.IsFalse(driver.ForkliftView(2).gameObject.activeSelf);
            driver.Yard.SetRampCount(5);
            driver.Tick(0f);
            for (var r = 0; r < FacilityTruckYard.MaxRamps; r++)
                Assert.IsTrue(driver.ForkliftView(r).gameObject.activeSelf, "ramp " + r);

            driver.Tick(1f);
            Assert.AreEqual(FacilityTruckYard.MaxTrucks, _root.GetComponentsInChildren<FacilityTruckView>(true).Length, "the pool is made once");
        }

        [Test]
        public void Driver_MovesTheTruckAndForkliftThroughTheLoop()
        {
            var driver = CreateDriver();
            driver.Yard.SetRampCount(1);
            var timings = driver.Yard.Timings;

            driver.Tick(timings.FreeSeconds);
            Assert.AreEqual(FacilityDockState.Arriving, driver.DockState);
            Assert.IsTrue(_truck.activeSelf);
            Assert.IsTrue(driver.IsTruckVisible);
            Assert.IsTrue(driver.ActiveShipment.IsDemo);
            AssertNear(driver.Routes.GateToBay(0).Start, _truck.transform.position);
            Assert.Less(_truck.transform.position.x, -30f, "enters from the west, off the plot");

            driver.Tick(timings.ArriveSeconds);
            Assert.AreEqual(FacilityDockState.Docked, driver.DockState);
            AssertNear(driver.Routes.Docked(0), _truck.transform.position);
            Assert.Less(Quaternion.Angle(Quaternion.identity, _truck.transform.rotation), 0.01f, "cab south");
            Assert.AreEqual(FacilityForkliftState.Picking, driver.Yard.RampForklift(0).State);

            driver.Tick(timings.PickSeconds + timings.CarrySeconds * 0.5f);
            Assert.AreEqual(FacilityForkliftState.ToTruck, driver.Yard.RampForklift(0).State);
            AssertNear(Vector3.Lerp(driver.Routes.ForkliftPickup(0), driver.Routes.ForkliftDrop(0), 0.5f), _forklift.transform.position);
            Assert.IsTrue(driver.Forklift.Pallet.activeSelf, "the pallet shows while carried");

            driver.Tick(timings.LoadSeconds);
            Assert.AreEqual(FacilityDockState.Departing, driver.DockState);
            Assert.AreEqual(1f, driver.LoadProgress);
        }

        [Test]
        public void Driver_ShowsTheWaitingLineAndOneTruckPerRamp()
        {
            var driver = CreateDriver();
            var timings = driver.Yard.Timings;
            // Long enough for both ramps to fill and both waiting slots to take a truck.
            var guard = 0;
            while (driver.Yard.QueueCount < driver.Yard.RampCount && guard++ < 2000)
                driver.Tick(0.25f);
            driver.Tick(timings.ArriveSeconds);

            Assert.AreEqual(2, driver.Yard.QueueCount);
            var visible = 0;
            for (var i = 0; i < FacilityTruckYard.MaxTrucks; i++)
            {
                var view = driver.TruckView(i);
                Assert.AreEqual(driver.Yard.IsTruckActive(i), view.gameObject.activeSelf, "truck " + i);
                if (!view.gameObject.activeSelf)
                    continue;

                visible++;
                if (driver.Yard.TruckState(i) == FacilityYardTruckState.Queued)
                    AssertNear(driver.Routes.Waiting(driver.Yard.TruckSlot(i)), view.transform.position);
                if (driver.Yard.TruckState(i) == FacilityYardTruckState.Docked)
                    AssertNear(driver.Routes.Docked(driver.Yard.TruckRamp(i)), view.transform.position);
            }

            Assert.AreEqual(4, visible, "two at the ramps, two waiting");
        }

        [Test]
        public void Driver_FollowsTheRampCountOfTheFacilityRead()
        {
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(null));
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(ClientFacilityState.Empty));

            var state = F.ReadyState();
            state["capacity"] = F.Map("loadingDocks", 4L, "queueSlots", 4L, "coldRoom", false);
            Assert.AreEqual(4, FacilityTruckLoopDriver.RampCountFor(F.Parse(state)));
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(F.Parse(F.ReadyState())), "the demo plot has two starter ramps");
        }

        [Test]
        public void Routes_FollowTheV3Plot()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            Assert.AreEqual(-18f, routes.LaneZ, 1e-4f, "the centre of lane rows 19..20");
            for (var r = 0; r < FacilityV3Layout.MaxRamps; r++)
            {
                var docked = routes.Docked(r);
                Assert.AreEqual(FacilityPlotLayout.Default.RectCenter(FacilityV3Layout.Bay(r + 1)).x, docked.x, 1e-4f, "ramp " + r);
                Assert.AreEqual(-6.1f, docked.z, 1e-4f, "trailer rear at the ramp edge (Z 0)");
                AssertNear(docked, routes.GateToBay(r).End);
                AssertNear(docked, routes.WaitingToBay(r).End);
                AssertNear(docked, routes.Departure(r).Start);
                AssertNear(routes.Waiting(0), routes.WaitingToBay(r).Start);
                AssertNear(routes.Waiting(r), routes.GateToWaiting(r).End);
                Assert.Greater(routes.Departure(r).End.x, 30f, "leaves east, off the plot");
                Assert.Greater(routes.ForkliftPickup(r).z, 4f, "picks inside the building");
                Assert.Less(routes.ForkliftDrop(r).z, 4f);

                routes.GateToBay(r).Sample(1f, out _, out var heading);
                Assert.Less(Vector3.Angle(FacilityTruckRoute.DockedHeading, heading), 0.5f, "backs in with the cab south");
            }

            for (var s = 0; s < FacilityV3Layout.MaxRamps - 1; s++)
            {
                AssertNear(routes.Waiting(s + 1), routes.MoveUp(s).Start);
                AssertNear(routes.Waiting(s), routes.MoveUp(s).End);
            }

            // Every point of every route stays on the lane, a bay or the waiting yard, never in the building.
            var layout = FacilityPlotLayout.Default;
            layout.RectWorldBounds(FacilityV3Layout.Building, out var bMin, out var bMax);
            for (var r = 0; r < FacilityV3Layout.MaxRamps; r++)
            {
                for (var t = 0f; t <= 1f; t += 0.02f)
                {
                    routes.WaitingToBay(r).Sample(t, out var p, out _);
                    Assert.IsFalse(p.x > bMin.x && p.x < bMax.x && p.z > bMin.y && p.z < bMax.y, "ramp " + r + " t " + t);
                    Assert.Less(p.z, 0f, "south of the ramps");
                }
            }
        }
    }
}
