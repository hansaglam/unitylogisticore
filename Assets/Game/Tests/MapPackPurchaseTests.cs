using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// STORE_PURCHASE_CONTRACT on the client: strict parsing, the claim's allowlist (the store and its evidence only), the
    /// read that waits for a store front, the snapshot made of the backend's numbers, and the purchase: one claim per report,
    /// "delivered" only after the backend's answer, nothing lost and nothing sent by a timer.
    /// </summary>
    public sealed class MapPackPurchaseTests
    {
        const string Uid = "player-store-test";
        const string Aegean = "ege_hatti_pack";
        const string Sea = "karadeniz_hatti_pack";
        const string Small = "altin_kucuk";

        sealed class Front : IStoreFront
        {
            public IStoreFrontListener Listener;
            public readonly List<string> Bought = new List<string>();
            public readonly List<string> Finished = new List<string>();
            public readonly List<StoreFrontProduct> Products = new List<StoreFrontProduct>();
            public string Token = "";
            public int Connects;
            public int Restores;
            public bool Opens = true;
            public string PriceText = "Test";

            public void Connect(string accountToken, StoreFrontProduct[] products, IStoreFrontListener listener)
            {
                Connects++;
                Token = accountToken;
                Listener = listener;
                Products.Clear();
                Products.AddRange(products);
            }

            public bool TryPrice(string productId, out string price)
            {
                price = PriceText;
                return price.Length > 0;
            }

            public bool Buy(string productId)
            {
                Bought.Add(productId);
                return Opens;
            }

            public void Restore() => Restores++;
            public void Finish(StoreFrontPurchase purchase) => Finished.Add(purchase.Evidence);
        }

        Front _front;
        ClientStoreSession _session;
        Dictionary<string, object> _state;
        readonly List<IReadOnlyDictionary<string, object>> _claims = new List<IReadOnlyDictionary<string, object>>();
        Action<object> _reply;
        Action<Exception> _refuse;
        ClientEnvironmentSettings _settings;
        int _reads;
        bool _readFails;
        double _now;

        [SetUp]
        public void SetUp()
        {
            Clean();
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(ClientBackendEnvironment.LocalEmulator, ClientProtocol.DemoProjectId, "local-app", "fake-api-key", "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort, ClientLocalEmulatorSecurity.AuthPort, ClientLocalEmulatorSecurity.FunctionsOrigin, ClientProtocol.FunctionsRegion);
            ClientJobsRuntime.BindForTests(Ready(), new ClientReadSession(), _settings);
            ClientConnectionAuthorization.ApproveForTests();
            _front = new Front();
            _state = State();
            _claims.Clear();
            _reads = 0;
            _readFails = false;
            _now = 100d;
            _session = new ClientStoreSession();
            _session.SetInvokers((name, payload, completed, failed) =>
            {
                _reads++;
                if (_readFails)
                    failed(new InvalidOperationException("offline"));
                else
                    completed(Envelope(_state));
            }, (name, request, completed, failed) =>
            {
                _claims.Add(request);
                _reply = completed;
                _refuse = failed;
            });
            MapPackPurchase.IsGuest = () => false;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
            Clean();
        }

        static void Clean()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientEmulatorLiveAuthorization.ResetForTests();
            StoreFronts.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapCityStateRead.ResetForTests();
            MapCityStore.ClearOverride();
            MapPackShopStore.ClearOverride();
        }

        void Open(bool prices = true)
        {
            MapPackShopRead.Clock = () => _now;
            MapPackShopRead.UseSessionForTests(_session);
            StoreFronts.Register(_front);
            MapPackShopRead.HandleAuth(Uid, Ready());
            if (prices)
                _front.Listener.PricesChanged();
        }

        static MapPackShopSnapshot Shop => MapPackShopStore.Current;
        static MapPack PackOf(string id) => Shop.TryPack(id, out var pack) ? pack : null;
        static StoreFrontPurchase Paid(string productId, string evidence) => new StoreFrontPurchase(ClientStoreRequests.Apple, productId, evidence);

        // ----- the contract

        [Test]
        public void TheState_IsRead_AndABrokenOneIsRefusedWhole()
        {
            Assert.IsTrue(ClientStoreParser.TryParseState(State(), out var state));
            Assert.AreEqual(2, state.Packs.Length);
            Assert.AreEqual("4360000", state.Packs[1].Offer.TotalMinor);
            Assert.AreEqual(ClientStoreCityOutcome.GoldReturn, state.Packs[1].Offer.Cities[1].Outcome);
            Assert.AreEqual(10, state.Packs[1].Offer.Cities[1].GoldReturn);
            Assert.AreEqual("620000", state.Refunds[0].OwedMinor);
            Assert.IsTrue(ClientStoreParser.IsNotReady(new Dictionary<string, object> { { "hasCompany", true }, { "economyReady", false } }));

            var extra = State();
            extra["later"] = "field";
            Assert.IsTrue(ClientStoreParser.TryParseState(extra, out _), "unknown fields are tolerated");
            Refuses(s => ((Dictionary<string, object>)((List<object>)s["packs"])[0])["status"] = "sold", "an unknown status");
            Refuses(s => ((Dictionary<string, object>)((List<object>)s["packs"])[0]).Remove("offer"), "a pack for sale without its offer");
            Refuses(s => s["goldBalance"] = -1L, "a negative wallet");
            Refuses(s => s.Remove("accountToken"), "no pseudonym");
            Refuses(s => ((Dictionary<string, object>)((List<object>)s["goldProducts"])[0])["status"] = "closed", "an unknown sale status");

            var early = State();
            early["headquartersRequired"] = true;
            foreach (Dictionary<string, object> pack in (List<object>)early["packs"])
                pack.Remove("offer");
            Assert.IsTrue(ClientStoreParser.TryParseState(early, out state), "before the headquarters no offer comes");
        }

        static void Refuses(Action<Dictionary<string, object>> breakIt, string why)
        {
            var state = State();
            breakIt(state);
            Assert.IsFalse(ClientStoreParser.TryParseState(state, out _), why);
        }

        [Test]
        public void AClaim_CarriesTheStoreAndItsEvidence_AndNothingElse()
        {
            var good = ClientStoreRequests.ClaimPayload("apple", "proof");
            Assert.IsTrue(ClientStoreRequests.TryValidateCommandRequest("claimStorePurchase", ClientValue.CommandRequest("key_1", good)));
            foreach (var field in new[] { "productId", "price", "uid", "gold", "cityId" })
            {
                var more = ClientStoreRequests.ClaimPayload("apple", "proof");
                more[field] = "x";
                Assert.IsFalse(ClientStoreRequests.TryValidateCommandRequest("claimStorePurchase", ClientValue.CommandRequest("key_1", more)), field);
            }

            foreach (var evidence in new[] { "", "two words", "\u00FC", new string('a', ClientStoreRequests.MaxEvidence + 1) })
                Assert.IsFalse(ClientStoreRequests.TryValidateCommandRequest("claimStorePurchase", ClientValue.CommandRequest("key_1", ClientStoreRequests.ClaimPayload("apple", evidence))));
            Assert.IsFalse(ClientStoreRequests.TryValidateCommandRequest("claimStorePurchase", ClientValue.CommandRequest("key_1", ClientStoreRequests.ClaimPayload("steam", "proof"))));
            Assert.IsFalse(ClientStoreRequests.TryValidateReadRequest(new Dictionary<string, object> { { "protocolVersion", 1 }, { "price", "1" } }));
        }

        [Test]
        public void GoldForACity_IsSaidInThePayload_AndItsAnswerHasNoLgc()
        {
            var request = ClientValue.CommandRequest("key_1", ClientCityRequests.GoldPayload("tr-04-agri"));
            Assert.IsTrue(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, request));
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.SelectHeadquarters, request), "a headquarters is not bought");
            var other = ClientCityRequests.GoldPayload("tr-04-agri");
            other["payWith"] = "lgc";
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, ClientValue.CommandRequest("key_1", other)));
            Assert.IsTrue(ClientCityParser.TryParseUnlock(new Dictionary<string, object>
            {
                { "cityId", "tr-04-agri" }, { "payWith", "gold" }, { "goldPrice", 10L }, { "goldBalance", 25L }, { "operationId", "op" }, { "openCityCount", 4L }
            }, out var unlock));
            Assert.IsTrue(unlock.ByGold);
            Assert.AreEqual(25, unlock.GoldBalance);
            Assert.AreEqual("", unlock.PriceMinor);
        }

        [Test]
        public void OpeningWithGold_SaysSoOnce_AndTheWalletIsReadAgain()
        {
            Open();
            var sent = new List<IReadOnlyDictionary<string, object>>();
            var cities = new ClientCitySession();
            cities.SetInvokers((name, payload, completed, failed) => completed(Envelope(new Dictionary<string, object>
            {
                { "headquartersCityId", "tr-06-ankara" }, { "rulesVersion", "city_unlock_v1" }, { "currency", "LGC" }, { "scale", 2L },
                {
                    "cities", new List<object>
                    {
                        new Dictionary<string, object>
                        {
                            { "cityId", "tr-06-ankara" }, { "open", true }, { "ring", null }, { "price", null }, { "requiredLevel", null },
                            { "freeNeighbour", false }, { "firstDeliveryBonus", null }, { "firstDeliveryBonusPaid", false }
                        },
                        new Dictionary<string, object>
                        {
                            { "cityId", "tr-04-agri" }, { "open", false }, { "ring", 4L }, { "price", "2480000" }, { "requiredLevel", 8L },
                            { "freeNeighbour", false }, { "firstDeliveryBonus", "620000" }, { "firstDeliveryBonusPaid", false }
                        }
                    }
                }
            })), (name, request, completed, failed) =>
            {
                sent.Add(request);
                completed(Envelope(new Dictionary<string, object>
                {
                    { "cityId", "tr-04-agri" }, { "payWith", "gold" }, { "goldPrice", 10L }, { "goldBalance", 25L }, { "operationId", "op" }, { "openCityCount", 4L }
                }));
            });
            MapCityStateRead.UseSessionForTests(cities);
            MapCityStateRead.HandleAuth(Uid, Ready());
            var reads = _reads;
            MapCityCommandOutcome outcome = default;
            MapCityCommands.UnlockCityWithGold("tr-04-agri", o => outcome = o);
            Assert.IsTrue(outcome.Ok, outcome.Fault + " " + outcome.DetailsCode);
            Assert.AreEqual(1, sent.Count);
            Assert.IsTrue(ClientValue.TryMap(sent[0]["payload"], out var payload));
            Assert.AreEqual("gold", ClientValue.Get(payload, "payWith"));
            Assert.AreEqual(25, outcome.Unlock.GoldBalance);
            Assert.AreEqual(reads + 1, _reads, "the packs' offers depend on the open cities");
        }

        // ----- the read and the snapshot

        [Test]
        public void WithoutAStoreFront_NothingIsReadAndNothingIsSold()
        {
            MapPackShopRead.UseSessionForTests(_session);
            MapPackShopRead.HandleAuth(Uid, Ready());
            MapPackShopRead.TryRefresh();
            MapPackShopRead.RequestTrustedRefresh();
            Assert.AreEqual(0, _reads);
            Assert.AreEqual(MapPackShopStatus.Unconfigured, Shop.Status);
            Assert.IsFalse(MapPackPurchase.TryBuy(Sea));
        }

        [Test]
        public void TheShop_ShowsTheBackendsNumbers_AndTheStoresPrices()
        {
            Open(false);
            Assert.AreEqual(1, _reads);
            Assert.AreEqual("token-1", _front.Token, "the store gets the pseudonym only");
            Assert.AreEqual(3, _front.Products.Count);
            Assert.IsFalse(_front.Products[0].Consumable, "a pack is kept");
            Assert.IsTrue(_front.Products[2].Consumable, "Gold is used up");
            Assert.AreEqual(MapPackShopStatus.Loading, Shop.Status, "the prices are on their way");
            _front.Listener.PricesChanged();
            Assert.AreEqual(MapPackShopStatus.Ready, Shop.Status);
            var sea = PackOf("karadeniz_hatti_v1");
            Assert.AreEqual("4360000", sea.TotalMinor);
            Assert.AreEqual("2500000", sea.BaseMinor);
            Assert.AreEqual(30, sea.TotalGold);
            Assert.AreEqual("Test", sea.Price);
            Assert.AreEqual(MapPackCityOutcome.Credit, sea.Cities[0].Outcome);
            Assert.AreEqual(MapPackCityOutcome.GoldReturn, sea.Cities[1].Outcome);
            Assert.AreEqual(5, Shop.Products[0].DeductionGold);
            Assert.AreEqual(15, Shop.Products[0].TotalGold);
            Assert.AreEqual("ege_hatti_v1", Shop.Refund.PackId);
            Assert.AreEqual("620000", Shop.Refund.OwedMinor);
            Assert.IsTrue(Shop.CanBuy(sea));
        }

        [Test]
        public void WithoutPrices_TheShopStillOpens_AndNothingCanBeBought()
        {
            _front.PriceText = "";
            Open(false);
            _now += MapPackShopRead.PriceSeconds;
            MapPackShopRead.TryRefresh();
            Assert.AreEqual(MapPackShopStatus.Ready, Shop.Status, "it does not wait for the store for ever");
            Assert.IsFalse(Shop.CanBuy(PackOf("karadeniz_hatti_v1")));
        }

        [Test]
        public void ABrokenAnswer_HidesThePacks_AndAFailedReadSaysSo()
        {
            _readFails = true;
            Open(false);
            Assert.AreEqual(MapPackShopStatus.Error, Shop.Status);
            MapPackShopRead.TryRefresh();
            Assert.AreEqual(1, _reads, "never a tight loop");
            _readFails = false;
            MapPackShopStore.Retry();
            Assert.AreEqual(2, _reads);
            Assert.AreEqual(MapPackShopStatus.Loading, Shop.Status);
            _front.Listener.PricesChanged();
            _readFails = true;
            MapPackShopRead.RequestTrustedRefresh();
            Assert.AreEqual(MapPackShopStatus.Ready, Shop.Status, "a failed second read keeps what is known");
            _readFails = false;
            _state["packs"] = "?";
            MapPackShopRead.RequestTrustedRefresh();
            Assert.AreEqual(MapPackShopStatus.Unconfigured, Shop.Status);
        }

        [Test]
        public void BeforeTheHeadquarters_NothingIsSold_AndTheStoreIsNotAsked()
        {
            _state["headquartersRequired"] = true;
            foreach (Dictionary<string, object> pack in (List<object>)_state["packs"])
                pack.Remove("offer");
            Open(false);
            Assert.AreEqual(0, _front.Connects);
            Assert.AreEqual(MapPackShopStatus.Unconfigured, Shop.Status);
        }

        [Test]
        public void AnOwnedPack_ShowsWhatItBrought()
        {
            var pack = (Dictionary<string, object>)((List<object>)_state["packs"])[0];
            pack.Remove("offer");
            pack["status"] = "owned";
            pack["owned"] = new Dictionary<string, object>
            {
                { "grantedAt", "2026-12-25T10:00:00.000Z" }, { "restored", true }, { "openedCityIds", Ids("tr-45-manisa") },
                { "creditedCityIds", Ids() }, { "lgc", "0" }, { "gold", 0L }
            };
            Open();
            var aegean = PackOf("ege_hatti_v1");
            Assert.IsTrue(aegean.Owned);
            Assert.IsTrue(aegean.Restored);
            Assert.AreEqual(1, aegean.OpenCityCount);
            Assert.AreEqual(MapPackCityOutcome.Open, aegean.Cities[0].Outcome);
            Assert.AreEqual(MapPackCityOutcome.AlreadyOpen, aegean.Cities[1].Outcome);
            Assert.IsFalse(Shop.CanBuy(aegean));
        }

        // ----- the purchase

        [Test]
        public void APurchase_IsClaimedOnce_AndToldDeliveredOnlyAfterTheAnswer()
        {
            Open();
            Assert.IsTrue(MapPackPurchase.TryBuy(Sea));
            Assert.AreEqual(MapPurchasePhase.Opening, Shop.PhaseOf(Sea));
            Assert.IsFalse(MapPackPurchase.TryBuy(Sea), "a second tap opens no second window");
            Assert.IsFalse(MapPackPurchase.TryBuy(Small), "one pay window at a time");
            Assert.AreEqual(1, _front.Bought.Count);

            _front.Listener.Paid(Paid(Sea, "proof-1"));
            _front.Listener.Paid(Paid(Sea, "proof-1"));
            Assert.AreEqual(1, _claims.Count, "said twice by the store, sent once");
            Assert.AreEqual(MapPurchasePhase.Verifying, Shop.PhaseOf(Sea));
            Assert.AreEqual(0, _front.Finished.Count, "not before the backend's answer");
            Assert.IsFalse(MapPackPurchase.HasGrant);

            var reads = _reads;
            _reply(Envelope(Grant("granted", Sea, "karadeniz_hatti_v1")));
            CollectionAssert.AreEqual(new[] { "proof-1" }, _front.Finished);
            Assert.AreEqual(reads + 1, _reads, "the store is read again");
            Assert.AreEqual(MapPurchasePhase.None, Shop.PhaseOf(Sea));
            Assert.IsTrue(MapPackPurchase.GrantAsked);
            var grant = MapPackPurchase.TakeGrant();
            Assert.AreEqual("4360000", grant.LgcMinor);
            Assert.AreEqual(30, grant.Gold, "the backend's total");
            Assert.AreEqual(1, grant.OpenedCities);
            Assert.IsFalse(MapPackPurchase.HasGrant);
        }

        [Test]
        public void ACancelledWindow_SaysNothing_AFailedOneSaysSo()
        {
            Open();
            MapPackPurchase.TryBuy(Sea);
            _front.Listener.Stopped(Sea, StoreFrontStop.Cancelled);
            Assert.AreEqual(MapPurchasePhase.None, Shop.PhaseOf(Sea));
            Assert.AreEqual("", Shop.MessageKey);
            MapPackPurchase.TryBuy(Sea);
            _front.Listener.Stopped(Sea, StoreFrontStop.Failed);
            Assert.AreEqual(OpsContent.StoreMessageFailed, Shop.MessageKey);
            Assert.AreEqual(Sea, Shop.MessageProductId);
            MapPackPurchase.TryBuy(Sea);
            Assert.AreEqual("", Shop.MessageKey, "a new try drops the old line");
            _front.Listener.Stopped(Sea, StoreFrontStop.NotAllowed);
            Assert.AreEqual(OpsContent.StoreMessageNotAllowed, Shop.MessageKey);
            _front.Opens = false;
            Assert.IsFalse(MapPackPurchase.TryBuy(Sea));
            Assert.AreEqual(MapPurchasePhase.None, Shop.PhaseOf(Sea));
            Assert.AreEqual(0, _claims.Count);
        }

        [Test]
        public void ALostAnswer_KeepsThePurchase_AndNoTimerSendsItAgain()
        {
            Open();
            MapPackPurchase.TryBuy(Sea);
            _front.Listener.Paid(Paid(Sea, "proof-1"));
            _refuse(new TimeoutException());
            Assert.AreEqual(MapPurchasePhase.Waiting, Shop.PhaseOf(Sea));
            Assert.AreEqual(0, _front.Finished.Count, "the store still holds it");
            Assert.IsTrue(Shop.CanBuy(PackOf("ege_hatti_v1")), "a waiting purchase holds only its own product");
            Assert.IsFalse(MapPackPurchase.TryBuy(Sea), "and is not paid twice");
            _now += 1000d;
            for (var i = 0; i < 5; i++)
                MapPackShopRead.TryRefresh();
            Assert.AreEqual(1, _claims.Count);

            var connects = _front.Connects;
            MapPackPurchase.Returned();
            Assert.AreEqual(connects + 1, _front.Connects, "the store is asked what it still holds");
            Assert.AreEqual(1, _claims.Count);
            _front.Listener.Paid(Paid(Sea, "proof-1"));
            Assert.AreEqual(2, _claims.Count);
            Assert.AreEqual(_claims[0]["idempotencyKey"], _claims[1]["idempotencyKey"], "the same question again");
            _reply(Envelope(Grant("already_applied", Sea, "karadeniz_hatti_v1")));
            Assert.AreEqual(1, _front.Finished.Count);
            Assert.IsTrue(MapPackPurchase.HasGrant, "the first answer was lost: the player hears of it now");
        }

        [Test]
        public void EveryRefusal_HasItsOwnEnd()
        {
            Open();
            foreach (var (code, key, finished) in new[]
            {
                ("STORE_PURCHASE_USED", OpsContent.StoreMessageUsed, true),
                ("STORE_PURCHASE_REFUNDED", OpsContent.StoreMessageRefunded, false),
                ("STORE_EVIDENCE_INVALID", OpsContent.StoreMessageInvalid, false),
                ("STORE_PACK_ALREADY_OWNED", OpsContent.StoreMessageOwned, false),
                ("STORE_RESTORE_LIMIT", OpsContent.StoreMessageRestoreLimit, false)
            })
            {
                MapPackPurchase.TryBuy(Sea);
                _front.Finished.Clear();
                _front.Listener.Paid(Paid(Sea, "proof-" + code));
                _refuse(new ClientCommandException(code));
                Assert.AreEqual(key, Shop.MessageKey, code);
                Assert.AreEqual(finished ? 1 : 0, _front.Finished.Count, code);
                Assert.AreEqual(MapPurchasePhase.None, Shop.PhaseOf(Sea), code);
            }

            foreach (var code in new[] { "STORE_UNAVAILABLE", "HEADQUARTERS_REQUIRED", "FAILED_PRECONDITION", "COMMAND_RATE_LIMITED", "LIVE_HOLD" })
            {
                _front.Listener.Paid(Paid(Sea, "proof-wait"));
                _refuse(new ClientCommandException(code));
                Assert.AreEqual(MapPurchasePhase.Waiting, Shop.PhaseOf(Sea), code);
            }

            _front.Listener.Paid(Paid(Sea, "proof-wait"));
            _refuse(new ClientCommandException("STORE_PURCHASE_PENDING"));
            Assert.AreEqual(MapPurchasePhase.Pending, Shop.PhaseOf(Sea));
            Assert.IsFalse(MapPackPurchase.HasGrant);
        }

        /// <summary>The Functions SDK's own exception, as a real refusal arrives (25 Dec: every refusal read as "on its way").</summary>
        static Exception Refusal(Firebase.Functions.FunctionsErrorCode kind, string message)
        {
            return (Exception)Activator.CreateInstance(typeof(Firebase.Functions.FunctionsException),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, new object[] { kind, message }, null);
        }

        [Test]
        public void ARealRefusal_KeepsTheBackendsCode_InTheStoreAndAtACity()
        {
            Open();
            MapPackPurchase.TryBuy(Sea);
            _front.Listener.Paid(Paid(Sea, "proof-1"));
            _refuse(Refusal(Firebase.Functions.FunctionsErrorCode.FailedPrecondition, "STORE_PURCHASE_REFUNDED"));
            Assert.AreEqual(MapPurchasePhase.None, Shop.PhaseOf(Sea), "the button comes back");
            Assert.AreEqual(OpsContent.StoreMessageRefunded, Shop.MessageKey);

            MapPackPurchase.TryBuy(Sea);
            _front.Listener.Paid(Paid(Sea, "proof-2"));
            _refuse(Refusal(Firebase.Functions.FunctionsErrorCode.Unavailable, "The service is unavailable"));
            Assert.AreEqual(MapPurchasePhase.Waiting, Shop.PhaseOf(Sea), "no answer from the backend: it waits");

            var cities = new ClientCitySession();
            cities.SetInvokers(null, (name, request, completed, failed) => failed(Refusal(Firebase.Functions.FunctionsErrorCode.FailedPrecondition, "INSUFFICIENT_GOLD")));
            ClientCommandOutcome outcome = default;
            cities.CommandAsync(ClientCityCallables.UnlockCity, "tr-04-agri", Ready(), true, o => outcome = o, true);
            Assert.AreEqual("INSUFFICIENT_GOLD", outcome.DetailsCode);
            Assert.AreEqual(ClientCallableFault.NonRetryableCommand, outcome.Fault);
        }

        [Test]
        public void APendingPayment_ArrivesByItself_AndDoesNotInterrupt()
        {
            Open();
            MapPackPurchase.TryBuy(Small);
            _front.Listener.Pending(Small);
            Assert.AreEqual(MapPurchasePhase.Pending, Shop.PhaseOf(Small));
            Assert.AreEqual(0, _claims.Count);
            Assert.IsTrue(MapPackPurchase.TryBuy(Aegean), "other products stay for sale");
            _front.Listener.Stopped(Aegean, StoreFrontStop.Cancelled);
            _front.Listener.Paid(Paid(Small, "proof-gold"));
            Assert.AreEqual(1, _claims.Count);
            _reply(Envelope(Grant("granted", Small, null)));
            Assert.IsTrue(MapPackPurchase.HasGrant);
            Assert.IsFalse(MapPackPurchase.GrantAsked, "it waits for a calm screen");
            Assert.AreEqual(MapPurchasePhase.None, Shop.PhaseOf(Small));
        }

        [Test]
        public void SeveralHeldPurchases_GoOneAfterAnother()
        {
            Open();
            _front.Listener.Paid(Paid(Small, "proof-a"));
            _front.Listener.Paid(Paid(Small, "proof-b"));
            Assert.AreEqual(1, _claims.Count);
            _reply(Envelope(Grant("granted", Small, null)));
            Assert.AreEqual(2, _claims.Count);
            Assert.AreNotEqual(_claims[0]["idempotencyKey"], _claims[1]["idempotencyKey"]);
            _reply(Envelope(Grant("granted", Small, null)));
            CollectionAssert.AreEqual(new[] { "proof-a", "proof-b" }, _front.Finished);
        }

        [Test]
        public void Restore_EndsWhenTheBackendHasAnswered()
        {
            Open();
            Assert.IsTrue(MapPackPurchase.TryRestore());
            Assert.IsFalse(MapPackPurchase.TryRestore(), "one at a time");
            _front.Listener.RestoreEnded(true);
            Assert.AreEqual(MapRestorePhase.Nothing, MapPackPurchase.Restoring);

            MapPackPurchase.TryRestore();
            _front.Listener.Paid(Paid(Sea, "proof-1"));
            _front.Listener.RestoreEnded(true);
            Assert.AreEqual(MapRestorePhase.Working, MapPackPurchase.Restoring, "the backend decides");
            _reply(Envelope(Grant("restored", Sea, "karadeniz_hatti_v1")));
            Assert.AreEqual(MapRestorePhase.Done, MapPackPurchase.Restoring);
            Assert.IsTrue(MapPackPurchase.GrantAsked);

            MapPackPurchase.TryRestore();
            _front.Listener.RestoreEnded(false);
            Assert.AreEqual(MapRestorePhase.Failed, MapPackPurchase.Restoring);
            MapPackPurchase.ForgetRestore();
            Assert.AreEqual(MapRestorePhase.None, MapPackPurchase.Restoring);
        }

        [Test]
        public void AnotherAccount_StartsClean_AndTheOldAnswerIsIgnored()
        {
            Open();
            MapPackPurchase.TryBuy(Sea);
            _front.Listener.Paid(Paid(Sea, "proof-1"));
            var late = _reply;
            var old = _front.Listener;
            MapPackShopRead.HandleAuth("other-player", Ready());
            Assert.AreEqual(MapPurchasePhase.None, MapPackPurchase.PhaseOf(Sea));
            late(Envelope(Grant("granted", Sea, "karadeniz_hatti_v1")));
            Assert.AreEqual(0, _front.Finished.Count);
            Assert.IsFalse(MapPackPurchase.HasGrant);
            old.Paid(Paid(Sea, "proof-1"));
            Assert.AreEqual(1, _claims.Count, "the old connection no longer counts");
            MapPackShopRead.SignOut();
            Assert.AreEqual(MapPackShopStatus.Unconfigured, Shop.Status);
            Assert.IsNull(MapPackShopRead.Front);
        }

        [Test]
        public void ASample_BuysNothing_AndAGuestIsAskedFirst()
        {
            Open();
            var root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var asked = 0;
                MapPackPurchase.IsGuest = () =>
                {
                    asked++;
                    return true;
                };
                MapPackShopStore.Override(LogistiCore.EditorTools.MapPackShopFixtures.Sample());
                MapPackCheckout.Buy(root.transform, "sample_karadeniz");
                Assert.AreEqual(0, asked);
                MapPackShopStore.ClearOverride();
                MapPackCheckout.Buy(root.transform, Sea);
                Assert.AreEqual(1, asked);
                Assert.AreEqual(0, _front.Bought.Count, "first the guest is told");
                var dialog = root.GetComponentInChildren<MapPackGuestDialog>();
                Assert.IsNotNull(dialog);
                dialog.Buy.onClick.Invoke();
                CollectionAssert.AreEqual(new[] { Sea }, _front.Bought);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Settings → Account (§9): the row stands over Delete account while a store is connected, says on its own button how
        /// the restore went, and fits in three languages. Without a store the section is as it was.
        /// </summary>
        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void RestorePurchases_StandsOverDelete_OnlyWithAStore(float width, float height)
        {
            var root = new GameObject("RestoreRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            try
            {
                root.GetComponent<MapCommandShell>().Apply(width, height, new Rect(0f, 0f, width, height));
                var settings = AppSettingsPanel.Toggle(root.transform);
                settings.Fit(width, height);
                var restore = settings.AccountButton(AppSettingsPanel.AccountRestoreRow);
                Assert.IsFalse(restore.gameObject.activeSelf, "no store: no row");
                Open();
                settings.SetOpen(false);
                settings.SetOpen(true);
                settings.Fit(width, height);
                Assert.IsTrue(restore.gameObject.activeSelf);
                var row = settings.AccountRow(AppSettingsPanel.AccountRestoreRow);
                var delete = settings.AccountRow(AppSettingsPanel.AccountDeleteRow);
                Assert.IsTrue(delete.gameObject.activeSelf);
                Assert.Greater(row.offsetMin.y, delete.offsetMax.y - 0.01f, "Delete account stays the last");
                Assert.LessOrEqual(-delete.offsetMin.y, settings.ContentRect.rect.height, "inside the card's rows");
                Assert.IsFalse(settings.BodyScroll.vertical, "all in sight");
                var label = row.Find("Label").GetComponent<Text>();
                for (var i = 0; i < AppSettingsPanel.LanguageCount; i++)
                {
                    settings.Choose(i);
                    MapPackPurchase.ForgetRestore();
                    settings.SetOpen(true);
                    Fits(label);
                    restore.onClick.Invoke();
                    Assert.IsFalse(restore.interactable, "one restore at a time");
                    Fits(label);
                    _front.Listener.RestoreEnded(true);
                    settings.SetOpen(true);
                    settings.Fit(width, height);
                    Assert.IsTrue(restore.interactable);
                    Fits(label);
                    restore.onClick.Invoke();
                    _front.Listener.RestoreEnded(false);
                    settings.SetOpen(true);
                    Fits(label);
                }

                Assert.AreEqual(AppSettingsPanel.LanguageCount * 2, _front.Restores);
            }
            finally
            {
                LocaleService.TrySelect(LocaleCodes.English);
                Object.DestroyImmediate(root);
            }
        }

        static void Fits(Text label)
        {
            Assert.Greater(label.text.Length, 0);
            Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, label.text);
        }

        // ----- samples

        static ClientBackendStatus Ready()
        {
            return new ClientBackendStatus(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");
        }

        static Dictionary<string, object> Envelope(object result)
        {
            return new Dictionary<string, object> { { "protocolVersion", 1L }, { "serverTime", "2026-12-25T10:00:00.000Z" }, { "result", result } };
        }

        static List<object> Ids(params string[] ids) => new List<object>(ids);

        static Dictionary<string, object> City(string id, string outcome, object credit, object gold)
        {
            return new Dictionary<string, object> { { "cityId", id }, { "outcome", outcome }, { "credit", credit }, { "goldReturn", gold } };
        }

        static Dictionary<string, object> Offer(List<object> cities, long open, string lgc, string credit, string total, long gold, long back, long totalGold)
        {
            return new Dictionary<string, object>
            {
                { "cities", cities }, { "openCityCount", open }, { "baseLgc", lgc }, { "cityCreditLgc", credit }, { "deductionLgc", "0" },
                { "totalLgc", total }, { "gold", gold }, { "goldReturn", back }, { "deductionGold", 0L }, { "totalGold", totalGold }
            };
        }

        static Dictionary<string, object> State()
        {
            return new Dictionary<string, object>
            {
                { "hasCompany", true }, { "economyReady", true }, { "rulesVersion", "store_catalog_v1" }, { "accountToken", "token-1" },
                { "headquartersRequired", false }, { "currency", "LGC" }, { "scale", 2L }, { "goldBalance", 35L }, { "cityGoldPrice", 10L },
                { "lockedCityCount", 70L },
                {
                    "packs", new List<object>
                    {
                        new Dictionary<string, object>
                        {
                            { "packId", "ege_hatti_v1" }, { "productId", Aegean }, { "featured", false }, { "badgeId", null }, { "status", "refunded" },
                            { "cityIds", Ids("tr-45-manisa", "tr-09-aydin") },
                            { "offer", Offer(new List<object> { City("tr-45-manisa", "open", null, null), City("tr-09-aydin", "open", null, null) }, 2, "2000000", "0", "2000000", 0, 0, 0) }
                        },
                        new Dictionary<string, object>
                        {
                            { "packId", "karadeniz_hatti_v1" }, { "productId", Sea }, { "featured", true }, { "badgeId", null }, { "status", "available" },
                            { "cityIds", Ids("tr-67-zonguldak", "tr-52-ordu", "tr-28-giresun") },
                            {
                                "offer", Offer(new List<object>
                                {
                                    City("tr-67-zonguldak", "credit", "1860000", null), City("tr-52-ordu", "gold_return", null, 10L), City("tr-28-giresun", "open", null, null)
                                }, 1, "2500000", "1860000", "4360000", 20, 10, 30)
                            }
                        }
                    }
                },
                {
                    "goldProducts", new List<object>
                    {
                        new Dictionary<string, object> { { "productId", Small }, { "gold", 20L }, { "deductionGold", 5L }, { "totalGold", 15L }, { "status", "available" } }
                    }
                },
                {
                    "refunds", new List<object>
                    {
                        new Dictionary<string, object>
                        {
                            { "productId", Aegean }, { "refundedAt", "2026-12-25T09:00:00.000Z" }, { "full", true }, { "takenLgc", "1380000" }, { "owedLgc", "620000" },
                            { "takenGold", 0L }, { "owedGold", 0L }, { "closedCityIds", Ids("tr-45-manisa") }
                        }
                    }
                }
            };
        }

        static Dictionary<string, object> Grant(string outcome, string productId, string packId)
        {
            var pack = packId != null;
            return new Dictionary<string, object>
            {
                { "outcome", outcome }, { "productId", productId }, { "packId", packId }, { "badgeId", null }, { "grantedAt", "2026-12-25T10:00:00.000Z" },
                { "openedCityIds", pack ? Ids("tr-28-giresun") : Ids() }, { "creditedCityIds", pack ? Ids("tr-67-zonguldak") : Ids() },
                { "goldReturnedCityIds", pack ? Ids("tr-52-ordu") : Ids() }, { "lgc", pack ? "4360000" : "0" }, { "deductionLgc", "0" },
                { "balance", "9000000" }, { "currency", "LGC" }, { "scale", 2L }, { "gold", 20L }, { "deductionGold", 0L },
                { "goldReturn", pack ? 10L : 0L }, { "totalGold", pack ? 30L : 20L }, { "goldBalance", 65L }, { "openCityCount", 12L }
            };
        }
    }
}
