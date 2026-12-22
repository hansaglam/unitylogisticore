using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Görev 9 (design §6.2b): the strip asks only about an event at least two minutes ahead, once per delivery and
    /// never again for a closed event; its options avoid the event's road and show the backend's own values; "Devam et"
    /// sends nothing, "Rotayı değiştir" sends one rerouteDelivery; without a way around it only tells. The delay note
    /// names the place and the server's own time.
    /// </summary>
    public sealed class MapRoadDecisionStripTests
    {
        const string Delivery = "delivery_1";
        const string Event = "ev-1";
        static readonly DateTime Now = new DateTime(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);

        GameObject _root;
        MapRoadDecisionStrip _strip;
        FakeSource _source;
        ClientEnvironmentSettings _settings;
        Func<string, string> _resolve;
        bool _blocked;

        sealed class FakeSource : IMapDispatchSource
        {
            public readonly List<string> Sent = new List<string>();
            public Action<MapDispatchResult> Done;
            public bool IsDemo => false;
            public void Accept(string contractId, string routeId, Action<MapDispatchResult> done) => Sent.Add("accept");
            public void Start(string contractId, string truckId, string driverId, string trailerId, string routeId, Action<MapDispatchResult> done) => Sent.Add("start");

            public void Reroute(string deliveryId, string routeId, Action<MapDispatchResult> done)
            {
                Sent.Add("reroute:" + deliveryId + ":" + routeId);
                Done = done;
            }
        }

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapRoadDecisions.Reset();
            ClientServerClock.DeviceUtc = () => Now;
            _resolve = MapDispatchCard.Resolve;
            MapDispatchCard.Resolve = Turkish;
            LocaleService.TrySelect(LocaleCodes.Turkish);
            _source = new FakeSource();
            MapDispatch.UseSourceForTests(_source);
            _blocked = false;
            MapRoadEventsStore.ApplyDemo(new MapRoadEventsSnapshot(MapRoadEventsStatus.Ready, new[]
            {
                new MapRoadEvent(Event, "e-81-14", MapRoadEventType.Snow, 90, "", true, new[] { Delivery }, MapContent.PlaceBoluDagi, 54000)
            }, true, true));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatch.UseSourceForTests(null);
            MapDispatch.ResetForTests();
            MapDispatchDemo.UseClockForTests(null);
            MapRoadDeliveryStore.ClearOverride();
            MapRoadEventsStore.ClearDemo();
            MapRoadDecisions.Reset();
            ClientServerClock.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = null;
            MapDispatchCard.Resolve = _resolve;
            LocaleService.TrySelect(LocaleCodes.English);
        }

        internal static string Turkish(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i].Turkish;
            }

            return key == MapContent.PlaceBoluDagi ? "Bolu Dağı" : key.StartsWith("place.") ? "" : key;
        }

        static MapRouteOption Option(string id, string edge, string costs = "185000")
        {
            return new MapRouteOption(id, MapRouteKind.NoMotorway, new MapRouteRef(new[] { "tr-06-ankara", "tr-77-yalova" }, new[] { edge }),
                453, 0, false, 390, -1, 23,
                new MapDeliverySettlement("412500", "1", "1", "1", "0", costs, "227500", "LGC", 2),
                new string[0], "tr-06-ankara", "2026-12-22T09:06:30.000Z", null);
        }

        static MapRoadDeliveryItem Item(long enterInMs = 180000, int left = 2, string eventId = Event, MapRouteOption[] options = null, string id = Delivery, bool ready = false)
        {
            options = options ?? new[] { Option("rt-06-77-nomotorway", "e-77-16"), Option("rt-06-77-fastest", "e-81-14") };
            var plan = new MapDeliveryPlan(2 - left, 2, 0, new string[0], new MapRouteDelay[0], new[] { eventId }, options);
            return new MapRoadDeliveryItem(id, "contract_1", MapRoadLifecycle.Active, "tr-06-ankara", "tr-77-yalova", "truck_1",
                "2026-12-22T09:05:00.000Z", ready, plan: plan, routeId: "rt-06-77-shortest",
                upcoming: new MapUpcomingEvent(eventId, "e-81-14", MapContent.PlaceBoluDagi, enterInMs, left, 54000, Now.AddMilliseconds(enterInMs)),
                settlement: new MapDeliverySettlement("412500", "1", "1", "1", "0", "171000", "241500", "LGC", 2));
        }

        MapRoadDecisionStrip Show(params MapRoadDeliveryItem[] items)
        {
            MapRoadDeliveryStore.Override(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, items));
            if (_strip == null || _root == null)
            {
                _root = new GameObject("StripRoot", typeof(RectTransform), typeof(Canvas));
                ((RectTransform)_root.transform).sizeDelta = new Vector2(844f, 390f);
                _strip = MapRoadDecisionStrip.Attach(_root.transform);
                _strip.BlockedForTests = () => _blocked;
            }

            _strip.Place(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            _strip.Refresh();
            return _strip;
        }

        // --- when it asks ----------------------------------------------------------------------------------------

        [TestCase(120000, true)]
        [TestCase(119999, false)]
        public void Asks_OnlyWhenTheEventIsTwoMinutesAway(long enterInMs, bool shown)
        {
            Assert.AreEqual(shown, Show(Item(enterInMs)).Showing);
        }

        [Test]
        public void WithoutAnUpcomingEvent_ThereIsNoStrip()
        {
            var item = new MapRoadDeliveryItem(Delivery, "contract_1", MapRoadLifecycle.Active, "tr-06-ankara", "tr-77-yalova", "truck_1", "", false);
            Assert.IsFalse(Show(item).Showing);
            Assert.IsFalse(Show(Item(ready: true)).Showing, "an arrived truck has no decision");
        }

        [Test]
        public void ShownStrip_StaysWhileTheTruckDrivesUp_AndGoesAtTheEntry()
        {
            Show(Item(130000));
            Assert.IsTrue(Show(Item(60000)).Showing, "a new read under two minutes keeps the open question");
            Assert.IsFalse(Show(Item(0)).Showing, "entered");
        }

        [Test]
        public void SoonestTruck_IsAskedFirst()
        {
            Show(Item(300000, id: "delivery_2", eventId: "ev-2"), Item(150000));
            Assert.AreEqual(Delivery, _strip.Decision.DeliveryId);
        }

        [Test]
        public void BlockedScreen_HidesTheStrip_AndItComesBack()
        {
            _blocked = true;
            Assert.IsFalse(Show(Item()).Showing);
            Assert.IsFalse(Show(Item(60000)).Showing, "never seen, so the two-minute rule still counts");
            _blocked = false;
            Assert.IsTrue(Show(Item()).Showing);
            _blocked = true;
            _strip.Refresh();
            Assert.IsFalse(_strip.Showing);
        }

        // --- what it says ----------------------------------------------------------------------------------------

        [Test]
        public void TwoButtons_ShowTheServersOwnValues()
        {
            Show(Item());
            Assert.AreEqual("Bolu Dağı · Kar", _strip.TitleText);
            StringAssert.Contains("girişine 3 dk", _strip.SubText);
            var culture = LocaleService.CurrentCulture;
            // Both captions say the same three things in the same order; nothing is added up.
            Assert.AreEqual("Varışa 5 dk · +" + MapDispatchCopy.Duration(54000, culture) + " · Gider " + MapDispatchCopy.Money("171000", "LGC", 2, culture), _strip.ContinueCaption);
            StringAssert.Contains("Varışa 6 dk", _strip.RerouteCaption);
            StringAssert.Contains("Gider " + MapDispatchCopy.Money("185000", "LGC", 2, LocaleService.CurrentCulture), _strip.RerouteCaption);
            Assert.AreEqual(1, _strip.Decision.Options.Length, "the option on the event's road is left out");
            Assert.AreEqual("rt-06-77-nomotorway", _strip.Decision.Options[0].RouteId);
            Assert.IsFalse(_strip.CloseButton.gameObject.activeSelf);
        }

        [Test]
        public void NoChangeLeft_OnlyTells()
        {
            Show(Item(left: 0));
            AssertInfoOnly("Rota değiştirme hakkı bitti.");
        }

        [Test]
        public void NoRouteAroundTheEvent_OnlyTells()
        {
            Show(Item(options: new[] { Option("rt-06-77-fastest", "e-81-14") }));
            AssertInfoOnly("Bu olayı atlatan yol yok.");
        }

        void AssertInfoOnly(string why)
        {
            Assert.IsTrue(_strip.Showing);
            Assert.IsFalse(_strip.ContinueButton.gameObject.activeSelf);
            Assert.IsFalse(_strip.RerouteButton.gameObject.activeSelf);
            Assert.IsTrue(_strip.CloseButton.gameObject.activeSelf);
            StringAssert.Contains(why, _strip.InfoText);
            StringAssert.Contains("Varış +", _strip.InfoText);
            _strip.Reroute();
            CollectionAssert.IsEmpty(_source.Sent);
            _strip.CloseButton.onClick.Invoke();
            Assert.IsFalse(_strip.Showing);
        }

        [Test]
        public void UnknownEvent_KeepsTheGenericName()
        {
            Show(Item(eventId: "ev-unread"));
            Assert.AreEqual("Bolu Dağı · " + Turkish(OpsContent.RouteEventUnknown), _strip.TitleText);
        }

        // --- what it does ----------------------------------------------------------------------------------------

        [Test]
        public void Continue_SendsNothing_AndTheEventIsNotAskedAgain()
        {
            Show(Item());
            _strip.ContinueButton.onClick.Invoke();
            Assert.IsFalse(_strip.Showing);
            CollectionAssert.IsEmpty(_source.Sent);
            Assert.IsFalse(Show(Item()).Showing, "the same event");
            Assert.IsFalse(Show(Item(eventId: "ev-2")).Showing, "one strip per delivery");
            Assert.IsFalse(Show(Item(id: "delivery_2")).Showing, "a closed event is closed for every truck");
            Assert.IsTrue(Show(Item(id: "delivery_2", eventId: "ev-2")).Showing, "another truck, another event");
        }

        [Test]
        public void Reroute_SendsTheAvoidingRouteOnce_EvenOnADoubleTap()
        {
            Show(Item());
            _strip.RerouteButton.onClick.Invoke();
            _strip.RerouteButton.onClick.Invoke();
            _strip.Continue();
            CollectionAssert.AreEqual(new[] { "reroute:" + Delivery + ":rt-06-77-nomotorway" }, _source.Sent);
            _source.Done(MapDispatchResult.Success());
            _strip.Refresh();
            Assert.IsFalse(_strip.Showing);
            Assert.AreEqual(1, _source.Sent.Count);
        }

        [Test]
        public void FailedReroute_SaysWhy_AndIsNotRepeated()
        {
            Show(Item());
            _strip.RerouteButton.onClick.Invoke();
            _source.Done(MapDispatchResult.Failure("REROUTE_LIMIT_REACHED"));
            // MapDispatch.Changed marks it in Play; an edit-mode component has no OnEnable.
            Show(Item());
            Assert.IsTrue(_strip.Showing);
            Assert.AreEqual(Turkish(OpsContent.ErrorRerouteLimitReached), _strip.InfoText);
            Assert.AreEqual(1, _source.Sent.Count);
        }

        [Test]
        public void SeveralWaysAround_ArePickedByChip()
        {
            Show(Item(options: new[] { Option("rt-06-77-nomotorway", "e-77-16"), Option("rt-06-77-fastest", "e-41-77", "262500") }));
            Assert.IsTrue(_strip.Chip(1).gameObject.activeSelf);
            _strip.Chip(1).onClick.Invoke();
            StringAssert.Contains(MapDispatchCopy.Money("262500", "LGC", 2, LocaleService.CurrentCulture), _strip.RerouteCaption);
            _strip.RerouteButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "reroute:" + Delivery + ":rt-06-77-fastest" }, _source.Sent);
        }

        [Test]
        public void LiveSender_SendsRerouteDelivery_WithItsTwoFieldsAndOneKey()
        {
            var calls = new List<KeyValuePair<string, IReadOnlyDictionary<string, object>>>();
            var session = new ClientCommandSession();
            session.SetAsyncInvoker((name, request, completed, failed) => calls.Add(new KeyValuePair<string, IReadOnlyDictionary<string, object>>(name, request)));
            MapDispatch.UseSourceForTests(null);
            ClientConnectionAuthorization.ApproveForTests();
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator, ClientProtocol.DemoProjectId, "local-app", "fake-api-key", "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort, ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin, ClientProtocol.FunctionsRegion);
            ClientJobsRuntime.BindForTests(ReadyStatus(), new ClientReadSession(), _settings);
            MapDispatch.HandleAuth("player", ReadyStatus(), session);
            Show(Item());
            _strip.RerouteButton.onClick.Invoke();
            _strip.RerouteButton.onClick.Invoke();
            Assert.AreEqual(1, calls.Count);
            Assert.AreEqual("rerouteDelivery", calls[0].Key);
            CollectionAssert.AreEquivalent(new[] { "protocolVersion", "idempotencyKey", "payload" }, calls[0].Value.Keys);
            Assert.IsNotEmpty((string)calls[0].Value["idempotencyKey"]);
            var payload = (IReadOnlyDictionary<string, object>)calls[0].Value["payload"];
            CollectionAssert.AreEquivalent(new[] { "deliveryId", "routeId" }, payload.Keys);
            Assert.AreEqual(Delivery, payload["deliveryId"]);
            Assert.AreEqual("rt-06-77-nomotorway", payload["routeId"]);
        }

        static ClientBackendStatus ReadyStatus()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator,
                ClientConnectionDecision.ConnectToEmulator,
                ClientBackendPhase.Ready,
                "");
        }

        // --- fit -------------------------------------------------------------------------------------------------

        [TestCase(844f, 390f)]
        [TestCase(932f, 430f)]
        [TestCase(667f, 375f)]
        [TestCase(1366f, 1024f)]
        public void Strip_StaysBetweenTheTopBandAndTheTabBar_WithFullTouchTargets(float width, float height)
        {
            Show(Item());
            var safe = new Rect(0f, 0f, width, height);
            _strip.Place(width, height, safe);
            _strip.Refresh();
            var point = UiScale.Screen(height);
            MapPlayArea.Chrome(width, height, safe, point, out var top, out var bar);
            var scale = MapHudLayout.CanvasScale(width, height);
            var card = _strip.CardRect;
            Assert.GreaterOrEqual(card.anchoredPosition.y * scale, bar.yMax);
            Assert.LessOrEqual((card.anchoredPosition.y + card.sizeDelta.y) * scale, top.yMin);
            Assert.GreaterOrEqual(card.anchoredPosition.x, 0f);
            Assert.LessOrEqual((card.anchoredPosition.x + card.sizeDelta.x) * scale, width);
            var gap = ((RectTransform)_strip.RerouteButton.transform).anchoredPosition.x - ((RectTransform)_strip.ContinueButton.transform).anchoredPosition.x;
            Assert.Greater(gap, 100f * point / scale);
        }

        [Test]
        public void Strip_UnderTheLiftedShell_SitsRightAboveTheTabBar()
        {
            Show(Item());
            var bar = AppTabBarLayout.Above(844f, 390f, new Rect(0f, 0f, 844f, 390f)).yMin;
            _strip.Place(844f, 390f, new Rect(0f, bar, 844f, 390f - bar), bar);
            _strip.Refresh();
            var bottom = bar + _strip.CardRect.anchoredPosition.y * MapHudLayout.CanvasScale(844f, 390f);
            Assert.GreaterOrEqual(bottom, bar);
            Assert.LessOrEqual(bottom, bar + 12f, "the lift is not counted twice");
        }

        [TestCase(844f, 390f)]
        [TestCase(667f, 375f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2048f, 1536f)]
        public void Captions_FitWhole_InEveryLanguage(float width, float height)
        {
            foreach (var code in new[] { LocaleCodes.English, "tr", "de" })
            {
                MapDispatchCard.Resolve = key => Said(key, code);
                Show(Item());
                _strip.Place(width, height, new Rect(0f, 0f, width, height));
                _strip.Refresh();
                StringAssert.DoesNotContain("…", _strip.TitleText, code);
                StringAssert.DoesNotContain("…", _strip.SubText, code);
                StringAssert.DoesNotContain("…", _strip.ContinueCaption, code);
                var title = _strip.TitleLabel;
                Assert.IsTrue(title.verticalOverflow == VerticalWrapMode.Overflow, code);
                StringAssert.DoesNotContain("…", _strip.RerouteCaption, code);
            }
        }

        static string Said(string key, string code)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key == key)
                    return code == "tr" ? line.Turkish : code == "de" ? line.German : line.English;
            }

            return "";
        }

        [Test]
        public void EventIcon_UnderTheStrip_Hides_AndShowsAboveIt()
        {
            Show(Item());
            // The canvas in its own units, as the scaler makes it on a 844×390 screen.
            ((RectTransform)_root.transform).sizeDelta = new Vector2(844f, 390f) / MapHudLayout.CanvasScale(844f, 390f);
            MapRoadDecisionStrip.UseForTests(_strip);
            var item = new GameObject("Events");
            try
            {
                var layer = item.AddComponent<MapRoadEventLayer>();
                layer.Tick(2f, 844f, 390f, Vector2.zero, 0f);
                var at = (Vector2)layer.PositionAt(0);
                var units = MapMarkerLod.UnitsPerPixel(2f, 390f);
                Assert.IsTrue(MapRoadDecisionStrip.TryCovered(item.scene, 844f, 390f, out var strip));
                // The camera puts the event in the strip's middle, then in the middle of the open map.
                layer.Tick(2f, 844f, 390f, at - (strip.center - new Vector2(422f, 195f)) * units, 0f);
                Assert.IsFalse(layer.VisibleAt(0), "under the strip");
                layer.Tick(2f, 844f, 390f, at - (_strip.OpenMap.center - new Vector2(422f, 195f)) * units, 0f);
                Assert.IsTrue(layer.VisibleAt(0), "above the strip ");
                Assert.IsFalse(_strip.OpenMap.Overlaps(strip));
            }
            finally
            {
                MapRoadDecisionStrip.UseForTests(null);
                Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void PlaceName_IsAFullTouchTarget_AndSendsNothing()
        {
            Show(Item());
            var rect = ((RectTransform)_strip.ShowButton.transform).sizeDelta * MapHudLayout.CanvasScale(844f, 390f);
            Assert.GreaterOrEqual(rect.x, 44f);
            Assert.GreaterOrEqual(rect.y, 44f);
            _strip.ShowButton.onClick.Invoke();
            Assert.AreEqual(0, _source.Sent.Count);
            Assert.IsTrue(_strip.Showing);
        }

        // --- the DTO ---------------------------------------------------------------------------------------------

        [Test]
        public void UpcomingEvent_IsReadAsSent_AndAMalformedOneIsAbsent()
        {
            var row = new Dictionary<string, object>
            {
                { "eventId", Event }, { "edgeId", "e-81-14" }, { "placeKey", "place.tr.bolu_dagi" },
                { "enterInMs", 180000 }, { "reroutesLeft", 1 }, { "continueArrivalDeltaMs", 54000 }
            };
            var read = ClientRouteChoiceParser.Upcoming(row);
            Assert.IsTrue(read.Present);
            Assert.AreEqual(180000, read.EnterInMs);
            Assert.AreEqual(1, read.ReroutesLeft);
            Assert.AreEqual(54000, read.ContinueArrivalDeltaMs);
            Assert.AreEqual("place.tr.bolu_dagi", read.PlaceKey);
            Assert.AreEqual(Now.AddMinutes(3), MapRouteChoiceBridge.Upcoming(read).EnterAtUtc, "counted from the server clock");
            row.Remove("enterInMs");
            Assert.IsFalse(ClientRouteChoiceParser.Upcoming(row).Present);
            Assert.IsFalse(ClientRouteChoiceParser.Upcoming(null).Present);
        }

        // --- the note --------------------------------------------------------------------------------------------

        static string Note(bool arrived, params MapRouteDelay[] delays)
        {
            return MapDelayNote.Copy(delays, arrived, LocaleService.CurrentCulture, Turkish);
        }

        [Test]
        public void DelayNote_NamesThePlaceTheCauseAndTheServersTime()
        {
            var minute = MapDispatchCopy.Duration(60000, LocaleService.CurrentCulture);
            var snow = new MapRouteDelay(Event, "e-81-14", MapRoadEventType.Snow, 90, 60000, MapContent.PlaceBoluDagi);
            Assert.AreEqual("Bolu Dağı'nda kar yüzünden " + minute + " geç vardı", Note(true, snow));
            Assert.AreEqual("Bolu Dağı'nda kar yüzünden " + minute + " geç varacak", Note(false, snow));
            var clear = new MapRouteDelay("ev-3", "e-81-14", MapRoadEventType.ClearRoad, -12, -60000, MapContent.PlaceBoluDagi);
            Assert.AreEqual("Bolu Dağı'nda boş yol sayesinde " + minute + " erken vardı", Note(true, clear));
        }

        [Test]
        public void DelayNote_IsOneLine_AndEmptyWithoutADelay()
        {
            Assert.AreEqual("", Note(true));
            Assert.AreEqual("", MapDelayNote.Copy(null, true, LocaleService.CurrentCulture, Turkish));
            Assert.AreEqual("", Note(true, new MapRouteDelay(Event, "e-81-14", MapRoadEventType.Snow, 90, ClientRouteDelay.NoExtraMs, MapContent.PlaceBoluDagi)), "no time the server did not give");
            var two = Note(true,
                new MapRouteDelay(Event, "e-81-14", MapRoadEventType.Snow, 90, 30000, MapContent.PlaceBoluDagi),
                new MapRouteDelay("ev-2", "e-25-69", MapRoadEventType.PassClosure, 90, 90000, MapContent.PlaceKop));
            StringAssert.StartsWith("Kop Geçidi'nde kapalı geçit yüzünden", two);
            StringAssert.DoesNotContain("\n", two);
        }

        [Test]
        public void EveryPlaceKey_HasItsOwnPhrase()
        {
            foreach (var key in new[]
            {
                MapContent.PlaceBoluDagi, MapContent.PlaceIlgaz, MapContent.PlaceAlacabel, MapContent.PlaceSertavul, MapContent.PlaceGulek,
                MapContent.PlaceSahara, MapContent.PlaceTahir, MapContent.PlaceZigana, MapContent.PlaceKop, MapContent.PlaceSipikor,
                MapContent.PlaceEgribel, MapContent.PlaceGuzeldere, MapContent.PlaceIstanbulBridges
            })
                CollectionAssert.Contains(OpsContent.Keys, "ops.road.at." + key.Substring("place.".Length));
        }

        // --- the demo --------------------------------------------------------------------------------------------

        [Test]
        public void Demo_AntalyaTruck_AsksOnAlacabel_AndItsRerouteStaysInTheDemo()
        {
            MapDispatch.UseSourceForTests(null);
            var now = Now;
            MapDispatchDemo.UseClockForTests(() => now);
            MapDispatchDemo.Begin();
            MapDispatchDemo.Source.Accept(MapDispatchDemo.JobAntalya, "rt-06-07-shortest", _ => { });
            MapDispatchDemo.Source.Start(MapDispatchDemo.JobAntalya, MapDispatchDemo.TruckA, MapDispatchDemo.DriverA, "", "rt-06-07-shortest", _ => { });
            Show();
            Assert.IsTrue(_strip.Showing);
            StringAssert.Contains(MapDispatchDemo.PlateA, _strip.SubText);
            Assert.AreEqual(1, _strip.Decision.Options.Length);
            _strip.RerouteButton.onClick.Invoke();
            _strip.Refresh();
            Assert.IsFalse(_strip.Showing);
            StringAssert.StartsWith("rerouteDelivery:", MapDispatchDemo.LastIntent);
            CollectionAssert.IsEmpty(_source.Sent);
        }

        [Test]
        public void Demo_DrivingOn_GivesTheDelayNoteAtTheEntry()
        {
            MapDispatch.UseSourceForTests(null);
            var now = Now;
            MapDispatchDemo.UseClockForTests(() => now);
            MapDispatchDemo.Begin();
            MapDispatchDemo.Source.Accept(MapDispatchDemo.JobAntalya, "rt-06-07-shortest", _ => { });
            MapDispatchDemo.Source.Start(MapDispatchDemo.JobAntalya, MapDispatchDemo.TruckA, MapDispatchDemo.DriverA, "", "rt-06-07-shortest", _ => { });
            now = Now.AddSeconds(60);
            Assert.AreEqual(0, MapDispatchDemo.Road.Items[0].Plan.Delays.Length);
            now = Now.AddSeconds(150);
            var item = MapDispatchDemo.Road.Items[0];
            Assert.IsFalse(item.Upcoming.Present);
            StringAssert.StartsWith("Alacabel Geçidi'nde kar yüzünden", MapDelayNote.Copy(item.Plan.Delays, false, LocaleService.CurrentCulture, Turkish));
        }
    }
}
