namespace LogistiCore.Map
{
    public readonly struct MapJobCandidate
    {
        public MapJobCandidate(string assetId, MapFleetKind kind)
        {
            AssetId = assetId ?? "";
            Kind = kind;
        }

        public string AssetId { get; }
        public MapFleetKind Kind { get; }
    }

    /// <summary>
    /// One getMyContracts row, with optional getMyDeliveries fields kept separate.
    /// Reward stays a decimal string. No float conversion.
    /// </summary>
    public readonly struct MapJobsItem
    {
        public MapJobsItem(
            string contractId,
            MapJobContractStatus contractStatus,
            bool expired,
            string originCityId,
            string destinationCityId,
            string cargoId,
            string quantity,
            string unit,
            string reward,
            string currency,
            int scale,
            string deliveryId,
            MapJobDeliveryStatus deliveryStatus,
            string expectedArrivalAt,
            string assignedVehicleId,
            string expiresAt = "",
            string requirementTruck = "",
            string requirementDriver = "",
            string requirementTrailer = "",
            MapJobCandidate[] candidates = null,
            bool candidatesPresent = false,
            bool coldChain = false,
            int distanceKm = NoDistance,
            MapRouteRef route = default,
            MapRouteOption[] routeOptions = null,
            string selectedRouteId = "",
            MapJobCandidate[] eligible = null)
        {
            Eligible = eligible;
            ContractId = contractId ?? "";
            ContractStatus = contractStatus;
            Expired = expired;
            OriginCityId = originCityId ?? "";
            DestinationCityId = destinationCityId ?? "";
            CargoId = cargoId ?? "";
            Quantity = quantity ?? "";
            Unit = unit ?? "";
            Reward = reward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            DeliveryId = deliveryId ?? "";
            DeliveryStatus = deliveryStatus;
            ExpectedArrivalAt = expectedArrivalAt ?? "";
            AssignedVehicleId = assignedVehicleId ?? "";
            ExpiresAt = expiresAt ?? "";
            RequirementTruck = requirementTruck ?? "";
            RequirementDriver = requirementDriver ?? "";
            RequirementTrailer = requirementTrailer ?? "";
            Candidates = candidates ?? new MapJobCandidate[0];
            CandidatesPresent = candidatesPresent;
            ColdChain = coldChain;
            DistanceKm = distanceKm < 0 ? NoDistance : distanceKm;
            Route = route;
            RouteOptions = routeOptions ?? new MapRouteOption[0];
            SelectedRouteId = selectedRouteId ?? "";
        }

        public const int NoDistance = -1;

        public string ContractId { get; }
        public MapJobContractStatus ContractStatus { get; }
        public bool Expired { get; }
        public string OriginCityId { get; }
        public string DestinationCityId { get; }
        public string CargoId { get; }
        public string Quantity { get; }
        public string Unit { get; }
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }
        public string DeliveryId { get; }
        public MapJobDeliveryStatus DeliveryStatus { get; }
        public string ExpectedArrivalAt { get; }
        public string AssignedVehicleId { get; }
        public string ExpiresAt { get; }
        public string RequirementTruck { get; }
        public string RequirementDriver { get; }
        public string RequirementTrailer { get; }
        public MapJobCandidate[] Candidates { get; }
        public bool CandidatesPresent { get; }

        /// <summary>
        /// The free trucks and drivers the backend says can do this job, in its order; null when it did not say (then
        /// only <see cref="Candidates"/> can be picked). The client never decides who fits.
        /// </summary>
        public MapJobCandidate[] Eligible { get; }
        public bool EligiblePresent => Eligible != null;

        public bool IsEligible(MapFleetKind kind, string assetId)
        {
            for (var i = 0; Eligible != null && i < Eligible.Length; i++)
            {
                if (Eligible[i].Kind == kind && Eligible[i].AssetId == assetId)
                    return true;
            }

            return false;
        }

        /// <summary>The backend listed at least one free asset of the kind for this job.</summary>
        public bool HasEligible(MapFleetKind kind)
        {
            for (var i = 0; Eligible != null && i < Eligible.Length; i++)
            {
                if (Eligible[i].Kind == kind)
                    return true;
            }

            return false;
        }

        /// <summary>Cold cargo (soğuk yük), the backend's contract flag. Shown as a label only.</summary>
        public bool ColdChain { get; }

        /// <summary>The backend's route length in km, shown as it is; <see cref="NoDistance"/> when absent.</summary>
        public int DistanceKm { get; }
        public bool HasDistance => DistanceKm >= 0;

        /// <summary>The pinned corridors to draw (İ2 network contracts only).</summary>
        public MapRouteRef Route { get; }

        /// <summary>
        /// İ3 route options of a v3/v4 contract, backend order: 2–3, or from İ6 (<c>minRouteOptions: 1</c>) a single
        /// route when the map has no alternative; empty for older contracts.
        /// </summary>
        public MapRouteOption[] RouteOptions { get; }

        /// <summary>The route the backend recorded at accept (v3); empty on an offer.</summary>
        public string SelectedRouteId { get; }

        /// <summary>
        /// The contract carries route options (v3/v4): the card shows the route step and the chosen id travels with
        /// accept and start. With one option (<see cref="HasSingleRoute"/>) that route is preselected.
        /// </summary>
        public bool HasRouteChoice => RouteOptions.Length >= 1;

