using System;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;

namespace LogistiCore.Map
{
    /// <summary>The four operating cost categories of a v2 settlement, in display order.</summary>
    public enum MapDeliveryCost
    {
        Fuel = 0,
        Driver = 1,
        Maintenance = 2,
        Toll = 3
    }

    /// <summary>
    /// The v2 net settlement of a completed delivery, exactly as getMyDeliveries sent it
    /// (OPERATING_COST_CONTRACT): decimal minor-unit strings in one currency and scale. Display only;
    /// the client never adds, subtracts or checks these amounts. <see cref="Present"/> is false for a
    /// v1 delivery, which has no settlement.
    /// </summary>
    public readonly struct MapDeliverySettlement
    {
        public const int CostCount = 4;

        public MapDeliverySettlement(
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
        public string GrossReward { get; }
        public string FuelCost { get; }
        public string DriverCost { get; }
        public string MaintenanceCost { get; }
        public string TollCost { get; }
        public string TotalOperatingCosts { get; }
        public string NetReward { get; }
        public string Currency { get; }
        public int Scale { get; }

        /// <summary>The backend's warehouse bonus share in basis points; 0 when absent.</summary>
        public int WarehouseBonusBps { get; }

        /// <summary>The backend's warehouse bonus, minor units, already inside <see cref="NetReward"/>; empty when absent.</summary>
        public string WarehouseBonus { get; }

        /// <summary>The backend's İ6 speed premium share in basis points; 0 when absent (older terms).</summary>
        public int SpeedPremiumBps { get; }

        /// <summary>The backend's speed premium, minor units, already inside <see cref="NetReward"/>; empty when absent.</summary>
        public string SpeedPremium { get; }

        /// <summary>True when the backend sent a speed premium above zero. Display only.</summary>
        public bool HasSpeedPremium =>
            Present
            && MapDeliveryResult.TryAmount(SpeedPremium, Scale, out var amount)
            && amount > 0m;

        /// <summary>The premium with a plus sign ("+291.44 LGC"); "—" without one. Never computed on the client.</summary>
        public string SpeedPremiumText(CultureInfo culture)
        {
            if (!HasSpeedPremium)
                return LocalizedFormatting.Missing;
            var text = MapDeliveryResult.MoneyText(SpeedPremium, Currency, Scale, culture);
            return text == LocalizedFormatting.Missing ? text : MapDeliveryResult.BonusSign + text;
        }

        /// <summary>The premium share as a signed percent ("+9.8%"); empty when the backend sent no share.</summary>
        public string SpeedPremiumShareText(CultureInfo culture)
        {
            if (!HasSpeedPremium || SpeedPremiumBps <= 0 || culture == null)
                return "";
            var bps = Math.Min(SpeedPremiumBps, 100000);
            return LocalizedFormatting.SignedPercent(bps / 10000.0, culture, bps % 100 == 0 ? 0 : 1);
        }

        public string Cost(MapDeliveryCost kind)
        {
            switch (kind)
            {
                case MapDeliveryCost.Fuel:
                    return FuelCost;
                case MapDeliveryCost.Driver:
                    return DriverCost;
                case MapDeliveryCost.Maintenance:
                    return MaintenanceCost;
                default:
                    return TollCost;
            }
        }
    }

    /// <summary>
    /// One completed getMyDeliveries row, as the delivery result screen shows it. Every value is
    /// the backend's:
    /// - v2 deliveries carry a <see cref="Settlement"/>: the headline is its net reward (what the
    ///   claim credited), with fuel, driver, maintenance and toll costs and the gross reward below;
    /// - v1 deliveries have none: the headline falls back to the gross <see cref="Reward"/>;
    /// - the trip time is the server's <c>expectedArrivalAt - startedAt</c> (the planned duration);
    /// - the Company Score contribution is the backend's <c>companyScoreDelta</c>
    ///   (COMPANY_SCORE_CONTRACT §5.2); without it (older rows, an older backend) the tile is hidden.
    /// </summary>
    public readonly struct MapDeliveryResult
    {
        /// <summary>Highest backend scale accepted for display (two places; <see cref="LocalizedFormatting.Money"/> shows whole units).</summary>
        public const int MaxShownScale = 2;

        /// <summary>Minus sign shown in front of a cost (display only).</summary>
        public const string CostSign = "−";

        /// <summary>Plus sign shown in front of the warehouse bonus (display only).</summary>
        public const string BonusSign = "+";

        public MapDeliveryResult(
            string deliveryId,
            string contractId,
            string originCityId,
            string destinationCityId,
            string cargoId,
            string reward,
            string currency,
            int scale,
            string startedAt,
            string expectedArrivalAt,
            string completedAt,
            MapDeliverySettlement settlement = default,
            bool coldChain = false,
            int companyScoreDelta = NoCompanyScore,
            MapRouteDelay[] delays = null,
            string cityBonusCityId = "",
            string cityBonus = "",
            int reroutes = 0,
            ClientRoadMoment moment = null,
            int xpGained = 0,
            string visitCityId = "",
            int visitXp = 0)
        {
            VisitCityId = visitCityId ?? "";
            VisitXp = visitXp < 0 ? 0 : visitXp;
            XpGained = xpGained < 0 ? 0 : xpGained;
            Reroutes = reroutes < 0 ? 0 : reroutes;
            Moment = moment;
            _delays = delays;
            CityBonusCityId = cityBonusCityId ?? "";
            CityBonus = cityBonus ?? "";
            DeliveryId = deliveryId ?? "";
            ContractId = contractId ?? "";
            OriginCityId = originCityId ?? "";
            DestinationCityId = destinationCityId ?? "";
            CargoId = cargoId ?? "";
            Reward = reward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            StartedAt = startedAt ?? "";
            ExpectedArrivalAt = expectedArrivalAt ?? "";
            CompletedAt = completedAt ?? "";
            Settlement = settlement;
            ColdChain = coldChain;
            CompanyScoreDelta = companyScoreDelta < 0 ? NoCompanyScore : companyScoreDelta;
        }

        readonly MapRouteDelay[] _delays;
        static readonly MapRouteDelay[] NoDelays = new MapRouteDelay[0];

        /// <summary>The road events that moved this delivery's arrival (<c>plan.delays[]</c>, backend values).</summary>
        public MapRouteDelay[] Delays => _delays ?? NoDelays;

        /// <summary>How many times the truck changed its road (<c>plan.rerouteCount</c>).</summary>
        public int Reroutes { get; }

        /// <summary>The answered road moment of this delivery, for the road diary; null without one.</summary>
        public ClientRoadMoment Moment { get; }

        /// <summary>The XP this delivery gave, from the claim's answer; 0 without one (getMyDeliveries rows never carry it).</summary>
        public int XpGained { get; }
        public bool HasXp => XpGained > 0;

        /// <summary>The city this delivery was the company's first one into, with the XP for knowing it (the backend's).</summary>
        public string VisitCityId { get; }
        public int VisitXp { get; }
        public bool HasVisit => VisitXp > 0 && !string.IsNullOrEmpty(VisitCityId);

        /// <summary>The new city whose first delivery bonus this claim paid; empty without one.</summary>
        public string CityBonusCityId { get; }

        /// <summary>That bonus, minor units in <see cref="Currency"/>: paid beside the net reward, not inside it.</summary>
        public string CityBonus { get; }

        /// <summary>True when the claim's answer carried a new city bonus (getMyDeliveries rows never do).</summary>
        public bool HasCityBonus => TryAmount(CityBonus, Scale, out var amount) && amount > 0m;

        public string CityBonusText(CultureInfo culture)
        {
            return HasCityBonus ? MoneyText(CityBonus, Currency, Scale, culture) : LocalizedFormatting.Missing;
        }

        /// <summary>No Company Score contribution (the backend sent none).</summary>
        public const int NoCompanyScore = -1;

        public string DeliveryId { get; }
        public string ContractId { get; }
        public string OriginCityId { get; }
        public string DestinationCityId { get; }
        public string CargoId { get; }

        /// <summary>The gross reward (the settled contract amount), minor units.</summary>
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }
        public string StartedAt { get; }
        public string ExpectedArrivalAt { get; }
        public string CompletedAt { get; }
        public MapDeliverySettlement Settlement { get; }

        /// <summary>Cold cargo (soğuk yük), the backend's delivery flag.</summary>
        public bool ColdChain { get; }

        public bool IsValid => !string.IsNullOrEmpty(DeliveryId);

        /// <summary>A v2 delivery: net headline and cost breakdown.</summary>
        public bool HasSettlement => Settlement.Present;

        /// <summary>The backend's Company Score contribution of this delivery; <see cref="NoCompanyScore"/> when absent.</summary>
        public int CompanyScoreDelta { get; }

        /// <summary>True when the backend sent the delivery's Company Score contribution (0 included: a capped delivery).</summary>
        public bool HasCompanyScore => CompanyScoreDelta >= 0;

        /// <summary>The contribution with a plus sign ("+1,174", "+1.174"); "—" without one. Never derived on the client.</summary>
        public string CompanyScoreText(CultureInfo culture)
        {
            if (!HasCompanyScore || culture == null)
                return LocalizedFormatting.Missing;
            return BonusSign + CompanyScoreDelta.ToString("N0", culture);
        }

        /// <summary>The gross reward in major units: the backend's minor units moved <see cref="Scale"/> places.</summary>
        public bool TryRewardAmount(out decimal amount)
        {
            return TryAmount(Reward, Scale, out amount);
        }

        /// <summary>The planned trip time the server set: expected arrival minus start.</summary>
        public bool TryTripTime(out TimeSpan value)
        {
            value = TimeSpan.Zero;
            if (!TryTime(StartedAt, out var started) || !TryTime(ExpectedArrivalAt, out var arrival))
                return false;
            if (arrival < started)
                return false;
            value = arrival - started;
            return true;
        }

        /// <summary>The headline: net reward for a v2 delivery, else the gross reward.</summary>
        public string HeadlineText(CultureInfo culture)
        {
            return HasSettlement
                ? MoneyText(Settlement.NetReward, Settlement.Currency, Settlement.Scale, culture)
                : RewardText(culture);
        }

        /// <summary>The gross reward from the row's own reward, currency and scale.</summary>
        public string RewardText(CultureInfo culture)
        {
            return MoneyText(Reward, Currency, Scale, culture);
        }

        /// <summary>The settlement's gross reward; "—" without a settlement.</summary>
        public string GrossText(CultureInfo culture)
        {
            return HasSettlement
                ? MoneyText(Settlement.GrossReward, Settlement.Currency, Settlement.Scale, culture)
                : LocalizedFormatting.Missing;
        }

        /// <summary>One operating cost, with a minus sign when it is above zero; "—" without a settlement.</summary>
        public string CostText(MapDeliveryCost kind, CultureInfo culture)
        {
            if (!HasSettlement)
                return LocalizedFormatting.Missing;
            var minor = Settlement.Cost(kind);
            var text = MoneyText(minor, Settlement.Currency, Settlement.Scale, culture);
            if (text == LocalizedFormatting.Missing || !TryAmount(minor, Settlement.Scale, out var amount) || amount <= 0m)
                return text;
            return CostSign + text;
        }

        /// <summary>
        /// True when the v2 settlement carries a warehouse bonus above zero (the backend's amount; the
        /// net reward already includes it). Absent or zero: the bonus row is hidden.
        /// </summary>
        public bool HasWarehouseBonus =>
            HasSettlement
            && TryAmount(Settlement.WarehouseBonus, Settlement.Scale, out var amount)
            && amount > 0m;

        /// <summary>The bonus with a plus sign ("+1,234.50 LGC"); "—" without one.</summary>
        public string WarehouseBonusText(CultureInfo culture)
        {
            if (!HasWarehouseBonus)
                return LocalizedFormatting.Missing;
            var text = MoneyText(Settlement.WarehouseBonus, Settlement.Currency, Settlement.Scale, culture);
            return text == LocalizedFormatting.Missing ? text : BonusSign + text;
        }

        /// <summary>
        /// The bonus share as a whole percent with a plus sign ("+15%", "+%15"); empty when the backend
        /// sent no share. Display only: the share is the backend's, nothing is computed from it.
        /// </summary>
        public string WarehouseBonusShareText(CultureInfo culture)
        {
            if (!HasWarehouseBonus || Settlement.WarehouseBonusBps <= 0 || culture == null)
                return "";
            var bps = Math.Min(Settlement.WarehouseBonusBps, 100000);
            return LocalizedFormatting.SignedPercent(bps / 10000.0, culture, bps % 100 == 0 ? 0 : 1);
        }

        /// <summary>True when the v2 settlement carries an İ6 speed premium above zero (already in the net headline).</summary>
        public bool HasSpeedPremium => HasSettlement && Settlement.HasSpeedPremium;

        /// <summary>The premium with a plus sign; "—" without one.</summary>
        public string SpeedPremiumText(CultureInfo culture)
        {
            return HasSettlement ? Settlement.SpeedPremiumText(culture) : LocalizedFormatting.Missing;
        }

        /// <summary>The premium share ("+9.8%"); empty without one.</summary>
        public string SpeedPremiumShareText(CultureInfo culture)
        {
            return HasSettlement ? Settlement.SpeedPremiumShareText(culture) : "";
        }

        public string TripTimeText(CultureInfo culture)
        {
            if (culture == null || !TryTripTime(out var value))
                return LocalizedFormatting.Missing;
            return LocalizedFormatting.Duration(value, culture);
        }

        /// <summary>
        /// Backend minor units through <see cref="LocalizedFormatting.Money"/> (whole LGC, 12 Dec) with the
        /// backend's currency; "—" when the amount, currency or scale is not valid.
        /// </summary>
        public static string MoneyText(string minorUnits, string currency, int scale, CultureInfo culture)
        {
            if (culture == null || !TryAmount(minorUnits, scale, out var amount))
                return LocalizedFormatting.Missing;
            return LocalizedFormatting.Money(amount, currency, culture);
        }

        /// <summary>
        /// Minor-unit digits moved <paramref name="scale"/> places: only a unit conversion for display;
        /// nothing is added, rounded or estimated.
        /// </summary>
        public static bool TryAmount(string minorUnits, int scale, out decimal amount)
        {
            amount = 0m;
            if (string.IsNullOrEmpty(minorUnits) || minorUnits.Length > 24 || scale < 0 || scale > MaxShownScale)
                return false;
            for (var i = 0; i < minorUnits.Length; i++)
            {
                if (minorUnits[i] < '0' || minorUnits[i] > '9')
                    return false;
            }

            if (!decimal.TryParse(minorUnits, NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
                return false;

            var divisor = 1m;
            for (var i = 0; i < scale; i++)
                divisor *= 10m;
            amount = minor / divisor;
            return true;
        }

        internal static bool TryTime(string text, out DateTimeOffset value)
        {
            value = default;
            if (string.IsNullOrEmpty(text))
                return false;
            return DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out value);
        }
    }
}
