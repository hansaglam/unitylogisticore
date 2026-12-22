using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The next road event ahead of a running delivery (İ10 <c>upcomingEvent</c>), backend values. The entry is kept as
    /// a server time, so the strip counts down without a new read.
    /// </summary>
    public readonly struct MapUpcomingEvent
    {
        public MapUpcomingEvent(string eventId, string edgeId, string placeKey, long enterInMs, int reroutesLeft, long continueArrivalDeltaMs, DateTime enterAtUtc)
        {
            Present = !string.IsNullOrEmpty(eventId);
            EventId = eventId ?? "";
            EdgeId = edgeId ?? "";
            PlaceKey = placeKey ?? "";
            EnterInMs = enterInMs;
            ReroutesLeft = reroutesLeft;
            ContinueArrivalDeltaMs = continueArrivalDeltaMs;
            EnterAtUtc = enterAtUtc;
        }

        public bool Present { get; }
        public string EventId { get; }
        public string EdgeId { get; }
        public string PlaceKey { get; }
        public long EnterInMs { get; }
        public int ReroutesLeft { get; }

        /// <summary>What driving on adds to the arrival, ms; <see cref="ClientRouteDelay.NoExtraMs"/> when absent.</summary>
        public long ContinueArrivalDeltaMs { get; }
        public DateTime EnterAtUtc { get; }
    }

    /// <summary>One question the strip asks: a truck, the event ahead of it and the routes that avoid it.</summary>
    public readonly struct MapRoadDecision
    {
        static readonly MapRouteOption[] None = new MapRouteOption[0];
        readonly MapRouteOption[] _options;

        public MapRoadDecision(string deliveryId, string truckId, MapUpcomingEvent upcoming, MapRoadEventType type, MapRouteOption[] options,
            string expectedArrivalAt = "", MapDeliverySettlement settlement = default)
        {
            ExpectedArrivalAt = expectedArrivalAt ?? "";
            Settlement = settlement;
            DeliveryId = deliveryId ?? "";
            TruckId = truckId ?? "";
            Upcoming = upcoming;
            Type = type;
            _options = options;
        }

        public string DeliveryId { get; }
        public string TruckId { get; }
        public MapUpcomingEvent Upcoming { get; }
        public MapRoadEventType Type { get; }

        /// <summary>
        /// The delivery's own arrival on the road it is on. The backend counts only the events of edges already entered, so
        /// this one is not in it (<see cref="MapUpcomingEvent.ContinueArrivalDeltaMs"/> is shown beside it, never added).
        /// </summary>
        public string ExpectedArrivalAt { get; }

        /// <summary>The delivery's own settlement on the road it is on.</summary>
        public MapDeliverySettlement Settlement { get; }

        /// <summary>The backend's reroute options whose road does not have the event; empty when none is left or allowed.</summary>
        public MapRouteOption[] Options => _options ?? None;
        public bool InfoOnly => Options.Length == 0;
    }

    /// <summary>
    /// When the road decision strip asks (Görev 9, design §6.2b), from the running deliveries as the backend sent them:
    /// an <c>upcomingEvent</c> at least <see cref="MinEnterMs"/> away when it was read, at most one strip per delivery,
    /// and never again for an event the player closed. Remembered for the session only. Nothing is computed about the
    /// delivery: the options are <c>plan.rerouteOptions</c> without those on the event's road.
    /// </summary>
    public static class MapRoadDecisions
    {
        /// <summary>The shortest time before the event (two real minutes) for which the player is asked.</summary>
        public const long MinEnterMs = 120000;

        static readonly Dictionary<string, string> Shown = new Dictionary<string, string>();
        static readonly HashSet<string> Answered = new HashSet<string>();
        static readonly HashSet<string> Closed = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            Shown.Clear();
            Answered.Clear();
            Closed.Clear();
        }

        /// <summary>The demo starts over with the same sample ids: only those are forgotten.</summary>
        internal static void Forget(string deliveryPrefix, string eventPrefix)
        {
            Answered.RemoveWhere(id => id.StartsWith(deliveryPrefix, StringComparison.Ordinal));
            Closed.RemoveWhere(id => id.StartsWith(eventPrefix, StringComparison.Ordinal));
            var ids = new List<string>(Shown.Keys);
            for (var i = 0; i < ids.Count; i++)
            {
                if (ids[i].StartsWith(deliveryPrefix, StringComparison.Ordinal))
                    Shown.Remove(ids[i]);
            }
        }

        /// <summary>The truck that reaches its event first, among those the player may still be asked about.</summary>
        public static bool TryFind(MapRoadDeliverySnapshot road, MapRoadEventsSnapshot events, DateTime nowUtc, out MapRoadDecision decision)
        {
            decision = default;
            var items = road.Items;
            if (items == null)
                return false;
            var best = -1;
            for (var i = 0; i < items.Length; i++)
            {
                if (Asks(items[i], nowUtc) && (best < 0 || items[i].Upcoming.EnterAtUtc < items[best].Upcoming.EnterAtUtc))
                    best = i;
            }

            if (best < 0)
                return false;
            var item = items[best];
            var type = events.TryGet(item.Upcoming.EventId, out var roadEvent) ? roadEvent.Type : MapRoadEventType.Unknown;
            decision = new MapRoadDecision(item.DeliveryId, item.TruckId, item.Upcoming, type, Avoiding(item), item.ExpectedArrivalAt, item.Settlement);
            return true;
        }

        static bool Asks(MapRoadDeliveryItem item, DateTime nowUtc)
        {
            var upcoming = item.Upcoming;
            if (!upcoming.Present || item.Lifecycle != MapRoadLifecycle.Active || item.ArrivalReady || upcoming.EnterAtUtc <= nowUtc)
                return false;
            if (Answered.Contains(item.DeliveryId) || Closed.Contains(upcoming.EventId))
                return false;
            // A strip already on the screen stays for its own event while the truck drives up to it.
            return Shown.TryGetValue(item.DeliveryId, out var eventId)
                ? eventId == upcoming.EventId
                : upcoming.EnterInMs >= MinEnterMs;
        }

        static MapRouteOption[] Avoiding(MapRoadDeliveryItem item)
        {
            if (item.Upcoming.ReroutesLeft <= 0 || !item.Plan.CanReroute)
                return null;
            var options = item.Plan.RerouteOptions;
            var avoiding = new List<MapRouteOption>(options.Length);
            for (var i = 0; i < options.Length; i++)
            {
                if (options[i].IsValid && Array.IndexOf(options[i].Route.EdgeIds ?? Array.Empty<string>(), item.Upcoming.EdgeId) < 0)
                    avoiding.Add(options[i]);
            }

            return avoiding.ToArray();
        }

        /// <summary>The strip for this delivery is on the screen: the delivery gets no other one.</summary>
        internal static void MarkShown(MapRoadDecision decision)
        {
            Shown[decision.DeliveryId] = decision.Upcoming.EventId;
        }

        /// <summary>"Devam et" or the cross: this event is not asked about again. Nothing is sent.</summary>
        internal static void Close(MapRoadDecision decision)
        {
            Answered.Add(decision.DeliveryId);
            Closed.Add(decision.Upcoming.EventId);
        }

        /// <summary>The truck took another road; another truck may still be asked about the same event.</summary>
        internal static void Rerouted(string deliveryId)
        {
            Answered.Add(deliveryId);
        }
    }

    /// <summary>
    /// The one-line note of a delivery a road event moved: "Bolu Dağı'nda kar yüzünden 54 sn geç vardı", "… boş yol
    /// sayesinde 7 sn erken vardı", or "varacak" while the truck is still driving. The time is one delay's own
    /// <c>extraMs</c>; with several, the largest is named and nothing is added up.
    /// </summary>
    public static class MapDelayNote
    {
        const string PlacePrefix = "place.";
        const string AtPrefix = "ops.road.at.";

        public static string Copy(MapRouteDelay[] delays, bool arrived, CultureInfo culture, Func<string, string> line)
        {
            var index = Largest(delays);
            if (index < 0 || culture == null || line == null)
                return "";
            var delay = delays[index];
            var earlier = delay.ExtraMs < 0;
            var time = MapDispatchCopy.Duration(earlier ? -delay.ExtraMs : delay.ExtraMs, culture);
            var where = At(delay.PlaceKey, delay.EdgeId, culture, line);
            if (earlier)
                return MapDispatchCopy.Format(line(arrived ? OpsContent.RoadNoteEarly : OpsContent.RoadNoteWillEarly), where, time, culture);
            var pattern = line(arrived ? OpsContent.RoadNoteLate : OpsContent.RoadNoteWillLate);
            if (string.IsNullOrEmpty(pattern))
                return "";
            return string.Format(culture, pattern, where, line(CauseKey(delay.Type)), time);
        }

        /// <summary>True when the note tells of time saved.</summary>
        public static bool Earlier(MapRouteDelay[] delays)
        {
            var index = Largest(delays);
            return index >= 0 && delays[index].ExtraMs < 0;
        }

        static int Largest(MapRouteDelay[] delays)
        {
            var best = -1;
            for (var i = 0; delays != null && i < delays.Length; i++)
            {
                var ms = delays[i].ExtraMs;
                if (ms == ClientRouteDelay.NoExtraMs || ms == 0)
                    continue;
                if (best < 0 || Math.Abs(ms) > Math.Abs(delays[best].ExtraMs))
                    best = i;
            }

            return best;
        }

        /// <summary>"Bolu Dağı'nda" from the place's own key, else "Düzce – Bolu arasında", else "Yolda".</summary>
        static string At(string placeKey, string edgeId, CultureInfo culture, Func<string, string> line)
        {
            if (!string.IsNullOrEmpty(placeKey) && placeKey.StartsWith(PlacePrefix, StringComparison.Ordinal))
            {
                var key = AtPrefix + placeKey.Substring(PlacePrefix.Length);
                if (Array.IndexOf(OpsContent.Keys, key) >= 0)
                    return line(key);
            }

            var place = MapRoadEventChip.Place(placeKey, edgeId);
            return place.Length > 0
                ? MapDispatchCopy.Format(line(OpsContent.RoadAtBetween), place, culture)
                : line(OpsContent.RoadAtUnknown);
        }

        static string CauseKey(MapRoadEventType type)
        {
            switch (type)
            {
                case MapRoadEventType.Snow:
                    return OpsContent.RoadCauseSnow;
                case MapRoadEventType.RoadWorks:
                    return OpsContent.RoadCauseRoadWorks;
                case MapRoadEventType.Accident:
                    return OpsContent.RoadCauseAccident;
                case MapRoadEventType.PassClosure:
                    return OpsContent.RoadCausePassClosure;
                default:
                    return OpsContent.RoadCauseUnknown;
            }
        }
    }
}
