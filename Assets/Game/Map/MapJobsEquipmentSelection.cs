using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Local equipment pick for an accepted contract. Not a startDelivery command.
    /// </summary>
    public static class MapJobsEquipmentSelection
    {
        static string _contractId = "";
        static string _truckId = "";
        static string _driverId = "";
        static string _trailerId = "";
        static string _preferredTruck = "";
        static string _preferredDriver = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Clear();
            ForgetPreferred();
        }

        /// <summary>
        /// The truck and driver just bought ("Find a job" in the shop): the next jobs open with them picked where the
        /// backend lists them, until they leave or the player goes. Only a pick; the player can change it.
        /// </summary>
        public static void Prefer(string truckId, string driverId)
        {
            Clear();
            _preferredTruck = truckId ?? "";
            _preferredDriver = driverId ?? "";
        }

        internal static void ForgetPreferred()
        {
            _preferredTruck = "";
            _preferredDriver = "";
        }

        /// <summary>A delivery left with these: a preference it used is done.</summary>
        internal static void Left(string truckId, string driverId)
        {
            if (_preferredTruck == truckId)
                _preferredTruck = "";
            if (_preferredDriver == driverId)
                _preferredDriver = "";
        }

        /// <summary>The truck and driver just bought, while they wait for their first job ("" when none).</summary>
        internal static string PreferredTruck => _preferredTruck;
        internal static string PreferredDriver => _preferredDriver;

        public static string ContractId => _contractId;
        public static string TruckId => _truckId;
        public static string DriverId => _driverId;
        public static string TrailerId => _trailerId;

        public static void Clear()
        {
            _contractId = "";
            _truckId = "";
            _driverId = "";
            _trailerId = "";
        }

        public static bool CanShow(MapJobsItem item, MapJobsSnapshot snapshot)
        {
            if (snapshot.Status != MapJobsStatus.Ready)
                return false;
            if (item.ContractStatus != MapJobContractStatus.Accepted || item.Expired)
                return false;
            if (item.DeliveryStatus == MapJobDeliveryStatus.Active)
                return false;
            return item.HasStartCandidates;
        }

        public static void Sync(MapJobsItem item, MapJobsSnapshot jobs, MapFleetSnapshot fleet)
        {
            if (!CanShow(item, jobs))
            {
                _contractId = item.ContractId ?? "";
                _truckId = "";
                _driverId = "";
                _trailerId = "";
                return;
            }

            if (_contractId != item.ContractId)
            {
                Clear();
                _contractId = item.ContractId ?? "";
            }

            if (!MapJobsCandidateJoin.TryResolve(item, fleet, out var slots))
            {
                _truckId = "";
                _driverId = "";
                _trailerId = "";
                return;
            }

            KeepOrAuto(ref _truckId, _preferredTruck, slots, MapFleetKind.Truck);
            // The driver just hired, else the one who came with the truck.
            KeepOrAuto(ref _driverId, _preferredDriver.Length > 0 ? _preferredDriver : MapFleetDuties.OwnDriver(fleet, _truckId), slots, MapFleetKind.Driver);
            if (item.RequiresTrailer)
                KeepOrAuto(ref _trailerId, "", slots, MapFleetKind.Trailer);
            else
                _trailerId = "";
        }

        public static bool TrySelect(MapJobsItem item, MapFleetSnapshot fleet, MapFleetKind kind, string assetId)
        {
            if (string.IsNullOrEmpty(assetId) || item.ContractStatus != MapJobContractStatus.Accepted)
                return false;
            if (item.EligiblePresent)
            {
                if (!item.IsEligible(kind, assetId))
                    return false;
            }
            else if (!item.TryCandidate(kind, out var candidate) || candidate.AssetId != assetId
                || !MapJobsCandidateJoin.TrySlot(item, fleet, kind, out var slot) || !slot.Selectable)
            {
                return false;
            }

            if (_contractId != item.ContractId)
            {
                Clear();
                _contractId = item.ContractId ?? "";
            }

            if (kind == MapFleetKind.Truck)
                _truckId = assetId;
            else if (kind == MapFleetKind.Driver)
                _driverId = assetId;
            else if (kind == MapFleetKind.Trailer)
                _trailerId = assetId;
            else
                return false;
            return true;
        }

        public static bool IsSelected(MapFleetKind kind, string assetId)
        {
            if (string.IsNullOrEmpty(assetId))
                return false;
            if (kind == MapFleetKind.Truck)
                return _truckId == assetId;
            if (kind == MapFleetKind.Driver)
                return _driverId == assetId;
            if (kind == MapFleetKind.Trailer)
                return _trailerId == assetId;
            return false;
        }

        /// <summary>The player's pick while it can still go, else the one just bought, else the first that can go.</summary>
        static void KeepOrAuto(ref string selected, string preferred, MapJobsCandidateSlot[] slots, MapFleetKind kind)
        {
            if (Selectable(slots, kind, selected))
                return;
            selected = "";
            if (Selectable(slots, kind, preferred))
            {
                selected = preferred;
                return;
            }

            for (var i = 0; i < slots.Length; i++)
            {
                if (slots[i].Kind == kind && slots[i].Selectable)
                {
                    selected = slots[i].AssetId;
                    return;
                }
            }
        }

        static bool Selectable(MapJobsCandidateSlot[] slots, MapFleetKind kind, string assetId)
        {
            for (var i = 0; i < slots.Length && !string.IsNullOrEmpty(assetId); i++)
            {
                if (slots[i].Kind == kind && slots[i].AssetId == assetId)
                    return slots[i].Selectable;
            }

            return false;
        }
    }
}
