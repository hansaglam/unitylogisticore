using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ4 / İ3 client: route options and plans parsed from the DTOs, id-only command payloads, the dispatch flow
    /// (choose → accept → assign → depart → reroute) with its errors and the no-retry rule, the opt-in demo, the
    /// display helpers and the city panel's reads.
    /// </summary>
    public sealed class MapRouteChoiceTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc);
        DateTime _now;

        /// <summary>
        /// These checks are about the "no session" screens: the backend is held Unconfigured/offline for each test,
        /// whatever this editor's LocalClientEnvironment or emulator sign-in is, and restored afterwards.
        /// </summary>
        [SetUp]
        public void HoldNoSession()
        {
            ClientJobsRuntime.HoldNoSessionForTests();
        }

        [TearDown]
        public void ReleaseNoSession()
        {
            ClientJobsRuntime.ReleaseNoSessionForTests();
        }

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _now = Start;
            MapDispatchDemo.UseClockForTests(() => _now);
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatch.ResetForTests();
            MapDispatchDemo.UseClockForTests(null);
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapRoadEventsStore.ClearDemo();
            MapRoadEventsStore.ClearTrusted();
            MapWarehouseStore.ClearOverride();
        }

        // --- DTO parsing ---------------------------------------------------------------------------------------

        [Test]
        public void RouteOptions_ParseTwoAndThreeOptionsWithTheirOwnSettlement()
        {
            var three = ClientRouteChoiceParser.RouteOptions(new List<object>
            {
                OptionDto("rt-06-77-shortest", "shortest", 433, 201000, "168500", "21000", "ev-1"),
                OptionDto("rt-06-77-fastest", "fastest", 444, 199800, "150000", "88800"),
                OptionDto("rt-06-77-nomotorway", "nomotorway", 453, 234000, "227500", "0")
            });
            Assert.AreEqual(3, three.Length);
            var options = MapRouteChoiceBridge.Options(three);
            Assert.AreEqual(MapRouteKind.Shortest, options[0].Kind);
            Assert.AreEqual(MapRouteKind.Fastest, options[1].Kind);
            Assert.AreEqual(MapRouteKind.NoMotorway, options[2].Kind);
            Assert.AreEqual(433, options[0].DistanceKm);
            Assert.AreEqual(201000L, options[0].DurationMs);
            Assert.AreEqual("168500", options[0].Settlement.NetReward, "each option carries its own net");
            Assert.AreEqual("88800", options[1].Settlement.TollCost, "each option carries its own toll");
            CollectionAssert.AreEqual(new[] { "ev-1" }, options[0].ActiveEventIds);
            Assert.IsFalse(options[1].HasEvents);

            var two = ClientRouteChoiceParser.RouteOptions(new List<object>
            {
                OptionDto("rt-06-38-shortest", "shortest", 355, 183600, "153000", "0"),
                OptionDto("rt-06-38-fastest", "fastest", 384, 177600, "100700", "45800")
            });
            Assert.AreEqual(2, two.Length);
        }

        [Test]
        public void RouteOptions_AMalformedRowDropsTheWholeList()
        {
            var bad = OptionDto("rt-06-77-shortest", "shortest", 433, 201000, "168500", "0");
            bad["routeId"] = "06-77";
            Assert.AreEqual(0, ClientRouteChoiceParser.RouteOptions(new List<object> { bad }).Length);
            var noEdges = OptionDto("rt-06-77-fastest", "fastest", 444, 199800, "150000", "0");
            noEdges.Remove("edgeIds");
            Assert.AreEqual(0, ClientRouteChoiceParser.RouteOptions(new List<object> { noEdges }).Length);
            Assert.AreEqual(0, ClientRouteChoiceParser.RouteOptions(null).Length);
            Assert.AreEqual(0, ClientRouteChoiceParser.RouteOptions("x").Length);
        }

        [Test]
        public void Plan_ParsesDelaysEventsAheadAndRerouteOptions()
        {
            var reroute = OptionDto("rt-14-77-nomotorway", "nomotorway", 280, -1, "120000", "0");
            reroute["fromNodeId"] = "tr-14-bolu";
            reroute["expectedArrivalAt"] = "2026-12-12T11:30:00.000Z";
            var plan = ClientRouteChoiceParser.Plan(new Dictionary<string, object>
            {
                { "policy", "lc_dev_route_plan_v1" },
                { "rerouteCount", 1 },
                { "maxReroutes", 2 },
                { "passedNodeIndex", 2 },
                { "nodeTimes", new List<object> { "2026-12-12T09:00:00.000Z", "2026-12-12T09:40:00.000Z" } },
                { "delays", new List<object> { new Dictionary<string, object> { { "eventId", "ev-1" }, { "edgeId", "e-81-14" }, { "type", "snow" }, { "extraMinutes", 90 }, { "extraMs", 54000 }, { "appliedAt", "2026-12-12T09:20:00.000Z" } } } },
                { "eventsAhead", new List<object> { "ev-2" } },
                { "rerouteOptions", new List<object> { reroute } }
            });
            Assert.IsTrue(plan.Present);
            var mapped = MapRouteChoiceBridge.Plan(plan, "shortest");
            Assert.AreEqual(1, mapped.RerouteCount);
            Assert.AreEqual(2, mapped.MaxReroutes);
            Assert.AreEqual(2, mapped.PassedNodeIndex);
            Assert.AreEqual(1, mapped.Delays.Length);
            Assert.AreEqual(MapRoadEventType.Snow, mapped.Delays[0].Type);
            Assert.AreEqual(90, mapped.Delays[0].ExtraMinutes);
            CollectionAssert.AreEqual(new[] { "ev-2" }, mapped.EventsAhead);
            Assert.AreEqual(1, mapped.RerouteOptions.Length);
            Assert.AreEqual("tr-14-bolu", mapped.RerouteOptions[0].FromNodeId);
            Assert.IsTrue(mapped.CanReroute);
            Assert.IsFalse(mapped.RerouteLimitReached);
            Assert.IsTrue(mapped.TryReroute("rt-14-77-nomotorway", out _));
            Assert.IsFalse(mapped.TryReroute("rt-06-77-shortest", out _), "only the plan's own reroute ids");

            Assert.IsFalse(ClientRouteChoiceParser.Plan(null).Present);
            Assert.IsFalse(ClientRouteChoiceParser.Plan(new Dictionary<string, object> { { "rerouteCount", 0 } }).Present);
        }

        [Test]
        public void RoadEvents_ParseTheWorldSummaryAndWhichDeliveriesTheyLieOn()
        {
            Assert.IsTrue(ClientRouteChoiceParser.TryRoadEvents(new Dictionary<string, object>
            {
                { "networkVersion", "tr-roads-v1" },
                { "winter", true },
                { "events", new List<object>
                    {
                        new Dictionary<string, object> { { "eventId", "ev-1" }, { "edgeId", "e-81-14" }, { "type", "snow" }, { "extraMinutes", 90 }, { "startsAt", "a" }, { "endsAt", "b" } },
                        new Dictionary<string, object> { { "eventId", "ev-2" }, { "edgeId", "e-16-10" }, { "type", "accident" }, { "extraMinutes", 30 } }
                    }
                },
                { "onMyRoutes", new List<object> { new Dictionary<string, object> { { "eventId", "ev-1" }, { "deliveryIds", new List<object> { "d-1" } } } } }
            }, out var state));
            var events = MapRouteChoiceBridge.Events(state);
            Assert.AreEqual(2, events.Events.Length);
            Assert.IsTrue(events.Winter);
            Assert.IsTrue(events.Events[0].OnMyRoute);
            Assert.IsFalse(events.Events[1].OnMyRoute);
            Assert.IsTrue(events.OnDelivery("ev-1", "d-1"));
            Assert.IsFalse(events.OnDelivery("ev-1", "d-2"));
            Assert.AreEqual(MapRoadEventType.Accident, events.Events[1].Type);
            Assert.IsFalse(ClientRouteChoiceParser.TryRoadEvents("nope", out _));
        }

        // --- id-only payloads ----------------------------------------------------------------------------------

        [Test]
        public void Payloads_CarryOnlyTheIds()
        {
            var accept = ClientValue.AcceptContractPayload("contract_1", "rt-06-77-fastest");
            CollectionAssert.AreEquivalent(new[] { "contractId", "routeId" }, accept.Keys);
            Assert.IsTrue(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.AcceptContract, accept));
            CollectionAssert.AreEquivalent(new[] { "contractId" }, ClientValue.AcceptContractPayload("contract_1", "").Keys);

            var start = ClientValue.StartDeliveryPayload("contract_1", "truck_1", "driver_1", "", "rt-06-77-fastest");
            CollectionAssert.AreEquivalent(new[] { "contractId", "truckId", "driverId", "routeId" }, start.Keys);
            Assert.IsTrue(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.StartDelivery, start));

            var reroute = ClientValue.ReroutePayload("delivery_1", "rt-14-77-nomotorway");
            CollectionAssert.AreEquivalent(new[] { "deliveryId", "routeId" }, reroute.Keys);
            Assert.IsTrue(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.RerouteDelivery, reroute));
        }

        [Test]
        public void Payloads_WithRouteDataOrBadIdsAreRefused()
        {
            var accept = ClientValue.AcceptContractPayload("contract_1", "rt-06-77-fastest");
            accept["distanceKm"] = 444;
            Assert.IsFalse(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.AcceptContract, accept), "no route data travels");
            Assert.IsFalse(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.AcceptContract,
                ClientValue.AcceptContractPayload("contract_1", "fastest")));
            Assert.IsFalse(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.AcceptContract,
                ClientValue.AcceptContractPayload("contract_1", "rt-14-77-fastest-x")));
            var start = ClientValue.StartDeliveryPayload("contract_1", "truck_1", "driver_1", "", "rt-06-77-fastest");
            start["settlement"] = "1";
            Assert.IsFalse(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.StartDelivery, start));
            Assert.IsFalse(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.RerouteDelivery,
                ClientValue.ReroutePayload("delivery_1", "")));
            Assert.IsFalse(ClientValue.TryValidateCommandPayload(ClientCallableCatalog.RerouteDelivery,
                ClientValue.ReroutePayload("delivery 1", "rt-14-77-nomotorway")));
            Assert.IsTrue(ClientRouteIds.IsRerouteRouteId("rt-gerede-77-fastest"), "a junction start is allowed for a reroute");
            Assert.IsFalse(ClientRouteIds.IsOptionRouteId("rt-gerede-77-fastest"), "but not for an offer");
            Assert.IsTrue(ClientCallableCatalog.IsSupportedPlayerCommand(ClientCallableCatalog.RerouteDelivery));
        }

        // --- dispatch flow (fake backend source) ---------------------------------------------------------------

        [Test]
        public void Dispatch_SendsOnlyTheChosenRouteIdAndNeverRetries()
        {
            MapDispatchDemo.Begin();
            var source = new RecordingSource();
            MapDispatch.UseSourceForTests(source);

            // Owner decision (2nd İ4 test): the shortest route is preselected, so the job is ready at once.
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobYalova, out var offer));
            Assert.AreEqual("rt-06-77-shortest", MapDispatch.ChosenRoute(offer), "the shortest route is preselected");
            Assert.IsTrue(MapDispatch.RouteReady(offer));
            Assert.AreEqual(0, source.Calls, "preselecting sends nothing");

            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-fastest"));
            Assert.IsFalse(MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-38-fastest"), "an id the job does not offer");
            source.Next = MapDispatchResult.NoAnswer();
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            Assert.AreEqual("accept:" + MapDispatchDemo.JobYalova + ":rt-06-77-fastest", source.Last);
            Assert.AreEqual(MapDispatchPhase.Uncertain, MapDispatch.Phase);
            Assert.AreEqual(OpsContent.RouteUncertain, MapDispatch.MessageKey);
            Assert.AreEqual(1, source.Calls, "no automatic retry");
        }

        [Test]
        public void Dispatch_LiveHoldAndRouteErrorsShowTheirKeys()
        {
            MapDispatchDemo.Begin();
            var source = new RecordingSource();
            MapDispatch.UseSourceForTests(source);
            MapDispatch.ChooseRoute(MapDispatchDemo.JobKayseri, "rt-06-38-shortest");

            source.Next = MapDispatchResult.Failure("LIVE_HOLD");
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobKayseri));
            Assert.AreEqual(OpsContent.ErrorLiveHold, MapDispatch.MessageFor(MapDispatchDemo.JobKayseri));

            source.Next = MapDispatchResult.Failure("ROUTE_NOT_AVAILABLE");
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobKayseri));
            Assert.AreEqual(OpsContent.RouteRoadChanged, MapDispatch.MessageKey, "Görev 8: the accept says the road changed, pick again");
            Assert.AreEqual("errors.route_not_available", OpsContent.ErrorRouteNotAvailable);
            Assert.AreEqual("errors.reroute_limit_reached", MapDispatch.ErrorKey("REROUTE_LIMIT_REACHED"));
            Assert.AreEqual(OpsContent.ErrorRerouteLimitReached, OpsContent.CommandErrorKey("REROUTE_LIMIT_REACHED"));
            Assert.AreEqual(2, source.Calls, "each send is one tap");
        }

        // --- the opt-in demo -----------------------------------------------------------------------------------

        [Test]
        public void Demo_IsOptInAndNeverTouchesTheTrustedStores()
        {
            Assert.IsFalse(MapDispatchDemo.Active);
            Assert.AreEqual(MapJobsStatus.Unconfigured, MapDispatch.Jobs.Status);
            MapDispatchDemo.Begin();
            Assert.IsTrue(MapDispatch.Demo);
            Assert.AreEqual(5, MapDispatch.Jobs.Items.Length, "four 2–3 route jobs and the İ6 single-route job");
            Assert.AreEqual(MapJobsStatus.Unconfigured, MapJobsStore.Current.Status, "the trusted store stays empty");
            Assert.AreEqual(11, MapRoadEventsStore.Current.Events.Length, "one event of every type, and the fog's second road");
            Assert.IsTrue(MapRoadEventsStore.ShowingDemo);
            Assert.IsTrue(MapDispatch.Source.IsDemo);
            MapDispatchDemo.End();
            Assert.IsFalse(MapRoadEventsStore.ShowingDemo);
            Assert.AreEqual(MapJobsStatus.Unconfigured, MapDispatch.Jobs.Status);
        }

        [Test]
        public void Demo_RunsTheWholeFlowFromRouteToReroute()
        {
            MapDispatchDemo.Begin();
            var jobs = MapDispatch.Jobs;
            Assert.IsTrue(jobs.TryGet(MapDispatchDemo.JobYalova, out var offer));
            Assert.AreEqual(3, offer.RouteOptions.Length);
            Assert.IsTrue(offer.HasRouteChoice);
            Assert.IsTrue(jobs.TryGet(MapDispatchDemo.JobKayseri, out var two));
            Assert.AreEqual(2, two.RouteOptions.Length);

            // Route.
            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-shortest"));
            Assert.AreEqual(0, MapDispatch.ChosenIndex(MapDispatch.Jobs.Items[0]));
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            Assert.AreEqual("acceptContract:" + MapDispatchDemo.JobYalova + ":rt-06-77-shortest", MapDispatchDemo.LastIntent);
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobYalova, out var accepted));
            Assert.AreEqual(MapJobContractStatus.Accepted, accepted.ContractStatus);
            Assert.AreEqual("rt-06-77-shortest", accepted.SelectedRouteId);
            Assert.AreEqual("rt-06-77-shortest", MapDispatch.ChosenRoute(accepted), "the backend's recorded route stays picked");

            // Assign.
            Assert.IsFalse(MapDispatch.TryStart(MapDispatchDemo.JobYalova));
            Assert.AreEqual(OpsContent.RouteNeedEquipment, MapDispatch.MessageKey);
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.EquipmentReady(accepted), "the demo truck and driver are picked");

            // Depart.
            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobYalova));
            Assert.AreEqual(OpsContent.RouteDeparted, MapDispatch.MessageKey);
            Assert.IsTrue(MapDispatchDemo.LastIntent.EndsWith(":rt-06-77-shortest", StringComparison.Ordinal));
            var road = MapDispatch.Road;
            Assert.AreEqual(1, road.Items.Length);
            var delivery = road.Items[0];
            Assert.AreEqual(MapRoadLifecycle.Active, delivery.Lifecycle);
            Assert.AreEqual(0, delivery.Plan.Delays.Length);
            CollectionAssert.AreEqual(new[] { MapDispatchDemo.EventSnow }, delivery.Plan.EventsAhead);
            Assert.IsTrue(MapRoadEventsStore.Current.OnDelivery(MapDispatchDemo.EventSnow, delivery.DeliveryId));
            Assert.AreEqual(2, delivery.Plan.RerouteOptions.Length);
            var firstArrival = delivery.ExpectedArrivalAt;

            // The snow is reached: the arrival moves later.
            _now = Start.AddSeconds(MapDispatchDemo.DelayAfterSeconds + 1d);
            Assert.IsTrue(MapDispatchDemo.Advance());
            Assert.IsFalse(MapDispatchDemo.Advance(), "nothing new on the next poll");
            delivery = MapDispatch.Road.Items[0];
            Assert.AreEqual(1, delivery.Plan.Delays.Length);
            Assert.AreEqual(MapRoadEventType.Snow, delivery.Plan.Delays[0].Type);
            Assert.IsTrue(MapDispatchCopy.IsLater(delivery.ExpectedArrivalAt, firstArrival));

            // Reroute twice, then the limit.
            Assert.IsFalse(MapDispatch.TryReroute(delivery.DeliveryId, "rt-06-38-fastest"));
            Assert.AreEqual(OpsContent.ErrorRouteNotAvailable, MapDispatch.MessageKey);
            Assert.IsTrue(MapDispatch.TryReroute(delivery.DeliveryId, "rt-06-77-nomotorway"));
            Assert.AreEqual(OpsContent.RouteRerouted, MapDispatch.MessageKey);
            Assert.AreEqual("rerouteDelivery:" + delivery.DeliveryId + ":rt-06-77-nomotorway", MapDispatchDemo.LastIntent);
            delivery = MapDispatch.Road.Items[0];
            Assert.AreEqual(1, delivery.Plan.RerouteCount);
            Assert.AreEqual("rt-06-77-nomotorway", delivery.RouteId);
            Assert.IsTrue(MapDispatch.TryReroute(delivery.DeliveryId, delivery.Plan.RerouteOptions[0].RouteId));
            delivery = MapDispatch.Road.Items[0];
            Assert.IsTrue(delivery.Plan.RerouteLimitReached);
            Assert.IsFalse(MapDispatch.CanReroute(delivery));
            var calls = MapDispatchDemo.Calls;
            Assert.IsFalse(MapDispatch.TryReroute(delivery.DeliveryId, "rt-06-77-fastest"));
            Assert.AreEqual(OpsContent.ErrorRerouteLimitReached, MapDispatch.MessageKey);
            Assert.AreEqual(calls, MapDispatchDemo.Calls, "refused on the client, nothing sent");
        }

        // --- display helpers -----------------------------------------------------------------------------------

        [Test]
        public void Copy_ColoursTheSelectedRouteOrangeTheOthersGreyAndGivesEachEventItsIcon()
        {
            Assert.AreEqual(MapTransportStyles.RoadOrange, MapDispatchCopy.RouteColor(true));
            Assert.AreEqual(MapDispatchCopy.OtherRouteColor, MapDispatchCopy.RouteColor(false));
            var grey = MapDispatchCopy.OtherRouteColor;
            Assert.Less(Mathf.Max(Mathf.Abs(grey.r - grey.g), Mathf.Abs(grey.g - grey.b), Mathf.Abs(grey.r - grey.b)), 0.1f, "grey, not a hue");
            Assert.AreEqual(OpsContent.RouteKindShortest, MapDispatchCopy.KindKey(MapRouteKind.Shortest));
            Assert.AreEqual(OpsContent.RouteKindFastest, MapDispatchCopy.KindKey(MapRouteKind.Fastest));
            Assert.AreEqual(OpsContent.RouteKindNoMotorway, MapDispatchCopy.KindKey(MapRouteKind.NoMotorway));
            Assert.AreEqual("car_crash", MapDispatchCopy.EventIcon(MapRoadEventType.Accident));
            Assert.AreEqual("construction", MapDispatchCopy.EventIcon(MapRoadEventType.RoadWorks));
            Assert.AreEqual("weather_snowy", MapDispatchCopy.EventIcon(MapRoadEventType.Snow));
            Assert.AreEqual("block", MapDispatchCopy.EventIcon(MapRoadEventType.PassClosure));
            Assert.AreEqual("warning", MapDispatchCopy.EventIcon(MapRoadEventType.Unknown));
            Assert.AreEqual(OpsContent.CityRegionIcAnadolu, MapDispatchCopy.RegionKey("ic_anadolu"));
            Assert.AreEqual("", MapDispatchCopy.RegionKey("atlantis"));
            Assert.AreEqual(OpsContent.JunctionGerede, MapDispatchCopy.JunctionKey("tr-j-gerede"));
            Assert.AreEqual("", MapDispatchCopy.JunctionKey("tr-06-ankara"));
            CollectionAssert.Contains(OpsContent.Keys, MapDispatchCopy.JunctionKey("tr-j-bozuyuk"));
        }

        [Test]
        public void Copy_FormatsBackendValuesWithoutDerivingThem()
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            Assert.AreEqual("", MapDispatchCopy.Duration(-1, culture), "an absent duration shows nothing");
            Assert.AreEqual("", MapDispatchCopy.Money("", "LGC", 2, culture));
            // Owner decision (fb3): no raw date is shown; an unreadable time gives no arrival line at all.
            Assert.IsFalse(MapCountdownCopy.TryUtc("not a time", out _));
            Assert.IsTrue(MapDispatchCopy.IsLater("2026-12-12T10:00:00.000Z", "2026-12-12T09:00:00.000Z"));
            Assert.IsFalse(MapDispatchCopy.IsLater("2026-12-12T09:00:00.000Z", "2026-12-12T09:00:00.000Z"));
            Assert.IsFalse(MapDispatchCopy.IsLater("x", "2026-12-12T09:00:00.000Z"));
            Assert.AreEqual("a · b", MapDispatchCopy.Join("a", "b"));
            Assert.AreEqual("a", MapDispatchCopy.Join("a", ""));
            Assert.AreEqual("Toll 5", MapDispatchCopy.Format("Toll {0}", "5", culture));
            Assert.AreEqual("bad {", MapDispatchCopy.Format("bad {", "5", culture), "a broken pattern never throws");
        }

        [Test]
        public void Keys_AreInTheKeyListWithEnglishTurkishAndGerman()
        {
            string[] keys =
            {
                OpsContent.RouteTitle, OpsContent.RouteReroute, OpsContent.RouteArrivalLater, OpsContent.CityOffersEmpty,
                OpsContent.CityWarehouseHint, OpsContent.ErrorRouteNotAvailable, OpsContent.ErrorRerouteLimitReached,
                OpsContent.RouteDemoOpen, OpsContent.RouteEventSnow, OpsContent.CityPlate
            };
            for (var i = 0; i < keys.Length; i++)
            {
                CollectionAssert.Contains(OpsContent.Keys, keys[i]);
                var found = false;
                for (var j = 0; j < OpsContent.Lines.Length; j++)
                {
                    if (OpsContent.Lines[j].Key != keys[i])
                        continue;
                    found = true;
                    Assert.IsFalse(string.IsNullOrEmpty(OpsContent.Lines[j].English), keys[i]);
                    Assert.IsFalse(string.IsNullOrEmpty(OpsContent.Lines[j].Turkish), keys[i]);
                    Assert.IsFalse(string.IsNullOrEmpty(OpsContent.Lines[j].German), keys[i]);
                }

                Assert.IsTrue(found, keys[i]);
            }

            Assert.AreEqual("Rotayı değiştir", Turkish(OpsContent.RouteReroute));
        }

        // --- map preview ---------------------------------------------------------------------------------------

        [Test]
        public void Preview_ChangesOnlyWhenTheOptionsOrThePickChange()
        {
            MapDispatchDemo.Begin();
            MapDispatch.Jobs.TryGet(MapDispatchDemo.JobYalova, out var item);
            var before = MapRoutePreview.Version;
            MapRoutePreview.Show(item.ContractId, item.RouteOptions, -1);
            Assert.AreEqual(3, MapRoutePreview.Count);
            Assert.AreEqual(-1, MapRoutePreview.Picked);
            var shown = MapRoutePreview.Version;
            Assert.Greater(shown, before);
            MapRoutePreview.Show(item.ContractId, item.RouteOptions, -1);
            Assert.AreEqual(shown, MapRoutePreview.Version, "same request, no rebuild");
            for (var i = 0; i < 3; i++)
                Assert.AreEqual(MapDispatchCopy.OtherRouteColor, MapRoutePreview.ColorOf(i), "nothing picked: all grey");
            MapRoutePreview.Show(item.ContractId, item.RouteOptions, 1);
            Assert.AreEqual(1, MapRoutePreview.Picked);
            Assert.AreEqual(MapDispatchCopy.SelectedRouteColor, MapRoutePreview.ColorOf(1));
            Assert.AreEqual(MapDispatchCopy.OtherRouteColor, MapRoutePreview.ColorOf(0));
            Assert.AreEqual(MapDispatchCopy.OtherRouteColor, MapRoutePreview.ColorOf(2));
            MapRoutePreview.Clear();
            Assert.AreEqual(0, MapRoutePreview.Count);
        }

        // --- city panel reads ----------------------------------------------------------------------------------

        [Test]
        public void CityPanel_ListsOnlyOpenOffersLeavingTheCity()
        {
            MapDispatchDemo.Begin();
            var ankara = MapCityPanelModel.Offers(MapDispatch.Jobs, "tr-06-ankara");
            Assert.AreEqual(4, ankara.Count, "Yalova, Kayseri, Antalya and the single-route Çankırı job");
            Assert.AreEqual(MapDispatchDemo.JobYalova, ankara[0].ContractId);
            Assert.AreEqual(3, ankara[0].OptionCount);
            var istanbul = MapCityPanelModel.Offers(MapDispatch.Jobs, "tr-34-istanbul");
            Assert.AreEqual(1, istanbul.Count);
            Assert.AreEqual("tr-35-izmir", istanbul[0].DestinationCityId);
            Assert.AreEqual(0, MapCityPanelModel.Offers(MapDispatch.Jobs, "tr-35-izmir").Count, "a destination is not an origin");

            MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-shortest");
            MapDispatch.TryAccept(MapDispatchDemo.JobYalova);
            Assert.AreEqual(3, MapCityPanelModel.Offers(MapDispatch.Jobs, "tr-06-ankara").Count, "an accepted job is no longer an offer");
            Assert.AreEqual(0, MapCityPanelModel.Offers(MapJobsSnapshot.Unconfigured(), "tr-06-ankara").Count);
        }

        [Test]
        public void CityPanel_ReadsTheWarehouseFromTheStoreOnly()
        {
            Assert.AreEqual(MapCityWarehouse.Unknown, MapCityPanelModel.Warehouse(MapWarehouseSnapshot.Unconfigured(), "tr-06-ankara"));
            var owned = MapWarehouseSnapshot.Fixture(MapWarehouseStatus.Ready, new[] { Warehouse("tr-06-ankara", true) });
            Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(owned, "tr-06-ankara"));
            Assert.AreEqual(MapCityWarehouse.None, MapCityPanelModel.Warehouse(owned, "tr-34-istanbul"));
            var notMine = MapWarehouseSnapshot.Fixture(MapWarehouseStatus.Ready, new[] { Warehouse("tr-06-ankara", false) });
            Assert.AreEqual(MapCityWarehouse.None, MapCityPanelModel.Warehouse(notMine, "tr-06-ankara"));
        }

        // --- helpers -------------------------------------------------------------------------------------------

        static MapWarehouseItem Warehouse(string cityId, bool owned)
        {
            return new MapWarehouseItem("wh_1", "lc_dev_warehouse_v1", "regional", cityId, MapWarehouseSiteStatus.Operational, 1, "", "", "", owned);
        }

        static string Turkish(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i].Turkish;
            }

            return "";
        }

        static Dictionary<string, object> OptionDto(string routeId, string kind, int km, long durationMs, string net, string toll, string eventId = null)
        {
            var option = new Dictionary<string, object>
            {
                { "routeId", routeId },
                { "kind", kind },
                { "nodeIds", new List<object> { "tr-06-ankara", "tr-77-yalova" } },
                { "edgeIds", new List<object> { "e-a" } },
                { "distanceKm", km },
                { "motorwayKm", 0 },
                { "mountainPass", false },
                { "driveMinutes", 300 },
                { "xp", 20 },
                { "settlement", Settlement(net, toll) },
                { "activeEventIds", eventId == null ? new List<object>() : new List<object> { eventId } }
            };
            if (durationMs >= 0)
                option["durationMs"] = durationMs;
            return option;
        }

        static Dictionary<string, object> Settlement(string net, string toll)
        {
            return new Dictionary<string, object>
            {
                { "settlementVersion", 1 },
                { "policy", "lc_dev_settlement_v2" },
                { "grossReward", "412500" },
                { "fuelCost", "98000" },
                { "driverCost", "52000" },
                { "maintenanceCost", "21000" },
                { "tollCost", toll },
                { "totalOperatingCosts", "244000" },
                { "netReward", net },
                { "currency", "LGC" },
                { "scale", 2 }
            };
        }

        sealed class RecordingSource : IMapDispatchSource
        {
            public int Calls;
            public string Last = "";
            public MapDispatchResult Next = MapDispatchResult.Success();

            public bool IsDemo => false;

            public void Accept(string contractId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "accept:" + contractId + ":" + routeId;
                done(Next);
            }

            public void Start(string contractId, string truckId, string driverId, string trailerId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "start:" + contractId + ":" + routeId;
                done(Next);
            }

            public void Reroute(string deliveryId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "reroute:" + deliveryId + ":" + routeId;
                done(Next);
            }
        }
    }
}
