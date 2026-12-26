using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// One tap, two commands (owner, 26 Dec): "06 LC 001 leaves" accepts the job and, once the trusted read shows it
    /// accepted, sends the truck. Each command goes out once and nothing is sent again by itself: a refusal, a lost
    /// answer or a truck taken by another job ends the departure with its reason, and an accepted job stays the
    /// player's, "not left yet", for another tap. The departure goes on when the Jobs screen closes.
    /// </summary>
    public static class MapJobsDeparture
    {
        enum Stage
        {
            None = 0,
            Accepting = 1,
            Starting = 2
        }

        /// <summary>How long a tap still means "and send the truck": an accept confirmed later only stays accepted.</summary>
        internal const float FollowSeconds = 60f;

        static readonly Dictionary<string, string> Waiting = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> Gone = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly List<string> Drop = new List<string>();
        static Stage _stage;
        static string _contract = "";
        static string _truck = "";
        static string _driver = "";
        static string _message = "";
        static string _messageFor = "";
        static float _since;
        static bool _advancing;

        public static event Action Changed;

        /// <summary>A truck left: its contract and the truck.</summary>
        public static event Action<string, string> Left;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Changed = null;
            Left = null;
            Forget();
        }

        internal static void ResetForTests()
        {
            Reset();
        }

        /// <summary>Another player, or none: nothing is on its way and nothing waits.</summary>
        internal static void Forget()
        {
            Player++;
            Listen(false);
            _stage = Stage.None;
            _contract = "";
            _truck = "";
            _driver = "";
            _message = "";
            _messageFor = "";
            Waiting.Clear();
            Gone.Clear();
        }

        /// <summary>Changes with the player: what is on the screen for one is never kept for another.</summary>
        internal static int Player { get; private set; }

        public static bool Busy => _stage != Stage.None;
        public static string Contract => _contract;
        public static string Truck => _truck;

        /// <summary>Why the last tap on <paramref name="contractId"/> did not end on the road; "" when nothing is wrong.</summary>
        public static string MessageFor(string contractId)
        {
            return _messageFor.Length > 0 && _messageFor == contractId ? _message : "";
        }

        public static void Dismiss()
        {
            if (_messageFor.Length == 0)
                return;
            _message = "";
            _messageFor = "";
            Changed?.Invoke();
        }

        /// <summary>The accepted job that waits beside <paramref name="truckId"/>, or "".</summary>
        public static string WaitingFor(string truckId)
        {
            foreach (var pair in Waiting)
            {
                if (pair.Value == truckId && MapDispatch.Jobs.TryGet(pair.Key, out var item)
                    && item.ContractStatus == MapJobContractStatus.Accepted && item.DeliveryStatus != MapJobDeliveryStatus.Active)
                    return pair.Key;
            }

            return "";
        }

        /// <summary>True between a truck's departure and the read that shows it on the road.</summary>
        public static bool IsLeaving(string truckId)
        {
            foreach (var pair in Gone)
            {
                if (pair.Value == truckId)
                    return true;
            }

            return false;
        }

        /// <summary>True while <paramref name="contractId"/> has left and the jobs read still lists it.</summary>
        public static bool HasLeft(string contractId)
        {
            return !string.IsNullOrEmpty(contractId) && Gone.ContainsKey(contractId);
        }

        /// <summary>Drops what the reads have caught up with.</summary>
        internal static void Tidy()
        {
            if (Gone.Count == 0)
                return;
            var road = MapDispatch.Road;
            Drop.Clear();
            foreach (var pair in Gone)
            {
                var shown = false;
                for (var i = 0; road.Items != null && i < road.Items.Length; i++)
                    shown |= road.Items[i].ContractId == pair.Key || road.Items[i].TruckId == pair.Value;
                for (var i = 0; road.Completed != null && i < road.Completed.Length; i++)
                    shown |= road.Completed[i].ContractId == pair.Key;
                if (shown)
                    Drop.Add(pair.Key);
            }

            for (var i = 0; i < Drop.Count; i++)
                Gone.Remove(Drop[i]);
        }

        /// <summary>
        /// The tap: accepts <paramref name="contractId"/> with its picked route (an accepted one goes straight on) and
        /// sends it with this truck and driver. True when a command left.
        /// </summary>
        public static bool TryGo(string contractId, string truckId, string driverId)
        {
            if (Busy || MapDispatch.Busy || !MapDispatch.Jobs.TryGet(contractId, out var item))
                return false;
            _message = "";
            _messageFor = "";
            _contract = contractId;
            _truck = truckId ?? "";
            _driver = driverId ?? "";
            _since = Time.realtimeSinceStartup;
            // Without a driver the truck cannot leave: the job is not taken either.
            if (_driver.Length == 0)
            {
                Fail(OpsContent.JobsNoFreeDriver);
                return false;
            }

            if (item.ContractStatus == MapJobContractStatus.Accepted)
            {
                Listen(true);
                return Start(item);
            }

            if (item.ContractStatus != MapJobContractStatus.Offered)
                return false;
            _stage = Stage.Accepting;
            Listen(true);
            var demo = MapDispatchDemo.Active;
            var invokes = MapJobsAccept.InvokeCount;
            // Only the picked route's id travels with the accept (İ3); the demo answers on the device.
            var sent = demo ? MapDispatch.TryAccept(contractId) : MapJobsAccept.TryBegin(contractId, MapDispatch.ChosenRoute(item));
            // LIVE_HOLD answers inside the call: nothing left the device.
            if (sent && !demo && MapJobsAccept.Phase == MapJobsAcceptPhase.Failed
                && (MapJobsAccept.InvokeCount == invokes || MapJobsAccept.DetailsCode == "LIVE_HOLD"))
                sent = false;
            if (!demo)
                AppAnalytics.Events.ContractAcceptIntent(item.CargoId, item.ColdChain, item.Reward, sent);
            if (!sent && _stage == Stage.Accepting)
            {
                Fail(demo ? MapDispatch.MessageFor(contractId) : MapJobsAccept.MessageKey);
                return false;
            }

            Advance();
            Changed?.Invoke();
            return sent;
        }

        static void Listen(bool on)
        {
            MapJobsAccept.Changed -= Advance;
            MapJobsContractsRead.Applied -= Advance;
            MapDispatch.Changed -= Advance;
            if (!on)
                return;
            MapJobsAccept.Changed += Advance;
            MapJobsContractsRead.Applied += Advance;
            MapDispatch.Changed += Advance;
        }

        /// <summary>The next step, from what the reads and the last command say.</summary>
        internal static void Advance()
        {
            if (_advancing || _stage == Stage.None)
                return;
            _advancing = true;
            try
            {
                if (_stage == Stage.Accepting)
                    AfterAccept();
                else
                    AfterStart();
            }
            finally
            {
                _advancing = false;
            }
        }

        static void AfterAccept()
        {
            if (!MapDispatch.Jobs.TryGet(_contract, out var item))
                return;
            if (item.ContractStatus == MapJobContractStatus.Accepted)
            {
                if (MapDispatch.Busy)
                    return;
                Waiting[_contract] = _truck;
                if (Time.realtimeSinceStartup - _since > FollowSeconds)
                    End();
                else
                    Start(item);
                return;
            }

            if (MapDispatchDemo.Active)
            {
                if (!MapDispatch.Busy && MapDispatch.Target == _contract && MapDispatch.Phase == MapDispatchPhase.Failed)
                    Fail(MapDispatch.MessageFor(_contract));
                return;
            }

            if (MapJobsAccept.InFlight || MapJobsAccept.Phase == MapJobsAcceptPhase.Busy)
                return;
            if (MapJobsAccept.Phase == MapJobsAcceptPhase.Failed)
            {
                Fail(MapJobsAccept.MessageKey);
                return;
            }

            // No answer: nothing more is sent. Should the read show the job accepted, it waits beside its truck.
            Waiting[_contract] = _truck;
            Fail(OpsContent.JobsAcceptUncertain);
        }

        /// <summary>startDelivery, once, with the truck and driver of the tap.</summary>
        static bool Start(MapJobsItem item)
        {
            _stage = Stage.Starting;
            var fleet = MapDispatch.Fleet;
            MapJobsEquipmentSelection.Sync(item, MapDispatch.Jobs, fleet);
            if (!MapJobsEquipmentSelection.TrySelect(item, fleet, MapFleetKind.Truck, _truck)
                || !MapJobsEquipmentSelection.TrySelect(item, fleet, MapFleetKind.Driver, _driver))
            {
                Fail(_driver.Length == 0 ? OpsContent.JobsNoFreeDriver : OpsContent.JobsEquipmentBusy);
                return false;
            }

            var road = item.TryRouteOption(MapDispatch.ChosenRoute(item), out var option) ? option.Kind.ToString() : "";
            var sent = MapDispatch.TryStart(_contract);
            AppAnalytics.Events.DeliveryStartIntent(road, sent);
            if (!sent)
            {
                if (_stage == Stage.Starting)
                    Fail(MapDispatch.MessageFor(_contract));
                return false;
            }

            AfterStart();
            Changed?.Invoke();
            return true;
        }

        static void AfterStart()
        {
            if (_stage != Stage.Starting || MapDispatch.Action != MapDispatchAction.Start || MapDispatch.Target != _contract || MapDispatch.Busy)
                return;
            if (MapDispatch.Phase == MapDispatchPhase.Done)
            {
                var contract = _contract;
                var truck = _truck;
                Waiting.Remove(contract);
                Gone[contract] = truck;
                Tidy();
                End();
                Left?.Invoke(contract, truck);
                return;
            }

            if (MapDispatch.Phase == MapDispatchPhase.Failed || MapDispatch.Phase == MapDispatchPhase.Uncertain)
                Fail(MapDispatch.MessageFor(_contract));
        }

        static void Fail(string message)
        {
            _messageFor = _contract;
            _message = string.IsNullOrEmpty(message) ? OpsContent.JobsAcceptUnavailable : message;
            End();
        }

        static void End()
        {
            Listen(false);
            _stage = Stage.None;
            Changed?.Invoke();
        }
    }
}
