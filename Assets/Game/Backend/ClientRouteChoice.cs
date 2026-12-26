using System.Collections;
using System.Collections.Generic;

namespace LogistiCore.Backend
{
    /// <summary>
    /// One İ3 route option (ROUTE_CHOICE_CONTRACT §3): a contract's <c>routeOptions[]</c> row, or a running
    /// delivery's <c>plan.rerouteOptions[]</c> row. Every number is the backend's, shown as it is; the client never
    /// derives time, distance or money from it. A reroute option also carries <see cref="FromNodeId"/> and
    /// <see cref="ExpectedArrivalAt"/>; a contract option carries <see cref="ActiveEventIds"/>.
    /// </summary>
    /// <summary>
    /// Görev 8 (ROUTE_CHOICE_CONTRACT "Görev 8 eki"): an active event on a contract option with the server's real-time
    /// extra for that contract (<c>routeOptions[].activeEvents[]</c>); negative for a <c>clear_road</c>,
    /// <see cref="ClientRouteDelay.NoExtraMs"/> when the row had none.
    /// </summary>
    public readonly struct ClientOptionEvent
    {
        public ClientOptionEvent(string eventId, long extraMs)
        {
            EventId = eventId ?? "";
            ExtraMs = extraMs;
        }

        public string EventId { get; }
        public long ExtraMs { get; }
    }

    public readonly struct ClientRouteOption
    {
        public ClientRouteOption(
            string routeId,
            string kind,
            string[] nodeIds,
            string[] edgeIds,
            int distanceKm,
            int motorwayKm,
            bool mountainPass,
            int driveMinutes,
            long durationMs,
            int xp,
            ClientSettlement settlement,
            string[] activeEventIds,
            string fromNodeId = "",
            string expectedArrivalAt = "",
            ClientOptionEvent[] activeEvents = null)
        {
            RouteId = routeId ?? "";
            Kind = kind ?? "";
            ActiveEvents = activeEvents ?? new ClientOptionEvent[0];
            NodeIds = nodeIds ?? new string[0];
            EdgeIds = edgeIds ?? new string[0];
            DistanceKm = distanceKm;
            MotorwayKm = motorwayKm;
            MountainPass = mountainPass;
            DriveMinutes = driveMinutes;
            DurationMs = durationMs < 0 ? -1 : durationMs;
            Xp = xp;
            Settlement = settlement;
            ActiveEventIds = activeEventIds ?? new string[0];
            FromNodeId = fromNodeId ?? "";
            ExpectedArrivalAt = expectedArrivalAt ?? "";
        }

        public string RouteId { get; }
        public string Kind { get; }
        public string[] NodeIds { get; }
        public string[] EdgeIds { get; }

        /// <summary>The backend's km; <see cref="ClientRouteFields.NoDistance"/> when absent.</summary>
        public int DistanceKm { get; }
        public int MotorwayKm { get; }
        public bool MountainPass { get; }
        public int DriveMinutes { get; }

        /// <summary>Game time of the route in ms; −1 when absent (a reroute option has none).</summary>
        public long DurationMs { get; }

        /// <summary>The backend's XP for this route; −1 when absent.</summary>
        public int Xp { get; }

        /// <summary>The option's own cost quote (string minor units); <c>Present</c> false when absent.</summary>
        public ClientSettlement Settlement { get; }
        public string[] ActiveEventIds { get; }

        /// <summary>Görev 8: the active events with the contract's real-time extra; empty from an older server.</summary>
        public ClientOptionEvent[] ActiveEvents { get; }
        public string FromNodeId { get; }
        public string ExpectedArrivalAt { get; }
    }

    /// <summary>
    /// A road event delay already applied to a running delivery (<c>plan.delays[]</c>). A <c>clear_road</c> delay
    /// is negative (İ10): its minutes and ms are read as they are.
    /// </summary>
    public readonly struct ClientRouteDelay
    {
        /// <summary><see cref="ExtraMs"/> when the DTO has none: no real value, negative or not, can be it.</summary>
        public const long NoExtraMs = long.MinValue;

        public ClientRouteDelay(string eventId, string edgeId, string type, int extraMinutes, long extraMs, string appliedAt, string placeKey = "")
        {
            EventId = eventId ?? "";
            EdgeId = edgeId ?? "";
            Type = type ?? "";
            ExtraMinutes = extraMinutes;
            ExtraMs = extraMs;
            AppliedAt = appliedAt ?? "";
            PlaceKey = placeKey ?? "";
        }

        public string EventId { get; }
        public string EdgeId { get; }
        public string Type { get; }
        public int ExtraMinutes { get; }
        public long ExtraMs { get; }
        public string AppliedAt { get; }

        /// <summary>The edge's place name key (<c>place.tr.bolu_dagi</c>); empty when the edge has no name.</summary>
        public string PlaceKey { get; }
    }

