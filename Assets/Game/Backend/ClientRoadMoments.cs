using System;
using System.Collections;

namespace LogistiCore.Backend
{
    /// <summary>A small thing that happens to one truck on its way (ROAD_MOMENTS_CONTRACT §2).</summary>
    public enum ClientRoadMomentType
    {
        Unknown = 0,
        StrandedCar = 1,
        Convoy = 2,
        FlatTire = 3,
        ExtraParcel = 4,
        Shortcut = 5,
        RestStop = 6,
        LooseLoad = 7,
        CheapFuel = 8
    }

    /// <summary>One answer the player may give, with what the server says it does. Money is minor units, signed.</summary>
    public readonly struct ClientRoadMomentChoice
    {
        public ClientRoadMomentChoice(string choiceId, long extraMs, long rewardMinor, int rewardXp, int luckPct = 0, long otherwiseMs = 0, long otherwiseMinor = 0)
        {
            ChoiceId = choiceId ?? "";
            ExtraMs = extraMs;
            RewardMinor = rewardMinor;
            RewardXp = rewardXp;
            LuckPct = luckPct;
            OtherwiseMs = otherwiseMs;
            OtherwiseMinor = otherwiseMinor;
        }

        public string ChoiceId { get; }

        /// <summary>What the answer adds to the arrival, ms; negative when the truck gets there sooner.</summary>
        public long ExtraMs { get; }

        /// <summary>What it pays (or, negative, costs), minor units.</summary>
        public long RewardMinor { get; }
        public int RewardXp { get; }

        /// <summary>The chance that <see cref="ExtraMs"/> and <see cref="RewardMinor"/> come true, percent; 0 when they are certain.</summary>
        public int LuckPct { get; }

        /// <summary>The time instead of <see cref="ExtraMs"/> when luck is against the player.</summary>
        public long OtherwiseMs { get; }

        /// <summary>The money instead of <see cref="RewardMinor"/> when luck is against the player.</summary>
        public long OtherwiseMinor { get; }
        public bool HasLuck => LuckPct > 0;
    }

    /// <summary>
    /// How all drivers answered this kind of moment (ROAD_MOMENTS_CONTRACT §5a), as the server counted them: only in the
    /// reply to an answer and only once there are enough. Nothing is estimated here.
    /// </summary>
    public readonly struct ClientRoadMomentCrowd
    {
        public ClientRoadMomentCrowd(int samePct)
        {
            SamePct = samePct;
        }

        public bool Present => SamePct > 0;

        /// <summary>Drivers who chose as the player did, whole percent, 1–100.</summary>
        public int SamePct { get; }

        /// <summary>Drivers who chose the other answer.</summary>
        public int OtherPct => Present ? 100 - SamePct : 0;
    }

    /// <summary>What the player chose and what it did, as the server keeps it on the delivery.</summary>
    public readonly struct ClientRoadMomentAnswer
    {
        public ClientRoadMomentAnswer(string choiceId, long extraMs, long rewardMinor, int rewardXp, bool hasLuck = false, bool lucky = false,
            ClientRoadMomentCrowd crowd = default)
        {
            ChoiceId = choiceId ?? "";
            ExtraMs = extraMs;
            RewardMinor = rewardMinor;
            RewardXp = rewardXp;
            HasLuck = hasLuck;
            Lucky = lucky;
            Crowd = crowd;
        }

        public bool Present => !string.IsNullOrEmpty(ChoiceId);
        public string ChoiceId { get; }
        public long ExtraMs { get; }
        public long RewardMinor { get; }
        public int RewardXp { get; }

        /// <summary>The answer had a chance in it; <see cref="Lucky"/> says how it went.</summary>
        public bool HasLuck { get; }
        public bool Lucky { get; }

        /// <summary>What the other drivers chose; absent while there are few answers and on a delivery read again.</summary>
        public ClientRoadMomentCrowd Crowd { get; }
    }

    /// <summary>
    /// The optional <c>roadMoment</c> of a getMyDeliveries row (ROAD_MOMENTS_CONTRACT §4): still open (its answers and
    /// when it opens and closes) or answered. The row carries it before it opens, so nothing has to be read again.
    /// </summary>
    public sealed class ClientRoadMoment
    {
        public const int MaxChoices = 3;

