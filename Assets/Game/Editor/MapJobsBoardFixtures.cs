using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Map;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// A company with six trucks for the trucks' Jobs screen (<see cref="MapJobsBoard"/>): two free, one with a job that
    /// has not left, two on the road (one arrived), one in the workshop, and nine offers with their own eligible trucks.
    /// The roads and the money are the demo's.
    /// </summary>
    public static class MapJobsBoardFixtures
    {
        public const string Free = "board_truck_1";
        public const string Driving = "board_truck_2";
        public const string Arrived = "board_truck_3";
        public const string Waiting = "board_truck_4";
        public const string Workshop = "board_truck_5";
        public const string Picky = "board_truck_6";
        public const string WaitingJob = "board_job_waiting";

        static readonly string[] Cities =
        {
            "tr-77-yalova", "tr-38-kayseri", "tr-35-izmir", "tr-07-antalya", "tr-18-cankiri", "tr-61-trabzon", "tr-42-konya", "tr-10-balikesir", "tr-55-samsun"
        };

        /// <summary>Puts the company in the stores; <paramref name="now"/> is the server's time.</summary>
        public static void Apply(DateTime now, int trucks = 6, int offers = 9, string away = "tr-34-istanbul", string there = "tr-16-bursa")
        {
            MapDispatchDemo.Begin();
            var demo = new List<MapJobsItem>(MapDispatchDemo.Jobs.Items);
            MapDispatchDemo.End();
            var fleet = new List<MapFleetAsset>();
            for (var i = 1; i <= trucks; i++)
            {
                var id = "board_truck_" + i;
                var busy = trucks >= 3 && (id == Driving || id == Arrived);
                fleet.Add(new MapFleetAsset(id, MapFleetKind.Truck, "lc_truck", id == Workshop ? MapFleetAssetStatus.OutOfService : MapFleetAssetStatus.Operational,
                    !busy && id != Workshop, busy ? "duty_" + i : "", "24", "tr-06-ankara", false, 0d, false, 0d, "06 LC 00" + i));
            }

            var names = new[] { "Murat K.", "Zeynep A.", "Emre D.", "Elif Y.", "Hakan B." };
            for (var i = 1; i <= names.Length; i++)
            {
                var busy = trucks >= 3 && (i == 2 || i == 3);
                fleet.Add(new MapFleetAsset("board_driver_" + i, MapFleetKind.Driver, "lc_driver", MapFleetAssetStatus.Operational, !busy, busy ? "duty_" + i : "", "", "tr-06-ankara",
                    false, 0d, false, 0d, "", names[i - 1]));
            }

            var jobs = new List<MapJobsItem>();
            for (var i = 0; i < offers; i++)
            {
                var from = demo[i % demo.Count];
                // Trucks 1 and 4 take everything, truck 6 only every fourth job.
                var eligible = Eligible(i % 4 == 1 ? new[] { Free, Waiting, Picky } : new[] { Free, Waiting });
                jobs.Add(Copy(from, "board_job_" + i, MapJobContractStatus.Offered, Cities[i % Cities.Length], Iso(now.AddMinutes(6 + i * 4)), eligible));
            }

            if (trucks >= 4)
                jobs.Add(Copy(demo[2], WaitingJob, MapJobContractStatus.Accepted, "tr-55-samsun", "", Eligible(new[] { Waiting })));
            var road = new List<MapRoadDeliveryItem>();
            if (trucks >= 3)
            {
                jobs.Add(OnRoad(demo[1], "board_job_driving", away, "board_road_1", Driving, Iso(now.AddMinutes(4))));
                jobs.Add(OnRoad(demo[3], "board_job_arrived", there, "board_road_2", Arrived, Iso(now.AddMinutes(-1))));
                road.Add(Delivery("board_road_1", "board_job_driving", away, Driving, now.AddMinutes(-3), now.AddMinutes(4), false));
                road.Add(Delivery("board_road_2", "board_job_arrived", there, Arrived, now.AddMinutes(-9), now.AddMinutes(-1), true));
            }

            MapFleetStore.Override(MapFleetSnapshot.Fixture(MapFleetStatus.Ready, fleet.ToArray()));
            // As read, not posed: a reward can only wait on a delivery the game believes.
            MapRoadDeliveryStore.ClearOverride();
            MapRoadDeliveryStore.TryApplyTrusted(new MapRoadDeliverySnapshot(road.Count > 0 ? MapRoadDeliveryStatus.Ready : MapRoadDeliveryStatus.Empty, road.ToArray(), "", false));
            MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, jobs.ToArray()));
            MapDeliveryClaim.RoadApplied();
        }

        public static void Clear()
        {
            MapJobsStore.ClearOverride();
            MapFleetStore.ClearOverride();
            MapRoadDeliveryStore.ClearTrusted();
            MapDeliveryClaim.RoadApplied();
        }

        static MapJobCandidate[] Eligible(string[] trucks)
        {
            var list = new List<MapJobCandidate>();
            for (var i = 0; i < trucks.Length; i++)
                list.Add(new MapJobCandidate(trucks[i], MapFleetKind.Truck));
            list.Add(new MapJobCandidate("board_driver_1", MapFleetKind.Driver));
            list.Add(new MapJobCandidate("board_driver_4", MapFleetKind.Driver));
            list.Add(new MapJobCandidate("board_driver_5", MapFleetKind.Driver));
            return list.ToArray();
        }

        static MapJobsItem Copy(MapJobsItem from, string id, MapJobContractStatus status, string to, string expires, MapJobCandidate[] eligible)
        {
            return new MapJobsItem(id, status, false, from.OriginCityId, to, from.CargoId, from.Quantity, from.Unit, from.Reward, from.Currency, from.Scale,
                "", MapJobDeliveryStatus.None, "", "", expires, coldChain: from.ColdChain, distanceKm: from.DistanceKm, route: from.Route,
                routeOptions: from.RouteOptions, eligible: eligible);
        }

        static MapJobsItem OnRoad(MapJobsItem from, string id, string to, string delivery, string truck, string arrival)
        {
            return new MapJobsItem(id, MapJobContractStatus.InProgress, false, from.OriginCityId, to, from.CargoId, from.Quantity, from.Unit, from.Reward, from.Currency, from.Scale,
                delivery, MapJobDeliveryStatus.Active, arrival, truck, coldChain: from.ColdChain, distanceKm: from.DistanceKm, route: from.Route);
        }

        static MapRoadDeliveryItem Delivery(string id, string contract, string to, string truck, DateTime start, DateTime arrival, bool ready)
        {
            return new MapRoadDeliveryItem(id, contract, MapRoadLifecycle.Active, "tr-06-ankara", to, truck, Iso(arrival), ready, 450, startedAt: Iso(start));
        }

        static string Iso(DateTime time)
        {
            return time.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }
    }
}
