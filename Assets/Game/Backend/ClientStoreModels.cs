using System;
using System.Collections;
using System.Collections.Generic;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The store callables (STORE_PURCHASE_CONTRACT §3–§4). They stay out of <see cref="ClientCallableCatalog"/>, as the
    /// city, facility and daily callables do: one read and one command with their own session and adapter.
    /// </summary>
    public static class ClientStoreCallables
    {
        public const string GetMyStore = "getMyStore";
        public const string ClaimStorePurchase = "claimStorePurchase";

        public static bool IsRead(string callable) => callable == GetMyStore;
        public static bool IsCommand(string callable) => callable == ClaimStorePurchase;
    }

    /// <summary>getMyStore <c>packs[].status</c>.</summary>
    public enum ClientStorePackStatus
    {
        Available = 0,
        Owned = 1,
        Refunded = 2
    }

    /// <summary>getMyStore <c>offer.cities[].outcome</c>.</summary>
    public enum ClientStoreCityOutcome
    {
        Open = 0,
        Credit = 1,
        GoldReturn = 2
    }

    /// <summary>getMyStore <c>goldProducts[].status</c>.</summary>
    public enum ClientGoldSaleStatus
    {
        Available = 0,
        NothingToOpen = 1,
        GoldCoversAll = 2
    }

    public readonly struct ClientStoreCity
    {
        public ClientStoreCity(string cityId, ClientStoreCityOutcome outcome, string creditMinor, int goldReturn)
        {
            CityId = cityId ?? "";
            Outcome = outcome;
            CreditMinor = creditMinor ?? "";
            GoldReturn = goldReturn;
        }

        public string CityId { get; }
        public ClientStoreCityOutcome Outcome { get; }

        /// <summary>Minor units; "" unless <see cref="Outcome"/> is Credit.</summary>
        public string CreditMinor { get; }
        public int GoldReturn { get; }
    }

    /// <summary>What a pack would bring this company now (<c>offer</c>). Every total is the backend's.</summary>
    public sealed class ClientStoreOffer
    {
        public ClientStoreCity[] Cities = new ClientStoreCity[0];
        public int OpenCityCount;
        public string BaseMinor = "0";
        public string CityCreditMinor = "0";
        public string DeductionMinor = "0";
        public string TotalMinor = "0";
        public int Gold;
        public int GoldReturn;
        public int DeductionGold;
        public int TotalGold;
    }

    /// <summary>What an owned pack brought (<c>owned</c>).</summary>
    public sealed class ClientStoreOwned
    {
        public string GrantedAt = "";
        public bool Restored;
        public string[] OpenedCityIds = new string[0];
        public string[] CreditedCityIds = new string[0];
        public string Minor = "0";
        public int Gold;
    }

    public sealed class ClientStorePack
    {
        public string PackId = "";
        public string ProductId = "";
        public bool Featured;
        public string BadgeId = "";
        public ClientStorePackStatus Status;
        public string[] CityIds = new string[0];

        /// <summary>Null for an owned pack, and for every pack while no headquarters is chosen.</summary>
        public ClientStoreOffer Offer;

        /// <summary>Null unless <see cref="Status"/> is Owned.</summary>
        public ClientStoreOwned Owned;
    }

    public sealed class ClientGoldProduct
    {
        public string ProductId = "";
        public int Gold;
        public int DeductionGold;
        public int TotalGold;
        public ClientGoldSaleStatus Status;
    }

    public sealed class ClientStoreRefund
    {
        public string ProductId = "";
        public bool Full;
        public string TakenMinor = "0";
        public string OwedMinor = "0";
        public int TakenGold;
        public int OwedGold;
        public string[] ClosedCityIds = new string[0];
    }

    /// <summary>getMyStore for a company whose economy is ready.</summary>
    public sealed class ClientStoreState
    {
        public string RulesVersion = "";

        /// <summary>The company's pseudonym for the store (Apple appAccountToken, Google obfuscatedAccountId). Never logged.</summary>
        public string AccountToken = "";
        public bool HeadquartersRequired;
        public string Currency = "";
        public int Scale;
        public int GoldBalance;
        public int CityGoldPrice;
        public int LockedCityCount;
        public ClientStorePack[] Packs = new ClientStorePack[0];
        public ClientGoldProduct[] GoldProducts = new ClientGoldProduct[0];

        /// <summary>Oldest first, at most five.</summary>
        public ClientStoreRefund[] Refunds = new ClientStoreRefund[0];
    }

    public enum ClientStoreOutcome
    {
        Granted = 0,
        Restored = 1,
        AlreadyApplied = 2
    }

    /// <summary>A successful claimStorePurchase (§4).</summary>
    public sealed class ClientStoreGrant
    {
        public ClientStoreOutcome Outcome;
        public string ProductId = "";

        /// <summary>"" for a Gold product.</summary>
        public string PackId = "";
        public string BadgeId = "";
        public string[] OpenedCityIds = new string[0];
        public string[] CreditedCityIds = new string[0];
        public string[] GoldReturnedCityIds = new string[0];
        public string Minor = "0";
        public string DeductionMinor = "0";
        public string BalanceMinor = "0";
        public string Currency = "";
        public int Scale;

        /// <summary>The purchase's own Gold after the deduction; <see cref="GoldReturn"/> comes on top of it, <see cref="TotalGold"/> is both.</summary>
        public int Gold;
        public int DeductionGold;
        public int GoldReturn;
        public int TotalGold;
        public int GoldBalance;
    }

    /// <summary>
    /// Strict parsing for the store callables. Unknown fields are tolerated; a value the client would have to guess (an
    /// unknown status, bad money, a negative amount, a pack without its cities, an owned pack without what it brought)
    /// fails the whole answer, and the Shop then shows no packs (§9).
    /// </summary>
    public static class ClientStoreParser
    {
        /// <summary><c>{hasCompany, economyReady:false}</c>: a company that is not set up yet. Not a bad read.</summary>
        public static bool IsNotReady(object result)
        {
            return ClientValue.TryMap(result, out var map)
                && ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var ready)
                && !ready
                && ClientValue.Get(map, "packs") == null;
        }

        public static bool TryParseState(object result, out ClientStoreState state)
        {
            state = null;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var ready) || !ready)
                return false;
            var parsed = new ClientStoreState();
            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out parsed.Currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out parsed.Scale)
                || !ClientMoney.TryValidate("0", parsed.Currency, parsed.Scale))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "accountToken"), out parsed.AccountToken) || !ClientValue.IsSafeContractId(parsed.AccountToken))
                return false;
            if (!ClientValue.TryBool(ClientValue.Get(map, "headquartersRequired"), out parsed.HeadquartersRequired))
                return false;
            if (!TryCount(map, "goldBalance", out parsed.GoldBalance)
                || !TryCount(map, "cityGoldPrice", out parsed.CityGoldPrice) || parsed.CityGoldPrice == 0
                || !TryCount(map, "lockedCityCount", out parsed.LockedCityCount))
                return false;
            ClientValue.TryString(ClientValue.Get(map, "rulesVersion"), out var rules);
            parsed.RulesVersion = rules ?? "";

            if (!ClientValue.TryList(ClientValue.Get(map, "packs"), out var packs)
                || !ClientValue.TryList(ClientValue.Get(map, "goldProducts"), out var products)
                || !ClientValue.TryList(ClientValue.Get(map, "refunds"), out var refunds))
                return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            parsed.Packs = new ClientStorePack[packs.Count];
            for (var i = 0; i < packs.Count; i++)
            {
                if (!TryPack(packs[i], parsed, out parsed.Packs[i]) || !seen.Add(parsed.Packs[i].PackId) || !seen.Add(parsed.Packs[i].ProductId))
                    return false;
            }

            parsed.GoldProducts = new ClientGoldProduct[products.Count];
            for (var i = 0; i < products.Count; i++)
            {
                if (!TryProduct(products[i], out parsed.GoldProducts[i]) || !seen.Add(parsed.GoldProducts[i].ProductId))
                    return false;
            }

            parsed.Refunds = new ClientStoreRefund[refunds.Count];
            for (var i = 0; i < refunds.Count; i++)
            {
                if (!TryRefund(refunds[i], parsed, out parsed.Refunds[i]))
                    return false;
            }

            state = parsed;
            return true;
        }

        static bool TryPack(object raw, ClientStoreState store, out ClientStorePack pack)
        {
            pack = null;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            var parsed = new ClientStorePack();
            if (!TryId(map, "packId", out parsed.PackId) || !TryId(map, "productId", out parsed.ProductId)
                || !ClientValue.TryBool(ClientValue.Get(map, "featured"), out parsed.Featured)
                || !TryOptionalId(map, "badgeId", out parsed.BadgeId)
                || !TryCities(map, "cityIds", out parsed.CityIds) || parsed.CityIds.Length == 0)
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "status"), out var status))
                return false;
            switch (status)
            {
                case "available": parsed.Status = ClientStorePackStatus.Available; break;
                case "owned": parsed.Status = ClientStorePackStatus.Owned; break;
                case "refunded": parsed.Status = ClientStorePackStatus.Refunded; break;
                default: return false;
            }

            if (parsed.Status == ClientStorePackStatus.Owned)
            {
                if (!TryOwned(ClientValue.Get(map, "owned"), store, out parsed.Owned))
                    return false;
            }
            else if (!store.HeadquartersRequired && !TryOffer(ClientValue.Get(map, "offer"), store, parsed.CityIds, out parsed.Offer))
            {
                return false;
            }

            pack = parsed;
            return true;
        }

        static bool TryOffer(object raw, ClientStoreState store, string[] cityIds, out ClientStoreOffer offer)
        {
            offer = null;
            if (!ClientValue.TryMap(raw, out var map) || !ClientValue.TryList(ClientValue.Get(map, "cities"), out var cities) || cities.Count != cityIds.Length)
                return false;
            var parsed = new ClientStoreOffer { Cities = new ClientStoreCity[cities.Count] };
            for (var i = 0; i < cities.Count; i++)
            {
                if (!TryCity(cities[i], store, out parsed.Cities[i]) || Array.IndexOf(cityIds, parsed.Cities[i].CityId) < 0)
                    return false;
                for (var j = 0; j < i; j++)
                {
                    if (parsed.Cities[j].CityId == parsed.Cities[i].CityId)
                        return false;
                }
            }

            if (!TryCount(map, "openCityCount", out parsed.OpenCityCount)
                || !TryMoney(map, "baseLgc", store, out parsed.BaseMinor)
                || !TryMoney(map, "cityCreditLgc", store, out parsed.CityCreditMinor)
                || !TryMoney(map, "deductionLgc", store, out parsed.DeductionMinor)
                || !TryMoney(map, "totalLgc", store, out parsed.TotalMinor)
                || !TryCount(map, "gold", out parsed.Gold)
                || !TryCount(map, "goldReturn", out parsed.GoldReturn)
                || !TryCount(map, "deductionGold", out parsed.DeductionGold)
                || !TryCount(map, "totalGold", out parsed.TotalGold))
                return false;
            offer = parsed;
            return true;
        }

        static bool TryCity(object raw, ClientStoreState store, out ClientStoreCity city)
        {
            city = default;
            if (!ClientValue.TryMap(raw, out var map) || !TryId(map, "cityId", out var cityId)
                || !ClientValue.TryString(ClientValue.Get(map, "outcome"), out var outcome))
                return false;
            switch (outcome)
            {
                case "open":
                    city = new ClientStoreCity(cityId, ClientStoreCityOutcome.Open, "", 0);
                    return true;
                case "credit":
                    if (!TryMoney(map, "credit", store, out var credit))
                        return false;
                    city = new ClientStoreCity(cityId, ClientStoreCityOutcome.Credit, credit, 0);
                    return true;
                case "gold_return":
                    if (!TryCount(map, "goldReturn", out var gold) || gold == 0)
                        return false;
                    city = new ClientStoreCity(cityId, ClientStoreCityOutcome.GoldReturn, "", gold);
                    return true;
                default:
                    return false;
            }
        }

        static bool TryOwned(object raw, ClientStoreState store, out ClientStoreOwned owned)
        {
            owned = null;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            var parsed = new ClientStoreOwned();
            if (!ClientValue.TryString(ClientValue.Get(map, "grantedAt"), out parsed.GrantedAt)
                || !ClientValue.TryBool(ClientValue.Get(map, "restored"), out parsed.Restored)
                || !TryCities(map, "openedCityIds", out parsed.OpenedCityIds)
                || !TryCities(map, "creditedCityIds", out parsed.CreditedCityIds)
                || !TryMoney(map, "lgc", store, out parsed.Minor)
                || !TryCount(map, "gold", out parsed.Gold))
                return false;
            owned = parsed;
            return true;
        }

        static bool TryProduct(object raw, out ClientGoldProduct product)
        {
            product = null;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            var parsed = new ClientGoldProduct();
            if (!TryId(map, "productId", out parsed.ProductId)
                || !TryCount(map, "gold", out parsed.Gold) || parsed.Gold == 0
                || !TryCount(map, "deductionGold", out parsed.DeductionGold)
                || !TryCount(map, "totalGold", out parsed.TotalGold)
                || !ClientValue.TryString(ClientValue.Get(map, "status"), out var status))
                return false;
            switch (status)
            {
                case "available": parsed.Status = ClientGoldSaleStatus.Available; break;
                case "nothing_to_open": parsed.Status = ClientGoldSaleStatus.NothingToOpen; break;
                case "gold_covers_all": parsed.Status = ClientGoldSaleStatus.GoldCoversAll; break;
                default: return false;
            }

            product = parsed;
            return true;
        }

        static bool TryRefund(object raw, ClientStoreState store, out ClientStoreRefund refund)
        {
            refund = null;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            var parsed = new ClientStoreRefund();
            if (!TryId(map, "productId", out parsed.ProductId)
                || !ClientValue.TryBool(ClientValue.Get(map, "full"), out parsed.Full)
                || !TryMoney(map, "takenLgc", store, out parsed.TakenMinor)
                || !TryMoney(map, "owedLgc", store, out parsed.OwedMinor)
                || !TryCount(map, "takenGold", out parsed.TakenGold)
                || !TryCount(map, "owedGold", out parsed.OwedGold)
                || !TryCities(map, "closedCityIds", out parsed.ClosedCityIds))
                return false;
            refund = parsed;
            return true;
        }

        public static bool TryParseGrant(object result, out ClientStoreGrant grant)
        {
            grant = null;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            var parsed = new ClientStoreGrant();
            if (!ClientValue.TryString(ClientValue.Get(map, "outcome"), out var outcome))
                return false;
            switch (outcome)
            {
                case "granted": parsed.Outcome = ClientStoreOutcome.Granted; break;
                case "restored": parsed.Outcome = ClientStoreOutcome.Restored; break;
                case "already_applied": parsed.Outcome = ClientStoreOutcome.AlreadyApplied; break;
                default: return false;
            }

            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out parsed.Currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out parsed.Scale))
                return false;
            var money = new ClientStoreState { Currency = parsed.Currency, Scale = parsed.Scale };
            if (!TryId(map, "productId", out parsed.ProductId)
                || !TryOptionalId(map, "packId", out parsed.PackId)
                || !TryOptionalId(map, "badgeId", out parsed.BadgeId)
                || !TryCities(map, "openedCityIds", out parsed.OpenedCityIds)
                || !TryCities(map, "creditedCityIds", out parsed.CreditedCityIds)
                || !TryCities(map, "goldReturnedCityIds", out parsed.GoldReturnedCityIds)
                || !TryMoney(map, "lgc", money, out parsed.Minor)
                || !TryMoney(map, "deductionLgc", money, out parsed.DeductionMinor)
                || !TryMoney(map, "balance", money, out parsed.BalanceMinor)
                || !TryCount(map, "gold", out parsed.Gold)
                || !TryCount(map, "deductionGold", out parsed.DeductionGold)
                || !TryCount(map, "goldReturn", out parsed.GoldReturn)
                || !TryCount(map, "totalGold", out parsed.TotalGold)
                || !TryCount(map, "goldBalance", out parsed.GoldBalance))
                return false;
            grant = parsed;
            return true;
        }

        static bool TryId(IDictionary map, string key, out string id)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out id) && ClientValue.IsSafeContractId(id);
        }

        /// <summary>Null (or left out) is "none"; anything else must be an id.</summary>
        static bool TryOptionalId(IDictionary map, string key, out string id)
        {
            id = "";
            return ClientValue.Get(map, key) == null || TryId(map, key, out id);
        }

        static bool TryMoney(IDictionary map, string key, ClientStoreState store, out string minor)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out minor) && ClientMoney.TryValidate(minor, store.Currency, store.Scale);
        }

        static bool TryCount(IDictionary map, string key, out int count)
        {
            return ClientValue.TryInt(ClientValue.Get(map, key), out count) && count >= 0;
        }

        static bool TryCities(IDictionary map, string key, out string[] ids)
        {
            ids = null;
            if (!ClientValue.TryList(ClientValue.Get(map, key), out var list))
                return false;
            ids = new string[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryString(list[i], out ids[i]) || !ClientCityParser.IsCityId(ids[i]))
                    return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Request builders and allowlists. A claim carries the store's name and the store's own evidence, nothing else: never a
    /// product, a price, an amount, a city or a company.
    /// </summary>
    public static class ClientStoreRequests
    {
        public const string Apple = "apple";
        public const string Google = "google";
        public const int MaxEvidence = 7000;

        public static bool IsStore(string store) => store == Apple || store == Google;

        public static Dictionary<string, object> ReadRequest()
        {
            return new Dictionary<string, object> { { "protocolVersion", ClientProtocol.Version } };
        }

        public static Dictionary<string, object> ClaimPayload(string store, string evidence)
        {
            return new Dictionary<string, object> { { "store", store }, { "evidence", evidence } };
        }

        /// <summary>A read request must be exactly <c>{protocolVersion:1}</c>.</summary>
        public static bool TryValidateReadRequest(IReadOnlyDictionary<string, object> request)
        {
            return ClientCityRequests.TryValidateReadRequest(request);
        }

        /// <summary>A claim must be exactly <c>{protocolVersion, idempotencyKey, payload:{store, evidence}}</c>.</summary>
        public static bool TryValidateCommandRequest(string callable, IReadOnlyDictionary<string, object> request)
        {
            if (!ClientStoreCallables.IsCommand(callable) || request == null || request.Count != 3)
                return false;
            if (!request.TryGetValue("protocolVersion", out var versionRaw)
                || !ClientValue.TryInt(versionRaw, out var version)
                || !ClientProtocol.IsSupportedVersion(version))
                return false;
            if (!request.TryGetValue("idempotencyKey", out var keyRaw)
                || !ClientValue.TryString(keyRaw, out var key)
                || !ClientValue.IsSafeIdempotencyKey(key))
                return false;
            if (!request.TryGetValue("payload", out var payloadRaw) || !ClientValue.TryMap(payloadRaw, out var payload))
                return false;
            return payload.Count == 2
                && ClientValue.TryString(ClientValue.Get(payload, "store"), out var store) && IsStore(store)
                && ClientValue.TryString(ClientValue.Get(payload, "evidence"), out var evidence)
                && IsEvidence(evidence);
        }

        /// <summary>1 to <see cref="MaxEvidence"/> printable ASCII characters without spaces, as the backend accepts it.</summary>
        public static bool IsEvidence(string evidence)
        {
            if (string.IsNullOrEmpty(evidence) || evidence.Length > MaxEvidence)
                return false;
            for (var i = 0; i < evidence.Length; i++)
            {
                if (evidence[i] < '!' || evidence[i] > '~')
                    return false;
            }

            return true;
        }
    }
}
