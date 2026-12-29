using System;
using System.Diagnostics;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Auth-gated getMyCityState → MapCityStore (CITY_UNLOCK_CONTRACT §7). Reads on sign-in; while nothing trusted is
    /// loaded <see cref="TryRefresh"/> reads again, at most once every <see cref="RetrySeconds"/>. After a city
    /// command <see cref="RequestTrustedRefresh"/> reads once more: the client never opens a city by itself.
    /// </summary>
    public static class MapCityStateRead
    {
        /// <summary>Least time between two reads while nothing trusted is loaded (never a tight retry loop).</summary>
        public const double RetrySeconds = 10d;

        static readonly Stopwatch Watch = Stopwatch.StartNew();
        static ClientCitySession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;
        static bool _settled;
        static bool _queued;
        static double _lastAttempt = double.NegativeInfinity;

        /// <summary>Seconds on a monotonic clock; tests replace it to step past <see cref="RetrySeconds"/>.</summary>
        internal static Func<double> Clock = DefaultClock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static bool InFlight => _inFlight;
        public static bool SignedIn => _uid.Length > 0;

        /// <summary>The session the commands go through (with the read's status and sign-in).</summary>
        internal static ClientCitySession Session => _session;
        internal static ClientBackendStatus Status => _status;

        public static void ResetForTests()
        {
            _session = null;
            _status = default;
            _uid = "";
            _generation++;
            _inFlight = false;
            _settled = false;
            _queued = false;
            _lastAttempt = double.NegativeInfinity;
            Clock = DefaultClock;
            MapCityStore.ClearTrusted();
        }

        /// <summary>Test seam: the session (and its invokers) the next sign-in reads and commands with.</summary>
        internal static void UseSessionForTests(ClientCitySession session)
        {
            _session = session;
        }

        public static void BeginPlaySession()
        {
            _generation++;
            _inFlight = false;
            _queued = false;
            _settled = false;
            _lastAttempt = double.NegativeInfinity;
            MapCityStore.ClearTrusted();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status)
        {
            uid = uid ?? "";
            _status = status;
            if (ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, status))
                MapCityStore.ClearOverride();
            if (string.IsNullOrEmpty(uid))
            {
                SignOut();
                return;
            }

            if (_uid != uid)
            {
                _generation++;
                _uid = uid;
                _settled = false;
                _lastAttempt = double.NegativeInfinity;
                MapCityStore.ClearTrusted();
            }

            if (_session == null)
            {
                _session = new ClientCitySession();
                _session.SetInvokers(ClientCityFunctionsInvoker.Read, ClientCityFunctionsInvoker.Command);
            }

            if (_inFlight)
                _queued = true;
            TryLoad(false);
        }

        public static void SignOut()
        {
            _generation++;
            _uid = "";
            _settled = false;
            _queued = false;
            _inFlight = false;
            _lastAttempt = double.NegativeInfinity;
            MapCityStore.ClearTrusted();
        }

        /// <summary>
        /// Reads again while the signed-in session has nothing trusted and the last attempt is at least
        /// <see cref="RetrySeconds"/> old. Cheap and allocation-free when there is nothing to do. True when a read went out.
        /// </summary>
        public static bool TryRefresh()
        {
            if (_settled || _inFlight || _uid.Length == 0 || _session == null)
                return false;
            if (Clock() - _lastAttempt < RetrySeconds)
                return false;
            return TryLoad(true);
        }

        /// <summary>One read after a city command (selectHeadquarters, unlockCity) so the store shows the backend's result.</summary>
        public static void RequestTrustedRefresh()
        {
            if (_uid.Length == 0 || _session == null)
                return;
            _settled = false;
            if (_inFlight)
            {
                _queued = true;
                return;
            }

            TryLoad(true);
        }

        static double DefaultClock()
        {
            return Watch.Elapsed.TotalSeconds;
        }

        static bool TryLoad(bool retryError)
        {
            if (_uid.Length == 0 || _session == null || !_session.HasReader)
                return false;
            if (_inFlight)
                return false;
            if (_settled && !retryError)
                return false;

            var gate = ClientConnectionGate.Inspect(_status, true, ClientReadAuthorization.IsApproved(_status));
            if (gate == ClientCallableFault.ConnectionHold
                || gate == ClientCallableFault.Unconfigured
                || gate == ClientCallableFault.Refused)
                return false;
            if (gate == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return false;
            }

            if (_status.Phase == ClientBackendPhase.Starting)
                return false;
            if (gate != ClientCallableFault.None && gate != ClientCallableFault.ServerUnavailable)
                return false;

            var gen = _generation;
            _inFlight = true;
            _lastAttempt = Clock();
            MapCityStore.MarkLoading();
            _session.ReadAsync(_status, true, outcome => Complete(gen, outcome));
            return true;
        }

        static void Complete(int gen, ClientCityReadOutcome outcome)
        {
            _inFlight = false;
            if (gen != _generation || _queued)
            {
                if (_queued)
                {
                    _queued = false;
                    TryLoad(true);
                }

                return;
            }

            if (!outcome.Ok)
            {
                if (outcome.Fault == ClientCallableFault.MissingAuth)
                {
                    SignOut();
                    return;
                }

                // A company whose economy is not ready yet stays Loading; TryRefresh reads again after RetrySeconds.
                if (!outcome.NotReady)
                    MapCityStore.MarkError();
                return;
            }

            if (MapCityStore.TryApplyTrusted(outcome.State))
                _settled = true;
        }
    }

    /// <summary>What a city command came back with. <see cref="Sent"/> is false when nothing went to the backend.</summary>
    public readonly struct MapCityCommandOutcome
    {
        public MapCityCommandOutcome(
            ClientCallableFault fault,
            string detailsCode,
            int invokeCount,
            ClientHeadquartersResult headquarters,
            ClientCityUnlockResult unlock)
        {
            Fault = fault;
            DetailsCode = detailsCode ?? "";
            InvokeCount = invokeCount;
            Headquarters = headquarters;
            Unlock = unlock;
        }

        public ClientCallableFault Fault { get; }

        /// <summary>The backend's code (CITY_ALREADY_OPEN, LEVEL_TOO_LOW, INSUFFICIENT_FUNDS, …) or LIVE_HOLD.</summary>
        public string DetailsCode { get; }

        public int InvokeCount { get; }
        public bool Sent => InvokeCount > 0;
        public bool Ok => Fault == ClientCallableFault.None;
        public bool LiveHold => DetailsCode == "LIVE_HOLD" || Fault == ClientCallableFault.ConnectionHold;
        public ClientHeadquartersResult Headquarters { get; }
        public ClientCityUnlockResult Unlock { get; }
    }

    /// <summary>
    /// The two city commands (CITY_UNLOCK_CONTRACT §6): the player's intent with a city id, nothing else. One tap is
    /// one call with its own idempotency key; nothing is retried (both are permanent, unlockCity spends money). They
    /// go out only on a trusted city state (never a fixture or demo snapshot) and behind LIVE_HOLD
    /// (<see cref="ClientCityFunctionsInvoker"/>). The result is never applied here: the read is asked again.
    /// </summary>
    public static class MapCityCommands
    {
        static int _attempts;

        /// <summary>How many commands were handed to the session (tests: a refused tap hands none).</summary>
        public static int Attempts => _attempts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _attempts = 0;
        }

        internal static void ResetForTests()
        {
            _attempts = 0;
        }

        public static void SelectHeadquarters(string cityId, Action<MapCityCommandOutcome> completed)
        {
            Send(ClientCityCallables.SelectHeadquarters, cityId, completed);
        }

        public static void UnlockCity(string cityId, Action<MapCityCommandOutcome> completed)
        {
            Send(ClientCityCallables.UnlockCity, cityId, completed);
        }

        /// <summary>The same command, paid from the Gold wallet (CITY_UNLOCK_CONTRACT §6 <c>payWith:"gold"</c>): no level asked, one send per tap.</summary>
        public static void UnlockCityWithGold(string cityId, Action<MapCityCommandOutcome> completed)
        {
            Send(ClientCityCallables.UnlockCity, cityId, completed, true);
        }

        /// <summary>The same command at half the LGC price, with the number of a watched ad (AD_REWARD_CONTRACT §6); one send per number and tap.</summary>
        public static void UnlockCityWithAd(string cityId, string adRewardId, Action<MapCityCommandOutcome> completed)
        {
            Send(ClientCityCallables.UnlockCity, cityId, completed, false, adRewardId);
        }

        /// <summary>
        /// Why a command for <paramref name="cityId"/> would not go out now, or <see cref="ClientCallableFault.None"/>.
        /// Only the client's own reasons (no trusted state, unknown city, a command already in flight); the game rules
        /// (level, balance, already open) are the backend's.
        /// </summary>
        public static ClientCallableFault Refusal(string cityId)
        {
            var session = MapCityStateRead.Session;
            if (!MapCityStateRead.SignedIn || session == null)
                return ClientCallableFault.MissingAuth;
            var current = MapCityStore.Current;
            if (current.Synthetic || !current.Ready)
                return ClientCallableFault.Unconfigured;
            if (!MapCities.TryGet(cityId, out _))
                return ClientCallableFault.NonRetryableCommand;
            if (session.Commanding)
                return ClientCallableFault.DuplicateInFlight;
            return ClientCallableFault.None;
        }

        static void Send(string callable, string cityId, Action<MapCityCommandOutcome> completed, bool byGold = false, string adRewardId = "")
        {
            if (completed == null)
                return;
            var refusal = Refusal(cityId);
            if (refusal != ClientCallableFault.None)
            {
                completed(new MapCityCommandOutcome(refusal, "", 0, null, null));
                return;
            }

            _attempts++;
            var canonical = MapCities.Canonical(cityId);
            MapCityStateRead.Session.CommandAsync(callable, canonical, MapCityStateRead.Status, true, outcome =>
            {
                var result = Result(callable, outcome);
                // The backend took it (even when its answer did not parse): read what it decided.
                if (outcome.Ok)
                {
                    MapCityStateRead.RequestTrustedRefresh();
                    // §6a: the facility moves with the headquarters (getMyFacilityState.facilityCityId names it), and
                    // the backend builds the first offer pool right after the command. Both reads ran before it, at
                    // setup's end: read them again once, so the Company card's Merkez, the orange facility marker
                    // (both MapWarehouseStore) and Contracts show the new headquarters.
                    if (callable == ClientCityCallables.SelectHeadquarters)
                    {
                        MapFacilityWarehouseRead.RequestTrustedRefresh();
                        // The trucks' plates carry the headquarters' province code (FLEET_CONTRACT).
                        MapFleetStateRead.RequestTrustedRefresh();
                        MapJobsContractsRead.RequestTrustedRefresh();
                    }

                    // Ş10: an unlock paid from the balance; the top bar shows the backend's balance (LGC or Gold), never a client
                    // subtraction.
                    if (callable == ClientCityCallables.UnlockCity)
                        MapCompanyEconomyRead.RequestTrustedRefresh();
                    // What the packs would bring changes with every open city; before the headquarters nothing is sold.
                    MapPackShopRead.RequestTrustedRefresh();
                }

                // The number is spent, or still waits after a refusal: the server says which.
                if (adRewardId.Length > 0)
                    AdRewards.Refresh();
                completed(result);
            }, byGold, adRewardId);
        }

        static MapCityCommandOutcome Result(string callable, ClientCommandOutcome outcome)
        {
            if (!outcome.Ok)
                return new MapCityCommandOutcome(outcome.Fault, outcome.DetailsCode, outcome.InvokeCount, null, null);
            if (callable == ClientCityCallables.SelectHeadquarters)
            {
                return ClientCityParser.TryParseHeadquarters(outcome.Envelope.Result, out var hq)
                    ? new MapCityCommandOutcome(ClientCallableFault.None, "", outcome.InvokeCount, hq, null)
                    : new MapCityCommandOutcome(ClientCallableFault.MalformedResponse, "", outcome.InvokeCount, null, null);
            }

            return ClientCityParser.TryParseUnlock(outcome.Envelope.Result, out var unlock)
                ? new MapCityCommandOutcome(ClientCallableFault.None, "", outcome.InvokeCount, null, unlock)
                : new MapCityCommandOutcome(ClientCallableFault.MalformedResponse, "", outcome.InvokeCount, null, null);
        }
    }
}