        public ClientRoadMoment(ClientRoadMomentType type, DateTime opensAtUtc, DateTime closesAtUtc, string currency, int scale, string cityId,
            ClientRoadMomentChoice[] choices, ClientRoadMomentAnswer answer = default)
        {
            Type = type;
            OpensAtUtc = opensAtUtc;
            ClosesAtUtc = closesAtUtc;
            Currency = currency ?? "";
            Scale = scale;
            CityId = cityId ?? "";
            Choices = choices ?? new ClientRoadMomentChoice[0];
            Answer = answer;
        }

        public ClientRoadMomentType Type { get; }
        public DateTime OpensAtUtc { get; }
        public DateTime ClosesAtUtc { get; }
        public string Currency { get; }
        public int Scale { get; }

        /// <summary>The town an extra parcel goes to; empty for the other kinds.</summary>
        public string CityId { get; }
        public ClientRoadMomentChoice[] Choices { get; }
        public ClientRoadMomentAnswer Answer { get; }

        public bool IsOpen(DateTime utc) => !Answer.Present && Choices.Length > 0 && utc >= OpensAtUtc && utc < ClosesAtUtc;

        public bool TryChoice(string choiceId, out ClientRoadMomentChoice choice)
        {
            for (var i = 0; i < Choices.Length; i++)
            {
                if (Choices[i].ChoiceId == choiceId)
                {
                    choice = Choices[i];
                    return true;
                }
            }

            choice = default;
            return false;
        }
    }

    public static class ClientRoadMomentParser
    {
        /// <summary>The row's <c>roadMoment</c>; null when absent, malformed or of a kind this version does not know.</summary>
        public static ClientRoadMoment Parse(object value)
        {
            if (!ClientValue.TryMap(value, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "type"), out var name)
                || !ClientValue.TryString(ClientValue.Get(map, "opensAt"), out var opens) || !ClientIsoTime.TryParse(opens, out DateTime opensAt)
                || !ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale)
                || !ClientMoney.TryValidate("0", currency, scale))
                return null;
            var type = TypeOf(name);
            if (type == ClientRoadMomentType.Unknown)
                return null;
            var city = ClientValue.Get(map, "cityId") as string ?? "";
            if (ClientValue.TryMap(ClientValue.Get(map, "answer"), out var rawAnswer))
                return TryAnswer(rawAnswer, out var answer)
                    ? new ClientRoadMoment(type, opensAt, opensAt, currency, scale, city, null, answer)
                    : null;
            if (!ClientValue.TryString(ClientValue.Get(map, "closesAt"), out var closes) || !ClientIsoTime.TryParse(closes, out DateTime closesAt)
                || !ClientValue.TryList(ClientValue.Get(map, "choices"), out var rows) || rows.Count < 2 || rows.Count > ClientRoadMoment.MaxChoices)
                return null;
            var choices = new ClientRoadMomentChoice[rows.Count];
            for (var i = 0; i < choices.Length; i++)
            {
                if (!TryChoice(rows[i], out choices[i]))
                    return null;
            }

