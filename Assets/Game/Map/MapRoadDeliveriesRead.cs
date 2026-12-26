using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Auth-gated getMyDeliveries → MapRoadDeliveryStore. Joins matching Jobs rows by contractId.
    /// </summary>
    public static class MapRoadDeliveriesRead
    {
        static ClientReadSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;
        static bool _settled;
        static bool _queued;

        public static event Action Applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static bool InFlight => _inFlight;

        /// <summary>
        /// True while the last read failed on the backend's read rate limit (READ_RATE_LIMITED). The
        /// screen shows the rate-limit line; the next normal refresh reads again (no retry loop).
        /// </summary>
        public static bool RateLimited { get; private set; }

        public static void ResetForTests()
        {
            RateLimited = false;
            Applied = null;
            _session = null;
            _status = default;
            _uid = "";
            _generation++;
            _inFlight = false;
            _settled = false;
            _queued = false;
            MapRoadDeliveryStore.ClearTrusted();
        }

        public static void BeginPlaySession()
        {
            _generation++;
            _inFlight = false;
            _queued = false;
            _settled = false;
            MapRoadDeliveryStore.ClearTrusted();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status, ClientReadSession session)
        {
            uid = uid ?? "";
            _status = status;
            _session = session;
            if (ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, status))
                MapRoadDeliveryStore.ClearOverride();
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
                MapRoadDeliveryStore.ClearTrusted();
            }

            if (_inFlight)
                _queued = true;
            TryLoad(_settled && MapRoadDeliveryStore.Current.Status == MapRoadDeliveryStatus.Error);
        }

        public static void SignOut()
        {
            RateLimited = false;
            _generation++;
            _uid = "";
            _settled = false;
            _queued = false;
            _session = null;
            MapRoadDeliveryStore.ClearTrusted();
            Notify();
        }

        /// <summary>
        /// Reads getMyDeliveries again after a delivery command (start, reroute) or when a running delivery's card is
        /// opened, so its plan (arrival, delays, reroute options) is the backend's latest. Not a retry: one read.
        /// </summary>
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

        public static void TryRefresh()
        {
            TryLoad(MapRoadDeliveryStore.Current.Status == MapRoadDeliveryStatus.Error);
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
                MapRoadDeliveryStore.TryApplyTrusted(MapRoadDeliverySnapshot.Loading());

            _session.ReadAsync(
                ClientCallableCatalog.GetMyDeliveries,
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

            if (!ClientReadParser.TryDeliveries(outcome.Envelope.Result, out var page)
                || !MapRoadDeliveryStore.TryApplyTrusted(ClientStoreBridge.Road(page)))
            {
                MapRoadDeliveryStore.TryApplyTrusted(MapRoadDeliverySnapshot.Error());
                _settled = true;
                Notify();
                return;
            }

            MapJobsStore.TryJoinDeliveries(page);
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
                    MapRoadDeliveryStore.ClearTrusted();
                return;
            }

            if (fault == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            MapRoadDeliveryStore.TryApplyTrusted(MapRoadDeliverySnapshot.Error());
            _settled = true;
        }

        static void Notify()
        {
            // Before the views: which rewards wait is settled when they repaint.
            MapDeliveryClaim.RoadApplied();
            MapRoadMoments.RoadApplied();
            var handler = Applied;
            if (handler != null)
                handler();
        }
    }
}
