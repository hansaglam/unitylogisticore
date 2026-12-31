using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// One tap on the trucks' screen against a server's answers (<see cref="MapJobsDeparture"/>): accept, the trusted
    /// read that shows the job accepted, then the departure with the same truck, driver and road. Each command goes out
    /// once; whatever is refused or not answered, nothing more is sent by itself.
    /// </summary>
    public sealed class MapJobsDepartureTests
    {
        const string Uid = "uid-a";
        const string Job = "offer_ankara_bursa";
        ClientEnvironmentSettings _settings;
        readonly List<string> _sent = new List<string>();
        readonly List<IReadOnlyDictionary<string, object>> _payloads = new List<IReadOnlyDictionary<string, object>>();
        Action<object> _answer;
        Action<Exception> _refuse;
        string _status;
        string _left;

        [SetUp]
        public void SetUp()
        {
            Reset();
            _sent.Clear();
            _payloads.Clear();
            _answer = null;
            _refuse = null;
            _status = "offered";
            _left = "";
            Bind(ClientBackendEnvironment.LocalEmulator);
            MapJobsDeparture.Left += OnLeft;
        }

        /// <summary>The same game against a server that only this test plays: the local one, or the live one's settings.</summary>
        void Bind(ClientBackendEnvironment environment)
        {
            ClientConnectionAuthorization.ApproveForTests();
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            var live = environment == ClientBackendEnvironment.Production;
            if (live)
            {
                _settings.Configure(environment, "", "", "", "", 0, 0, "", ClientProtocol.FunctionsRegion);
                _settings.ConfigureProduction("live-project-under-test", "1:000:ios:under-test", "ios-key-under-test", "1:000:android:under-test", "android-key-under-test");
            }
            else
            {
                _settings.Configure(environment, ClientProtocol.DemoProjectId, "local-app", "fake-api-key", "127.0.0.1",
                    ClientLocalEmulatorSecurity.FirestorePort, ClientLocalEmulatorSecurity.AuthPort, ClientLocalEmulatorSecurity.FunctionsOrigin, ClientProtocol.FunctionsRegion);
            }

            var read = new ClientReadSession();
            read.SetInvoker((name, payload) => Envelope(name == ClientCallableCatalog.GetMyContracts && _status.Length > 0
                ? Map("items", new[] { Row(_status) }, "nextCursor", null)
                : Map("items", new object[0], "nextCursor", null)));
            ClientJobsRuntime.BindForTests(new ClientBackendStatus(environment, live ? ClientConnectionDecision.ConnectToProduction : ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, ""), read, _settings);
            ClientJobsRuntime.SetCommandAsyncInvokerForTests((name, payload, ok, fail) =>
            {
                _sent.Add(name);
                _payloads.Add(payload);
                _answer = ok;
                _refuse = fail;
            });
            ClientJobsRuntime.NotifyAuth(Uid);
        }

        [TearDown]
        public void TearDown()
        {
            Reset();
            if (_settings != null)
                Object.DestroyImmediate(_settings);
        }

        [Test]
        public void OneTap_AcceptsThenStarts_WithTheSameTruckAndDriver_EachOnce()
        {
            Assert.IsTrue(MapJobsDeparture.TryGo(Job, "truck_b", "driver_b"));
            CollectionAssert.AreEqual(new[] { ClientCallableCatalog.AcceptContract }, _sent, "the departure waits for the accept");
            Assert.IsTrue(MapJobsDeparture.Busy);
            Assert.IsFalse(MapJobsDeparture.TryGo(Job, "truck_b", "driver_b"), "a second tap sends nothing");

            _status = "accepted";
            _answer(Envelope(Accepted()));
            CollectionAssert.AreEqual(new[] { ClientCallableCatalog.AcceptContract, ClientCallableCatalog.StartDelivery }, _sent);
            var start = Inner(_payloads[1]);
            Assert.AreEqual(Job, start["contractId"]);
            StringAssert.Contains("truck_b", Flat(start));
            StringAssert.Contains("driver_b", Flat(start));
            Assert.AreNotEqual(_payloads[0]["idempotencyKey"], _payloads[1]["idempotencyKey"]);
            Assert.AreEqual("", _left, "it has not left until the server says so");
            Assert.IsTrue(MapJobsDeparture.Busy);

            _status = "";
            _answer(Envelope(Map("deliveryId", "delivery_1", "contractId", Job, "status", "active")));
            Assert.AreEqual(Job + "|truck_b", _left);
            Assert.IsFalse(MapJobsDeparture.Busy);
            Assert.AreEqual(2, _sent.Count);
            Assert.IsTrue(MapJobsDeparture.IsLeaving("truck_b"), "until the read shows it on the road the card says it left");
        }

        /// <summary>
        /// 31 Dec, the first evening on the live server: the accept still asked for the local server by itself and
        /// refused every job there, without sending anything.
        /// </summary>
        [Test]
        public void OnTheLiveServer_OneTap_SendsTheSameTwoCommands()
        {
            Reset();
            Bind(ClientBackendEnvironment.Production);
            MapJobsDeparture.Left += OnLeft;
            Assert.IsTrue(MapJobsDeparture.TryGo(Job, "truck_b", "driver_b"), MapJobsDeparture.MessageFor(Job));
            CollectionAssert.AreEqual(new[] { ClientCallableCatalog.AcceptContract }, _sent);
            _status = "accepted";
            _answer(Envelope(Accepted()));
            CollectionAssert.AreEqual(new[] { ClientCallableCatalog.AcceptContract, ClientCallableCatalog.StartDelivery }, _sent);
            _status = "";
            _answer(Envelope(Map("deliveryId", "delivery_1", "contractId", Job, "status", "active")));
            Assert.AreEqual(Job + "|truck_b", _left);
        }

        [Test]
        public void ARefusedStart_KeepsTheJobAccepted_AndSendsNothingMore()
        {
            Assert.IsTrue(MapJobsDeparture.TryGo(Job, "truck_b", "driver_b"));
            _status = "accepted";
            _answer(Envelope(Accepted()));
            _refuse(new ClientCommandException("EQUIPMENT_BUSY"));
            Assert.IsFalse(MapJobsDeparture.Busy);
            Assert.IsNotEmpty(MapJobsDeparture.MessageFor(Job));
            Assert.AreEqual(Job, MapJobsDeparture.WaitingFor("truck_b"), "the job waits beside its truck");
            Assert.AreEqual("", _left);
            for (var i = 0; i < 3; i++)
                MapJobsContractsRead.RequestTrustedRefresh();
            Assert.AreEqual(2, _sent.Count, "reads bring no command");

            Assert.IsTrue(MapJobsDeparture.TryGo(Job, "truck_b", "driver_b"));
            Assert.AreEqual(3, _sent.Count);
            Assert.AreEqual(ClientCallableCatalog.StartDelivery, _sent[2], "the player's next tap sends only the departure");
        }

        [Test]
        public void ARefusedAccept_SendsNoDeparture()
        {
            Assert.IsTrue(MapJobsDeparture.TryGo(Job, "truck_b", "driver_b"));
            _refuse(new ClientCommandException("CONTRACT_EXPIRED"));
            Assert.AreEqual(1, _sent.Count);
            Assert.IsFalse(MapJobsDeparture.Busy);
            Assert.IsNotEmpty(MapJobsDeparture.MessageFor(Job));
        }

        [Test]
        public void AnAcceptWithoutAnAnswer_SendsNoDeparture_EvenWhenTheReadShowsItAccepted()
        {
            Assert.IsTrue(MapJobsDeparture.TryGo(Job, "truck_b", "driver_b"));
            _refuse(new TimeoutException());
            Assert.AreEqual(1, _sent.Count);
            Assert.IsFalse(MapJobsDeparture.Busy);
            _status = "accepted";
            MapJobsContractsRead.RequestTrustedRefresh();
            Assert.AreEqual(1, _sent.Count);
            Assert.AreEqual(Job, MapJobsDeparture.WaitingFor("truck_b"), "accepted after all: it waits for the player beside its truck");
        }

        [Test]
        public void SignedOutMeanwhile_NothingMoreIsSent()
        {
            Assert.IsTrue(MapJobsDeparture.TryGo(Job, "truck_b", "driver_b"));
            var late = _answer;
            _status = "accepted";
            ClientJobsRuntime.NotifyAuth("");
            late(Envelope(Accepted()));
            Assert.AreEqual(1, _sent.Count);
            Assert.IsFalse(MapJobsDeparture.Busy);
        }

        void OnLeft(string contract, string truck)
        {
            _left = contract + "|" + truck;
        }

        static void Reset()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientEmulatorLiveAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapJobsStore.ClearOverride();
            MapJobsContractsRead.ResetForTests();
            MapJobsAccept.ResetForTests();
            MapDispatch.ResetForTests();
            MapJobsDeparture.ResetForTests();
            MapJobsEquipmentSelection.Clear();
        }

        static IReadOnlyDictionary<string, object> Inner(IReadOnlyDictionary<string, object> request)
        {
            return request.TryGetValue("payload", out var inner) && inner is IReadOnlyDictionary<string, object> map ? map : request;
        }

        static string Flat(object value)
        {
            if (value is System.Collections.IDictionary map)
            {
                var all = "";
                foreach (System.Collections.DictionaryEntry pair in map)
                    all += pair.Key + "=" + Flat(pair.Value) + ";";
                return all;
            }

            if (value is string || !(value is System.Collections.IEnumerable list))
                return Convert.ToString(value);
            var text = "";
            foreach (var item in list)
                text += Flat(item) + ",";
            return text;
        }

        static Dictionary<string, object> Row(string status)
        {
            return Map("contractId", Job, "status", status, "expired", false, "originCityId", "ankara", "destinationCityId", "bursa", "routeId", "ankara-bursa",
                "cargoId", "lc_dev_general_freight_v1", "quantity", "1000", "unit", "kg", "reward", "1000", "currency", "LGC", "scale", 2,
                "expiresAt", "2099-01-01T00:00:00.000Z", "acceptedAt", status == "accepted" ? "2026-11-07T13:00:00.000Z" : null,
                "eligibleAssets", new object[]
                {
                    Map("assetId", "truck_a", "kind", "truck"), Map("assetId", "truck_b", "kind", "truck"),
                    Map("assetId", "driver_a", "kind", "driver"), Map("assetId", "driver_b", "kind", "driver")
                });
        }

        static Dictionary<string, object> Accepted()
        {
            return Map("contractId", Job, "status", "accepted", "acceptedAt", "2026-11-07T13:00:00.000Z", "reward", "6", "currency", "LGC", "scale", 2, "equipmentReserved", false);
        }

        static Dictionary<string, object> Envelope(Dictionary<string, object> result)
        {
            return Map("protocolVersion", 1, "serverTime", "2026-11-07T13:00:00.000Z", "result", result);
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
