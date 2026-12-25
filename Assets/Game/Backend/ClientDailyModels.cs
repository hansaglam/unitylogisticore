using System.Collections;
using System.Collections.Generic;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The daily callables (DAILY_QUESTS_CONTRACT v1 §5–§6): one read and two commands. They have their own
    /// list, like the facility callables, so the shared catalog is not edited.
    /// </summary>
    public static class ClientDailyCallables
    {
        public const string GetMyDailyState = "getMyDailyState";
        public const string ClaimLoginReward = "claimLoginReward";
        public const string ClaimQuestReward = "claimQuestReward";

        public static bool IsRead(string name)
        {
            return name == GetMyDailyState;
        }

        public static bool IsCommand(string name)
        {
            return name == ClaimLoginReward || name == ClaimQuestReward;
        }
    }

    /// <summary>The quest slots, in the order getMyDailyState sends them (§4).</summary>
    public static class ClientDailySlots
    {
        public const string Easy = "easy";
        public const string Medium = "medium";
        public const string Hard = "hard";
        public const int Count = 3;

        public static string At(int index)
        {
            switch (index)
            {
                case 0:
                    return Easy;
                case 1:
                    return Medium;
                case 2:
                    return Hard;
                default:
                    return "";
            }
        }

        public static bool IsSlot(string slot)
        {
            return slot == Easy || slot == Medium || slot == Hard;
        }
    }

    /// <summary>
    /// The quest types of v1 (§1) and <c>road</c> and <c>facility</c> of <c>lc_dev_daily_quests_v3</c>. An unknown type
    /// is still shown, with a generic title.
    /// </summary>
    public static class ClientDailyQuestTypes
    {
        public const string Delivery = "delivery";
        public const string City = "city";
        public const string Build = "build";
        public const string Staff = "staff";
        public const string Fleet = "fleet";
        public const string Road = "road";
        public const string Facility = "facility";
    }

    /// <summary>What a <c>road</c> quest asks for (<c>params.kind</c>).</summary>
    public static class ClientDailyRoadKinds
    {
        public const string AvoidEvent = "avoid_event";
        public const string RerouteEvent = "reroute_event";
        public const string WinterPass = "winter_pass";
    }

    /// <summary>One of today's three quests (§5 <c>quests[]</c>). Money is minor units as a decimal string.</summary>
    public readonly struct ClientDailyQuest
    {
        public ClientDailyQuest(
            string slot,
            string questId,
            string type,
            string difficulty,
            int target,
            int progress,
            bool completed,
            bool claimable,
            bool claimed,
            string rewardMinor,
            int rewardXp,
            int minDistanceKm,
            string cityId,
            string kind = "")
        {
            Slot = slot ?? "";
            QuestId = questId ?? "";
            Type = type ?? "";
            Difficulty = difficulty ?? "";
            Target = target < 1 ? 1 : target;
            Progress = progress < 0 ? 0 : progress > Target ? Target : progress;
            Completed = completed;
            Claimable = claimable;
            Claimed = claimed;
            RewardMinor = rewardMinor ?? "";
            RewardXp = rewardXp < 0 ? 0 : rewardXp;
            MinDistanceKm = minDistanceKm < 0 ? 0 : minDistanceKm;
            CityId = cityId ?? "";
            Kind = kind ?? "";
        }

        public string Slot { get; }
        public string QuestId { get; }
        public string Type { get; }
        public string Difficulty { get; }
        public int Target { get; }
        public int Progress { get; }
        public bool Completed { get; }
        public bool Claimable { get; }
        public bool Claimed { get; }
        public string RewardMinor { get; }
        public int RewardXp { get; }

        /// <summary><c>params.minDistanceKm</c> of a delivery quest; 0 for any route.</summary>
        public int MinDistanceKm { get; }

        /// <summary><c>params.cityId</c> of a city quest; empty otherwise.</summary>
        public string CityId { get; }

        /// <summary><c>params.kind</c> of a road quest (<see cref="ClientDailyRoadKinds"/>); empty otherwise.</summary>
        public string Kind { get; }
    }

    /// <summary>One day of the 7-day login table (§5 <c>login.rewards[]</c>).</summary>
    public readonly struct ClientLoginReward
    {
        public ClientLoginReward(int day, string rewardMinor, int gold = 0)
        {
            Gold = gold < 0 ? 0 : gold;
            Day = day;
            RewardMinor = rewardMinor ?? "";
        }

        public int Day { get; }
        public string RewardMinor { get; }

        /// <summary>The day's <c>altin</c>; 0 on a day without Gold.</summary>
        public int Gold { get; }
    }

    /// <summary>
    /// The login streak (§5 <c>login</c>): the streak day reached, whether today's reward is claimed, which
    /// day today's reward is and the 7-day table. Display only; the backend decides the streak.
    /// </summary>
    public readonly struct ClientDailyLogin
    {
        public const int Days = 7;

        public ClientDailyLogin(
            int streakDay,
            bool claimedToday,
            bool claimableToday,
            int todayDay,
            string todayRewardMinor,
            ClientLoginReward[] rewards)
        {
            StreakDay = streakDay < 0 ? 0 : streakDay > Days ? Days : streakDay;
            ClaimedToday = claimedToday;
            ClaimableToday = claimableToday;
            TodayDay = todayDay < 1 ? 1 : todayDay > Days ? Days : todayDay;
            TodayRewardMinor = todayRewardMinor ?? "";
            Rewards = rewards ?? new ClientLoginReward[0];
        }

        public int StreakDay { get; }
        public bool ClaimedToday { get; }
        public bool ClaimableToday { get; }
        public int TodayDay { get; }
        public string TodayRewardMinor { get; }
        public ClientLoginReward[] Rewards { get; }

        /// <summary>The Gold today's reward brings, from the backend's own table.</summary>
        public int TodayGold => Rewards != null && TodayDay >= 1 && TodayDay <= Rewards.Length ? Rewards[TodayDay - 1].Gold : 0;

        /// <summary>
        /// True when the backend's state marks streak day <paramref name="day"/> (1..7) as collected in the
        /// current cycle: days before today's, and today's once it is claimed.
        /// </summary>
        public bool DayClaimed(int day)
        {
            return day >= 1 && (day < TodayDay || (day == TodayDay && ClaimedToday));
        }
    }

    /// <summary>getMyDailyState's result (§5). When <see cref="DailyReady"/> is false nothing else is set.</summary>
    public sealed class ClientDailyState
    {
        public ClientDailyState(bool hasCompany, bool economyReady)
        {
            HasCompany = hasCompany;
            EconomyReady = economyReady;
            Quests = new ClientDailyQuest[0];
            DayKey = "";
            DayStartsAt = "";
            NextResetAt = "";
            RulesVersion = "";
            Currency = "";
        }

        public ClientDailyState(
            string dayKey,
            string dayStartsAt,
            string nextResetAt,
            string rulesVersion,
            int level,
            ClientDailyQuest[] quests,
            ClientDailyLogin login,
            string currency,
            int scale)
        {
            HasCompany = true;
            EconomyReady = true;
            DailyReady = true;
            DayKey = dayKey ?? "";
            DayStartsAt = dayStartsAt ?? "";
            NextResetAt = nextResetAt ?? "";
            RulesVersion = rulesVersion ?? "";
            Level = level;
            Quests = quests ?? new ClientDailyQuest[0];
            Login = login;
            Currency = currency ?? "";
            Scale = scale;
        }

        public bool HasCompany { get; }
        public bool EconomyReady { get; }
        public bool DailyReady { get; }
        public string DayKey { get; }
        public string DayStartsAt { get; }
        public string NextResetAt { get; }
        public string RulesVersion { get; }
        public int Level { get; }
        public ClientDailyQuest[] Quests { get; }
        public ClientDailyLogin Login { get; }
        public string Currency { get; }
        public int Scale { get; }
    }

    /// <summary>
    /// Strict getMyDailyState parsing: three quests in slot order, exactly seven login days 1..7, money as
    /// minor-unit strings in the response's currency and scale. Unknown fields are tolerated; a value the
    /// client would have to guess fails the read instead.
    /// </summary>
    public static class ClientDailyParser
    {
        public static bool TryParseState(object result, out ClientDailyState state)
        {
            state = null;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            ClientValue.TryBool(ClientValue.Get(map, "hasCompany"), out var hasCompany);
            ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out var economyReady);
            if (!ClientValue.TryBool(ClientValue.Get(map, "dailyReady"), out var ready))
                return false;
            if (!ready)
            {
                state = new ClientDailyState(hasCompany, economyReady);
                return true;
            }

            if (!ClientValue.TryString(ClientValue.Get(map, "dayKey"), out var dayKey) || !IsDayKey(dayKey))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale))
                return false;
            ClientValue.TryString(ClientValue.Get(map, "dayStartsAt"), out var starts);
            ClientValue.TryString(ClientValue.Get(map, "nextResetAt"), out var reset);
            ClientValue.TryString(ClientValue.Get(map, "rulesVersion"), out var rules);
            ClientValue.TryInt(ClientValue.Get(map, "level"), out var level);

            if (!ClientValue.TryList(ClientValue.Get(map, "quests"), out var rows) || rows.Count != ClientDailySlots.Count)
                return false;
            var quests = new ClientDailyQuest[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                if (!TryQuest(rows[i], ClientDailySlots.At(i), currency, scale, out quests[i]))
                    return false;
            }

            if (!TryLogin(ClientValue.Get(map, "login"), currency, scale, out var login))
                return false;

            state = new ClientDailyState(dayKey, starts, reset, rules, level, quests, login, currency, scale);
            return true;
        }

        static bool TryQuest(object raw, string slot, string currency, int scale, out ClientDailyQuest quest)
        {
            quest = default;
            if (!ClientValue.TryMap(raw, out var row))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(row, "slot"), out var rowSlot) || rowSlot != slot)
                return false;
            if (!ClientValue.TryString(ClientValue.Get(row, "questId"), out var questId) || !ClientValue.IsSafeContractId(questId))
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(row, "target"), out var target) || target < 1)
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(row, "progress"), out var progress) || progress < 0 || progress > target)
                return false;
            var reward = ClientValue.Get(row, "rewardMinor") as string ?? "";
            if (!ClientMoney.TryValidate(reward, currency, scale))
                return false;
            ClientValue.TryString(ClientValue.Get(row, "type"), out var type);
            ClientValue.TryString(ClientValue.Get(row, "difficulty"), out var difficulty);
            ClientValue.TryBool(ClientValue.Get(row, "completed"), out var completed);
            ClientValue.TryBool(ClientValue.Get(row, "claimable"), out var claimable);
            ClientValue.TryBool(ClientValue.Get(row, "claimed"), out var claimed);
            ClientValue.TryInt(ClientValue.Get(row, "rewardXp"), out var xp);
            var distance = 0;
            var city = "";
            var kind = "";
            if (ClientValue.TryMap(ClientValue.Get(row, "params"), out var parameters))
            {
                ClientValue.TryInt(ClientValue.Get(parameters, "minDistanceKm"), out distance);
                ClientValue.TryString(ClientValue.Get(parameters, "cityId"), out city);
                ClientValue.TryString(ClientValue.Get(parameters, "kind"), out kind);
            }

            quest = new ClientDailyQuest(
                slot, questId, type, difficulty, target, progress, completed, claimable && !claimed, claimed,
                reward, xp, distance, city, kind);
            return true;
        }

        static bool TryLogin(object raw, string currency, int scale, out ClientDailyLogin login)
        {
            login = default;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(map, "todayDay"), out var today) || today < 1 || today > ClientDailyLogin.Days)
                return false;
            ClientValue.TryInt(ClientValue.Get(map, "streakDay"), out var streak);
            ClientValue.TryBool(ClientValue.Get(map, "claimedToday"), out var claimedToday);
            ClientValue.TryBool(ClientValue.Get(map, "claimableToday"), out var claimable);
            var todayReward = ClientValue.Get(map, "todayRewardMinor") as string ?? "";
            if (todayReward.Length > 0 && !ClientMoney.TryValidate(todayReward, currency, scale))
                return false;
            if (!ClientValue.TryList(ClientValue.Get(map, "rewards"), out var rows) || rows.Count != ClientDailyLogin.Days)
                return false;
            var rewards = new ClientLoginReward[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row))
                    return false;
                if (!ClientValue.TryInt(ClientValue.Get(row, "day"), out var day) || day != i + 1)
                    return false;
                var minor = ClientValue.Get(row, "rewardMinor") as string ?? "";
                if (!ClientMoney.TryValidate(minor, currency, scale))
                    return false;
                ClientValue.TryInt(ClientValue.Get(row, "altin"), out var gold);
                rewards[i] = new ClientLoginReward(day, minor, gold);
            }

            login = new ClientDailyLogin(streak, claimedToday, claimable && !claimedToday, today, todayReward, rewards);
            return true;
        }

        /// <summary>"YYYY-MM-DD": the only shape the commands may echo back.</summary>
        public static bool IsDayKey(string value)
        {
            if (value == null || value.Length != 10 || value[4] != '-' || value[7] != '-')
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                if (i == 4 || i == 7)
                    continue;
                if (value[i] < '0' || value[i] > '9')
                    return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Request builders and allowlists for the daily callables. Payloads carry intent only: today's dayKey
    /// as the server sent it (a staleness check) and, for a quest, its slot. Never an amount, a streak day,
    /// progress, a company or a UID; no adRewardId (ads are hidden in v2.0).
    /// </summary>
    public static class ClientDailyRequests
    {
        public static Dictionary<string, object> ReadRequest()
        {
            return new Dictionary<string, object> { { "protocolVersion", ClientProtocol.Version } };
        }

        public static Dictionary<string, object> LoginPayload(string dayKey)
        {
            return new Dictionary<string, object> { { "dayKey", dayKey } };
        }

        public static Dictionary<string, object> QuestPayload(string dayKey, string slot)
        {
            return new Dictionary<string, object> { { "dayKey", dayKey }, { "slot", slot } };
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

        public static bool TryValidateCommandRequest(string callable, IReadOnlyDictionary<string, object> request)
        {
            if (!ClientDailyCallables.IsCommand(callable))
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
            if (!request.TryGetValue("payload", out var payloadRaw) || !ClientValue.TryMap(payloadRaw, out var payload))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(payload, "dayKey"), out var dayKey) || !ClientDailyParser.IsDayKey(dayKey))
                return false;
            if (callable == ClientDailyCallables.ClaimLoginReward)
                return payload.Count == 1;
            return payload.Count == 2
                && ClientValue.TryString(ClientValue.Get(payload, "slot"), out var slot)
                && ClientDailySlots.IsSlot(slot);
        }
    }
}
