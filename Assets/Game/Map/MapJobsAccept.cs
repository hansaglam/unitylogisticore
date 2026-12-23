using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using UnityEngine;

namespace LogistiCore.Map
{
    public enum MapJobsAcceptPhase
    {
        Idle = 0,
        Busy = 1,
        Uncertain = 2,
        Failed = 3
    }

    /// <summary>
    /// Explicit acceptContract only. Does not start, claim, or generate offers.
    /// Does not mutate Jobs state from the command result; getMyContracts is the trusted view.
    /// </summary>
    public static class MapJobsAccept
    {
        static ClientCommandSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;
        static string _activeKey = "";
        static string _activeContractId = "";
        static MapJobsAcceptPhase _phase;
        static string _messageKey = "";
        static string _detailsCode = "";
        static bool _awaitingRefresh;

        public static event Action Changed;

        public static string Uid => _uid;
        public static bool InFlight => _inFlight;
        public static MapJobsAcceptPhase Phase => _phase;
        public static string MessageKey => _messageKey;
        public static string DetailsCode => _detailsCode;
        public static string ActiveIdempotencyKey => _activeKey;
        public static string ActiveContractId => _activeContractId;
        public static int InvokeCount => _session != null ? _session.InvokeCount : 0;
        public static bool Unconfirmed => _phase == MapJobsAcceptPhase.Uncertain;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static void ResetForTests()
        {
            Listen();
            Changed = null;
            _session = null;
            _status = default;
            _uid = "";
            _generation++;
            ClearAction();
        }

        static void Listen()
        {
            MapJobsContractsRead.Applied -= OnContractsApplied;
            MapJobsContractsRead.Applied += OnContractsApplied;
        }

        public static void BeginPlaySession()
        {
            _generation++;
            ClearAction();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status, ClientCommandSession session)
        {
            uid = uid ?? "";
            _status = status;
            _session = session;
            if (string.IsNullOrEmpty(uid))
            {
                SignOut();
                return;
            }

            // The reads' own start-up reset clears their listeners and may run after this class's.
            Listen();
            if (_uid != uid)
            {
                _generation++;
                _uid = uid;
                ClearAction();
            }

            Notify();
        }

        public static void SignOut()
        {
            _generation++;
            _uid = "";
            ClearAction();
            Notify();
        }

        public static bool CanShow(MapJobsItem item, MapJobsSnapshot snapshot)
        {
            if (snapshot.Synthetic || snapshot.Status != MapJobsStatus.Ready)
                return false;
            return IsOpenOffer(item);
        }

        /// <summary>
        /// True when the accept button takes a tap: the offer is shown and no accept is on its way. It does not ask
        /// whether a command could be sent: a tap while live commands are held answers with the hold line
        /// (<see cref="TryBegin(string, string)"/>) instead of a grey button that swallows the tap (owner feedback 2).
        /// </summary>
        public static bool CanPress(MapJobsItem item, MapJobsSnapshot snapshot)
        {
            if (!CanShow(item, snapshot))
                return false;
            return !_inFlight && _phase != MapJobsAcceptPhase.Busy && _phase != MapJobsAcceptPhase.Uncertain;
        }

        /// <summary>True when no command can go out now: no command invoker, or the connection gate holds commands.</summary>
        static bool CommandsHeld()
        {
            if (_session == null || !_session.HasInvoker)
                return true;
            var gate = ClientConnectionGate.Inspect(
                _status,
                true,
                ClientCommandAuthorization.IsApproved(_status));
            return gate == ClientCallableFault.ConnectionHold;
        }

        public static bool CanInteract(MapJobsItem item, MapJobsSnapshot snapshot)
        {
            if (!CanShow(item, snapshot))
                return false;
            if (_inFlight || _phase == MapJobsAcceptPhase.Busy || _phase == MapJobsAcceptPhase.Uncertain)
                return false;
            if (string.IsNullOrEmpty(_uid) || _session == null || !_session.HasInvoker)
                return false;
            if (!ClientLocalEmulatorSecurity.TryValidate(ClientJobsRuntime.Settings, out _))
                return false;
            var gate = ClientConnectionGate.Inspect(
                _status,
                true,
                ClientCommandAuthorization.IsApproved(_status));
            return gate == ClientCallableFault.None;
        }

        public static bool TryBegin(string contractId)
        {
            return TryBegin(contractId, "");
        }