    /// <summary>
    /// The optional <c>upcomingEvent</c> of an active delivery (ROUTE_CHOICE_CONTRACT "İ10 eki"): the next event on an
    /// edge the truck has not entered yet. <see cref="Present"/> is false when the backend sent none.
    /// </summary>
    public readonly struct ClientUpcomingEvent
    {
        public ClientUpcomingEvent(string eventId, string edgeId, string placeKey, long enterInMs, int reroutesLeft, long continueArrivalDeltaMs)
        {
            Present = true;
            EventId = eventId ?? "";
            EdgeId = edgeId ?? "";
            PlaceKey = placeKey ?? "";
            EnterInMs = enterInMs < 0 ? 0 : enterInMs;
            ReroutesLeft = reroutesLeft < 0 ? 0 : reroutesLeft;
            ContinueArrivalDeltaMs = continueArrivalDeltaMs;
        }

        public bool Present { get; }
        public string EventId { get; }
        public string EdgeId { get; }
        public string PlaceKey { get; }

        /// <summary>Real ms from the answer's server time until the truck enters the edge.</summary>
        public long EnterInMs { get; }
        public int ReroutesLeft { get; }

        /// <summary>What driving on adds to the arrival, ms; <see cref="ClientRouteDelay.NoExtraMs"/> when absent.</summary>
        public long ContinueArrivalDeltaMs { get; }
    }

    /// <summary>
    /// A v3 delivery's <c>plan</c> block (ROUTE_CHOICE_CONTRACT §5). <see cref="Present"/> is false for v1/v2
    /// deliveries, which have no plan.
    /// </summary>
    public readonly struct ClientDeliveryPlan
    {
        public ClientDeliveryPlan(
            string policy,
            int rerouteCount,
            int maxReroutes,
            int passedNodeIndex,
            string[] nodeTimes,
            ClientRouteDelay[] delays,
            string[] eventsAhead,
            ClientRouteOption[] rerouteOptions)
        {
            Present = true;
            Policy = policy ?? "";
            RerouteCount = rerouteCount < 0 ? 0 : rerouteCount;
            MaxReroutes = maxReroutes < 0 ? 0 : maxReroutes;
            PassedNodeIndex = passedNodeIndex;
            NodeTimes = nodeTimes ?? new string[0];
            Delays = delays ?? new ClientRouteDelay[0];
            EventsAhead = eventsAhead ?? new string[0];
            RerouteOptions = rerouteOptions ?? new ClientRouteOption[0];
        }

        public bool Present { get; }
        public string Policy { get; }
        public int RerouteCount { get; }
        public int MaxReroutes { get; }
        public int PassedNodeIndex { get; }
        public string[] NodeTimes { get; }
        public ClientRouteDelay[] Delays { get; }
        public string[] EventsAhead { get; }
        public ClientRouteOption[] RerouteOptions { get; }
    }

    /// <summary>
    /// One active road event of the world summary (<c>getMyRoadEvents.events[]</c>). <see cref="ExtraMinutes"/> is
    /// negative for a <c>clear_road</c> (İ10).
    /// </summary>
    public readonly struct ClientRoadEvent
    {
        public ClientRoadEvent(string eventId, string edgeId, string type, int extraMinutes, string startsAt, string endsAt, string placeKey = "", long extraMs = ClientRouteDelay.NoExtraMs, string areaCityId = "")
        {
            AreaCityId = areaCityId ?? "";
            ExtraMs = extraMs;
            EventId = eventId ?? "";
            EdgeId = edgeId ?? "";
            Type = type ?? "";
            ExtraMinutes = extraMinutes;
            StartsAt = startsAt ?? "";
            EndsAt = endsAt ?? "";
            PlaceKey = placeKey ?? "";
        }

        public string EventId { get; }
        public string EdgeId { get; }
        public string Type { get; }
        public int ExtraMinutes { get; }

        /// <summary>
        /// Görev 8: the real-time extra for new jobs (ROUTE_CHOICE_CONTRACT "Görev 8 eki"); negative for a
        /// <c>clear_road</c>; <see cref="ClientRouteDelay.NoExtraMs"/> from an older server.
        /// </summary>
        public long ExtraMs { get; }
        public string StartsAt { get; }
        public string EndsAt { get; }

        /// <summary>The edge's place name key (<c>place.tr.bolu_dagi</c>); empty when the edge has no name.</summary>
        public string PlaceKey { get; }

        /// <summary>The province a snow, fog or storm lies over (road_events_v5); empty for an event of one road.</summary>
        public string AreaCityId { get; }
    }

