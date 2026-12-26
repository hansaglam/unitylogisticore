using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using UnityEngine;

namespace LogistiCore.Map
{
    public enum MapDispatchPhase
    {
        Idle = 0,
        Busy = 1,
        Uncertain = 2,
        Failed = 3,
        Done = 4
    }

    public enum MapDispatchAction
    {
        None = 0,
        Accept = 1,
        Start = 2,
        Reroute = 3
    }

    /// <summary>What a command source answered: ok, a backend error code, or no answer (uncertain).</summary>
    public readonly struct MapDispatchResult
    {
        MapDispatchResult(bool ok, bool uncertain, string code)
        {
            Ok = ok;
            Uncertain = uncertain;
            Code = code ?? "";
        }

        public bool Ok { get; }
        public bool Uncertain { get; }

        /// <summary>The backend's <c>details.code</c> (or LIVE_HOLD); empty on success.</summary>
        public string Code { get; }

        public static MapDispatchResult Success() => new MapDispatchResult(true, false, "");
        public static MapDispatchResult Failure(string code) => new MapDispatchResult(false, false, code);
        public static MapDispatchResult NoAnswer() => new MapDispatchResult(false, true, "");
    }

    /// <summary>
    /// Where the job card's commands go: the backend (live: behind LIVE_HOLD until İ9) or the local demo. Every
    /// method sends one intent and answers once; nothing here retries.
    /// </summary>
    public interface IMapDispatchSource
    {
        bool IsDemo { get; }
        void Accept(string contractId, string routeId, Action<MapDispatchResult> done);
        void Start(string contractId, string truckId, string driverId, string trailerId, string routeId, Action<MapDispatchResult> done);
        void Reroute(string deliveryId, string routeId, Action<MapDispatchResult> done);
    }

    /// <summary>
    /// The İ4 job card flow (pick a job → pick a route → truck and driver → depart) and the İ3 reroute during a
    /// delivery. The client sends intents only: the chosen <c>routeId</c> with acceptContract and startDelivery,
    /// and <c>{deliveryId, routeId}</c> with rerouteDelivery. It never computes time, distance or money and never
    /// retries a command: a lost answer is shown as "no answer yet" and the trusted reads are refreshed.
    /// <para>
    /// The route the player taps is kept per contract on the device (<see cref="ChooseRoute"/>) until it is sent.
    /// Without a backend session the opt-in demo (<see cref="MapDispatchDemo"/>) runs the same flow on sample data.
    /// </para>
    /// </summary>
    public static class MapDispatch
    {
        static readonly Dictionary<string, string> Chosen = new Dictionary<string, string>(StringComparer.Ordinal);
        static ClientCommandSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static IMapDispatchSource _testSource;
        static MapDispatchPhase _phase;
        static MapDispatchAction _action;
        static string _target = "";
        static string _messageKey = "";
        static string _code = "";
        // Görev 8: the contract whose pick met ROUTE_NOT_AVAILABLE; nothing is sent for it until the player picks again.
        static string _repick = "";
        // The contract a live command was answered for, held until getMyContracts shows the result (a double tap
        // while the card still shows the old state sends nothing).
        static string _held = "";

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static void ResetForTests()
        {
            Changed = null;
            _session = null;
            _status = default;
            _uid = "";
            _testSource = null;
            _generation++;
            Chosen.Clear();
            ClearAction();
            _repick = "";
            _held = "";
            TrustedReadRequests = 0;
            MapDispatchDemo.End();
            MapJobsDeparture.ResetForTests();
        }

        public static MapDispatchPhase Phase => _phase;
        public static MapDispatchAction Action => _action;

        /// <summary>The contract (accept, start) or delivery (reroute) of the last command.</summary>
        public static string Target => _target;
        public static string MessageKey => _messageKey;
        public static string Code => _code;
        public static bool Busy => _phase == MapDispatchPhase.Busy;

        /// <summary>How many times a command's answer asked the trusted reads to read again (tests count it).</summary>
        internal static int TrustedReadRequests { get; private set; }

        /// <summary>getMyContracts was applied: the card decides from the trusted jobs again.</summary>
        internal static void TrustedJobsApplied()
        {
            MapJobsContractsRead.Applied -= TrustedJobsApplied;
            _held = "";
        }

