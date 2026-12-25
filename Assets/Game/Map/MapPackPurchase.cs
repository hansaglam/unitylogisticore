using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>What "restore purchases" is doing or ended with (Settings → Account).</summary>
    public enum MapRestorePhase
    {
        None = 0,
        Working = 1,

        /// <summary>At least one purchase came back or was here already.</summary>
        Done = 2,
        Nothing = 3,
        Failed = 4
    }

    /// <summary>
    /// Buying a pack or Altın (STORE_PURCHASE_CONTRACT §4, §9): the player's tap opens the store's own pay window; what the
    /// store reports as paid goes to the backend as evidence, once; the backend's answer is what is shown and only then
    /// does the store hear "delivered". Nothing is given, added up or taken back here.
    /// <para>
    /// The one command that may be sent again (COMMAND_CONTRACT, the store exception), and only when the store reports the
    /// same purchase again: the game opened, the player came back to it or to the Shop, or asked to restore. No timer sends
    /// anything. The same purchase keeps its idempotency key while the game runs, so a lost answer comes back as it was.
    /// </para>
    /// </summary>
    public static class MapPackPurchase
    {
        /// <summary>A paid purchase the store has not been told of as delivered.</summary>
        sealed class Held
        {
            public StoreFrontPurchase Purchase;
            public string Key;
            public MapPurchasePhase Phase;

            /// <summary>Reported by the store and not sent since.</summary>
            public bool Due;

            /// <summary>The player is waiting for it: bought or restored just now. Otherwise the store brought it up by itself.</summary>
            public bool Asked;
            public bool Restoring;

            /// <summary>Sent once without a readable answer: it may have been delivered then.</summary>
            public bool Lost;
        }

        /// <summary>How long an open pay window that never reports back holds the buttons once the player is in the Shop again.</summary>
        const double OpeningSeconds = 60d;

        static readonly List<Held> Purchases = new List<Held>(4);
        static readonly List<string> Approval = new List<string>(2);
        static readonly Queue<MapPackGrant> Grants = new Queue<MapPackGrant>();
        static IStoreFront _front;
        static Listener _listener;
        static Held _sending;
        static int _generation;
        static string _opening = "";

        /// <summary>The product the player last tapped and has not heard of since; kept when a slow pay window lets go of the buttons.</summary>
        static string _askedFor = "";
        static double _openedAt;
        static MapRestorePhase _restore;
        static bool _restoreEnded;
        static bool _restoredAny;

        public static event Action Changed;

        /// <summary>Grows with every change.</summary>
        public static int Version { get; private set; }

        /// <summary>Claims handed to the session (tests count them).</summary>
        internal static int Commands { get; private set; }

        /// <summary>An Ops key: why the last try for <see cref="MessageProductId"/> brought nothing; "" when there is nothing to say.</summary>
        public static string MessageKey { get; private set; } = "";
        public static string MessageProductId { get; private set; } = "";
        public static MapRestorePhase Restoring => _restore;

        /// <summary>Test seam: is the player a guest (no Apple or Google account behind the company)?</summary>
        internal static Func<bool> IsGuest = Guest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static void ResetForTests()
        {
            Changed = null;
            IsGuest = Guest;
            Commands = 0;
            Forget();
        }

        public static void BeginPlaySession()
        {
            Forget();
        }

        /// <summary>
        /// The account changed or signed out. Paid purchases are not lost: the store was not told "delivered", so it reports
        /// them again to the next connection.
        /// </summary>
        public static void Forget()
        {
            _generation++;
            _listener = null;
            _front = null;
            _sending = null;
            _opening = "";
            _askedFor = "";
            _restore = MapRestorePhase.None;
            _restoreEnded = false;
            _restoredAny = false;
            Purchases.Clear();
            Approval.Clear();
            Grants.Clear();
            Say("", "");
            Notify();
        }

        static bool Guest()
        {
            if (!AccountFeatures.SignIn || !FirebaseClient.SdkAppReady)
                return false;
            return new FirebaseAccountAuthenticator().Link == AccountLink.None;
        }

        // ---------------------------------------------------------------- the store

        /// <summary>Connects the front; reports of an earlier connection no longer count.</summary>
        internal static void Connect(IStoreFront front, string accountToken, StoreFrontProduct[] products, Action onPrices)
        {
            _front = front;
            _listener = new Listener(onPrices);
            front.Connect(accountToken, products, _listener);
        }

        sealed class Listener : IStoreFrontListener
        {
            readonly Action _onPrices;

            public Listener(Action onPrices)
            {
                _onPrices = onPrices;
            }

            bool Stale => !ReferenceEquals(_listener, this);

            public void PricesChanged()
            {
                if (!Stale)
                    _onPrices?.Invoke();
            }

            public void Paid(StoreFrontPurchase purchase)
            {
                if (!Stale && purchase != null && purchase.Evidence.Length > 0)
                    OnPaid(purchase);
            }

            public void Pending(string productId)
            {
                if (Stale || string.IsNullOrEmpty(productId))
                    return;
                Closed(productId);
                if (!Approval.Contains(productId))
                    Approval.Add(productId);
                Notify();
            }

            public void Stopped(string productId, StoreFrontStop reason)
            {
                if (Stale)
                    return;
                Closed(productId);
                Approval.Remove(productId);
                if (reason != StoreFrontStop.Cancelled)
                    Say(productId, reason == StoreFrontStop.NotAllowed ? OpsContent.StoreMessageNotAllowed : OpsContent.StoreMessageFailed);
                Notify();
            }

            public void RestoreEnded(bool ok)
            {
                if (Stale || _restore != MapRestorePhase.Working)
                    return;
                _restoreEnded = true;
                if (!ok)
                    _restore = MapRestorePhase.Failed;
                SettleRestore();
                Notify();
            }
        }

        static void Closed(string productId)
        {
            if (_opening == productId)
                _opening = "";
            if (_askedFor == productId)
                _askedFor = "";
        }

        /// <summary>
        /// The tap on a price: opens the store's pay window. False when another purchase is in the player's hands, the store
        /// is not connected or this product has one under way.
        /// </summary>
        public static bool TryBuy(string productId)
        {
            var front = MapPackShopRead.Front;
            if (front == null || string.IsNullOrEmpty(productId) || _opening.Length > 0 || PhaseOf(productId) != MapPurchasePhase.None)
                return false;
            for (var i = 0; i < Purchases.Count; i++)
            {
                if (Purchases[i].Phase == MapPurchasePhase.Verifying)
                    return false;
            }

            Say("", "");
            _opening = _askedFor = productId;
            _openedAt = MapPackShopRead.Clock();
            Notify();
            if (front.Buy(productId))
                return true;
            Closed(productId);
            Say(productId, OpsContent.StoreMessageFailed);
            Notify();
            return false;
        }

        /// <summary>Settings → Account → "Restore purchases": the store reports the packs bought with its account.</summary>
        public static bool TryRestore()
        {
            var front = MapPackShopRead.Front;
            if (front == null || _restore == MapRestorePhase.Working)
                return false;
            _restore = MapRestorePhase.Working;
            _restoreEnded = false;
            _restoredAny = false;
            Notify();
            front.Restore();
            return true;
        }

        /// <summary>Settings opened again: an old result is not said twice.</summary>
        public static void ForgetRestore()
        {
            if (_restore == MapRestorePhase.None || _restore == MapRestorePhase.Working)
                return;
            _restore = MapRestorePhase.None;
            Notify();
        }

        /// <summary>
        /// The Shop opened, or the player came back to the game: a purchase still waiting is asked of the store again, and a
        /// pay window that never reported back lets go of the buttons.
        /// </summary>
        public static void Returned()
        {
            if (_opening.Length > 0 && MapPackShopRead.Clock() - _openedAt >= OpeningSeconds)
            {
                _opening = "";
                Notify();
            }

            var waits = Approval.Count > 0;
            for (var i = 0; i < Purchases.Count; i++)
                waits |= Purchases[i].Phase == MapPurchasePhase.Waiting || Purchases[i].Phase == MapPurchasePhase.Pending;
            if (waits)
                MapPackShopRead.Reconnect();
        }

        /// <summary>The Shop opened: what the last visit was told is not said again.</summary>
        public static void ForgetMessage()
        {
            if (MessageKey.Length == 0)
                return;
            Say("", "");
            Notify();
        }

        // ---------------------------------------------------------------- the backend

        static void OnPaid(StoreFrontPurchase purchase)
        {
            Held held = null;
            for (var i = 0; i < Purchases.Count; i++)
            {
                if (Purchases[i].Purchase.Evidence == purchase.Evidence)
                    held = Purchases[i];
            }

            // It is on its way to the backend this moment: the store only says it twice.
            if (held != null && ReferenceEquals(held, _sending))
                return;
            if (held == null)
            {
                held = new Held { Key = ClientValue.NewIdempotencyKey() };
                Purchases.Add(held);
            }

            var working = _restore == MapRestorePhase.Working && !_restoreEnded;
            held.Purchase = purchase;
            held.Asked |= _askedFor == purchase.ProductId || working;
            held.Restoring |= working && _askedFor != purchase.ProductId;
            held.Due = true;
            held.Phase = MapPurchasePhase.Verifying;
            Closed(purchase.ProductId);
            Approval.Remove(purchase.ProductId);
            Pump();
            Notify();
        }

        /// <summary>One claim at a time, each exactly once per report.</summary>
        static void Pump()
        {
            while (_sending == null)
            {
                Held next = null;
                for (var i = 0; i < Purchases.Count && next == null; i++)
                {
                    if (Purchases[i].Due)
                        next = Purchases[i];
                }

                var session = MapPackShopRead.Session;
                if (next == null || session == null || !MapPackShopRead.SignedIn)
                    return;
                next.Due = false;
                _sending = next;
                Commands++;
                var gen = _generation;
                session.ClaimAsync(next.Purchase.Store, next.Purchase.Evidence, next.Key, MapPackShopRead.Status, true, outcome => Answer(gen, next, outcome));
            }
        }

        static void Answer(int gen, Held held, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            _sending = null;
            ClientStoreGrant grant = null;
            if (outcome.Ok && ClientStoreParser.TryParseGrant(outcome.Envelope.Result, out grant))
                Delivered(held, grant);
            else
                Refused(held, outcome.Ok ? "" : outcome.DetailsCode, outcome.Ok || Unanswered(outcome.Fault));
            // §9: whatever became of it, the backend is asked: cities, LGC, Altın and the store.
            if (!NotSent(outcome.Fault))
            {
                MapCityStateRead.RequestTrustedRefresh();
                MapCompanyEconomyRead.RequestTrustedRefresh();
                MapPackShopRead.RequestTrustedRefresh();
            }

            Pump();
            SettleRestore();
            Notify();
        }

        static void Delivered(Held held, ClientStoreGrant grant)
        {
            Purchases.Remove(held);
            _front?.Finish(held.Purchase);
            _restoredAny |= held.Restoring;
            // "Already applied" is news only when the first answer was lost on the way.
            if (grant.Outcome == ClientStoreOutcome.AlreadyApplied && !held.Lost)
                return;
            AppAnalytics.Events.StorePurchase(grant.ProductId, grant.Outcome == ClientStoreOutcome.Restored);
            var shown = new MapPackGrant
            {
                PackId = grant.PackId,
                OpenedCityIds = grant.OpenedCityIds,
                OpenedCities = grant.OpenedCityIds.Length,
                LgcMinor = grant.Minor,
                Gold = grant.TotalGold,
                HasBadge = grant.BadgeId.Length > 0,
                Asked = held.Asked
            };
            if (shown.OpenedCities > 0 || shown.LgcMinor != "0" || shown.Gold > 0 || shown.HasBadge)
                Grants.Enqueue(shown);
        }

        static void Refused(Held held, string code, bool unanswered)
        {
            switch (code)
            {
                case "STORE_PURCHASE_PENDING":
                    held.Phase = MapPurchasePhase.Pending;
                    return;
                case "STORE_PURCHASE_USED":
                    // Its Altın was given already (another or a deleted company): the store may forget it.
                    _front?.Finish(held.Purchase);
                    Drop(held, OpsContent.StoreMessageUsed);
                    return;
                case "STORE_PURCHASE_REFUNDED":
                    Drop(held, OpsContent.StoreMessageRefunded);
                    return;
                case "STORE_EVIDENCE_INVALID":
                case "INVALID_ARGUMENT":
                    Drop(held, OpsContent.StoreMessageInvalid);
                    return;
                case "STORE_PACK_ALREADY_OWNED":
                    Drop(held, OpsContent.StoreMessageOwned);
                    return;
                case "STORE_RESTORE_LIMIT":
                    Drop(held, OpsContent.StoreMessageRestoreLimit);
                    return;
                default:
                    // The store or the backend is out of reach, busy or not ready: the money is not lost, the purchase waits.
                    held.Lost |= unanswered;
                    held.Phase = MapPurchasePhase.Waiting;
                    return;
            }
        }

        /// <summary>The backend will not take it: the button comes back. Said only to a player who is waiting for it.</summary>
        static void Drop(Held held, string messageKey)
        {
            Purchases.Remove(held);
            if (held.Asked)
                Say(held.Purchase.ProductId, messageKey);
        }

        static bool Unanswered(ClientCallableFault fault)
        {
            return fault == ClientCallableFault.Timeout || fault == ClientCallableFault.NetworkUnavailable || fault == ClientCallableFault.ServerUnavailable
                || fault == ClientCallableFault.MalformedResponse;
        }

        static bool NotSent(ClientCallableFault fault)
        {
            return fault == ClientCallableFault.ConnectionHold
                || fault == ClientCallableFault.Unconfigured
                || fault == ClientCallableFault.Refused
                || fault == ClientCallableFault.TransportDisabled
                || fault == ClientCallableFault.DuplicateInFlight
                || fault == ClientCallableFault.MissingAuth;
        }

        /// <summary>The restore is over once the store has named everything and the backend has answered for each.</summary>
        static void SettleRestore()
        {
            if (_restore != MapRestorePhase.Working || !_restoreEnded)
                return;
            var refused = false;
            for (var i = 0; i < Purchases.Count; i++)
            {
                if (!Purchases[i].Restoring)
                    continue;
                if (Purchases[i].Phase == MapPurchasePhase.Verifying)
                    return;
                refused = true;
            }

            _restore = _restoredAny ? MapRestorePhase.Done : refused ? MapRestorePhase.Failed : MapRestorePhase.Nothing;
        }

        // ---------------------------------------------------------------- what the screens read

        public static MapPurchasePhase PhaseOf(string productId)
        {
            if (string.IsNullOrEmpty(productId))
                return MapPurchasePhase.None;
            if (_opening == productId)
                return MapPurchasePhase.Opening;
            for (var i = 0; i < Purchases.Count; i++)
            {
                if (Purchases[i].Purchase.ProductId == productId)
                    return Purchases[i].Phase;
            }

            return Approval.Contains(productId) ? MapPurchasePhase.Pending : MapPurchasePhase.None;
        }

        /// <summary>Every product with a purchase under way, into <paramref name="rows"/>.</summary>
        internal static void Collect(List<MapStorePurchase> rows)
        {
            rows.Clear();
            if (_opening.Length > 0)
                rows.Add(new MapStorePurchase(_opening, MapPurchasePhase.Opening));
            for (var i = 0; i < Purchases.Count; i++)
                rows.Add(new MapStorePurchase(Purchases[i].Purchase.ProductId, Purchases[i].Phase));
            for (var i = 0; i < Approval.Count; i++)
                rows.Add(new MapStorePurchase(Approval[i], MapPurchasePhase.Pending));
        }

        /// <summary>What was delivered and not shown yet; <see cref="TakeGrant"/> hands it to the celebration.</summary>
        public static bool HasGrant => Grants.Count > 0;
        public static bool GrantAsked => Grants.Count > 0 && Grants.Peek().Asked;
        public static MapPackGrant TakeGrant() => Grants.Count > 0 ? Grants.Dequeue() : null;

        static void Say(string productId, string key)
        {
            MessageProductId = productId ?? "";
            MessageKey = key ?? "";
        }

        static void Notify()
        {
            Version++;
            Changed?.Invoke();
        }
    }
}