        /// <summary>
        /// acceptContract with the route the player picked (İ3/İ4). Only the option's id travels; a v3 offer with
        /// route options and no picked route is refused locally ("choose a route first").
        /// </summary>
        public static bool TryBegin(string contractId, string routeId)
        {
            routeId = routeId ?? "";
            if (_inFlight)
                return false;
            // Görev 8: after ROUTE_NOT_AVAILABLE nothing is sent until the player picks a route again. The button
            // still takes the tap (owner feedback 2: no grey button that swallows it) and says the road changed again.
            if (MapDispatch.AwaitingPick(contractId))
            {
                Fail(MapDispatch.RouteNotAvailable, OpsContent.RouteRoadChanged);
                return false;
            }
            if (string.IsNullOrEmpty(_uid) || _session == null)
            {
                Fail("UNAUTHENTICATED", OpsContent.JobsAcceptUnauthenticated);
                return false;
            }

            if (!ClientLocalEmulatorSecurity.TryValidate(ClientJobsRuntime.Settings, out _))
            {
                Fail("", OpsContent.JobsAcceptUnavailable);
                return false;
            }

            var snapshot = MapJobsStore.Current;
            if (snapshot.Synthetic || snapshot.Status != MapJobsStatus.Ready
                || !snapshot.TryGet(contractId, out var item))
            {
                Fail("CONTRACT_NOT_OFFERED", OpsContent.JobsAcceptNotOffered);
                return false;
            }

            if (item.ContractStatus != MapJobContractStatus.Offered)
            {
                Fail("CONTRACT_NOT_OFFERED", OpsContent.JobsAcceptNotOffered);
                return false;
            }

            if (item.Expired || !IsOpenOffer(item))
            {
                Fail("OFFER_EXPIRED", OpsContent.JobsAcceptExpired);
                return false;
            }

            if (!CanInteract(item, snapshot))
            {
                // Nothing is sent. Held live commands get their own line, not the generic one.
                if (CommandsHeld())
                    Fail("LIVE_HOLD", OpsContent.ErrorLiveHold);
                else
                    Fail("", OpsContent.JobsAcceptUnavailable);
                return false;
            }

            if (!ClientValue.IsSafeContractId(contractId))
            {
                Fail("INVALID_ARGUMENT", OpsContent.JobsAcceptInvalid);
                return false;
            }

            if (item.HasRouteChoice && !item.TryRouteOption(routeId, out _))
            {
                Fail("", OpsContent.RouteChooseFirst);
                return false;
            }

            if (!item.HasRouteChoice)
                routeId = "";
            var key = ClientValue.NewIdempotencyKey();
            var request = ClientValue.CommandRequest(key, ClientValue.AcceptContractPayload(contractId, routeId));
            var gen = _generation;
            _inFlight = true;
            _phase = MapJobsAcceptPhase.Busy;
            _activeKey = key;
            _activeContractId = contractId;
            _messageKey = OpsContent.JobsAcceptBusy;
            _detailsCode = "";
            Notify();
            _session.ExecuteAsync(
                ClientCallableCatalog.AcceptContract,
                _status,
                true,
                request,
                outcome => Complete(gen, contractId, key, outcome));
            return true;
        }

        static void Complete(int gen, string contractId, string key, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            _inFlight = false;
            if (!outcome.Ok)
            {
                if (outcome.Fault == ClientCallableFault.DuplicateInFlight)
                {
                    _inFlight = true;
                    _phase = MapJobsAcceptPhase.Busy;
                    Notify();
                    return;
                }

                if (outcome.Fault == ClientCallableFault.Timeout
                    || outcome.Fault == ClientCallableFault.NetworkUnavailable
                    || (outcome.Fault == ClientCallableFault.ServerUnavailable && !OpsContent.IsAnswer(outcome.DetailsCode)))
                {
                    _phase = MapJobsAcceptPhase.Uncertain;
                    _messageKey = OpsContent.JobsAcceptUncertain;
                    _detailsCode = outcome.DetailsCode;
                    Notify();
                    MapJobsContractsRead.RequestTrustedRefresh();
                    return;
                }

                if (outcome.DetailsCode == MapDispatch.RouteNotAvailable)
                {
                    // An event changed while the player chose: read the options again, say so, send nothing more.
                    Fail(outcome.DetailsCode, OpsContent.RouteRoadChanged);
                    MapDispatch.RouteGone(contractId);
                    return;
                }

                Fail(outcome.DetailsCode, MapDispatch.ErrorKey(outcome.DetailsCode));
                return;
            }

            if (!ClientReadParser.TryAcceptContract(outcome.Envelope.Result, out var accepted)
                || accepted.ContractId != contractId
                || !accepted.IsAccepted)
            {
                Fail("", OpsContent.JobsAcceptUnavailable);
                return;
            }

            _awaitingRefresh = true;
            _phase = MapJobsAcceptPhase.Busy;
            _messageKey = OpsContent.JobsAcceptBusy;
            Notify();
            MapJobsContractsRead.RequestTrustedRefresh();
        }

        static void OnContractsApplied()
        {
            if (_inFlight)
                return;
            if (string.IsNullOrEmpty(_activeContractId))
                return;
            var snapshot = MapJobsStore.Current;
            if (snapshot.TryGet(_activeContractId, out var item)
                && item.ContractStatus == MapJobContractStatus.Accepted)
            {
                _awaitingRefresh = false;
                _phase = MapJobsAcceptPhase.Idle;
                _messageKey = "";
                _detailsCode = "";
                _activeKey = "";
                Notify();
                return;
            }

            if (_awaitingRefresh)
            {
                _awaitingRefresh = false;
                _phase = MapJobsAcceptPhase.Uncertain;
                _messageKey = OpsContent.JobsAcceptUncertain;
                Notify();
                return;
            }

            if (_phase == MapJobsAcceptPhase.Uncertain
                && snapshot.TryGet(_activeContractId, out item)
                && IsOpenOffer(item))
            {
                _phase = MapJobsAcceptPhase.Idle;
                Notify();
            }
        }

        static bool IsOpenOffer(MapJobsItem item)
        {
            if (item.ContractStatus != MapJobContractStatus.Offered || item.Expired)
                return false;
            if (!string.IsNullOrEmpty(item.ExpiresAt)
                && ClientIsoTime.TryParse(item.ExpiresAt, out var utc)
                && DateTime.UtcNow >= utc)
                return false;
            return true;
        }

        static void Fail(string detailsCode, string messageKey)
        {
            _phase = MapJobsAcceptPhase.Failed;
            _detailsCode = detailsCode ?? "";
            _messageKey = messageKey ?? OpsContent.JobsAcceptUnavailable;
            Notify();
        }

        static void ClearAction()
        {
            _inFlight = false;
            _awaitingRefresh = false;
            _activeKey = "";
            _activeContractId = "";
            _phase = MapJobsAcceptPhase.Idle;
            _messageKey = "";
            _detailsCode = "";
        }

        static void Notify()
        {
            var handler = Changed;
            if (handler != null)
                handler();
        }
    }
}
