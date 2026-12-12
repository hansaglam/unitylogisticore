using System;
using System.Collections.Generic;

namespace LogistiCore.Map
{
    /// <summary>
    /// One Türkiye province centre from the İ2 catalog (<c>lc_tr_cities_v1</c>, ROAD_NETWORK_CONTRACT). The names
    /// are proper nouns from the data; the Map table's <c>cities.&lt;id&gt;</c> entries are seeded from them.
    /// </summary>
    public readonly struct MapCity
    {
        public readonly string Id;
        public readonly string Plate;
        public readonly string NameTr;
        public readonly string NameEn;
        public readonly string NameDe;
        public readonly string Region;
        public readonly double Latitude;
        public readonly double Longitude;

        /// <summary>Population tier 1–4 (1 is ≥ 1,000,000). Decides when the name shows on the map.</summary>
        public readonly int Tier;

        public readonly long Population;

        /// <summary>The city's id before İ2 (<c>ankara</c>, <c>istanbul</c>, …), or empty.</summary>
        public readonly string LegacyId;

        public MapCity(
            string id,
            string plate,
            string nameTr,
            string nameEn,
            string nameDe,
            string region,
            double latitude,
            double longitude,
            int tier,
            long population,
            string legacyId)
        {
            Id = id ?? "";
            Plate = plate ?? "";
            NameTr = nameTr ?? "";
            NameEn = nameEn ?? "";
            NameDe = nameDe ?? "";
            Region = region ?? "";
            Latitude = latitude;
            Longitude = longitude;
            Tier = tier;
            Population = population;
            LegacyId = legacyId ?? "";
        }
    }

    /// <summary>
    /// The 81 province centres of Türkiye in plate order (baked from <c>data/geo/tr-cities.json</c>). Lookups take
    /// the İ2 id (<c>tr-06-ankara</c>) and, for contracts and saves made before İ2, the old id (<c>ankara</c>).
    /// Presentation only: the backend owns every rule that uses a city.
    /// </summary>
    public static class MapCities
    {
        public static readonly MapCity[] All = MapTurkeyCatalog.CreateCities();

        static readonly Dictionary<string, int> Index = BuildIndex();

        /// <summary>The largest tier the Türkiye framing keeps clear of the chrome.</summary>
        public const int FramingTier = 1;

        /// <summary>
        /// The cities the Türkiye framing keeps clear of the map chrome: tier 1 (the six metropolitan centres). The
        /// other 75 stay inside the Türkiye frame but may sit under a panel on a small phone. Fitting all 81 (Sinop
        /// to Hatay, Çanakkale to Iğdır) would zoom the opening view out past country scale, where markers merge
        /// into a count badge.
        /// </summary>
        public static readonly MapCity[] Framing = BuildFraming();

        static MapCity[] BuildFraming()
        {
            var count = 0;
            for (var i = 0; i < All.Length; i++)
            {
                if (All[i].Tier <= FramingTier)
                    count++;
            }

            var framing = new MapCity[count];
            var n = 0;
            for (var i = 0; i < All.Length; i++)
            {
                if (All[i].Tier <= FramingTier)
                    framing[n++] = All[i];
            }

            return framing;
        }

        static Dictionary<string, int> BuildIndex()
        {
            var index = new Dictionary<string, int>(All.Length * 2, StringComparer.Ordinal);
            for (var i = 0; i < All.Length; i++)
            {
                index[All[i].Id] = i;
                if (All[i].LegacyId.Length > 0)
                    index[All[i].LegacyId] = i;
            }

            return index;
        }

        /// <summary>The city for an İ2 id or an old id. The returned city always carries the İ2 id.</summary>
        public static bool TryGet(string id, out MapCity city)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                city = default;
                return false;
            }

            city = All[index];
            return true;
        }

        /// <summary>The city's position in <see cref="All"/>, or −1.</summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id))
                return -1;
            return Index.TryGetValue(id, out var index) ? index : -1;
        }

        /// <summary>The İ2 id for <paramref name="id"/> (an old id maps to its new one); unknown ids come back unchanged.</summary>
        public static string Canonical(string id)
        {
            var index = IndexOf(id);
            return index >= 0 ? All[index].Id : id ?? "";
        }

        /// <summary>True when both ids name the same known city (old and new ids match).</summary>
        public static bool Same(string a, string b)
        {
            var left = IndexOf(a);
            return left >= 0 && left == IndexOf(b);
        }

        /// <summary>The data name for a language code (tr, de; anything else is English).</summary>
        public static string Name(MapCity city, string localeCode)
        {
            if (localeCode == "tr")
                return city.NameTr;
            if (localeCode == "de")
                return city.NameDe;
            return city.NameEn;
        }
    }
}
