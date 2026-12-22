namespace LogistiCore.Map
{
    /// <summary>
    /// Curated in-water label anchors. Coordinates are WGS84 points chosen inside
    /// open water, not polygon centroids. Sources: IHO Limits of Oceans and Seas
    /// (3rd ed., 1953) for names and basins; Natural Earth 50m country rings
    /// (the map's own <c>Source/ne_50m_admin_0_countries.geojson</c>) for avoiding land.
    /// <para>
    /// Seas around Türkiye (owner decision, 13 Dec): every sea has a name. The big seas (Black Sea,
    /// Mediterranean) carry <see cref="Place"/> lanes: lines through open water along the sea's length. The
    /// name sits in the middle of the lane's visible part, wide and letter-spaced, not on the coast; the first
    /// lane runs through the middle of the sea and the others are its alternatives. The Aegean (medium) and the
    /// Sea of Marmara (small) carry spots: open water between the islands, in order of preference. Every lane
    /// and spot was checked against the Natural Earth rings at 0.05° steps.
    /// </para>
    /// </summary>
    public static class MapWaterCatalog
    {
        public const uint ScopeWorld = 1u << (int)MapScope.World;
        public const uint ScopeTurkey = 1u << (int)MapScope.Turkey;
        public const uint ScopeEurope = 1u << (int)MapScope.Europe;
        public const uint ScopeAsia = 1u << (int)MapScope.Asia;
        public const uint ScopeAfrica = 1u << (int)MapScope.Africa;
        public const uint ScopeNorthAmerica = 1u << (int)MapScope.NorthAmerica;
        public const uint ScopeSouthAmerica = 1u << (int)MapScope.SouthAmerica;
        public const uint ScopeOceania = 1u << (int)MapScope.Oceania;
        public const uint ScopeAll = 0xFFu;
        public const int MaxPlaces = 4;

        /// <summary>Type size class: big seas are wide and tracked, Marmara is the smallest.</summary>
        public enum WaterSize : byte
        {
            Regular = 0,
            Big = 1,
            Medium = 2,
            Small = 3
        }

        /// <summary>
        /// One placement for a name: a lane (two different ends) or a spot (both ends the same point).
        /// </summary>
        public readonly struct Place
        {
            public readonly float FromLongitude;
            public readonly float FromLatitude;
            public readonly float ToLongitude;
            public readonly float ToLatitude;

            public Place(float fromLongitude, float fromLatitude, float toLongitude, float toLatitude)
            {
                FromLongitude = fromLongitude;
                FromLatitude = fromLatitude;
                ToLongitude = toLongitude;
                ToLatitude = toLatitude;
            }

            public bool IsLane => FromLongitude != ToLongitude || FromLatitude != ToLatitude;
            public float MidLongitude => (FromLongitude + ToLongitude) * 0.5f;
            public float MidLatitude => (FromLatitude + ToLatitude) * 0.5f;
        }

        public readonly struct Entry
        {
            public readonly string Id;
            public readonly string Key;
            public readonly float Longitude;
            public readonly float Latitude;
            public readonly float MinZoom;
            public readonly float MaxZoom;
            public readonly int Rank;
            public readonly uint Scopes;
            public readonly WaterSize Size;

            /// <summary>
            /// Placements in order of preference; never empty. Entries without lanes or spots of their own get
            /// one spot at (<see cref="Longitude"/>, <see cref="Latitude"/>).
            /// </summary>
            public readonly Place[] Places;

            public Entry(
                string id,
                string key,
                float longitude,
                float latitude,
                float minZoom,
                float maxZoom,
                int rank,
                uint scopes,
                WaterSize size = WaterSize.Regular,
                Place[] places = null)
            {
                Id = id;
                Key = key;
                Longitude = longitude;
                Latitude = latitude;
                MinZoom = minZoom;
                MaxZoom = maxZoom;
                Rank = rank;
                Scopes = scopes;
                Size = size;
                Places = places != null && places.Length > 0
                    ? places
                    : new[] { new Place(longitude, latitude, longitude, latitude) };
            }

            public bool HasLanes => Places.Length > 0 && Places[0].IsLane;
        }

        public static readonly Entry[] All =
        {
            Ocean("atlantic", MapContent.OceanAtlantic, -32f, 8f, 1.35f, 5.8f, 0),
            Ocean("pacific", MapContent.OceanPacific, -150f, 0f, 1.35f, 5.8f, 0),
            Ocean("indian", MapContent.OceanIndian, 80f, -20f, 1.35f, 5.8f, 0),
            Ocean("arctic", MapContent.OceanArctic, 0f, 80f, 1.35f, 4.6f, 0),
            Ocean("southern", MapContent.OceanSouthern, 20f, -55f, 1.35f, 4.8f, 0),
            // Big sea (owner decision 13 Dec): lanes through open water; the first runs south of Crete and Cyprus
            // along the sea's length (12.0E-35.2E), the others are the eastern basin nearer the Türkiye frame.
            Big("mediterranean_sea", MapContent.WaterMediterranean, 2.45f, 11.2f, 1,
                ScopeTurkey | ScopeEurope | ScopeAsia | ScopeAfrica,
                Lane(12.0f, 34.3f, 35.2f, 34.3f),
                Lane(26.6f, 35.0f, 32.0f, 35.0f),
                Lane(27.9f, 35.75f, 34.4f, 35.75f)),
            Sea("caribbean_sea", MapContent.WaterCaribbean, -75f, 15f, 2.55f, 8.5f, 1,
                ScopeNorthAmerica | ScopeSouthAmerica),
            Sea("south_china_sea", MapContent.WaterSouthChina, 114f, 12f, 2.55f, 8.5f, 1,
                ScopeAsia | ScopeOceania),
            Sea("arabian_sea", MapContent.WaterArabian, 65f, 16f, 2.55f, 8.5f, 1,
                ScopeAsia | ScopeAfrica),
            // Big sea (owner decision 13 Dec, replaces the 39.5E coastal anchor north of Trabzon and Rize): the name
            // sits in the middle of the sea between Crimea and Sinop; the other lanes are the southern and
            // northern halves of the basin. The last lane (owner, 21 Dec) is for the opening view: the play area
            // stops the map at 44N, so the other three lie under the top chips there. It runs through the open
            // water of the eastern basin (42.1N, 36.6E-40.8E), north of Samsun-Rize and east of Sinop, about 1°
            // off the coast, and is tried only after the others.
            Big("black_sea", MapContent.WaterBlackSea, 2.9f, 11.2f, 1,
                ScopeTurkey | ScopeEurope | ScopeAsia,
                Lane(28.4f, 43.2f, 40.0f, 43.2f),
                Lane(28.4f, 42.45f, 41.2f, 42.45f),
                Lane(29.0f, 43.95f, 38.9f, 43.95f),
                Lane(36.6f, 42.1f, 40.8f, 42.1f)),
            // Medium: the Icarian Sea between Ikaria, Patmos and Naxos first (clear of the coast plates and the
            // transport button on every phone), then the open water between Skyros, Chios and Andros, the south
            // Aegean, and the old spot between Kos and Astypalaia.
            Spots("aegean_sea", MapContent.WaterAegean, 4.2f, 11.2f, 2, ScopeTurkey | ScopeEurope, WaterSize.Medium,
                Spot(26.2f, 37.15f),
                Spot(25.1f, 38.5f),
                Spot(25.5f, 36.05f),
                Spot(26.55f, 36.82f)),
            Sea("north_sea", MapContent.WaterNorthSea, 2.9f, 56.5f, 2.55f, 8.8f, 2, ScopeEurope),
            Sea("baltic_sea", MapContent.WaterBaltic, 20f, 59f, 2.55f, 8.8f, 2, ScopeEurope),
            Sea("caspian_sea", MapContent.WaterCaspian, 50.5f, 41.8f, 3.2f, 9.5f, 2,
                ScopeTurkey | ScopeAsia | ScopeEurope),
            Sea("adriatic_sea", MapContent.WaterAdriatic, 17f, 42.7f, 2.55f, 8.8f, 2, ScopeEurope),
            Sea("red_sea", MapContent.WaterRedSea, 38f, 22f, 3.0f, 8.8f, 2,
                ScopeAfrica | ScopeAsia | ScopeTurkey),
            Sea("japan_sea", MapContent.WaterJapan, 135.5f, 40f, 2.9f, 8.5f, 2, ScopeAsia),
            Sea("bering_sea", MapContent.WaterBering, -178f, 57f, 2.9f, 8.4f, 2,
                ScopeNorthAmerica | ScopeAsia),
            Sea("coral_sea", MapContent.WaterCoral, 152f, -16f, 2.9f, 8.5f, 2, ScopeOceania),
            Sea("tasman_sea", MapContent.WaterTasman, 157f, -38f, 2.9f, 8.5f, 2, ScopeOceania),
            // Small: only past the Türkiye frame (zoom 6.72; the frame is 6.2-6.5). The middle of the sea first; the
            // last spot, west of Marmara Island and south of the Thracian coast, stays clear of the Istanbul, Yalova
            // and Bursa plates on a small phone (844x390) at the closest zoom.
            Spots("marmara_sea", MapContent.WaterMarmara, 6.72f, 12.5f, 3, ScopeTurkey, WaterSize.Small,
                Spot(28.2f, 40.74f),
                Spot(28.6f, 40.72f),
                Spot(28.0f, 40.8f),
                Spot(27.3f, 40.65f))
        };

        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id))
                return -1;

            for (var i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id)
                    return i;
            }

            return -1;
        }

        public static bool InScope(in Entry entry, MapScope scope)
        {
            var bit = 1u << (int)scope;
            return (entry.Scopes & bit) != 0;
        }

        static Entry Ocean(string id, string key, float longitude, float latitude, float minZoom, float maxZoom, int rank)
        {
            return new Entry(id, key, longitude, latitude, minZoom, maxZoom, rank, ScopeAll);
        }

        static Entry Big(string id, string key, float minZoom, float maxZoom, int rank, uint scopes, params Place[] lanes)
        {
            var middle = lanes[0];
            return new Entry(id, key, middle.MidLongitude, middle.MidLatitude, minZoom, maxZoom, rank, scopes, WaterSize.Big, lanes);
        }

        static Entry Spots(string id, string key, float minZoom, float maxZoom, int rank, uint scopes, WaterSize size, params Place[] spots)
        {
            var first = spots[0];
            return new Entry(id, key, first.FromLongitude, first.FromLatitude, minZoom, maxZoom, rank, scopes, size, spots);
        }

        static Place Lane(float fromLongitude, float fromLatitude, float toLongitude, float toLatitude)
        {
            return new Place(fromLongitude, fromLatitude, toLongitude, toLatitude);
        }

        static Place Spot(float longitude, float latitude)
        {
            return new Place(longitude, latitude, longitude, latitude);
        }

        static Entry Sea(
            string id,
            string key,
            float longitude,
            float latitude,
            float minZoom,
            float maxZoom,
            int rank,
            uint scopes)
        {
            return new Entry(id, key, longitude, latitude, minZoom, maxZoom, rank, scopes);
        }
    }
}