        /// <summary>
        /// True while <paramref name="contractId"/>'s pick met ROUTE_NOT_AVAILABLE and the player has not picked a
        /// route again: accept and depart send nothing.
        /// </summary>
        public static bool AwaitingPick(string contractId)
        {
            return _repick.Length > 0 && _repick == contractId;
        }

        /// <summary>The backend's answer when the picked route's road changed while the player chose.</summary>
        internal const string RouteNotAvailable = "ROUTE_NOT_AVAILABLE";

        /// <summary>
        /// The live accept (<see cref="MapJobsAccept"/>) met ROUTE_NOT_AVAILABLE: the contracts, deliveries and road
        /// events are read again and nothing is sent for <paramref name="contractId"/> until the player picks again.
        /// </summary>
        internal static void RouteGone(string contractId)
        {
            _repick = contractId ?? "";
            ReadAgain();
            Notify();
        }

        /// <summary>The trusted reads decide what the card shows next; the command result is never applied by hand.</summary>
        static void ReadAgain()
        {
            TrustedReadRequests++;
            MapJobsContractsRead.RequestTrustedRefresh();
            MapRoadDeliveriesRead.RequestTrustedRefresh();
            // The truck and driver that left (or that another job took) show as out in the fleet and in the picker.
            MapFleetStateRead.RequestTrustedRefresh();
            MapRoadEventsRead.RequestRefresh();
        }

        /// <summary>
        /// A tap on accept or depart while <paramref name="contractId"/> waits for a new pick sends nothing and says the
        /// road changed again (owner feedback 2: the button takes the tap rather than greying out and swallowing it).
        /// </summary>
        static bool RepeatRoadChanged(MapDispatchAction action, string contractId)
        {
            if (Busy || !AwaitingPick(contractId))
                return false;
            Fail(action, contractId, RouteNotAvailable, OpsContent.RouteRoadChanged);
            return true;
        }

        /// <summary>True while a command for <paramref name="contractId"/> waits for the trusted read or a new pick.</summary>
        static bool Holding(string contractId)
        {
            return AwaitingPick(contractId) || (_held.Length > 0 && _held == contractId);
        }

        /// <summary>True while the opt-in demo runs: the card reads and commands go to sample data.</summary>
        public static bool Demo => MapDispatchDemo.Active;

        /// <summary>The source commands go to now (a test seam can replace it).</summary>
        public static IMapDispatchSource Source
        {
            get
            {
                if (_testSource != null)
                    return _testSource;
                if (MapDispatchDemo.Active)
                    return MapDispatchDemo.Source;
                return LiveSource.Instance;
            }
        }

        internal static void UseSourceForTests(IMapDispatchSource source)
        {
            _testSource = source;
        }

        /// <summary>The jobs the card shows: the trusted store, or the demo's sample jobs.</summary>
        public static MapJobsSnapshot Jobs => MapDispatchDemo.Active ? MapDispatchDemo.Jobs : MapJobsStore.Current;

        /// <summary>The running deliveries the card shows: the trusted store, or the demo's.</summary>
        public static MapRoadDeliverySnapshot Road => MapDispatchDemo.Active ? MapDispatchDemo.Road : MapRoadDeliveryStore.Current;

        /// <summary>How many trucks drive now, as <see cref="Road"/> says.</summary>
        internal static int TrucksOnRoad
        {
            get
            {
                var items = Road.Items;
                var count = 0;
                for (var i = 0; items != null && i < items.Length; i++)
                {
                    if (items[i].Lifecycle == MapRoadLifecycle.Active)
                        count++;
                }

                return count;
            }
        }

        /// <summary>The fleet the equipment rows join: the trusted store, or the demo's trucks and drivers.</summary>
        public static MapFleetSnapshot Fleet => MapDispatchDemo.Active ? MapDispatchDemo.Fleet : MapFleetStore.Current;

        public static void BeginPlaySession()
        {
            _generation++;
            Chosen.Clear();
            ClearAction();
            _repick = "";
            _held = "";
            MapDispatchDemo.End();
            MapJobsEquipmentSelection.ForgetPreferred();
            MapJobsDeparture.Forget();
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

            if (_uid != uid)
            {
                _generation++;
                _uid = uid;
                Chosen.Clear();
                ClearAction();
                ForgetHolds();
            }

            // A real session replaces the demo: the card shows the backend's jobs again.
            if (MapDispatchDemo.Active)
                MapDispatchDemo.End();
            Notify();
        }

