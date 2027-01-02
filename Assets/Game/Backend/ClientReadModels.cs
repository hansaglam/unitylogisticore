using System.Collections;
using System.Collections.Generic;

namespace LogistiCore.Backend
{
    public readonly struct ClientIdentityResult
    {
        public ClientIdentityResult(string playerId, int schemaVersion, string identityStatus)
        {
            PlayerId = playerId ?? "";
            SchemaVersion = schemaVersion;
            IdentityStatus = identityStatus ?? "";
        }

        public string PlayerId { get; }
        public int SchemaVersion { get; }
        public string IdentityStatus { get; }
    }

    /// <summary>What changing the company's name costs: the next time and every time after it, minor units of the server.</summary>
    public readonly struct ClientNameChange
    {
        public ClientNameChange(string price, string laterPrice, string currency, int scale)
        {
            Present = true;
            Price = price;
            LaterPrice = laterPrice ?? "";
            Currency = currency;
            Scale = scale;
        }

        public bool Present { get; }
        public string Price { get; }
        public string LaterPrice { get; }
        public string Currency { get; }
        public int Scale { get; }
        public bool Free => Present && Price == "0";
    }

    /// <summary>COMPANY_CONTRACT <c>teamGift</c>: whether the second truck and its driver wait for the company, and from which level.</summary>
    public readonly struct ClientTeamGift
    {
        public const string Locked = "locked";
        public const string Ready = "ready";
        public const string Taken = "taken";

        public ClientTeamGift(string status, int requiredLevel)
        {
            Status = status ?? "";
            RequiredLevel = requiredLevel;
        }

        /// <summary>The server's word; empty when it named no gift.</summary>
        public string Status { get; }
        public int RequiredLevel { get; }
    }

    public readonly struct ClientCompanyState
    {
        public ClientCompanyState(
            bool hasCompany,
            string companyId,
            string name,
            string bootstrapStatus,
            bool economyReady,
            ClientCompanyScore companyScore = default,
            string foundedAt = "",
            ClientFounder founder = default,
            string packBadgeId = "",
            ClientNameChange nameChange = default,
            ClientTeamGift teamGift = default)
        {
            TeamGift = teamGift;
            NameChange = nameChange;
            HasCompany = hasCompany;
            CompanyId = companyId ?? "";
            Name = name ?? "";
            BootstrapStatus = bootstrapStatus ?? "";
            EconomyReady = economyReady;
            CompanyScore = companyScore;
            FoundedAt = foundedAt ?? "";
            Founder = founder;
            PackBadgeId = packBadgeId ?? "";
        }

        public bool HasCompany { get; }
        public string CompanyId { get; }
        public string Name { get; }
        public string BootstrapStatus { get; }
        public bool EconomyReady { get; }

        /// <summary>getMyCompanyState <c>companyScore</c>; <c>Present</c> is false when the backend sent none.</summary>
        public ClientCompanyScore CompanyScore { get; }

        /// <summary>
        /// getMyCompanyState <c>foundedAt</c> (COMPANY_CONTRACT): the company's stored server creation time, ISO UTC
        /// as sent; empty when the backend sent none or it is not a parseable time. Shown as a date, never raw.
        /// </summary>
        public string FoundedAt { get; }

        /// <summary>getMyCompanyState <c>founder</c>; <c>Present</c> only for a player of the first game who got the reward.</summary>
        public ClientFounder Founder { get; }

        /// <summary>getMyCompanyState <c>packBadge.badgeId</c>; empty without an active pack that has a badge.</summary>
        public string PackBadgeId { get; }

        /// <summary>getMyCompanyState <c>nameChange</c>; <c>Present</c> is false from a server that cannot change names.</summary>
        public ClientNameChange NameChange { get; }
        public ClientTeamGift TeamGift { get; }

        /// <summary>The founding instant in UTC; false when <see cref="FoundedAt"/> is empty.</summary>
        public bool TryGetFoundedUtc(out System.DateTime utc)
        {
            return ClientReadParser.TryUtcInstant(FoundedAt, out utc);
        }
    }

    /// <summary>The Founder reward as the backend paid it (COMPANY_CONTRACT <c>founder</c>). Display only.</summary>
    public readonly struct ClientFounder
    {
        public ClientFounder(string grantedAt, string amountMinor, string currency, int scale, int gold = 0)
        {
            Gold = gold;
            GrantedAt = grantedAt;
            AmountMinor = amountMinor;
            Currency = currency;
            Scale = scale;
        }

        public bool Present => !string.IsNullOrEmpty(GrantedAt);

        /// <summary>The reward's Gold; 0 when the backend sent none.</summary>
        public int Gold { get; }
        public string GrantedAt { get; }
        public string AmountMinor { get; }
        public string Currency { get; }
        public int Scale { get; }
    }

    /// <summary>
    /// The company's Company Score (Şirket Puanı) as getMyCompanyState sends it (COMPANY_SCORE_CONTRACT
    /// §5.3). Display only: the backend computes every number; the client never adds or ranks them.
    /// </summary>
    public readonly struct ClientCompanyScore
    {
        /// <summary>No Company Score contribution for a delivery (absent, null or not a whole number).</summary>
        public const int NoDelta = -1;

        /// <summary>v2.0: the weekly leaderboard is not there yet; the client shows its notice.</summary>
        public const string LeaderboardDeferred = "deferred_v2_1";

        /// <summary>The backend sent no lifetime delivery count.</summary>
        public const int NoDeliveries = -1;

        public ClientCompanyScore(
            int total,
            int weekly,
            string weekKey,
            string weekStartsAt,
            string weekEndsAt,
            string leaderboard,
            int deliveries = NoDeliveries)
        {
            Present = true;
            _deliveriesPlusOne = deliveries < 0 ? 0 : deliveries + 1;
            Total = total < 0 ? 0 : total;
            Weekly = weekly < 0 ? 0 : weekly;
            WeekKey = weekKey ?? "";
            WeekStartsAt = weekStartsAt ?? "";
            WeekEndsAt = weekEndsAt ?? "";
            Leaderboard = leaderboard ?? "";
        }

        public bool Present { get; }
        public int Total { get; }
        public int Weekly { get; }
        public string WeekKey { get; }
        public string WeekStartsAt { get; }
        public string WeekEndsAt { get; }
        public string Leaderboard { get; }

        // Kept one higher, so a default score has no count.
        readonly int _deliveriesPlusOne;

        /// <summary>Deliveries collected in the company's life; <see cref="NoDeliveries"/> when the backend sent none.</summary>
        public int Deliveries => _deliveriesPlusOne - 1;
    }

