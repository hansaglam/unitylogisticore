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
    /// Görev 8 (Canlı Yollar, design §6.2a, the main decision): while picking a route the player sees each option's
    /// active events with their icon, place and extra time ("Bolu Dağı · Kar · +1 sa 30 dk") in the warning pink, and a
    /// clear road as a good surprise in cyan with the time it saves ("−12 dk"); never amber. The values are the
    /// server's only (the route option's <c>activeEventIds</c>, the event's DTO); an event the client has not read
    /// shows no time. <c>ROUTE_NOT_AVAILABLE</c> reads the contracts and events again, says "the road changed, the
    /// options are updated", and sends nothing more until the player picks again; a double tap sends one command.
    /// </summary>
    public sealed class MapRouteChoiceEventsTests
    {
        static readonly Dictionary<string, string> Lines = new Dictionary<string, string>
        {
            { OpsContent.RoadEventChip, "{0} · +{1}" },
            { OpsContent.RoadEventChipEarlier, "{0} · −{1}" },
            { OpsContent.RouteEventSnow, "Kar" },
            { OpsContent.RouteEventRoadWorks, "Yol çalışması" },
            { OpsContent.RouteEventAccident, "Kaza" },
            { OpsContent.RouteEventPassClosure, "Geçit kapalı" },
            { OpsContent.RouteEventClearRoad, "Yol bomboş" },
            { OpsContent.RouteEventUnknown, "Yol olayı" },
            { OpsContent.RouteRoadChanged, "Yol durumu değişti, rotanı yeniden seç." },
            { OpsContent.RouteDelay, "{0}: +{1}" },
            { OpsContent.RouteDelayEarlier, "{0}: −{1}" },
            { OpsContent.CountdownArrival, "Varışa {0}" },
            { OpsContent.CountdownArrivalClock, "Varışa {0} ({1})" },
            { MapContent.PlaceBoluDagi, "Bolu Dağı" },
            { MapContent.CityKey("tr-06-ankara"), "Ankara" },
            { MapContent.CityKey("tr-68-aksaray"), "Aksaray" },
            { MapContent.CityKey("tr-50-nevsehir"), "Nevşehir" }
        };

        static readonly DateTime Start = new DateTime(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc);
        GameObject _root;
        DateTime _now;
        Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _resolve = MapDispatchCard.Resolve;
            MapDispatchCard.Resolve = key => Lines.TryGetValue(key, out var text) ? text : key;
            LocaleService.TrySelect(LocaleCodes.Turkish);
            _now = Start;
            MapDispatchDemo.UseClockForTests(() => _now);
            ClientServerClock.DeviceUtc = () => _now;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatch.ResetForTests();
            MapDispatchDemo.UseClockForTests(null);
            ClientServerClock.ResetForTests();
            MapDispatchCard.Resolve = _resolve;
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapRoadEventsStore.ClearDemo();
            LocaleService.TrySelect(LocaleCodes.English);
        }

        MapDispatchCard Card()
        {
            _root = new GameObject("RouteEventsCardRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(640f, 900f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return MapDispatchCard.Create(_root.transform, font, null);
        }

        static MapJobsItem Job(string id)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(id, out var item), id);
            return item;
        }

        /// <summary>Owner (21 Dec): every extra time is real time, the server's ms through the route duration's formatter.</summary>
        static string Ms(long ms)
        {
            return MapDispatchCopy.Duration(ms, LocaleService.CurrentCulture);
        }

        static bool Same(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
        }

        static void AssertNotAmber(Color color, string label)
        {
            Assert.IsFalse(Same(color, MapHudPalette.Amber), label + " is amber");
            Assert.IsFalse(Same(color, new Color(1f, 0.78f, 0.30f, 1f)), label + " is the old event amber");
            Assert.IsFalse(Same(color, MapTransportStyles.RoadOrange), label + " is the road orange");
        }

        // --- the options: icon, place, extra time ----------------------------------------------------------------

        [Test]
        public void OptionWithAnEvent_ShowsItsIconPlaceAndExtraTimeInPink_AndTheOptionWithoutNone()
        {
            MapDispatchDemo.Begin();
            var card = Card();
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            Assert.AreEqual(3, card.OptionCount);

            // Ankara → Yalova: the motorway crosses Bolu Dağı in snow; the state road has no event.
            Assert.AreEqual("Bolu Dağı · +" + Ms(54000), card.OptionEvents(0), "the option's own extraMs (activeEvents), its place");
            Assert.IsTrue(card.OptionEventIconVisible(0));
            Assert.AreEqual(MapDispatchCopy.EventPicture(MapRoadEventType.Snow), card.OptionEventIconSprite(0), "the snow's own picture, not the generic icon");
            Assert.AreEqual(MapHudPalette.Warn, card.OptionEventsColor(0));
            Assert.AreEqual(Color.white, card.OptionEventIconColor(0), "a picture keeps its own colours");
            AssertNotAmber(card.OptionEventsColor(0), "the event line");
            Assert.AreEqual("", card.OptionSurprise(0));

            Assert.AreEqual("", card.OptionEvents(2), "no event on the state road");
            Assert.IsFalse(card.OptionEventIconVisible(2));
            Assert.AreEqual("", card.OptionSurprise(2));
            Assert.IsFalse(card.OptionSurpriseIconVisible(2));
        }

        [Test]
        public void OptionWithAClearRoad_ShowsTheTimeItSavesInCyan_NeverAmber()
        {
            MapDispatchDemo.Begin();
            var card = Card();
            var kayseri = Job(MapDispatchDemo.JobKayseri);
            card.Present(kayseri, MapDispatch.Road, true);

            // The fastest route (Ankara – Aksaray – Nevşehir) has the clear road and the road works on its edges:
            // the server lists both in activeEventIds.
            CollectionAssert.AreEquivalent(new[] { MapDispatchDemo.EventWorks, MapDispatchDemo.EventClearRoad }, kayseri.RouteOptions[1].ActiveEventIds);
            Assert.AreEqual("Ankara – Aksaray · −" + Ms(7200), card.OptionSurprise(1));
            Assert.IsTrue(card.OptionSurpriseIconVisible(1));
            Assert.AreEqual(MapDispatchCopy.EventPicture(MapRoadEventType.ClearRoad), card.OptionSurpriseIconSprite(1));
            Assert.AreEqual(MapHudPalette.Cyan, card.OptionSurpriseColor(1), "a good surprise is cyan");
            Assert.AreEqual(Color.white, card.OptionSurpriseIconColor(1), "a picture keeps its own colours");
            AssertNotAmber(card.OptionSurpriseColor(1), "the clear road line");

            Assert.AreEqual("Aksaray – Nevşehir · +" + Ms(27000), card.OptionEvents(1), "the road works stay a warning");
            Assert.AreEqual(MapHudPalette.Warn, card.OptionEventsColor(1));
            StringAssert.DoesNotContain("Yol bomboş", card.OptionEvents(1), "the surprise is not listed with the warnings");
        }

        [Test]
        public void EventTheClientHasNotRead_ShowsNoTime()
        {
            // The values are the server's: without the event's DTO the option says only that there is an event.
            MapDispatchDemo.Begin();
            MapRoadEventsStore.ClearDemo();
            var card = Card();
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            Assert.AreEqual("Yol olayı", card.OptionEvents(0));
            Assert.IsTrue(card.OptionEventIconVisible(0));
            Assert.AreEqual(UiIcons.Get(UiIcons.RoadEvent), card.OptionEventIconSprite(0));
            Assert.AreEqual(MapHudPalette.Warn, card.OptionEventsColor(0));
        }

        [Test]
        public void JobCardEventColour_IsTheWarningPinkNotAmber()
        {
            // The delivery card's delays, "events ahead" line and icons use MapDispatchCopy.EventColor.
            Assert.AreEqual(MapHudPalette.Warn, MapDispatchCopy.EventColor);
            AssertNotAmber(MapDispatchCopy.EventColor, "EventColor");
        }

        // --- time units: a delay is real time, the server's ms, through the route duration's formatter ------------

        [Test]
        public void DeliveryDelay_IsWrittenInRealTimeFromTheServersMs_NotInDriveMinutes()
        {
            // Owner (21 Dec): the route reads "3dk 21sn" (durationMs) while the delay read "+1sa 30dk" (drive minutes).
            MapDispatchDemo.Begin();
            var card = Card();
            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-shortest"));
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            MapJobsEquipmentSelection.Sync(Job(MapDispatchDemo.JobYalova), MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobYalova));
            _now = Start.AddSeconds(MapDispatchDemo.DelayAfterSeconds + 1d);
            MapDispatchDemo.Advance();

            var running = Job(MapDispatchDemo.JobYalova);
            Assert.IsTrue(MapDispatch.Road.TryGet(running.DeliveryId, out var delivery));
            Assert.AreEqual(1, delivery.Plan.Delays.Length);
            var delay = delivery.Plan.Delays[0];
            Assert.Greater(delay.ExtraMs, 0L);
            card.Present(running, MapDispatch.Road, true);
            var culture = LocaleService.CurrentCulture;
            Assert.AreEqual("Kar: +" + MapDispatchCopy.Duration(delay.ExtraMs, culture), card.DelaysText);
            StringAssert.DoesNotContain(MapDispatchCopy.Minutes(delay.ExtraMinutes, culture), card.DelaysText);
        }

        [Test]
        public void RerouteTitle_IsAnArrivalCountdownFromTheServersArrival_NotDriveMinutes()
        {
            // Owner (21 Dec, Görev 8 item 4): a reroute option reads "Varışa X" by the server clock, no drive minutes.
            MapDispatchDemo.Begin();
            var card = Card();
            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-shortest"));
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            MapJobsEquipmentSelection.Sync(Job(MapDispatchDemo.JobYalova), MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobYalova));
            _now = Start.AddSeconds(MapDispatchDemo.DelayAfterSeconds + 1d);
            MapDispatchDemo.Advance();
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            Assert.IsTrue(card.TapChangeRoute());
            var running = Job(MapDispatchDemo.JobYalova);
            card.Present(running, MapDispatch.Road, true);
            Assert.IsTrue(MapDispatch.Road.TryGet(running.DeliveryId, out var delivery));
            var options = delivery.Plan.RerouteOptions;
            Assert.Greater(card.RerouteOptionCount, 0);
            var culture = LocaleService.CurrentCulture;
            for (var i = 0; i < card.RerouteOptionCount; i++)
            {
                Assert.IsTrue(MapCountdownCopy.TryUtc(options[i].ExpectedArrivalAt, out var utc));
                var expected = MapDispatchCopy.Join(MapDispatchCard.Resolve(MapDispatchCopy.KindKey(options[i].Kind)),
                    MapCountdownCopy.ArrivalWithClock(utc, culture, MapDispatchCard.Resolve));
                Assert.AreEqual(expected, card.RerouteTitle(i));
                StringAssert.Contains("Varışa ", card.RerouteTitle(i));
                StringAssert.DoesNotContain(MapDispatchCopy.Minutes(options[i].DriveMinutes, culture), card.RerouteTitle(i));
            }
        }

        [Test]
        public void DeliveryClearRoad_SaysTheTimeItSavedWithAMinus_AndADelayWithoutMsShowsNoTime()
        {
            var culture = LocaleService.CurrentCulture;
            var saved = new MapRouteDelay("ev-1", "e-06-68", MapRoadEventType.ClearRoad, -12, -9600L);
            Assert.AreEqual("Yol bomboş: −" + MapDispatchCopy.Duration(9600L, culture), MapDispatchCard.DelayLine(saved, culture));
            var unknown = new MapRouteDelay("ev-2", "e-81-14", MapRoadEventType.Snow, 90, ClientRouteDelay.NoExtraMs);
            Assert.AreEqual("Kar", MapDispatchCard.DelayLine(unknown, culture), "no time the server did not give");
        }

        [Test]
        public void ErrorColour_IsItsOwnNamedPink()
        {
            // Owner (21 Dec): errors stay pink, but the error colour and the event colour are separate names.
            Assert.AreEqual(MapHudPalette.Warn, MapDispatchCopy.ErrorColor);
            AssertNotAmber(MapDispatchCopy.ErrorColor, "ErrorColor");
        }

        [Test]
        public void PickedOptionsLeftLine_IsCyan_NeverAmber()
        {
            MapDispatchDemo.Begin();
            var card = Card();
            card.Present(Job(MapDispatchDemo.JobKayseri), MapDispatch.Road, true);
            Assert.IsTrue(card.OptionSelected(0));
            Assert.AreEqual(MapHudPalette.Cyan, card.OptionColor(0), "the picked option's line is cyan");
            AssertNotAmber(card.OptionColor(0), "picked option");
            Assert.AreEqual(MapDispatchCopy.OtherRouteColor, card.OptionColor(1), "the other stays grey");
            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobKayseri, "rt-06-38-fastest"));
            card.Present(Job(MapDispatchDemo.JobKayseri), MapDispatch.Road, true);
            Assert.AreEqual(MapHudPalette.Cyan, card.OptionColor(1));
            Assert.AreEqual(MapDispatchCopy.OtherRouteColor, card.OptionColor(0));
        }

        [Test]
        [JobsListScreen]
        public void EventLines_FitTheirOptionWithoutCutting_AndOptionsStayTouchTargets_AtThreeResolutions()
        {
            var screens = new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2532f, 1170f) };
            var safes = new[] { new Rect(47f, 21f, 750f, 369f), new Rect(0f, 0f, 1920f, 1080f), new Rect(141f, 63f, 2250f, 1107f) };
            for (var s = 0; s < screens.Length; s++)
            {
                var label = screens[s].x + "x" + screens[s].y;
                MapDispatch.ResetForTests();
                MapDispatchDemo.Begin();
                if (_root != null)
                    Object.DestroyImmediate(_root);
                _root = new GameObject("RouteEventsJobsRoot", typeof(RectTransform), typeof(Canvas));
                var scale = MapHudLayout.CanvasScale(screens[s].x, screens[s].y);
                var root = (RectTransform)_root.transform;
                root.sizeDelta = new Vector2(safes[s].width / scale, safes[s].height * 0.7f / scale);
                var view = MapJobsView.Attach(root);
                var touch = MapCommandLayout.MinTouchPixels / scale;
                view.Place(8f, 40f, 14f, 16f, touch, scale, true);
                view.Select(MapDispatchDemo.JobKayseri);
                Assert.IsTrue(view.DetailVisible, label);
                var card = view.RouteCard;
                Assert.AreEqual(2, card.OptionCount, label);
                Assert.IsNotEmpty(card.OptionEvents(1), label);
                Assert.IsNotEmpty(card.OptionSurprise(1), label);
                for (var i = 0; i < card.OptionCount; i++)
                {
                    var hit = MapManagementLayout.HitRect(card.OptionRect(i), scale);
                    Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " option " + i);
                }

                var option = WorldRect(card.OptionRect(1));
                var warnings = card.OptionEventsLabel(1);
                var surprise = card.OptionSurpriseLabel(1);
                foreach (var line in new[] { warnings, surprise })
                {
                    var rect = WorldRect(line.rectTransform);
                    Assert.LessOrEqual(line.preferredHeight, line.rectTransform.rect.height + 1f, label + " every line of \"" + line.text + "\" shows");
                    Assert.GreaterOrEqual(rect.xMin, option.xMin - 0.01f, label + " inside the option");
                    Assert.LessOrEqual(rect.xMax, option.xMax + 0.01f, label + " inside the option");
                    Assert.GreaterOrEqual(rect.yMin, option.yMin - 0.01f, label + " inside the option");
                    Assert.LessOrEqual(rect.yMax, option.yMax + 0.01f, label + " inside the option");
                }

                Assert.LessOrEqual(WorldRect(surprise.rectTransform).yMax, WorldRect(warnings.rectTransform).yMin + 0.01f, label + " the surprise sits under the warnings");
            }
        }

        static Rect WorldRect(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // --- ROUTE_NOT_AVAILABLE: read again, say so, send nothing more ------------------------------------------

        [Test]
        public void RouteNotAvailableOnAccept_ReadsAgainSaysTheRoadChanged_AndSendsNothingUntilAPick()
        {
            MapDispatchDemo.Begin();
            var source = new RecordingSource();
            MapDispatch.UseSourceForTests(source);
            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobKayseri, "rt-06-38-fastest"));
            var reads = MapDispatch.TrustedReadRequests;

            source.Next = MapDispatchResult.Failure("ROUTE_NOT_AVAILABLE");
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobKayseri));
            Assert.AreEqual(1, source.Calls);
            Assert.AreEqual(OpsContent.RouteRoadChanged, MapDispatch.MessageFor(MapDispatchDemo.JobKayseri));
            Assert.AreEqual(reads + 1, MapDispatch.TrustedReadRequests, "contracts, deliveries and road events are read again");

            Assert.IsFalse(MapDispatch.TryAccept(MapDispatchDemo.JobKayseri), "the same tap again sends nothing");
            Assert.AreEqual(1, source.Calls, "never sent again by itself or by a second tap");
            Assert.AreEqual(OpsContent.RouteRoadChanged, MapDispatch.MessageFor(MapDispatchDemo.JobKayseri), "the message stays");

            var card = Card();
            card.Present(Job(MapDispatchDemo.JobKayseri), MapDispatch.Road, true);
            Assert.AreEqual("Yol durumu değişti, rotanı yeniden seç.", card.MessageText, "it says what to do");

            // The player picks again (the same route or another): the next tap is a new command.
            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobKayseri, "rt-06-38-shortest"));
            source.Next = MapDispatchResult.Success();
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobKayseri));
            Assert.AreEqual(2, source.Calls);
            Assert.AreEqual("accept:" + MapDispatchDemo.JobKayseri + ":rt-06-38-shortest", source.Last);
        }

        [Test]
        public void RouteNotAvailableOnDepart_SendsNothingUntilAPick_AndATapSaysTheRoadChangedAgain()
        {
            MapDispatchDemo.Begin();
            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobKayseri, "rt-06-38-fastest"));
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobKayseri), "the demo accepts");
            var accepted = Job(MapDispatchDemo.JobKayseri);
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.CanStart(accepted));

            var source = new RecordingSource { Next = MapDispatchResult.Failure("ROUTE_NOT_AVAILABLE") };
            MapDispatch.UseSourceForTests(source);
            var reads = MapDispatch.TrustedReadRequests;
            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobKayseri));
            Assert.AreEqual(OpsContent.RouteRoadChanged, MapDispatch.MessageKey);
            Assert.AreEqual(reads + 1, MapDispatch.TrustedReadRequests);
            accepted = Job(MapDispatchDemo.JobKayseri);
            Assert.IsFalse(MapDispatch.CanStart(accepted), "depart waits for a new pick");
            var card = Card();
            card.Present(accepted, MapDispatch.Road, true);
            Assert.IsTrue(card.DepartInteractable, "the depart button takes the tap, it is not greyed");
            MapDispatch.Dismiss();
            Assert.IsFalse(MapDispatch.TryStart(MapDispatchDemo.JobKayseri), "a tap sends nothing");
            Assert.AreEqual(1, source.Calls);
            Assert.AreEqual(OpsContent.RouteRoadChanged, MapDispatch.MessageKey, "the tap says the road changed again");

            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobKayseri, "rt-06-38-fastest"));
            Assert.IsTrue(MapDispatch.CanStart(Job(MapDispatchDemo.JobKayseri)));
        }

        [Test]
        public void SignOut_ForgetsTheWaitForANewPick()
        {
            MapDispatchDemo.Begin();
            var source = new RecordingSource { Next = MapDispatchResult.Failure("ROUTE_NOT_AVAILABLE") };
            MapDispatch.UseSourceForTests(source);
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobKayseri));
            Assert.IsTrue(MapDispatch.AwaitingPick(MapDispatchDemo.JobKayseri));
            MapDispatch.SignOut();
            Assert.IsFalse(MapDispatch.AwaitingPick(MapDispatchDemo.JobKayseri), "the next player starts without the old wait");
        }

        // --- a double tap sends one command -----------------------------------------------------------------------

        [Test]
        public void DoubleTapWhileTheAnswerIsOnItsWay_SendsOneCommand()
        {
            MapDispatchDemo.Begin();
            var source = new RecordingSource { Hold = true };
            MapDispatch.UseSourceForTests(source);
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            Assert.IsFalse(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            Assert.AreEqual(1, source.Calls);
        }

        [Test]
        public void DoubleTapAfterTheAnswerBeforeTheTrustedRead_SendsOneCommand()
        {
            // The live source answers before getMyContracts shows the accepted contract: the card still shows the
            // offer for a moment, and a second tap must not send acceptContract again.
            MapDispatchDemo.Begin();
            var source = new RecordingSource();
            MapDispatch.UseSourceForTests(source);
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            Assert.AreEqual(MapDispatchPhase.Done, MapDispatch.Phase);
            Assert.IsFalse(MapDispatch.TryAccept(MapDispatchDemo.JobYalova), "the offer still shows, the command is not sent twice");
            Assert.AreEqual(1, source.Calls);

            MapDispatch.TrustedJobsApplied();
            source.Next = MapDispatchResult.Failure("CONTRACT_NOT_OFFERED");
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova), "after the read the card decides again");
            Assert.AreEqual(2, source.Calls);
        }

        sealed class RecordingSource : IMapDispatchSource
        {
            public int Calls;
            public string Last = "";
            public bool Hold;
            public MapDispatchResult Next = MapDispatchResult.Success();

            public bool IsDemo => false;

            public void Accept(string contractId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "accept:" + contractId + ":" + routeId;
                if (!Hold)
                    done(Next);
            }

            public void Start(string contractId, string truckId, string driverId, string trailerId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "start:" + contractId + ":" + routeId;
                if (!Hold)
                    done(Next);
            }

            public void Reroute(string deliveryId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "reroute:" + deliveryId + ":" + routeId;
                if (!Hold)
                    done(Next);
            }
        }
    }
}
