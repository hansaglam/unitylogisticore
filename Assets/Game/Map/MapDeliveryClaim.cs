using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Collecting a delivery's reward: which deliveries the backend says have arrived (<c>arrivalReady</c>) and the one
    /// claimDeliveryReward on its way. The map strip, the Jobs row and detail, the truck card and the tab bar's mark all
    /// read this. One tap sends one command with only the <c>deliveryId</c>; nothing is ever sent again by itself.
    /// <para>
    /// A lost answer shows no reward: getMyDeliveries is read once and decides. Completed there, the result opens from
    /// that read; still waiting, the button comes back and the player's next tap for the delivery carries the same
    /// idempotency key, so it can never pay twice. The client declares no arrival: when a countdown ends the deliveries
    /// are read once more.
    /// </para>
    /// </summary>
    public static class MapDeliveryClaim
    {
        static readonly MapRoadDeliveryItem[] None = new MapRoadDeliveryItem[0];
        static readonly HashSet<string> Claimed = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> Asked = new HashSet<string>(StringComparer.Ordinal);
        // The key of an attempt whose answer never came, kept for the player's next tap on the same delivery.
        static readonly Dictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>The server's clock is only estimated between reads: ask a moment after the countdown's end.</summary>
        static readonly TimeSpan ArrivalGrace = TimeSpan.FromSeconds(1.5);

        static ClientCommandSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static MapRoadDeliveryItem[] _arrived = None;
        static MapRoadDeliveryItem _target;
        static bool _busy;
        static bool _checking;
        static string _messageFor = "";
        static string _messageKey = "";

        /// <summary>Something the buttons show changed.</summary>
        public static event Action Changed;

        /// <summary>The backend confirmed a claim: its result, for the result card.</summary>
        public static event Action<MapDeliveryResult> Completed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static void ResetForTests()
        {
            Changed = null;
            Completed = null;
            _session = null;
            _status = default;
            _uid = "";
            Commands = 0;
            Forget();
        }

        /// <summary>Grows with every change, so a view can compare it each frame without allocating.</summary>
        public static int Version { get; private set; }

        /// <summary>Real claim commands handed to the session (tests count them; the demo adds none).</summary>
        internal static int Commands { get; private set; }

        /// <summary>The deliveries whose reward waits, in the backend's order.</summary>
        public static MapRoadDeliveryItem[] Arrived => _arrived;
        public static int Count => _arrived.Length;
        public static bool Busy => _busy;

        public static bool IsArrived(string deliveryId)
        {
            return TryArrived(deliveryId, out _);
        }

        public static bool IsBusy(string deliveryId)
        {
            return _busy && _target.DeliveryId == deliveryId;
        }

        /// <summary>Why the last try for this delivery gave nothing; empty otherwise.</summary>
        public static string MessageFor(string deliveryId)
        {
            return !string.IsNullOrEmpty(deliveryId) && _messageFor == deliveryId ? _messageKey : "";
        }

        /// <summary>The button's text: "Collect reward", "Sending…", or "Checking…" while the deliveries decide a lost answer.</summary>
        public static string ButtonKey(string deliveryId)
        {
            return !IsBusy(deliveryId) ? OpsContent.ClaimCollect : _checking ? OpsContent.ClaimChecking : OpsContent.RouteSending;
        }

        public static void BeginPlaySession()
        {
            Forget();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status, ClientCommandSession session)
        {
            uid = uid ?? "";
            if (uid.Length == 0)
            {
                SignOut();
                return;
            }

            _status = status;
            _session = session;
            if (_uid == uid)
                return;
            if (_uid.Length > 0)
                MapArrivalNotices.Forget();
            _uid = uid;
            Forget();
            RoadApplied();
        }

        public static void SignOut()
        {
            // At a start nobody is signed in yet, and the last plan is still theirs.
            if (_uid.Length > 0)
                MapArrivalNotices.Forget();
            _uid = "";
            _session = null;
            Forget();
            Notify();
        }

        static void Forget()
        {
            _generation++;
            _arrived = None;
            _target = default;
            _busy = false;
            _checking = false;
            _messageFor = "";
            _messageKey = "";
            Claimed.Clear();
            Asked.Clear();
            Keys.Clear();
        }

        /// <summary>
        /// The deliveries were read (or the demo moved): the waiting rewards are listed again. A read on its way or a
        /// failed one keeps the last list, so the buttons do not blink.
        /// </summary>
        internal static void RoadApplied()
        {
            var road = MapDispatch.Road;
            if (road.Status == MapRoadDeliveryStatus.Ready || road.Status == MapRoadDeliveryStatus.Empty)
                _arrived = Find(road);
            else if (road.Status == MapRoadDeliveryStatus.Unconfigured)
                _arrived = None;
            if (_checking && !MapRoadDeliveriesRead.InFlight)
                Decide();
            Notify();
        }

        static MapRoadDeliveryItem[] Find(MapRoadDeliverySnapshot road)
        {
            // An editor fixture is only a picture: nothing can be collected from it.
            if (road.Synthetic && !MapDispatch.Demo)
                return None;
            var count = 0;
            for (var i = 0; i < road.Items.Length; i++)
            {
                if (Waits(road.Items[i]))
                    count++;
            }

            if (count == 0)
                return None;
            var list = new MapRoadDeliveryItem[count];
            count = 0;
            for (var i = 0; i < road.Items.Length; i++)
            {
                if (Waits(road.Items[i]))
                    list[count++] = road.Items[i];
            }

            return list;
        }

        static bool Waits(MapRoadDeliveryItem item)
        {
            return item.Lifecycle == MapRoadLifecycle.Active && item.ArrivalReady && !Claimed.Contains(item.DeliveryId);
        }

        static bool TryArrived(string deliveryId, out MapRoadDeliveryItem item)
        {
            for (var i = 0; i < _arrived.Length; i++)
            {
                if (_arrived[i].DeliveryId == deliveryId)
                {
                    item = _arrived[i];
                    return true;
                }
            }

            item = default;
            return false;
        }

        /// <summary>
        /// Once a second from the map: plays the demo's clock, and reads the deliveries once when a countdown has ended
        /// but the last read did not say "arrived" yet.
        /// </summary>
        internal static void Poll()
        {
            if (MapDispatch.Demo)
            {
                MapDispatchDemo.Advance();
                return;
            }

            if (_uid.Length == 0)
                return;
            var ask = false;
            var items = MapRoadDeliveryStore.Current.Items;
            for (var i = 0; items != null && i < items.Length; i++)
            {
                if (items[i].ArrivalReady || items[i].Lifecycle != MapRoadLifecycle.Active
                    || !MapCountdownCopy.TryUtc(items[i].ExpectedArrivalAt, out var arrival)
                    || ClientServerClock.UtcNow < arrival + ArrivalGrace)
                    continue;
                // A delay moves the arrival: the new time is asked for once too.
                ask |= Asked.Add(items[i].DeliveryId + "|" + items[i].ExpectedArrivalAt);
            }

            if (ask)
                MapRoadDeliveriesRead.RequestTrustedRefresh();
        }

        /// <summary>The player's tap. True when the one command went out.</summary>
        public static bool TryClaim(string deliveryId)
        {
            if (_busy || !TryArrived(deliveryId, out var item))
                return false;
            _messageFor = "";
            _messageKey = "";
            if (MapDispatch.Demo)
            {
                if (!MapDispatchDemo.TryClaim(deliveryId, out var sample))
                    return false;
                Completed?.Invoke(sample);
                Notify();
                return true;
            }

            if (_session == null)
                return false;
            if (!Keys.TryGetValue(deliveryId, out var key))
                Keys[deliveryId] = key = ClientValue.NewIdempotencyKey();
            _target = item;
            _busy = true;
            _checking = false;
            Notify();
            var gen = _generation;
            Commands++;
            _session.ExecuteAsync(
                ClientCallableCatalog.ClaimDeliveryReward,
                _status,
                _uid.Length > 0,
                ClientValue.CommandRequest(key, ClientValue.ClaimDeliveryPayload(deliveryId)),
                outcome => Answer(gen, outcome));
            return true;
        }

        static void Answer(int gen, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            var id = _target.DeliveryId;
            if (outcome.Ok && ClientDeliveryClaimParser.TryParse(outcome.Envelope.Result, out var claim) && claim.DeliveryId == id)
            {
                MapDispatch.Jobs.TryGet(_target.ContractId, out var job);
                Finish(ClientStoreBridge.Claim(_target, job.CargoId, job.ColdChain, claim));
                return;
            }

            // Refused before it left the device: nothing to look up.
            if (!outcome.Ok && NotSent(outcome.Fault))
            {
                Release(id, outcome.Fault == ClientCallableFault.ConnectionHold ? OpsContent.ErrorLiveHold : OpsContent.ClaimLost);
                return;
            }

            // No answer, an unreadable one or a refusal: the trusted deliveries decide what the player sees.
            _checking = true;
            MapRoadDeliveriesRead.RequestTrustedRefresh();
            if (_checking && !MapRoadDeliveriesRead.InFlight)
                Decide();
            Notify();
        }

        internal static bool NotSent(ClientCallableFault fault)
        {
            return fault == ClientCallableFault.ConnectionHold
                || fault == ClientCallableFault.Unconfigured
                || fault == ClientCallableFault.Refused
                || fault == ClientCallableFault.TransportDisabled
                || fault == ClientCallableFault.DuplicateInFlight
                || fault == ClientCallableFault.MissingAuth;
        }

        /// <summary>The read after a lost answer is in: show the result, or give the button back.</summary>
        static void Decide()
        {
            var id = _target.DeliveryId;
            var road = MapRoadDeliveryStore.Current;
            if (road.TryGetCompleted(id, out var result))
            {
                Finish(result);
                return;
            }

            // Read, and the truck is not there yet: DELIVERY_NOT_ARRIVED needs no words, its countdown goes on.
            var known = road.Status == MapRoadDeliveryStatus.Ready || road.Status == MapRoadDeliveryStatus.Empty;
            Release(id, known && !IsArrived(id) ? "" : OpsContent.ClaimLost);
        }

        static void Release(string deliveryId, string messageKey)
        {
            _busy = false;
            _checking = false;
            _target = default;
            _messageFor = messageKey.Length > 0 ? deliveryId : "";
            _messageKey = messageKey;
            if (messageKey.Length > 0 && Application.isPlaying && MapDispatch.SoundAnchor != null)
                UiSoundPlayer.Play(MapDispatch.SoundAnchor, UiSoundCue.Error);
            Notify();
        }

        static void Finish(MapDeliveryResult result)
        {
            var id = _target.DeliveryId;
            _busy = false;
            _checking = false;
            _target = default;
            Keys.Remove(id);
            Claimed.Add(id);
            _arrived = Array.FindAll(_arrived, item => item.DeliveryId != id);
            Completed?.Invoke(result);
            Notify();
            // What the claim changed is the backend's to say: balance and XP, trucks and drivers, jobs, city bonuses.
            // The Company screen reads the score and the daily quests each time it opens.
            MapCompanyEconomyRead.RequestTrustedRefresh();
            MapFleetStateRead.RequestTrustedRefresh();
            MapJobsContractsRead.RequestTrustedRefresh();
            MapRoadDeliveriesRead.RequestTrustedRefresh();
            MapCityStateRead.RequestTrustedRefresh();
            LogistiCore.Facility.FacilityGrowth.Refresh();
        }

        static void Notify()
        {
            Version++;
            Changed?.Invoke();
        }
    }
}