            return new ClientRoadMoment(type, opensAt, closesAt, currency, scale, city, choices);
        }

        static bool TryChoice(object raw, out ClientRoadMomentChoice choice)
        {
            choice = default;
            if (!ClientValue.TryMap(raw, out var map) || !TryEffect(map, out var id, out var extraMs, out var minor, out var xp))
                return false;
            var luck = ClientValue.Get(map, "luckPct");
            if (luck == null)
            {
                choice = new ClientRoadMomentChoice(id, extraMs, minor, xp);
                return true;
            }

            if (!ClientValue.TryInt(luck, out var percent) || percent < 1 || percent > 99 || !ClientValue.TryInt(ClientValue.Get(map, "otherwiseMs"), out var otherwise)
                || !TryMinor(ClientValue.Get(map, "otherwiseMinor") as string, out var otherwiseMinor))
                return false;
            choice = new ClientRoadMomentChoice(id, extraMs, minor, xp, percent, otherwise, otherwiseMinor);
            return true;
        }

        static bool TryAnswer(IDictionary map, out ClientRoadMomentAnswer answer)
        {
            answer = default;
            if (!TryEffect(map, out var id, out var extraMs, out var minor, out var xp))
                return false;
            var lucky = ClientValue.Get(map, "lucky");
            ClientValue.TryBool(lucky, out var went);
            answer = new ClientRoadMomentAnswer(id, extraMs, minor, xp, lucky != null, went, Crowd(ClientValue.Get(map, "crowd"), id));
            return true;
        }

        /// <summary>The shares of the two answers; absent when anything about them is not as the contract says.</summary>
        static ClientRoadMomentCrowd Crowd(object value, string choiceId)
        {
            if (!ClientValue.TryList(value, out var rows) || rows.Count != 2)
                return default;
            var same = 0;
            var sum = 0;
            var before = "";
            for (var i = 0; i < 2; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row) || !ClientValue.TryString(ClientValue.Get(row, "choiceId"), out var id) || !IsChoiceId(id) || id == before
                    || !ClientValue.TryInt(ClientValue.Get(row, "pct"), out var pct) || pct < 0 || pct > 100)
                    return default;
                before = id;
                sum += pct;
                if (id == choiceId)
                    same = pct;
            }

            return sum == 100 ? new ClientRoadMomentCrowd(same) : default;
        }

        static bool TryEffect(IDictionary map, out string choiceId, out long extraMs, out long minor, out int xp)
        {
            extraMs = 0;
            minor = 0;
            xp = 0;
            if (!ClientValue.TryString(ClientValue.Get(map, "choiceId"), out choiceId) || !IsChoiceId(choiceId)
                || !ClientValue.TryInt(ClientValue.Get(map, "extraMs"), out var ms)
                || !ClientValue.TryInt(ClientValue.Get(map, "rewardXp"), out xp) || xp < 0
                || !TryMinor(ClientValue.Get(map, "rewardMinor") as string, out minor))
                return false;
            extraMs = ms;
            return true;
        }

        /// <summary>Signed minor units as a decimal string: "124000", "-62000", "0".</summary>
        static bool TryMinor(string text, out long minor)
        {
            minor = 0;
            if (string.IsNullOrEmpty(text) || text.Length > 15)
                return false;
            var from = text[0] == '-' ? 1 : 0;
            if (from == text.Length)
                return false;
            for (var i = from; i < text.Length; i++)
            {
                if (text[i] < '0' || text[i] > '9')
                    return false;
                minor = minor * 10 + (text[i] - '0');
            }

            if (from == 1)
                minor = -minor;
            return true;
        }

        /// <summary><c>^[a-z]{2,16}$</c> (contract §5).</summary>
        public static bool IsChoiceId(string value)
        {
            if (value == null || value.Length < 2 || value.Length > 16)
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] < 'a' || value[i] > 'z')
                    return false;
            }

            return true;
        }

        public static ClientRoadMomentType TypeOf(string name)
        {
            switch (name)
            {
                case "stranded_car":
                    return ClientRoadMomentType.StrandedCar;
                case "convoy":
                    return ClientRoadMomentType.Convoy;
                case "flat_tire":
                    return ClientRoadMomentType.FlatTire;
                case "extra_parcel":
                    return ClientRoadMomentType.ExtraParcel;
                case "shortcut":
                    return ClientRoadMomentType.Shortcut;
                case "rest_stop":
                    return ClientRoadMomentType.RestStop;
                case "loose_load":
                    return ClientRoadMomentType.LooseLoad;
                case "cheap_fuel":
                    return ClientRoadMomentType.CheapFuel;
                default:
                    return ClientRoadMomentType.Unknown;
            }
        }

        /// <summary>A resolveRoadMoment receipt for <paramref name="deliveryId"/>: what the answer did.</summary>
        public static bool TryReceipt(object result, string deliveryId, out ClientRoadMomentAnswer answer)
        {
            answer = default;
            return ClientValue.TryMap(result, out var map)
                && ClientValue.TryString(ClientValue.Get(map, "deliveryId"), out var id) && id == deliveryId
                && TryAnswer(map, out answer);
        }
    }
}
