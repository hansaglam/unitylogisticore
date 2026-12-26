using System;
using System.Collections.Generic;
using LogistiCore.Backend;

namespace LogistiCore.Map
{
    /// <summary>One line of the road report: an event of one road, or a snow, fog or storm over a province.</summary>
    public sealed class MapRoadReportRow
    {
        internal MapRoadReportRow(MapRoadEvent lead)
        {
            Type = lead.Type;
            AreaCityId = lead.AreaCityId;
            EndsAt = lead.EndsAt;
            HasEnd = MapCountdownCopy.TryUtc(lead.EndsAt, out var ends);
            EndsAtUtc = ends;
        }

        public MapRoadEventType Type { get; }
        public string AreaCityId { get; }
        public string EndsAt { get; }
        public bool HasEnd { get; }
        public DateTime EndsAtUtc { get; }

        /// <summary>The road whose picture stands for the line on the map.</summary>
        public MapRoadEvent Lead { get; internal set; }

        /// <summary>The roads it lies on; one for an event of one road.</summary>
        public List<string> EdgeIds { get; } = new List<string>(4);

        /// <summary>The player's running deliveries that still have it ahead.</summary>
        public List<string> DeliveryIds { get; } = new List<string>(2);
        public bool Mine { get; internal set; }

        /// <summary>The server's extra of the road that costs most (of the player's own roads when there are some).</summary>
        public long ExtraMs { get; internal set; }

        /// <summary><see cref="ExtraMs"/> is the most of several roads, not the one road's own.</summary>
        public bool Several { get; internal set; }
    }

    /// <summary>
    /// The road events as the player reads them (owner, 26 Dec, "Yol durumu"): the roads one weather lies over are one
    /// line and one picture, the lines on the player's own way come first. Only what getMyRoadEvents sent is sorted and
    /// grouped here; nothing is added up.
    /// </summary>
    public static class MapRoadReport
    {
        /// <summary>The same weather over the same province: one line, one picture.</summary>
        public static bool Same(MapRoadEvent a, MapRoadEvent b)
        {
            return a.IsArea && b.IsArea && a.Type == b.Type && a.AreaCityId == b.AreaCityId && a.EndsAt == b.EndsAt;
        }

        /// <summary>True when <paramref name="next"/> stands for its area better: the player's own road, then one with a name.</summary>
        static bool Leads(MapRoadEvent next, MapRoadEvent now)
        {
            if (next.OnMyRoute != now.OnMyRoute)
                return next.OnMyRoute;
            return next.PlaceKey.Length > 0 && now.PlaceKey.Length == 0;
        }

        /// <summary>
        /// Marks in <paramref name="hidden"/> every event another one of its area stands for (same order as
        /// <paramref name="events"/>). No allocation.
        /// </summary>
        public static void Hide(MapRoadEvent[] events, bool[] hidden)
        {
            for (var i = 0; i < hidden.Length; i++)
                hidden[i] = false;
            for (var i = 0; events != null && i < events.Length && i < hidden.Length; i++)
            {
                if (!events[i].IsArea || hidden[i])
                    continue;
                var lead = i;
                for (var j = i + 1; j < events.Length && j < hidden.Length; j++)
                {
                    if (hidden[j] || !Same(events[i], events[j]))
                        continue;
                    if (Leads(events[j], events[lead]))
                    {
                        hidden[lead] = true;
                        lead = j;
                    }
                    else
                    {
                        hidden[j] = true;
                    }
                }
            }
        }

        public static List<MapRoadReportRow> Build(MapRoadEvent[] events)
        {
            var rows = new List<MapRoadReportRow>();
            for (var i = 0; events != null && i < events.Length; i++)
            {
                var item = events[i];
                if (item.Type == MapRoadEventType.Unknown)
                    continue;
                var row = item.IsArea ? rows.Find(found => Same(found.Lead, item)) : null;
                if (row == null)
                {
                    row = new MapRoadReportRow(item) { Lead = item, Mine = item.OnMyRoute, ExtraMs = item.ExtraMs };
                    rows.Add(row);
                }
                else
                {
                    var better = item.OnMyRoute && !row.Mine;
                    var equal = item.OnMyRoute == row.Mine;
                    row.Several = equal || (!better && row.Several);
                    if (better || (equal && Weight(item.ExtraMs) > Weight(row.ExtraMs)))
                        row.ExtraMs = item.ExtraMs;
                    if (Leads(item, row.Lead))
                        row.Lead = item;
                    row.Mine |= item.OnMyRoute;
                }

                row.EdgeIds.Add(item.EdgeId);
                for (var j = 0; j < item.DeliveryIds.Length; j++)
                {
                    if (!row.DeliveryIds.Contains(item.DeliveryIds[j]))
                        row.DeliveryIds.Add(item.DeliveryIds[j]);
                }
            }

            rows.Sort(Order);
            return rows;
        }

        static long Weight(long ms) => ms == ClientRouteDelay.NoExtraMs ? 0 : Math.Abs(ms);

        /// <summary>The player's own first, then what costs most, then what ends first.</summary>
        static int Order(MapRoadReportRow a, MapRoadReportRow b)
        {
            if (a.Mine != b.Mine)
                return a.Mine ? -1 : 1;
            var weight = Weight(b.ExtraMs).CompareTo(Weight(a.ExtraMs));
            if (weight != 0)
                return weight;
            var ends = a.EndsAtUtc.CompareTo(b.EndsAtUtc);
            return ends != 0 ? ends : string.CompareOrdinal(a.Lead.EventId, b.Lead.EventId);
        }
    }
}
