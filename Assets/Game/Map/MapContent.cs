namespace LogistiCore.Map
{
    public static class MapContent
    {
        public const string Table = "Map";

        public const string Title = "map.title";
        public const string ViewWorld = "map.view.world";
        public const string ViewTurkey = "map.view.turkey";
        public const string ViewEurope = "map.view.europe";
        public const string ViewAsia = "map.view.asia";
        public const string ViewAfrica = "map.view.africa";
        public const string ViewNorthAmerica = "map.view.north_america";
        public const string ViewSouthAmerica = "map.view.south_america";
        public const string ViewOceania = "map.view.oceania";
        public const string FocusWorld = "map.action.focus_world";
        public const string FocusTurkey = "map.action.focus_turkey";
        public const string ZoomIn = "map.action.zoom_in";
        public const string ZoomOut = "map.action.zoom_out";
        public const string Restore = "map.action.restore";
        public const string Collapse = "map.action.collapse";
        public const string Expand = "map.action.expand";
        public const string Close = "map.action.close";
        public const string ModuleUnavailable = "map.context.unavailable";
        public const string InspectorTitle = "map.inspector.title";
        public const string InspectorScope = "map.inspector.scope";
        public const string InspectorCity = "map.inspector.city";
        public const string InspectorCoordinates = "map.inspector.coordinates";
        public const string SelectCity = "map.inspector.select_city";
        public const string SummaryUnconnected = "map.summary.unconnected";
        public const string ModeSoon = "map.mode.soon";
        public const string SoonBody = "map.soon.body";
        public const string ModeFleet = "map.mode.fleet";
        public const string ModeJobs = "map.mode.jobs";
        public const string ModeWarehouses = "map.mode.warehouses";
        public const string ModeMarket = "map.mode.market";
        public const string ModeRoad = "map.mode.road";
        public const string ModeRail = "map.mode.rail";
        public const string ModeSea = "map.mode.sea";
        public const string ModeAir = "map.mode.air";
        public const string RailMap = "map.rail.map";
        public const string RailFleet = "map.rail.fleet";
        public const string RailJobs = "map.rail.jobs";
        public const string RailWarehouses = "map.rail.warehouses";
        public const string RailMarket = "map.rail.market";
        public const string RailRoad = "map.rail.road";
        public const string RailRail = "map.rail.rail";
        public const string RailSea = "map.rail.sea";
        public const string RailAir = "map.rail.air";
        public const string TransportTitle = "map.transport.title";
        public const string WaterBlackSea = "map.water.black_sea";
        public const string WaterAegean = "map.water.aegean_sea";
        public const string WaterMediterranean = "map.water.mediterranean_sea";
        public const string WaterMarmara = "map.water.marmara_sea";
        public const string WaterCaspian = "map.water.caspian_sea";
        public const string WaterAdriatic = "map.water.adriatic_sea";
        public const string WaterRedSea = "map.water.red_sea";
        public const string WaterNorthSea = "map.water.north_sea";
        public const string WaterBaltic = "map.water.baltic_sea";
        public const string WaterArabian = "map.water.arabian_sea";
        public const string WaterSouthChina = "map.water.south_china_sea";
        public const string WaterJapan = "map.water.japan_sea";
        public const string WaterCaribbean = "map.water.caribbean_sea";
        public const string WaterBering = "map.water.bering_sea";
        public const string WaterCoral = "map.water.coral_sea";
        public const string WaterTasman = "map.water.tasman_sea";
        public const string OceanAtlantic = "map.ocean.atlantic";
        public const string OceanPacific = "map.ocean.pacific";
        public const string OceanIndian = "map.ocean.indian";
        public const string OceanArctic = "map.ocean.arctic";
        public const string OceanSouthern = "map.ocean.southern";

        /// <summary>Short tag on a locked region (Europe in v2.0): "Coming soon" / "Yakında" / "Demnächst".</summary>
        public const string LockedSoon = "map.locked.soon";

        /// <summary>The short lock tag on a locked region menu row (owner, 21 Dec): "Soon" / "Yakında" / "Bald".</summary>
        public const string LockedSoonShort = "map.locked.soon_short";

        /// <summary>The short notice when a locked region is tapped in the menu: "Opening soon" / "Yakında açılacak" / "Bald verfügbar".</summary>
        public const string LockedOpensSoon = "map.locked.opens_soon";

        /// <summary>A quiet map label over a locked region's land, with its menu name: "{0} · Soon" / "{0} · Yakında" / "{0} · Bald".</summary>
        public const string LockedRegionSoon = "map.locked.region_soon";

        // İ10 (ROUTE_CHOICE_CONTRACT "İ10 eki"): road place names. The backend sends the key on a road event and on a delay
        // (ROAD_PLACE_KEYS in backend/functions/src/roadPlaceNames.ts); an edge without a key is named from its end cities.
        public const string PlaceBoluDagi = "place.tr.bolu_dagi";
        public const string PlaceIlgaz = "place.tr.ilgaz";
        public const string PlaceAlacabel = "place.tr.alacabel";
        public const string PlaceSertavul = "place.tr.sertavul";
        public const string PlaceGulek = "place.tr.gulek";
        public const string PlaceSahara = "place.tr.sahara";
        public const string PlaceTahir = "place.tr.tahir";
        public const string PlaceZigana = "place.tr.zigana";
        public const string PlaceKop = "place.tr.kop";
        public const string PlaceSipikor = "place.tr.sipikor";
        public const string PlaceEgribel = "place.tr.egribel";
        public const string PlaceGuzeldere = "place.tr.guzeldere";
        public const string PlaceIstanbulBridges = "place.tr.istanbul_bridges";

        /// <summary>
        /// Rows of the bottom-left transport menu, top to bottom: Road, Rail, Sea, Air.
        /// </summary>
        public static readonly string[] TransportModes =
        {
            RailRoad,
            RailRail,
            RailSea,
            RailAir
        };

        public static readonly string[] FutureModes =
        {
            ModeFleet,
            ModeJobs,
            ModeWarehouses,
            ModeMarket,
            ModeRoad,
            ModeRail,
            ModeSea,
            ModeAir
        };

        public static readonly string[] RailLabels =
        {
            RailMap,
            RailFleet,
            RailJobs,
            RailWarehouses,
            RailMarket,
            RailRoad,
            RailRail,
            RailSea,
            RailAir
        };

        public static readonly string[] RegionViews =
        {
            ViewWorld,
            ViewTurkey,
            ViewEurope,
            ViewAsia,
            ViewAfrica,
            ViewNorthAmerica,
            ViewSouthAmerica,
            ViewOceania
        };

        /// <summary>Every Map table key: the UI wording below, then one <c>cities.&lt;id&gt;</c> per catalog city.</summary>
        public static readonly string[] Keys = WithCityKeys(new[]
        {
            Title,
            ViewWorld,
            ViewTurkey,
            ViewEurope,
            ViewAsia,
            ViewAfrica,
            ViewNorthAmerica,
            ViewSouthAmerica,
            ViewOceania,
            FocusWorld,
            FocusTurkey,
            ZoomIn,
            ZoomOut,
            Restore,
            Collapse,
            Expand,
            Close,
            ModuleUnavailable,
            InspectorTitle,
            InspectorScope,
            InspectorCity,
            InspectorCoordinates,
            SelectCity,
            SummaryUnconnected,
            ModeSoon,
            SoonBody,
            ModeFleet,
            ModeJobs,
            ModeWarehouses,
            ModeMarket,
            ModeRoad,
            ModeRail,
            ModeSea,
            ModeAir,
            RailMap,
            RailFleet,
            RailJobs,
            RailWarehouses,
            RailMarket,
            RailRoad,
            RailRail,
            RailSea,
            RailAir,
            TransportTitle,
            LockedSoon,
            LockedSoonShort,
            LockedOpensSoon,
            LockedRegionSoon,
            WaterBlackSea,
            WaterAegean,
            WaterMediterranean,
            WaterMarmara,
            WaterCaspian,
            WaterAdriatic,
            WaterRedSea,
            WaterNorthSea,
            WaterBaltic,
            WaterArabian,
            WaterSouthChina,
            WaterJapan,
            WaterCaribbean,
            WaterBering,
            WaterCoral,
            WaterTasman,
            OceanAtlantic,
            OceanPacific,
            OceanIndian,
            OceanArctic,
            OceanSouthern,
            PlaceBoluDagi,
            PlaceIlgaz,
            PlaceAlacabel,
            PlaceSertavul,
            PlaceGulek,
            PlaceSahara,
            PlaceTahir,
            PlaceZigana,
            PlaceKop,
            PlaceSipikor,
            PlaceEgribel,
            PlaceGuzeldere,
            PlaceIstanbulBridges
        });

        /// <summary>Road place names (İ10), the keys the backend may send as <c>placeKey</c>.</summary>
        public static readonly string[] PlaceKeys =
        {
            PlaceBoluDagi,
            PlaceIlgaz,
            PlaceAlacabel,
            PlaceSertavul,
            PlaceGulek,
            PlaceSahara,
            PlaceTahir,
            PlaceZigana,
            PlaceKop,
            PlaceSipikor,
            PlaceEgribel,
            PlaceGuzeldere,
            PlaceIstanbulBridges
        };

        public static readonly string[] WaterKeys =
        {
            WaterBlackSea,
            WaterAegean,
            WaterMediterranean,
            WaterMarmara,
            WaterCaspian,
            WaterAdriatic,
            WaterRedSea,
            WaterNorthSea,
            WaterBaltic,
            WaterArabian,
            WaterSouthChina,
            WaterJapan,
            WaterCaribbean,
            WaterBering,
            WaterCoral,
            WaterTasman,
            OceanAtlantic,
            OceanPacific,
            OceanIndian,
            OceanArctic,
            OceanSouthern
        };

        /// <summary>
        /// The Map table key of a city's name. An old id (<c>ankara</c>) maps to the İ2 id's key
        /// (<c>cities.tr-06-ankara</c>); the names themselves are seeded from the city catalog.
        /// </summary>
        public static string CityKey(string cityId)
        {
            return "cities." + MapCities.Canonical(cityId);
        }

        static string[] WithCityKeys(string[] wording)
        {
            var cities = MapCities.All;
            var keys = new string[wording.Length + cities.Length];
            for (var i = 0; i < wording.Length; i++)
                keys[i] = wording[i];
            for (var i = 0; i < cities.Length; i++)
                keys[wording.Length + i] = "cities." + cities[i].Id;
            return keys;
        }
    }
}
