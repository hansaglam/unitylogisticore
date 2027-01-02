using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The route-choice demo for the path without a backend (İ4). Opt-in: the Contracts panel and the city panel
    /// offer "Try the route demo" while there is no session; nothing runs on its own, so the stores keep the rule
    /// that runtime never invents contracts. Every screen marks the demo ("Demo · sample data").
    /// <para>
    /// It stands in for the backend the way <c>FacilityDemoBuildSource</c> does for the build panel: five sample
    /// offers on real İ2 corridors (from Ankara with three, two and two routes, one cold job, one from İstanbul, and
    /// an İ6 near job to Çankırı with a single route), each option with its own placeholder numbers copied in as
    /// constants (km, drive minutes, game time, XP, tolls, net; the Kayseri "fastest" option also carries an İ6 speed
    /// premium, already inside its net, as the backend sends it),
    /// three road events (snow on Bolu Dağı, road works near Aksaray, an accident near Balıkesir), two trucks and two
    /// drivers in Ankara. Accept records the route id; start makes a running delivery whose arrival moves later once
    /// the snow is reached; reroute switches to another option until the two allowed changes are used
    /// (REROUTE_LIMIT_REACHED after that). It talks to no backend and moves no money. The arithmetic below (arrival
    /// times) is the demo playing the server, never the client's view of a real delivery.
    /// </para>
    /// </summary>
    public static class MapDispatchDemo
    {
        public const string Currency = "LGC";
        public const int Scale = 2;
        public const int MaxReroutes = 2;
        /// <summary>The old single demo cargo id (still a known id); demo jobs now carry their own cargo (FB12).</summary>
        public const string Cargo = "lc_dev_general_freight_v1";
        public const string TruckA = "demo_route_truck_1";
        public const string TruckB = "demo_route_truck_2";
        public const string DriverA = "demo_route_driver_1";
        public const string DriverB = "demo_route_driver_2";
        public const string HomeCity = "tr-06-ankara";
        public const string JobYalova = "demo_job_yalova";
        public const string JobKayseri = "demo_job_kayseri";
        public const string JobIzmir = "demo_job_izmir";
        public const string JobAntalya = "demo_job_antalya";

        /// <summary>İ6: the near job (slot 0, 80–300 km) the map offers on one route only.</summary>
        public const string JobCankiri = "demo_job_cankiri";
        public const string EventSnow = "ev-demo-e-81-14";
        public const string EventWorks = "ev-demo-e-68-50";
        public const string EventAccident = "ev-demo-e-16-10";
        public const string EventPassClosure = "ev-demo-e-69-25";
        public const string EventClearRoad = "ev-demo-e-06-68";
        public const string EventFog = "ev-demo-e-57-55";
        /// <summary>The same fog on Sinop's other road: a weather lies over a province, not over one road.</summary>
        public const string EventFogWest = "ev-demo-e-37-57";
        public const string EventStorm = "ev-demo-e-07-33";
        public const string EventFlock = "ev-demo-e-66-58";
        public const string EventTraffic = "ev-demo-e-27-80";
        public const string EventConvoy = "ev-demo-e-63-27";

        /// <summary>
        /// Görev 9: snow that starts on Alacabel once a demo truck is on the way there (Ankara → Antalya over Konya):
        /// far enough ahead for the road decision strip. Not in the offers: it did not exist when the route was picked.
        /// </summary>
        public const string EventLateSnow = "ev-demo-e-42-07";

        /// <summary>Seconds of demo time before the truck "reaches" a snow or works edge and the delay applies.</summary>
        public const double DelayAfterSeconds = 12d;

        static readonly DemoRoute[] YalovaRoutes =
        {
            new DemoRoute("rt-06-77-shortest", MapRouteKind.Shortest,
                new[] { "tr-06-ankara", "tr-j-gerede", "tr-14-bolu", "tr-81-duzce", "tr-54-sakarya", "tr-41-kocaeli", "tr-77-yalova" },
                new[] { "e-gerede-06", "e-14-gerede", "e-81-14", "e-54-81", "e-41-54", "e-41-77" },
                433, 365, true, 335, 201000, 22, "98000", "52000", "21000", "73000", "244000", "168500", EventSnow),
            new DemoRoute("rt-06-77-fastest", MapRouteKind.Fastest,
                new[] { "tr-06-ankara", "tr-j-gerede", "tr-14-bolu", "tr-81-duzce", "tr-54-sakarya", "tr-41-kocaeli", "tr-j-gebze", "tr-77-yalova" },
                new[] { "e-gerede-06", "e-14-gerede", "e-81-14", "e-54-81", "e-41-54", "e-gebze-41", "e-gebze-77" },
                444, 444, true, 333, 199800, 23, "100500", "51700", "21500", "88800", "262500", "150000", EventSnow),
            new DemoRoute("rt-06-77-nomotorway", MapRouteKind.NoMotorway,
                new[] { "tr-06-ankara", "tr-j-sivrihisar", "tr-26-eskisehir", "tr-j-bozuyuk", "tr-16-bursa", "tr-77-yalova" },
                new[] { "e-06-sivrihisar", "e-sivrihisar-26", "e-bozuyuk-26", "e-bozuyuk-16", "e-77-16" },
                453, 0, false, 390, 234000, 23, "102500", "60500", "22000", "0", "185000", "227500", "")
        };

        static readonly DemoRoute[] KayseriRoutes =
        {
            new DemoRoute("rt-06-38-shortest", MapRouteKind.Shortest,
                new[] { "tr-06-ankara", "tr-71-kirikkale", "tr-40-kirsehir", "tr-50-nevsehir", "tr-38-kayseri" },
                new[] { "e-06-71", "e-71-40", "e-50-40", "e-50-38" },
                355, 0, false, 306, 183600, 20, "80000", "47500", "17500", "0", "145000", "153000", ""),
            new DemoRoute("rt-06-38-fastest", MapRouteKind.Fastest,
                new[] { "tr-06-ankara", "tr-68-aksaray", "tr-50-nevsehir", "tr-38-kayseri" },
                new[] { "e-06-68", "e-68-50", "e-50-38" },
                384, 229, false, 296, 177600, 21, "86500", "46000", "19000", "45800", "197300", "129844", EventWorks,
                978, "29144")
        };

        static readonly DemoRoute[] IzmirRoutes =
        {
            new DemoRoute("rt-34-35-shortest", MapRouteKind.Shortest,
                new[] { "tr-34-istanbul", "tr-j-gebze", "tr-16-bursa", "tr-10-balikesir", "tr-45-manisa", "tr-35-izmir" },
                new[] { "e-34-gebze", "e-gebze-16", "e-16-10", "e-10-45", "e-45-35" },
                486, 486, false, 346, 207600, 24, "110000", "53500", "24000", "97200", "284700", "80300", EventAccident),
            new DemoRoute("rt-34-35-nomotorway", MapRouteKind.NoMotorway,
                new[] { "tr-34-istanbul", "tr-59-tekirdag", "tr-17-canakkale", "tr-35-izmir" },
                new[] { "e-59-34", "e-59-17", "e-17-35" },
                621, 0, false, 534, 320400, 28, "140000", "82500", "30500", "0", "253000", "112000", "")
        };

        static readonly DemoRoute[] AntalyaRoutes =
        {
            new DemoRoute("rt-06-07-shortest", MapRouteKind.Shortest,
                new[] { "tr-06-ankara", "tr-42-konya", "tr-07-antalya" },
                new[] { "e-06-42", "e-42-07" },
                503, 0, true, 488, 292800, 25, "113000", "75500", "25000", "0", "213500", "175500", ""),
            new DemoRoute("rt-06-07-fastest", MapRouteKind.Fastest,
                new[] { "tr-06-ankara", "tr-j-sivrihisar", "tr-03-afyonkarahisar", "tr-32-isparta", "tr-15-burdur", "tr-07-antalya" },
                new[] { "e-06-sivrihisar", "e-sivrihisar-03", "e-03-32", "e-32-15", "e-15-07" },
                562, 0, false, 483, 289800, 26, "126500", "74500", "28000", "0", "229000", "160000", "")
        };

        // İ6 near job: Ankara–Çankırı has no alternative on lc_tr_roads_v1, so the backend offers it on one route
        // (minRouteOptions 1). v4 game time: 114 drive minutes × 800 ms.
        static readonly DemoRoute[] CankiriRoutes =
        {
            new DemoRoute("rt-06-18-shortest", MapRouteKind.Shortest,
                new[] { "tr-06-ankara", "tr-18-cankiri" },
                new[] { "e-06-18" },
                132, 0, false, 114, 91200, 15, "22440", "17100", "6600", "0", "46140", "273860", "")
        };

        static readonly DemoJob[] Catalog =
        {
            new DemoJob(JobYalova, "tr-06-ankara", "tr-77-yalova", "lc_cargo_textiles_v1", "18000", "412500", false, YalovaRoutes),
            new DemoJob(JobKayseri, "tr-06-ankara", "tr-38-kayseri", "lc_cargo_dairy_v1", "12400", "298000", true, KayseriRoutes),
            new DemoJob(JobIzmir, "tr-34-istanbul", "tr-35-izmir", "lc_cargo_machinery_v1", "20000", "365000", false, IzmirRoutes),
            new DemoJob(JobAntalya, "tr-06-ankara", "tr-07-antalya", "lc_cargo_furniture_v1", "16500", "389000", false, AntalyaRoutes),
            new DemoJob(JobCankiri, "tr-06-ankara", "tr-18-cankiri", "lc_cargo_building_v1", "14500", "320000", false, CankiriRoutes)
        };

        static readonly DemoEvent[] Events =
        {
            new DemoEvent(EventSnow, "e-81-14", MapRoadEventType.Snow, 90, 54000, 95, MapContent.PlaceBoluDagi),
            new DemoEvent(EventWorks, "e-68-50", MapRoadEventType.RoadWorks, 45, 27000, 320),
            new DemoEvent(EventAccident, "e-16-10", MapRoadEventType.Accident, 30, 18000, 35),
            // Every type is in the demo. No demo route carries these, so no delivery is delayed.
            new DemoEvent(EventPassClosure, "e-69-25", MapRoadEventType.PassClosure, 150, 90000, 170, MapContent.PlaceKop),
            new DemoEvent(EventClearRoad, "e-06-68", MapRoadEventType.ClearRoad, -12, -7200, 140),
            new DemoEvent(EventFog, "e-57-55", MapRoadEventType.Fog, 25, 15000, 80, "", "tr-57-sinop"),
            new DemoEvent(EventStorm, "e-07-33", MapRoadEventType.Storm, 30, 18000, 110, "", "tr-33-mersin"),
            new DemoEvent(EventFlock, "e-66-58", MapRoadEventType.Flock, 12, 7200, 25),
            new DemoEvent(EventTraffic, "e-27-80", MapRoadEventType.Traffic, 20, 12000, 50),
            new DemoEvent(EventConvoy, "e-63-27", MapRoadEventType.Convoy, 10, 6000, 15),
            new DemoEvent(EventFogWest, "e-37-57", MapRoadEventType.Fog, 35, 21000, 80, "", "tr-57-sinop")
        };

        static readonly DemoEvent LateSnow =
            new DemoEvent(EventLateSnow, "e-42-07", MapRoadEventType.Snow, 90, 54000, 90, MapContent.PlaceAlacabel);

        /// <summary>
        /// The road moments of the demo's jobs (ROAD_MOMENTS_CONTRACT), each with the numbers the server would send. A
        /// job has two, which come by turns from one departure to the next; the near job to Çankırı has none, as most
        /// deliveries do.
        /// </summary>
        static readonly DemoMoment[] Moments =
        {
            new DemoMoment(JobYalova, ClientRoadMomentType.ExtraParcel, "tr-81-duzce",
                new ClientRoadMomentChoice("take", 35000, 49000, 1), new ClientRoadMomentChoice("squeeze", 0, 41000, 0, 60, 0, -24000)),
            new DemoMoment(JobKayseri, ClientRoadMomentType.FlatTire, "",
                new ClientRoadMomentChoice("change", 35000, 11000, 6), new ClientRoadMomentChoice("roadside", -35000, -11000, 0)),
            new DemoMoment(JobIzmir, ClientRoadMomentType.StrandedCar, "",
                new ClientRoadMomentChoice("help", 30000, 29000, 3), new ClientRoadMomentChoice("tow", 0, -10000, 8)),
            new DemoMoment(JobAntalya, ClientRoadMomentType.Convoy, "",
                new ClientRoadMomentChoice("join", 30000, 19000, 4), new ClientRoadMomentChoice("overtake", -30000, 0, 0, 60, 30000, 0)),
            new DemoMoment(JobYalova, ClientRoadMomentType.LooseLoad, "",
                new ClientRoadMomentChoice("tie", 25000, 20000, 3), new ClientRoadMomentChoice("risk", -20000, 0, 0, 65, 0, -24000)),
            new DemoMoment(JobKayseri, ClientRoadMomentType.RestStop, "",
                new ClientRoadMomentChoice("tea", 35000, 0, 9), new ClientRoadMomentChoice("coffee", -30000, -10000, 0)),
            new DemoMoment(JobIzmir, ClientRoadMomentType.Shortcut, "",
                new ClientRoadMomentChoice("shortcut", -40000, 10000, 0, 60, 40000, 0), new ClientRoadMomentChoice("toll", -35000, -14000, 0)),
            new DemoMoment(JobAntalya, ClientRoadMomentType.CheapFuel, "",
                new ClientRoadMomentChoice("queue", 45000, 46000, 0), new ClientRoadMomentChoice("haggle", 0, 31000, 0, 55, 25000, 0))
        };

        /// <summary>Tests and pictures pick a job's first (0) or second (1) moment; −1 lets the departures decide.</summary>
        internal static int MomentTurnForTests = -1;

        /// <summary>The share of the trip after which a demo truck's moment opens.</summary>
        const double MomentOpensShare = 0.2;

        static readonly DemoSource SourceInstance = new DemoSource();
        static readonly List<DemoState> States = new List<DemoState>();
        static bool _active;
        static string _selected = "";
        static MapJobCategory _category = MapJobCategory.Available;
        static int _serial;
        static Func<DateTime> _clock = () => DateTime.UtcNow;
        static DateTime _began = DateTime.UtcNow;

        public static event Action Changed;

        public static bool Active => _active;
        public static IMapDispatchSource Source => SourceInstance;

        /// <summary>Accept, start and reroute calls the demo answered (tests).</summary>
        public static int Calls { get; private set; }

        /// <summary>The last payload the demo saw, as "callable:id:routeId" (tests check only ids travel).</summary>
        public static string LastIntent { get; private set; } = "";

        /// <summary>The demo's own clock: it plays the server, so the map truck reads its times against it (fb8 2).</summary>
        public static DateTime UtcNow => _clock();

        internal static void UseClockForTests(Func<DateTime> clock)
        {
            _clock = clock ?? (() => DateTime.UtcNow);
        }

        /// <summary>Starts the demo with fresh sample offers (nothing accepted, no delivery).</summary>
        public static void Begin()
        {
            States.Clear();
            for (var i = 0; i < Catalog.Length; i++)
                States.Add(new DemoState(Catalog[i]));
            _began = _clock();
            _selected = "";
            _category = MapJobCategory.Available;
            _serial = 0;
            Calls = 0;
            LastIntent = "";
            Done.Clear();
            _earned = 0;
            _xp = 0;
            _active = true;
            MapJobsDeparture.Forget();
            MapRoadDecisions.Forget("demo_", "ev-demo");
            MapRoadMoments.ForgetDemo();
            MapRoadEventsStore.ApplyDemo(EventsSnapshot());
            Notify();
        }

        static void Notify()
        {
            MapDeliveryClaim.RoadApplied();
            Changed?.Invoke();
        }

        static readonly List<MapDeliveryResult> Done = new List<MapDeliveryResult>();
        static long _earned;
        static int _xp;

        /// <summary>Sample deliveries collected so far.</summary>
        internal static int CollectedCount => Done.Count;

        /// <summary>The trucks the demo company starts with (<see cref="Fleet"/>).</summary>
        internal const int OwnTrucks = 2;
        internal const int OwnDrivers = 2;

        /// <summary>The demo company's name and the day it was founded, for the Company screen.</summary>
        internal const string CompanyName = "Anka Lojistik";
        internal static readonly DateTime FoundedUtc = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

        /// <summary>The demo company's balance with the sample rewards collected and the shop's sales so far, minor units: the demo plays the server.</summary>
        public static string BalanceMinor =>
            (long.Parse(RewardMoments.DemoBalanceMinor, CultureInfo.InvariantCulture) + _earned - MapShopDemo.Spent
                + OfflineEarnings.DemoEarned - FacilityDemoStaffSource.Spent).ToString(CultureInfo.InvariantCulture);

        /// <summary>The demo company's XP with the sample deliveries collected so far.</summary>
        public static int Xp => RewardMoments.DemoXp + _xp;

        // Sample answers of the demo's server: the score of a delivery and the bonus of its one new city.
        const int DemoScore = 1174;
        const string DemoNewCity = "tr-07-antalya";
        const string DemoNewCityBonus = "310000";

        /// <summary>
        /// Collects an arrived sample delivery as the server would: once, the truck and driver free again, the contract
        /// done. No command leaves the device.
        /// </summary>
        internal static bool TryClaim(string deliveryId, out MapDeliveryResult result)
        {
            result = default;
            var state = _active ? FindDelivery(deliveryId) : null;
            var now = _clock();
            if (state == null || now < state.ArrivalAt)
                return false;
            var delivery = state.Delivery(now);
            var newCity = state.Job.Destination == DemoNewCity && !Done.Exists(done => done.HasCityBonus);
            result = new MapDeliveryResult(
                deliveryId,
                state.Job.Id,
                state.Job.Origin,
                state.Job.Destination,
                state.Job.Cargo,
                state.Job.Gross,
                Currency,
                Scale,
                delivery.StartedAt,
                delivery.ExpectedArrivalAt,
                Iso(now),
                delivery.Settlement,
                state.Job.Cold,
                DemoScore,
                delivery.Plan.Delays,
                newCity ? DemoNewCity : "",
                newCity ? DemoNewCityBonus : "",
                state.Reroutes,
                delivery.Moment,
                state.Route.Xp);
            _earned += long.Parse(state.Route.Net, CultureInfo.InvariantCulture)
                + (newCity ? long.Parse(DemoNewCityBonus, CultureInfo.InvariantCulture) : 0);
            _xp += state.Route.Xp;
            Done.Add(result);
            state.Started = false;
            state.Claimed = true;
            MapRoadEventsStore.ApplyDemo(EventsSnapshot());
            Notify();
            return true;
        }

        /// <summary>Answers a demo truck's road moment as the server would: once, while it is open.</summary>
        internal static bool TryAnswerMoment(string deliveryId, string choiceId, out ClientRoadMomentAnswer answer)
        {
            answer = default;
            var state = _active ? FindDelivery(deliveryId) : null;
            var now = _clock();
            var moment = state?.Moment();
            if (moment == null || !moment.IsOpen(now) || !moment.TryChoice(choiceId, out var choice))
                return false;
            var lucky = choice.HasLuck && now.Second % 10 * 10 < choice.LuckPct;
            answer = new ClientRoadMomentAnswer(choiceId, choice.HasLuck && !lucky ? choice.OtherwiseMs : choice.ExtraMs,
                choice.HasLuck && !lucky ? choice.OtherwiseMinor : choice.RewardMinor, choice.RewardXp, choice.HasLuck, lucky, SampleCrowd(choiceId));
            state.Answer = answer;
            state.AnsweredAt = now;
            _earned += answer.RewardMinor;
            _xp += answer.RewardXp;
            Notify();
            return true;
        }

        /// <summary>
        /// Sample shares for our own eyes (editor and development builds). A player without a connection plays the demo in
        /// a release build too, and must not be told about drivers nobody counted.
        /// </summary>
        static ClientRoadMomentCrowd SampleCrowd(string choiceId)
        {
            if (!UnityEngine.Application.isEditor && !UnityEngine.Debug.isDebugBuild)
                return default;
            switch (choiceId)
            {
                case "help":
                    return new ClientRoadMomentCrowd(71);
                case "tow":
                    return new ClientRoadMomentCrowd(29);
                case "change":
                    return new ClientRoadMomentCrowd(48);
                case "roadside":
                    return new ClientRoadMomentCrowd(52);
                case "take":
                case "tea":
                case "join":
                    return new ClientRoadMomentCrowd(64);
                case "squeeze":
                case "coffee":
                case "overtake":
                    return new ClientRoadMomentCrowd(36);
                case "shortcut":
                case "risk":
                case "haggle":
                    return new ClientRoadMomentCrowd(83);
                default:
                    return new ClientRoadMomentCrowd(17);
            }
        }

        public static void End()
        {
            if (!_active)
                return;
            _active = false;
            MapJobsDeparture.Forget();
            _earned = 0;
            _xp = 0;
            States.Clear();
            _selected = "";
            MapRoadEventsStore.ClearDemo();
            Notify();
        }

        public static void Select(string contractId)
        {
            _selected = contractId ?? "";
            if (Jobs.SelectedId != _selected)
                _selected = "";
        }

        public static void SetCategory(MapJobCategory category)
        {
            _category = category;
            if (!string.IsNullOrEmpty(_selected) && (!Jobs.TryGet(_selected, out var item) || !item.InCategory(category)))
                _selected = "";
        }

        public static MapJobsSnapshot Jobs
        {
            get
            {
                if (!_active)
                    return MapJobsSnapshot.Unconfigured();
                Tick();
                var items = new MapJobsItem[States.Count];
                for (var i = 0; i < States.Count; i++)
                    items[i] = States[i].Item();
                return new MapJobsSnapshot(MapJobsStatus.Ready, items, _selected, _category, true);
            }
        }

        public static MapRoadDeliverySnapshot Road
        {
            get
            {
                if (!_active)
                    return MapRoadDeliverySnapshot.Unconfigured();
                Tick();
                var items = new List<MapRoadDeliveryItem>();
                for (var i = 0; i < States.Count; i++)
                {
                    if (States[i].Started)
                        items.Add(States[i].Delivery(_clock()));
                }

                return MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, items.ToArray(), "", Done.ToArray());
            }
        }

        public static MapFleetSnapshot Fleet
        {
            get
            {
                var assets = new List<MapFleetAsset>
                {
                    Asset(TruckA, MapFleetKind.Truck), Asset(TruckB, MapFleetKind.Truck),
                    Asset(DriverA, MapFleetKind.Driver), Asset(DriverB, MapFleetKind.Driver)
                };
                var bought = MapShopDemo.Assets;
                for (var i = 0; i < bought.Count; i++)
                    assets.Add(Asset(bought[i].AssetId, bought[i].Kind, bought[i].Identity));
                return MapFleetSnapshot.Fixture(MapFleetStatus.Ready, assets.ToArray());
            }
        }

        public static MapRoadEventsSnapshot EventsSnapshot()
        {
            var late = RunningDeliveries(EventLateSnow);
            var events = new MapRoadEvent[Events.Length + (late.Length > 0 ? 1 : 0)];
            for (var i = 0; i < Events.Length; i++)
                events[i] = Event(Events[i], RunningDeliveries(Events[i].Id));
            if (late.Length > 0)
                events[Events.Length] = Event(LateSnow, late);

            return new MapRoadEventsSnapshot(MapRoadEventsStatus.Ready, events, true, true);
        }

        static MapRoadEvent Event(DemoEvent item, string[] deliveries)
        {
            return new MapRoadEvent(item.Id, item.Edge, item.Type, item.Minutes, EndsAt(item), deliveries.Length > 0, deliveries, item.PlaceKey, item.ExtraMs, item.Area);
        }

        static string EndsAt(DemoEvent item)
        {
            var lasts = TimeSpan.FromMinutes(item.LastsMinutes);
            var ends = _began + lasts;
            while (ends <= _clock())
                ends += lasts;
            return ends.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        }

        static string[] RunningDeliveries(string eventId)
        {
            var ids = new List<string>();
            for (var i = 0; i < States.Count; i++)
            {
                if (States[i].Started && !States[i].DelayApplied && States[i].EventId == eventId)
                    ids.Add(States[i].DeliveryId);
            }

            return ids.ToArray();
        }

        static MapFleetAsset Asset(string id, MapFleetKind kind, string identity = "")
        {
            var assignment = "";
            for (var i = 0; i < States.Count; i++)
            {
                if (States[i].Started && (States[i].Truck == id || States[i].Driver == id))
                    assignment = "demo_assignment_" + States[i].Job.Id;
            }

            var available = assignment.Length == 0;
            return new MapFleetAsset(
                id, kind, "", MapFleetAssetStatus.Operational, available, assignment, "", HomeCity, false, 0d, false, 0d,
                identity.Length > 0 ? identity : DemoPlate(id), identity.Length > 0 ? identity : DemoDriverName(id), PlateCountry);
        }

        /// <summary>Fictional demo plates in the backend's format (FLEET_CONTRACT "Plaka ve sürücü adı eki").</summary>
        public const string PlateA = "06 LC 01";
        public const string PlateB = "06 LC 02";

        /// <summary>The band of every demo plate; in a real game the server sends it.</summary>
        internal const string PlateCountry = "TR";
        /// <summary>Fictional demo driver names in the backend's format.</summary>
        public const string DriverNameA = "Murat K.";
        public const string DriverNameB = "Zeynep A.";

        static string DemoPlate(string id)
        {
            return id == TruckA ? PlateA : id == TruckB ? PlateB : "";
        }

        static string DemoDriverName(string id)
        {
            return id == DriverA ? DriverNameA : id == DriverB ? DriverNameB : "";
        }

        /// <summary>
        /// Plays the server's clock for the demo: applies an event delay once a running delivery has been on the road
        /// for <see cref="DelayAfterSeconds"/> and notices an arrival. Fires <see cref="Changed"/> only when something
        /// changed; allocates nothing otherwise. Returns true when it changed.
        /// </summary>
        public static bool Advance()
        {
            if (!_active)
                return false;
            var arrived = false;
            var now = _clock();
            for (var i = 0; i < States.Count; i++)
            {
                if (States[i].Started && !States[i].ArrivalSeen && now >= States[i].ArrivalAt)
                {
                    States[i].ArrivalSeen = true;
                    arrived = true;
                }
            }

            var changed = Tick() || arrived;
            if (changed)
                Notify();
            return changed;
        }

        static bool Tick()
        {
            var now = _clock();
            var changed = false;
            for (var i = 0; i < States.Count; i++)
            {
                var state = States[i];
                if (!state.Started || state.DelayApplied || state.EventId.Length == 0)
                    continue;
                if ((now - state.LegStarted).TotalSeconds < state.DelayAfter)
                    continue;
                state.DelayApplied = true;
                changed = true;
            }

            if (changed)
                MapRoadEventsStore.ApplyDemo(EventsSnapshot());
            return changed;
        }

        static DemoState Find(string contractId)
        {
            for (var i = 0; i < States.Count; i++)
            {
                if (States[i].Job.Id == contractId)
                    return States[i];
            }

            return null;
        }

        static DemoState FindDelivery(string deliveryId)
        {
            for (var i = 0; i < States.Count; i++)
            {
                if (States[i].Started && States[i].DeliveryId == deliveryId)
                    return States[i];
            }

            return null;
        }

        static bool AssetBusy(string id)
        {
            for (var i = 0; i < States.Count; i++)
            {
                if (States[i].Started && (States[i].Truck == id || States[i].Driver == id))
                    return true;
            }

            return false;
        }

        /// <summary>The demo server's eligibleAssets: every free truck and driver of the demo company, bought ones too.</summary>
        static MapJobCandidate[] Free()
        {
            var free = new List<MapJobCandidate>();
            var assets = Fleet.Assets;
            for (var i = 0; i < assets.Length; i++)
            {
                if (!AssetBusy(assets[i].AssetId))
                    free.Add(new MapJobCandidate(assets[i].AssetId, assets[i].Kind));
            }

            return free.ToArray();
        }

        static string Iso(DateTime utc)
        {
            return utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        static MapDeliverySettlement Settlement(DemoJob job, DemoRoute route)
        {
            return new MapDeliverySettlement(
                job.Gross, route.Fuel, route.Driver, route.Maintenance, route.Toll, route.Total, route.Net, Currency, Scale,
                0, "", route.PremiumBps, route.Premium);
        }

        static MapRouteOption Option(DemoJob job, DemoRoute route, bool reroute, DateTime now)
        {
            var events = ActiveEventIds(route);
            return new MapRouteOption(
                route.Id,
                route.Kind,
                new MapRouteRef(route.Nodes, route.Edges),
                route.Km,
                route.MotorwayKm,
                route.Pass,
                route.DriveMinutes,
                reroute ? -1 : route.DurationMs,
                route.Xp,
                Settlement(job, route),
                reroute ? new string[0] : events,
                reroute ? route.Nodes[0] : "",
                reroute ? Iso(now.AddMilliseconds(route.DurationMs)) : "",
                reroute ? null : OptionEvents(events));
        }

        /// <summary>The demo's activeEvents: each event's ms as the backend would send it (ROUTE_CHOICE_CONTRACT "Görev 8 eki").</summary>
        static ClientOptionEvent[] OptionEvents(string[] ids)
        {
            var events = new ClientOptionEvent[ids.Length];
            for (var i = 0; i < ids.Length; i++)
            {
                var extraMs = ClientRouteDelay.NoExtraMs;
                for (var j = 0; j < Events.Length; j++)
                {
                    if (Events[j].Id == ids[i])
                        extraMs = Events[j].ExtraMs;
                }

                events[i] = new ClientOptionEvent(ids[i], extraMs);
            }

            return events;
        }

        sealed class DemoSource : IMapDispatchSource
        {
            public bool IsDemo => true;

            public void Accept(string contractId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                LastIntent = "acceptContract:" + contractId + ":" + routeId;
                var state = Find(contractId);
                if (state == null || state.Accepted)
                {
                    done(MapDispatchResult.Failure("CONTRACT_NOT_OFFERED"));
                    return;
                }

                if (!state.TryRoute(routeId, out var route))
                {
                    done(MapDispatchResult.Failure("ROUTE_NOT_AVAILABLE"));
                    return;
                }

                // The server's rule: at least one free truck, then one free driver.
                if (Array.FindIndex(Free(), asset => asset.Kind == MapFleetKind.Truck) < 0)
                {
                    done(MapDispatchResult.Failure("NO_AVAILABLE_TRUCK"));
                    return;
                }

                if (Array.FindIndex(Free(), asset => asset.Kind == MapFleetKind.Driver) < 0)
                {
                    done(MapDispatchResult.Failure("NO_AVAILABLE_DRIVER"));
                    return;
                }

                state.Accepted = true;
                state.Route = route;
                _category = MapJobCategory.Active;
                Notify();
                done(MapDispatchResult.Success());
            }

            public void Start(string contractId, string truckId, string driverId, string trailerId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                LastIntent = "startDelivery:" + contractId + ":" + routeId;
                var state = Find(contractId);
                if (state == null || !state.Accepted || state.Started || state.Claimed)
                {
                    done(MapDispatchResult.Failure("CONTRACT_NOT_ACCEPTED"));
                    return;
                }

                if (!string.IsNullOrEmpty(routeId) && !state.TryRoute(routeId, out _))
                {
                    done(MapDispatchResult.Failure("ROUTE_NOT_AVAILABLE"));
                    return;
                }

                var fleet = Fleet;
                if (!fleet.TryGet(truckId, out var truck) || truck.Kind != MapFleetKind.Truck
                    || !fleet.TryGet(driverId, out var driver) || driver.Kind != MapFleetKind.Driver)
                {
                    done(MapDispatchResult.Failure("CONTRACT_INELIGIBLE"));
                    return;
                }

                if (AssetBusy(truckId) || AssetBusy(driverId))
                {
                    done(MapDispatchResult.Failure("EQUIPMENT_BUSY"));
                    return;
                }

                if (!string.IsNullOrEmpty(routeId))
                    state.TryRoute(routeId, out state.Route);
                state.Started = true;
                state.Truck = truckId;
                state.Driver = driverId;
                state.DeliveryId = "demo_route_delivery_" + (++_serial).ToString(CultureInfo.InvariantCulture);
                state.LegStarted = _clock();
                state.DelayApplied = false;
                state.ArrivalSeen = false;
                state.Reroutes = 0;
                state.DepartedAt = state.LegStarted;
                state.Answer = default;
                state.MomentTurn = MomentTurnForTests >= 0 ? MomentTurnForTests : (_serial - 1) % 2;
                MapRoadEventsStore.ApplyDemo(EventsSnapshot());
                Notify();
                done(MapDispatchResult.Success());
            }

            public void Reroute(string deliveryId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                LastIntent = "rerouteDelivery:" + deliveryId + ":" + routeId;
                var state = FindDelivery(deliveryId);
                if (state == null)
                {
                    done(MapDispatchResult.Failure("DELIVERY_STATE_INVALID"));
                    return;
                }

                if (state.Reroutes >= MaxReroutes)
                {
                    done(MapDispatchResult.Failure("REROUTE_LIMIT_REACHED"));
                    return;
                }

                if (!state.TryRoute(routeId, out var route) || route.Id == state.Route.Id)
                {
                    done(MapDispatchResult.Failure("ROUTE_NOT_AVAILABLE"));
                    return;
                }

                state.Route = route;
                state.Reroutes++;
                state.LegStarted = _clock();
                state.DelayApplied = false;
                MapRoadEventsStore.ApplyDemo(EventsSnapshot());
                Notify();
                done(MapDispatchResult.Success());
            }
        }

        sealed class DemoState
        {
            public readonly DemoJob Job;
            public bool Accepted;
            public bool Started;
            public bool Claimed;
            public DemoRoute Route;
            public string Truck = "";
            public string Driver = "";
            public string DeliveryId = "";
            public DateTime LegStarted;
            public bool DelayApplied;
            public bool ArrivalSeen;
            public int Reroutes;
            public DateTime DepartedAt;
            public ClientRoadMomentAnswer Answer;
            public int MomentTurn;
            public DateTime AnsweredAt;

            public DateTime ArrivalAt => ArrivalTime();

            /// <summary>The event that will delay (or delayed) this truck: the route's own, else the late snow on its way.</summary>
            public string EventId => Route.EventId.Length > 0 ? Route.EventId
                : Array.IndexOf(Route.Edges, LateSnow.Edge) >= 0 ? LateSnow.Id : "";

            /// <summary>Seconds into the leg when the delay applies: the late snow as its edge is entered.</summary>
            public double DelayAfter => EventId == EventLateSnow ? EnterMs / 1000d : DelayAfterSeconds;

            /// <summary>Ms into the leg when the truck enters the event's edge, on the demo's even node times.</summary>
            double EnterMs => Route.DurationMs * (double)Math.Max(0, Array.IndexOf(Route.Edges, EventEdge(EventId))) / Route.Edges.Length;

            public DemoState(DemoJob job)
            {
                Job = job;
                Route = job.Routes[0];
            }

            public bool TryRoute(string routeId, out DemoRoute route)
            {
                for (var i = 0; i < Job.Routes.Length; i++)
                {
                    if (Job.Routes[i].Id == routeId)
                    {
                        route = Job.Routes[i];
                        return true;
                    }
                }

                route = default;
                return false;
            }

            public MapJobsItem Item()
            {
                var now = _clock();
                var options = new MapRouteOption[Job.Routes.Length];
                for (var i = 0; i < options.Length; i++)
                    options[i] = Option(Job, Job.Routes[i], false, now);
                var status = Claimed ? MapJobContractStatus.Completed : Started ? MapJobContractStatus.InProgress : Accepted ? MapJobContractStatus.Accepted : MapJobContractStatus.Offered;
                var candidates = new[]
                {
                    new MapJobCandidate(Truck.Length > 0 ? Truck : FreeTruck(), MapFleetKind.Truck),
                    new MapJobCandidate(Driver.Length > 0 ? Driver : FreeDriver(), MapFleetKind.Driver)
                };
                return new MapJobsItem(
                    Job.Id,
                    status,
                    false,
                    Job.Origin,
                    Job.Destination,
                    Job.Cargo,
                    Job.Quantity,
                    MapCargoCopy.Kilograms,
                    Job.Gross,
                    Currency,
                    Scale,
                    Started || Claimed ? DeliveryId : "",
                    Claimed ? MapJobDeliveryStatus.Completed : Started ? MapJobDeliveryStatus.Active : MapJobDeliveryStatus.None,
                    Started ? Arrival(now) : "",
                    Started ? Truck : "",
                    "",
                    "",
                    "",
                    "",
                    candidates,
                    true,
                    Job.Cold,
                    Job.Routes[0].Km,
                    new MapRouteRef(Job.Routes[0].Nodes, Job.Routes[0].Edges),
                    options,
                    Accepted ? Route.Id : "",
                    Started || Claimed ? new MapJobCandidate[0] : Free());
            }

            public MapRoadDeliveryItem Delivery(DateTime now)
            {
                var arrival = ArrivalTime();
                var ready = now >= arrival;
                var count = Route.Nodes.Length;
                var times = new string[count];
                for (var i = 0; i < count; i++)
                {
                    times[i] = Iso(NodeTime(i));
                }

                var eventId = EventId;
                TryEvent(eventId, out var road);
                var delays = DelayApplied && eventId.Length > 0
                    ? new[] { new MapRouteDelay(road.Id, road.Edge, road.Type, road.Minutes, road.ExtraMs, road.PlaceKey) }
                    : new MapRouteDelay[0];
                var ahead = !DelayApplied && eventId.Length > 0 ? new[] { eventId } : new string[0];
                // What the server would send as upcomingEvent: only the late snow is far enough ahead to be named.
                var enterAt = LegStarted.AddMilliseconds(EnterMs);
                var upcoming = !DelayApplied && eventId == EventLateSnow && now < enterAt
                    ? new MapUpcomingEvent(road.Id, road.Edge, road.PlaceKey, (long)(enterAt - now).TotalMilliseconds, MaxReroutes - Reroutes, road.ExtraMs, enterAt)
                    : default;
                var reroutes = new List<MapRouteOption>();
                if (Reroutes < MaxReroutes && !ready)
                {
                    for (var i = 0; i < Job.Routes.Length; i++)
                    {
                        if (Job.Routes[i].Id != Route.Id)
                            reroutes.Add(Option(Job, Job.Routes[i], true, now));
                    }
                }

                var plan = new MapDeliveryPlan(Reroutes, MaxReroutes, 0, times, delays, ahead, reroutes.ToArray(), Route.Kind);
                return new MapRoadDeliveryItem(
                    DeliveryId,
                    Job.Id,
                    MapRoadLifecycle.Active,
                    Job.Origin,
                    Job.Destination,
                    Truck,
                    Iso(arrival),
                    ready,
                    Route.Km,
                    new MapRouteRef(Route.Nodes, Route.Edges),
                    plan,
                    Route.Id,
                    Iso(LegStarted),
                    Driver,
                    upcoming,
                    Settlement(Job, Route),
                    Job.Cold,
                    Moment());
            }

            /// <summary>This trip's road moment: open from a fifth of the way until its last road; null when it has none.</summary>
            public ClientRoadMoment Moment()
            {
                var index = Array.FindIndex(Moments, item => item.Job == Job.Id);
                if (index < 0)
                    return null;
                if (MomentTurn == 1)
                    index = Array.FindLastIndex(Moments, item => item.Job == Job.Id);
                var found = Moments[index];
                var opens = DepartedAt.AddMilliseconds(Job.Routes[0].DurationMs * MomentOpensShare);
                if (Answer.Present)
                    return new ClientRoadMoment(found.Type, opens, opens, Currency, Scale, found.City, null, Answer);
                var nodes = Route.Nodes.Length;
                var closes = NodeTime(nodes - 2);
                return closes <= opens ? null : new ClientRoadMoment(found.Type, opens, closes, Currency, Scale, found.City, found.Choices);
            }

            /// <summary>When the truck passes a node: even shares of the leg; what an answer costs or saves falls on the road after it.</summary>
            DateTime NodeTime(int index)
            {
                var plain = ArrivalTime().AddMilliseconds(-MomentMs);
                var share = Route.Nodes.Length > 1 ? (double)index / (Route.Nodes.Length - 1) : 1d;
                var at = LegStarted.AddMilliseconds((plain - LegStarted).TotalMilliseconds * share);
                return at > AnsweredAt ? at.AddMilliseconds(MomentMs) : at;
            }

            /// <summary>What the answer changed on this leg; an answer before a reroute is in the new leg's start already.</summary>
            long MomentMs => Answer.Present && AnsweredAt >= LegStarted ? Answer.ExtraMs : 0;

            string Arrival(DateTime now)
            {
                return Iso(ArrivalTime());
            }

            DateTime ArrivalTime()
            {
                var arrival = LegStarted.AddMilliseconds(Route.DurationMs + MomentMs);
                return DelayApplied && EventId.Length > 0 ? arrival.AddMilliseconds(EventMs(EventId)) : arrival;
            }

            static string FreeTruck()
            {
                return AssetBusy(TruckA) ? TruckB : TruckA;
            }

            static string FreeDriver()
            {
                return AssetBusy(DriverA) ? DriverB : DriverA;
            }
        }

        static bool TryEvent(string id, out DemoEvent found)
        {
            found = LateSnow;
            if (id == LateSnow.Id)
                return true;
            for (var i = 0; i < Events.Length; i++)
            {
                if (Events[i].Id == id)
                {
                    found = Events[i];
                    return true;
                }
            }

            return false;
        }

        static string EventEdge(string id)
        {
            return TryEvent(id, out var found) ? found.Edge : "";
        }

        /// <summary>
        /// The demo events on the route's edges, as the server's <c>activeEventIds</c> lists them (the route's own
        /// delaying event first): Ankara → Kayseri's fastest route has the road works and the clear road.
        /// </summary>
        static string[] ActiveEventIds(DemoRoute route)
        {
            var ids = new List<string>();
            if (route.EventId.Length > 0)
                ids.Add(route.EventId);
            for (var i = 0; i < Events.Length; i++)
            {
                if (Array.IndexOf(route.Edges, Events[i].Edge) >= 0 && !ids.Contains(Events[i].Id))
                    ids.Add(Events[i].Id);
            }

            return ids.ToArray();
        }

        static long EventMs(string id)
        {
            return TryEvent(id, out var found) ? found.ExtraMs : 0;
        }

        readonly struct DemoRoute
        {
            public DemoRoute(
                string id, MapRouteKind kind, string[] nodes, string[] edges, int km, int motorwayKm, bool pass, int driveMinutes,
                long durationMs, int xp, string fuel, string driver, string maintenance, string toll, string total, string net, string eventId,
                int premiumBps = 0, string premium = "")
            {
                Id = id;
                Kind = kind;
                Nodes = nodes;
                Edges = edges;
                Km = km;
                MotorwayKm = motorwayKm;
                Pass = pass;
                DriveMinutes = driveMinutes;
                DurationMs = durationMs;
                Xp = xp;
                Fuel = fuel;
                Driver = driver;
                Maintenance = maintenance;
                Toll = toll;
                Total = total;
                Net = net;
                EventId = eventId ?? "";
                PremiumBps = premiumBps;
                Premium = premium ?? "";
            }

            public string Id { get; }
            public MapRouteKind Kind { get; }
            public string[] Nodes { get; }
            public string[] Edges { get; }
            public int Km { get; }
            public int MotorwayKm { get; }
            public bool Pass { get; }
            public int DriveMinutes { get; }
            public long DurationMs { get; }
            public int Xp { get; }
            public string Fuel { get; }
            public string Driver { get; }
            public string Maintenance { get; }
            public string Toll { get; }
            public string Total { get; }
            public string Net { get; }
            public string EventId { get; }

            /// <summary>İ6 speed premium share and amount (constants, already inside <see cref="Net"/>); 0 and empty when none.</summary>
            public int PremiumBps { get; }
            public string Premium { get; }
        }

        readonly struct DemoMoment
        {
            public DemoMoment(string job, ClientRoadMomentType type, string city, params ClientRoadMomentChoice[] choices)
            {
                Job = job;
                Type = type;
                City = city;
                Choices = choices;
            }

            public string Job { get; }
            public ClientRoadMomentType Type { get; }
            public string City { get; }
            public ClientRoadMomentChoice[] Choices { get; }
        }

        readonly struct DemoJob
        {
            public DemoJob(string id, string origin, string destination, string cargo, string quantity, string gross, bool cold, DemoRoute[] routes)
            {
                Id = id;
                Origin = origin;
                Destination = destination;
                Cargo = cargo;
                Quantity = quantity;
                Gross = gross;
                Cold = cold;
                Routes = routes;
            }

            public string Id { get; }
            public string Origin { get; }
            public string Destination { get; }

            /// <summary>The backend cargo id the demo job shows (FB12: varied cargo, display only).</summary>
            public string Cargo { get; }

            /// <summary>Whole kilograms, as the backend sends a quantity.</summary>
            public string Quantity { get; }
            public string Gross { get; }
            public bool Cold { get; }
            public DemoRoute[] Routes { get; }
        }

        readonly struct DemoEvent
        {
            public DemoEvent(string id, string edge, MapRoadEventType type, int minutes, long extraMs, int lastsMinutes, string placeKey = "", string area = "")
            {
                LastsMinutes = lastsMinutes;
                Area = area ?? "";
                Id = id;
                Edge = edge;
                Type = type;
                Minutes = minutes;
                ExtraMs = extraMs;
                PlaceKey = placeKey ?? "";
            }

            public string Id { get; }
            public string Edge { get; }
            public MapRoadEventType Type { get; }
            public int Minutes { get; }
            public long ExtraMs { get; }

            /// <summary>Minutes from the demo's start to its end; a demo left open longer sees it come again.</summary>
            public int LastsMinutes { get; }

            /// <summary>The province a weather lies over; empty for an event of one road.</summary>
            public string Area { get; }

            /// <summary>The place key the backend sends for the edge (İ10 ROAD_PLACE_KEYS); empty for an unnamed edge.</summary>
            public string PlaceKey { get; }
        }
    }
}
