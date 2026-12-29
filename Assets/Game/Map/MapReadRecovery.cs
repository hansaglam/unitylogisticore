using System;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Reads that failed go again by themselves (27 Dec). Without this a start with a moment of no network left the map
    /// without the player's trucks until Jobs or Fleet was opened: those reads only ran again from their own screens.
    /// The first new try comes after <see cref="FirstSeconds"/>, each further one after twice as long, never more than
    /// <see cref="LongestSeconds"/> apart, so a server that is down for everybody is not flooded; a read the backend
    /// refused for its rate waits the longest from the start. A read that got through starts over. Reads only: a command
    /// is never sent again.
    /// </summary>
    public static class MapReadRecovery
    {
        public const double FirstSeconds = 10d;
        public const double LongestSeconds = 60d;

        internal enum Answer
        {
            /// <summary>Not asked yet, on its way, or no player: nothing to do.</summary>
            None,
            Fine,
            Failed
        }

        /// <summary>One read model: what its last read brought, whether the backend refused it for its rate, and its own "read again".</summary>
        internal sealed class Entry
        {
            public Func<Answer> Last;
            public Func<bool> Limited;
            public Action Again;
            internal int Tries;
            /// <summary>When the next try goes; negative while none is planned.</summary>
            internal double DueAt = -1d;
        }

        static readonly System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();
        internal static Func<double> Clock = DefaultClock;
        internal static Entry[] Entries = Own();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetForTests()
        {
            Clock = DefaultClock;
            Entries = Own();
        }

        static double DefaultClock() => Watch.Elapsed.TotalSeconds;

        static Entry[] Own()
        {
            return new[]
            {
                new Entry
                {
                    Last = () => Of(MapRoadDeliveryStore.Current.Status == MapRoadDeliveryStatus.Error,
                        MapRoadDeliveryStore.Current.Status == MapRoadDeliveryStatus.Ready || MapRoadDeliveryStore.Current.Status == MapRoadDeliveryStatus.Empty),
                    Limited = () => MapRoadDeliveriesRead.RateLimited,
                    Again = MapRoadDeliveriesRead.TryRefresh
                },
                new Entry
                {
                    Last = () => Of(MapFleetStore.Current.Status == MapFleetStatus.Error,
                        MapFleetStore.Current.Status == MapFleetStatus.Ready || MapFleetStore.Current.Status == MapFleetStatus.Empty),
                    Limited = () => MapFleetStateRead.RateLimited,
                    Again = MapFleetStateRead.TryRefresh
                },
                new Entry
                {
                    Last = () => Of(MapJobsStore.Current.Status == MapJobsStatus.Error,
                        MapJobsStore.Current.Status == MapJobsStatus.Ready || MapJobsStore.Current.Status == MapJobsStatus.Empty),
                    Limited = () => MapJobsContractsRead.RateLimited,
                    Again = MapJobsContractsRead.TryRefresh
                },
                new Entry
                {
                    Last = () => Of(MapWarehouseStore.Current.Status == MapWarehouseStatus.Error,
                        MapWarehouseStore.Current.Status == MapWarehouseStatus.Ready || MapWarehouseStore.Current.Status == MapWarehouseStatus.Empty),
                    Limited = () => false,
                    Again = MapFacilityWarehouseRead.TryRefresh
                },
                new Entry
                {
                    // Without it a start with no network lost the "while you were away" card of that return.
                    Last = () => Of(OfflineEarnings.Failed, OfflineEarnings.Current != null && !OfflineEarnings.Reading),
                    Limited = () => OfflineEarnings.RateLimited,
                    Again = OfflineEarnings.Refresh
                },
                new Entry
                {
                    // Nothing is asked, so nothing can fail, while no ad front is registered.
                    Last = () => Of(AdRewards.Failed, AdRewards.Known && !AdRewards.Reading),
                    Limited = () => AdRewards.RateLimited,
                    Again = AdRewards.Refresh
                }
            };
        }

        static Answer Of(bool failed, bool fine) => failed ? Answer.Failed : fine ? Answer.Fine : Answer.None;

        /// <summary>How long a failed read waits when <paramref name="tries"/> new ones failed already.</summary>
        internal static double Wait(int tries, bool limited)
        {
            return limited || tries > 5 ? LongestSeconds : Math.Min(LongestSeconds, FirstSeconds * (1 << tries));
        }

        /// <summary>Pumped every frame by the running game; cheap and allocation-free.</summary>
        public static void Tick()
        {
            var now = Clock();
            for (var i = 0; i < Entries.Length; i++)
            {
                var entry = Entries[i];
                var last = entry.Last();
                if (last == Answer.None)
                    continue;
                if (last == Answer.Fine)
                {
                    entry.Tries = 0;
                    entry.DueAt = -1d;
                }
                else if (entry.DueAt < 0d)
                {
                    entry.DueAt = now + Wait(entry.Tries, entry.Limited());
                }
                else if (now >= entry.DueAt)
                {
                    entry.Tries++;
                    entry.DueAt = -1d;
                    entry.Again();
                }
            }
        }

        /// <summary>The player came back to the game, or the server answered again: what failed is read now.</summary>
        public static void Now()
        {
            for (var i = 0; i < Entries.Length; i++)
            {
                var entry = Entries[i];
                if (entry.Last() != Answer.Failed || entry.Limited())
                    continue;
                entry.Tries = 0;
                entry.DueAt = -1d;
                entry.Again();
            }
        }
    }
}
