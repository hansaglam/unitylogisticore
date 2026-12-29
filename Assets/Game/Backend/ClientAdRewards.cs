using System;
using System.Collections.Generic;

namespace LogistiCore.Backend
{
    /// <summary>The rewarded ad callables (AD_REWARD_CONTRACT §3–§5). The half-price city itself is opened by unlockCity.</summary>
    public static class ClientAdCallables
    {
        public const string GetMyAdRewards = "getMyAdRewards";
        public const string BeginAdReward = "beginAdReward";
        public const string ClaimAdReward = "claimAdReward";

        public static bool IsRead(string name) => name == GetMyAdRewards;

        public static bool IsCommand(string name) => name == BeginAdReward || name == ClaimAdReward;
    }

    /// <summary>Where an ad can be watched (AD_REWARD_CONTRACT §1).</summary>
    public static class ClientAdPlacements
    {
        public const string CityHalfPrice = "city_half_price";
        public const string LoginDouble = "login_double";
        public const string OfflineDouble = "offline_double";

        public static bool IsKnown(string placement)
        {
            return placement == CityHalfPrice || placement == LoginDouble || placement == OfflineDouble;
        }
    }

    /// <summary>Payloads carry intent only: never an amount, a price or a word that the ad was watched.</summary>
    public static class ClientAdRequests
    {
        const int IdLength = 32;

        /// <summary>The one-time number of a watched ad: 32 lowercase hex digits, made by the server.</summary>
        public static bool IsAdRewardId(string value)
        {
            if (value == null || value.Length != IdLength)
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                if (!((value[i] >= '0' && value[i] <= '9') || (value[i] >= 'a' && value[i] <= 'f')))
                    return false;
            }

            return true;
        }

        public static Dictionary<string, object> BeginPayload(string placement, string cityId = "")
        {
            var payload = new Dictionary<string, object> { { "placement", placement } };
            if (placement == ClientAdPlacements.CityHalfPrice)
                payload.Add("cityId", cityId);
            return payload;
        }

        public static Dictionary<string, object> ClaimPayload(string adRewardId)
        {
            return new Dictionary<string, object> { { "adRewardId", adRewardId } };
        }

