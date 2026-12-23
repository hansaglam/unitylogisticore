using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Auth-gated getMyFacilityState → MapWarehouseStore. In v2 the player's warehouse is the facility: the backend's
    /// warehouse bonus reads <c>facilityCityId</c> (warehouseBonus.ts), so the map shows that city as the owned
    /// warehouse (city panel line, label priority). Nothing is computed here; a facility that is not ready is "no
    /// warehouse". One read per sign-in; a failed read is read again on the next <see cref="TryRefresh"/>.
    /// </summary>
    public static class MapFacilityWarehouseRead
    {
        /// <summary>Id of the single owned row built from the facility (not a getMyWarehouseState id).</summary>
        public const string FacilityWarehouseId = "facility";

        static ClientFacilityReadSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;
        static bool _settled;
        static bool _queued;

        /// <summary>The last facility state the server sent this player, from this read or the Facility's own; null while none is in.</summary>
        internal static ClientFacilityState State { get; private set; }

        /// <summary>The demo facility as its screen last showed it; null before it was opened.</summary>
        internal static ClientFacilityState DemoState { get; private set; }

        /// <summary>Grows whenever the player or the play session changes.</summary>
        internal static int Generation => _generation;

        /// <summary>
        /// The Facility screen reads the same state after every build: its answer is taken here too, so the map knows a
        /// new ramp without a read of its own. An answer for an earlier player is dropped.
        /// </summary>
        internal static void Take(ClientFacilityReadOutcome outcome, bool demo, int generation)
        {
            if (!outcome.Ok || outcome.State == null || generation != _generation)
                return;
            if (demo)
            {
                DemoState = outcome.State;
                return;
            }

            if (_uid.Length == 0 || _inFlight)
                return;
            State = outcome.State;
            MapWarehouseStore.TryApplyTrusted(FromFacility(outcome.State));
            _settled = true;
            Notify();
        }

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
            DemoState = null;
            _session = null;
            _status = default;
            _uid = "";
            _generation++;
            _inFlight = false;
            _settled = false;
            _queued = false;
            State = null;
            MapWarehouseStore.ClearTrusted();
        }

        /// <summary>Test seam: the session (and its invoker) the next sign-in reads with.</summary>
        internal static void UseSessionForTests(ClientFacilityReadSession session)
        {
            _session = session;
        }

        public static void BeginPlaySession()
        {
            _generation++;
            _inFlight = false;
            _settled = false;
            _queued = false;
            State = null;
            MapWarehouseStore.ClearTrusted();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status)
        {
            uid = uid ?? "";
            _status = status;
            if (ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, status))
                MapWarehouseStore.ClearOverride();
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
                State = null;
                MapWarehouseStore.ClearTrusted();
            }

            if (_session == null)
            {
                _session = new ClientFacilityReadSession();
                _session.SetAsyncInvoker(ClientFacilityFunctionsInvoker.Read);
            }

            TryLoad(_settled && MapWarehouseStore.Current.Status == MapWarehouseStatus.Error);
        }

        public static void SignOut()
        {
            _generation++;
            _uid = "";
            _settled = false;
            _inFlight = false;
            _queued = false;
            State = null;
            MapWarehouseStore.ClearTrusted();
            Notify();
        }

        public static void TryRefresh()
        {
            TryLoad(MapWarehouseStore.Current.Status == MapWarehouseStatus.Error);
        }

        /// <summary>
        /// One read after the backend changed the facility (first setup provisioned it): a settled read, Empty
        /// included, is read again (<see cref="TryRefresh"/> only retries an Error). A read on its way is followed by
        /// one more.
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

        /// <summary>
        /// Pure: the warehouse snapshot the facility state stands for. A ready facility in a known city is one owned
        /// operational row in that city (its catalog id as the row name, like getMyWarehouseState rows); otherwise none.
        /// </summary>
        public static MapWarehouseSnapshot FromFacility(ClientFacilityState state)
        {
            if (state == null || !state.HasCompany || !state.FacilityReady || !MapCities.TryGet(state.FacilityCityId, out _))
                return new MapWarehouseSnapshot(MapWarehouseStatus.Empty, null, "", false);
            var item = new MapWarehouseItem(
                FacilityWarehouseId,
                state.CatalogVersion,
                "",
                state.FacilityCityId,
                MapWarehouseSiteStatus.Operational,
                0,
                "",
                "",
                "",
                true,
                loadingDocks: state.Capacity.LoadingDocks,
                coldRoom: state.Capacity.ColdRoom);
            return new MapWarehouseSnapshot(MapWarehouseStatus.Ready, new[] { item }, "", false);
        }

        static void TryLoad(bool retryError)
        {
            if (string.IsNullOrEmpty(_uid) || _session == null || !_session.HasInvoker)
                return;
            if (_inFlight || (_settled && !retryError))
                return;
            if (_status.Phase == ClientBackendPhase.Starting)
                return;
            var gate = ClientConnectionGate.Inspect(_status, true, ClientReadAuthorization.IsApproved(_status));
            if (gate == ClientCallableFault.ConnectionHold
                || gate == ClientCallableFault.Unconfigured
                || gate == ClientCallableFault.Refused)
                return;
            if (gate == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            if (gate != ClientCallableFault.None)
                return;

            var gen = _generation;
            _inFlight = true;
            MapWarehouseStore.TryApplyTrusted(MapWarehouseSnapshot.Loading());
            _session.ReadAsync(_status, true, outcome => Complete(gen, outcome));
        }

        static void Complete(int gen, ClientFacilityReadOutcome outcome)
        {
            _inFlight = false;
            if (_queued && gen == _generation)
            {
                // Asked again while this read was on its way: its answer may predate the change; read once more.
                _queued = false;
                _settled = false;
                TryLoad(true);
                return;
            }

            if (gen != _generation)
            {
                // A read for an earlier user or play session: drop it and read for the current one, if any.
                TryLoad(false);
                return;
            }

            if (outcome.Fault == ClientCallableFault.DuplicateInFlight)
                return;
            if (outcome.Ok)
            {
                State = outcome.State;
                MapWarehouseStore.TryApplyTrusted(FromFacility(outcome.State));
                _settled = true;
                Notify();
                return;
            }

            switch (outcome.Fault)
            {
                case ClientCallableFault.ConnectionHold:
                case ClientCallableFault.TransportDisabled:
                case ClientCallableFault.Unconfigured:
                case ClientCallableFault.Refused:
                    if (!_settled)
                        MapWarehouseStore.ClearTrusted();
                    break;
                case ClientCallableFault.MissingAuth:
                    SignOut();
                    return;
                default:
                    MapWarehouseStore.TryApplyTrusted(MapWarehouseSnapshot.Error());
                    _settled = true;
                    break;
            }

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
