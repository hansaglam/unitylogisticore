using System.Collections.Generic;

namespace LogistiCore.Map
{
    public readonly struct MapJobsCandidateSlot
    {
        public MapJobsCandidateSlot(
            MapFleetKind kind,
            string assetId,
            bool inFleet,
            bool kindMatches,
            bool available,
            bool assigned,
            bool onRoad = false,
            bool unsuited = false)
        {
            OnRoad = onRoad;
            Unsuited = unsuited;
            Kind = kind;
            AssetId = assetId ?? "";
            InFleet = inFleet;
            KindMatches = kindMatches;
            Available = available;
            Assigned = assigned;
        }

        public MapFleetKind Kind { get; }
        public string AssetId { get; }
        public bool InFleet { get; }
        public bool KindMatches { get; }
        public bool Available { get; }
        public bool Assigned { get; }

        /// <summary>It is out on a running delivery.</summary>
        public bool OnRoad { get; }

        /// <summary>It is at home, but the backend did not list it for this job.</summary>
        public bool Unsuited { get; }
        public bool Selectable =>
            !string.IsNullOrEmpty(AssetId) && InFleet && KindMatches && Available && !Assigned && !OnRoad && !Unsuited;
        public bool MissingFromFleet => !string.IsNullOrEmpty(AssetId) && !InFleet;
    }

    /// <summary>
    /// Joins contract candidate document IDs to the trusted fleet snapshot.
    /// Does not invent GPS, capacity, or catalog display names.
    /// </summary>
    public static class MapJobsCandidateJoin
    {
        public static bool TryResolve(MapJobsItem item, MapFleetSnapshot fleet, out MapJobsCandidateSlot[] slots)
        {
            return TryResolve(item, fleet, default, out slots);
        }

        /// <summary>
        /// The rows of the truck &amp; driver step. With the backend's <see cref="MapJobsItem.Eligible"/>: those who can
        /// go first (its order; trucks, drivers, and trailers when the job needs one), then the company's others the same
        /// way with why they cannot. Without it, the one suggested pair.
        /// </summary>
        public static bool TryResolve(MapJobsItem item, MapFleetSnapshot fleet, MapRoadDeliverySnapshot deliveries, out MapJobsCandidateSlot[] slots)
        {
            slots = new MapJobsCandidateSlot[0];
            if (!item.HasStartCandidates)
                return false;
            if (item.EligiblePresent)
            {
                var rows = new List<MapJobsCandidateSlot>();
                AddFree(rows, item, MapFleetKind.Truck);
                AddFree(rows, item, MapFleetKind.Driver);
                if (item.RequiresTrailer)
                    AddFree(rows, item, MapFleetKind.Trailer);
                AddOthers(rows, item, fleet, deliveries, MapFleetKind.Truck);
                AddOthers(rows, item, fleet, deliveries, MapFleetKind.Driver);
                if (item.RequiresTrailer)
                    AddOthers(rows, item, fleet, deliveries, MapFleetKind.Trailer);
                slots = rows.ToArray();
                return true;
            }

            var count = item.RequiresTrailer ? 3 : 2;
            var resolved = new MapJobsCandidateSlot[count];
            if (!TrySlot(item, fleet, MapFleetKind.Driver, out resolved[0]))
                return false;
            if (!TrySlot(item, fleet, MapFleetKind.Truck, out resolved[1]))
                return false;
            if (item.RequiresTrailer && !TrySlot(item, fleet, MapFleetKind.Trailer, out resolved[2]))
                return false;
            slots = resolved;
            return true;
        }

        static void AddFree(List<MapJobsCandidateSlot> rows, MapJobsItem item, MapFleetKind kind)
        {
            // The backend's list decides, also when the fleet read is older than it (a truck bought a moment ago).
            for (var i = 0; i < item.Eligible.Length; i++)
            {
                if (item.Eligible[i].Kind == kind)
                    rows.Add(new MapJobsCandidateSlot(kind, item.Eligible[i].AssetId, true, true, true, false));
            }
        }

        static void AddOthers(List<MapJobsCandidateSlot> rows, MapJobsItem item, MapFleetSnapshot fleet, MapRoadDeliverySnapshot deliveries, MapFleetKind kind)
        {
            for (var i = 0; fleet.Assets != null && i < fleet.Assets.Length; i++)
            {
                var asset = fleet.Assets[i];
                if (asset.Kind != kind || item.IsEligible(kind, asset.AssetId))
                    continue;
                var onRoad = OnRoad(deliveries, asset.AssetId);
                var free = asset.Available && !asset.HasAssignment && asset.Status == MapFleetAssetStatus.Operational;
                rows.Add(new MapJobsCandidateSlot(kind, asset.AssetId, true, true, asset.Available, asset.HasAssignment, onRoad, !onRoad && free));
            }
        }

        static bool OnRoad(MapRoadDeliverySnapshot deliveries, string assetId)
        {
            for (var i = 0; deliveries.Items != null && i < deliveries.Items.Length; i++)
            {
                var item = deliveries.Items[i];
                if (item.Lifecycle == MapRoadLifecycle.Active && (item.TruckId == assetId || item.DriverId == assetId))
                    return true;
            }

            return false;
        }

        public static bool TrySlot(MapJobsItem item, MapFleetSnapshot fleet, MapFleetKind kind, out MapJobsCandidateSlot slot)
        {
            slot = default;
            if (!item.TryCandidate(kind, out var candidate))
                return false;
            if (fleet.Assets == null || !fleet.TryGet(candidate.AssetId, out var asset))
            {
                slot = new MapJobsCandidateSlot(kind, candidate.AssetId, false, false, false, false);
                return true;
            }

            var kindMatches = asset.Kind == kind;
            slot = new MapJobsCandidateSlot(
                kind,
                candidate.AssetId,
                true,
                kindMatches,
                kindMatches && asset.Available,
                asset.HasAssignment);
            return true;
        }

        public static bool IsListedCandidate(MapJobsItem item, string assetId)
        {
            if (string.IsNullOrEmpty(assetId) || item.Candidates == null)
                return false;
            for (var i = 0; i < item.Candidates.Length; i++)
            {
                if (item.Candidates[i].AssetId == assetId)
                    return true;
            }

            return false;
        }
    }
}