    public readonly struct ClientEconomyState
    {
        public ClientEconomyState(
            bool hasCompany,
            bool economyReady,
            string companyId,
            string balance,
            string currency,
            int scale,
            int xp,
            int level,
            string configVersion,
            string rulesVersion,
            int levelFloorXp = NoThreshold,
            int nextLevelXp = NoThreshold,
            bool atMaxLevel = false,
            int gold = NoGold)
        {
            _goldPlusOne = gold < 0 ? 0 : gold + 1;
            HasCompany = hasCompany;
            EconomyReady = economyReady;
            LevelFloorXp = levelFloorXp;
            NextLevelXp = atMaxLevel ? NoThreshold : nextLevelXp;
            AtMaxLevel = atMaxLevel;
            CompanyId = companyId ?? "";
            Balance = balance ?? "";
            Currency = currency ?? "";
            Scale = scale;
            Xp = xp;
            Level = level;
            ConfigVersion = configVersion ?? "";
            RulesVersion = rulesVersion ?? "";
        }

        public bool HasCompany { get; }
        public bool EconomyReady { get; }
        public string CompanyId { get; }
        public string Balance { get; }
        public string Currency { get; }
        public int Scale { get; }
        public int Xp { get; }
        public int Level { get; }
        public string ConfigVersion { get; }
        public string RulesVersion { get; }
        public bool HasBalance => EconomyReady && ClientMoney.TryValidate(Balance, Currency, Scale);
        public bool HasReputation => false;

        /// <summary>The backend sent no Gold wallet (an older backend).</summary>
        public const int NoGold = -1;

        // Kept one higher, so a default economy has no wallet.
        readonly int _goldPlusOne;

        /// <summary>getMyEconomyState <c>gold</c>: the Gold wallet, the top bar's one source; <see cref="NoGold"/> when absent.</summary>
        public int Gold => _goldPlusOne - 1;

        /// <summary>A level band value the backend did not send (absent, or <c>nextLevelXp:null</c> at the last level).</summary>
        public const int NoThreshold = -1;

        /// <summary>getMyEconomyState <c>levelFloorXp</c> (ECONOMY_CONTRACT "Seviye bandı"); <see cref="NoThreshold"/> when absent.</summary>
        public int LevelFloorXp { get; }

        /// <summary>getMyEconomyState <c>nextLevelXp</c>; <see cref="NoThreshold"/> when absent or null (the last level).</summary>
        public int NextLevelXp { get; }

        /// <summary>True when the backend sent the band: a floor, and a next threshold or null for the last level.</summary>
        public bool HasLevelBand => EconomyReady && LevelFloorXp >= 0 && (AtMaxLevel || NextLevelXp > LevelFloorXp);

        /// <summary>True when the backend said this is the last level (<c>nextLevelXp:null</c>).</summary>
        public bool AtMaxLevel { get; }

        /// <summary>
        /// The XP bar's fill, 0..1, for display only: (xp - floor) / (next - floor), full at the last level; 0 when the
        /// backend sent no band (an older backend), so the bar keeps its place, empty.
        /// </summary>
        public float LevelProgress
        {
            get
            {
                if (!HasLevelBand)
                    return 0f;
                if (AtMaxLevel)
                    return 1f;
                var fraction = (double)(Xp - LevelFloorXp) / (NextLevelXp - LevelFloorXp);
                return fraction <= 0d ? 0f : fraction >= 1d ? 1f : (float)fraction;
            }
        }
    }

    public readonly struct ClientFleetAsset
    {
        public ClientFleetAsset(
            string assetId,
            string kind,
            string catalogId,
            string catalogVersion,
            string status,
            string assignmentId,
            bool available,
            string plate = "",
            string driverName = "",
            string plateCountry = "",
            string ownDriverId = "")
        {
            PlateCountry = plateCountry ?? "";
            OwnDriverId = ownDriverId ?? "";
            AssetId = assetId ?? "";
            Kind = kind ?? "";
            CatalogId = catalogId ?? "";
            CatalogVersion = catalogVersion ?? "";
            Status = status ?? "";
            AssignmentId = assignmentId ?? "";
            Available = available;
            Plate = plate ?? "";
            DriverName = driverName ?? "";
        }

        public string AssetId { get; }
        public string Kind { get; }
        public string CatalogId { get; }
        public string CatalogVersion { get; }
        public string Status { get; }
        public string AssignmentId { get; }
        public bool Available { get; }

        /// <summary>FLEET_CONTRACT "Görünen plaka": the truck's fictional plate as the server writes it ("06 LC 01"); empty when absent.</summary>
        public string Plate { get; }

        /// <summary>The country on the plate's band ("TR"); empty when absent.</summary>
        public string PlateCountry { get; }

        /// <summary>The driver's fictional display name ("Murat K."); empty when absent.</summary>
        public string DriverName { get; }

        /// <summary>FLEET_CONTRACT "Tırın kendi şoförü": the driver that came with the truck; empty when none did.</summary>
        public string OwnDriverId { get; }
    }

    public readonly struct ClientFleetState
    {
        public ClientFleetState(
            bool hasCompany,
            bool economyReady,
            bool starterFleetReady,
            ClientFleetAsset[] items,
            string nextCursor)
        {
            HasCompany = hasCompany;
            EconomyReady = economyReady;
            StarterFleetReady = starterFleetReady;
            Items = items ?? new ClientFleetAsset[0];
            NextCursor = nextCursor ?? "";
        }

        public bool HasCompany { get; }
        public bool EconomyReady { get; }
        public bool StarterFleetReady { get; }
        public ClientFleetAsset[] Items { get; }
        public string NextCursor { get; }
    }

    public readonly struct ClientWarehouseRow
    {
        public ClientWarehouseRow(
            string warehouseId,
            string catalogId,
            string catalogVersion,
            string cityId,
            string type,
            int level,
            string status,
            string capacityModelId,
            string capacityUnits,
            string usedCapacity)
        {
            WarehouseId = warehouseId ?? "";
            CatalogId = catalogId ?? "";
            CatalogVersion = catalogVersion ?? "";
            CityId = cityId ?? "";
            Type = type ?? "";
            Level = level;
            Status = status ?? "";
            CapacityModelId = capacityModelId ?? "";
            CapacityUnits = capacityUnits ?? "";
            UsedCapacity = usedCapacity ?? "";
        }

        public string WarehouseId { get; }
        public string CatalogId { get; }
        public string CatalogVersion { get; }
        public string CityId { get; }
        public string Type { get; }
        public int Level { get; }
        public string Status { get; }
        public string CapacityModelId { get; }
        public string CapacityUnits { get; }
        public string UsedCapacity { get; }
    }

    /// <summary>
    /// One getMyAcquisitionOffers row (COMMERCE_CONTRACT). Every value is the server's: the client shows the price,
    /// the level and the eligibility as sent and never works them out. Fields the client does not show are not kept.
    /// </summary>
    public readonly struct ClientAcquisitionOffer
    {
        public ClientAcquisitionOffer(
            string offerId,
            string kind,
            string price,
            string currency,
            int scale,
            int requiredLevel,
            string status,
            bool expired,
            bool eligible,
            string ineligibilityCode)
        {
            OfferId = offerId ?? "";
            Kind = kind ?? "";
            Price = price ?? "";
            Currency = currency ?? "";
            Scale = scale;
            RequiredLevel = requiredLevel;
            Status = status ?? "";
            Expired = expired;
            Eligible = eligible;
            IneligibilityCode = ineligibilityCode ?? "";
        }

        public string OfferId { get; }

        /// <summary>The command the offer is for: buyVehicle, hireDriver, acquireTrailer (warehouse kinds too).</summary>
        public string Kind { get; }

        /// <summary>Decimal minor-unit string.</summary>
        public string Price { get; }
        public string Currency { get; }
        public int Scale { get; }
        public int RequiredLevel { get; }
        public string Status { get; }
        public bool Expired { get; }
        public bool Eligible { get; }
        public string IneligibilityCode { get; }
    }

    public readonly struct ClientAcquisitionOfferPage
    {
        public ClientAcquisitionOfferPage(ClientAcquisitionOffer[] items, string nextCursor)
        {
            Items = items ?? new ClientAcquisitionOffer[0];
            NextCursor = nextCursor ?? "";
        }

        public ClientAcquisitionOffer[] Items { get; }
        public string NextCursor { get; }
    }

    public readonly struct ClientWarehouseState
    {
        public ClientWarehouseState(bool hasCompany, bool economyReady, ClientWarehouseRow[] items, string nextCursor)
        {
            HasCompany = hasCompany;
            EconomyReady = economyReady;
            Items = items ?? new ClientWarehouseRow[0];
            NextCursor = nextCursor ?? "";
        }

        public bool HasCompany { get; }
        public bool EconomyReady { get; }
        public ClientWarehouseRow[] Items { get; }
        public string NextCursor { get; }
    }

