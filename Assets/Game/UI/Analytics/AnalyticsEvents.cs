using System;
using System.Globalization;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>Event names of the v2.0 set (docs/design/analytics-olaylari.md). snake_case, 40 characters at most.</summary>
    internal static class AnalyticsNames
    {
        public const string SessionStart = "session_start";
        public const string SessionReturn = "session_return";
        public const string TutorialStep = "tutorial_step";
        public const string TutorialComplete = "tutorial_complete";
        public const string TutorialSkip = "tutorial_skip";
        public const string ContractAcceptIntent = "contract_accept_intent";
        public const string DeliveryResultView = "delivery_result_view";
        public const string BuildPlaceIntent = "build_place_intent";
        public const string DailyOpen = "daily_open";
        public const string LevelUpView = "level_up_view";
        public const string RewardView = "reward_view";
        public const string ScreenView = "screen_view";
        // Ş12 (CITY_UNLOCK_CONTRACT §11): the backend took the player's headquarters or a city unlock.
        public const string HqSelected = "hq_selected";
        public const string CityUnlocked = "city_unlocked";

        public static readonly string[] All =
        {
            SessionStart,
            SessionReturn,
            TutorialStep,
            TutorialComplete,
            TutorialSkip,
            ContractAcceptIntent,
            DeliveryResultView,
            BuildPlaceIntent,
            DailyOpen,
            LevelUpView,
            RewardView,
            ScreenView,
            HqSelected,
            CityUnlocked
        };
    }

    /// <summary>Parameter keys. Integers are whole numbers; money is always minor units (scale 2).</summary>
    internal static class AnalyticsKeys
    {
        public const string FirstSession = "first_session";
        public const string DaysSinceLast = "days_since_last";
        public const string Step = "step";
        public const string StepCount = "step_count";
        public const string Tab = "tab";
        public const string Replay = "replay";
        public const string CargoId = "cargo_id";
        public const string ColdChain = "cold_chain";
        public const string RewardMinor = "reward_minor";
        public const string NetMinor = "net_minor";
        public const string Currency = "currency";
        public const string CompanyScore = "company_score";
        public const string Sent = "sent";
        public const string StructureType = "structure_type";
        public const string Demo = "demo";
        public const string StreakDay = "streak_day";
        public const string Level = "level";
        public const string UnlockCount = "unlock_count";
        public const string Source = "source";
        public const string Xp = "xp";
        public const string ScreenName = "screen_name";
        public const string CityId = "city_id";
        public const string Ring = "ring";
        public const string PriceMinor = "price_minor";
        public const string Free = "free";

        public static readonly string[] All =
        {
            FirstSession, DaysSinceLast, Step, StepCount, Tab, Replay, CargoId, ColdChain, RewardMinor,
            NetMinor, Currency, CompanyScore, Sent, StructureType, Demo, StreakDay, Level, UnlockCount,
            Source, Xp, ScreenName, CityId, Ring, PriceMinor, Free
        };
    }

    /// <summary>
    /// Where the day of the last session is kept. It is local display data (PlayerPrefs), like the
    /// tutorial's "seen" flag; it is not game state and is never sent to the backend.
    /// </summary>
    internal interface IAnalyticsSessionMemory
    {
        bool TryGetLastSessionDay(out long day);
        void SetLastSessionDay(long day);
    }

    internal sealed class PlayerPrefsAnalyticsSessionMemory : IAnalyticsSessionMemory
    {
        /// <summary>The day number (UTC+3 days since 0001-01-01) of the last session on this device.</summary>
        public const string LastSessionDayKey = "logisticore.analytics.last_session_day";

        public bool TryGetLastSessionDay(out long day)
        {
            day = 0;
            var text = PlayerPrefs.GetString(LastSessionDayKey, string.Empty);
            return text.Length > 0 && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out day);
        }

        public void SetLastSessionDay(long day)
        {
            PlayerPrefs.SetString(LastSessionDayKey, day.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }
    }

    internal sealed class MemoryAnalyticsSessionMemory : IAnalyticsSessionMemory
    {
        bool _has;
        long _day;

        public MemoryAnalyticsSessionMemory()
        {
        }

        public MemoryAnalyticsSessionMemory(long lastDay)
        {
            _has = true;
            _day = lastDay;
        }

        public bool TryGetLastSessionDay(out long day)
        {
            day = _day;
            return _has;
        }

        public void SetLastSessionDay(long day)
        {
            _has = true;
            _day = day;
        }
    }

    /// <summary>
    /// The analytics API the UI calls. An instance over one <see cref="IAnalyticsSink"/>; it holds no
    /// static state, so tests build their own with a <see cref="DebugAnalyticsSink"/>. The app's
    /// instance lives in <see cref="AppAnalytics"/> (the same reset-on-load pattern as the stores).
    /// Every method only reports what the player saw or asked for (intent); none of them decides
    /// anything, and none sends a UID, token or money as a float.
    /// </summary>
    internal sealed class AnalyticsEvents
    {
        /// <summary>The game's day boundary (daily rewards and quests) is UTC+3.</summary>
        static readonly TimeSpan DayOffset = TimeSpan.FromHours(3);

        readonly IAnalyticsSink _sink;
        readonly IAnalyticsSessionMemory _memory;
        readonly Func<DateTimeOffset> _clock;
        bool _sessionStarted;

        public AnalyticsEvents(IAnalyticsSink sink, IAnalyticsSessionMemory memory = null, Func<DateTimeOffset> clock = null)
        {
            _sink = sink ?? new NoOpAnalyticsSink();
            _memory = memory ?? new MemoryAnalyticsSessionMemory();
            _clock = clock ?? (() => DateTimeOffset.UtcNow);
        }

        public IAnalyticsSink Sink => _sink;
        public bool SessionStarted => _sessionStarted;

        /// <summary>The UTC+3 day number of <paramref name="time"/>.</summary>
        internal static long DayNumber(DateTimeOffset time)
        {
            return (time.UtcDateTime + DayOffset).Ticks / TimeSpan.TicksPerDay;
        }

        /// <summary>
        /// session_start once per app run; session_return with whole days since the last session on
        /// this device when there was one (0 = the same day).
        /// </summary>
        public void SessionStart()
        {
            if (_sessionStarted)
                return;

            _sessionStarted = true;
            var today = DayNumber(_clock());
            var returning = _memory.TryGetLastSessionDay(out var last);
            Emit(AnalyticsNames.SessionStart, AnalyticsParam.Flag(AnalyticsKeys.FirstSession, !returning));
            if (returning)
            {
                // A device clock moved back reads as the same day, never a negative gap.
                var days = Math.Max(0L, today - last);
                Emit(AnalyticsNames.SessionReturn, AnalyticsParam.Int(AnalyticsKeys.DaysSinceLast, days));
            }

            _memory.SetLastSessionDay(today);
        }

        /// <summary>A guide step became visible. <paramref name="stepIndex"/> is 0-based; the event sends it 1-based.</summary>
        public void TutorialStep(int stepIndex, int stepCount, AppTab tab, bool replay)
        {
            Emit(
                AnalyticsNames.TutorialStep,
                AnalyticsParam.Int(AnalyticsKeys.Step, stepIndex + 1),
                AnalyticsParam.Int(AnalyticsKeys.StepCount, stepCount),
                AnalyticsParam.Str(AnalyticsKeys.Tab, TabName(tab)),
                AnalyticsParam.Flag(AnalyticsKeys.Replay, replay));
        }

        public void TutorialComplete(int stepCount, bool replay)
        {
            Emit(
                AnalyticsNames.TutorialComplete,
                AnalyticsParam.Int(AnalyticsKeys.StepCount, stepCount),
                AnalyticsParam.Flag(AnalyticsKeys.Replay, replay));
        }

        /// <summary>The guide was skipped on step <paramref name="stepIndex"/> (0-based; sent 1-based).</summary>
        public void TutorialSkip(int stepIndex, int stepCount, bool replay)
        {
            Emit(
                AnalyticsNames.TutorialSkip,
                AnalyticsParam.Int(AnalyticsKeys.Step, stepIndex + 1),
                AnalyticsParam.Int(AnalyticsKeys.StepCount, stepCount),
                AnalyticsParam.Flag(AnalyticsKeys.Replay, replay));
        }

        /// <summary>
        /// The player pressed Accept on a contract. <paramref name="sent"/> says whether the command was
        /// sent (false under LIVE_HOLD, without a session, or while another accept is in flight).
        /// </summary>
        public void ContractAcceptIntent(string cargoId, bool coldChain, string rewardMinor, bool sent)
        {
            Emit(
                AnalyticsNames.ContractAcceptIntent,
                AnalyticsParam.Str(AnalyticsKeys.CargoId, cargoId),
                AnalyticsParam.Flag(AnalyticsKeys.ColdChain, coldChain),
                AnalyticsParam.Int(AnalyticsKeys.RewardMinor, Minor(rewardMinor)),
                AnalyticsParam.Flag(AnalyticsKeys.Sent, sent));
        }

        /// <summary>A delivery result card opened. Money as the backend's minor units; -1 when absent.</summary>
        public void DeliveryResultView(string cargoId, bool coldChain, string rewardMinor, string netMinor, int companyScore)
        {
            Emit(
                AnalyticsNames.DeliveryResultView,
                AnalyticsParam.Str(AnalyticsKeys.CargoId, cargoId),
                AnalyticsParam.Flag(AnalyticsKeys.ColdChain, coldChain),
                AnalyticsParam.Int(AnalyticsKeys.RewardMinor, Minor(rewardMinor)),
                AnalyticsParam.Int(AnalyticsKeys.NetMinor, Minor(netMinor)),
                AnalyticsParam.Int(AnalyticsKeys.CompanyScore, companyScore < 0 ? -1 : companyScore));
        }

        /// <summary>The player pressed Place on a valid spot (the placement intent was sent).</summary>
        public void BuildPlaceIntent(string structureType, bool demo)
        {
            Emit(
                AnalyticsNames.BuildPlaceIntent,
                AnalyticsParam.Str(AnalyticsKeys.StructureType, structureType),
                AnalyticsParam.Flag(AnalyticsKeys.Demo, demo));
        }

        /// <summary>The Daily screen opened. <paramref name="streakDay"/> is -1 before the first read.</summary>
        public void DailyOpen(bool demo, int streakDay)
        {
            Emit(
                AnalyticsNames.DailyOpen,
                AnalyticsParam.Flag(AnalyticsKeys.Demo, demo),
                AnalyticsParam.Int(AnalyticsKeys.StreakDay, streakDay < 0 ? -1 : streakDay));
        }

        public void LevelUpView(int level, int unlockCount, bool demo)
        {
            Emit(
                AnalyticsNames.LevelUpView,
                AnalyticsParam.Int(AnalyticsKeys.Level, level),
                AnalyticsParam.Int(AnalyticsKeys.UnlockCount, unlockCount),
                AnalyticsParam.Flag(AnalyticsKeys.Demo, demo));
        }

        public void RewardView(RewardSource source, string rewardMinor, string currency, int xp, bool demo)
        {
            Emit(
                AnalyticsNames.RewardView,
                AnalyticsParam.Str(AnalyticsKeys.Source, SourceName(source)),
                AnalyticsParam.Int(AnalyticsKeys.RewardMinor, Minor(rewardMinor)),
                AnalyticsParam.Str(AnalyticsKeys.Currency, currency),
                AnalyticsParam.Int(AnalyticsKeys.Xp, xp < 0 ? -1 : xp),
                AnalyticsParam.Flag(AnalyticsKeys.Demo, demo));
        }

        /// <summary>selectHeadquarters succeeded (Ş9). The city id is a catalog id, not personal data.</summary>
        public void HeadquartersSelected(string cityId)
        {
            Emit(AnalyticsNames.HqSelected, AnalyticsParam.Str(AnalyticsKeys.CityId, cityId ?? ""));
        }

        /// <summary>
        /// unlockCity succeeded (Ş10): the city, its ring (0 when unknown), the price the backend charged in minor
        /// units (-1 when unknown) and whether it was free (a free neighbour opened with the headquarters).
        /// </summary>
        public void CityUnlocked(string cityId, int ring, string priceMinor, bool free)
        {
            Emit(
                AnalyticsNames.CityUnlocked,
                AnalyticsParam.Str(AnalyticsKeys.CityId, cityId ?? ""),
                AnalyticsParam.Int(AnalyticsKeys.Ring, ring < 0 ? 0 : ring),
                AnalyticsParam.Int(AnalyticsKeys.PriceMinor, Minor(priceMinor)),
                AnalyticsParam.Flag(AnalyticsKeys.Free, free));
        }

        /// <summary>A bottom tab was picked.</summary>
        public void ScreenView(AppTab tab)
        {
            if (tab == AppTab.None)
                return;
            Emit(AnalyticsNames.ScreenView, AnalyticsParam.Str(AnalyticsKeys.ScreenName, TabName(tab)));
        }

        public static string TabName(AppTab tab)
        {
            switch (tab)
            {
                case AppTab.WorldMap:
                    return "world_map";
                case AppTab.Facility:
                    return "facility";
                case AppTab.Contracts:
                    return "contracts";
                case AppTab.Fleet:
                    return "fleet";
                case AppTab.Company:
                    return "company";
                default:
                    return "none";
            }
        }

        public static string SourceName(RewardSource source)
        {
            switch (source)
            {
                case RewardSource.Delivery:
                    return "delivery";
                case RewardSource.DailyLogin:
                    return "daily_login";
                case RewardSource.DailyQuest:
                    return "daily_quest";
                case RewardSource.Construction:
                    return "construction";
                default:
                    return "other";
            }
        }

        /// <summary>Minor units as a whole number; -1 when absent or not an integer. Never a float.</summary>
        internal static long Minor(string minorUnits)
        {
            if (string.IsNullOrEmpty(minorUnits))
                return -1;
            return long.TryParse(minorUnits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
                ? value
                : -1;
        }

        void Emit(string name, params AnalyticsParam[] parameters)
        {
            try
            {
                _sink.Record(new AnalyticsEvent(name, parameters));
            }
            catch (Exception exception)
            {
                // Analytics never breaks the screen that reported it.
                GameLog.Error("Analytics", "Sink failed for " + name + ".", exception);
            }
        }
    }

    /// <summary>
    /// The app's <see cref="AnalyticsEvents"/>. Like the map stores it is reset on every load and holds
    /// no MonoBehaviour or manager object. Editor and development builds record into a
    /// <see cref="DebugAnalyticsSink"/> (printed with GameLog.Info); release players use
    /// <see cref="NoOpAnalyticsSink"/>. The <see cref="FirebaseAnalyticsSink"/> joins only when
    /// <see cref="AnalyticsUpload.Enabled"/> is on (off until the live switch).
    /// </summary>
    internal static class AppAnalytics
    {
        static AnalyticsEvents _events;

        public static AnalyticsEvents Events => _events ?? (_events = CreateDefault());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _events = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartSession()
        {
            Events.SessionStart();
        }

        static AnalyticsEvents CreateDefault()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            const bool debug = true;
#else
            const bool debug = false;
#endif
            return new AnalyticsEvents(CreateSink(debug, AnalyticsUpload.Enabled, null), new PlayerPrefsAnalyticsSessionMemory());
        }

        /// <summary>
        /// The debug log in the editor and development builds; the Firebase sink only when the upload is on
        /// (<see cref="AnalyticsUpload"/>, off until the live switch). <paramref name="send"/> null = the SDK.
        /// </summary>
        internal static IAnalyticsSink CreateSink(bool debug, bool upload, Action<string, AnalyticsParam[]> send)
        {
            IAnalyticsSink local = debug ? new DebugAnalyticsSink(true) : new NoOpAnalyticsSink();
            if (!upload)
                return local;
            var firebase = new FirebaseAnalyticsSink(send);
            return debug ? new CompositeAnalyticsSink(local, firebase) : firebase;
        }

        /// <summary>Tests put their own sink in; returns the debug sink for reading. Undo with <see cref="Restore"/>.</summary>
        internal static DebugAnalyticsSink InstallDebugForTests()
        {
            var sink = new DebugAnalyticsSink();
            _events = new AnalyticsEvents(sink, new MemoryAnalyticsSessionMemory());
            return sink;
        }

        internal static void Install(AnalyticsEvents events)
        {
            _events = events;
        }

        internal static void Restore()
        {
            _events = null;
        }
    }
}
