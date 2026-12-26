using LogistiCore.Backend;

namespace LogistiCore.Map
{
    /// <summary>
    /// One getMyDeliveries row. Transport mode is not a documented field.
    /// </summary>
    public readonly struct MapRoadDeliveryItem
    {
        public MapRoadDeliveryItem(
            string deliveryId,
            string contractId,
            MapRoadLifecycle lifecycle,
            string originCityId,
            string destinationCityId,
            string truckId,
            string expectedArrivalAt,
            bool arrivalReady,
            int distanceKm = MapJobsItem.NoDistance,
            MapRouteRef route = default,
            MapDeliveryPlan plan = default,
            string routeId = "",
            string startedAt = "",
            string driverId = "",
            MapUpcomingEvent upcoming = default,
            MapDeliverySettlement settlement = default,
            bool cold = false,
            ClientRoadMoment moment = null)
        {
            Moment = moment;
            Cold = cold;
            Settlement = settlement;
            Upcoming = upcoming;
            DeliveryId = deliveryId ?? "";
            ContractId = contractId ?? "";
            Lifecycle = lifecycle;
            OriginCityId = originCityId ?? "";
            DestinationCityId = destinationCityId ?? "";
            TruckId = truckId ?? "";
            ExpectedArrivalAt = expectedArrivalAt ?? "";
            ArrivalReady = arrivalReady;
            DistanceKm = distanceKm < 0 ? MapJobsItem.NoDistance : distanceKm;
            Route = route;
            Plan = plan;
            RouteId = routeId ?? "";
            StartedAt = startedAt ?? "";
            DriverId = driverId ?? "";
        }

        /// <summary>The backend's <c>coldChain</c>: the load needs the cold, so the map shows a cold trailer.</summary>
        public bool Cold { get; }
        public string DeliveryId { get; }
        public string ContractId { get; }
        public MapRoadLifecycle Lifecycle { get; }
        public string OriginCityId { get; }
        public string DestinationCityId { get; }
        public string TruckId { get; }
        public string ExpectedArrivalAt { get; }
        public bool ArrivalReady { get; }

        /// <summary>The backend's route length in km, shown as it is; −1 when absent.</summary>
        public int DistanceKm { get; }

        /// <summary>The pinned corridors to draw (İ2 network contracts only).</summary>
        public MapRouteRef Route { get; }

        /// <summary>İ3 plan of a v3 delivery (arrival times, delays, reroutes); not present for older deliveries.</summary>
        public MapDeliveryPlan Plan { get; }

        /// <summary>The delivery's current route id (the last leg's), as the backend sent it.</summary>
        public string RouteId { get; }

        /// <summary>The backend's trusted start time (ISO UTC) as it sent it; empty when absent (fb8 2: the map truck).</summary>
        public string StartedAt { get; }

        /// <summary>The delivery's driver asset id from its assets; empty when absent.</summary>
        public string DriverId { get; }

        /// <summary>İ10: the next road event ahead of the truck; not present without one.</summary>
        public MapUpcomingEvent Upcoming { get; }

        /// <summary>The delivery's current settlement as the backend sent it; not present for older deliveries.</summary>
        public MapDeliverySettlement Settlement { get; }

        /// <summary>What happens to this truck on its way, to answer or answered; null without one.</summary>
        public ClientRoadMoment Moment { get; }

        public bool HasTruck => !string.IsNullOrEmpty(TruckId);
        public bool HasArrival => !string.IsNullOrEmpty(ExpectedArrivalAt);
        public bool HasOriginCity => MapCities.TryGet(OriginCityId, out _);
        public bool HasDestinationCity => MapCities.TryGet(DestinationCityId, out _);

        public static MapRoadLifecycle Parse(string status)
        {
            if (status == "active")
                return MapRoadLifecycle.Active;
            if (status == "completed")
                return MapRoadLifecycle.Completed;
            return MapRoadLifecycle.Unknown;
        }

        public static string TruckFromAssets(string[] kinds, string[] ids)
        {
            return AssetFrom(kinds, ids, "truck");
        }

        public static string DriverFromAssets(string[] kinds, string[] ids)
        {
            return AssetFrom(kinds, ids, "driver");
        }

        static string AssetFrom(string[] kinds, string[] ids, string kind)
        {
            if (kinds == null || ids == null)
                return "";
            var n = kinds.Length < ids.Length ? kinds.Length : ids.Length;
            for (var i = 0; i < n; i++)
            {
                if (kinds[i] == kind)
                    return ids[i] ?? "";
            }

            return "";
        }
    }
}