        public static void SignOut()
        {
            _generation++;
            _uid = "";
            _session = null;
            Chosen.Clear();
            ClearAction();
            ForgetHolds();
            Notify();
        }

        /// <summary>Another player, or none: no contract waits for a new pick or for the trusted read.</summary>
        static void ForgetHolds()
        {
            _repick = "";
            _held = "";
            MapJobsContractsRead.Applied -= TrustedJobsApplied;
            MapJobsEquipmentSelection.ForgetPreferred();
            MapJobsDeparture.Forget();
        }

        /// <summary>
        /// Why an accepted job cannot leave yet: no free truck or driver for it (the backend listed none), else that
        /// the player still has to pick them.
        /// </summary>
        public static string NeedEquipmentKey(MapJobsItem item)
        {
            if (item.EligiblePresent && !item.HasEligible(MapFleetKind.Truck))
                return OpsContent.JobsNoFreeTruck;
            if (item.EligiblePresent && !item.HasEligible(MapFleetKind.Driver))
                return OpsContent.JobsNoFreeDriver;
            return OpsContent.RouteNeedEquipment;
        }

        /// <summary>Remembers the player's route for a contract; only an id the contract offers is kept.</summary>
        public static bool ChooseRoute(string contractId, string routeId)
        {
            if (Busy || !Jobs.TryGet(contractId, out var item) || !item.TryRouteOption(routeId, out _))
                return false;
            if (item.ContractStatus != MapJobContractStatus.Offered && item.ContractStatus != MapJobContractStatus.Accepted)
                return false;
            Chosen[contractId] = routeId;
            if (_repick == contractId)
                _repick = "";
            if (_phase == MapDispatchPhase.Failed && _target == contractId)
                ClearAction();
            Notify();
            return true;
        }

        /// <summary>
        /// The route the card shows as picked: the player's tap, else the one the backend recorded at accept, else
        /// the preselected route (<see cref="PreselectedIndex"/>: the shortest, or a single-route offer's only route);
        /// empty only for a contract without route options.
        /// </summary>
        public static string ChosenRoute(MapJobsItem item)
        {
            if (Chosen.TryGetValue(item.ContractId, out var routeId) && item.TryRouteOption(routeId, out _))
                return routeId;
            if (item.ContractStatus != MapJobContractStatus.Offered && item.TryRouteOption(item.SelectedRouteId, out _))
                return item.SelectedRouteId;
            var preselected = PreselectedIndex(item);
            return preselected >= 0 ? item.RouteOptions[preselected].RouteId : "";
        }

        /// <summary>
        /// Owner decision (2nd İ4 test): a job opens with the shortest route picked, so one orange line shows from
        /// the start. The backend's own kind decides which option is the shortest (<see cref="MapRouteKind.Shortest"/>);
        /// without that kind the backend's first option (its default, the shortest in İ3 order) is taken. A
        /// single-route offer (İ6) has its one route. −1 without route options. Nothing is computed.
        /// </summary>
        public static int PreselectedIndex(MapJobsItem item)
        {
            var options = item.RouteOptions;
            for (var i = 0; i < options.Length; i++)
            {
                if (options[i].Kind == MapRouteKind.Shortest && options[i].IsValid)
                    return i;
            }

            for (var i = 0; i < options.Length; i++)
            {
                if (options[i].IsValid)
                    return i;
            }

            return -1;
        }

        /// <summary>Index of the picked option in <c>item.RouteOptions</c>, or −1.</summary>
        public static int ChosenIndex(MapJobsItem item)
        {
            var routeId = ChosenRoute(item);
            for (var i = 0; i < item.RouteOptions.Length && routeId.Length > 0; i++)
            {
                if (item.RouteOptions[i].RouteId == routeId)
                    return i;
            }

            return -1;
        }

        /// <summary>An offer can be accepted once a route is picked (a v3/v4 offer; a single route is picked already) or at once (an older one).</summary>
        public static bool RouteReady(MapJobsItem item)
        {
            return !item.HasRouteChoice || ChosenRoute(item).Length > 0;
        }

