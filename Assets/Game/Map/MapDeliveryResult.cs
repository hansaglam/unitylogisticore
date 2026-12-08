using System;
using System.Globalization;
using LogistiCore.Localization;

namespace LogistiCore.Map
{
    /// <summary>
    /// One completed getMyDeliveries row, as the delivery result screen shows it. Every value is
    /// the backend's: the reward is the settled contract amount (a decimal string of minor units)
    /// with its own currency and scale, and the trip time is the server's
    /// <c>expectedArrivalAt - startedAt</c> (the duration the pinned delivery rules gave the trip).
    /// The backend has no score field, so the score is always shown as missing.
    /// </summary>
    public readonly struct MapDeliveryResult
    {
        /// <summary>Highest scale shown exactly by <see cref="LocalizedFormatting.Currency"/> (two places).</summary>
        public const int MaxShownScale = 2;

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
            string completedAt)
        {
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
        }

        public string DeliveryId { get; }
        public string ContractId { get; }
        public string OriginCityId { get; }
        public string DestinationCityId { get; }
        public string CargoId { get; }
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }
        public string StartedAt { get; }
        public string ExpectedArrivalAt { get; }
        public string CompletedAt { get; }

        public bool IsValid => !string.IsNullOrEmpty(DeliveryId);

        /// <summary>The backend sends no score or rating for a delivery.</summary>
        public bool HasScore => false;

        /// <summary>
        /// The reward in major units: the backend's minor-unit digits moved <see cref="Scale"/> places.
        /// Only a unit conversion for display; nothing is added, rounded or estimated.
        /// </summary>
        public bool TryRewardAmount(out decimal amount)
        {
            amount = 0m;
            if (string.IsNullOrEmpty(Reward) || Reward.Length > 24 || Scale < 0 || Scale > MaxShownScale)
                return false;
            for (var i = 0; i < Reward.Length; i++)
            {
                if (Reward[i] < '0' || Reward[i] > '9')
                    return false;
            }

            if (!decimal.TryParse(Reward, NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
                return false;

            var divisor = 1m;
            for (var i = 0; i < Scale; i++)
                divisor *= 10m;
            amount = minor / divisor;
            return true;
        }

        /// <summary>The trip time the server set: expected arrival minus start, both server timestamps.</summary>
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

        public string RewardText(CultureInfo culture)
        {
            if (culture == null || !TryRewardAmount(out var amount))
                return LocalizedFormatting.Missing;
            return LocalizedFormatting.Currency(amount, Currency, culture);
        }

        public string TripTimeText(CultureInfo culture)
        {
            if (culture == null || !TryTripTime(out var value))
                return LocalizedFormatting.Missing;
            return LocalizedFormatting.Duration(value, culture);
        }

        public string ScoreText()
        {
            return LocalizedFormatting.Missing;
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