    /// <summary>
    /// A network contract's pinned route (CONTRACT_CONTRACT İ2 appendix, <c>routing</c>): the corridors to draw
    /// (<see cref="EdgeIds"/> in order, <see cref="NodeIds"/> for direction) and the backend's numbers, shown as
    /// they are. <see cref="Present"/> is false for contracts made before İ2.
    /// </summary>
    public readonly struct ClientRouting
    {
        public ClientRouting(
            string routeId,
            string kind,
            string networkVersion,
            string[] nodeIds,
            string[] edgeIds,
            int distanceKm,
            int motorwayKm,
            bool mountainPass,
            int driveMinutes,
            long durationMs)
        {
            Present = true;
            RouteId = routeId ?? "";
            Kind = kind ?? "";
            NetworkVersion = networkVersion ?? "";
            NodeIds = nodeIds ?? new string[0];
            EdgeIds = edgeIds ?? new string[0];
            DistanceKm = distanceKm;
            MotorwayKm = motorwayKm;
            MountainPass = mountainPass;
            DriveMinutes = driveMinutes;
            DurationMs = durationMs;
        }

        public bool Present { get; }
        public string RouteId { get; }
        public string Kind { get; }
        public string NetworkVersion { get; }
        public string[] NodeIds { get; }
        public string[] EdgeIds { get; }
        public int DistanceKm { get; }
        public int MotorwayKm { get; }
        public bool MountainPass { get; }
        public int DriveMinutes { get; }
        public long DurationMs { get; }
        public bool HasEdges => Present && EdgeIds != null && EdgeIds.Length > 0;
    }

    public readonly struct ClientContractRow
    {
        public ClientContractRow(
            string contractId,
            string status,
            bool expired,
            string originCityId,
            string destinationCityId,
            string routeId,
            string cargoId,
            string quantity,
            string unit,
            string reward,
            string currency,
            int scale,
            string expiresAt,
            string acceptedAt,
            ClientDeliveryAsset[] candidateAssets = null,
            bool candidateAssetsPresent = false,
            bool coldChain = false,
            int distanceKm = ClientRouteFields.NoDistance,
            ClientRouting routing = default,
            ClientRouteOption[] routeOptions = null,
            string selectedRouteId = "",
            ClientDeliveryAsset[] eligibleAssets = null)
        {
            EligibleAssets = eligibleAssets;
            ContractId = contractId ?? "";
            Status = status ?? "";
            Expired = expired;
            OriginCityId = originCityId ?? "";
            DestinationCityId = destinationCityId ?? "";
            RouteId = routeId ?? "";
            CargoId = cargoId ?? "";
            Quantity = quantity ?? "";
            Unit = unit ?? "";
            Reward = reward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            ExpiresAt = expiresAt ?? "";
            AcceptedAt = acceptedAt ?? "";
            CandidateAssets = candidateAssets ?? new ClientDeliveryAsset[0];
            CandidateAssetsPresent = candidateAssetsPresent;
            ColdChain = coldChain;
            DistanceKm = distanceKm < 0 ? ClientRouteFields.NoDistance : distanceKm;
            Routing = routing;
            RouteOptions = routeOptions ?? new ClientRouteOption[0];
            SelectedRouteId = selectedRouteId ?? "";
        }

        public string ContractId { get; }
        public string Status { get; }
        public bool Expired { get; }
        public string OriginCityId { get; }
        public string DestinationCityId { get; }
        public string RouteId { get; }
        public string CargoId { get; }
        public string Quantity { get; }
        public string Unit { get; }
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }
        public string ExpiresAt { get; }
        public string AcceptedAt { get; }
        public ClientDeliveryAsset[] CandidateAssets { get; }
        public bool CandidateAssetsPresent { get; }

        /// <summary>
        /// The free trucks, drivers and trailers the backend says can do this job now, in its order
        /// (CONTRACT_CONTRACT "Her tır işe çıkabilir"); null when an older backend sends no such field.
        /// </summary>
        public ClientDeliveryAsset[] EligibleAssets { get; }

        /// <summary>Cold cargo (soğuk yük), as the backend flags it; false when the field is absent.</summary>
        public bool ColdChain { get; }

        /// <summary>The backend's route length in km (display only); <see cref="ClientRouteFields.NoDistance"/> when absent.</summary>
        public int DistanceKm { get; }

        public ClientRouting Routing { get; }

        /// <summary>İ3 <c>routeOptions</c> (v3/v4 contracts; 2–3 rows, from İ6 also a single row); empty for v1/v2 or when malformed.</summary>
        public ClientRouteOption[] RouteOptions { get; }

