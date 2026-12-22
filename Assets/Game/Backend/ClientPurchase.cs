namespace LogistiCore.Backend
{
    /// <summary>What a shop purchase answered (COMMERCE_CONTRACT): which offer, and the assets it gave. Names and plates are read from the fleet.</summary>
    public readonly struct ClientPurchase
    {
        public ClientPurchase(string offerId, string truckId, string driverId)
        {
            OfferId = offerId ?? "";
            TruckId = truckId ?? "";
            DriverId = driverId ?? "";
        }

        public string OfferId { get; }
        public string TruckId { get; }
        public string DriverId { get; }

        /// <summary>Reads a buyTruckWithDriver or hireDriver result; false when it does not confirm a purchase.</summary>
        public static bool TryParse(string callable, object result, out ClientPurchase purchase)
        {
            purchase = default;
            if (!ClientValue.TryMap(result, out var map)
                || !Id(map, "offerId", out var offerId)
                || !ClientValue.TryString(ClientValue.Get(map, "status"), out var status)
                || status != "consumed"
                || !ClientValue.TryString(ClientValue.Get(map, "kind"), out var kind)
                || kind != callable)
                return false;
            if (callable == ClientCallableCatalog.HireDriver)
            {
                if (!Id(map, "targetId", out var hired))
                    return false;
                purchase = new ClientPurchase(offerId, "", hired);
                return true;
            }

            if (!Id(map, "truckId", out var truck) || !Id(map, "driverId", out var driver))
                return false;
            purchase = new ClientPurchase(offerId, truck, driver);
            return true;
        }

        static bool Id(System.Collections.IDictionary map, string key, out string id)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out id) && id.Length > 0;
        }
    }
}
