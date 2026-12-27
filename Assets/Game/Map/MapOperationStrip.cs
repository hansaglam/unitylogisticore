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
            // A player who is still founding the company has no deliveries to read: the refused reads of those first seconds
            // are no failure, and the name screen does not begin with an error beside it (played on the local server, 27 Dec).
            if (Founding(MapCompanySetup.Step))
            {
                _known = false;
                return MapOperationSnapshot.Unconfigured();
            }

            if (MapCompanyStore.HasTrusted)
                return Settled(MapRoadDeliveryStore.Current);
            _known = false;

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

        /// <summary>From the name screen to the last starter command; a server that is away has the connection card.</summary>
        internal static bool Founding(CompanySetupStep step)
        {
            return step >= CompanySetupStep.NeedName && step < CompanySetupStep.Done;
        }

        static bool _known;
        static MapOperationSnapshot _last;

        /// <summary>A list being read again keeps showing the last answer: the line does not blink at every refresh.</summary>
        internal static MapOperationSnapshot Settled(MapRoadDeliverySnapshot road)
        {
            var now = FromDeliveries(road);
            if (now.Status == MapOperationStatus.Loading)
                return _known ? _last : now;
            _known = now.Status != MapOperationStatus.Error;
            _last = now;
            return now;
        }

        /// <summary>
        /// The player's deliveries on the road, as the backend listed them. "No active operations" is said only for a
        /// list that was read and is empty: a read that failed, or is still on its way, says that instead (27 Dec: after
        /// a start without network the line said "none" over two trucks that were waiting with their rewards). Asked
        /// every frame: allocates nothing.
        /// </summary>
        internal static MapOperationSnapshot FromDeliveries(MapRoadDeliverySnapshot road)
        {
            var count = road.Synthetic || road.Items == null ? 0 : road.Items.Length;
            if (count == 0 && !road.Synthetic && road.Status == MapRoadDeliveryStatus.Error)
                return MapOperationSnapshot.Error();
            if (count == 0 && !road.Synthetic && road.Status != MapRoadDeliveryStatus.Empty && road.Status != MapRoadDeliveryStatus.Ready)
                return MapOperationSnapshot.Loading();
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
            _known = false;
            _last = default;
        }
    }
}
