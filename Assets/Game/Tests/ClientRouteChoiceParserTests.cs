using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ10 (ROUTE_CHOICE_CONTRACT "İ10 eki") on the client parser: the optional <c>placeKey</c> of a road event and
    /// a delay, <c>clear_road</c> with its negative minutes, a negative <c>extraMs</c> read as it is (it used to turn
    /// into −1), and a type this client does not know read without an error.
    /// </summary>
    public sealed class ClientRouteChoiceParserTests
    {
        static Dictionary<string, object> EventRow(string id, string edge, string type, object minutes)
        {
            return new Dictionary<string, object>
            {
                { "eventId", id },
                { "edgeId", edge },
                { "type", type },
                { "extraMinutes", minutes },
                { "startsAt", "2026-12-20T09:00:00.000Z" },
                { "endsAt", "2026-12-20T11:00:00.000Z" }
            };
        }

        static ClientRoadEventsState Read(params Dictionary<string, object>[] rows)
        {
            var list = new List<object>();
            for (var i = 0; i < rows.Length; i++)
                list.Add(rows[i]);
            Assert.IsTrue(ClientRouteChoiceParser.TryRoadEvents(new Dictionary<string, object>
            {
                { "networkVersion", "lc_tr_roads_v1" },
                { "winter", true },
                { "events", list },
                { "onMyRoutes", new List<object>() }
            }, out var state));
            return state;
        }

        static ClientDeliveryPlan PlanWith(Dictionary<string, object> delay)
        {
            return ClientRouteChoiceParser.Plan(new Dictionary<string, object>
            {
                { "policy", "lc_dev_route_plan_v1" },
                { "rerouteCount", 0 },
                { "maxReroutes", 2 },
                { "passedNodeIndex", 1 },
                { "delays", new List<object> { delay } }
            });
        }

        // --- Görev 8 eki: the server's real-time extra (ROUTE_CHOICE_CONTRACT "Görev 8 eki") ---------------------------

        static Dictionary<string, object> OptionRow(object activeEvents)
        {
            var row = new Dictionary<string, object>
            {
                { "routeId", "rt-06-77-shortest" },
                { "kind", "shortest" },
                { "nodeIds", new List<object> { "tr-06-ankara", "tr-77-yalova" } },
                { "edgeIds", new List<object> { "e-81-14" } },
                { "distanceKm", 433 },
                { "motorwayKm", 300 },
                { "mountainPass", true },
                { "driveMinutes", 335 },
                { "durationMs", 201000 },
                { "xp", 22 },
                { "activeEventIds", new List<object> { "ev-1-e-81-14", "ev-1-e-06-68" } }
            };
            if (activeEvents != null)
                row["activeEvents"] = activeEvents;
            return row;
        }

        static ClientRouteOption ReadOption(object activeEvents)
        {
            var options = ClientRouteChoiceParser.RouteOptions(new List<object> { OptionRow(activeEvents) });
            Assert.AreEqual(1, options.Length);
            return options[0];
        }

        [Test]
        public void RouteOption_ReadsActiveEventsWithTheirExtraMs_AClearRoadNegative()
        {
            var option = ReadOption(new List<object>
            {
                new Dictionary<string, object> { { "eventId", "ev-1-e-81-14" }, { "extraMs", 72000 } },
                new Dictionary<string, object> { { "eventId", "ev-1-e-06-68" }, { "extraMs", -9600 } }
            });
            Assert.AreEqual(2, option.ActiveEvents.Length);
            Assert.AreEqual("ev-1-e-81-14", option.ActiveEvents[0].EventId);
            Assert.AreEqual(72000L, option.ActiveEvents[0].ExtraMs);
            Assert.AreEqual(-9600L, option.ActiveEvents[1].ExtraMs);
            var mapped = MapRouteChoiceBridge.Option(option);
            Assert.IsTrue(mapped.TryExtraMs("ev-1-e-06-68", out var saved));
            Assert.AreEqual(-9600L, saved);
            Assert.IsFalse(mapped.TryExtraMs("ev-other", out _), "an event the option does not list has no time");
        }

        [Test]
        public void RouteOption_WithoutActiveEvents_KeepsItsIdsAndHasNoTime()
        {
            var option = ReadOption(null);
            Assert.AreEqual(2, option.ActiveEventIds.Length, "the ids stay");
            Assert.AreEqual(0, option.ActiveEvents.Length);
            Assert.IsFalse(MapRouteChoiceBridge.Option(option).TryExtraMs("ev-1-e-81-14", out _));
            var broken = ReadOption(new List<object> { new Dictionary<string, object> { { "eventId", "ev-1-e-81-14" } }, "x" });
            Assert.IsFalse(MapRouteChoiceBridge.Option(broken).TryExtraMs("ev-1-e-81-14", out _), "no extraMs, no time");
        }

        [Test]
        public void RoadEvent_ReadsItsExtraMs_AndWithoutItHasNone()
        {
            var timed = EventRow("ev-1", "e-06-68", "clear_road", -12);
            timed["extraMs"] = -9600;
            var state = Read(timed, EventRow("ev-2", "e-81-14", "snow", 90));
            Assert.AreEqual(-9600L, state.Events[0].ExtraMs);
            Assert.AreEqual(ClientRouteDelay.NoExtraMs, state.Events[1].ExtraMs, "an older server sends no extraMs");
            var events = MapRouteChoiceBridge.Events(state);
            Assert.AreEqual(-9600L, events.Events[0].ExtraMs);
            Assert.AreEqual(ClientRouteDelay.NoExtraMs, events.Events[1].ExtraMs);
        }

        [Test]
        public void RoadEvent_CarriesThePlaceKeyWhenTheBackendSendsOne()
        {
            var named = EventRow("ev-1", "e-81-14", "snow", 60);
            named["placeKey"] = "place.tr.bolu_dagi";
            var state = Read(named, EventRow("ev-2", "e-06-71", "road_works", 40));
            Assert.AreEqual("place.tr.bolu_dagi", state.Events[0].PlaceKey);
            Assert.AreEqual("", state.Events[1].PlaceKey, "no key on an unnamed edge: the field is absent");

            var snapshot = MapRouteChoiceBridge.Events(state);
            Assert.AreEqual("place.tr.bolu_dagi", snapshot.Events[0].PlaceKey);
            Assert.AreEqual("", snapshot.Events[1].PlaceKey);
        }

        [Test]
        public void RoadEvent_AMalformedPlaceKeyIsIgnoredAndTheEventStays()
        {
            var odd = EventRow("ev-1", "e-81-14", "snow", 60);
            odd["placeKey"] = "Bolu Dağı";
            var number = EventRow("ev-2", "e-81-14", "snow", 60);
            number["placeKey"] = 7;
            var state = Read(odd, number);
            Assert.AreEqual(2, state.Events.Length, "the events are still read");
            Assert.AreEqual("", state.Events[0].PlaceKey, "not a place key: the label falls back to the end cities");
            Assert.AreEqual("", state.Events[1].PlaceKey);
        }

        [Test]
        public void ClearRoad_IsReadWithItsNegativeMinutes()
        {
            var state = Read(EventRow("ev-1", "e-22-34", "clear_road", -12));
            Assert.AreEqual("clear_road", state.Events[0].Type);
            Assert.AreEqual(-12, state.Events[0].ExtraMinutes);
            var mapped = MapRouteChoiceBridge.Events(state).Events[0];
            Assert.AreEqual(MapRoadEventType.ClearRoad, mapped.Type);
            Assert.AreEqual(-12, mapped.ExtraMinutes, "the DTO's minutes, as they are");
            Assert.AreEqual(MapRoadEventType.ClearRoad, MapRoadEvent.ParseType("clear_road"));
        }

        [Test]
        public void Delay_ReadsANegativeExtraMsAsItIs()
        {
            var row = new Dictionary<string, object>
            {
                { "eventId", "ev-9" },
                { "edgeId", "e-81-14" },
                { "type", "clear_road" },
                { "extraMinutes", -12 },
                { "extraMs", -7200 },
                { "appliedAt", "2026-12-20T09:20:00.000Z" },
                { "placeKey", "place.tr.bolu_dagi" }
            };
            var plan = PlanWith(row);
            Assert.AreEqual(1, plan.Delays.Length);
            Assert.AreEqual(-7200L, plan.Delays[0].ExtraMs, "int −7200 stays −7200");
            Assert.AreEqual(-12, plan.Delays[0].ExtraMinutes);
            Assert.AreEqual("place.tr.bolu_dagi", plan.Delays[0].PlaceKey);

            row["extraMs"] = -7200L;
            Assert.AreEqual(-7200L, PlanWith(row).Delays[0].ExtraMs, "long");
            row["extraMs"] = -7200d;
            Assert.AreEqual(-7200L, PlanWith(row).Delays[0].ExtraMs, "double from JSON");
            row["extraMs"] = 54000;
            Assert.AreEqual(54000L, PlanWith(row).Delays[0].ExtraMs, "a delay stays positive");

            row.Remove("extraMs");
            Assert.AreEqual(ClientRouteDelay.NoExtraMs, PlanWith(row).Delays[0].ExtraMs, "absent is told apart from any real value");
            row["extraMs"] = -7.5d;
            Assert.AreEqual(ClientRouteDelay.NoExtraMs, PlanWith(row).Delays[0].ExtraMs, "not a whole number: absent");

            row["extraMs"] = -7200;
            var mapped = MapRouteChoiceBridge.Plan(PlanWith(row), "shortest");
            Assert.AreEqual(-7200L, mapped.Delays[0].ExtraMs);
            Assert.AreEqual(MapRoadEventType.ClearRoad, mapped.Delays[0].Type);
            Assert.AreEqual("place.tr.bolu_dagi", mapped.Delays[0].PlaceKey);
        }

        [Test]
        public void UnknownType_IsReadAndFallsBackToTheGenericIconAndName()
        {
            ClientRoadEventsState state = default;
            Assert.DoesNotThrow(() => state = Read(EventRow("ev-1", "e-06-71", "border_queue", 30)));
            var mapped = MapRouteChoiceBridge.Events(state).Events[0];
            Assert.AreEqual(MapRoadEventType.Unknown, mapped.Type);
            Assert.AreEqual(UiIcons.RoadEvent, MapDispatchCopy.EventIcon(mapped.Type));
            Assert.AreEqual(OpsContent.RouteEventUnknown, MapDispatchCopy.EventKey(mapped.Type));
        }
    }
}
