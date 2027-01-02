using System;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>The outcome of one daily claim, as the Daily screen shows it.</summary>
    public readonly struct DailyClaimResult
    {
        public readonly bool Ok;
        public readonly string ErrorCode;
        public readonly string MessageKey;

        /// <summary>What the claim result says was credited, for the reward popup; see <see cref="HasReward"/>.</summary>
        public readonly ClientClaimReward Reward;
        public readonly bool HasReward;

        DailyClaimResult(bool ok, string errorCode, string messageKey, ClientClaimReward reward = default, bool hasReward = false)
        {
            Ok = ok;
            ErrorCode = errorCode ?? string.Empty;
            MessageKey = messageKey ?? string.Empty;
            Reward = reward;
            HasReward = hasReward;
        }

        public static DailyClaimResult Success()
        {
            return new DailyClaimResult(true, string.Empty, OpsContent.DailyDone);
        }

        /// <summary>A confirmed claim with the reward fields its result carried.</summary>
        public static DailyClaimResult Success(ClientClaimReward reward)
        {
            return new DailyClaimResult(true, string.Empty, OpsContent.DailyDone, reward, true);
        }

        /// <summary>A refused claim; the message is the backend code's errors.* key ("LIVE_HOLD" → the hold copy).</summary>
        public static DailyClaimResult Failure(string errorCode)
        {
            var code = string.IsNullOrEmpty(errorCode) ? "UNAVAILABLE" : errorCode;
            var key = code == "LIVE_HOLD"
                ? OpsContent.ErrorLiveHold
                : code == "UNCERTAIN"
                    ? OpsContent.DailyUncertain
                    : ClientCallableErrors.MessageKey(code);
            return new DailyClaimResult(false, code, key);
        }

        /// <summary>
        /// A claim outcome in the screen's terms. A refused session gate or LIVE_HOLD is the hold copy; a lost
        /// response is "not confirmed" (the player reads again, nothing is re-sent on its own).
        /// </summary>
        public static DailyClaimResult From(ClientCommandOutcome outcome)
        {
            if (outcome.Ok)
                return ClientRewardParser.TryDailyClaim(outcome.Envelope.Result, out var reward) ? Success(reward) : Success();
            if (outcome.DetailsCode == "LIVE_HOLD" || outcome.Fault == ClientCallableFault.ConnectionHold)
                return Failure("LIVE_HOLD");
            if (outcome.Fault == ClientCallableFault.Timeout
                || outcome.Fault == ClientCallableFault.NetworkUnavailable
                || outcome.Fault == ClientCallableFault.ServerUnavailable
                || outcome.Fault == ClientCallableFault.MalformedResponse)
                return Failure("UNCERTAIN");
            return Failure(outcome.DetailsCode);
        }
    }

    /// <summary>
    /// What the Daily screen reads: getMyDailyState (or the demo's copy of it) and the two claim intents.
    /// Every number is the source's; the screen never decides a streak, progress or reward.
    /// </summary>
    public interface IDailySource
    {
        bool IsDemo { get; }
        bool Loading { get; }
        bool Failed { get; }

        /// <summary>The last state read; false before the first read finished.</summary>
        bool TryGetState(out ClientDailyState state);

        /// <summary>Seconds until the next UTC+3 day, from the server's times; negative when unknown.</summary>
        double ResetSeconds(float realtime);

        /// <summary>Reads the state again (one read in flight at most).</summary>
        void Refresh();

        void ClaimLogin(Action<DailyClaimResult> done);
        void ClaimQuest(string slot, Action<DailyClaimResult> done);
    }

    /// <summary>
    /// The Daily screen without a session: a fixed state in the shape of getMyDailyState (day 4 of the
    /// streak claimable, one quest done and claimable). Claims answer LIVE_HOLD, as live commands are off.
    /// </summary>
    public sealed class DailyDemoSource : IDailySource
    {
        /// <summary>The demo's time to the next day at open.</summary>
        public const double DemoResetSeconds = 5d * 3600d + 24d * 60d;

        static readonly string[] Rewards = { "100000", "150000", "200000", "250000", "300000", "400000", "1000000" };

        readonly ClientDailyState _state;
        readonly float _opened;
        int _claims;

        public DailyDemoSource(float realtime = 0f)
        {
            _opened = realtime;
            _state = BuildState();
        }

        public bool IsDemo => true;
        public bool Loading => false;
        public bool Failed => false;

        /// <summary>Claims the demo was asked for (each answered LIVE_HOLD).</summary>
        public int Claims => _claims;

        public bool TryGetState(out ClientDailyState state)
        {
            state = _state;
            return true;
        }

        public double ResetSeconds(float realtime)
        {
            return Math.Max(0d, DemoResetSeconds - Math.Max(0f, realtime - _opened));
        }

        public void Refresh()
        {
        }

        public void ClaimLogin(Action<DailyClaimResult> done)
        {
            _claims++;
            done?.Invoke(DailyClaimResult.Failure("LIVE_HOLD"));
        }

        public void ClaimQuest(string slot, Action<DailyClaimResult> done)
        {
            _claims++;
            done?.Invoke(DailyClaimResult.Failure("LIVE_HOLD"));
        }

        internal static ClientDailyState BuildState()
        {
            var rewards = new ClientLoginReward[ClientDailyLogin.Days];
            for (var i = 0; i < rewards.Length; i++)
                rewards[i] = new ClientLoginReward(i + 1, Rewards[i], i == rewards.Length - 1 ? 5 : 0);
            var login = new ClientDailyLogin(3, false, true, 4, Rewards[3], rewards);
            var quests = new[]
            {
                new ClientDailyQuest(ClientDailySlots.Easy, "dq_easy_deliver_2", ClientDailyQuestTypes.Delivery, "easy", 2, 1, false, false, false, "50000", 20, 0, ""),
                new ClientDailyQuest(ClientDailySlots.Medium, "dq_medium_city_istanbul", ClientDailyQuestTypes.City, "medium", 1, 1, true, true, false, "150000", 40, 0, "istanbul"),
                new ClientDailyQuest(ClientDailySlots.Hard, "dq_hard_long_2", ClientDailyQuestTypes.Delivery, "hard", 2, 0, false, false, false, "300000", 80, 450, "")
            };
            return new ClientDailyState(
                "2026-12-11",
                "2026-12-10T21:00:00.000Z",
                "2026-12-11T21:00:00.000Z",
                "lc_dev_daily_quests_v1",
                3,
                quests,
                login,
                "LGC",
                2);
        }
    }

    /// <summary>
    /// The signed-in session's daily state: getMyDailyState through <see cref="ClientDailySession"/> on the
    /// approved local emulator, read when the screen opens and after a claim. Claims are single intents with a
    /// fresh idempotency key, never retried; while live commands are off they answer LIVE_HOLD.
    /// </summary>
    public sealed class DailyLiveSource : IDailySource
    {
        readonly ClientDailySession _session;
        ClientDailyState _state;
        bool _loading;
        bool _failed;
        bool _rateLimited;
        double _resetAtRead = -1d;
        float _readAt;

        public DailyLiveSource(ClientDailySession session = null)
        {
            _session = session ?? new ClientDailySession();
            if (session == null)
                _session.SetInvokers(ClientDailyFunctionsInvoker.Read, ClientDailyFunctionsInvoker.Command);
        }

        public bool IsDemo => false;
        public bool Loading => _loading;
        public bool Failed => _failed;

        /// <summary>True while the last read failed on the backend's read rate limit (READ_RATE_LIMITED).</summary>
        public bool RateLimited => _rateLimited;
        internal ClientDailySession Session => _session;

        public bool TryGetState(out ClientDailyState state)
        {
            state = _state;
            return state != null;
        }

        public double ResetSeconds(float realtime)
        {
            if (_resetAtRead < 0d)
                return -1d;
            return Math.Max(0d, _resetAtRead - Math.Max(0f, realtime - _readAt));
        }

        public void Refresh()
        {
            if (_loading)
                return;
            _loading = true;
            _session.ReadAsync(FirebaseClient.Current, ClientFacilityFunctionsInvoker.HasSignedInUser(), OnRead);
        }

        void OnRead(ClientDailyReadOutcome outcome)
        {
            _loading = false;
            // Read once per Refresh (screen open, after a claim); a failure is never retried here.
            _rateLimited = !outcome.Ok && outcome.Fault == ClientCallableFault.RateLimited;
            if (!outcome.Ok)
            {
                _failed = _state == null;
                return;
            }

            _failed = false;
            _state = outcome.State;
            _readAt = Time.realtimeSinceStartup;
            _resetAtRead = SecondsBetween(outcome.ServerTime, _state.NextResetAt);
            DailyWaiting.Take(_state, _resetAtRead);
        }

        public void ClaimLogin(Action<DailyClaimResult> done)
        {
            Claim(ClientDailyCallables.ClaimLoginReward, string.Empty, done);
        }

        public void ClaimQuest(string slot, Action<DailyClaimResult> done)
        {
            Claim(ClientDailyCallables.ClaimQuestReward, slot, done);
        }

        void Claim(string callable, string slot, Action<DailyClaimResult> done)
        {
            var dayKey = _state != null ? _state.DayKey : string.Empty;
            _session.ClaimAsync(
                callable,
                dayKey,
                slot,
                FirebaseClient.Current,
                ClientFacilityFunctionsInvoker.HasSignedInUser(),
                outcome =>
                {
                    var result = DailyClaimResult.From(outcome);
                    if (result.Ok || result.ErrorCode == "QUEST_EXPIRED")
                        Refresh();
                    // The reward is in the account: the balance and the level on every screen, and the Gold of the seventh day.
                    if (result.Ok)
                    {
                        MapCompanyEconomyRead.RequestTrustedRefresh();
                        MapPackShopRead.RequestTrustedRefresh();
                        AdRewards.Refresh();
                    }

                    done?.Invoke(result);
                });
        }

        /// <summary>Seconds from the server's time to the next reset; -1 when either time is missing.</summary>
        internal static double SecondsBetween(string serverTime, string nextResetAt)
        {
            if (!MapDeliveryResult.TryTime(serverTime, out var now) || !MapDeliveryResult.TryTime(nextResetAt, out var reset))
                return -1d;
            return Math.Max(0d, (reset - now).TotalSeconds);
        }
    }

    /// <summary>The Daily screen's words for the backend's quest and login values. Pure; tested without a scene.</summary>
    public static class DailyCopy
    {
        /// <summary>The Ops key of a quest's title; city and long-route deliveries take an argument.</summary>
        public static string QuestTitleKey(ClientDailyQuest quest)
        {
            switch (quest.Type)
            {
                case ClientDailyQuestTypes.Delivery:
                    return quest.MinDistanceKm > 0 ? OpsContent.DailyQuestDeliveryLong : OpsContent.DailyQuestDelivery;
                case ClientDailyQuestTypes.City:
                    return quest.CityId.Length > 0 ? OpsContent.DailyQuestCity : OpsContent.DailyQuestDelivery;
                case ClientDailyQuestTypes.Build:
                    return OpsContent.DailyQuestBuild;
                case ClientDailyQuestTypes.Staff:
                    return OpsContent.DailyQuestStaff;
                case ClientDailyQuestTypes.Fleet:
                    return OpsContent.DailyQuestFleet;
                case ClientDailyQuestTypes.Road:
                    return RoadTitleKey(quest.Kind);
                case ClientDailyQuestTypes.Facility:
                    return OpsContent.DailyQuestFacility;
                default:
                    return OpsContent.DailyQuestOther;
            }
        }

        /// <summary>A road quest of a kind this client does not know keeps the generic title.</summary>
        static string RoadTitleKey(string kind)
        {
            switch (kind)
            {
                case ClientDailyRoadKinds.AvoidEvent:
                    return OpsContent.DailyQuestRoadAvoid;
                case ClientDailyRoadKinds.RerouteEvent:
                    return OpsContent.DailyQuestRoadReroute;
                case ClientDailyRoadKinds.WinterPass:
                    return OpsContent.DailyQuestRoadWinter;
                default:
                    return OpsContent.DailyQuestOther;
            }
        }

        /// <summary>
        /// Where a tap on the quest leads: a road quest to the world map, a facility quest to the Facility; None for the
        /// others and for a quest this client does not know.
        /// </summary>
        public static AppTab QuestTab(ClientDailyQuest quest)
        {
            if (quest.Type == ClientDailyQuestTypes.Facility)
                return AppTab.Facility;
            return quest.Type == ClientDailyQuestTypes.Road && RoadTitleKey(quest.Kind) != OpsContent.DailyQuestOther
                ? AppTab.WorldMap
                : AppTab.None;
        }

        public static string DifficultyKey(string slotOrDifficulty)
        {
            switch (slotOrDifficulty)
            {
                case ClientDailySlots.Easy:
                    return OpsContent.DailyEasy;
                case ClientDailySlots.Medium:
                    return OpsContent.DailyMedium;
                case ClientDailySlots.Hard:
                    return OpsContent.DailyHard;
                default:
                    return string.Empty;
            }
        }

        /// <summary>A whole-LGC amount without the currency code ("10,000"); "—" when not valid minor units.</summary>
        public static string WholeAmount(string minor, int scale, CultureInfo culture)
        {
            if (culture == null || !MapDeliveryResult.TryAmount(minor, scale, out var amount))
                return LocalizedFormatting.Missing;
            return LocalizedFormatting.WholeAmount(amount, culture);
        }

        /// <summary>
        /// Where tomorrow's login reward stands in the week's table, from 0; -1 without one. The day after the last is the
        /// first again (DAILY_QUESTS_CONTRACT: the cycle starts over).
        /// </summary>
        public static int Next(ClientDailyLogin login)
        {
            return login.Rewards != null && login.Rewards.Length > 0 && login.TodayDay > 0 ? login.TodayDay % login.Rewards.Length : -1;
        }

        /// <summary>"Tomorrow 3,000 LGC", with the Gold it brings; empty without a table.</summary>
        public static string Tomorrow(ClientDailyState state, CultureInfo culture)
        {
            var next = Next(state.Login);
            if (next < 0)
                return string.Empty;
            var reward = state.Login.Rewards[next];
            var amount = MapDeliveryResult.MoneyText(reward.RewardMinor, state.Currency, state.Scale, culture);
            return OverlayWidgets.Format(
                FacilityHud.Lookup(OpsContent.Table, OpsContent.DailyLoginTomorrow),
                reward.Gold > 0 ? amount + " + " + MapPackCopy.Gold(reward.Gold) : amount);
        }

        /// <summary>Quest progress as a 0..1 fill from the backend's progress and target.</summary>
        public static float Fill(ClientDailyQuest quest)
        {
            return quest.Target <= 0 ? 0f : Mathf.Clamp01(quest.Progress / (float)quest.Target);
        }
    }
}
