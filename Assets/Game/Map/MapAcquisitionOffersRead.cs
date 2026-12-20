using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Auth-gated getMyAcquisitionOffers → <see cref="MapShopStore"/>. Unlike the fleet read it is not asked for when
    /// the player signs in: the Shop page asks for it when it opens (<see cref="TryRefresh"/>), and every opening reads
    /// again so prices and eligibility are the server's latest. One read at a time; a failure shows the error block
    /// and the page's "Try again" asks once more (no retry loop). This is a read: it sends no command.
    /// </summary>
    public static class MapAcquisitionOffersRead
    {
        static ClientReadSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;

        public static event Action Applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static bool InFlight => _inFlight;

        /// <summary>True while the last read failed on the backend's read rate limit (READ_RATE_LIMITED).</summary>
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
            MapShopStore.ClearTrusted();
        }

        public static void BeginPlaySession()
        {
            _generation++;
            _inFlight = false;
            MapShopStore.ClearTrusted();
            Notify();
        }

        /// <summary>Keeps the session for the next read; reads nothing by itself.</summary>
        public static void HandleAuth(string uid, ClientBackendStatus status, ClientReadSession session)
        {
            uid = uid ?? "";
            _status = status;
            _session = session;
            if (ClientLocalEmulatorSecurity.AllowsLiveReads(ClientJobsRuntime.Settings, status))
                MapShopStore.ClearOverride();
            if (string.IsNullOrEmpty(uid))
            {
                SignOut();
                return;
            }

            if (_uid != uid)
            {
                _generation++;
                _uid = uid;
                _inFlight = false;
                MapShopStore.ClearTrusted();
            }
        }

        public static void SignOut()
        {
            RateLimited = false;
            _generation++;
            _uid = "";
            _inFlight = false;
            _session = null;
            MapShopStore.ClearTrusted();
            Notify();
        }

        /// <summary>Reads the offers once (the Shop page opened, or its "Try again").</summary>
        public static void TryRefresh()
        {
            if (string.IsNullOrEmpty(_uid) || _session == null || _inFlight || !_session.HasInvoker)
                return;

            var gate = ClientConnectionGate.Inspect(_status, true, ClientReadAuthorization.IsApproved(_status));
            if (gate == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            if (gate != ClientCallableFault.None && gate != ClientCallableFault.ServerUnavailable)
                return;
            if (_status.Phase == ClientBackendPhase.Starting)
                return;

            var gen = _generation;
            _inFlight = true;
            if (MapShopStore.Current.Status != MapShopStatus.Ready && MapShopStore.Current.Status != MapShopStatus.Empty)
                MapShopStore.TryApplyTrusted(MapShopSnapshot.Loading());
            Notify();

            _session.ReadAsync(
                ClientCallableCatalog.GetMyAcquisitionOffers,
                _status,
                true,
                ClientValue.ReadRequest(),
                outcome => Complete(gen, outcome));
        }

        static void Complete(int gen, ClientReadOutcome outcome)
        {
            if (gen != _generation)
                return;

            _inFlight = false;
            RateLimited = !outcome.Ok && outcome.Fault == ClientCallableFault.RateLimited;
            if (!outcome.Ok)
            {
                ApplyFault(outcome.Fault);
                Notify();
                return;
            }

            if (!ClientReadParser.TryAcquisitionOffers(outcome.Envelope.Result, out var page)
                || !MapShopStore.TryApplyTrusted(MapShopSnapshot.FromRead(page)))
                MapShopStore.TryApplyTrusted(MapShopSnapshot.Error());
            Notify();
        }

        static void ApplyFault(ClientCallableFault fault)
        {
            if (fault == ClientCallableFault.DuplicateInFlight)
                return;
            if (fault == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            if (fault == ClientCallableFault.ConnectionHold
                || fault == ClientCallableFault.TransportDisabled
                || fault == ClientCallableFault.Unconfigured
                || fault == ClientCallableFault.Refused)
            {
                MapShopStore.ClearTrusted();
                return;
            }

            MapShopStore.TryApplyTrusted(MapShopSnapshot.Error());
        }

        static void Notify()
        {
            var handler = Applied;
            if (handler != null)
                handler();
        }
    }
}
