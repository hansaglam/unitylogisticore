namespace LogistiCore.Map
{
    /// <summary>
    /// What a fleet asset is doing, as the Fleet screen labels it: Active, On delivery, In maintenance
    /// or Idle (Aktif, Sevkiyatta, Bakımda, Boşta).
    /// </summary>
    public enum MapFleetDuty
    {
        Unknown = 0,
        Idle = 1,
        Active = 2,
        OnDelivery = 3,
        Maintenance = 4
    }

    /// <summary>
    /// Reads a duty label from what the backend already said: the asset's status and assignment
    /// (getMyFleetState) and the active road deliveries (getMyDeliveries). Nothing is decided here:
    /// out_of_service is "In maintenance", an assignment whose truck has an active delivery is
    /// "On delivery", any other assignment is "Active" (working, e.g. loading at the facility), and an
    /// available asset is "Idle". Allocates nothing.
    /// </summary>
    public static class MapFleetDuties
    {
        public static MapFleetDuty Of(MapFleetSnapshot fleet, MapFleetAsset asset, MapRoadDeliverySnapshot deliveries)
        {
            return Of(fleet, asset, deliveries, out _);
        }

        /// <summary>The duty, and the active delivery the asset is on (default when none).</summary>
        public static MapFleetDuty Of(MapFleetSnapshot fleet, MapFleetAsset asset, MapRoadDeliverySnapshot deliveries, out MapRoadDeliveryItem delivery)
        {
            delivery = default;
            if (asset.Status == MapFleetAssetStatus.OutOfService)
                return MapFleetDuty.Maintenance;
            if (TryDelivery(fleet, asset, deliveries, out delivery))
                return MapFleetDuty.OnDelivery;
            if (asset.HasAssignment)
                return MapFleetDuty.Active;
            if (asset.Available && asset.Status == MapFleetAssetStatus.Operational)
                return MapFleetDuty.Idle;
            return MapFleetDuty.Unknown;
        }

        /// <summary>
        /// The active delivery the asset is on: a truck's own delivery, or for a driver or trailer the
        /// delivery of the truck in the same assignment.
        /// </summary>
        public static bool TryDelivery(MapFleetSnapshot fleet, MapFleetAsset asset, MapRoadDeliverySnapshot deliveries, out MapRoadDeliveryItem delivery)
        {
            delivery = default;
            var items = deliveries.Items;
            if (items == null || items.Length == 0 || string.IsNullOrEmpty(asset.AssetId))
                return false;

            var truckId = asset.AssetId;
            if (asset.Kind != MapFleetKind.Truck)
            {
                if (!asset.HasAssignment || !TryPartner(fleet, asset, MapFleetKind.Truck, out var truck))
                    return false;
                truckId = truck.AssetId;
            }

            for (var i = 0; i < items.Length; i++)
            {
                if (items[i].Lifecycle == MapRoadLifecycle.Active && items[i].TruckId == truckId)
                {
                    delivery = items[i];
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Another asset of <paramref name="kind"/> in the same assignment (the truck's driver, the
        /// driver's truck). False when the asset has no assignment or nothing shares it.
        /// </summary>
        public static bool TryPartner(MapFleetSnapshot fleet, MapFleetAsset asset, MapFleetKind kind, out MapFleetAsset partner)
        {
            partner = default;
            var assets = fleet.Assets;
            if (!asset.HasAssignment || assets == null)
                return false;

            for (var i = 0; i < assets.Length; i++)
            {
                if (assets[i].Kind == kind && assets[i].AssetId != asset.AssetId && assets[i].AssignmentId == asset.AssignmentId)
                {
                    partner = assets[i];
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Who belongs to whom while neither works (owner, 2 January 2027): the free driver that came with a free truck, the
        /// free truck a free driver came with. The backend named the pair; it is only shown and suggested first.
        /// </summary>
        public static bool TryOwn(MapFleetSnapshot fleet, MapFleetAsset asset, MapFleetKind kind, out MapFleetAsset own)
        {
            own = default;
            var assets = fleet.Assets;
            if (assets == null || asset.HasAssignment || kind == asset.Kind || kind == MapFleetKind.Trailer || asset.Kind == MapFleetKind.Trailer)
                return false;
            for (var i = 0; i < assets.Length; i++)
            {
                var other = assets[i];
                var pair = asset.Kind == MapFleetKind.Truck ? asset.OwnDriverId : other.OwnDriverId;
                if (other.Kind != kind || other.HasAssignment || string.IsNullOrEmpty(pair)
                    || pair != (asset.Kind == MapFleetKind.Truck ? other.AssetId : asset.AssetId))
                    continue;
                own = other;
                return true;
            }

            return false;
        }

        /// <summary>The driver that came with the truck; empty when none did.</summary>
        public static string OwnDriver(MapFleetSnapshot fleet, string truckId)
        {
            return !string.IsNullOrEmpty(truckId) && fleet.TryGet(truckId, out var truck) ? truck.OwnDriverId ?? "" : "";
        }

        /// <summary>Whether the driver came with a truck that stands free: another truck takes somebody else first.</summary>
        public static bool BelongsToFreeTruck(MapFleetSnapshot fleet, string driverId)
        {
            return !string.IsNullOrEmpty(driverId) && fleet.TryGet(driverId, out var driver) && TryOwn(fleet, driver, MapFleetKind.Truck, out _);
        }

        /// <summary>The asset's 1-based number among its kind, in snapshot order ("Truck 2"); 0 when absent.</summary>
        public static int Number(MapFleetSnapshot fleet, MapFleetAsset asset)
        {
            var assets = fleet.Assets;
            if (assets == null)
                return 0;

            var n = 0;
            for (var i = 0; i < assets.Length; i++)
            {
                if (assets[i].Kind != asset.Kind)
                    continue;
                n++;
                if (assets[i].AssetId == asset.AssetId)
                    return n;
            }

            return 0;
        }
    }
}