    /// <summary>An event on the edges the player's running deliveries have not entered yet (<c>onMyRoutes[]</c>).</summary>
    public readonly struct ClientRoadEventOnRoute
    {
        public ClientRoadEventOnRoute(string eventId, string[] deliveryIds)
        {
            EventId = eventId ?? "";
            DeliveryIds = deliveryIds ?? new string[0];
        }

        public string EventId { get; }
        public string[] DeliveryIds { get; }
    }

    /// <summary>The <c>getMyRoadEvents</c> result (ROUTE_CHOICE_CONTRACT §4).</summary>
    public readonly struct ClientRoadEventsState
    {
        public ClientRoadEventsState(string networkVersion, bool winter, ClientRoadEvent[] events, ClientRoadEventOnRoute[] onMyRoutes)
        {
            NetworkVersion = networkVersion ?? "";
            Winter = winter;
            Events = events ?? new ClientRoadEvent[0];
            OnMyRoutes = onMyRoutes ?? new ClientRoadEventOnRoute[0];
        }

        public string NetworkVersion { get; }
        public bool Winter { get; }
        public ClientRoadEvent[] Events { get; }
        public ClientRoadEventOnRoute[] OnMyRoutes { get; }
    }

    /// <summary>The <c>startDelivery</c> result fields the client checks (DELIVERY_CONTRACT, İ3 adds <c>routeId</c>).</summary>
    public readonly struct ClientStartDeliveryResult
    {
        public ClientStartDeliveryResult(string deliveryId, string contractId, string status, string routeId, string expectedArrivalAt)
        {
            DeliveryId = deliveryId ?? "";
            ContractId = contractId ?? "";
            Status = status ?? "";
            RouteId = routeId ?? "";
            ExpectedArrivalAt = expectedArrivalAt ?? "";
        }

        public string DeliveryId { get; }
        public string ContractId { get; }
        public string Status { get; }
        public string RouteId { get; }
        public string ExpectedArrivalAt { get; }
    }

    /// <summary>The <c>rerouteDelivery</c> result (ROUTE_CHOICE_CONTRACT §5).</summary>
    public readonly struct ClientRerouteResult
    {
        public ClientRerouteResult(
            string deliveryId,
            string routeId,
            string kind,
            int rerouteCount,
            int maxReroutes,
            string expectedArrivalAt,
            ClientSettlement settlement)
        {
            DeliveryId = deliveryId ?? "";
            RouteId = routeId ?? "";
            Kind = kind ?? "";
            RerouteCount = rerouteCount;
            MaxReroutes = maxReroutes;
            ExpectedArrivalAt = expectedArrivalAt ?? "";
            Settlement = settlement;
        }

        public string DeliveryId { get; }
        public string RouteId { get; }
        public string Kind { get; }
        public int RerouteCount { get; }
        public int MaxReroutes { get; }
        public string ExpectedArrivalAt { get; }
        public ClientSettlement Settlement { get; }
    }

    /// <summary>
    /// İ3 route ids, as the backend checks them (<c>routePlanModel.ts</c>): an offer option is
    /// <c>rt-&lt;plate&gt;-&lt;plate&gt;-&lt;kind&gt;</c>; a reroute may also start at a junction
    /// (<c>rt-gerede-34-fastest</c>). The client only sends ids the backend gave it; this is a shape check.
    /// </summary>
    public static class ClientRouteIds
    {
        public const string Shortest = "shortest";
        public const string Fastest = "fastest";
        public const string NoMotorway = "nomotorway";

        public static bool IsOptionRouteId(string routeId)
        {
            return Parse(routeId, false);
        }

