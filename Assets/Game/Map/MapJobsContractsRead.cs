using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Auth-gated getMyContracts → MapJobsStore. Does not call deliveries or commands.
    /// </summary>
    public static class MapJobsContractsRead
    {
        static ClientReadSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;
        static bool _settled;
        static bool _queued;

        public static event Action Applied;

        /// <summary>When the backend brings new jobs (its own time); null while it has not said.</summary>
        public static DateTime? NextOffersUtc { get; internal set; }

        static DateTime? _refreshedFor;

        /// <summary>
        /// Once the open list has ended by the backend's clock, reads the contracts again, one time per list: a failed
        /// read waits for the player or the next normal refresh. Callers may ask as often as they like.
        /// </summary>
        public static bool RefreshIfListEnded()
        {
            if (!NextOffersUtc.HasValue || _refreshedFor == NextOffersUtc || _inFlight
                || ClientServerClock.Until(NextOffersUtc.Value) > EndMargin)
                return false;
            _refreshedFor = NextOffersUtc;
            RequestTrustedRefresh();
            return true;
        }

        /// <summary>The read goes out a little after the end, so a clock that runs early does not meet the old list.</summary>
        static readonly TimeSpan EndMargin = TimeSpan.FromSeconds(-2d);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static string Uid => _uid;
        public static bool InFlight => _inFlight;

        /// <summary>
        /// True while the last read failed on the backend's read rate limit (READ_RATE_LIMITED). The
        /// screen shows the rate-limit line; the next normal refresh reads again (no retry loop).
        /// </summary>
        public static bool RateLimited { get; private set; }
        public static int InvokeCount => _session != null ? _session.InvokeCount : 0;

        public static void ResetForTests()
        {
            RateLimited = false;
            NextOffersUtc = null;
            _refreshedFor = null;
            Applied = null;
            _session = null;
            _status = default;
            _uid = "";
            _generation++;
            _inFlight = false;
            _settled = false;
            _queued = false;
            MapJobsStore.ClearTrusted();
        }

        public static void BeginPlaySession()
        {
            _generation++;
            _inFlight = false;
            _queued = false;
            _settled = false;
            MapJobsStore.ClearTrusted();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status, ClientReadSession session)
        {
            uid = uid ?? "";
            _status = status;
            _session = session;
            if (ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, status))
                MapJobsStore.ClearOverride();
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
                NextOffersUtc = null;
                MapJobsStore.ClearTrusted();
            }

            if (_inFlight)
                _queued = true;
            TryLoad(_settled && MapJobsStore.Current.Status == MapJobsStatus.Error);
        }

        public static void SignOut()
        {
            RateLimited = false;
            NextOffersUtc = null;
            _generation++;
            _uid = "";
            _settled = false;
            _queued = false;
            _session = null;
            MapJobsStore.ClearTrusted();
            Notify();
        }

        public static void TryRefresh()
        {
            TryLoad(MapJobsStore.Current.Status == MapJobsStatus.Error);
        }

        public static void RequestTrustedRefresh()
        {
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

        static void TryLoad(bool retryError)
        {
            if (string.IsNullOrEmpty(_uid) || _session == null)
                return;
            if (_inFlight)
                return;
            if (_settled && !retryError)
                return;
            if (!_session.HasInvoker)
                return;

            var gate = ClientConnectionGate.Inspect(
                _status,
                true,
                ClientReadAuthorization.IsApproved(_status));
            if (gate == ClientCallableFault.ConnectionHold
                || gate == ClientCallableFault.Unconfigured
                || gate == ClientCallableFault.Refused)
                return;
            if (gate == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            if (_status.Phase == ClientBackendPhase.Starting)
                return;
            if (gate != ClientCallableFault.None && gate != ClientCallableFault.ServerUnavailable)
                return;

            var gen = _generation;
            _inFlight = true;
            if (gate == ClientCallableFault.None)
                MapJobsStore.TryApplyTrusted(MapJobsSnapshot.Loading());

            _session.ReadAsync(
                ClientCallableCatalog.GetMyContracts,
                _status,
                true,
                ClientValue.ReadRequest(),
                outcome => Complete(gen, outcome));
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

            RateLimited = !outcome.Ok && outcome.Fault == ClientCallableFault.RateLimited;
            if (!outcome.Ok)
            {
                ApplyFault(outcome.Fault);
                Notify();
                return;
            }

            if (!ClientReadParser.TryContracts(outcome.Envelope.Result, out var page))
            {
                MapJobsStore.TryApplyTrusted(MapJobsSnapshot.Error());
                _settled = true;
                Notify();
                return;
            }

            if (!MapJobsStore.TryApplyTrusted(ClientStoreBridge.Jobs(page)))
            {
                MapJobsStore.TryApplyTrusted(MapJobsSnapshot.Error());
                _settled = true;
                Notify();
                return;
            }

            NextOffersUtc = MapCountdownCopy.TryUtc(page.NextOffersAt, out var next) ? next : (DateTime?)null;
            _settled = true;
            Notify();
        }

        static void ApplyFault(ClientCallableFault fault)
        {
            if (fault == ClientCallableFault.DuplicateInFlight)
                return;
            if (fault == ClientCallableFault.ConnectionHold
                || fault == ClientCallableFault.TransportDisabled
                || fault == ClientCallableFault.Unconfigured
                || fault == ClientCallableFault.Refused)
            {
                if (!_settled)
                    MapJobsStore.ClearTrusted();
                return;
            }

            if (fault == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            MapJobsStore.TryApplyTrusted(MapJobsSnapshot.Error());
            _settled = true;
        }

        static void Notify()
        {
            var handler = Applied;
            if (handler != null)
                handler();
        }
    }
}
