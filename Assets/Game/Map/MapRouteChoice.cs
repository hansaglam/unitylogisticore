using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>The İ3 route kinds (ROUTE_CHOICE_CONTRACT §2). Unknown is a kind this client does not know yet.</summary>
    public enum MapRouteKind
    {
        Unknown = 0,
        Shortest = 1,
        Fastest = 2,
        NoMotorway = 3
    }

    /// <summary>
    /// The İ3 road event types (ROUTE_CHOICE_CONTRACT §4) and İ10's good surprise <c>clear_road</c>. Unknown is a type
    /// this client does not know yet: it keeps a neutral warning icon and no loop.
    /// </summary>
    public enum MapRoadEventType
    {
        Unknown = 0,
        RoadWorks = 1,
        Accident = 2,
        Snow = 3,
        PassClosure = 4,
        ClearRoad = 5,
        Fog = 6,
        Storm = 7,
        Flock = 8,
        Traffic = 9,
        Convoy = 10
    }

    /// <summary>
    /// One route option on a job card or in a reroute list: display values exactly as the backend sent them
    /// (km, minutes, game time, XP, the option's cost quote). The card formats them; it never computes one from
    /// another. <see cref="Route"/> is what the map draws.
    /// </summary>
    public readonly struct MapRouteOption
    {
        public MapRouteOption(
            string routeId,
            MapRouteKind kind,
            MapRouteRef route,
            int distanceKm,
            int motorwayKm,
            bool mountainPass,
            int driveMinutes,
            long durationMs,
            int xp,
            MapDeliverySettlement settlement,
            string[] activeEventIds,
            string fromNodeId = "",
            string expectedArrivalAt = "",
            ClientOptionEvent[] activeEvents = null)
        {
            RouteId = routeId ?? "";
            Kind = kind;
            ActiveEvents = activeEvents ?? new ClientOptionEvent[0];
            Route = route;
            DistanceKm = distanceKm < 0 ? MapJobsItem.NoDistance : distanceKm;
            MotorwayKm = motorwayKm < 0 ? MapJobsItem.NoDistance : motorwayKm;
            MountainPass = mountainPass;
            DriveMinutes = driveMinutes < 0 ? -1 : driveMinutes;
            DurationMs = durationMs < 0 ? -1 : durationMs;
            Xp = xp < 0 ? -1 : xp;
            Settlement = settlement;
            ActiveEventIds = activeEventIds ?? new string[0];
            FromNodeId = fromNodeId ?? "";
            ExpectedArrivalAt = expectedArrivalAt ?? "";
        }

        public string RouteId { get; }
        public MapRouteKind Kind { get; }
        public MapRouteRef Route { get; }
        public int DistanceKm { get; }
        public int MotorwayKm { get; }
        public bool MountainPass { get; }
        public int DriveMinutes { get; }
        public long DurationMs { get; }
        public int Xp { get; }
        public MapDeliverySettlement Settlement { get; }
        public string[] ActiveEventIds { get; }

        /// <summary>Görev 8: the active events with the contract's real-time extra (server ms); empty from an older server.</summary>
        public ClientOptionEvent[] ActiveEvents { get; }
        public string FromNodeId { get; }
        public string ExpectedArrivalAt { get; }

        public bool HasEvents => ActiveEventIds.Length > 0;

        /// <summary>
        /// The server's real-time extra of <paramref name="eventId"/> on this option (negative for a clear road);
        /// false when the server gave none: then no time is shown.
        /// </summary>
        public bool TryExtraMs(string eventId, out long extraMs)
        {
            for (var i = 0; i < ActiveEvents.Length; i++)
            {
                if (ActiveEvents[i].EventId != eventId)
                    continue;
                extraMs = ActiveEvents[i].ExtraMs;
                return extraMs != ClientRouteDelay.NoExtraMs;
            }

            extraMs = ClientRouteDelay.NoExtraMs;
            return false;
        }
        public bool HasDuration => DurationMs >= 0;
        public bool HasDriveMinutes => DriveMinutes >= 0;
        public bool HasArrival => !string.IsNullOrEmpty(ExpectedArrivalAt);
        public bool IsValid => !string.IsNullOrEmpty(RouteId);

        public static MapRouteKind ParseKind(string kind)
        {
            switch (kind)
            {
                case ClientRouteIds.Shortest:
                    return MapRouteKind.Shortest;
                case ClientRouteIds.Fastest:
                    return MapRouteKind.Fastest;
                case ClientRouteIds.NoMotorway:
                    return MapRouteKind.NoMotorway;
                default:
                    return MapRouteKind.Unknown;
            }
        }

        /// <summary>The kind from an id like <c>rt-06-34-fastest</c> when the row had no kind field.</summary>
        public static MapRouteKind KindFromId(string routeId)
        {
            if (string.IsNullOrEmpty(routeId))
                return MapRouteKind.Unknown;
            var dash = routeId.LastIndexOf('-');
            return dash < 0 ? MapRouteKind.Unknown : ParseKind(routeId.Substring(dash + 1));
        }
    }

    /// <summary>A delay a road event already added to a running delivery (<c>plan.delays[]</c>).</summary>
    public readonly struct MapRouteDelay
    {
        public MapRouteDelay(string eventId, string edgeId, MapRoadEventType type, int extraMinutes, long extraMs, string placeKey = "")
        {
            EventId = eventId ?? "";
            EdgeId = edgeId ?? "";
            Type = type;
            ExtraMinutes = extraMinutes;
            ExtraMs = extraMs;
            PlaceKey = placeKey ?? "";
        }

        public string EventId { get; }
        public string EdgeId { get; }
        public MapRoadEventType Type { get; }

        /// <summary>The event's extra driving minutes (backend value).</summary>
        public int ExtraMinutes { get; }

        /// <summary>
        /// The game time the event added to this delivery in ms (backend value), negative for a clear road;
        /// <see cref="ClientRouteDelay.NoExtraMs"/> when absent.
        /// </summary>
        public long ExtraMs { get; }

        /// <summary>The edge's place name key from the DTO; empty when the edge has no name.</summary>
        public string PlaceKey { get; }
    }

    /// <summary>
    /// A v3 delivery's plan (ROUTE_CHOICE_CONTRACT §5): reroutes used and allowed, the passed node, the node arrival
    /// times (with the delays known so far), the delays, the events ahead and the reroute options. Display only.
    /// </summary>
    public readonly struct MapDeliveryPlan
    {
        public MapDeliveryPlan(
            int rerouteCount,
            int maxReroutes,
            int passedNodeIndex,
            string[] nodeTimes,
            MapRouteDelay[] delays,
            string[] eventsAhead,
            MapRouteOption[] rerouteOptions,
            MapRouteKind kind = MapRouteKind.Unknown)
        {
            Present = true;
            RerouteCount = rerouteCount < 0 ? 0 : rerouteCount;
            MaxReroutes = maxReroutes < 0 ? 0 : maxReroutes;
            PassedNodeIndex = passedNodeIndex;
            NodeTimes = nodeTimes ?? new string[0];
            Delays = delays ?? new MapRouteDelay[0];
            EventsAhead = eventsAhead ?? new string[0];
            RerouteOptions = rerouteOptions ?? new MapRouteOption[0];
            Kind = kind;
        }

        public bool Present { get; }
        public int RerouteCount { get; }
        public int MaxReroutes { get; }
        public int PassedNodeIndex { get; }
        public string[] NodeTimes { get; }
        public MapRouteDelay[] Delays { get; }
        public string[] EventsAhead { get; }
        public MapRouteOption[] RerouteOptions { get; }

        /// <summary>The current (last leg's) route kind, from the delivery's routing.</summary>
        public MapRouteKind Kind { get; }

        /// <summary>The backend has reroute options for now and the delivery has reroutes left.</summary>
        public bool CanReroute => Present && RerouteOptions.Length > 0 && RerouteCount < MaxReroutes;

        /// <summary>Every allowed reroute has been used (the backend would answer REROUTE_LIMIT_REACHED).</summary>
        public bool RerouteLimitReached => Present && MaxReroutes > 0 && RerouteCount >= MaxReroutes;

        public bool TryReroute(string routeId, out MapRouteOption option)
        {
            for (var i = 0; i < RerouteOptions.Length; i++)
            {
                if (RerouteOptions[i].RouteId == routeId)
                {
                    option = RerouteOptions[i];
                    return true;
                }
            }

            option = default;
            return false;
        }
    }

    /// <summary>One active road event of the world summary, placed on its corridor.</summary>
    public readonly struct MapRoadEvent
    {
        public MapRoadEvent(string eventId, string edgeId, MapRoadEventType type, int extraMinutes, string endsAt, bool onMyRoute, string[] deliveryIds = null, string placeKey = "", long extraMs = ClientRouteDelay.NoExtraMs, string areaCityId = "")
        {
            AreaCityId = areaCityId ?? "";
            ExtraMs = extraMs;
            DeliveryIds = deliveryIds ?? new string[0];
            PlaceKey = placeKey ?? "";
            EventId = eventId ?? "";
            EdgeId = edgeId ?? "";
            Type = type;
            ExtraMinutes = extraMinutes;
            EndsAt = endsAt ?? "";
            OnMyRoute = onMyRoute;
        }

        public string EventId { get; }
        public string EdgeId { get; }
        public MapRoadEventType Type { get; }
        public int ExtraMinutes { get; }

        /// <summary>Görev 8: the server's real-time extra for new jobs (negative for a clear road); NoExtraMs when absent.</summary>
        public long ExtraMs { get; }
        public string EndsAt { get; }

        /// <summary>The event is on an edge one of the player's running deliveries has not entered yet.</summary>
        public bool OnMyRoute { get; }

        /// <summary>The player's deliveries the backend lists the event on (onMyRoutes[].deliveryIds).</summary>
        public string[] DeliveryIds { get; }

        /// <summary>The edge's place name key (İ10, <c>place.tr.bolu_dagi</c>); empty: the label names the end cities.</summary>
        public string PlaceKey { get; }

        /// <summary>
        /// The province a snow, fog or storm lies over (ROUTE_CHOICE_CONTRACT "Mantıklı dünya eki"): every road of it has
        /// the same event with the same end. Empty for an event of one road.
        /// </summary>
        public string AreaCityId { get; }
        public bool IsArea => AreaCityId.Length > 0;

        public static MapRoadEventType ParseType(string type)
        {
            switch (type)
            {
                case "road_works":
                    return MapRoadEventType.RoadWorks;
                case "accident":
                    return MapRoadEventType.Accident;
                case "snow":
                    return MapRoadEventType.Snow;
                case "pass_closure":
                    return MapRoadEventType.PassClosure;
                case "clear_road":
                    return MapRoadEventType.ClearRoad;
                case "fog":
                    return MapRoadEventType.Fog;
                case "storm":
                    return MapRoadEventType.Storm;
                case "flock":
                    return MapRoadEventType.Flock;
                case "traffic":
                    return MapRoadEventType.Traffic;
                case "wedding_convoy":
                    return MapRoadEventType.Convoy;
                default:
                    return MapRoadEventType.Unknown;
            }
        }
    }

    public enum MapRoadEventsStatus
    {
        Unconfigured = 0,
        Ready = 1,
        Error = 2
    }

    /// <summary>The world's active road events and which of them lie ahead on the player's deliveries.</summary>
    public readonly struct MapRoadEventsSnapshot
    {
        public MapRoadEventsSnapshot(MapRoadEventsStatus status, MapRoadEvent[] events, bool winter, bool synthetic)
        {
            Status = status;
            Events = events ?? new MapRoadEvent[0];
            Winter = winter;
            Synthetic = synthetic;
        }

        public MapRoadEventsStatus Status { get; }
        public MapRoadEvent[] Events { get; }
        public bool Winter { get; }
        public bool Synthetic { get; }

        public bool TryGet(string eventId, out MapRoadEvent roadEvent)
        {
            for (var i = 0; i < Events.Length; i++)
            {
                if (Events[i].EventId == eventId)
                {
                    roadEvent = Events[i];
                    return true;
                }
            }

            roadEvent = default;
            return false;
        }

        /// <summary>True when the backend lists <paramref name="eventId"/> on <paramref name="deliveryId"/>'s route (onMyRoutes).</summary>
        public bool OnDelivery(string eventId, string deliveryId)
        {
            if (string.IsNullOrEmpty(deliveryId) || !TryGet(eventId, out var roadEvent))
                return false;
            return System.Array.IndexOf(roadEvent.DeliveryIds, deliveryId) >= 0;
        }

        /// <summary>How many of <paramref name="eventsAhead"/> are active in the world summary.</summary>
        public int CountOnRoute(string[] eventsAhead)
        {
            if (eventsAhead == null)
                return 0;
            var count = 0;
            for (var i = 0; i < eventsAhead.Length; i++)
            {
                if (TryGet(eventsAhead[i], out _))
                    count++;
            }

            return count;
        }
    }

    /// <summary>Client DTO → map display model for the İ3 fields. Values are copied, never derived.</summary>
    public static class MapRouteChoiceBridge
    {
        public static MapRouteOption[] Options(ClientRouteOption[] options)
        {
            if (options == null || options.Length == 0)
                return new MapRouteOption[0];
            var mapped = new MapRouteOption[options.Length];
            for (var i = 0; i < options.Length; i++)
                mapped[i] = Option(options[i]);
            return mapped;
        }

        public static MapRouteOption Option(ClientRouteOption option)
        {
            var kind = MapRouteOption.ParseKind(option.Kind);
            if (kind == MapRouteKind.Unknown)
                kind = MapRouteOption.KindFromId(option.RouteId);
            return new MapRouteOption(
                option.RouteId,
                kind,
                new MapRouteRef(option.NodeIds, option.EdgeIds),
                option.DistanceKm,
                option.MotorwayKm,
                option.MountainPass,
                option.DriveMinutes,
                option.DurationMs,
                option.Xp,
                Settlement(option.Settlement),
                option.ActiveEventIds,
                option.FromNodeId,
                option.ExpectedArrivalAt,
                option.ActiveEvents);
        }

        public static MapDeliveryPlan Plan(ClientDeliveryPlan plan, string routingKind)
        {
            if (!plan.Present)
                return default;
            var delays = new MapRouteDelay[plan.Delays.Length];
            for (var i = 0; i < delays.Length; i++)
            {
                var d = plan.Delays[i];
                delays[i] = new MapRouteDelay(d.EventId, d.EdgeId, MapRoadEvent.ParseType(d.Type), d.ExtraMinutes, d.ExtraMs, d.PlaceKey);
            }

            return new MapDeliveryPlan(
                plan.RerouteCount,
                plan.MaxReroutes,
                plan.PassedNodeIndex,
                plan.NodeTimes,
                delays,
                plan.EventsAhead,
                Options(plan.RerouteOptions),
                MapRouteOption.ParseKind(routingKind));
        }

        /// <summary>
        /// The upcoming event with its entry as a server time: <c>enterInMs</c> counts from the answer it came in, so it
        /// is added to the server clock as that answer is mapped.
        /// </summary>
        public static MapUpcomingEvent Upcoming(ClientUpcomingEvent upcoming)
        {
            if (!upcoming.Present)
                return default;
            return new MapUpcomingEvent(
                upcoming.EventId,
                upcoming.EdgeId,
                upcoming.PlaceKey,
                upcoming.EnterInMs,
                upcoming.ReroutesLeft,
                upcoming.ContinueArrivalDeltaMs,
                ClientServerClock.UtcNow.AddMilliseconds(upcoming.EnterInMs));
        }

        public static MapRoadEventsSnapshot Events(ClientRoadEventsState state)
        {
            var events = new MapRoadEvent[state.Events.Length];
            for (var i = 0; i < events.Length; i++)
            {
                var e = state.Events[i];
                events[i] = new MapRoadEvent(e.EventId, e.EdgeId, MapRoadEvent.ParseType(e.Type), e.ExtraMinutes, e.EndsAt, OnRoute(state, e.EventId), Deliveries(state, e.EventId), e.PlaceKey, e.ExtraMs, e.AreaCityId);
            }

            return new MapRoadEventsSnapshot(MapRoadEventsStatus.Ready, events, state.Winter, false);
        }

        static bool OnRoute(ClientRoadEventsState state, string eventId)
        {
            for (var i = 0; i < state.OnMyRoutes.Length; i++)
            {
                if (state.OnMyRoutes[i].EventId == eventId)
                    return true;
            }

            return false;
        }

        static string[] Deliveries(ClientRoadEventsState state, string eventId)
        {
            for (var i = 0; i < state.OnMyRoutes.Length; i++)
            {
                if (state.OnMyRoutes[i].EventId == eventId)
                    return state.OnMyRoutes[i].DeliveryIds;
            }

            return new string[0];
        }

        static MapDeliverySettlement Settlement(ClientSettlement settlement)
        {
            if (!settlement.Present)
                return default;
            return new MapDeliverySettlement(
                settlement.GrossReward,
                settlement.FuelCost,
                settlement.DriverCost,
                settlement.MaintenanceCost,
                settlement.TollCost,
                settlement.TotalOperatingCosts,
                settlement.NetReward,
                settlement.Currency,
                settlement.Scale,
                settlement.WarehouseBonusBps,
                settlement.WarehouseBonus,
                settlement.SpeedPremiumBps,
                settlement.SpeedPremium);
        }
    }
}
