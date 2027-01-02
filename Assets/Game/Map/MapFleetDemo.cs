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
            Asset(TruckOnDelivery, MapFleetKind.Truck, MapFleetAssetStatus.Operational, DeliveryAssignment, "", true, 40.10d, 31.20d, "06 LC 01"),
            Asset(TruckLoading, MapFleetKind.Truck, MapFleetAssetStatus.Operational, LoadingAssignment, HomeCity, identity: "06 LC 02"),
            Asset(TruckIdle, MapFleetKind.Truck, MapFleetAssetStatus.Operational, "", HomeCity, identity: "06 LC 03"),
            Asset(TruckMaintenance, MapFleetKind.Truck, MapFleetAssetStatus.OutOfService, "", HomeCity, identity: "06 LC 04"),
            Asset(DriverOnDelivery, MapFleetKind.Driver, MapFleetAssetStatus.Operational, DeliveryAssignment, "", identity: "Murat K."),
            Asset(DriverLoading, MapFleetKind.Driver, MapFleetAssetStatus.Operational, LoadingAssignment, HomeCity, identity: "Zeynep A."),
            Asset(DriverIdle, MapFleetKind.Driver, MapFleetAssetStatus.Operational, "", HomeCity, identity: "Kerem T."),
            Asset(Trailer, MapFleetKind.Trailer, MapFleetAssetStatus.Operational, DeliveryAssignment, "")
        };

        static readonly MapRoadDeliveryItem[] Deliveries =
        {
            new MapRoadDeliveryItem(DeliveryId, "demo_contract_1", MapRoadLifecycle.Active, DeliveryOrigin, DeliveryDestination, TruckOnDelivery, "", false)
        };

        /// <summary>The demo fleet, with what the demo shop sold, and <paramref name="selectedId"/> selected (none if unknown).</summary>
        public static MapFleetSnapshot Fleet(string selectedId = "")
        {
            var bought = MapShopDemo.Assets;
            if (bought.Count == 0)
                return MapFleetSnapshot.Fixture(MapFleetStatus.Ready, Assets, selectedId);
            var all = new MapFleetAsset[Assets.Length + bought.Count];
            Assets.CopyTo(all, 0);
            for (var i = 0; i < bought.Count; i++)
                all[Assets.Length + i] = bought[i];
            return MapFleetSnapshot.Fixture(MapFleetStatus.Ready, all, selectedId);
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
            double longitude = 0d,
            string identity = "")
        {
            // identity: a fictional plate (truck) or driver name (driver) in the backend's format; demo only.
            var available = status == MapFleetAssetStatus.Operational && string.IsNullOrEmpty(assignment);
            return new MapFleetAsset(id, kind, "", status, available, assignment, "", city, gps, latitude, gps, longitude, identity, identity, MapDispatchDemo.PlateCountry);
        }
    }
}
