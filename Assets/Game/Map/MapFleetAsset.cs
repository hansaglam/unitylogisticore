namespace LogistiCore.Map
{
    /// <summary>
    /// Presentation row for one getMyFleetState item. Location and capacity are optional
    /// and stay empty unless the snapshot actually supplied them.
    /// </summary>
    public readonly struct MapFleetAsset
    {
        public MapFleetAsset(
            string assetId,
            MapFleetKind kind,
            string catalogId,
            MapFleetAssetStatus status,
            bool available,
            string assignmentId,
            string capacity,
            string locationCityId,
            bool hasLatitude,
            double latitude,
            bool hasLongitude,
            double longitude,
            string plate = "",
            string driverName = "",
            string plateCountry = "",
            string ownDriverId = "")
        {
            OwnDriverId = kind == MapFleetKind.Truck ? ownDriverId ?? "" : "";
            PlateCountry = kind == MapFleetKind.Truck ? plateCountry ?? "" : "";
            AssetId = assetId ?? "";
            Kind = kind;
            CatalogId = catalogId ?? "";
            Status = status;
            Available = available;
            AssignmentId = assignmentId ?? "";
            Capacity = capacity ?? "";
            LocationCityId = locationCityId ?? "";
            HasLatitude = hasLatitude;
            Latitude = latitude;
            HasLongitude = hasLongitude;
            Longitude = longitude;
            Plate = kind == MapFleetKind.Truck ? plate ?? "" : "";
            DriverName = kind == MapFleetKind.Driver ? driverName ?? "" : "";
        }

        public string AssetId { get; }
        public MapFleetKind Kind { get; }
        public string CatalogId { get; }
        public MapFleetAssetStatus Status { get; }
        public bool Available { get; }
        public string AssignmentId { get; }
        public string Capacity { get; }
        public string LocationCityId { get; }
        public bool HasLatitude { get; }
        public double Latitude { get; }
        public bool HasLongitude { get; }
        public double Longitude { get; }

        /// <summary>The backend's fictional plate of a truck ("06 LC 01"); empty when the read has none.</summary>
        public string Plate { get; }

        /// <summary>The country on the plate's band ("TR"); empty when the read has none.</summary>
        public string PlateCountry { get; }

        /// <summary>The backend's fictional name of a driver ("Murat K."); empty when the read has none.</summary>
        public string DriverName { get; }

        /// <summary>The driver that came with this truck, as the backend says; empty when none did.</summary>
        public string OwnDriverId { get; }

        /// <summary>
        /// The plate of a truck or the name of a driver as the backend sent it, else empty (the caller keeps its generic
        /// label). Never derived on the client.
        /// </summary>
        public string Identity => Kind == MapFleetKind.Truck ? Plate : Kind == MapFleetKind.Driver ? DriverName : "";

        public string DisplayName => string.IsNullOrEmpty(CatalogId) ? AssetId : CatalogId;
        public bool IsVehicle => Kind == MapFleetKind.Truck;
        public bool HasAssignment => !string.IsNullOrEmpty(AssignmentId);
        public bool HasCapacity => !string.IsNullOrEmpty(Capacity);
        public bool HasKnownCity => MapCities.TryGet(LocationCityId, out _);
        public bool HasGps
        {
            get
            {
                if (!HasLatitude || !HasLongitude)
                    return false;
                return Latitude >= -90d && Latitude <= 90d && Longitude >= -180d && Longitude <= 180d;
            }
        }

        public static MapFleetKind ParseKind(string kind)
        {
            if (kind == "truck")
                return MapFleetKind.Truck;
            if (kind == "driver")
                return MapFleetKind.Driver;
            if (kind == "trailer")
                return MapFleetKind.Trailer;
            return MapFleetKind.Unknown;
        }

        public static MapFleetAssetStatus ParseStatus(string status)
        {
            if (status == "operational")
                return MapFleetAssetStatus.Operational;
            if (status == "out_of_service")
                return MapFleetAssetStatus.OutOfService;
            return MapFleetAssetStatus.Unknown;
        }
    }
}
