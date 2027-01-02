using LogistiCore.Backend;

namespace LogistiCore.Map
{
    public static class ClientStoreBridge
    {
        public static MapFleetSnapshot Fleet(ClientFleetState state)
        {
            var assets = new MapFleetAsset[state.Items.Length];
            for (var i = 0; i < state.Items.Length; i++)
            {
                var row = state.Items[i];
                assets[i] = new MapFleetAsset(
                    row.AssetId,
                    MapFleetAsset.ParseKind(row.Kind),
                    row.CatalogId,
                    MapFleetAsset.ParseStatus(row.Status),
                    row.Available,
                    row.AssignmentId,
                    "",
                    "",
                    false,
                    0d,
                    false,
                    0d,
                    row.Plate,
                    row.DriverName,
                    row.PlateCountry,
                    row.OwnDriverId);
            }

            var status = MapFleetStatus.Ready;
            if (assets.Length == 0 || !state.HasCompany)
                status = MapFleetStatus.Empty;
            return new MapFleetSnapshot(status, status == MapFleetStatus.Empty ? new MapFleetAsset[0] : assets, "", false);
        }

        public static MapWarehouseSnapshot Warehouse(ClientWarehouseState state)
        {
            var items = new MapWarehouseItem[state.Items.Length];
            for (var i = 0; i < state.Items.Length; i++)
            {
                var row = state.Items[i];
                items[i] = new MapWarehouseItem(
                    row.WarehouseId,
                    row.CatalogId,
                    row.Type,
                    row.CityId,
                    row.Status == "out_of_service"
                        ? MapWarehouseSiteStatus.OutOfService
                        : MapWarehouseSiteStatus.Operational,
                    row.Level,
                    row.CapacityModelId,
                    row.CapacityUnits,
                    row.UsedCapacity,
                    true);
            }

            var status = items.Length == 0 ? MapWarehouseStatus.Empty : MapWarehouseStatus.Ready;
            if (!state.HasCompany)
                status = MapWarehouseStatus.Empty;
            return new MapWarehouseSnapshot(status, status == MapWarehouseStatus.Empty ? new MapWarehouseItem[0] : items, "", false);
        }

        public static MapJobsSnapshot Jobs(ClientContractPage page)
        {
            var items = new MapJobsItem[page.Items.Length];
            for (var i = 0; i < page.Items.Length; i++)
            {
                var row = page.Items[i];
                items[i] = new MapJobsItem(
                    row.ContractId,
                    MapJobsItem.ParseContract(row.Status),
                    row.Expired,
                    row.OriginCityId,
                    row.DestinationCityId,
                    row.CargoId,
                    row.Quantity,
                    row.Unit,
                    row.Reward,
                    row.Currency,
                    row.Scale,
                    "",
                    MapJobDeliveryStatus.None,
                    "",
                    "",
                    row.ExpiresAt,
                    "",
                    "",
                    "",
                    MapCandidates(row.CandidateAssets),
                    row.CandidateAssetsPresent,
                    row.ColdChain,
                    row.DistanceKm,
                    Route(row.Routing),
                    MapRouteChoiceBridge.Options(row.RouteOptions),
                    row.SelectedRouteId,
                    row.EligibleAssets != null ? MapCandidates(row.EligibleAssets) : null);
            }

            var status = items.Length == 0 ? MapJobsStatus.Empty : MapJobsStatus.Ready;
            return new MapJobsSnapshot(status, items, "", MapJobCategory.Available, false);
        }

        /// <summary>
        /// Completed rows of the page as delivery results, values exactly as the backend sent them.
        /// </summary>
        public static MapDeliveryResult[] CompletedResults(ClientDeliveryPage page)
        {
            if (page.Items == null || page.Items.Length == 0)
                return new MapDeliveryResult[0];

            var count = 0;
            for (var i = 0; i < page.Items.Length; i++)
            {
                if (IsCompleted(page.Items[i]))
                    count++;
            }

            var results = new MapDeliveryResult[count];
            var n = 0;
            for (var i = 0; i < page.Items.Length; i++)
            {
                var row = page.Items[i];
                if (!IsCompleted(row))
                    continue;
                results[n] = new MapDeliveryResult(
                    row.DeliveryId,
                    row.ContractId,
                    row.OriginCityId,
                    row.DestinationCityId,
                    row.CargoId,
                    row.Reward,
                    row.Currency,
                    row.Scale,
                    row.StartedAt,
                    row.ExpectedArrivalAt,
                    row.CompletedAt,
                    Settlement(row.Settlement),
                    row.ColdChain,
                    row.HasCompanyScoreDelta ? row.CompanyScoreDelta : MapDeliveryResult.NoCompanyScore,
                    MapRouteChoiceBridge.Plan(row.Plan, row.Routing.Kind).Delays,
                    reroutes: row.Plan.RerouteCount,
                    moment: row.Moment);
                n++;
            }

            return results;
        }