        /// <summary>İ3 <c>selectedRouteId</c> of an accepted v3 contract; empty on an offer or older contract.</summary>
        public string SelectedRouteId { get; }
    }

    public readonly struct ClientContractPage
    {
        public ClientContractPage(ClientContractRow[] items, string nextCursor, string nextOffersAt = "")
        {
            NextOffersAt = nextOffersAt ?? "";
            Items = items ?? new ClientContractRow[0];
            NextCursor = nextCursor ?? "";
        }

        public ClientContractRow[] Items { get; }
        public string NextCursor { get; }

        /// <summary>When the open list ends and new jobs come (ISO UTC, CONTRACT_CONTRACT "nextOffersAt"); "" when unknown.</summary>
        public string NextOffersAt { get; }
    }

    public readonly struct ClientDeliveryAsset
    {
        public ClientDeliveryAsset(string assetId, string kind)
        {
            AssetId = assetId ?? "";
            Kind = kind ?? "";
        }

        public string AssetId { get; }
        public string Kind { get; }
    }

    /// <summary>
    /// The v2 net settlement snapshot of a contract/delivery (OPERATING_COST_CONTRACT): every amount
    /// a decimal minor-unit string in <see cref="Currency"/> at <see cref="Scale"/>. The client only
    /// carries it for display; <see cref="NetReward"/> is what the claim credits. A v1 row has none
    /// (<see cref="Present"/> false).
    /// </summary>
    public readonly struct ClientSettlement
    {
        public ClientSettlement(
            int settlementVersion,
            string policy,
            string grossReward,
            string fuelCost,
            string driverCost,
            string maintenanceCost,
            string tollCost,
            string totalOperatingCosts,
            string netReward,
            string currency,
            int scale,
            int warehouseBonusBps = 0,
            string warehouseBonus = "",
            int speedPremiumBps = 0,
            string speedPremium = "")
        {
            Present = true;
            SettlementVersion = settlementVersion;
            Policy = policy ?? "";
            GrossReward = grossReward ?? "";
            FuelCost = fuelCost ?? "";
            DriverCost = driverCost ?? "";
            MaintenanceCost = maintenanceCost ?? "";
            TollCost = tollCost ?? "";
            TotalOperatingCosts = totalOperatingCosts ?? "";
            NetReward = netReward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            WarehouseBonusBps = warehouseBonusBps < 0 ? 0 : warehouseBonusBps;
            WarehouseBonus = warehouseBonus ?? "";
            SpeedPremiumBps = speedPremiumBps < 0 ? 0 : speedPremiumBps;
            SpeedPremium = speedPremium ?? "";
        }

        public bool Present { get; }
        public int SettlementVersion { get; }
        public string Policy { get; }
        public string GrossReward { get; }
        public string FuelCost { get; }
        public string DriverCost { get; }
        public string MaintenanceCost { get; }
        public string TollCost { get; }
        public string TotalOperatingCosts { get; }
        public string NetReward { get; }
        public string Currency { get; }
        public int Scale { get; }

        /// <summary>
        /// The warehouse bonus share in basis points (1500 = 15%), as the backend computed it; 0 when
        /// absent. Display only.
        /// </summary>
        public int WarehouseBonusBps { get; }

        /// <summary>
        /// The warehouse bonus in minor units (decimal string, same currency and scale), already part of
        /// <see cref="NetReward"/>; empty when absent or not valid minor units.
        /// </summary>
        public string WarehouseBonus { get; }

        /// <summary>
        /// The İ6 speed premium share in basis points (ROUTE_CHOICE_CONTRACT "İ6 eki", <c>route_choice_v2</c> terms
        /// only), as the backend computed it; 0 when absent (older terms). Display only.
        /// </summary>
        public int SpeedPremiumBps { get; }

        /// <summary>
        /// The speed premium in minor units (decimal string, same currency and scale), already part of
        /// <see cref="NetReward"/>; empty when absent or not valid minor units. Never computed on the client.
        /// </summary>
        public string SpeedPremium { get; }
    }

    public readonly struct ClientDeliveryRow
    {
        public ClientDeliveryRow(
            string deliveryId,
            string contractId,
            string status,
            string originCityId,
            string destinationCityId,
            string routeId,
            string cargoId,
            ClientDeliveryAsset[] assets,
            string startedAt,
            string expectedArrivalAt,
            bool arrivalReady,
            string completedAt,
            string reward,
            string currency,
            int scale,
            ClientSettlement settlement = default,
            bool coldChain = false,
            int companyScoreDelta = ClientCompanyScore.NoDelta,
            int distanceKm = ClientRouteFields.NoDistance,
            ClientRouting routing = default,
            ClientDeliveryPlan plan = default,
            ClientUpcomingEvent upcoming = default,
            ClientRoadMoment moment = null)
        {
            Upcoming = upcoming;
            Moment = moment;
            DeliveryId = deliveryId ?? "";
            ContractId = contractId ?? "";
            Status = status ?? "";
            OriginCityId = originCityId ?? "";
            DestinationCityId = destinationCityId ?? "";
            RouteId = routeId ?? "";
            CargoId = cargoId ?? "";
            Assets = assets ?? new ClientDeliveryAsset[0];
            StartedAt = startedAt ?? "";
            ExpectedArrivalAt = expectedArrivalAt ?? "";
            ArrivalReady = arrivalReady;
            CompletedAt = completedAt ?? "";
            Reward = reward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            Settlement = settlement;
            ColdChain = coldChain;
            CompanyScoreDelta = companyScoreDelta < 0 ? ClientCompanyScore.NoDelta : companyScoreDelta;
            DistanceKm = distanceKm < 0 ? ClientRouteFields.NoDistance : distanceKm;
            Routing = routing;
            Plan = plan;
        }

        public string DeliveryId { get; }
        public string ContractId { get; }
        public string Status { get; }
        public string OriginCityId { get; }
        public string DestinationCityId { get; }
        public string RouteId { get; }
        public string CargoId { get; }
        public ClientDeliveryAsset[] Assets { get; }
        public string StartedAt { get; }
        public string ExpectedArrivalAt { get; }
        public bool ArrivalReady { get; }
        public string CompletedAt { get; }
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }

        /// <summary>The v2 settlement snapshot; <c>Settlement.Present</c> is false for a v1 row.</summary>
        public ClientSettlement Settlement { get; }

        /// <summary>Cold cargo (soğuk yük), as the backend flags it; false when the field is absent.</summary>
        public bool ColdChain { get; }

        /// <summary>
        /// The completed delivery's Company Score contribution (COMPANY_SCORE_CONTRACT §5.2
        /// <c>companyScoreDelta</c>); <see cref="ClientCompanyScore.NoDelta"/> when the field is absent or null.
        /// </summary>
        public int CompanyScoreDelta { get; }
        public bool HasCompanyScoreDelta => CompanyScoreDelta >= 0;
        public bool HasTransportMode => false;

        /// <summary>The backend's route length in km (display only); <see cref="ClientRouteFields.NoDistance"/> when absent.</summary>
        public int DistanceKm { get; }

        public ClientRouting Routing { get; }

        /// <summary>İ3 <c>plan</c> of a v3 delivery; <c>Present</c> false for older deliveries.</summary>
        public ClientDeliveryPlan Plan { get; }

        /// <summary>İ10 <c>upcomingEvent</c> of an active delivery; <c>Present</c> false without one.</summary>
        public ClientUpcomingEvent Upcoming { get; }

        /// <summary>The truck's road moment (ROAD_MOMENTS_CONTRACT): still to answer, or answered; null without one.</summary>
        public ClientRoadMoment Moment { get; }
    }

    public readonly struct ClientDeliveryPage
    {
        public ClientDeliveryPage(ClientDeliveryRow[] items, string nextCursor)
        {
            Items = items ?? new ClientDeliveryRow[0];
            NextCursor = nextCursor ?? "";
        }

        public ClientDeliveryRow[] Items { get; }
        public string NextCursor { get; }
    }

    public readonly struct ClientMarketCondition
    {
        public ClientMarketCondition(
            string cityId,
            string cargoId,
            int demandIndex,
            int supplyIndex,
            int adjustmentBps,
            int trendBps)
        {
            CityId = cityId ?? "";
            CargoId = cargoId ?? "";
            DemandIndex = demandIndex;
            SupplyIndex = supplyIndex;
            AdjustmentBps = adjustmentBps;
            TrendBps = trendBps;
        }

        public string CityId { get; }
        public string CargoId { get; }
        public int DemandIndex { get; }
        public int SupplyIndex { get; }
        public int AdjustmentBps { get; }
        public int TrendBps { get; }
        public bool HasPrice => false;
        public bool HasCurrency => false;
    }

    public readonly struct ClientMarketState
    {
        public ClientMarketState(
            bool synthetic,
            string marketVersion,
            string policy,
            int policyVersion,
            string epoch,
            string periodEndsAt,
            ClientMarketCondition[] conditions)
        {
            Synthetic = synthetic;
            MarketVersion = marketVersion ?? "";
            Policy = policy ?? "";
            PolicyVersion = policyVersion;
            Epoch = epoch ?? "";
            PeriodEndsAt = periodEndsAt ?? "";
            Conditions = conditions ?? new ClientMarketCondition[0];
        }

        public bool Synthetic { get; }
        public string MarketVersion { get; }
        public string Policy { get; }
        public int PolicyVersion { get; }
        public string Epoch { get; }
        public string PeriodEndsAt { get; }
        public ClientMarketCondition[] Conditions { get; }
    }

    public readonly struct ClientAcceptContractResult
    {
        public ClientAcceptContractResult(
            string contractId,
            string status,
            string acceptedAt,
            string reward,
            string currency,
            int scale,
            bool equipmentReserved)
        {
            ContractId = contractId ?? "";
            Status = status ?? "";
            AcceptedAt = acceptedAt ?? "";
            Reward = reward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            EquipmentReserved = equipmentReserved;
        }

        public string ContractId { get; }
        public string Status { get; }
        public string AcceptedAt { get; }
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }
        public bool EquipmentReserved { get; }
        public bool IsAccepted => Status == "accepted";
    }

    public static class ClientReadParser
    {
        public static bool TryAcceptContract(object result, out ClientAcceptContractResult parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "contractId"), out var contractId)
                || !ClientValue.IsSafeContractId(contractId))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "status"), out var status) || status != "accepted")
                return false;
            var acceptedAt = ClientValue.Get(map, "acceptedAt") as string ?? "";
            var reward = StringOrNumber(ClientValue.Get(map, "reward"));
            ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency);
            ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale);
            ClientValue.TryBool(ClientValue.Get(map, "equipmentReserved"), out var reserved);
            parsed = new ClientAcceptContractResult(contractId, status, acceptedAt, reward, currency, scale, reserved);
            return true;
        }

        public static bool TryIdentity(object result, out ClientIdentityResult parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "playerId"), out var playerId) || playerId.Length == 0)
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(map, "schemaVersion"), out var schema))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "identityStatus"), out var status))
                return false;
            parsed = new ClientIdentityResult(playerId, schema, status);
            return true;
        }

        public static bool TryCompany(object result, out ClientCompanyState parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryBool(ClientValue.Get(map, "hasCompany"), out var hasCompany))
                return false;
            if (!hasCompany)
            {
                parsed = new ClientCompanyState(false, "", "", "", false);
                return true;
            }

            if (!ClientValue.TryString(ClientValue.Get(map, "companyId"), out var companyId))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "name"), out var name))
                return false;
            ClientValue.TryString(ClientValue.Get(map, "bootstrapStatus"), out var bootstrap);
            ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var ready);
            TryCompanyScore(ClientValue.Get(map, "companyScore"), out var score);
            // COMPANY_CONTRACT foundedAt: optional (older backends send none); kept only when it is a real instant.
            ClientValue.TryString(ClientValue.Get(map, "foundedAt"), out var founded);
            if (!TryUtcInstant(founded, out _))
                founded = "";
            TryFounder(ClientValue.Get(map, "founder"), out var founder);
            var badge = "";
            if (ClientValue.TryMap(ClientValue.Get(map, "packBadge"), out var badgeMap))
                ClientValue.TryString(ClientValue.Get(badgeMap, "badgeId"), out badge);
            parsed = new ClientCompanyState(true, companyId, name, bootstrap, ready, score, founded, founder, badge, NameChange(ClientValue.Get(map, "nameChange")),
                TeamGift(ClientValue.Get(map, "teamGift")));
            return true;
        }

        /// <summary>COMPANY_CONTRACT <c>teamGift</c>: absent from an older server, or unreadable, is no gift.</summary>
        static ClientTeamGift TeamGift(object value)
        {
            return ClientValue.TryMap(value, out var map)
                && ClientValue.TryString(ClientValue.Get(map, "status"), out var status)
                && ClientValue.TryInt(ClientValue.Get(map, "requiredLevel"), out var level) && level > 0
                ? new ClientTeamGift(status, level)
                : default;
        }

        /// <summary>COMPANY_CONTRACT <c>nameChange</c>: a price that cannot be read offers no change.</summary>
        static ClientNameChange NameChange(object value)
        {
            if (!ClientValue.TryMap(value, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "price"), out var price)
                || !ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale)
                || !ClientMoney.TryValidate(price, currency, scale))
                return default;
            return ClientValue.TryString(ClientValue.Get(map, "laterPrice"), out var later) && ClientMoney.TryValidate(later, currency, scale)
                ? new ClientNameChange(price, later, currency, scale)
                : new ClientNameChange(price, "", currency, scale);
        }

        /// <summary>COMPANY_CONTRACT <c>founder</c>: absent for everyone else; anything unreadable is no founder.</summary>
        static bool TryFounder(object value, out ClientFounder founder)
        {
            founder = default;
            if (!ClientValue.TryMap(value, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "grantedAt"), out var grantedAt) || !TryUtcInstant(grantedAt, out _)
                || !ClientValue.TryString(ClientValue.Get(map, "amountMinor"), out var amount)
                || !long.TryParse(amount, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var minor) || minor <= 0
                || !ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency) || currency.Length == 0
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale) || scale < 0)
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(map, "gold"), out var gold) || gold < 0)
                gold = 0;
            founder = new ClientFounder(grantedAt, amount, currency, scale, gold);
            return true;
        }

        /// <summary>
        /// An ISO 8601 instant from the backend, as UTC; false for empty or unparseable text. Text without an offset
        /// is read as UTC (the backend always sends one), never in the device time zone.
        /// </summary>
        public static bool TryUtcInstant(string iso, out System.DateTime utc)
        {
            utc = default;
            if (string.IsNullOrEmpty(iso)
                || !System.DateTimeOffset.TryParse(
                    iso,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out var value))
                return false;
            utc = value.UtcDateTime;
            return true;
        }

        /// <summary>
        /// getMyCompanyState <c>companyScore</c> (COMPANY_SCORE_CONTRACT §5.3). Absent, or without whole
        /// <c>total</c> and <c>weekly</c> numbers, is no score: the company state still parses and the score
        /// stays hidden. <c>deliveries</c> is optional: absent or not a whole number is no count. Unknown fields
        /// (components) are tolerated and not used.
        /// </summary>
        public static bool TryCompanyScore(object value, out ClientCompanyScore score)
        {
            score = default;
            if (!ClientValue.TryMap(value, out var map))
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(map, "total"), out var total) || total < 0)
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(map, "weekly"), out var weekly) || weekly < 0)
                return false;
            ClientValue.TryString(ClientValue.Get(map, "weekKey"), out var weekKey);
            ClientValue.TryString(ClientValue.Get(map, "weekStartsAt"), out var starts);
            ClientValue.TryString(ClientValue.Get(map, "weekEndsAt"), out var ends);
            ClientValue.TryString(ClientValue.Get(map, "leaderboard"), out var leaderboard);
            if (!ClientValue.TryInt(ClientValue.Get(map, "deliveries"), out var deliveries))
                deliveries = ClientCompanyScore.NoDeliveries;
            score = new ClientCompanyScore(total, weekly, weekKey, starts, ends, leaderboard, deliveries);
            return true;
        }

        /// <summary>
        /// A delivery's Company Score contribution: a getMyDeliveries item's <c>companyScoreDelta</c>
        /// (number or null), or the <c>delta</c> of a claimDeliveryReward result's <c>companyScore</c>.
        /// Absent, null, negative or not a whole number reads as <see cref="ClientCompanyScore.NoDelta"/>.
        /// </summary>
        public static int CompanyScoreDelta(object value)
        {
            return ClientValue.TryInt(value, out var delta) && delta >= 0 ? delta : ClientCompanyScore.NoDelta;
        }

        /// <summary>
        /// The claimDeliveryReward result's <c>companyScore.delta</c> (COMPANY_SCORE_CONTRACT §5.1): the
        /// delivery's contribution the result card shows. False when the result carries none.
        /// </summary>
        public static bool TryClaimCompanyScoreDelta(object result, out int delta)
        {
            delta = ClientCompanyScore.NoDelta;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryMap(ClientValue.Get(map, "companyScore"), out var score))
                return false;
            delta = CompanyScoreDelta(ClientValue.Get(score, "delta"));
            return delta >= 0;
        }

        public static bool TryEconomy(object result, out ClientEconomyState parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            ClientValue.TryBool(ClientValue.Get(map, "hasCompany"), out var hasCompany);
            ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var ready);
            if (!ready)
            {
                parsed = new ClientEconomyState(hasCompany, false, "", "", "", 0, 0, 0, "", "");
                return true;
            }

            if (!ClientValue.TryString(ClientValue.Get(map, "balance"), out var balance))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency))
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale))
                return false;
            if (!ClientMoney.TryValidate(balance, currency, scale))
                return false;
            ClientValue.TryString(ClientValue.Get(map, "companyId"), out var companyId);
            ClientValue.TryInt(ClientValue.Get(map, "xp"), out var xp);
            ClientValue.TryInt(ClientValue.Get(map, "level"), out var level);
            ClientValue.TryString(ClientValue.Get(map, "configVersion"), out var config);
            ClientValue.TryString(ClientValue.Get(map, "rulesVersion"), out var rules);
            // ECONOMY_CONTRACT "Seviye bandı": optional (older backends send none). A band that does not hold together
            // (floor above xp, next not above it) is dropped rather than drawn; nextLevelXp:null is the last level.
            var floor = ClientEconomyState.NoThreshold;
            var next = ClientEconomyState.NoThreshold;
            var atMax = false;
            if (ClientValue.TryInt(ClientValue.Get(map, "levelFloorXp"), out var floorValue) && floorValue >= 0 && floorValue <= xp)
            {
                if (ClientValue.TryInt(ClientValue.Get(map, "nextLevelXp"), out var nextValue))
                {
                    if (nextValue > xp)
                    {
                        floor = floorValue;
                        next = nextValue;
                    }
                }
                else if (map.Contains("nextLevelXp") && ClientValue.Get(map, "nextLevelXp") == null)
                {
                    floor = floorValue;
                    atMax = true;
                }
            }

            // STORE_PURCHASE_CONTRACT §2: optional (older backends send none). Without it no Gold wallet is shown.
            var gold = ClientValue.TryInt(ClientValue.Get(map, "gold"), out var goldValue) && goldValue >= 0 ? goldValue : ClientEconomyState.NoGold;
            parsed = new ClientEconomyState(hasCompany, true, companyId, balance, currency, scale, xp, level, config, rules, floor, next, atMax, gold);
            return true;
        }

        public static bool TryFleet(object result, out ClientFleetState parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map) || !TryItems(map, out var rows))
                return false;
            var items = new ClientFleetAsset[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row))
                    return false;
                if (!ClientValue.TryString(ClientValue.Get(row, "assetId"), out var assetId))
                    return false;
                ClientValue.TryString(ClientValue.Get(row, "kind"), out var kind);
                ClientValue.TryString(ClientValue.Get(row, "catalogId"), out var catalogId);
                ClientValue.TryString(ClientValue.Get(row, "catalogVersion"), out var catalogVersion);
                ClientValue.TryString(ClientValue.Get(row, "status"), out var status);
                var assignment = ClientValue.Get(row, "assignmentId");
                string assignmentId;
                if (assignment == null)
                    assignmentId = "";
                else if (!ClientValue.TryString(assignment, out assignmentId))
                    return false;
                bool available;
                if (!ClientValue.TryBool(ClientValue.Get(row, "available"), out available))
                    available = status == "operational" && string.IsNullOrEmpty(assignmentId);
                // The plate the game shows; an older server sends only the stored one.
                var plate = kind == "truck" ? FleetPlateText(ClientValue.Get(row, "plateText")) : "";
                if (kind == "truck" && plate.Length == 0)
                    plate = FleetPlate(ClientValue.Get(row, "plate"));
                var country = kind == "truck" ? FleetPlateCountry(ClientValue.Get(row, "plateCountry")) : "";
                var driverName = kind == "driver" ? FleetDriverName(ClientValue.Get(row, "driverName")) : "";
                var ownDriver = kind == "truck" ? ClientValue.Get(row, "ownDriverId") as string : "";
                items[i] = new ClientFleetAsset(assetId, kind, catalogId, catalogVersion, status, assignmentId, available, plate, driverName, country, ownDriver);
            }

            ClientValue.TryBool(ClientValue.Get(map, "hasCompany"), out var hasCompany);
            ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var economyReady);
            ClientValue.TryBool(ClientValue.Get(map, "starterFleetReady"), out var starter);
            var cursor = ClientValue.Get(map, "nextCursor") as string ?? "";
            parsed = new ClientFleetState(hasCompany, economyReady, starter, items, cursor);
            return true;
        }

        /// <summary>
        /// The plate as the server writes it (FLEET_CONTRACT "Görünen plaka"). Every country has its own form and the server owns
        /// it: here only what fits on a plate passes (4-12 capital letters, digits, single spaces or hyphens), the rest is dropped.
        /// </summary>
        internal static string FleetPlateText(object value)
        {
            if (!ClientValue.TryString(value, out var plate) || plate.Length < 4 || plate.Length > 12)
                return "";
            var letter = false;
            for (var i = 0; i < plate.Length; i++)
            {
                var c = plate[i];
                var gap = c == ' ' || c == '-';
                if (gap ? i == 0 || i == plate.Length - 1 || !letter : (c < 'A' || c > 'Z') && (c < '0' || c > '9'))
                    return "";
                letter = !gap;
            }

            return plate;
        }

        /// <summary>The plate's country: two capital letters, else empty.</summary>
        internal static string FleetPlateCountry(object value)
        {
            return ClientValue.TryString(value, out var code) && code.Length == 2
                && code[0] >= 'A' && code[0] <= 'Z' && code[1] >= 'A' && code[1] <= 'Z' ? code : "";
        }

        /// <summary>
        /// The optional truck plate (FLEET_CONTRACT "Plaka ve sürücü adı eki"): the headquarters' province code 01–81, <c>LX</c> and three digits, not 000.
        /// Display only: an absent or malformed value is dropped and the client shows its generic label.
        /// </summary>
        internal static string FleetPlate(object value)
        {
            if (!ClientValue.TryString(value, out var plate) || plate.Length != 9 || string.CompareOrdinal(plate, 2, " LX ", 0, 4) != 0)
                return "";
            for (var i = 0; i < 9; i++)
            {
                if ((i < 2 || i > 5) && (plate[i] < '0' || plate[i] > '9'))
                    return "";
            }

            var province = (plate[0] - '0') * 10 + plate[1] - '0';
            return province < 1 || province > 81 || plate.EndsWith("000", System.StringComparison.Ordinal) ? "" : plate;
        }

        /// <summary>The optional driver display name ("Murat K."); dropped when empty, too long or carrying control characters.</summary>
        internal static string FleetDriverName(object value)
        {
            if (!ClientValue.TryString(value, out var name))
                return "";
            name = name.Trim();
            if (name.Length == 0 || name.Length > MaxDriverNameLength)
                return "";
            for (var i = 0; i < name.Length; i++)
            {
                if (char.IsControl(name[i]))
                    return "";
            }

            return name;
        }

        internal const int MaxDriverNameLength = 32;

        public static bool TryWarehouse(object result, out ClientWarehouseState parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map) || !TryItems(map, out var rows))
                return false;
            var items = new ClientWarehouseRow[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row))
                    return false;
                if (!ClientValue.TryString(ClientValue.Get(row, "warehouseId"), out var id))
                    return false;
                ClientValue.TryString(ClientValue.Get(row, "catalogId"), out var catalogId);
                ClientValue.TryString(ClientValue.Get(row, "catalogVersion"), out var catalogVersion);
                ClientValue.TryString(ClientValue.Get(row, "cityId"), out var cityId);
                ClientValue.TryString(ClientValue.Get(row, "type"), out var type);
                ClientValue.TryInt(ClientValue.Get(row, "level"), out var level);
                ClientValue.TryString(ClientValue.Get(row, "status"), out var status);
                ClientValue.TryString(ClientValue.Get(row, "capacityModelId"), out var model);
                var units = StringOrNumber(ClientValue.Get(row, "capacityUnits"));
                var used = StringOrNumber(ClientValue.Get(row, "usedCapacity"));
                items[i] = new ClientWarehouseRow(id, catalogId, catalogVersion, cityId, type, level, status, model, units, used);
            }

            ClientValue.TryBool(ClientValue.Get(map, "hasCompany"), out var hasCompany);
            ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var economyReady);
            parsed = new ClientWarehouseState(hasCompany, economyReady, items, ClientValue.Get(map, "nextCursor") as string ?? "");
            return true;
        }

        /// <summary>
        /// getMyAcquisitionOffers: <c>{items,nextCursor}</c>. A row without an offerId, or with a price that is not a
        /// whole minor-unit number, fails the read (the server rejects corrupt rows rather than hiding them, and so
        /// does the client). Unknown fields are ignored.
        /// </summary>
        public static bool TryAcquisitionOffers(object result, out ClientAcquisitionOfferPage parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map) || !TryItems(map, out var rows))
                return false;
            var items = new ClientAcquisitionOffer[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row))
                    return false;
                if (!ClientValue.TryString(ClientValue.Get(row, "offerId"), out var offerId) || offerId.Length == 0)
                    return false;
                var price = StringOrNumber(ClientValue.Get(row, "price"));
                if (!WholeDigits(price))
                    return false;
                ClientValue.TryString(ClientValue.Get(row, "kind"), out var kind);
                ClientValue.TryString(ClientValue.Get(row, "currency"), out var currency);
                ClientValue.TryInt(ClientValue.Get(row, "scale"), out var scale);
                ClientValue.TryInt(ClientValue.Get(row, "requiredLevel"), out var requiredLevel);
                ClientValue.TryString(ClientValue.Get(row, "status"), out var status);
                ClientValue.TryBool(ClientValue.Get(row, "expired"), out var expired);
                ClientValue.TryBool(ClientValue.Get(row, "eligible"), out var eligible);
                var code = ClientValue.Get(row, "ineligibilityCode") as string ?? "";
                items[i] = new ClientAcquisitionOffer(offerId, kind, price, currency, scale, requiredLevel, status, expired, eligible, code);
            }

            parsed = new ClientAcquisitionOfferPage(items, ClientValue.Get(map, "nextCursor") as string ?? "");
            return true;
        }

        static bool WholeDigits(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 18)
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] < '0' || value[i] > '9')
                    return false;
            }

            return true;
        }

        public static bool TryContracts(object result, out ClientContractPage parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map) || !TryItems(map, out var rows))
                return false;
            var items = new ClientContractRow[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row))
                    return false;
                if (!ClientValue.TryString(ClientValue.Get(row, "contractId"), out var id))
                    return false;
                ClientValue.TryString(ClientValue.Get(row, "status"), out var status);
                ClientValue.TryBool(ClientValue.Get(row, "expired"), out var expired);
                ClientValue.TryString(ClientValue.Get(row, "originCityId"), out var origin);
                ClientValue.TryString(ClientValue.Get(row, "destinationCityId"), out var dest);
                ClientValue.TryString(ClientValue.Get(row, "routeId"), out var route);
                ClientValue.TryString(ClientValue.Get(row, "cargoId"), out var cargo);
                var quantity = StringOrNumber(ClientValue.Get(row, "quantity"));
                ClientValue.TryString(ClientValue.Get(row, "unit"), out var unit);
                var reward = StringOrNumber(ClientValue.Get(row, "reward"));
                ClientValue.TryString(ClientValue.Get(row, "currency"), out var currency);
                ClientValue.TryInt(ClientValue.Get(row, "scale"), out var scale);
                ClientValue.TryString(ClientValue.Get(row, "expiresAt"), out var expires);
                var accepted = ClientValue.Get(row, "acceptedAt") as string ?? "";
                if (!TryCandidateAssets(row, out var candidates, out var candidatesPresent))
                    return false;
                var cold = ColdChain(row);
                items[i] = new ClientContractRow(
                    id, status, expired, origin, dest, route, cargo, quantity, unit, reward, currency, scale, expires, accepted,
                    candidates, candidatesPresent, cold,
                    ClientRouteFields.DistanceKm(row), ClientRouteFields.Routing(ClientValue.Get(row, "routing")),
                    ClientRouteChoiceParser.RouteOptions(ClientValue.Get(row, "routeOptions")),
                    ClientValue.Get(row, "selectedRouteId") as string ?? "",
                    EligibleAssets(row));
            }

            parsed = new ClientContractPage(items, ClientValue.Get(map, "nextCursor") as string ?? "",
                ClientValue.Get(map, "nextOffersAt") as string ?? "");
            return true;
        }

        public static bool TryDeliveries(object result, out ClientDeliveryPage parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map) || !TryItems(map, out var rows))
                return false;
            var items = new ClientDeliveryRow[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row))
                    return false;
                if (!ClientValue.TryString(ClientValue.Get(row, "deliveryId"), out var id))
                    return false;
                ClientValue.TryString(ClientValue.Get(row, "contractId"), out var contractId);
                ClientValue.TryString(ClientValue.Get(row, "status"), out var status);
                ClientValue.TryString(ClientValue.Get(row, "originCityId"), out var origin);
                ClientValue.TryString(ClientValue.Get(row, "destinationCityId"), out var dest);
                ClientValue.TryString(ClientValue.Get(row, "routeId"), out var route);
                ClientValue.TryString(ClientValue.Get(row, "cargoId"), out var cargo);
                var assets = ParseAssets(ClientValue.Get(row, "assets"));
                ClientValue.TryString(ClientValue.Get(row, "startedAt"), out var started);
                ClientValue.TryString(ClientValue.Get(row, "expectedArrivalAt"), out var arrival);
                ClientValue.TryBool(ClientValue.Get(row, "arrivalReady"), out var ready);
                var completed = ClientValue.Get(row, "completedAt") as string ?? "";
                var reward = StringOrNumber(ClientValue.Get(row, "reward"));
                ClientValue.TryString(ClientValue.Get(row, "currency"), out var currency);
                ClientValue.TryInt(ClientValue.Get(row, "scale"), out var scale);
                if (row.Contains("transportMode"))
                    return false;
                TrySettlement(ClientValue.Get(row, "settlement"), out var settlement);
                var cold = ColdChain(row);
                var scoreDelta = CompanyScoreDelta(ClientValue.Get(row, "companyScoreDelta"));
                items[i] = new ClientDeliveryRow(
                    id, contractId, status, origin, dest, route, cargo, assets, started, arrival, ready, completed,
                    reward, currency, scale, settlement, cold, scoreDelta,
                    ClientRouteFields.DistanceKm(row), ClientRouteFields.Routing(ClientValue.Get(row, "routing")),
                    ClientRouteChoiceParser.Plan(ClientValue.Get(row, "plan")),
                    ClientRouteChoiceParser.Upcoming(ClientValue.Get(row, "upcomingEvent")),
                    ClientRoadMomentParser.Parse(ClientValue.Get(row, "roadMoment")));
            }

            parsed = new ClientDeliveryPage(items, ClientValue.Get(map, "nextCursor") as string ?? "");
            return true;
        }

        public static bool TryMarket(object result, out ClientMarketState parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            ClientValue.TryBool(ClientValue.Get(map, "synthetic"), out var synthetic);
            ClientValue.TryString(ClientValue.Get(map, "marketVersion"), out var version);
            ClientValue.TryString(ClientValue.Get(map, "policy"), out var policy);
            ClientValue.TryInt(ClientValue.Get(map, "policyVersion"), out var policyVersion);
            var epoch = StringOrNumber(ClientValue.Get(map, "epoch"));
            ClientValue.TryString(ClientValue.Get(map, "periodEndsAt"), out var period);
            if (!ClientValue.TryList(ClientValue.Get(map, "conditions"), out var rows))
                rows = new object[0];
            var items = new ClientMarketCondition[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row))
                    return false;
                if (row.Contains("price") || row.Contains("currency"))
                    return false;
                ClientValue.TryString(ClientValue.Get(row, "cityId"), out var cityId);
                ClientValue.TryString(ClientValue.Get(row, "cargoId"), out var cargoId);
                ClientValue.TryInt(ClientValue.Get(row, "demandIndex"), out var demand);
                ClientValue.TryInt(ClientValue.Get(row, "supplyIndex"), out var supply);
                ClientValue.TryInt(ClientValue.Get(row, "adjustmentBps"), out var adj);
                ClientValue.TryInt(ClientValue.Get(row, "trendBps"), out var trend);
                items[i] = new ClientMarketCondition(cityId, cargoId, demand, supply, adj, trend);
            }

            parsed = new ClientMarketState(synthetic, version, policy, policyVersion, epoch, period, items);
            return true;
        }

        /// <summary>
        /// A contract or delivery row's "coldChain" flag. Absent, null or not a bool reads as false:
        /// an older backend sends no flag, and a bad one must not fail the page.
        /// </summary>
        internal static bool ColdChain(IDictionary row)
        {
            return row != null && ClientValue.TryBool(ClientValue.Get(row, "coldChain"), out var cold) && cold;
        }

        static bool TryItems(IDictionary map, out IList rows)
        {
            return ClientValue.TryList(ClientValue.Get(map, "items"), out rows);
        }

        public static bool TryCandidateAssets(IDictionary row, out ClientDeliveryAsset[] assets, out bool present)
        {
            assets = new ClientDeliveryAsset[0];
            present = false;
            if (row == null || !row.Contains("candidateAssets"))
                return true;
            present = true;
            if (!ClientValue.TryList(ClientValue.Get(row, "candidateAssets"), out var list))
                return false;
            if (list.Count != 2 && list.Count != 3)
                return false;
            var parsed = new ClientDeliveryAsset[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var entry) || entry.Count != 2)
                    return false;
                if (!ClientValue.TryString(ClientValue.Get(entry, "assetId"), out var assetId)
                    || !ClientValue.IsSafeContractId(assetId))
                    return false;
                if (!ClientValue.TryString(ClientValue.Get(entry, "kind"), out var kind)
                    || !IsCandidateKind(kind))
                    return false;
                parsed[i] = new ClientDeliveryAsset(assetId, kind);
            }

            if (!SelectionRolesValid(parsed))
                return false;
            assets = parsed;
            return true;
        }

        /// <summary>
        /// A contract row's <c>eligibleAssets</c>. Absent or not a list reads as null (the card then falls back to
        /// <c>candidateAssets</c>); an entry the client cannot read is left out, it must not hide the whole page.
        /// </summary>
        internal static ClientDeliveryAsset[] EligibleAssets(IDictionary row)
        {
            if (row == null || !ClientValue.TryList(ClientValue.Get(row, "eligibleAssets"), out var list))
                return null;
            var assets = new List<ClientDeliveryAsset>(list.Count);
            for (var i = 0; i < list.Count; i++)
            {
                if (ClientValue.TryMap(list[i], out var entry)
                    && ClientValue.TryString(ClientValue.Get(entry, "assetId"), out var assetId)
                    && ClientValue.IsSafeContractId(assetId)
                    && ClientValue.TryString(ClientValue.Get(entry, "kind"), out var kind)
                    && IsCandidateKind(kind))
                    assets.Add(new ClientDeliveryAsset(assetId, kind));
            }

            return assets.ToArray();
        }

        static bool IsCandidateKind(string kind)
        {
            return kind == "truck" || kind == "driver" || kind == "trailer";
        }

        static bool SelectionRolesValid(ClientDeliveryAsset[] assets)
        {
            var truck = 0;
            var driver = 0;
            var trailer = 0;
            for (var i = 0; i < assets.Length; i++)
            {
                var id = assets[i].AssetId;
                for (var j = 0; j < i; j++)
                {
                    if (assets[j].AssetId == id)
                        return false;
                }

                if (assets[i].Kind == "truck")
                    truck++;
                else if (assets[i].Kind == "driver")
                    driver++;
                else if (assets[i].Kind == "trailer")
                    trailer++;
                else
                    return false;
            }

            if (assets.Length == 2)
                return driver == 1 && truck == 1 && trailer == 0;
            return driver == 1 && truck == 1 && trailer == 1;
        }

        static ClientDeliveryAsset[] ParseAssets(object raw)
        {
            if (!ClientValue.TryList(raw, out var list))
                return new ClientDeliveryAsset[0];
            var assets = new ClientDeliveryAsset[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row))
                    return new ClientDeliveryAsset[0];
                ClientValue.TryString(ClientValue.Get(row, "assetId"), out var id);
                ClientValue.TryString(ClientValue.Get(row, "kind"), out var kind);
                assets[i] = new ClientDeliveryAsset(id, kind);
            }

            return assets;
        }

        /// <summary>
        /// Reads a settlement DTO. Absent or null is a v1 row. A DTO that is not a map, or whose
        /// amounts are not valid minor units in one valid currency/scale, is not shown (treated as
        /// absent) rather than failing the whole page. Unknown fields are ignored.
        /// </summary>
        public static bool TrySettlement(object raw, out ClientSettlement settlement)
        {
            settlement = default;
            if (raw == null || !ClientValue.TryMap(raw, out var map))
                return false;

            ClientValue.TryInt(ClientValue.Get(map, "settlementVersion"), out var version);
            ClientValue.TryString(ClientValue.Get(map, "policy"), out var policy);
            var gross = StringOrNumber(ClientValue.Get(map, "grossReward"));
            var fuel = StringOrNumber(ClientValue.Get(map, "fuelCost"));
            var driver = StringOrNumber(ClientValue.Get(map, "driverCost"));
            var maintenance = StringOrNumber(ClientValue.Get(map, "maintenanceCost"));
            var toll = StringOrNumber(ClientValue.Get(map, "tollCost"));
            var total = StringOrNumber(ClientValue.Get(map, "totalOperatingCosts"));
            var net = StringOrNumber(ClientValue.Get(map, "netReward"));
            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency))
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale))
                return false;
            if (!ClientMoney.TryValidate(gross, currency, scale)
                || !ClientMoney.TryValidate(fuel, currency, scale)
                || !ClientMoney.TryValidate(driver, currency, scale)
                || !ClientMoney.TryValidate(maintenance, currency, scale)
                || !ClientMoney.TryValidate(toll, currency, scale)
                || !ClientMoney.TryValidate(total, currency, scale)
                || !ClientMoney.TryValidate(net, currency, scale))
                return false;

            // The warehouse bonus (SETTLEMENT_CONTRACT "Depo bonusu") is optional and already in the net
            // reward. Absent is no bonus; a bad value hides only the bonus row, not the settlement.
            ClientValue.TryInt(ClientValue.Get(map, "warehouseBonusBps"), out var bonusBps);
            var bonus = StringOrNumber(ClientValue.Get(map, "warehouseBonus"));
            if (bonus.Length > 0 && !ClientMoney.TryValidate(bonus, currency, scale))
                bonus = "";
            // The İ6 speed premium (route_choice_v2 terms only) is optional the same way and already in the net
            // reward. Older terms have neither field.
            ClientValue.TryInt(ClientValue.Get(map, "speedPremiumBps"), out var premiumBps);
            var premium = StringOrNumber(ClientValue.Get(map, "speedPremium"));
            if (premium.Length > 0 && !ClientMoney.TryValidate(premium, currency, scale))
                premium = "";
            settlement = new ClientSettlement(
                version, policy, gross, fuel, driver, maintenance, toll, total, net, currency, scale, bonusBps, bonus,
                premiumBps, premium);
            return true;
        }

        static string StringOrNumber(object value)
        {
            if (value == null)
                return "";
            if (value is string text)
                return text;
            if (value is int i)
                return i.ToString();
            if (value is long l)
                return l.ToString();
            return "";
        }
    }

    /// <summary>
    /// Reads the İ2 route fields of a contract or delivery row: <c>distanceKm</c> and the optional <c>routing</c>
    /// block. Both are display data; a missing or malformed value is simply absent, never a failed read.
    /// </summary>
    public static class ClientRouteFields
    {
        public const int NoDistance = -1;

        public static int DistanceKm(IDictionary row)
        {
            return Km(ClientValue.Get(row, "distanceKm"));
        }

        public static ClientRouting Routing(object value)
        {
            if (!ClientValue.TryMap(value, out var map))
                return default;
            var edges = Ids(ClientValue.Get(map, "edgeIds"));
            if (edges == null || edges.Length == 0)
                return default;
            var nodes = Ids(ClientValue.Get(map, "nodeIds"));
            ClientValue.TryString(ClientValue.Get(map, "routeId"), out var routeId);
            ClientValue.TryString(ClientValue.Get(map, "kind"), out var kind);
            ClientValue.TryString(ClientValue.Get(map, "networkVersion"), out var version);
            ClientValue.TryBool(ClientValue.Get(map, "mountainPass"), out var pass);
            var duration = ClientValue.Get(map, "durationMs");
            long durationMs = duration is int di ? di : duration is long dl ? dl : duration is double dd && dd >= 0d && dd < 9e15 ? (long)dd : 0L;
            return new ClientRouting(
                routeId, kind, version, nodes, edges,
                Km(ClientValue.Get(map, "distanceKm")),
                Km(ClientValue.Get(map, "motorwayKm")),
                pass,
                Km(ClientValue.Get(map, "driveMinutes")),
                durationMs);
        }

        static int Km(object value)
        {
            if (ClientValue.TryInt(value, out var whole))
                return whole >= 0 ? whole : NoDistance;
            if (value is double real && real >= 0d && real < int.MaxValue)
                return (int)System.Math.Round(real);
            return NoDistance;
        }

        static string[] Ids(object value)
        {
            if (!ClientValue.TryList(value, out var list))
                return null;
            var ids = new string[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryString(list[i], out var id) || id.Length == 0)
                    return null;
                ids[i] = id;
            }

            return ids;
        }
    }

    public static class ClientRoadFilter
    {
        public static bool CanPresentAsRoad(ClientDeliveryRow row)
        {
            if (string.IsNullOrEmpty(row.DeliveryId) || string.IsNullOrEmpty(row.ContractId))
                return false;
            if (row.Status != "active" && row.Status != "in_progress")
                return false;
            return Map.ClientStoreBridge.CityKnown(row.OriginCityId)
                && Map.ClientStoreBridge.CityKnown(row.DestinationCityId);
        }
    }
}