        /// <summary>
        /// The demo accept (live accepts go through <see cref="MapJobsAccept"/> with the same route id). Returns
        /// true when the intent was sent.
        /// </summary>
        public static bool TryAccept(string contractId)
        {
            if (RepeatRoadChanged(MapDispatchAction.Accept, contractId))
                return false;
            if (Busy || Holding(contractId) || !Jobs.TryGet(contractId, out var item) || item.ContractStatus != MapJobContractStatus.Offered || item.Expired)
                return false;
            if (!RouteReady(item))
            {
                Fail(MapDispatchAction.Accept, contractId, "", OpsContent.RouteChooseFirst);
                return false;
            }

            var routeId = item.HasRouteChoice ? ChosenRoute(item) : "";
            Begin(MapDispatchAction.Accept, contractId);
            var gen = _generation;
            Source.Accept(contractId, routeId, result => Complete(gen, MapDispatchAction.Accept, contractId, result));
            return true;
        }

        /// <summary>True when the selected accepted contract has a picked truck and driver (and trailer when needed).</summary>
        public static bool EquipmentReady(MapJobsItem item)
        {
            if (MapJobsEquipmentSelection.ContractId != item.ContractId)
                return false;
            if (string.IsNullOrEmpty(MapJobsEquipmentSelection.TruckId) || string.IsNullOrEmpty(MapJobsEquipmentSelection.DriverId))
                return false;
            return !item.RequiresTrailer || !string.IsNullOrEmpty(MapJobsEquipmentSelection.TrailerId);
        }

        public static bool CanStart(MapJobsItem item)
        {
            return !Busy
                && !Holding(item.ContractId)
                && item.ContractStatus == MapJobContractStatus.Accepted
                && !item.Expired
                && item.DeliveryStatus != MapJobDeliveryStatus.Active
                && RouteReady(item)
                && EquipmentReady(item);
        }

        /// <summary>
        /// Sends startDelivery for the accepted contract with the picked equipment and the picked route id (only the
        /// id). Returns true when the intent was sent.
        /// </summary>
        public static bool TryStart(string contractId)
        {
            if (RepeatRoadChanged(MapDispatchAction.Start, contractId))
                return false;
            if (Busy || Holding(contractId) || !Jobs.TryGet(contractId, out var item))
                return false;
            if (!RouteReady(item))
            {
                Fail(MapDispatchAction.Start, contractId, "", OpsContent.RouteChooseFirst);
                return false;
            }

            if (!EquipmentReady(item))
            {
                Fail(MapDispatchAction.Start, contractId, "", NeedEquipmentKey(item));
                return false;
            }

            if (!CanStart(item))
                return false;
            var routeId = item.HasRouteChoice ? ChosenRoute(item) : "";
            var truck = MapJobsEquipmentSelection.TruckId;
            var driver = MapJobsEquipmentSelection.DriverId;
            var trailer = item.RequiresTrailer ? MapJobsEquipmentSelection.TrailerId : "";
            Begin(MapDispatchAction.Start, contractId);
            var gen = _generation;
            Source.Start(contractId, truck, driver, trailer, routeId, result =>
            {
                if (result.Ok && gen == _generation)
                    MapJobsEquipmentSelection.Left(truck, driver);
                Complete(gen, MapDispatchAction.Start, contractId, result);
            });
            return true;
        }

        public static bool CanReroute(MapRoadDeliveryItem delivery)
        {
            return !Busy && delivery.Lifecycle == MapRoadLifecycle.Active && !delivery.ArrivalReady && delivery.Plan.CanReroute;
        }

        /// <summary>
        /// Sends rerouteDelivery {deliveryId, routeId} for one of the delivery's <c>plan.rerouteOptions</c>. Returns
        /// true when the intent was sent. Never retried: errors come back as errors.route_not_available or
        /// errors.reroute_limit_reached.
        /// </summary>
        public static bool TryReroute(string deliveryId, string routeId)
        {
            if (Busy || !Road.TryGet(deliveryId, out var delivery) || delivery.Lifecycle != MapRoadLifecycle.Active)
                return false;
            if (delivery.Plan.RerouteLimitReached)
            {
                Fail(MapDispatchAction.Reroute, deliveryId, "REROUTE_LIMIT_REACHED", OpsContent.ErrorRerouteLimitReached);
                return false;
            }

            if (!delivery.Plan.TryReroute(routeId, out _) || !CanReroute(delivery))
            {
                Fail(MapDispatchAction.Reroute, deliveryId, "ROUTE_NOT_AVAILABLE", OpsContent.ErrorRouteNotAvailable);
                return false;
            }

            Begin(MapDispatchAction.Reroute, deliveryId);
            var gen = _generation;
            Source.Reroute(deliveryId, routeId, result => Complete(gen, MapDispatchAction.Reroute, deliveryId, result));
            return true;
        }

