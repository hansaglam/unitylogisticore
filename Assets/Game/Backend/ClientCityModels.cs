using System.Collections;
using System.Collections.Generic;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The city unlock callables (CITY_UNLOCK_CONTRACT §6–§7): one read and two commands. Their own list, like the
    /// facility and daily callables, so the shared catalog is not edited.
    /// </summary>
    public static class ClientCityCallables
    {
        public const string GetMyCityState = "getMyCityState";
        public const string SelectHeadquarters = "selectHeadquarters";
        public const string UnlockCity = "unlockCity";

        public static bool IsRead(string name)
        {
            return name == GetMyCityState;
        }

        public static bool IsCommand(string name)
        {
            return name == SelectHeadquarters || name == UnlockCity;
        }
    }

    /// <summary>
    /// One city of getMyCityState (§7): open or not, and for a city that is not a start city its ring, price and
    /// level gate. All the backend's; the client computes none of it. Money stays a minor-unit string.
    /// </summary>
    public readonly struct ClientCityTerms
    {
        public ClientCityTerms(
            string cityId,
            bool open,
            int ring,
            string priceMinor,
            int requiredLevel,
            bool freeNeighbour,
            string firstDeliveryBonusMinor,
            bool firstDeliveryBonusPaid,
            string typicalDryCargoId = "",
            string typicalColdCargoId = "",
            string adPriceMinor = "")
        {
            CityId = cityId ?? "";
            Open = open;
            Ring = ring;
            PriceMinor = priceMinor ?? "";
            RequiredLevel = requiredLevel;
            FreeNeighbour = freeNeighbour;
            FirstDeliveryBonusMinor = firstDeliveryBonusMinor ?? "";
            FirstDeliveryBonusPaid = firstDeliveryBonusPaid;
            TypicalDryCargoId = typicalDryCargoId ?? "";
            TypicalColdCargoId = typicalColdCargoId ?? "";
            AdPriceMinor = adPriceMinor ?? "";
        }

        public string CityId { get; }
        public bool Open { get; }

        /// <summary>1..4; 0 for a start city (open to everyone, no price).</summary>
        public int Ring { get; }

        /// <summary>The unlock price in minor units; "" for a start city.</summary>
        public string PriceMinor { get; }

        /// <summary>The company level the unlock needs; 0 for a start city.</summary>
        public int RequiredLevel { get; }

        public bool FreeNeighbour { get; }

        /// <summary>The one-time first delivery bonus in minor units; "" when the city has none.</summary>
        public string FirstDeliveryBonusMinor { get; }

        public bool FirstDeliveryBonusPaid { get; }

        /// <summary>
        /// City character (§7 typicalCargoIds): the dry and the cold cargo that leave this city more often; "" when the
        /// read does not say. The table is the backend's: the client keeps none.
        /// </summary>
        public string TypicalDryCargoId { get; }
        public string TypicalColdCargoId { get; }

        /// <summary>The unlock price after a watched ad, in minor units (AD_REWARD_CONTRACT §3); "" when the read has none.</summary>
        public string AdPriceMinor { get; }

        public bool HasTypicalCargo => !string.IsNullOrEmpty(TypicalDryCargoId) && !string.IsNullOrEmpty(TypicalColdCargoId);

        public bool IsStartCity => Ring == 0;
        public bool HasPrice => PriceMinor.Length > 0;
        public bool HasFirstDeliveryBonus => FirstDeliveryBonusMinor.Length > 0;
    }

    /// <summary>getMyCityState as parsed: the headquarters (or none yet) and every city's terms, in the backend's order.</summary>
    public sealed class ClientCityState
    {
        readonly ClientCityTerms[] _cities;
        readonly Dictionary<string, int> _index;
        readonly Dictionary<string, string[]> _options;

        public ClientCityState(string headquartersCityId, string rulesVersion, string currency, int scale, ClientCityTerms[] cities)
            : this(headquartersCityId, rulesVersion, currency, scale, cities, null)
        {
        }

        /// <param name="headquartersOptions">
        /// §7 headquartersOptions (akış bulgusu 7): each city's two free neighbours, as selectHeadquarters would open
        /// them; only while no headquarters is chosen. Null when the read has none.
        /// </param>
        public ClientCityState(
            string headquartersCityId,
            string rulesVersion,
            string currency,
            int scale,
            ClientCityTerms[] cities,
            Dictionary<string, string[]> headquartersOptions)
        {
            _options = headquartersOptions;
            HeadquartersCityId = headquartersCityId ?? "";
            RulesVersion = rulesVersion ?? "";
            Currency = currency ?? "";
            Scale = scale;
            _cities = cities ?? new ClientCityTerms[0];
            _index = new Dictionary<string, int>(_cities.Length);
            for (var i = 0; i < _cities.Length; i++)
                _index[_cities[i].CityId] = i;
        }

        /// <summary>The chosen headquarters' city id; "" while the player has not chosen one.</summary>
        public string HeadquartersCityId { get; }
        public bool HasHeadquarters => HeadquartersCityId.Length > 0;
        public string RulesVersion { get; }
        public string Currency { get; }
        public int Scale { get; }

        /// <summary>What any locked city costs in Gold (§7 <c>cityGoldPrice</c>); 0 when the backend names none.</summary>
        public int GoldPrice { get; internal set; }
        public int Count => _cities.Length;

        public ClientCityTerms At(int index)
        {
            return _cities[index];
        }

        public bool TryGet(string cityId, out ClientCityTerms terms)
        {
            if (cityId != null && _index.TryGetValue(cityId, out var i))
            {
                terms = _cities[i];
                return true;
            }

            terms = default;
            return false;
        }

        public bool IsOpen(string cityId)
        {
            return TryGet(cityId, out var terms) && terms.Open;
        }

        /// <summary>True when the read carries the headquarters preview (§7 headquartersOptions).</summary>
        public bool HasHeadquartersOptions => _options != null && !HasHeadquarters;

        /// <summary>
        /// The two cities choosing <paramref name="cityId"/> as headquarters opens for free, in the backend's order,
        /// from the read's preview. False without a preview or for a city it does not list: never computed here.
        /// </summary>
        public bool TryFreeNeighbours(string cityId, out string first, out string second)
        {
            first = "";
            second = "";
            if (!HasHeadquartersOptions || cityId == null || !_options.TryGetValue(cityId, out var ids) || ids == null || ids.Length != 2)
                return false;
            first = ids[0];
            second = ids[1];
            return true;
        }
    }

    /// <summary>selectHeadquarters' result (§6): the chosen city and the cities it opened.</summary>
    public sealed class ClientHeadquartersResult
    {
        public ClientHeadquartersResult(string headquartersCityId, string[] openedCityIds, string[] freeNeighbourCityIds)
        {
            HeadquartersCityId = headquartersCityId ?? "";
            OpenedCityIds = openedCityIds ?? new string[0];
            FreeNeighbourCityIds = freeNeighbourCityIds ?? new string[0];
        }

        public string HeadquartersCityId { get; }
        public string[] OpenedCityIds { get; }
        public string[] FreeNeighbourCityIds { get; }
    }

    /// <summary>unlockCity's result (§6): the opened city, what it cost and the balance after, in minor units.</summary>
    public sealed class ClientCityUnlockResult
    {
        public ClientCityUnlockResult(string cityId, string priceMinor, string balanceMinor, string currency, int scale)
        {
            CityId = cityId ?? "";
            PriceMinor = priceMinor ?? "";
            BalanceMinor = balanceMinor ?? "";
            Currency = currency ?? "";
            Scale = scale;
        }

        public string CityId { get; }
        public string PriceMinor { get; }
        public string BalanceMinor { get; }
        public string Currency { get; }
        public int Scale { get; }

        /// <summary>Paid with Gold (§6 <c>payWith:"gold"</c>): <see cref="GoldPrice"/> and <see cref="GoldBalance"/> hold, the LGC fields are "".</summary>
        public bool ByGold { get; private set; }
        public int GoldPrice { get; private set; }
        public int GoldBalance { get; private set; }

        public static ClientCityUnlockResult WithGold(string cityId, int goldPrice, int goldBalance)
        {
            return new ClientCityUnlockResult(cityId, "", "", "", 0) { ByGold = true, GoldPrice = goldPrice, GoldBalance = goldBalance };
        }
    }

    /// <summary>
    /// Strict parsing for the city unlock callables (§6–§7). Unknown fields are tolerated; a value the client would
    /// have to guess (a missing list, bad money, a ring without its price or level, a repeated city, a headquarters
    /// that is not an open row) fails the read instead.
    /// </summary>
    public static class ClientCityParser
    {
        /// <summary>§7: <c>{hasCompany, economyReady:false}</c>, a company whose economy is not set up yet. Not a bad read.</summary>
        public static bool IsNotReady(object result)
        {
            return ClientValue.TryMap(result, out var map)
                && ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var ready)
                && !ready
                && ClientValue.Get(map, "cities") == null;
        }

        public static bool TryParseState(object result, out ClientCityState state)
        {
            state = null;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale)
                || !ClientMoney.TryValidate("0", currency, scale))
                return false;
            var hqRaw = ClientValue.Get(map, "headquartersCityId");
            var hq = "";
            if (hqRaw != null && (!ClientValue.TryString(hqRaw, out hq) || !IsCityId(hq)))
                return false;
            ClientValue.TryString(ClientValue.Get(map, "rulesVersion"), out var rules);
            if (!ClientValue.TryList(ClientValue.Get(map, "cities"), out var rows))
                return false;

            var cities = new ClientCityTerms[rows.Count];
            var seen = new HashSet<string>();
            for (var i = 0; i < rows.Count; i++)
            {
                if (!TryTerms(rows[i], currency, scale, out cities[i]) || !seen.Add(cities[i].CityId))
                    return false;
            }

            var plain = new ClientCityState(hq, rules, currency, scale, cities);
            if (plain.HasHeadquarters && !plain.IsOpen(hq))
                return false;
            // §7: headquartersOptions is read only while there is no headquarters; a list that breaks its rules fails
            // the read (it is never patched or guessed).
            Dictionary<string, string[]> options = null;
            var optionsRaw = ClientValue.Get(map, "headquartersOptions");
            if (!plain.HasHeadquarters && optionsRaw != null && !TryOptions(optionsRaw, plain, out options))
                return false;
            var parsed = options != null ? new ClientCityState(hq, rules, currency, scale, cities, options) : plain;
            // 25 Dec addition, optional (an older backend sends none): without it no Gold price is offered.
            if (ClientValue.TryInt(ClientValue.Get(map, "cityGoldPrice"), out var goldPrice) && goldPrice > 0)
                parsed.GoldPrice = goldPrice;
            state = parsed;
            return true;
        }

        /// <summary>
        /// §7 headquartersOptions: every city of the read exactly once, each with two different catalog ids that are
        /// neither a start city nor the row's own city.
        /// </summary>
        static bool TryOptions(object raw, ClientCityState cities, out Dictionary<string, string[]> options)
        {
            options = null;
            if (!ClientValue.TryList(raw, out var rows) || rows.Count != cities.Count)
                return false;
            var parsed = new Dictionary<string, string[]>(rows.Count);
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row))
                    return false;
                if (!ClientValue.TryString(ClientValue.Get(row, "cityId"), out var cityId) || !cities.TryGet(cityId, out _)
                    || parsed.ContainsKey(cityId))
                    return false;
                if (!TryIds(ClientValue.Get(row, "freeNeighbourCityIds"), out var ids) || ids.Length != 2 || ids[0] == ids[1])
                    return false;
                for (var j = 0; j < ids.Length; j++)
                {
                    if (ids[j] == cityId || !cities.TryGet(ids[j], out var neighbour) || neighbour.IsStartCity)
                        return false;
                }

                parsed[cityId] = ids;
            }

            options = parsed;
            return true;
        }

        static bool TryTerms(object raw, string currency, int scale, out ClientCityTerms terms)
        {
            terms = default;
            if (!ClientValue.TryMap(raw, out var row))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(row, "cityId"), out var cityId) || !IsCityId(cityId))
                return false;
            if (!ClientValue.TryBool(ClientValue.Get(row, "open"), out var open))
                return false;

            var ringRaw = ClientValue.Get(row, "ring");
            var priceRaw = ClientValue.Get(row, "price");
            var levelRaw = ClientValue.Get(row, "requiredLevel");
            var ring = 0;
            var price = "";
            var level = 0;
            if (ringRaw != null || priceRaw != null || levelRaw != null)
            {
                // A city with terms has all three; one without has none (§7).
                if (!ClientValue.TryInt(ringRaw, out ring) || ring < 1
                    || !ClientValue.TryString(priceRaw, out price) || !ClientMoney.TryValidate(price, currency, scale)
                    || !ClientValue.TryInt(levelRaw, out level) || level < 1)
                    return false;
            }

            var bonus = "";
            var bonusRaw = ClientValue.Get(row, "firstDeliveryBonus");
            if (bonusRaw != null && (!ClientValue.TryString(bonusRaw, out bonus) || !ClientMoney.TryValidate(bonus, currency, scale)))
                return false;
            ClientValue.TryBool(ClientValue.Get(row, "freeNeighbour"), out var free);
            // §7: firstDeliveryBonusPaid is null where the bonus is never paid (start cities, the headquarters), which
            // still carry the catalog's amount for display: no bonus for this player there.
            var paidRaw = ClientValue.Get(row, "firstDeliveryBonusPaid");
            var paid = false;
            if (paidRaw == null)
                bonus = "";
            else if (!ClientValue.TryBool(paidRaw, out paid))
                return false;
            ReadTypicalCargo(ClientValue.Get(row, "typicalCargoIds"), out var dry, out var cold);
            // Read leniently: without it the city has no ad price, never a failed read.
            if (!ClientValue.TryString(ClientValue.Get(row, "adPrice"), out var adPrice) || !ClientMoney.TryValidate(adPrice, currency, scale))
                adPrice = "";
            terms = new ClientCityTerms(cityId, open, ring, price, level, free, bonus, paid, dry, cold, adPrice);
            return true;
        }

        /// <summary>
        /// §7 typicalCargoIds, read leniently: exactly two different cargo ids, the dry one first. Anything else (an
        /// older backend without the field, another count) is no typical cargo for that city, never a failed read.
        /// </summary>
        static void ReadTypicalCargo(object raw, out string dry, out string cold)
        {
            dry = "";
            cold = "";
            if (!ClientValue.TryList(raw, out var ids) || ids.Count != 2
                || !ClientValue.TryString(ids[0], out var first) || string.IsNullOrEmpty(first)
                || !ClientValue.TryString(ids[1], out var second) || string.IsNullOrEmpty(second)
                || first == second)
                return;
            dry = first;
            cold = second;
        }

        public static bool TryParseHeadquarters(object result, out ClientHeadquartersResult parsed)
        {
            parsed = null;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "headquartersCityId"), out var hq) || !IsCityId(hq))
                return false;
            // §6a: the backend sends freeNeighbourCityIds (and openCityCount); openedCityIds is optional.
            if (!TryIds(ClientValue.Get(map, "freeNeighbourCityIds"), out var free))
                return false;
            var openedRaw = ClientValue.Get(map, "openedCityIds");
            var opened = new string[0];
            if (openedRaw != null && !TryIds(openedRaw, out opened))
                return false;
            parsed = new ClientHeadquartersResult(hq, opened, free);
            return true;
        }

        public static bool TryParseUnlock(object result, out ClientCityUnlockResult parsed)
        {
            parsed = null;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "cityId"), out var cityId) || !IsCityId(cityId))
                return false;
            // An unlock paid with Gold carries no LGC price or balance (§6).
            if (ClientValue.TryString(ClientValue.Get(map, "payWith"), out var payWith) && payWith == ClientCityRequests.PayWithGold)
            {
                if (!ClientValue.TryInt(ClientValue.Get(map, "goldPrice"), out var goldPrice) || goldPrice < 0
                    || !ClientValue.TryInt(ClientValue.Get(map, "goldBalance"), out var goldBalance) || goldBalance < 0)
                    return false;
                parsed = ClientCityUnlockResult.WithGold(cityId, goldPrice, goldBalance);
                return true;
            }

            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "price"), out var price) || !ClientMoney.TryValidate(price, currency, scale))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "balance"), out var balance) || !ClientMoney.TryValidate(balance, currency, scale))
                return false;
            parsed = new ClientCityUnlockResult(cityId, price, balance, currency, scale);
            return true;
        }

        static bool TryIds(object raw, out string[] ids)
        {
            ids = null;
            if (!ClientValue.TryList(raw, out var list))
                return false;
            ids = new string[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryString(list[i], out ids[i]) || !IsCityId(ids[i]))
                    return false;
            }

            return true;
        }

        /// <summary>A catalog city id's shape ("tr-06-ankara"): the safe id characters, nothing else.</summary>
        public static bool IsCityId(string value)
        {
            return ClientValue.IsSafeContractId(value);
        }
    }

    /// <summary>
    /// Request builders and allowlists for the city unlock callables. A command carries intent only: the city id, and for
    /// unlockCity with Gold which wallet pays. Never a price, a level, a balance, a ring, a company or a UID.
    /// </summary>
    public static class ClientCityRequests
    {
        public static Dictionary<string, object> ReadRequest()
        {
            return new Dictionary<string, object> { { "protocolVersion", ClientProtocol.Version } };
        }

        public const string PayWithGold = "gold";

        public static Dictionary<string, object> CityPayload(string cityId)
        {
            return new Dictionary<string, object> { { "cityId", cityId } };
        }

        /// <summary>unlockCity paid with Gold. LGC stays the payload without <c>payWith</c>.</summary>
        public static Dictionary<string, object> GoldPayload(string cityId)
        {
            return new Dictionary<string, object> { { "cityId", cityId }, { "payWith", PayWithGold } };
        }

        /// <summary>unlockCity at half the LGC price, with the number of a watched ad (AD_REWARD_CONTRACT §6).</summary>
        public static Dictionary<string, object> AdPayload(string cityId, string adRewardId)
        {
            return new Dictionary<string, object> { { "cityId", cityId }, { "adRewardId", adRewardId } };
        }

        /// <summary>A read request must be exactly <c>{protocolVersion:1}</c>.</summary>
        public static bool TryValidateReadRequest(IReadOnlyDictionary<string, object> request)
        {
            return request != null
                && request.Count == 1
                && request.TryGetValue("protocolVersion", out var versionRaw)
                && ClientValue.TryInt(versionRaw, out var version)
                && ClientProtocol.IsSupportedVersion(version);
        }

        /// <summary>
        /// A command request must be exactly <c>{protocolVersion, idempotencyKey, payload:{cityId}}</c>; only unlockCity may
        /// also say <c>payWith:"gold"</c> or carry <c>adRewardId</c>, never both.
        /// </summary>
        public static bool TryValidateCommandRequest(string callable, IReadOnlyDictionary<string, object> request)
        {
            if (!ClientCityCallables.IsCommand(callable))
                return false;
            if (request == null || request.Count != 3)
                return false;
            if (!request.TryGetValue("protocolVersion", out var versionRaw)
                || !ClientValue.TryInt(versionRaw, out var version)
                || !ClientProtocol.IsSupportedVersion(version))
                return false;
            if (!request.TryGetValue("idempotencyKey", out var keyRaw)
                || !ClientValue.TryString(keyRaw, out var key)
                || !ClientValue.IsSafeIdempotencyKey(key))
                return false;
            if (!request.TryGetValue("payload", out var payloadRaw) || !ClientValue.TryMap(payloadRaw, out IDictionary payload))
                return false;
            var byGold = callable == ClientCityCallables.UnlockCity
                && ClientValue.TryString(ClientValue.Get(payload, "payWith"), out var payWith) && payWith == PayWithGold;
            var byAd = callable == ClientCityCallables.UnlockCity && ClientAdRequests.IsAdRewardId(ClientValue.Get(payload, "adRewardId") as string);
            return payload.Count == (byGold || byAd ? 2 : 1)
                && ClientValue.TryString(ClientValue.Get(payload, "cityId"), out var cityId)
                && ClientCityParser.IsCityId(cityId);
        }
    }
}