        /// <summary>
        /// The result card's row from a claimDeliveryReward answer: every amount from the answer, the route, times and
        /// delays from the delivery as it was read before the tap.
        /// </summary>
        internal static MapDeliveryResult Claim(MapRoadDeliveryItem delivery, string cargoId, bool coldChain, ClientDeliveryClaim claim)
        {
            return new MapDeliveryResult(
                claim.DeliveryId,
                delivery.ContractId,
                delivery.OriginCityId,
                delivery.DestinationCityId,
                cargoId,
                claim.Reward,
                claim.Currency,
                claim.Scale,
                delivery.StartedAt,
                delivery.ExpectedArrivalAt,
                claim.CompletedAt,
                Settlement(claim.Settlement),
                coldChain,
                claim.CompanyScoreDelta,
                delivery.Plan.Delays,
                claim.CityBonusCityId,
                claim.CityBonus,
                delivery.Plan.RerouteCount,
                delivery.Moment,
                claim.XpGained,
                claim.CityVisitCityId,
                claim.CityVisitXp);
        }

        static MapDeliverySettlement Settlement(ClientSettlement settlement)
        {
            if (!settlement.Present)
                return default;
            return new MapDeliverySettlement(
                settlement.GrossReward,
                settlement.FuelCost,
                settlement.DriverCost,
                settlement.MaintenanceCost,
                settlement.TollCost,
                settlement.TotalOperatingCosts,
                settlement.NetReward,
                settlement.Currency,
                settlement.Scale,
                settlement.WarehouseBonusBps,
                settlement.WarehouseBonus,
                settlement.SpeedPremiumBps,
                settlement.SpeedPremium);
        }

        static bool IsCompleted(ClientDeliveryRow row)
        {
            return row.Status == "completed"
                && !string.IsNullOrEmpty(row.DeliveryId)
                && !string.IsNullOrEmpty(row.ContractId);
        }

        public static MapRoadDeliverySnapshot Road(ClientDeliveryPage page)
        {
            var items = new MapRoadDeliveryItem[page.Items.Length];
            var count = 0;
            for (var i = 0; i < page.Items.Length; i++)
            {
                var row = page.Items[i];
                if (!ClientRoadFilter.CanPresentAsRoad(row))
                    continue;
                var kinds = new string[row.Assets.Length];
                var ids = new string[row.Assets.Length];
                for (var a = 0; a < row.Assets.Length; a++)
                {
                    kinds[a] = row.Assets[a].Kind;
                    ids[a] = row.Assets[a].AssetId;
                }

                items[count] = new MapRoadDeliveryItem(
                    row.DeliveryId,
                    row.ContractId,
                    MapRoadDeliveryItem.Parse(row.Status),
                    row.OriginCityId,
                    row.DestinationCityId,
                    MapRoadDeliveryItem.TruckFromAssets(kinds, ids),
                    row.ExpectedArrivalAt,
                    row.ArrivalReady,
                    row.DistanceKm,
                    Route(row.Routing),
                    MapRouteChoiceBridge.Plan(row.Plan, row.Routing.Kind),
                    row.RouteId,
                    row.StartedAt,
                    MapRoadDeliveryItem.DriverFromAssets(kinds, ids),
                    MapRouteChoiceBridge.Upcoming(row.Upcoming),
                    Settlement(row.Settlement),
                    row.ColdChain,
                    row.Moment);
                count++;
            }

            if (count != items.Length)
            {
                var trimmed = new MapRoadDeliveryItem[count];
                for (var i = 0; i < count; i++)
                    trimmed[i] = items[i];
                items = trimmed;
            }

            var status = items.Length == 0 ? MapRoadDeliveryStatus.Empty : MapRoadDeliveryStatus.Ready;
            return new MapRoadDeliverySnapshot(status, items, "", false, CompletedResults(page));
        }

        static MapRouteRef Route(ClientRouting routing)
        {
            return routing.HasEdges ? new MapRouteRef(routing.NodeIds, routing.EdgeIds) : default;
        }

        /// <summary>True for a catalog city, by its İ2 id or its old id.</summary>
        public static bool CityKnown(string cityId)
        {
            return MapCities.TryGet(cityId, out _);
        }

        static MapJobCandidate[] MapCandidates(ClientDeliveryAsset[] assets)
        {
            if (assets == null || assets.Length == 0)
                return new MapJobCandidate[0];
            var mapped = new MapJobCandidate[assets.Length];
            for (var i = 0; i < assets.Length; i++)
            {
                mapped[i] = new MapJobCandidate(
                    assets[i].AssetId,
                    MapFleetAsset.ParseKind(assets[i].Kind));
            }

            return mapped;
        }
    }
}