        /// <summary>The envelope and the callable's exact payload fields.</summary>
        public static bool TryValidateCommandRequest(string callable, IReadOnlyDictionary<string, object> request)
        {
            if (!ClientAdCallables.IsCommand(callable)
                || request == null
                || request.Count != 3
                || !request.TryGetValue("protocolVersion", out var versionRaw)
                || !ClientValue.TryInt(versionRaw, out var version)
                || !ClientProtocol.IsSupportedVersion(version)
                || !request.TryGetValue("idempotencyKey", out var keyRaw)
                || !ClientValue.TryString(keyRaw, out var key)
                || !ClientValue.IsSafeIdempotencyKey(key)
                || !request.TryGetValue("payload", out var payloadRaw)
                || !ClientValue.TryMap(payloadRaw, out var payload))
                return false;
            if (callable == ClientAdCallables.ClaimAdReward)
                return payload.Count == 1 && IsAdRewardId(ClientValue.Get(payload, "adRewardId") as string);
            if (!ClientValue.TryString(ClientValue.Get(payload, "placement"), out var placement) || !ClientAdPlacements.IsKnown(placement))
                return false;
            return placement == ClientAdPlacements.CityHalfPrice
                ? payload.Count == 2 && ClientCityParser.IsCityId(ClientValue.Get(payload, "cityId") as string)
                : payload.Count == 1;
        }
    }

    /// <summary>One place of getMyAdRewards, as the server sent it.</summary>
    public sealed class ClientAdPlace
    {
        public string Placement = "";
        public int RemainingToday;

        /// <summary>What a new ad would bring now, minor units; empty when there is nothing to double (always empty for the city).</summary>
        public string OfferMinor = "";

        /// <summary>The number that waits for its ad, for Google's word or for the player; empty when none does.</summary>
        public string AdRewardId = "";

        /// <summary>The server has Google's word that the ad was watched: the reward can be taken.</summary>
        public bool Watched;

        /// <summary>What the waiting number brings, minor units; empty for the city.</summary>
        public string WaitingMinor = "";
    }

    public sealed class ClientAdRewards
    {
        public bool Ready;
        public string Currency = "";
        public int Scale;
        public string NextResetAt = "";
        public ClientAdPlace[] Places = new ClientAdPlace[0];

        public ClientAdPlace Place(string placement)
        {
            for (var i = 0; i < Places.Length; i++)
            {
                if (Places[i].Placement == placement)
                    return Places[i];
            }

            return null;
        }
    }

    /// <summary>The server's word on a doubled reward.</summary>
    public readonly struct ClientAdReceipt
    {
        public ClientAdReceipt(string placement, string amountMinor, string currency, int scale)
        {
            Placement = placement ?? "";
            AmountMinor = amountMinor ?? "";
            Currency = currency ?? "";
            Scale = scale;
        }

        public string Placement { get; }
        public string AmountMinor { get; }
        public string Currency { get; }
        public int Scale { get; }
    }

    /// <summary>Strict on the fields the client uses, tolerant of unknown ones (an unknown place is left out); nothing is guessed.</summary>
    public static class ClientAdParser
    {
        const string StatusOpen = "open";
        const string StatusWatched = "watched";

        public static bool TryState(object result, out ClientAdRewards state)
        {
            state = null;
            if (!ClientValue.TryMap(result, out var map) || !ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var ready))
                return false;
            if (!ready)
            {
                state = new ClientAdRewards();
                return true;
            }

            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale)
                || !ClientValue.TryString(ClientValue.Get(map, "nextResetAt"), out var reset)
                || !ClientValue.TryList(ClientValue.Get(map, "places"), out var rows))
                return false;
            var places = new List<ClientAdPlace>(rows.Count);
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row) || !ClientValue.TryString(ClientValue.Get(row, "placement"), out var placement))
                    return false;
                if (!ClientAdPlacements.IsKnown(placement))
                    continue;
                if (!TryPlace(row, placement, currency, scale, out var place))
                    return false;
                places.Add(place);
            }

            state = new ClientAdRewards { Ready = true, Currency = currency, Scale = scale, NextResetAt = reset, Places = places.ToArray() };
            return true;
        }

        static bool TryPlace(System.Collections.IDictionary row, string placement, string currency, int scale, out ClientAdPlace place)
        {
            place = new ClientAdPlace { Placement = placement };
            if (!ClientValue.TryInt(ClientValue.Get(row, "remainingToday"), out place.RemainingToday) || place.RemainingToday < 0)
                return false;
            var offer = ClientValue.Get(row, "offer");
            if (offer != null && (!ClientValue.TryMap(offer, out var terms) || !Amount(terms, currency, scale, out place.OfferMinor)))
                return false;
            var session = ClientValue.Get(row, "session");
            if (session == null)
                return true;
            if (!ClientValue.TryMap(session, out var waiting) || !Number(waiting, out place.AdRewardId, out place.Watched))
                return false;
            return placement == ClientAdPlacements.CityHalfPrice || Amount(waiting, currency, scale, out place.WaitingMinor);
        }

        /// <summary>beginAdReward's answer: the number the ad carries, already watched when an earlier ad still waits.</summary>
        public static bool TryBegin(object result, string placement, out string adRewardId, out bool watched)
        {
            adRewardId = "";
            watched = false;
            return ClientValue.TryMap(result, out var map)
                && ClientValue.TryString(ClientValue.Get(map, "placement"), out var named) && named == placement
                && Number(map, out adRewardId, out watched);
        }

        public static bool TryReceipt(object result, string placement, out ClientAdReceipt receipt)
        {
            receipt = default;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "placement"), out var named) || named != placement
                || !ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale)
                || !Amount(map, currency, scale, out var amount))
                return false;
            receipt = new ClientAdReceipt(placement, amount, currency, scale);
            return true;
        }

        static bool Number(System.Collections.IDictionary map, out string adRewardId, out bool watched)
        {
            watched = false;
            if (!ClientValue.TryString(ClientValue.Get(map, "adRewardId"), out adRewardId) || !ClientAdRequests.IsAdRewardId(adRewardId)
                || !ClientValue.TryString(ClientValue.Get(map, "status"), out var status) || status != StatusOpen && status != StatusWatched)
                return false;
            watched = status == StatusWatched;
            return true;
        }

        static bool Amount(System.Collections.IDictionary map, string currency, int scale, out string minor)
        {
            return ClientValue.TryString(ClientValue.Get(map, "amount"), out minor) && ClientMoney.TryValidate(minor, currency, scale);
        }
    }

    /// <summary>
    /// Firebase Functions adapters for the ad callables. The read passes ClientReadAuthorization.AllowsLiveReads; the commands
    /// stay behind <see cref="ClientCommandAuthorization.AllowsDispatch(string, ClientEnvironmentSettings, ClientBackendStatus, bool)"/>.
    /// </summary>
    public static class ClientAdFunctionsInvoker
    {
        /// <summary>The game's session; a test gives its own invokers.</summary>
        public static ClientStaffSession Live()
        {
            var session = new ClientStaffSession(ClientAdRequests.TryValidateCommandRequest);
            session.SetInvokers(Read, Command);
            return session;
        }

        public static void Read(string callable, IReadOnlyDictionary<string, object> payload, Action<object> completed, Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientAdCallables.IsRead(callable) || !ClientFacilityRequests.TryValidateReadRequest(payload))
            {
                failed(new InvalidOperationException("command"));
                return;
            }

            if (!ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, FirebaseClient.Current) || !FirebaseClient.SdkAppReady)
            {
                failed(new InvalidOperationException("hold"));
                return;
            }

            ClientFacilityFunctionsInvoker.Call(callable, payload, completed, failed);
        }

        public static void Command(string callable, IReadOnlyDictionary<string, object> request, Action<object> completed, Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientAdRequests.TryValidateCommandRequest(callable, request))
            {
                failed(new ClientCommandException("INVALID_ARGUMENT"));
                return;
            }

            if (!ClientCommandAuthorization.AllowsDispatch(callable, ClientJobsRuntime.Settings, FirebaseClient.Current, FirebaseClient.SdkAppReady))
            {
                failed(new ClientCommandException("LIVE_HOLD"));
                return;
            }

            ClientFacilityFunctionsInvoker.Call(callable, request, completed, failed);
        }
    }
}
