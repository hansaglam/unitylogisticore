using LogistiCore.Map;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Fleet duty labels (Active, On delivery, In maintenance, Idle) read from the backend's status,
    /// assignment and active deliveries, and the demo fleet that covers all four. Pure: no scene.
    /// </summary>
    public sealed class MapFleetDutyTests
    {
        [Test]
        public void Duty_FollowsStatusAssignmentAndDelivery()
        {
            var fleet = MapFleetDemo.Fleet();
            var road = MapFleetDemo.Road();
            Assert.AreEqual(MapFleetDuty.OnDelivery, Duty(fleet, road, MapFleetDemo.TruckOnDelivery));
            Assert.AreEqual(MapFleetDuty.Active, Duty(fleet, road, MapFleetDemo.TruckLoading));
            Assert.AreEqual(MapFleetDuty.Idle, Duty(fleet, road, MapFleetDemo.TruckIdle));
            Assert.AreEqual(MapFleetDuty.Maintenance, Duty(fleet, road, MapFleetDemo.TruckMaintenance));

            // A driver and a trailer share their truck's delivery through the assignment.
            Assert.AreEqual(MapFleetDuty.OnDelivery, Duty(fleet, road, MapFleetDemo.DriverOnDelivery));
            Assert.AreEqual(MapFleetDuty.OnDelivery, Duty(fleet, road, MapFleetDemo.Trailer));
            Assert.AreEqual(MapFleetDuty.Active, Duty(fleet, road, MapFleetDemo.DriverLoading));
            Assert.AreEqual(MapFleetDuty.Idle, Duty(fleet, road, MapFleetDemo.DriverIdle));

            // Without deliveries an assigned truck is Active, not On delivery.
            var none = new MapRoadDeliverySnapshot(MapRoadDeliveryStatus.Empty, null, "", true);
            Assert.AreEqual(MapFleetDuty.Active, Duty(fleet, none, MapFleetDemo.TruckOnDelivery));
        }

        [Test]
        public void Delivery_GivesTheRouteOfTheTruckOrItsPartner()
        {
            var fleet = MapFleetDemo.Fleet();
            var road = MapFleetDemo.Road();
            Assert.IsTrue(fleet.TryGet(MapFleetDemo.DriverOnDelivery, out var driver));
            Assert.AreEqual(MapFleetDuty.OnDelivery, MapFleetDuties.Of(fleet, driver, road, out var delivery));
            Assert.AreEqual(MapFleetDemo.DeliveryOrigin, delivery.OriginCityId);
            Assert.AreEqual(MapFleetDemo.DeliveryDestination, delivery.DestinationCityId);
            Assert.IsTrue(MapCities.TryGet(delivery.OriginCityId, out _), "domestic demo cities are map cities");
            Assert.IsTrue(MapCities.TryGet(delivery.DestinationCityId, out _));
        }

        [Test]
        public void Arrived_IsTheBackendsWord_NotTheCountdowns()
        {
            // The Fleet screen said "On delivery, arriving now" about trucks the Jobs screen already called arrived (27 Dec).
            var waiting = new MapRoadDeliveryItem("d1", "c1", MapRoadLifecycle.Active, "ankara", "sinop", "t1", "2026-01-01T00:00:00.000Z", true);
            var late = new MapRoadDeliveryItem("d2", "c2", MapRoadLifecycle.Active, "ankara", "sinop", "t1", "2026-01-01T00:00:00.000Z", false);
            Assert.IsTrue(MapFleetView.Arrived(MapFleetDuty.OnDelivery, waiting));
            Assert.IsFalse(MapFleetView.Arrived(MapFleetDuty.OnDelivery, late), "a countdown at its end is not an arrival");
            Assert.IsFalse(MapFleetView.Arrived(MapFleetDuty.Idle, default));
        }

        [Test]
        public void Partner_FindsTheAssignedDriverOnly()
        {
            var fleet = MapFleetDemo.Fleet();
            Assert.IsTrue(fleet.TryGet(MapFleetDemo.TruckOnDelivery, out var truck));
            Assert.IsTrue(MapFleetDuties.TryPartner(fleet, truck, MapFleetKind.Driver, out var driver));
            Assert.AreEqual(MapFleetDemo.DriverOnDelivery, driver.AssetId);
            Assert.IsTrue(fleet.TryGet(MapFleetDemo.TruckIdle, out var idle));
            Assert.IsFalse(MapFleetDuties.TryPartner(fleet, idle, MapFleetKind.Driver, out _), "no assignment, no driver");
        }

        [Test]
        public void Number_CountsWithinTheKind()
        {
            var fleet = MapFleetDemo.Fleet();
            Assert.IsTrue(fleet.TryGet(MapFleetDemo.TruckMaintenance, out var truck));
            Assert.AreEqual(4, MapFleetDuties.Number(fleet, truck));
            Assert.IsTrue(fleet.TryGet(MapFleetDemo.DriverOnDelivery, out var driver));
            Assert.AreEqual(1, MapFleetDuties.Number(fleet, driver));
            Assert.IsTrue(fleet.TryGet(MapFleetDemo.Trailer, out var trailer));
            Assert.AreEqual(1, MapFleetDuties.Number(fleet, trailer));
        }

        [Test]
        public void Demo_IsSyntheticAndNeverEntersTheStores()
        {
            var fleet = MapFleetDemo.Fleet(MapFleetDemo.TruckIdle);
            Assert.IsTrue(fleet.Synthetic);
            Assert.AreEqual(MapFleetStatus.Ready, fleet.Status);
            Assert.AreEqual(MapFleetDemo.TruckIdle, fleet.SelectedId);
            Assert.AreEqual(4, fleet.VehicleCount);
            Assert.IsTrue(MapFleetDemo.Road().Synthetic);
            Assert.IsFalse(MapFleetStore.TryApplyTrusted(fleet), "synthetic data is never trusted");
            Assert.AreEqual("", MapFleetDemo.Fleet("missing").SelectedId);
        }

        static MapFleetDuty Duty(MapFleetSnapshot fleet, MapRoadDeliverySnapshot road, string id)
        {
            Assert.IsTrue(fleet.TryGet(id, out var asset), id);
            return MapFleetDuties.Of(fleet, asset, road);
        }
    }
}
