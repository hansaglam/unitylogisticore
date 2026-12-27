using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The App Store or Google Play through Unity IAP (com.unity.purchasing 5.3.1): it connects, asks for the prices, opens
    /// the store's pay window and hands every paid purchase to the listener as evidence for claimStorePurchase. It gives
    /// nothing itself and says "delivered" (<see cref="Finish"/>) only when the backend did.
    /// <para>
    /// Evidence: Apple's signed transaction (JWS), Google's purchase token. Neither is ever logged. The purchases are asked
    /// for only after the products: the library tells a consumable from a pack by the product list, and on Google that
    /// decides between "consume" and "acknowledge".
    /// </para>
    /// <para>Registered in a phone build once <see cref="ClientLaunchSwitches.StorePurchases"/> is on; never in the Editor.</para>
    /// </summary>
    public sealed class UnityStoreFront : IStoreFront
    {
        enum RestoreStep
        {
            None = 0,

            /// <summary>The store is asked to restore (Apple may show its sign-in).</summary>
            Asked = 1,

            /// <summary>It said yes; the next list of purchases holds what came back.</summary>
            Listing = 2
        }

        readonly Func<StoreController> _open;
        readonly Dictionary<string, bool> _consumable = new Dictionary<string, bool>();

        /// <summary>The evidence first reported for a store transaction: the same purchase stays the same claim while the game runs.</summary>
        readonly Dictionary<string, string> _evidence = new Dictionary<string, string>();
        readonly List<string> _deferred = new List<string>(2);
        IStoreService _store;
        IProductService _shelf;
        IPurchaseService _till;
        IStoreFrontListener _listener;
        string _token = "";
        bool _connected;
        bool _connecting;
        bool _asking;
        bool _asked;
        string _buying = "";

        /// <summary>The store says the player owns it already: the purchase is looked up and handed over instead.</summary>
        string _bringBack = "";
        RestoreStep _restore;

        public UnityStoreFront() : this(() => UnityIAPServices.StoreController())
        {
        }

        UnityStoreFront(Func<StoreController> open)
        {
            _open = open;
        }

        /// <summary>Test seam: the library's three services.</summary>
        internal UnityStoreFront(IStoreService store, IProductService shelf, IPurchaseService till)
        {
            Use(store, shelf, till);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            if (Sells(ClientLaunchSwitches.StorePurchases, Application.platform))
                StoreFronts.Register(new UnityStoreFront());
        }

        /// <summary>A phone build with the owner's switch on.</summary>
        internal static bool Sells(bool approved, RuntimePlatform platform)
        {
            return approved && (platform == RuntimePlatform.IPhonePlayer || platform == RuntimePlatform.Android);
        }

        // ---------------------------------------------------------------- what the game asks

        public void Connect(string accountToken, StoreFrontProduct[] products, IStoreFrontListener listener)
        {
            _listener = listener;
            _token = accountToken ?? "";
            var known = _consumable.Count;
            for (var i = 0; i < products.Length; i++)
                _consumable[products[i].ProductId] = products[i].Consumable;
            if (_consumable.Count != known)
                _asked = false;
            if (_store == null)
            {
                var controller = _open();
                Use(controller, controller, controller);
            }

            if (_connected)
                Arrive();
            else
                Open();
        }

        public bool TryPrice(string productId, out string price)
        {
            var product = _shelf == null ? null : _shelf.GetProductById(productId);
            price = product != null && product.availableToPurchase && product.metadata != null ? product.metadata.localizedPriceString ?? "" : "";
            return price.Length > 0;
        }

        public bool Buy(string productId)
        {
            if (!_connected)
            {
                if (_store != null)
                    Open();
                return false;
            }

            if (!TryPrice(productId, out _))
                return false;
            var apple = _store.Apple;
            if (apple != null && !apple.canMakePayments)
            {
                Tell(listener => listener.Stopped(productId, StoreFrontStop.NotAllowed));
                return true;
            }

            _buying = productId;
            Identify();
            _till.PurchaseProduct(_shelf.GetProductById(productId));
            return true;
        }

        public void Restore()
        {
            if (!_connected)
            {
                if (_store != null)
                    Open();
                Tell(listener => listener.RestoreEnded(false));
                return;
            }

            _restore = RestoreStep.Asked;
            _till.RestoreTransactions((ok, _) =>
            {
                if (_restore != RestoreStep.Asked)
                    return;
                if (!ok)
                {
                    EndRestore(false);
                    return;
                }

                _restore = RestoreStep.Listing;
                _till.FetchPurchases();
            });
        }

        public void Finish(StoreFrontPurchase purchase)
        {
            // A purchase that was brought back is finished already: the store has nothing to hear.
            if (_till != null && purchase.Handle is PendingOrder order)
                _till.ConfirmPurchase(order);
        }

        // ---------------------------------------------------------------- the store's answers

        void Use(IStoreService store, IProductService shelf, IPurchaseService till)
        {
            _store = store;
            _shelf = shelf;
            _till = till;
            store.OnStoreConnected += OnConnected;
            store.OnStoreDisconnected += OnDisconnected;
            shelf.OnProductsFetched += OnProducts;
            shelf.OnProductsFetchFailed += OnNoProducts;
            till.OnPurchasePending += Report;
            till.OnPurchaseDeferred += OnDeferred;
            till.OnPurchaseFailed += OnFailed;
            till.OnPurchaseConfirmed += OnConfirmed;
            till.OnPurchasesFetched += OnPurchases;
            till.OnPurchasesFetchFailed += OnNoPurchases;
            Application.focusChanged += OnFocus;
        }

        void Open()
        {
            if (_connecting)
                return;
            _connecting = true;
            _store.Connect();
        }

        void OnConnected()
        {
            _connecting = false;
            _connected = true;
            // The evidence is the signed transaction; the old receipt would be fetched for nothing and may ask for a password.
#pragma warning disable 618, 612
            _till.Apple?.SetRefreshAppReceipt(false);
#pragma warning restore 618, 612
            if (_listener != null)
                Arrive();
        }

        void OnDisconnected(StoreConnectionFailureDescription failure)
        {
            _connecting = false;
            _connected = false;
            _asking = false;
            GiveUp();
            Tell(listener => listener.PricesChanged());
        }

        /// <summary>Connected: the prices first (once), then what is paid and not delivered.</summary>
        void Arrive()
        {
            Identify();
            if (_asked)
            {
                Tell(listener => listener.PricesChanged());
                _till.FetchPurchases();
                return;
            }

            if (_asking)
                return;
            _asking = true;
            var wanted = new List<ProductDefinition>(_consumable.Count);
            foreach (var pair in _consumable)
                wanted.Add(new ProductDefinition(pair.Key, pair.Value ? ProductType.Consumable : ProductType.NonConsumable));
            _shelf.FetchProducts(wanted);
        }

        /// <summary>The company's pseudonym goes with the purchase; no account number, no e-mail address.</summary>
        void Identify()
        {
            if (_token.Length == 0)
                return;
            if (_store.Apple != null && Guid.TryParse(_token, out var id))
                _store.Apple.SetAppAccountToken(id);
            _store.Google?.SetObfuscatedAccountId(_token);
        }

        void OnProducts(List<Product> products)
        {
            _asked = true;
            Listed();
        }

        /// <summary>None came, or some are missing (the ones that came were told just before).</summary>
        void OnNoProducts(ProductFetchFailed failure)
        {
            if (_asking)
                Listed();
        }

        void Listed()
        {
            _asking = false;
            Tell(listener => listener.PricesChanged());
            _till.FetchPurchases();
        }

        void OnPurchases(Orders orders)
        {
            var back = _bringBack;
            var restoring = _restore == RestoreStep.Listing;
            _bringBack = "";
            var found = false;
            foreach (var order in orders.PendingOrders)
            {
                found |= ProductOf(order) == back;
                Report(order);
            }

            foreach (var order in orders.ConfirmedOrders)
            {
                var wanted = back.Length > 0 && ProductOf(order) == back;
                if (!wanted && !restoring)
                    continue;
                found |= wanted;
                Report(order);
            }

            foreach (var order in orders.DeferredOrders)
                OnDeferred(order);
            if (_store.Google != null)
                DropDeclined(orders);
            if (back.Length > 0 && !found)
                Tell(listener => listener.Stopped(back, StoreFrontStop.Failed));
            if (restoring)
                EndRestore(true);
        }

        /// <summary>Google lists every payment that still waits; one that is gone was declined, and the button comes back.</summary>
        void DropDeclined(Orders orders)
        {
            for (var i = _deferred.Count - 1; i >= 0; i--)
            {
                var id = _deferred[i];
                var waits = false;
                foreach (var order in orders.DeferredOrders)
                    waits |= ProductOf(order) == id;
                if (waits)
                    continue;
                _deferred.RemoveAt(i);
                var paid = false;
                foreach (var order in orders.PendingOrders)
                    paid |= ProductOf(order) == id;
                if (!paid)
                    Tell(listener => listener.Stopped(id, StoreFrontStop.Cancelled));
            }
        }

        void OnNoPurchases(PurchasesFetchFailureDescription failure)
        {
            GiveUp();
        }

        /// <summary>The list of purchases will not come: whoever waits for it hears so.</summary>
        void GiveUp()
        {
            var back = _bringBack;
            _bringBack = "";
            if (back.Length > 0)
                Tell(listener => listener.Stopped(back, StoreFrontStop.Failed));
            if (_restore != RestoreStep.None)
                EndRestore(false);
        }

        void EndRestore(bool ok)
        {
            _restore = RestoreStep.None;
            Tell(listener => listener.RestoreEnded(ok));
        }

        /// <summary>
        /// Back from the store's window or another app. The library reads the purchases then too and drops the answer to a
        /// question that was still open, so a list somebody waits for is asked again.
        /// </summary>
        void OnFocus(bool focused)
        {
            if (focused && _connected && (_restore == RestoreStep.Listing || _bringBack.Length > 0))
                _till.FetchPurchases();
        }

        void Report(Order order)
        {
            var id = ProductOf(order);
            if (!_consumable.ContainsKey(id) || order.Info == null)
                return;
            var apple = order.Info.Apple;
            var evidence = apple != null ? apple.jwsRepresentation : order.Info.TransactionID;
            if (_buying == id)
                _buying = "";
            _deferred.Remove(id);
            if (string.IsNullOrEmpty(evidence))
            {
                Tell(listener => listener.Stopped(id, StoreFrontStop.Failed));
                return;
            }

            var transaction = order.Info.TransactionID ?? "";
            if (_evidence.TryGetValue(transaction, out var first))
                evidence = first;
            else
                _evidence[transaction] = evidence;
            Tell(listener => listener.Paid(new StoreFrontPurchase(apple != null ? ClientStoreRequests.Apple : ClientStoreRequests.Google, id, evidence, order)));
        }

        void OnDeferred(DeferredOrder order)
        {
            var id = ProductOf(order);
            if (!_consumable.ContainsKey(id))
                return;
            if (_buying == id)
                _buying = "";
            if (!_deferred.Contains(id))
                _deferred.Add(id);
            Tell(listener => listener.Pending(id));
        }

        void OnFailed(FailedOrder order)
        {
            // Some failures name no product of ours; then it is the one whose window was open.
            var id = ProductOf(order);
            var mine = _buying.Length > 0 && (id == _buying || !_consumable.ContainsKey(id));
            if (!mine)
                return;
            id = _buying;
            _buying = "";
            switch (order.FailureReason)
            {
                case PurchaseFailureReason.DuplicateTransaction:
                    _bringBack = id;
                    _till.FetchPurchases();
                    return;
                case PurchaseFailureReason.UserCancelled:
                    Tell(listener => listener.Stopped(id, StoreFrontStop.Cancelled));
                    return;
                case PurchaseFailureReason.PurchasingUnavailable:
                    Tell(listener => listener.Stopped(id, StoreFrontStop.NotAllowed));
                    return;
                default:
                    Tell(listener => listener.Stopped(id, StoreFrontStop.Failed));
                    return;
            }
        }

        /// <summary>
        /// Nothing to do either way: a "delivered" that did not arrive leaves the purchase open, the store reports it again
        /// and the backend answers that it was applied already.
        /// </summary>
        static void OnConfirmed(Order order)
        {
        }

        static string ProductOf(Order order)
        {
            var items = order?.CartOrdered?.Items();
            return items != null && items.Count > 0 ? items[0]?.Product?.definition?.id ?? "" : "";
        }

        void Tell(Action<IStoreFrontListener> say)
        {
            if (_listener != null)
                say(_listener);
        }
    }
}
