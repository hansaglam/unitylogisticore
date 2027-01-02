using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>Collecting a delivery's reward: one tap one command, and only the server's word shows a reward.</summary>
    public sealed class MapDeliveryClaimTests
    {
        const string Id = "d-arrived";
        readonly List<IReadOnlyDictionary<string, object>> _sent = new List<IReadOnlyDictionary<string, object>>();
        readonly List<MapDeliveryResult> _shown = new List<MapDeliveryResult>();
        Action<object> _answer;
        Action<Exception> _fail;
        bool _holdReads;
        bool _readFails;
        Action _releaseRead;
        int _reads;
        Dictionary<string, object> _row;
        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapDispatch.ResetForTests();
            MapRoadDeliveryStore.ClearOverride();
            ClientConnectionAuthorization.ApproveForTests();
            _sent.Clear();
            _shown.Clear();
            _answer = null;
            _fail = null;
            _holdReads = _readFails = false;
            _releaseRead = null;
            _reads = 0;
            _row = Row("active", true);
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatch.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            FirebaseClient.ResetForTests();
            if (_settings != null)
                UnityEngine.Object.DestroyImmediate(_settings);
        }

        void SignIn()
        {
            var reads = new ClientReadSession();
            reads.SetAsyncInvoker((name, payload, ok, fail) =>
            {
                Assert.AreEqual(ClientCallableCatalog.GetMyDeliveries, name);
                _reads++;
                void Reply()
                {
                    if (_readFails)
                        fail(new TimeoutException());
                    else
                        ok(Envelope(Map("items", new object[] { _row }, "nextCursor", null)));
                }

                if (_holdReads)
                    _releaseRead = Reply;
                else
                    Reply();
            });
            var commands = new ClientCommandSession();
            commands.SetAsyncInvoker((name, request, ok, fail) =>
            {
                Assert.AreEqual(ClientCallableCatalog.ClaimDeliveryReward, name);
                _sent.Add(request);
                _answer = ok;
                _fail = fail;
            });
            _settings = UnityEngine.ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator, ClientProtocol.DemoProjectId, "local-app", "fake-api-key", "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort, ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin, ClientProtocol.FunctionsRegion);
            ClientJobsRuntime.BindForTests(Ready(), reads, _settings);
            MapRoadDeliveriesRead.HandleAuth("uid-a", Ready(), reads);
            MapDeliveryClaim.HandleAuth("uid-a", Ready(), commands);
            MapDeliveryClaim.Completed += result =>
            {
                Assert.IsFalse(MapDeliveryClaim.IsArrived(result.DeliveryId), "the count drops before the result card opens");
                _shown.Add(result);
            };
        }

        [Test]
        public void OneTap_SendsOneCommandWithOnlyTheDeliveryId_AndASecondTapSendsNothing()
        {
            SignIn();
            Assert.AreEqual(1, MapDeliveryClaim.Count);
            Assert.IsTrue(MapDeliveryClaim.TryClaim(Id));
            Assert.IsTrue(MapDeliveryClaim.IsBusy(Id));
            Assert.IsFalse(MapDeliveryClaim.TryClaim(Id), "second tap while it is on its way");
            Assert.AreEqual(1, _sent.Count);
            var payload = (IReadOnlyDictionary<string, object>)_sent[0]["payload"];
            Assert.AreEqual(1, payload.Count);
            Assert.AreEqual(Id, payload["deliveryId"]);
            Assert.AreEqual(0, _shown.Count, "nothing is shown before the server answers");

            _answer(Envelope(Answer()));
            Assert.AreEqual(1, _shown.Count);
            Assert.AreEqual(0, MapDeliveryClaim.Count, "the button is gone although the old read still says it waits");
            Assert.IsFalse(MapDeliveryClaim.TryClaim(Id));
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void TheCardShowsOnlyTheServersAmounts()
        {
            SignIn();
            MapDeliveryClaim.TryClaim(Id);
            _answer(Envelope(Answer()));
            var shown = _shown[0];
            Assert.AreEqual("65213", shown.Settlement.NetReward, "the answer's net, not the row's");
            Assert.AreEqual("99999", shown.Reward);
            Assert.AreEqual("8505", shown.Settlement.WarehouseBonus);
            Assert.AreEqual(1174, shown.CompanyScoreDelta);
            Assert.AreEqual("310000", shown.CityBonus);
            Assert.AreEqual("tr-07-antalya", shown.CityBonusCityId);
            Assert.AreEqual(14, shown.XpGained, "the XP the server gave, nothing worked out here");
            Assert.IsTrue(shown.HasVisit);
            Assert.AreEqual("tr-07-antalya", shown.VisitCityId);
            Assert.AreEqual(15, shown.VisitXp, "the first delivery into a city has its own XP beside the job's");
        }

        [Test]
        public void AnAnswerWithoutOptionalParts_ShowsNone()
        {
            SignIn();
            MapDeliveryClaim.TryClaim(Id);
            _answer(Envelope(Map("deliveryId", Id, "status", "completed", "completedAt", "", "reward", "1000", "currency", "LGC", "scale", 2)));
            Assert.IsFalse(_shown[0].HasSettlement);
            Assert.IsFalse(_shown[0].HasCityBonus);
            Assert.IsFalse(_shown[0].HasCompanyScore);
            Assert.IsFalse(_shown[0].HasXp, "an older server names none: no chip");
        }

        [Test]
        public void LostConnection_StillWaiting_GivesTheButtonBack_AndTheNextTapKeepsTheKey()
        {
            SignIn();
            _holdReads = true;
            MapDeliveryClaim.TryClaim(Id);
            var reads = _reads;
            _fail(new TimeoutException());
            Assert.AreEqual(1, _sent.Count, "never sent again by itself");
            Assert.AreEqual(reads + 1, _reads, "the deliveries are read once");
            Assert.IsTrue(MapDeliveryClaim.IsBusy(Id), "held while the read decides");
            Assert.AreEqual(OpsContent.ClaimChecking, MapDeliveryClaim.ButtonKey(Id));
            Assert.IsFalse(MapDeliveryClaim.TryClaim(Id));

            _holdReads = false;
            _releaseRead();
            Assert.AreEqual(0, _shown.Count, "no reward without the server's word");
            Assert.IsFalse(MapDeliveryClaim.Busy);
            Assert.IsTrue(MapDeliveryClaim.IsArrived(Id));
            Assert.AreEqual(OpsContent.ClaimLost, MapDeliveryClaim.MessageFor(Id));

            Assert.IsTrue(MapDeliveryClaim.TryClaim(Id));
            Assert.AreEqual(2, _sent.Count);
            Assert.AreEqual(_sent[0]["idempotencyKey"], _sent[1]["idempotencyKey"]);
        }

        [Test]
        public void LostConnection_ButPaid_ShowsTheResultFromTheRead()
        {
            SignIn();
            MapDeliveryClaim.TryClaim(Id);
            _row = Row("completed", true);
            _fail(new TimeoutException());
            Assert.AreEqual(1, _shown.Count);
            Assert.AreEqual(Id, _shown[0].DeliveryId);
            Assert.AreEqual(0, MapDeliveryClaim.Count);
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void LostConnection_AndTheReadFailsToo_KeepsTheButtonAndTheKey()
        {
            SignIn();
            MapDeliveryClaim.TryClaim(Id);
            _readFails = true;
            _fail(new TimeoutException());
            Assert.IsFalse(MapDeliveryClaim.Busy);
            Assert.AreEqual(0, _shown.Count);
            Assert.IsTrue(MapDeliveryClaim.TryClaim(Id));
            Assert.AreEqual(_sent[0]["idempotencyKey"], _sent[1]["idempotencyKey"]);
        }

        [Test]
        public void NotArrived_ReadsAgainWithoutAWord()
        {
            SignIn();
            MapDeliveryClaim.TryClaim(Id);
            _row = Row("active", false);
            var reads = _reads;
            _fail(new ClientCommandException("DELIVERY_NOT_ARRIVED"));
            Assert.AreEqual(reads + 1, _reads);
            Assert.AreEqual(0, _shown.Count);
            Assert.AreEqual(0, MapDeliveryClaim.Count);
            Assert.AreEqual("", MapDeliveryClaim.MessageFor(Id));
        }

        [Test]
        public void ATruckOnTheRoad_CannotBeCollected_AndItsCountdownsEndReadsOnce()
        {
            _row = Row("active", false);
            SignIn();
            Assert.AreEqual(0, MapDeliveryClaim.Count, "the client declares no arrival though the time has passed");
            Assert.IsFalse(MapDeliveryClaim.TryClaim(Id));
            var reads = _reads;
            MapDeliveryClaim.Poll();
            Assert.AreEqual(reads + 1, _reads);
            MapDeliveryClaim.Poll();
            MapDeliveryClaim.Poll();
            Assert.AreEqual(reads + 1, _reads, "once for this arrival");
            Assert.AreEqual(0, _sent.Count);
        }

        [Test]
        public void LiveHold_SaysSo_AndKeepsTheButton()
        {
            SignIn();
            MapDeliveryClaim.TryClaim(Id);
            var reads = _reads;
            _fail(new ClientCommandException("LIVE_HOLD"));
            Assert.AreEqual(OpsContent.ErrorLiveHold, MapDeliveryClaim.MessageFor(Id));
            Assert.IsTrue(MapDeliveryClaim.IsArrived(Id));
            Assert.AreEqual(reads, _reads, "nothing left the device: nothing to look up");
        }

        [Test]
        public void AnotherPlayersLateAnswer_IsIgnored()
        {
            SignIn();
            MapDeliveryClaim.TryClaim(Id);
            var late = _answer;
            MapDeliveryClaim.SignOut();
            late(Envelope(Answer()));
            Assert.AreEqual(0, _shown.Count);
            Assert.IsFalse(MapDeliveryClaim.Busy);
        }

        [Test]
        public void TheDemo_PaysOnce_AndSendsNoRealCommand()
        {
            SignIn();
            MapDispatchDemo.Begin();
            var now = new DateTime(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);
            MapDispatchDemo.UseClockForTests(() => now);
            try
            {
                var source = MapDispatchDemo.Source;
                source.Accept(MapDispatchDemo.JobAntalya, "rt-06-07-shortest", _ => { });
                source.Start(MapDispatchDemo.JobAntalya, MapDispatchDemo.TruckA, MapDispatchDemo.DriverA, "", "rt-06-07-shortest", _ => { });
                var id = MapDispatch.Road.Items[0].DeliveryId;
                Assert.IsFalse(MapDeliveryClaim.TryClaim(id), "still on the road");
                now = now.AddMinutes(12);
                MapDispatchDemo.Advance();
                Assert.AreEqual(1, MapDeliveryClaim.Count);
                Assert.IsTrue(MapDeliveryClaim.TryClaim(id));
                var balance = MapDispatchDemo.BalanceMinor;
                Assert.IsFalse(MapDeliveryClaim.TryClaim(id));
                Assert.AreEqual(balance, MapDispatchDemo.BalanceMinor);
                Assert.AreEqual(1, _shown.Count);
                Assert.AreEqual("175500", _shown[0].Settlement.NetReward);
                Assert.AreEqual(0, _sent.Count);
                Assert.AreEqual(0, MapDeliveryClaim.Commands);
                Assert.AreEqual(0, MapDispatch.Road.Items.Length, "the truck is free again");
                Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobAntalya, out var job));
                Assert.AreEqual(MapJobContractStatus.Completed, job.ContractStatus);
            }
            finally
            {
                MapDispatchDemo.UseClockForTests(null);
            }
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        [TestCase(1366f, 1024f)]
        public void TheArrivedTruck_ComesOutFromUnderTheStrip(float width, float height)
        {
            var aspect = width / height;
            var safe = new UnityEngine.Rect(0f, 0f, width, height);
            var point = LogistiCore.UI.UiScale.Screen((int)height);
            var window = UnityEngine.Rect.MinMaxRect(24f * point, 150f * point, width - 24f * point, height - 72f * point);
            MapCameraRig.TurkeyOpening(aspect, width, height, safe, point, out var center, out var size);
            Assert.IsTrue(MapCities.TryGet("tr-07-antalya", out var city));
            var points = new[] { MapProjection.Project(city.Latitude, city.Longitude) };
            Assert.IsTrue(MapCameraRig.RevealStep(
                MapScope.Turkey, points, 1, center, size, aspect, width, height, safe, window, UnityEngine.Vector2.zero, UnityEngine.Vector2.zero, out var to, out var zoom));
            var at = MapMarkerLod.ToScreen(points[0], to, MapMarkerLod.UnitsPerPixel(zoom, height), width, height);
            Assert.GreaterOrEqual(at.y, window.yMin - 1.5f);
            // Already in the open: the view does not move.
            Assert.IsTrue(MapCameraRig.RevealStep(
                MapScope.Turkey, points, 1, to, zoom, aspect, width, height, safe, UnityEngine.Rect.MinMaxRect(0f, 0f, width, height), UnityEngine.Vector2.zero, UnityEngine.Vector2.zero, out var again, out var same));
            Assert.AreEqual(to, again);
            Assert.AreEqual(zoom, same);
        }

        [Test]
        public void TheTurkishToForm_FollowsTheName()
        {
            Assert.AreEqual("Antalya'ya", MapArrivalCopy.ToCity("Antalya"));
            Assert.AreEqual("İzmir'e", MapArrivalCopy.ToCity("İzmir"));
            Assert.AreEqual("Muş'a", MapArrivalCopy.ToCity("Muş"));
            Assert.AreEqual("Kırklareli'ye", MapArrivalCopy.ToCity("Kırklareli"));
            Assert.AreEqual("Iğdır'a", MapArrivalCopy.ToCity("Iğdır"));
            Assert.AreEqual("Ordu'ya", MapArrivalCopy.ToCity("Ordu"));
        }

        static Dictionary<string, object> Row(string status, bool ready)
        {
            return Map(
                "deliveryId", Id, "contractId", "c-1", "status", status,
                "originCityId", "tr-06-ankara", "destinationCityId", "tr-07-antalya",
                "routeId", "route_a", "cargoId", "lc_dev_general_freight_v1",
                "assets", new object[] { Map("assetId", "starter_truck", "kind", "truck") },
                "startedAt", "2026-11-07T00:00:00.000Z", "expectedArrivalAt", "2026-11-07T01:00:00.000Z",
                "arrivalReady", ready, "completedAt", status == "completed" ? "2026-11-07T01:00:00.000Z" : null,
                "reward", "1000", "currency", "LGC", "scale", 2);
        }

        static Dictionary<string, object> Answer()
        {
            return Map(
                "deliveryId", Id, "status", "completed", "completedAt", "2026-11-07T01:00:05.000Z",
                "reward", "99999", "currency", "LGC", "scale", 2, "balance", "2000000", "xp", 77, "xpGained", 14, "level", 2,
                "settlement", Map(
                    "settlementVersion", 2, "policy", "p", "grossReward", "99999", "fuelCost", "20000", "driverCost", "11000",
                    "maintenanceCost", "5000", "tollCost", "7291", "totalOperatingCosts", "43291", "netReward", "65213",
                    "currency", "LGC", "scale", 2, "warehouseBonusBps", 1500, "warehouseBonus", "8505"),
                "companyScore", Map("delta", 1174),
                "cityBonuses", new object[] { Map("cityId", "tr-07-antalya", "bonus", "310000", "operationId", "op") },
                "cityVisit", Map("cityId", "tr-07-antalya", "xp", 15));
        }

        static ClientBackendStatus Ready()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");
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
