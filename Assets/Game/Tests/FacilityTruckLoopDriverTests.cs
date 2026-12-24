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

        static bool TickUntil(FacilityTruckLoopDriver driver, System.Func<bool> done, float maxSeconds = 600f, float step = 0.05f)
        {
            for (var t = 0f; t < maxSeconds; t += step)
            {
                if (done())
                    return true;
                driver.Tick(step);
            }

            return done();
        }

        [Test]
        public void Driver_MovesTheTruckAndForkliftThroughTheLoop()
        {
            var driver = CreateDriver();
            driver.Yard.SetRampCount(1);
            var timings = driver.Yard.Timings;

            driver.Tick(0.01f);
            Assert.AreEqual(FacilityDockState.Arriving, driver.DockState);
            Assert.IsTrue(_truck.activeSelf);
            Assert.IsTrue(driver.IsTruckVisible);
            Assert.IsTrue(driver.ActiveShipment.IsDemo);
            Assert.Less(_truck.transform.position.x, FacilityPlotLayout.DefaultOrigin.x, "comes down the main road, west of the plot");
            Assert.Greater(_truck.transform.position.z, FacilityPlotLayout.DefaultOrigin.z, "north of the plot");

            Assert.IsTrue(TickUntil(driver, () => driver.DockState == FacilityDockState.Docked));
            AssertNear(driver.Routes.Docked(0), _truck.transform.position);
            Assert.Less(Quaternion.Angle(Quaternion.identity, _truck.transform.rotation), 0.01f, "cab south");
            Assert.AreEqual(FacilityForkliftState.Picking, driver.Yard.RampForklift(0).State);

            // The truck docks part-way through a tick, so the forklift is already a little into Picking.
            driver.Tick(timings.PickSeconds + timings.CarrySeconds * 0.5f - driver.Yard.RampForklift(0).StateElapsed);
            Assert.AreEqual(FacilityForkliftState.ToTruck, driver.Yard.RampForklift(0).State);
            AssertNear(Vector3.Lerp(driver.Routes.ForkliftPickup(0), driver.Routes.ForkliftDrop(0), 0.5f), _forklift.transform.position);
            Assert.IsTrue(driver.Forklift.Pallet.activeSelf, "the pallet shows while carried");

            Assert.IsTrue(TickUntil(driver, () => driver.DockState == FacilityDockState.Departing));
            Assert.AreEqual(1f, driver.LoadProgress);
        }

        [Test]
        public void Driver_ShowsTheWaitingLineAndOneTruckPerRamp()
        {
            var driver = CreateDriver();
            // On the v3.1 yard the waiting places only fill when loads outlast the other ramps' docking (see
            // FacilityTruckYardTests.Saturated_...): 40 pallets per truck.
            var settings = new SerializedObject(driver);
            settings.FindProperty("palletsPerTruck").intValue = 40;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsTrue(TickUntil(driver, () => driver.Yard.QueueCount == driver.Yard.RampCount
                && driver.Yard.TruckState(driver.Yard.QueueTruck(driver.Yard.QueueCount - 1)) == FacilityYardTruckState.Queued));

            var visible = 0;
            var waiting = 0;
            for (var i = 0; i < FacilityTruckYard.MaxTrucks; i++)
            {
                var view = driver.TruckView(i);
                Assert.AreEqual(driver.Yard.IsTruckActive(i), view.gameObject.activeSelf, "truck " + i);
                if (!view.gameObject.activeSelf)
                    continue;

                visible++;
                if (driver.Yard.TruckState(i) == FacilityYardTruckState.Queued)
                {
                    waiting++;
                    AssertNear(driver.Routes.Waiting(driver.Yard.TruckSlot(i)), view.transform.position);
                }

                if (driver.Yard.TruckState(i) == FacilityYardTruckState.Docked)
                    AssertNear(driver.Routes.Docked(driver.Yard.TruckRamp(i)), view.transform.position);
            }

            Assert.AreEqual(2, waiting, "both waiting places taken");
            Assert.LessOrEqual(visible, 4, "at most two at the ramps, two waiting");
        }

        [Test]
        public void Driver_ReportsEachRampForItsGauge()
        {
            var driver = CreateDriver();
            driver.Yard.SetRampCount(3);
            Assert.AreEqual(3, driver.RampCount);
            Assert.IsFalse(driver.TryGetRamp(-1, out _));
            Assert.IsFalse(driver.TryGetRamp(3, out _));
            for (var r = 0; r < 3; r++)
            {
                Assert.IsTrue(driver.TryGetRamp(r, out var free));
                Assert.AreEqual(r + 1, free.Number, "stable 1-based number");
                AssertNear(driver.Routes.Door(r), free.DoorWorldPosition);
                Assert.IsFalse(free.HasTruck);
                Assert.IsFalse(free.Docking);
                Assert.AreEqual(0f, free.LoadProgress);
            }

            driver.Tick(0.01f);
            Assert.IsTrue(driver.TryGetRamp(0, out var docking));
            Assert.IsTrue(docking.HasTruck, "a truck backing on counts as the ramp's truck");
            Assert.IsTrue(docking.Docking);
            Assert.AreEqual(0f, docking.LoadProgress);

            Assert.IsTrue(TickUntil(driver, () => driver.Yard.RampLoadProgress(0) > 0.3f));
            Assert.IsTrue(driver.TryGetRamp(0, out var loading));
            Assert.IsTrue(loading.HasTruck);
            Assert.IsFalse(loading.Docking);
            Assert.AreEqual(driver.Yard.RampLoadProgress(0), loading.LoadProgress, 1e-6f);

            // Doors sit 4 cells (8 m) apart along the dock face, slot 1 westmost.
            Assert.AreEqual(8f, driver.Routes.Door(1).x - driver.Routes.Door(0).x, 1e-4f);
            Assert.AreEqual(driver.Routes.Door(0).z, driver.Routes.Door(4).z, 1e-4f);
        }

        [Test]
        public void Driver_ShowsAWaitingPlaceOnlyForEachActiveRamp()
        {
            var driver = CreateDriver();
            var marks = new GameObject[FacilityV3Layout.MaxRamps];
            var settings = new SerializedObject(driver);
            var list = settings.FindProperty("slotMarkings");
            list.arraySize = marks.Length;
            for (var i = 0; i < marks.Length; i++)
            {
                marks[i] = new GameObject("Slot " + (i + 1));
                marks[i].transform.SetParent(_root.transform, false);
                list.GetArrayElementAtIndex(i).objectReferenceValue = marks[i];
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            driver.Tick(0.01f);
            for (var i = 0; i < marks.Length; i++)
                Assert.AreEqual(i < FacilityTruckLoopDriver.DemoRampCount, marks[i].activeSelf, "two starter ramps show two waiting places");
            Assert.AreSame(marks[0], driver.SlotMarking(0));

            driver.Yard.SetRampCount(3);
            driver.Tick(0.01f);
            for (var i = 0; i < marks.Length; i++)
                Assert.AreEqual(i < 3, marks[i].activeSelf, "a built ramp reveals one more waiting place");

            driver.Yard.SetRampCount(5);
            driver.Tick(0.01f);
            for (var i = 0; i < marks.Length; i++)
                Assert.IsTrue(marks[i].activeSelf);
        }

        /// <summary>The painted places are the ramps still to be built: each hides once its ramp is active, only the next one carries its number.</summary>
        [Test]
        public void Driver_ShowsThePlacesOfTheRampsStillToBeBuilt()
        {
            var driver = CreateDriver();
            var places = new GameObject[FacilityV3Layout.MaxRamps];
            var settings = new SerializedObject(driver);
            var list = settings.FindProperty("slotPlaces");
            list.arraySize = places.Length;
            for (var i = FacilityV3Layout.FixedRamps; i < places.Length; i++)
            {
                places[i] = new GameObject("Place " + (i + 1));
                places[i].transform.SetParent(_root.transform, false);
                new GameObject(FacilityTruckLoopDriver.PlaceNumberName).transform.SetParent(places[i].transform, false);
                list.GetArrayElementAtIndex(i).objectReferenceValue = places[i];
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
            {
                driver.Yard.SetRampCount(ramps);
                driver.Tick(0.01f);
                for (var i = FacilityV3Layout.FixedRamps; i < places.Length; i++)
                {
                    var what = "place " + (i + 1) + " with " + ramps + " ramps";
                    Assert.AreEqual(i >= ramps, places[i].activeSelf, what);
                    Assert.AreEqual(i == ramps, places[i].transform.Find(FacilityTruckLoopDriver.PlaceNumberName).gameObject.activeSelf, what + ": number");
                }
            }
        }

        [Test]
        public void Driver_FollowsTheRampCountOfTheFacilityRead()
        {
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(null));
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(ClientFacilityState.Empty));

            var state = F.ReadyState();
            state["dockSlots"] = F.Items(
                F.DockSlot(1, "fixed"), F.DockSlot(2, "fixed"), F.DockSlot(3, "completed"), F.DockSlot(4, "completed"), F.DockSlot(5, "empty"));
            state["capacity"] = F.Map("loadingDocks", 4L, "queueSlots", 4L, "coldRoom", false);
            Assert.AreEqual(4, FacilityTruckLoopDriver.RampCountFor(F.Parse(state)));
            Assert.AreEqual(2, FacilityTruckLoopDriver.RampCountFor(F.Parse(F.ReadyState())), "the demo plot has two starter ramps");
        }

        [Test]
        public void Routes_FollowTheV31Plot()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            var layout = FacilityPlotLayout.Default;
            Assert.AreEqual(40f, routes.EntryLaneY, 1e-4f, "the centre of entry-lane rows 19..20");
            Assert.AreEqual(44f, routes.ExitLaneY, 1e-4f, "the centre of exit-lane rows 21..22");
            layout.RectWorldBounds(FacilityV3Layout.Building, out var bMin, out var bMax);
            for (var r = 0; r < FacilityV3Layout.MaxRamps; r++)
            {
                var docked = routes.Docked(r);
                Assert.AreEqual(layout.RectCenter(FacilityV3Layout.Bay(r + 1)).x, docked.x, 1e-4f, "ramp " + r);
                Assert.AreEqual(layout.Origin.z - (22f + FacilityYardRoutes.DockGap + FacilityYardRoutes.RearOverhang), docked.z, 1e-4f, "trailer rear at the ramp edge");
                Assert.AreEqual(layout.RectCenter(FacilityV3Layout.Waiting(r + 1)).x, routes.Waiting(r).x, 1e-4f);
                Assert.AreEqual(docked.z, routes.Waiting(r).z, 1e-4f, "waiting places line up with the bays");
                Assert.Greater(routes.ForkliftPickup(r).z, bMin.y, "picks inside the building");
                Assert.Less(routes.ForkliftDrop(r).z, bMin.y);
                Assert.AreEqual(bMin.y - FacilityStructureModels.DoorInset, routes.Door(r).z, 1e-4f, "the gauge anchor is in the door's plane");
                Assert.AreEqual(FacilityStructureModels.DoorHeight, routes.Door(r).y - layout.Origin.y, 1e-4f, "at the door's top edge");
                Assert.Less(routes.Door(r).y, FacilityStructureModels.CanopyHeight, "under the canopy, not on the roof");
                Assert.Less(routes.Door(r).y, FacilityStructureModels.WarehouseHeight * 0.6f);

                Assert.AreEqual(FacilityYardRoutes.BayPlace(r), routes.GateToBay(r).ToPlace);
                Assert.AreEqual(-1, routes.Departure(r).ToPlace);
                Assert.AreEqual(FacilityYardRoutes.WaitingPlace(r), routes.WaitingToBay(r, 0).FromPlace);
            }
        }
    }
}