        /// <summary>The message the card shows for <paramref name="target"/> (empty when the last command was for another row).</summary>
        public static string MessageFor(string target)
        {
            return !string.IsNullOrEmpty(target) && target == _target ? _messageKey : "";
        }

        /// <summary>
        /// A note on the card for <paramref name="target"/> (a step tab whose part is not open yet). Nothing is
        /// sent; a command on its way keeps its own message.
        /// </summary>
        public static void ShowHint(string target, string key)
        {
            if (Busy || _phase == MapDispatchPhase.Uncertain || string.IsNullOrEmpty(target) || string.IsNullOrEmpty(key))
                return;
            Fail(MapDispatchAction.None, target, "", key);
        }

        /// <summary>Clears a finished message (Done or Failed); a busy or uncertain command stays.</summary>
        public static void Dismiss()
        {
            if (_phase == MapDispatchPhase.Done || _phase == MapDispatchPhase.Failed)
            {
                ClearAction();
                Notify();
            }
        }

        static void Begin(MapDispatchAction action, string target)
        {
            _phase = MapDispatchPhase.Busy;
            _action = action;
            _target = target ?? "";
            _code = "";
            _messageKey = OpsContent.RouteSending;
            Notify();
        }

        static void Complete(int gen, MapDispatchAction action, string target, MapDispatchResult result)
        {
            if (gen != _generation)
                return;
            _action = action;
            _target = target ?? "";
            if (result.Ok)
            {
                _phase = MapDispatchPhase.Done;
                _code = "";
                _messageKey = action == MapDispatchAction.Start
                    ? OpsContent.RouteDeparted
                    : action == MapDispatchAction.Reroute ? OpsContent.RouteRerouted : "";
                if (action != MapDispatchAction.Reroute)
                    Chosen.Remove(target ?? "");
                if (action == MapDispatchAction.Start)
                    MapJobsEquipmentSelection.Clear();
                PlayCue(UiSoundCueFor(true));
            }
            else if (result.Uncertain)
            {
                _phase = MapDispatchPhase.Uncertain;
                _code = "";
                _messageKey = OpsContent.RouteUncertain;
            }
            else
            {
                _phase = MapDispatchPhase.Failed;
                _code = result.Code;
                _messageKey = ErrorKey(result.Code);
                // Görev 8: an event changed while the player chose. The contracts and road events are read again,
                // the card says the options are updated, and nothing is sent until the player picks again.
                if (result.Code == RouteNotAvailable && (action == MapDispatchAction.Accept || action == MapDispatchAction.Start))
                {
                    _messageKey = OpsContent.RouteRoadChanged;
                    _repick = target ?? "";
                }

                PlayCue(UiSoundCueFor(false));
            }

            if (!Source.IsDemo)
            {
                // The trusted reads decide what the card shows next; the command result is never applied by hand.
                if (result.Ok && (action == MapDispatchAction.Accept || action == MapDispatchAction.Start))
                {
                    _held = target ?? "";
                    MapJobsContractsRead.Applied -= TrustedJobsApplied;
                    MapJobsContractsRead.Applied += TrustedJobsApplied;
                }

                ReadAgain();
            }

            Notify();
        }

        /// <summary>The errors.* copy for a command's details code (İ3 adds route_not_available and reroute_limit_reached).</summary>
        public static string ErrorKey(string code)
        {
            switch (code)
            {
                case "ROUTE_NOT_AVAILABLE":
                    return OpsContent.ErrorRouteNotAvailable;
                case "REROUTE_LIMIT_REACHED":
                    return OpsContent.ErrorRerouteLimitReached;
                default:
                    return OpsContent.CommandErrorKey(code);
            }
        }

