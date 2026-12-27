using System;
using System.Diagnostics;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Auth-gated getMyEconomyState → MapCompanyStore. Reads on sign-in; while no trusted economy is loaded (the
    /// read failed, did not parse or could not go out yet) <see cref="TryRefresh"/> reads again, at most once every
    /// <see cref="RetrySeconds"/>. Once a trusted economy is loaded nothing reads again until the account changes.
    /// </summary>
    public static class MapCompanyEconomyRead
    {
        /// <summary>Least time between two reads while no trusted economy is loaded (never a tight retry loop).</summary>
        public const double RetrySeconds = 10d;

        static readonly Stopwatch Watch = Stopwatch.StartNew();
        static ClientReadSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;
        static bool _settled;
        static bool _queued;
        static double _lastAttempt = double.NegativeInfinity;

        /// <summary>Seconds on a monotonic clock; tests replace it to step past <see cref="RetrySeconds"/>.</summary>
        internal static Func<double> Clock = DefaultClock;

        public static event Action Applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static bool InFlight => _inFlight;

        public static void ResetForTests()
        {
            Applied = null;
            _session = null;
            _status = default;
            _uid = "";
            _generation++;
            _inFlight = false;
            _settled = false;
            _queued = false;
            _lastAttempt = double.NegativeInfinity;
            Clock = DefaultClock;
            MapCompanyStore.ClearTrusted();
        }

        public static void BeginPlaySession()
        {
            _generation++;
            _inFlight = false;
            _queued = false;
            _settled = false;
            _lastAttempt = double.NegativeInfinity;
            MapCompanyStore.ClearTrusted();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status, ClientReadSession session)
        {
            uid = uid ?? "";
            _status = status;
            _session = session;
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
                MapCompanyStore.ClearTrusted();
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
            _session = null;
            _lastAttempt = double.NegativeInfinity;
            MapCompanyStore.ClearTrusted();
            Notify();
        }

        /// <summary>
        /// Reads again while the signed-in session has no trusted economy and the last attempt is at least
        /// <see cref="RetrySeconds"/> old. Cheap and allocation-free when there is nothing to do, so the top bar may
        /// call it every frame. Returns true when a read went out.
        /// </summary>
        public static bool TryRefresh()
        {
            if (_settled || _inFlight || string.IsNullOrEmpty(_uid) || _session == null)
                return false;
            if (Clock() - _lastAttempt < RetrySeconds)
                return false;
            return TryLoad(true);
        }

        /// <summary>
        /// One read after a command that changed the balance (Ş10 unlockCity), so the top bar shows the backend's
        /// balance; the client never subtracts a price itself. A read in flight is followed by one more.
        /// </summary>
        public static void RequestTrustedRefresh()
        {
            RefreshRequests++;
            if (string.IsNullOrEmpty(_uid) || _session == null)
                return;
            _settled = false;
            if (_inFlight)
            {
                _queued = true;
                return;
            }

            TryLoad(true);
        }

        /// <summary>How often a new balance was asked for (tests: a command that moves money or experience asks once).</summary>
        internal static int RefreshRequests { get; private set; }

        static double DefaultClock()
        {
            return Watch.Elapsed.TotalSeconds;
        }

        static bool TryLoad(bool retryError)
        {
            if (string.IsNullOrEmpty(_uid) || _session == null)
                return false;
            if (_inFlight)
                return false;
            if (_settled && !retryError)
                return false;
            if (!_session.HasInvoker)
                return false;

            var gate = ClientConnectionGate.Inspect(
                _status,
                true,
                ClientReadAuthorization.IsApproved(_status));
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
            _session.ReadAsync(
                ClientCallableCatalog.GetMyEconomyState,
                _status,
                true,
                ClientValue.ReadRequest(),
                outcome => Complete(gen, outcome));
            return true;
        }

        static void Complete(int gen, ClientReadOutcome outcome)
        {
            _inFlight = false;
            if (gen != _generation)
            {
                if (_queued)
                {
                    _queued = false;
                    TryLoad(true);
                }

                Notify();
                return;
            }

            if (_queued)
            {
                _queued = false;
                TryLoad(true);
                Notify();
                return;
            }

            if (!outcome.Ok)
            {
                if (outcome.Fault == ClientCallableFault.MissingAuth)
                    SignOut();
                Notify();
                return;
            }

            // Settled only once a trusted economy is in the store: a result that does not parse leaves the read
            // open for TryRefresh, as a failed read does, instead of ending the session on dashes.
            if (ClientReadParser.TryEconomy(outcome.Envelope.Result, out var economy)
                && MapCompanyStore.TryApplyTrusted(economy))
                _settled = true;
            Notify();
        }

        /// <summary>The demo company's balance changed: the top bars show it again. Nothing is read.</summary>
        internal static void RepaintDemo()
        {
            if (_uid.Length == 0)
                Notify();
        }

        static void Notify()
        {
            var handler = Applied;
            if (handler != null)
                handler();
        }
    }
}
