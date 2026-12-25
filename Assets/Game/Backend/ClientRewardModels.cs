namespace LogistiCore.Backend
{
    /// <summary>
    /// What a claim result says the player received, for the reward popup only. Every value is the
    /// backend's: <see cref="RewardMinor"/> and <see cref="RewardXp"/> are the amounts the claim credited,
    /// <see cref="Xp"/> and <see cref="Level"/> the company's progression after it. A value the result did not
    /// carry is empty (money) or -1 (numbers). The client never derives one from another.
    /// </summary>
    public readonly struct ClientClaimReward
    {
        public ClientClaimReward(string rewardMinor, string currency, int scale, int rewardXp, int xp, int level, int gold = 0)
        {
            Gold = gold < 0 ? 0 : gold;
            RewardMinor = rewardMinor ?? "";
            Currency = currency ?? "";
            Scale = scale;
            RewardXp = rewardXp;
            Xp = xp;
            Level = level;
        }

        public string RewardMinor { get; }
        public string Currency { get; }
        public int Scale { get; }

        /// <summary>XP the claim credited; -1 when the result carries none.</summary>
        public int RewardXp { get; }

        /// <summary>The company's XP after the claim; -1 when absent.</summary>
        public int Xp { get; }

        /// <summary>The company's level after the claim; -1 when absent.</summary>
        public int Level { get; }

        /// <summary>The claim's <c>altin</c>; 0 when the result carries none.</summary>
        public int Gold { get; }

        public bool HasMoney => RewardMinor.Length > 0 && ClientMoney.TryValidate(RewardMinor, Currency, Scale);
    }

    /// <summary>
    /// Reads the reward fields of claim results for display (DAILY_QUESTS_CONTRACT: claimLoginReward and
    /// claimQuestReward results <c>{rewardMinor, rewardXp, currency, scale, balance, xp, level, …}</c>). Unknown
    /// fields are tolerated; a malformed field reads as absent. Nothing here changes game state.
    /// </summary>
    public static class ClientRewardParser
    {
        public static bool TryDailyClaim(object result, out ClientClaimReward reward)
        {
            reward = default;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "status"), out var status) || status != "claimed")
                return false;

            var minor = ClientValue.Get(map, "rewardMinor");
            // The contract sends minor units as a decimal string; a whole number is read the same way.
            var rewardMinor = minor is string text
                ? text
                : ClientValue.TryInt(minor, out var number) && number >= 0
                    ? number.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : "";
            ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency);
            if (!ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale))
                scale = 0;
            if (!ClientMoney.TryValidate(rewardMinor, currency, scale))
                rewardMinor = "";
            reward = new ClientClaimReward(
                rewardMinor,
                currency,
                scale,
                NonNegative(ClientValue.Get(map, "rewardXp")),
                NonNegative(ClientValue.Get(map, "xp")),
                Positive(ClientValue.Get(map, "level")),
                NonNegative(ClientValue.Get(map, "altin")));
            return true;
        }

        static int NonNegative(object value)
        {
            return ClientValue.TryInt(value, out var number) && number >= 0 ? number : -1;
        }

        static int Positive(object value)
        {
            return ClientValue.TryInt(value, out var number) && number > 0 ? number : -1;
        }
    }
}