        public static bool IsRerouteRouteId(string routeId)
        {
            return Parse(routeId, true);
        }

        static bool Parse(string id, bool junction)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64 || !id.StartsWith("rt-", System.StringComparison.Ordinal))
                return false;
            var from = 3;
            var dash = id.IndexOf('-', from);
            if (dash <= from)
                return false;
            var origin = id.Substring(from, dash - from);
            if (!(IsPlate(origin) || (junction && IsLowerWord(origin))))
                return false;
            var next = id.IndexOf('-', dash + 1);
            if (next < 0)
                return false;
            if (!IsPlate(id.Substring(dash + 1, next - dash - 1)))
                return false;
            var kind = id.Substring(next + 1);
            return kind == Shortest || kind == Fastest || kind == NoMotorway;
        }

        static bool IsPlate(string text)
        {
            return text.Length == 2 && text[0] >= '0' && text[0] <= '9' && text[1] >= '0' && text[1] <= '9';
        }

        static bool IsLowerWord(string text)
        {
            if (text.Length == 0)
                return false;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] < 'a' || text[i] > 'z')
                    return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Tolerant readers for the İ3 fields. A missing or malformed optional block is simply absent (the old
    /// shortest-route view stays); a malformed command result is a failed parse.
    /// </summary>
    public static class ClientRouteChoiceParser
    {
        /// <summary>The contract row's <c>routeOptions</c>; empty when absent or when any row is malformed.</summary>
        public static ClientRouteOption[] RouteOptions(object value)
        {
            return Options(value, false);
        }

        /// <summary>The delivery row's <c>plan</c>; default (not present) when absent or malformed.</summary>
        public static ClientDeliveryPlan Plan(object value)
        {
            if (!ClientValue.TryMap(value, out var map))
                return default;
            ClientValue.TryString(ClientValue.Get(map, "policy"), out var policy);
            if (!ClientValue.TryInt(ClientValue.Get(map, "rerouteCount"), out var count)
                || !ClientValue.TryInt(ClientValue.Get(map, "maxReroutes"), out var max))
                return default;
            if (!ClientValue.TryInt(ClientValue.Get(map, "passedNodeIndex"), out var passed))
                passed = -1;
            var times = Strings(ClientValue.Get(map, "nodeTimes")) ?? new string[0];
            var ahead = Strings(ClientValue.Get(map, "eventsAhead")) ?? new string[0];
            var delays = Delays(ClientValue.Get(map, "delays"));
            var reroutes = Options(ClientValue.Get(map, "rerouteOptions"), true);
            return new ClientDeliveryPlan(policy, count, max, passed, times, delays, ahead, reroutes);
        }

        /// <summary>The delivery row's <c>upcomingEvent</c>; default (not present) when absent or malformed.</summary>
        public static ClientUpcomingEvent Upcoming(object value)
        {
            if (!ClientValue.TryMap(value, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "eventId"), out var id) || id.Length == 0
                || !ClientValue.TryString(ClientValue.Get(map, "edgeId"), out var edge) || edge.Length == 0)
                return default;
            var enter = Long(ClientValue.Get(map, "enterInMs"));
            if (enter < 0)
                return default;
            return new ClientUpcomingEvent(
                id,
                edge,
                PlaceKey(ClientValue.Get(map, "placeKey")),
                enter,
                Whole(ClientValue.Get(map, "reroutesLeft")),
                SignedLong(ClientValue.Get(map, "continueArrivalDeltaMs")));
        }

        public static bool TryRoadEvents(object result, out ClientRoadEventsState state)
        {
            state = default;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryList(ClientValue.Get(map, "events"), out var rawEvents))
                return false;
            var events = new ClientRoadEvent[rawEvents.Count];
            for (var i = 0; i < rawEvents.Count; i++)
            {
                if (!ClientValue.TryMap(rawEvents[i], out var row)
                    || !ClientValue.TryString(ClientValue.Get(row, "eventId"), out var id) || id.Length == 0
                    || !ClientValue.TryString(ClientValue.Get(row, "edgeId"), out var edge) || edge.Length == 0)
                    return false;
                ClientValue.TryString(ClientValue.Get(row, "type"), out var type);
                ClientValue.TryInt(ClientValue.Get(row, "extraMinutes"), out var extra);
                ClientValue.TryString(ClientValue.Get(row, "startsAt"), out var starts);
                ClientValue.TryString(ClientValue.Get(row, "endsAt"), out var ends);
                events[i] = new ClientRoadEvent(id, edge, type, extra, starts, ends, PlaceKey(ClientValue.Get(row, "placeKey")), SignedLong(ClientValue.Get(row, "extraMs")), ClientValue.Get(row, "areaCityId") as string);
            }

            var onMine = new ClientRoadEventOnRoute[0];
            if (ClientValue.TryList(ClientValue.Get(map, "onMyRoutes"), out var rawMine))
            {
                onMine = new ClientRoadEventOnRoute[rawMine.Count];
                for (var i = 0; i < rawMine.Count; i++)
                {
                    if (!ClientValue.TryMap(rawMine[i], out var row)
                        || !ClientValue.TryString(ClientValue.Get(row, "eventId"), out var id) || id.Length == 0)
                        return false;
                    onMine[i] = new ClientRoadEventOnRoute(id, Strings(ClientValue.Get(row, "deliveryIds")) ?? new string[0]);
                }
            }

            ClientValue.TryString(ClientValue.Get(map, "networkVersion"), out var version);
            ClientValue.TryBool(ClientValue.Get(map, "winter"), out var winter);
            state = new ClientRoadEventsState(version, winter, events, onMine);
            return true;
        }

        public static bool TryStartDelivery(object result, out ClientStartDeliveryResult parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "deliveryId"), out var delivery) || delivery.Length == 0
                || !ClientValue.TryString(ClientValue.Get(map, "contractId"), out var contract) || contract.Length == 0)
                return false;
            ClientValue.TryString(ClientValue.Get(map, "status"), out var status);
            ClientValue.TryString(ClientValue.Get(map, "routeId"), out var route);
            ClientValue.TryString(ClientValue.Get(map, "expectedArrivalAt"), out var arrival);
            parsed = new ClientStartDeliveryResult(delivery, contract, status, route, arrival);
            return true;
        }

        public static bool TryReroute(object result, out ClientRerouteResult parsed)
        {
            parsed = default;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "deliveryId"), out var delivery) || delivery.Length == 0
                || !ClientValue.TryString(ClientValue.Get(map, "routeId"), out var route) || route.Length == 0)
                return false;
            ClientValue.TryString(ClientValue.Get(map, "kind"), out var kind);
            ClientValue.TryInt(ClientValue.Get(map, "rerouteCount"), out var count);
            ClientValue.TryInt(ClientValue.Get(map, "maxReroutes"), out var max);
            ClientValue.TryString(ClientValue.Get(map, "expectedArrivalAt"), out var arrival);
            ClientReadParser.TrySettlement(ClientValue.Get(map, "settlement"), out var settlement);
            parsed = new ClientRerouteResult(delivery, route, kind, count, max, arrival, settlement);
            return true;
        }

        static ClientRouteOption[] Options(object value, bool reroute)
        {
            if (!ClientValue.TryList(value, out var list))
                return new ClientRouteOption[0];
            var options = new ClientRouteOption[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!TryOption(list[i], reroute, out options[i]))
                    return new ClientRouteOption[0];
            }

            return options;
        }

        static bool TryOption(object value, bool reroute, out ClientRouteOption option)
        {
            option = default;
            if (!ClientValue.TryMap(value, out var map))
                return false;
            if (!ClientValue.TryString(ClientValue.Get(map, "routeId"), out var routeId))
                return false;
            if (reroute ? !ClientRouteIds.IsRerouteRouteId(routeId) : !ClientRouteIds.IsOptionRouteId(routeId))
                return false;
            var edges = Strings(ClientValue.Get(map, "edgeIds"));
            if (edges == null || edges.Length == 0)
                return false;
            var nodes = Strings(ClientValue.Get(map, "nodeIds")) ?? new string[0];
            ClientValue.TryString(ClientValue.Get(map, "kind"), out var kind);
            ClientValue.TryBool(ClientValue.Get(map, "mountainPass"), out var pass);
            ClientReadParser.TrySettlement(ClientValue.Get(map, "settlement"), out var settlement);
            ClientValue.TryString(ClientValue.Get(map, "fromNodeId"), out var from);
            ClientValue.TryString(ClientValue.Get(map, "expectedArrivalAt"), out var arrival);
            option = new ClientRouteOption(
                routeId,
                kind,
                nodes,
                edges,
                Whole(ClientValue.Get(map, "distanceKm")),
                Whole(ClientValue.Get(map, "motorwayKm")),
                pass,
                Whole(ClientValue.Get(map, "driveMinutes")),
                Long(ClientValue.Get(map, "durationMs")),
                Whole(ClientValue.Get(map, "xp")),
                settlement,
                Strings(ClientValue.Get(map, "activeEventIds")) ?? new string[0],
                from,
                arrival,
                OptionEvents(ClientValue.Get(map, "activeEvents")));
            return true;
        }

        /// <summary>
        /// Görev 8: <c>activeEvents[]</c>; a row without an id is skipped, a row without <c>extraMs</c> keeps
        /// <see cref="ClientRouteDelay.NoExtraMs"/> (no time is shown for it). Empty when absent.
        /// </summary>
        static ClientOptionEvent[] OptionEvents(object value)
        {
            if (!ClientValue.TryList(value, out var list))
                return new ClientOptionEvent[0];
            var events = new List<ClientOptionEvent>(list.Count);
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row)
                    || !ClientValue.TryString(ClientValue.Get(row, "eventId"), out var id) || id.Length == 0)
                    continue;
                events.Add(new ClientOptionEvent(id, SignedLong(ClientValue.Get(row, "extraMs"))));
            }

            return events.ToArray();
        }

        static ClientRouteDelay[] Delays(object value)
        {
            if (!ClientValue.TryList(value, out var list))
                return new ClientRouteDelay[0];
            var delays = new ClientRouteDelay[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row)
                    || !ClientValue.TryString(ClientValue.Get(row, "eventId"), out var id) || id.Length == 0)
                    return new ClientRouteDelay[0];
                ClientValue.TryString(ClientValue.Get(row, "edgeId"), out var edge);
                ClientValue.TryString(ClientValue.Get(row, "type"), out var type);
                ClientValue.TryInt(ClientValue.Get(row, "extraMinutes"), out var minutes);
                ClientValue.TryString(ClientValue.Get(row, "appliedAt"), out var applied);
                delays[i] = new ClientRouteDelay(id, edge, type, minutes, SignedLong(ClientValue.Get(row, "extraMs")), applied, PlaceKey(ClientValue.Get(row, "placeKey")));
            }

            return delays;
        }

        static int Whole(object value)
        {
            if (ClientValue.TryInt(value, out var whole))
                return whole >= 0 ? whole : -1;
            return -1;
        }

        static long Long(object value)
        {
            if (value is int i)
                return i >= 0 ? i : -1;
            if (value is long l)
                return l >= 0 ? l : -1;
            if (value is double d && d >= 0d && d < 9e15 && d == System.Math.Floor(d))
                return (long)d;
            return -1;
        }

        /// <summary>A whole number of either sign (a <c>clear_road</c> delay is negative); <see cref="ClientRouteDelay.NoExtraMs"/> otherwise.</summary>
        static long SignedLong(object value)
        {
            if (value is int i)
                return i;
            if (value is long l && l != ClientRouteDelay.NoExtraMs)
                return l;
            if (value is double d && d > -9e15 && d < 9e15 && d == System.Math.Floor(d))
                return (long)d;
            return ClientRouteDelay.NoExtraMs;
        }

        /// <summary>
        /// An İ10 place key, <c>^place\.[a-z]{2}\.[a-z0-9_]+$</c>; empty when absent or malformed (the label then
        /// falls back to the end cities, the event itself is still read).
        /// </summary>
        static string PlaceKey(object value)
        {
            if (!ClientValue.TryString(value, out var key) || key.Length < 10 || key.Length > 96)
                return "";
            if (!key.StartsWith("place.", System.StringComparison.Ordinal) || key[8] != '.')
                return "";
            for (var i = 6; i < key.Length; i++)
            {
                var c = key[i];
                if (i < 8)
                {
                    if (c < 'a' || c > 'z')
                        return "";
                }
                else if (i > 8 && !((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_'))
                {
                    return "";
                }
            }

            return key;
        }

        static string[] Strings(object value)
        {
            if (!ClientValue.TryList(value, out var list))
                return null;
            var items = new string[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryString(list[i], out var text) || text.Length == 0)
                    return null;
                items[i] = text;
            }

            return items;
        }
    }
}
