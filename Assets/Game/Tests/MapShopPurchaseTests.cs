using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>Buying in the shop: one confirmed tap one command, only the server's word shows a purchase.</summary>
    public sealed class MapShopPurchaseTests
    {
        const string Offer = "offer_a";
        readonly List<(string Name, IReadOnlyDictionary<string, object> Request)> _sent = new List<(string, IReadOnlyDictionary<string, object>)>();
        readonly List<Dictionary<string, object>> _offers = new List<Dictionary<string, object>>();
        readonly List<Dictionary<string, object>> _fleet = new List<Dictionary<string, object>>();
        Action<object> _answer;
        Action<Exception> _fail;
        bool _readsFail;
        int _completed;
        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            Clear();
            ClientConnectionAuthorization.ApproveForTests();
            _sent.Clear();
            _offers.Clear();
            _fleet.Clear();
            _answer = null;
            _fail = null;
            _readsFail = false;
            _completed = 0;
            _offers.Add(Row(Offer, "buyTruckWithDriver", "8000000"));
            _offers.Add(Row("offer_b", "hireDriver", "500000"));
            _fleet.Add(Asset("starter_truck", "truck", "06 LX 001"));
            _fleet.Add(Asset("starter_driver", "driver", "Can B."));
        }

        [TearDown]
        public void TearDown()
        {
            Clear();
            if (_settings != null)
                UnityEngine.Object.DestroyImmediate(_settings);
        }

        static void Clear()
        {
            MapShopStore.ClearOverride();
            MapFleetStore.ClearOverride();
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            FirebaseClient.ResetForTests();
        }

        void SignIn()
        {
            var reads = new ClientReadSession();
            reads.SetAsyncInvoker((name, payload, ok, fail) =>
            {
                if (_readsFail)
                    fail(new TimeoutException());
                else
                    ok(Envelope(Map("hasCompany", true, "companyId", "co_a", "items", (name == ClientCallableCatalog.GetMyFleetState ? _fleet : _offers).ToArray(), "nextCursor", null)));
            });
            var commands = new ClientCommandSession();
            commands.SetAsyncInvoker((name, request, ok, fail) =>
            {
                _sent.Add((name, request));
                _answer = ok;
                _fail = fail;
            });
            _settings = UnityEngine.ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator, ClientProtocol.DemoProjectId, "local-app", "fake-api-key", "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort, ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin, ClientProtocol.FunctionsRegion);
            var ready = new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "ready");
            ClientJobsRuntime.BindForTests(ready, reads, _settings);
            MapFleetStateRead.HandleAuth("uid-a", ready, reads);
            MapAcquisitionOffersRead.HandleAuth("uid-a", ready, reads, commands);
            MapShopPurchase.HandleAuth("uid-a", ready, commands);
            MapFleetStateRead.RequestTrustedRefresh();
            MapShopPurchase.Completed += () => _completed++;
        }

        MapShopOffer Listed(string id = Offer)
        {
            return Array.Find(MapShopStore.Current.Offers, offer => offer.OfferId == id);
        }

        void Open()
        {
            SignIn();
            MapAcquisitionOffersRead.OpenShop();
        }

        void Bought()
        {
            _offers[0]["status"] = "consumed";
            _offers[0]["eligible"] = false;
            _fleet.Add(Asset("t2", "truck", "06 LX 002"));
            _fleet.Add(Asset("d2", "driver", "Elif S."));
        }

        [Test]
        public void OneTap_SendsOnlyTheOfferId_AndTheCelebrationShowsTheFleetsPlateAndName()
        {
            Open();
            Assert.AreEqual(0, _sent.Count, "both kinds are on offer: nothing to ask for");
            var offer = Listed();
            Assert.IsTrue(MapShopPurchase.TryBuy(offer));
            Assert.IsTrue(MapShopPurchase.Busy);
            Assert.IsFalse(MapShopPurchase.TryBuy(offer), "second tap while it is on its way");
            Assert.AreEqual(1, _sent.Count);
            Assert.AreEqual("buyTruckWithDriver", _sent[0].Name);
            var payload = (IReadOnlyDictionary<string, object>)_sent[0].Request["payload"];
            Assert.AreEqual(1, payload.Count);
            Assert.AreEqual(Offer, payload["offerId"]);
            Assert.IsFalse(MapShopPurchase.TryReceipt(out _), "nothing is shown before the server answers");

            Bought();
            _answer(Envelope(Answer()));
            Assert.IsTrue(MapShopPurchase.TryReceipt(out var receipt));
            Assert.AreEqual("06 LX 002", receipt.Plate);
            Assert.AreEqual("Elif S.", receipt.DriverName);
            Assert.AreEqual(1, _completed);
            Assert.IsFalse(MapShopPurchase.TryBuy(offer));
            Assert.AreEqual(1, MapShopPurchase.Commands);
        }

        [Test]
        public void AfterAPurchase_TheServerIsAskedOnceForTheNextOffer()
        {
            Open();
            MapShopPurchase.TryBuy(Listed());
            Bought();
            _answer(Envelope(Answer()));
            Assert.AreEqual(2, _sent.Count);
            Assert.AreEqual("refreshMyAcquisitionOffers", _sent[1].Name);
            Assert.AreEqual(0, ((IReadOnlyDictionary<string, object>)_sent[1].Request["payload"]).Count, "no content: the server decides");
            Assert.IsTrue(MapAcquisitionOffersRead.Refreshing);
            _offers.Insert(0, Row("offer_c", "buyTruckWithDriver", "12000000"));
            _answer(Envelope(Map("created", 1, "offers", new object[0])));
            Assert.IsFalse(MapAcquisitionOffersRead.Refreshing);
            Assert.AreEqual("12000000", Listed("offer_c").Price);
            Assert.AreEqual(2, _sent.Count);
        }

        [Test]
        public void AnEmptyShop_AsksOncePerOpening_AlsoWhenTheServerHasNothing()
        {
            _offers.Clear();
            Open();
            Assert.AreEqual(1, _sent.Count);
            Assert.AreEqual(MapShopStatus.Loading, MapShopStore.Current.Status);
            _answer(Envelope(Map("created", 0, "offers", new object[0])));
            Assert.AreEqual(MapShopStatus.Empty, MapShopStore.Current.Status);
            Assert.AreEqual(1, _sent.Count, "not again by itself");
        }

        [Test]
        public void AnExpiredOffer_IsReplaced_AndALostRefreshOffersTryAgain()
        {
            _offers[0]["expired"] = true;
            _offers[1]["expired"] = true;
            Open();
            Assert.AreEqual(1, _sent.Count);
            _fail(new TimeoutException());
            Assert.AreEqual(MapShopStatus.Error, MapShopStore.Current.Status);
            Assert.AreEqual(1, _sent.Count);
            MapAcquisitionOffersRead.OpenShop();
            Assert.AreEqual(2, _sent.Count, "the player's Try again");
        }

        [Test]
        public void LostConnection_NotBought_GivesTheButtonBack_AndTheNextTapKeepsTheKey()
        {
            Open();
            MapShopPurchase.TryBuy(Listed());
            _fail(new TimeoutException());
            Assert.AreEqual(1, _sent.Count, "never sent again by itself");
            Assert.IsFalse(MapShopPurchase.Busy);
            Assert.IsFalse(MapShopPurchase.TryReceipt(out _));
            Assert.AreEqual(OpsContent.ClaimLost, MapShopPurchase.MessageFor(Offer));
            Assert.IsTrue(MapShopPurchase.TryBuy(Listed()));
            Assert.AreEqual(_sent[0].Request["idempotencyKey"], _sent[1].Request["idempotencyKey"]);
        }

        [Test]
        public void LostConnection_ButBought_ShowsThePurchaseFromTheReads()
        {
            Open();
            MapShopPurchase.TryBuy(Listed());
            Bought();
            _fail(new TimeoutException());
            Assert.IsTrue(MapShopPurchase.TryReceipt(out var receipt));
            Assert.AreEqual("06 LX 002", receipt.Plate);
            Assert.AreEqual("Elif S.", receipt.DriverName);
            Assert.AreEqual(1, MapShopPurchase.Commands);
        }

        [Test]
        public void LostConnection_AndTheReadsFailToo_ShowsNoPurchase_AndKeepsTheKey()
        {
            Open();
            var offer = Listed();
            MapShopPurchase.TryBuy(offer);
            _readsFail = true;
            _fail(new TimeoutException());
            Assert.IsFalse(MapShopPurchase.TryReceipt(out _));
            Assert.IsFalse(MapShopPurchase.Busy);
            Assert.IsTrue(MapShopPurchase.TryBuy(offer));
            Assert.AreEqual(_sent[0].Request["idempotencyKey"], _sent[1].Request["idempotencyKey"]);
        }

        [TestCase("INSUFFICIENT_FUNDS", OpsContent.ShopFundsMessage)]
        [TestCase("OFFER_EXPIRED", OpsContent.ShopExpiredMessage)]
        [TestCase("OFFER_CONSUMED", OpsContent.ShopConsumedMessage)]
        [TestCase("LIVE_HOLD", OpsContent.ErrorLiveHold)]
        public void ARefusal_NamesItsReason_AndShowsNoPurchase(string code, string key)
        {
            Open();
            MapShopPurchase.TryBuy(Listed());
            if (code == "OFFER_CONSUMED")
                Bought();
            _fail(new ClientCommandException(code));
            Assert.AreEqual(key, MapShopPurchase.MessageFor(Offer));
            Assert.IsFalse(MapShopPurchase.TryReceipt(out _));
            Assert.AreEqual(0, _completed);
            Assert.AreEqual(1, MapShopPurchase.Commands);
        }

        [Test]
        public void AnOfferTheServerCallsIneligible_SendsNothing()
        {
            _offers[0]["eligible"] = false;
            _offers[0]["ineligibilityCode"] = "ACQUISITION_LEVEL_REQUIRED";
            Open();
            Assert.IsTrue(Listed().LevelLocked);
            Assert.IsFalse(MapShopPurchase.TryBuy(Listed()));
            Assert.AreEqual(0, _sent.Count);
        }

        [Test]
        public void AnotherPlayersLateAnswer_IsIgnored()
        {
            Open();
            MapShopPurchase.TryBuy(Listed());
            var late = _answer;
            MapShopPurchase.SignOut();
            late(Envelope(Answer()));
            Assert.IsFalse(MapShopPurchase.TryReceipt(out _));
            Assert.IsFalse(MapShopPurchase.Busy);
        }

        [Test]
        public void TheDemo_SellsATruckOnce_PaysFromTheDemoBalance_AndSendsNothing()
        {
            var before = long.Parse(MapDispatchDemo.BalanceMinor);
            var offer = MapShopDemo.Shop().Offers[0];
            Assert.IsTrue(offer.Eligible);
            Assert.IsTrue(MapShopPurchase.TryBuy(offer));
            Assert.IsTrue(MapShopPurchase.TryReceipt(out var receipt));
            Assert.AreEqual(before - 8000000, long.Parse(MapDispatchDemo.BalanceMinor));
            Assert.IsTrue(MapFleetDemo.Fleet().TryGet(receipt.TruckId, out var truck));
            Assert.AreEqual(receipt.Plate, truck.Plate);
            Assert.IsTrue(MapDispatchDemo.Fleet.TryGet(receipt.DriverId, out _));
            MapShopPurchase.Dismiss();
            Assert.IsFalse(MapShopPurchase.TryBuy(offer), "the sold offer is gone");
            Assert.IsTrue(MapShopDemo.Shop().Offers[0].ShortOfFunds);
            Assert.AreEqual(0, MapShopPurchase.Commands);
        }

        [Test]
        public void TheBalance_CountsDownOnlyAfterAPurchase()
        {
            var count = new MapHudCountUp(value => value.ToString());
            count.Present("co", true, 95000, "95000", true);
            Assert.AreEqual("15000", count.Present("co", true, 15000, "15000", true), "any other drop shows at once");
            count.Present("other", true, 95000, "95000", true);
            count.AllowDown();
            count.Present("other", true, 95000, "95000", true);
            Assert.AreEqual("95000", count.Present("other", true, 15000, "15000", true));
            var last = 95000L;
            for (var i = 0; i < 200 && count.Running; i++)
            {
                count.Tick(0.05f);
                Assert.LessOrEqual(count.ShownValue, last);
                last = count.ShownValue;
            }

            Assert.AreEqual("15000", count.ShownText);
        }

        static Dictionary<string, object> Answer()
        {
            return Map("offerId", Offer, "kind", "buyTruckWithDriver", "targetId", "t2", "status", "consumed", "price", "8000000",
                "currency", "LGC", "scale", 2, "balance", "100", "truckId", "t2", "driverId", "d2");
        }

        static Dictionary<string, object> Row(string id, string kind, string price)
        {
            return Map("offerId", id, "kind", kind, "price", price, "currency", "LGC", "scale", 2, "requiredLevel", 3,
                "status", "available", "expired", false, "eligible", true, "ineligibilityCode", null);
        }

        static Dictionary<string, object> Asset(string id, string kind, string identity)
        {
            return Map("assetId", id, "kind", kind, "catalogId", "lc_starter_" + kind, "status", "operational", "available", true,
                "assignmentId", null, kind == "truck" ? "plate" : "driverName", identity);
        }

        static Dictionary<string, object> Envelope(object result)
        {
            return Map("protocolVersion", 1, "serverTime", "2026-12-22T09:00:00.000Z", "result", result);
        }

        static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>();
            for (var i = 0; i < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }
    }
}