        /// <summary>İ6: the backend offers this job on one route only; it is preselected, there is nothing to pick.</summary>
        public bool HasSingleRoute => RouteOptions.Length == 1;

        public bool TryRouteOption(string routeId, out MapRouteOption option)
        {
            for (var i = 0; i < RouteOptions.Length; i++)
            {
                if (!string.IsNullOrEmpty(routeId) && RouteOptions[i].RouteId == routeId)
                {
                    option = RouteOptions[i];
                    return true;
                }
            }

            option = default;
            return false;
        }

        public bool RequiresTrailer
        {
            get
            {
                for (var i = 0; i < Candidates.Length; i++)
                {
                    if (Candidates[i].Kind == MapFleetKind.Trailer)
                        return true;
                }

                return false;
            }
        }
        public bool HasStartCandidates
        {
            get
            {
                if (EligiblePresent)
                    return true;
                return CandidatesPresent
                    && TryCandidate(MapFleetKind.Driver, out _)
                    && TryCandidate(MapFleetKind.Truck, out _)
                    && (!RequiresTrailer || TryCandidate(MapFleetKind.Trailer, out _));
            }
        }

        public bool HasReward => !string.IsNullOrEmpty(Reward);
        public bool HasSafeReward => MapJobsMoney.TryFormat(Reward, Currency, Scale, ".", out _);
        public bool HasCargo => !string.IsNullOrEmpty(CargoId);
        public bool HasQuantity => !string.IsNullOrEmpty(Quantity);
        public bool HasArrival => !string.IsNullOrEmpty(ExpectedArrivalAt);
        public bool HasOfferExpiry => ContractStatus == MapJobContractStatus.Offered && !string.IsNullOrEmpty(ExpiresAt);
        public bool HasVehicle => !string.IsNullOrEmpty(AssignedVehicleId);
        public bool HasRequirements =>
            !string.IsNullOrEmpty(RequirementTruck)
            || !string.IsNullOrEmpty(RequirementDriver)
            || !string.IsNullOrEmpty(RequirementTrailer);
        public bool HasOriginCity => MapCities.TryGet(OriginCityId, out _);
        public bool HasDestinationCity => MapCities.TryGet(DestinationCityId, out _);

        public string RewardDisplay
        {
            get
            {
                return MapJobsMoney.TryFormat(Reward, Currency, Scale, ".", out var text) ? text : "";
            }
        }

        public string RouteLabel
        {
            get
            {
                var origin = string.IsNullOrEmpty(OriginCityId) ? "" : OriginCityId;
                var dest = string.IsNullOrEmpty(DestinationCityId) ? "" : DestinationCityId;
                if (origin.Length == 0 && dest.Length == 0)
                    return ContractId;
                if (origin.Length == 0)
                    return dest;
                if (dest.Length == 0)
                    return origin;
                return origin + " → " + dest;
            }
        }

        public bool InCategory(MapJobCategory category)
        {
            switch (category)
            {
                case MapJobCategory.Available:
                    return ContractStatus == MapJobContractStatus.Offered && !Expired;
                case MapJobCategory.Active:
                    return ContractStatus == MapJobContractStatus.Accepted
                        || ContractStatus == MapJobContractStatus.InProgress
                        || DeliveryStatus == MapJobDeliveryStatus.Active
                        || ContractStatus == MapJobContractStatus.Unknown;
                default:
                    return ContractStatus == MapJobContractStatus.Completed
                        || ContractStatus == MapJobContractStatus.Failed
                        || (ContractStatus == MapJobContractStatus.Offered && Expired);
            }
        }

        public MapJobsItem WithDelivery(
            string deliveryId,
            MapJobDeliveryStatus deliveryStatus,
            string expectedArrivalAt,
            string assignedVehicleId)
        {
            return new MapJobsItem(
                ContractId,
                ContractStatus,
                Expired,
                OriginCityId,
                DestinationCityId,
                CargoId,
                Quantity,
                Unit,
                Reward,
                Currency,
                Scale,
                deliveryId,
                deliveryStatus,
                expectedArrivalAt,
                assignedVehicleId,
                ExpiresAt,
                RequirementTruck,
                RequirementDriver,
                RequirementTrailer,
                Candidates,
                CandidatesPresent,
                ColdChain,
                DistanceKm,
                Route,
                RouteOptions,
                SelectedRouteId,
                Eligible);
        }

        public bool TryCandidate(MapFleetKind kind, out MapJobCandidate candidate)
        {
            for (var i = 0; i < Candidates.Length; i++)
            {
                if (Candidates[i].Kind == kind)
                {
                    candidate = Candidates[i];
                    return !string.IsNullOrEmpty(Candidates[i].AssetId);
                }
            }

            candidate = default;
            return false;
        }

        public static MapJobContractStatus ParseContract(string status)
        {
            if (status == "offered")
                return MapJobContractStatus.Offered;
            if (status == "accepted")
                return MapJobContractStatus.Accepted;
            if (status == "in_progress")
                return MapJobContractStatus.InProgress;
            if (status == "completed")
                return MapJobContractStatus.Completed;
            if (status == "failed")
                return MapJobContractStatus.Failed;
            return MapJobContractStatus.Unknown;
        }

        public static MapJobDeliveryStatus ParseDelivery(string status)
        {
            if (status == "active")
                return MapJobDeliveryStatus.Active;
            if (status == "completed")
                return MapJobDeliveryStatus.Completed;
            return MapJobDeliveryStatus.None;
        }
    }
}