        static void Fail(MapDispatchAction action, string target, string code, string key)
        {
            _phase = MapDispatchPhase.Failed;
            _action = action;
            _target = target ?? "";
            _code = code ?? "";
            _messageKey = key ?? "";
            Notify();
        }

        static void ClearAction()
        {
            _phase = MapDispatchPhase.Idle;
            _action = MapDispatchAction.None;
            _target = "";
            _messageKey = "";
            _code = "";
        }

        static LogistiCore.UI.UiSoundCue UiSoundCueFor(bool ok)
        {
            return ok ? LogistiCore.UI.UiSoundCue.Select : LogistiCore.UI.UiSoundCue.Error;
        }

        /// <summary>One chrome cue per answer, through the screen's one chrome voice (no stacking).</summary>
        static void PlayCue(LogistiCore.UI.UiSoundCue cue)
        {
            if (ReferenceEquals(SoundAnchor, null) || SoundAnchor == null || !Application.isPlaying)
                return;
            LogistiCore.UI.UiSoundPlayer.Play(SoundAnchor, cue);
        }

        /// <summary>A component on the map canvas; the job card sets it so answers play on the screen's sound player.</summary>
        internal static Component SoundAnchor { get; set; }

        static void Notify()
        {
            Changed?.Invoke();
        }

        /// <summary>
        /// The backend source: one ClientCommandSession call per intent, behind the same gates as acceptContract.
        /// While live commands are off the Functions adapter answers LIVE_HOLD, shown as the hold copy.
        /// </summary>
        sealed class LiveSource : IMapDispatchSource
        {
            public static readonly LiveSource Instance = new LiveSource();

            public bool IsDemo => false;

            public void Accept(string contractId, string routeId, Action<MapDispatchResult> done)
            {
                Send(
                    ClientCallableCatalog.AcceptContract,
                    ClientValue.AcceptContractPayload(contractId, routeId),
                    raw => ClientReadParser.TryAcceptContract(raw, out var accepted) && accepted.ContractId == contractId,
                    done);
            }

            public void Start(string contractId, string truckId, string driverId, string trailerId, string routeId, Action<MapDispatchResult> done)
            {
                Send(
                    ClientCallableCatalog.StartDelivery,
                    ClientValue.StartDeliveryPayload(contractId, truckId, driverId, trailerId, routeId),
                    raw => ClientRouteChoiceParser.TryStartDelivery(raw, out var started) && started.ContractId == contractId,
                    done);
            }

            public void Reroute(string deliveryId, string routeId, Action<MapDispatchResult> done)
            {
                Send(
                    ClientCallableCatalog.RerouteDelivery,
                    ClientValue.ReroutePayload(deliveryId, routeId),
                    raw => ClientRouteChoiceParser.TryReroute(raw, out var rerouted) && rerouted.DeliveryId == deliveryId,
                    done);
            }

            static void Send(string callable, Dictionary<string, object> payload, Func<object, bool> check, Action<MapDispatchResult> done)
            {
                if (_session == null || string.IsNullOrEmpty(_uid))
                {
                    done(MapDispatchResult.Failure("UNAUTHENTICATED"));
                    return;
                }

                var request = ClientValue.CommandRequest(ClientValue.NewIdempotencyKey(), payload);
                _session.ExecuteAsync(callable, _status, true, request, outcome =>
                {
                    if (outcome.Ok)
                    {
                        done(check(outcome.Envelope.Result) ? MapDispatchResult.Success() : MapDispatchResult.Failure(""));
                        return;
                    }

                    done(Map(outcome));
                });
            }

            static MapDispatchResult Map(ClientCommandOutcome outcome)
            {
                if (outcome.Fault == ClientCallableFault.ConnectionHold || outcome.DetailsCode == "LIVE_HOLD")
                    return MapDispatchResult.Failure("LIVE_HOLD");
                if (outcome.Fault == ClientCallableFault.Timeout
                    || outcome.Fault == ClientCallableFault.NetworkUnavailable
                    // The server's own word ("that truck is on another job") is an answer; only silence is uncertain.
                    || (outcome.Fault == ClientCallableFault.ServerUnavailable && !OpsContent.IsAnswer(outcome.DetailsCode)))
                    return MapDispatchResult.NoAnswer();
                return MapDispatchResult.Failure(outcome.DetailsCode);
            }
        }
    }
}
