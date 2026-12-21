using System;

namespace LogistiCore.Map
{
    /// <summary>
    /// v2.0 rule (İ2, harita-genisleme.md): Europe is on the map but locked ("Yakında"). There is no European city
    /// or road data; only Türkiye's 81 provinces take contracts. This decides whether a point of the map belongs to
    /// a locked European country, from Natural Earth's country anchors (<see cref="MapCountryCatalog"/>) and the
    /// Türkiye city catalog. Pure and allocation-free.
    /// </summary>
    public static class MapLockedRegions
    {
        /// <summary>A point this close to a Turkish province centre counts as Türkiye (Thrace sits beside Bulgaria and Greece).</summary>
        public const double TurkeyReachKm = 90d;

        /// <summary>A point farther than this from every country anchor is open sea, not a country.</summary>
        public const double CountryReachKm = 900d;

        const double EarthKm = 6371d;

        /// <summary>The one region the player can choose in v2.0 (owner, 21 Dec): Türkiye.</summary>
        public const int OpenRegion = (int)MapScope.Turkey;

        /// <summary>
        /// True for a region menu row (<see cref="MapContent.RegionViews"/>) the player cannot choose yet: every row but
        /// Türkiye. Out-of-range indexes are not rows and are not locked.
        /// </summary>
        public static bool IsRegionLocked(int index)
        {
            return index >= 0 && index < MapContent.RegionViews.Length && index != OpenRegion;
        }

        /// <summary>True for a country v2.0 shows but keeps locked (every Natural Earth Europe country).</summary>
        public static bool IsLocked(MapCountryCatalog.Entry entry)
        {
            return entry.Continent == MapCountryCatalog.MapContinent.Europe;
        }

        /// <summary>
        /// True when (<paramref name="latitude"/>, <paramref name="longitude"/>) lies in a locked European country;
        /// <paramref name="country"/> is its index in <see cref="MapCountryCatalog.All"/> (the nearest anchor).
        /// False inside Türkiye, over open sea and outside Europe.
        /// </summary>
        public static bool TryLockedCountry(double latitude, double longitude, out int country)
        {
            country = -1;
            if (double.IsNaN(latitude) || double.IsNaN(longitude))
                return false;

            var cities = MapCities.All;
            for (var i = 0; i < cities.Length; i++)
            {
                if (Km(latitude, longitude, cities[i].Latitude, cities[i].Longitude) <= TurkeyReachKm)
                    return false;
            }

            var entries = MapCountryCatalog.All;
            var best = double.MaxValue;
            for (var i = 0; i < entries.Length; i++)
            {
                var distance = Km(latitude, longitude, entries[i].Latitude, entries[i].Longitude);
                if (distance < best)
                {
                    best = distance;
                    country = i;
                }
            }

            if (country < 0 || best > CountryReachKm || !IsLocked(entries[country]))
            {
                country = -1;
                return false;
            }

            return true;
        }

        /// <summary>Great-circle distance in km (haversine).</summary>
        public static double Km(double lat1, double lon1, double lat2, double lon2)
        {
            const double rad = Math.PI / 180d;
            var dLat = (lat2 - lat1) * rad;
            var dLon = (lon2 - lon1) * rad;
            var a = Math.Sin(dLat / 2d) * Math.Sin(dLat / 2d)
                + Math.Cos(lat1 * rad) * Math.Cos(lat2 * rad) * Math.Sin(dLon / 2d) * Math.Sin(dLon / 2d);
            return 2d * EarthKm * Math.Asin(Math.Min(1d, Math.Sqrt(a)));
        }
    }
}
