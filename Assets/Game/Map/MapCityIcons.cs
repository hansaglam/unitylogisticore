using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// İ5 city icons: our own flat drawings (docs/design/sehir-simgeleri/simgeler), copied into
    /// <c>Resources/CityIcons/NN.png</c> by <c>tools/copy-city-icons.py</c>, NN being the city's plate. A city id
    /// ("tr-06-ankara") reads its plate from the catalog. Each plate is loaded once and kept, a missing icon included
    /// (null), so the city panel never loads or allocates again for a city it has shown. Presentation only.
    /// </summary>
    public static class MapCityIcons
    {
        internal const string Folder = "CityIcons/";

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Resources loads so far (tests check one load per plate).</summary>
        internal static int Loads { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Cache.Clear();
            Loads = 0;
        }

        internal static void ResetForTests()
        {
            Reset();
        }

        /// <summary>Tests: <paramref name="cityId"/> reads as having no drawing (as if its file were missing).</summary>
        internal static void ForgetForTests(string cityId)
        {
            if (MapCities.TryGet(cityId, out var city) && !string.IsNullOrEmpty(city.Plate))
                Cache[city.Plate] = null;
        }

        /// <summary>The icon of <paramref name="cityId"/>, or null when the city or its drawing is unknown.</summary>
        public static Sprite Get(string cityId)
        {
            if (!MapCities.TryGet(cityId, out var city) || string.IsNullOrEmpty(city.Plate))
                return null;
            if (Cache.TryGetValue(city.Plate, out var cached))
                return cached;
            Loads++;
            var sprite = Resources.Load<Sprite>(Folder + city.Plate);
            Cache[city.Plate] = sprite;
            return sprite;
        }
    }
}
