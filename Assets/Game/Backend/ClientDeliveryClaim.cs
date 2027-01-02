namespace LogistiCore.Backend
{
    /// <summary>
    /// What claimDeliveryReward answered (DELIVERY_CONTRACT, SETTLEMENT_CONTRACT, COMPANY_SCORE_CONTRACT §5,
    /// CITY_UNLOCK_CONTRACT §9), for the result card. Every amount is the backend's; none is derived from another.
    /// </summary>
    public readonly struct ClientDeliveryClaim
    {
        public ClientDeliveryClaim(
            string deliveryId,
            string completedAt,
            string reward,
            string currency,
            int scale,
            ClientSettlement settlement,
            int companyScoreDelta,
            string cityBonusCityId,
            string cityBonus,
            int xpGained = 0,
            string cityVisitCityId = "",
            int cityVisitXp = 0)
        {
            CityVisitCityId = cityVisitCityId ?? "";
            CityVisitXp = cityVisitXp < 0 ? 0 : cityVisitXp;
            DeliveryId = deliveryId ?? "";
            CompletedAt = completedAt ?? "";
            Reward = reward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            Settlement = settlement;
            CompanyScoreDelta = companyScoreDelta;
            CityBonusCityId = cityBonusCityId ?? "";
            CityBonus = cityBonus ?? "";
            XpGained = xpGained < 0 ? 0 : xpGained;
        }

        public string DeliveryId { get; }
        public string CompletedAt { get; }

        /// <summary>The gross reward, minor units.</summary>
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }
        public ClientSettlement Settlement { get; }

        /// <summary><see cref="ClientCompanyScore.NoDelta"/> when the result carries none.</summary>
        public int CompanyScoreDelta { get; }
        public string CityBonusCityId { get; }

        /// <summary>The new city's first delivery bonus, minor units; paid beside the net reward. Empty when none was paid.</summary>
        public string CityBonus { get; }

        /// <summary>The XP this delivery gave (DELIVERY_CONTRACT <c>xpGained</c>); 0 when the answer carries none.</summary>
        public int XpGained { get; }

        /// <summary>The city this delivery was the first one into (CITY_UNLOCK_CONTRACT §9a <c>cityVisit</c>); empty otherwise.</summary>
        public string CityVisitCityId { get; }

        /// <summary>The XP the company got for knowing that city, beside <see cref="XpGained"/>.</summary>
        public int CityVisitXp { get; }
    }

    /// <summary>
    /// Reads a claimDeliveryReward result. Without a valid id, <c>completed</c> status and reward it is no answer; a
    /// bad optional part (settlement, score, city bonus) is only left out. Unknown fields are ignored.
    /// </summary>
    public static class ClientDeliveryClaimParser
    {
        public static bool TryParse(object result, out ClientDeliveryClaim claim)
        {
            claim = default;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "deliveryId"), out var deliveryId)
                || string.IsNullOrEmpty(deliveryId)
                || !ClientValue.TryString(ClientValue.Get(map, "status"), out var status)
                || status != "completed")
                return false;
            ClientValue.TryString(ClientValue.Get(map, "reward"), out var reward);
            ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency);
            if (!ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale)
                || !ClientMoney.TryValidate(reward, currency, scale))
                return false;

            ClientValue.TryString(ClientValue.Get(map, "completedAt"), out var completedAt);
            ClientReadParser.TrySettlement(ClientValue.Get(map, "settlement"), out var settlement);
            ClientReadParser.TryClaimCompanyScoreDelta(result, out var delta);
            // At most one bonus is ever paid per delivery (§9); the field is a list.
            var bonusCity = "";
            var bonus = "";
            if (ClientValue.TryList(ClientValue.Get(map, "cityBonuses"), out var list)
                && list.Count > 0
                && ClientValue.TryMap(list[0], out var row)
                && ClientValue.TryString(ClientValue.Get(row, "bonus"), out var amount)
                && ClientMoney.TryValidate(amount, currency, scale))
            {
                ClientValue.TryString(ClientValue.Get(row, "cityId"), out bonusCity);
                bonus = amount;
            }

            // Its own field: never worked out from two totals (an older server sends none and the card shows none).
            if (!ClientValue.TryInt(ClientValue.Get(map, "xpGained"), out var xp) || xp < 0)
                xp = 0;
            var visited = "";
            var visitXp = 0;
            if (ClientValue.TryMap(ClientValue.Get(map, "cityVisit"), out var visit)
                && ClientValue.TryInt(ClientValue.Get(visit, "xp"), out var known)
                && known > 0
                && ClientValue.TryString(ClientValue.Get(visit, "cityId"), out visited)
                && !string.IsNullOrEmpty(visited))
                visitXp = known;
            else
                visited = "";
            claim = new ClientDeliveryClaim(deliveryId, completedAt, reward, currency, scale, settlement, delta, bonusCity, bonus, xp, visited, visitXp);
            return true;
        }
    }
}
