using LogistiCore.Backend;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// How many daily rewards wait to be collected, for the screens that point at them (owner, 2 Jan 2027: the player should
    /// get used to collecting): the Company tab's mark, the goal card and the reward guide. The numbers are getMyDailyState's
    /// own <c>claimable</c> flags; nothing is worked out here. Every read of the Daily screen feeds it; on the map one read of
    /// its own goes out when the company is there, after a collected delivery, when the player comes back to a screen and when
    /// the day turns, never closer together than <see cref="ApartSeconds"/>. Without a session, and in the demo, nothing waits.
    /// </summary>
    public static class DailyWaiting
    {
        public const float ApartSeconds = 15f;

        /// <summary>After a failed read; a read changes nothing, so it may go out again.</summary>
        public const float AgainSeconds = 60f;

        /// <summary>The first read leaves the start of the game alone.</summary>
        const float FirstSeconds = 2f;

        static ClientDailySession _session;
        static bool _inFlight;
        static bool _stale;
        static float _next = -1f;
        static double _resetAt = -1d;
        static int _collected;
        static string _company = "";
        static int _generation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            _session = null;
            Clear();
        }

        /// <summary>A state was read for this company.</summary>
        public static bool Known { get; private set; }

        /// <summary>Today's login reward waits.</summary>
        public static bool Login { get; private set; }

        /// <summary>Finished quests whose reward waits.</summary>
        public static int Quests { get; private set; }

        /// <summary>The player has collected a login reward yesterday or today, or a quest's today: they know the way.</summary>
        public static bool LoginKnown { get; private set; }
        public static bool QuestKnown { get; private set; }

        public static int Count => (Login ? 1 : 0) + Quests;

        /// <summary>The rewards that wait in <paramref name="state"/>; 0 without one. Pure.</summary>
        public static int CountOf(ClientDailyState state)
        {
            return state == null ? 0 : (state.Login.ClaimableToday ? 1 : 0) + QuestsOf(state);
        }

        static int QuestsOf(ClientDailyState state)
        {
            var waits = 0;
            for (var i = 0; i < state.Quests.Length; i++)
            {
                if (state.Quests[i].Claimable)
                    waits++;
            }

            return waits;
        }

        /// <summary>Takes a getMyDailyState answer; <paramref name="resetSeconds"/> is the server's time to the next day (-1: not known).</summary>
        internal static void Take(ClientDailyState state, double resetSeconds)
        {
            if (state == null)
                return;
            Known = true;
            Login = state.Login.ClaimableToday;
            Quests = QuestsOf(state);
            LoginKnown = state.Login.StreakDay > 0;
            QuestKnown = false;
            for (var i = 0; i < state.Quests.Length; i++)
                QuestKnown |= state.Quests[i].Claimed;
            _resetAt = resetSeconds < 0d ? -1d : Time.realtimeSinceStartupAsDouble + resetSeconds + 2d;
            _stale = false;
        }

        /// <summary>Something happened that can finish a quest, or the player came back to a screen: read again soon.</summary>
        public static void MarkStale()
        {
            _stale = true;
        }

        internal static void Clear()
        {
            _generation++;
            _inFlight = false;
            _stale = false;
            _next = -1f;
            _resetAt = -1d;
            _collected = 0;
            _company = "";
            Known = false;
            Login = false;
            Quests = 0;
            LoginKnown = false;
            QuestKnown = false;
        }

        /// <summary>Every frame (<see cref="AppMoments"/>); allocates nothing until a read is due.</summary>
        internal static void Tick()
        {
            if (!MapCompanyStore.HasTrusted || !MapCompanySetup.Done)
            {
                if (_company.Length > 0)
                    Clear();
                return;
            }

            var now = Time.realtimeSinceStartup;
            var company = MapCompanyStore.Economy.CompanyId ?? "";
            if (company != _company)
            {
                Clear();
                _company = company;
                _collected = MapContractResultView.CollectedThisSession;
                _next = now + FirstSeconds;
                _stale = true;
            }

            if (_collected != MapContractResultView.CollectedThisSession)
            {
                _collected = MapContractResultView.CollectedThisSession;
                _stale = true;
            }

            if (_resetAt >= 0d && Time.realtimeSinceStartupAsDouble >= _resetAt)
            {
                _resetAt = -1d;
                _stale = true;
            }

            if (!_stale || _inFlight || now < _next || !ClientFacilityFunctionsInvoker.SessionReady())
                return;
            _stale = false;
            _inFlight = true;
            _next = now + ApartSeconds;
            if (_session == null)
            {
                _session = new ClientDailySession();
                _session.SetInvokers(ClientDailyFunctionsInvoker.Read, ClientDailyFunctionsInvoker.Command);
            }

            var generation = _generation;
            _session.ReadAsync(FirebaseClient.Current, true, outcome =>
            {
                if (generation != _generation)
                    return;
                _inFlight = false;
                if (outcome.Ok)
                {
                    Take(outcome.State, DailyLiveSource.SecondsBetween(outcome.ServerTime, outcome.State.NextResetAt));
                    return;
                }

                _stale = true;
                _next = Time.realtimeSinceStartup + AgainSeconds;
            });
        }
    }
}
