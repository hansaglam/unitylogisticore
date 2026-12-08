namespace LogistiCore.Map
{
    /// <summary>
    /// The Fleet screen's demo data, shown only while there is no backend session (the store says
    /// Unconfigured) and always marked as demo. It never enters <see cref="MapFleetStore"/> or
    /// <see cref="MapRoadDeliveryStore"/>: the stores keep the rule that runtime never invents
    /// vehicles. Four trucks cover the four duties (on delivery Ankara → İstanbul, loading at the
    /// facility, idle, in maintenance), with two assigned drivers, one free driver and a trailer.
    /// Domestic cities only (first stage: road, own country).
    /// </summary>
    public static class MapFleetDemo
    {
        public const string DeliveryAssignment = "demo_assignment_delivery";
        public const string LoadingAssignment = "demo_assignment_loading";
        public const string TruckOnDelivery = "demo_truck_1";
        public const string TruckLoading = "demo_truck_2";
        public const string TruckIdle = "demo_truck_3";
        public const string TruckMaintenance = "demo_truck_4";
        public const string DriverOnDelivery = "demo_driver_1";
        public const string DriverLoading = "demo_driver_2";
        public const string DriverIdle = "demo_driver_3";
        public const string Trailer = "demo_trailer_1";

        /// <summary>Rows the demo shows: four trucks, three drivers, one trailer.</summary>
        public const int AssetCount = 8;
        public const string DeliveryId = "demo_delivery_1";
        public const string DeliveryOrigin = "ankara";
        public const string DeliveryDestination = "istanbul";
        public const string HomeCity = "ankara";

        static readonly MapFleetAsset[] Assets =
        {
            Asset(TruckOnDelivery, MapFleetKind.Truck, MapFleetAssetStatus.Operational, DeliveryAssignment, "", true, 40.10d, 31.20d),
            Asset(TruckLoading, MapFleetKind.Truck, MapFleetAssetStatus.Operational, LoadingAssignment, HomeCity),
            Asset(TruckIdle, MapFleetKind.Truck, MapFleetAssetStatus.Operational, "", HomeCity),
            Asset(TruckMaintenance, MapFleetKind.Truck, MapFleetAssetStatus.OutOfService, "", HomeCity),
            Asset(DriverOnDelivery, MapFleetKind.Driver, MapFleetAssetStatus.Operational, DeliveryAssignment, ""),
            Asset(DriverLoading, MapFleetKind.Driver, MapFleetAssetStatus.Operational, LoadingAssignment, HomeCity),
            Asset(DriverIdle, MapFleetKind.Driver, MapFleetAssetStatus.Operational, "", HomeCity),
            Asset(Trailer, MapFleetKind.Trailer, MapFleetAssetStatus.Operational, DeliveryAssignment, "")
        };

        static readonly MapRoadDeliveryItem[] Deliveries =
        {
            new MapRoadDeliveryItem(DeliveryId, "demo_contract_1", MapRoadLifecycle.Active, DeliveryOrigin, DeliveryDestination, TruckOnDelivery, "", false)
        };

        /// <summary>The demo fleet with <paramref name="selectedId"/> selected (none if unknown).</summary>
        public static MapFleetSnapshot Fleet(string selectedId = "")
        {
            return MapFleetSnapshot.Fixture(MapFleetStatus.Ready, Assets, selectedId);
        }

        /// <summary>The demo fleet's one active road delivery.</summary>
        public static MapRoadDeliverySnapshot Road()
        {
            return new MapRoadDeliverySnapshot(MapRoadDeliveryStatus.Ready, Deliveries, "", true);
        }

        static MapFleetAsset Asset(
            string id,
            MapFleetKind kind,
            MapFleetAssetStatus status,
            string assignment,
            string city,
            bool gps = false,
            double latitude = 0d,
            double longitude = 0d)
        {
            var available = status == MapFleetAssetStatus.Operational && string.IsNullOrEmpty(assignment);
            return new MapFleetAsset(id, kind, "", status, available, assignment, "", city, gps, latitude, gps, longitude);
        }
    }
}
