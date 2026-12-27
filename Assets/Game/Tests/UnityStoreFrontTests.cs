using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading.Tasks;
using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Purchasing;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The real store front (Unity IAP) against a pretend library: prices before purchases, the evidence of each store, a
    /// purchase reported until it is delivered, an owned pack brought back, restore, and the switch that keeps it all off.
    /// No store is asked for anything here.
    /// </summary>
    public sealed class UnityStoreFrontTests
    {
        const string Token = "5f0c1d2e-3a4b-4c5d-8e6f-708192a3b4c5";
        const string Pack = "ege_hatti_pack";
        const string Gold = "altin_kucuk";

        static readonly StoreFrontProduct[] Products = { new StoreFrontProduct(Pack, false), new StoreFrontProduct(Gold, true) };

        /// <summary>Unity IAP as the front sees it; it answers only when a test says so.</summary>
        sealed class Library : IStoreService, IProductService, IPurchaseService, IAppleStoreExtendedService, IGooglePlayStoreExtendedService
        {
            public bool OnApple;
            public bool OnGoogle;
            public bool Payments = true;
            public int Connects;
            public int ProductAsks;
            public int PurchaseAsks;
            public int Restores;
            public string AccountToken = "";
            public Action<bool, string> RestoreAnswer;
            public readonly List<ProductDefinition> Wanted = new List<ProductDefinition>();
            public readonly List<Product> Shelf = new List<Product>();
            public readonly List<string> Opened = new List<string>();
            public readonly List<string> Confirmed = new List<string>();

            IAppleStoreExtendedService IStoreService.Apple => OnApple ? this : null;
            IGooglePlayStoreExtendedService IStoreService.Google => OnGoogle ? this : null;
            IAppleStoreExtendedProductService IProductService.Apple => null;
            IAppleStoreExtendedPurchaseService IPurchaseService.Apple => null;
            IGooglePlayStoreExtendedPurchaseService IPurchaseService.Google => null;

            public event Action<StoreConnectionFailureDescription> OnStoreDisconnected;
            public event Action OnStoreConnected;
            public event Action<List<Product>> OnProductsFetched;
            public event Action<ProductFetchFailed> OnProductsFetchFailed;
            public event Action<PendingOrder> OnPurchasePending;
            public event Action<Order> OnPurchaseConfirmed;
            public event Action<FailedOrder> OnPurchaseFailed;
            public event Action<DeferredOrder> OnPurchaseDeferred;
            public event Action<Orders> OnPurchasesFetched;
            public event Action<PurchasesFetchFailureDescription> OnPurchasesFetchFailed;
            public event Action<Entitlement> OnCheckEntitlement;

            public Task Connect()
            {
                Connects++;
                return Task.CompletedTask;
            }

            public void SetStoreReconnectionRetryPolicyOnDisconnection(IRetryPolicy retryPolicy)
            {
            }

            public void FetchProductsWithNoRetries(List<ProductDefinition> productDefinitions) => FetchProducts(productDefinitions);

            public void FetchProducts(List<ProductDefinition> productDefinitions, IRetryPolicy retryPolicy = null)
            {
                ProductAsks++;
                Wanted.Clear();
                Wanted.AddRange(productDefinitions);
            }

            public ReadOnlyObservableCollection<Product> GetProducts() => new ReadOnlyObservableCollection<Product>(new ObservableCollection<Product>(Shelf));
            public Product GetProductById(string productId) => Shelf.Find(product => product.definition.id == productId);
            public void PurchaseProduct(Product product) => Opened.Add(product.definition.id);
            public void Purchase(ICart cart) => throw new NotSupportedException();
            public void ConfirmPurchase(PendingOrder order) => Confirmed.Add(order.Info.TransactionID);
            public void FetchPurchases() => PurchaseAsks++;
            public void CheckEntitlement(Product product) => OnCheckEntitlement?.Invoke(null);

            public void RestoreTransactions(Action<bool, string> callback)
            {
                Restores++;
                RestoreAnswer = callback;
            }

            public ReadOnlyObservableCollection<Order> GetPurchases() => new ReadOnlyObservableCollection<Order>(new ObservableCollection<Order>());
            public void ProcessPendingOrdersOnPurchasesFetched(bool shouldProcess) => throw new NotSupportedException();

            public bool canMakePayments => Payments;
            public void SetAppAccountToken(Guid appAccountToken) => AccountToken = "apple " + appAccountToken;
            public void ClearTransactionLog() => throw new NotSupportedException();
            public void FetchStorefront(Action<AppleStorefront> successCallback, Action<string> errorCallback) => throw new NotSupportedException();
            public void SetObfuscatedAccountId(string accountId) => AccountToken = "google " + accountId;
            public void SetObfuscatedProfileId(string profileId) => throw new NotSupportedException();
            public void EndConnection() => throw new NotSupportedException();

            public void SayConnected() => OnStoreConnected?.Invoke();
            public void SayDisconnected() => OnStoreDisconnected?.Invoke(new StoreConnectionFailureDescription("no network"));

            public void SayProducts(params string[] ids)
            {
                foreach (var id in ids)
                    Shelf.Add(NewProduct(id, "Test " + id));
                if (ids.Length > 0)
                    OnProductsFetched?.Invoke(new List<Product>(Shelf));
                if (ids.Length < Wanted.Count)
                    OnProductsFetchFailed?.Invoke(null);
            }

            public void SayPending(Order order) => OnPurchasePending?.Invoke((PendingOrder)order);
            public void SayDeferred(string id) => OnPurchaseDeferred?.Invoke(new DeferredOrder(CartOf(id), new GoogleInfo("")));
            public void SayFailed(string id, PurchaseFailureReason reason) => OnPurchaseFailed?.Invoke(new FailedOrder(CartOf(id), reason, ""));
            public void SayPurchases(PendingOrder[] pending, ConfirmedOrder[] confirmed, params DeferredOrder[] deferred) => OnPurchasesFetched?.Invoke(new Orders(confirmed, pending, deferred));
            public void SayNoPurchases() => OnPurchasesFetchFailed?.Invoke(new PurchasesFetchFailureDescription(PurchasesFetchFailureReason.Unknown, ""));
            public void SayConfirmFailed(Order order) => OnPurchaseConfirmed?.Invoke(new FailedOrder(order, PurchaseFailureReason.Unknown, ""));
        }

        /// <summary>A Google order: the library's transaction number is the purchase token.</summary>
        sealed class GoogleInfo : IOrderInfo
        {
            public GoogleInfo(string token)
            {
                TransactionID = token;
            }

            public IAppleOrderInfo Apple => null;
            public IGoogleOrderInfo Google => null;
            public List<IPurchasedProductInfo> PurchasedProductInfo { get; set; } = new List<IPurchasedProductInfo>();
            public string Receipt => "";
            public string TransactionID { get; }
        }

        /// <summary>An Apple order: its evidence is the signed transaction, not the transaction's number.</summary>
        sealed class AppleInfo : IOrderInfo, IAppleOrderInfo
        {
            public AppleInfo(string transaction, string jws)
            {
                TransactionID = transaction;
                jwsRepresentation = jws;
            }

            public IAppleOrderInfo Apple => this;
            public IGoogleOrderInfo Google => null;
            public List<IPurchasedProductInfo> PurchasedProductInfo { get; set; } = new List<IPurchasedProductInfo>();
            public string Receipt => "";
            public string TransactionID { get; }
            public string AppReceipt => "";
            public string OriginalTransactionID { get; set; }
            public OwnershipType OwnershipType { get; set; }
            public string StoreName { get; set; } = "";
            public Guid? AppAccountToken { get; set; }
            public string jwsRepresentation { get; set; }
        }

        sealed class Listener : IStoreFrontListener
        {
            public readonly List<string> Said = new List<string>();
            public readonly List<StoreFrontPurchase> Bought = new List<StoreFrontPurchase>();
            public void PricesChanged() => Said.Add("prices");

            public void Paid(StoreFrontPurchase purchase)
            {
                Bought.Add(purchase);
                Said.Add("paid " + purchase.Store + " " + purchase.ProductId + " " + purchase.Evidence);
            }

            public void Pending(string productId) => Said.Add("pending " + productId);
            public void Stopped(string productId, StoreFrontStop reason) => Said.Add("stopped " + productId + " " + reason);
            public void RestoreEnded(bool ok) => Said.Add("restored " + ok);
        }

        Library _library;
        Listener _listener;
        UnityStoreFront _front;

        [SetUp]
        public void SetUp()
        {
            _library = new Library { OnGoogle = true };
            _listener = new Listener();
            _front = new UnityStoreFront(_library, _library, _library);
        }

        static Product NewProduct(string id, string price)
        {
            var type = id == Pack ? ProductType.NonConsumable : ProductType.Consumable;
            var product = (Product)Activator.CreateInstance(typeof(Product), BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { new ProductDefinition(id, type), new ProductMetadata(price, "", "", "TRY", 1m) }, null);
            typeof(Product).GetProperty("availableToPurchase").SetValue(product, true);
            return product;
        }

        static ICart CartOf(string id) => new Cart(NewProduct(id, ""));
        static PendingOrder Pending(string id, string token) => new PendingOrder(CartOf(id), new GoogleInfo(token));
        static ConfirmedOrder Confirmed(string id, string token) => new ConfirmedOrder(CartOf(id), new GoogleInfo(token));
        static PendingOrder[] None => new PendingOrder[0];
        static ConfirmedOrder[] Nothing => new ConfirmedOrder[0];

        void Open()
        {
            _front.Connect(Token, Products, _listener);
            _library.SayConnected();
            _library.SayProducts(Pack, Gold);
            _library.SayPurchases(None, Nothing);
            _listener.Said.Clear();
        }

        [Test]
        public void Switch_KeepsTheStoreOffAndTheEditorNeverSells()
        {
            Assert.IsFalse(ClientLaunchSwitches.StorePurchases, "off in the repo until the owner opens it");
            Assert.IsFalse(UnityStoreFront.Sells(false, RuntimePlatform.Android));
            Assert.IsFalse(UnityStoreFront.Sells(false, RuntimePlatform.IPhonePlayer));
            Assert.IsTrue(UnityStoreFront.Sells(true, RuntimePlatform.Android));
            Assert.IsTrue(UnityStoreFront.Sells(true, RuntimePlatform.IPhonePlayer));
            Assert.IsFalse(UnityStoreFront.Sells(true, RuntimePlatform.WindowsEditor));
            Assert.IsFalse(UnityStoreFront.Sells(true, RuntimePlatform.OSXEditor));
        }

        [Test]
        public void Connect_AsksForThePricesFirstAndForPurchasesOnlyThen()
        {
            _front.Connect(Token, Products, _listener);
            Assert.AreEqual(1, _library.Connects);
            Assert.AreEqual(0, _library.ProductAsks);
            _front.Connect(Token, Products, _listener);
            Assert.AreEqual(1, _library.Connects, "one connection at a time");
            _library.SayConnected();
            Assert.AreEqual("google " + Token, _library.AccountToken, "the company's pseudonym");
            Assert.AreEqual(1, _library.ProductAsks);
            Assert.AreEqual(ProductType.NonConsumable, _library.Wanted.Find(product => product.id == Pack).type);
            Assert.AreEqual(ProductType.Consumable, _library.Wanted.Find(product => product.id == Gold).type);
            Assert.AreEqual(0, _library.PurchaseAsks, "the library must know what is consumed before it reads the purchases");
            Assert.IsFalse(_front.TryPrice(Pack, out _));

            _library.SayProducts(Pack);
            Assert.AreEqual(1, _library.PurchaseAsks, "once, though Altın is missing");
            CollectionAssert.AreEqual(new[] { "prices" }, _listener.Said);
            Assert.IsTrue(_front.TryPrice(Pack, out var price));
            Assert.AreEqual("Test " + Pack, price, "the store's own text");
            Assert.IsFalse(_front.TryPrice(Gold, out _), "no price: the button stays closed");
            Assert.IsFalse(_front.Buy(Gold));
            Assert.AreEqual(0, _library.Opened.Count);
        }

        [Test]
        public void OutOfReach_SaysSoAndAsksAgainWhenTheShopIsOpened()
        {
            _front.Connect(Token, Products, _listener);
            _library.SayDisconnected();
            CollectionAssert.AreEqual(new[] { "prices" }, _listener.Said, "the Shop need not wait");
            Assert.IsFalse(_front.Buy(Pack));
            Assert.AreEqual(2, _library.Connects);
            _library.SayDisconnected();
            _front.Connect(Token, Products, _listener);
            Assert.AreEqual(3, _library.Connects);
            _library.SayConnected();
            _library.SayProducts(Pack, Gold);
            Assert.IsTrue(_front.TryPrice(Gold, out _));
            _front.Connect(Token, Products, _listener);
            Assert.AreEqual(3, _library.Connects, "connected: only the purchases are read again");
            Assert.AreEqual(1, _library.ProductAsks);
            Assert.AreEqual(2, _library.PurchaseAsks);
        }

        [Test]
        public void Purchase_IsHandedOverAndClosedOnlyWhenDelivered()
        {
            Open();
            Assert.IsTrue(_front.Buy(Gold));
            CollectionAssert.AreEqual(new[] { Gold }, _library.Opened);
            _library.SayPending(Pending(Gold, "token-1"));
            CollectionAssert.AreEqual(new[] { "paid google altin_kucuk token-1" }, _listener.Said);
            Assert.AreEqual(0, _library.Confirmed.Count, "not before the backend answered");
            _front.Finish(_listener.Bought[0]);
            CollectionAssert.AreEqual(new[] { "token-1" }, _library.Confirmed);
            _library.SayConfirmFailed((Order)_listener.Bought[0].Handle);
            Assert.AreEqual(1, _listener.Said.Count, "a lost \"delivered\" is no news to the player");
        }

        [Test]
        public void HeldPurchase_IsReportedAgainAtEveryConnection()
        {
            Open();
            _front.Connect(Token, Products, _listener);
            _library.SayPurchases(new[] { Pending(Gold, "token-1") }, new[] { Confirmed(Pack, "token-0") });
            _front.Connect(Token, Products, _listener);
            _library.SayPurchases(new[] { Pending(Gold, "token-1") }, new[] { Confirmed(Pack, "token-0") });
            CollectionAssert.AreEqual(new[] { "prices", "paid google altin_kucuk token-1", "prices", "paid google altin_kucuk token-1" }, _listener.Said, "a delivered pack is not news");
        }

        [Test]
        public void Apple_GivesTheSignedTransactionAndKeepsItForTheSamePurchase()
        {
            _library.OnApple = true;
            _library.OnGoogle = false;
            Open();
            Assert.AreEqual("apple " + Token, _library.AccountToken);
            _library.SayPending(new PendingOrder(CartOf(Pack), new AppleInfo("2000000001", "signed-a")));
            _library.SayPending(new PendingOrder(CartOf(Pack), new AppleInfo("2000000001", "signed-b")));
            _library.SayPending(new PendingOrder(CartOf(Pack), new AppleInfo("2000000002", "signed-c")));
            CollectionAssert.AreEqual(new[] { "paid apple ege_hatti_pack signed-a", "paid apple ege_hatti_pack signed-a", "paid apple ege_hatti_pack signed-c" }, _listener.Said,
                "signed again, but the same claim: its idempotency key may not carry another payload");
            _library.SayPending(new PendingOrder(CartOf(Gold), new AppleInfo("2000000003", null)));
            Assert.AreEqual("stopped altin_kucuk Failed", _listener.Said[3], "nothing to prove it with");

            _library.Payments = false;
            Assert.IsTrue(_front.Buy(Gold));
            Assert.AreEqual("stopped altin_kucuk NotAllowed", _listener.Said[4]);
            Assert.AreEqual(0, _library.Opened.Count, "no window where payments are switched off");
        }

        [TestCase(PurchaseFailureReason.UserCancelled, StoreFrontStop.Cancelled)]
        [TestCase(PurchaseFailureReason.PurchasingUnavailable, StoreFrontStop.NotAllowed)]
        [TestCase(PurchaseFailureReason.PaymentDeclined, StoreFrontStop.Failed)]
        [TestCase(PurchaseFailureReason.Unknown, StoreFrontStop.Failed)]
        public void Stop_IsToldOnceAndOnlyForAWindowThatWasOpen(PurchaseFailureReason reason, StoreFrontStop stop)
        {
            Open();
            _library.SayFailed(Gold, reason);
            Assert.AreEqual(0, _listener.Said.Count, "nobody asked");
            _front.Buy(Gold);
            _library.SayFailed("some-token", reason);
            _library.SayFailed(Gold, reason);
            CollectionAssert.AreEqual(new[] { "stopped altin_kucuk " + stop }, _listener.Said);
        }

        /// <summary>Bought once with this store account, for another company: the pack is handed over and the backend restores it.</summary>
        [Test]
        public void OwnedPack_IsBroughtBackInsteadOfAnError()
        {
            Open();
            var asks = _library.PurchaseAsks;
            _front.Buy(Pack);
            _library.SayFailed(Pack, PurchaseFailureReason.DuplicateTransaction);
            Assert.AreEqual(asks + 1, _library.PurchaseAsks);
            Assert.AreEqual(0, _listener.Said.Count);
            _library.SayPurchases(None, new[] { Confirmed(Pack, "token-0") });
            CollectionAssert.AreEqual(new[] { "paid google ege_hatti_pack token-0" }, _listener.Said);
            _front.Finish(_listener.Bought[0]);
            Assert.AreEqual(0, _library.Confirmed.Count, "it is finished already");

            _listener.Said.Clear();
            _front.Buy(Pack);
            _library.SayFailed(Pack, PurchaseFailureReason.DuplicateTransaction);
            _library.SayPurchases(None, Nothing);
            CollectionAssert.AreEqual(new[] { "stopped ege_hatti_pack Failed" }, _listener.Said, "not found: the button comes back");
            _front.Buy(Pack);
            _library.SayFailed(Pack, PurchaseFailureReason.DuplicateTransaction);
            _library.SayNoPurchases();
            Assert.AreEqual(2, _listener.Said.Count);
        }

        [Test]
        public void Restore_ReportsWhatCameBackAndThenEnds()
        {
            Open();
            _front.Restore();
            Assert.AreEqual(1, _library.Restores);
            _library.SayPurchases(None, new[] { Confirmed(Pack, "token-0") });
            Assert.AreEqual(0, _listener.Said.Count, "a list from before the store said yes does not count");
            var asks = _library.PurchaseAsks;
            _library.RestoreAnswer(true, null);
            Assert.AreEqual(asks + 1, _library.PurchaseAsks);
            _library.SayPurchases(new[] { Pending(Gold, "token-2") }, new[] { Confirmed(Pack, "token-0"), Confirmed("old_product", "token-9") });
            CollectionAssert.AreEqual(new[] { "paid google altin_kucuk token-2", "paid google ege_hatti_pack token-0", "restored True" }, _listener.Said, "a product the game does not know is left alone");
            _library.SayPurchases(None, new[] { Confirmed(Pack, "token-0") });
            Assert.AreEqual(3, _listener.Said.Count, "over");

            _front.Restore();
            _library.RestoreAnswer(false, "cancelled");
            Assert.AreEqual("restored False", _listener.Said[3]);
            _library.SayDisconnected();
            _front.Restore();
            Assert.AreEqual("restored False", _listener.Said[_listener.Said.Count - 1], "not connected");
        }

        [Test]
        public void WaitingPayment_IsShownAndDroppedWhenItIsDeclined()
        {
            Open();
            _front.Buy(Gold);
            _library.SayDeferred(Gold);
            CollectionAssert.AreEqual(new[] { "pending altin_kucuk" }, _listener.Said);
            _library.SayPurchases(None, Nothing, new DeferredOrder(CartOf(Gold), new GoogleInfo("token-3")));
            Assert.AreEqual("pending altin_kucuk", _listener.Said[1], "still waiting");
            _library.SayPurchases(None, Nothing);
            Assert.AreEqual("stopped altin_kucuk Cancelled", _listener.Said[2]);

            // Apple does not list them: silence is no answer there.
            _library.OnGoogle = false;
            _library.OnApple = true;
            _library.SayDeferred(Gold);
            _library.SayPurchases(None, Nothing);
            Assert.AreEqual(4, _listener.Said.Count);
        }
    }
}
