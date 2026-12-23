using LogistiCore.Backend;
using LogistiCore.Localization;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// One source of truth for the map footer. Live operations are not invented.
    /// Firebase Ready still means unconfigured operations until a read model exists.
    /// </summary>
    public static class MapOperationStrip
    {
        static bool _hasOverride;
        static MapOperationSnapshot _override;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ClearOverride();
        }

        public static bool HasOverride => _hasOverride;

        public static MapOperationSnapshot Current
        {
            get
            {
                if (_hasOverride)
                    return _override;

                return FromBackend(FirebaseClient.Current);
            }
        }

        public static MapOperationSnapshot FromBackend(ClientBackendStatus status)
        {
            if (MapCompanyStore.HasTrusted)
                return FromDeliveries(MapRoadDeliveryStore.Current);

            switch (status.Phase)
            {
                case ClientBackendPhase.Starting:
                    return MapOperationSnapshot.Loading();
                case ClientBackendPhase.Failed:
                    return MapOperationSnapshot.Error();
                default:
                    return MapOperationSnapshot.Unconfigured();
            }
        }

        /// <summary>The player's deliveries on the road, as the backend listed them. Asked every frame: allocates nothing.</summary>
        internal static MapOperationSnapshot FromDeliveries(MapRoadDeliverySnapshot road)
        {
            var count = road.Synthetic || road.Items == null ? 0 : road.Items.Length;
            if (count == 0)
                return MapOperationSnapshot.VerifiedRead(MapOperationStatus.Idle);
            if (count > 1)
                return MapOperationSnapshot.VerifiedRead(MapOperationStatus.MultipleActive, count);
            return MapOperationSnapshot.VerifiedRead(
                MapOperationStatus.SingleActive, 1, CityName(road.Items[0].OriginCityId), CityName(road.Items[0].DestinationCityId));
        }

        static string CityName(string cityId)
        {
            return MapCities.TryGet(cityId, out var city) ? MapCities.Name(city, LocaleService.CurrentCode) : "";
        }

        public static void Override(MapOperationSnapshot snapshot)
        {
            _override = snapshot;
            _hasOverride = true;
        }

        public static void ClearOverride()
        {
            _hasOverride = false;
            _override = default;
        }
    }
}
