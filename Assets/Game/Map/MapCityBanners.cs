using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// City banners (15 Dec, owner): wide painted pictures of each city (docs/design/sehir-simgeleri/banner-ai), copied
    /// into <c>Resources/CityBanners/NN.jpg</c> by <c>tools/copy-city-banners.py</c>, NN being the city's plate. The
    /// city panel shows a city's banner in its image area and falls back to the İ5 icon (<see cref="MapCityIcons"/>)
    /// when the city has none. Each plate is loaded once and kept, a missing banner included (null), so the panel never
    /// loads or allocates again for a city it has shown. Presentation only.
    /// </summary>
    public static class MapCityBanners
    {
        internal const string Folder = "CityBanners/";

        /// <summary>The banners' size in pixels (about 21:9).</summary>
        public const int Width = 768;
        public const int Height = 328;

        /// <summary>
        /// Where the panel's crop is centred across a banner, as a share of its width: the landmark is painted on the
        /// right third, so a square (a landscape phone) keeps it in view.
        /// </summary>
        public const float FocusX = 0.68f;

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        static bool _disabled;

        /// <summary>Resources loads so far (tests check one load per plate).</summary>
        internal static int Loads { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Cache.Clear();
            Loads = 0;
            _disabled = false;
        }

        internal static void ResetForTests()
        {
            Reset();
        }

        /// <summary>Tests of the İ5 icon (the fallback): every city reads as having no banner until the next reset.</summary>
        internal static void DisableForTests()
        {
            _disabled = true;
        }

        /// <summary>Tests: <paramref name="cityId"/> reads as having no banner (as if its file were missing).</summary>
        internal static void ForgetForTests(string cityId)
        {
            if (MapCities.TryGet(cityId, out var city) && !string.IsNullOrEmpty(city.Plate))
                Cache[city.Plate] = null;
        }

        /// <summary>The banner of <paramref name="cityId"/>, or null when the city or its banner is unknown.</summary>
        public static Texture2D Get(string cityId)
        {
            if (_disabled || !MapCities.TryGet(cityId, out var city) || string.IsNullOrEmpty(city.Plate))
                return null;
            if (Cache.TryGetValue(city.Plate, out var cached))
                return cached;
            Loads++;
            var banner = Resources.Load<Texture2D>(Folder + city.Plate);
            Cache[city.Plate] = banner;
            return banner;
        }

        /// <summary>
        /// The part of a <paramref name="textureWidth"/>×<paramref name="textureHeight"/> banner that fills a
        /// <paramref name="slotWidth"/>×<paramref name="slotHeight"/> slot without stretching: the whole height and a
        /// strip across centred on <see cref="FocusX"/> (kept inside the picture) for a narrower slot, else the whole
        /// width and a band centred up and down.
        /// </summary>
        public static Rect Crop(float textureWidth, float textureHeight, float slotWidth, float slotHeight)
        {
            if (textureWidth <= 0f || textureHeight <= 0f || slotWidth <= 0f || slotHeight <= 0f)
                return new Rect(0f, 0f, 1f, 1f);
            var picture = textureWidth / textureHeight;
            var slot = slotWidth / slotHeight;
            if (slot < picture)
            {
                var w = slot / picture;
                var x = Mathf.Clamp(FocusX - w * 0.5f, 0f, 1f - w);
                return new Rect(x, 0f, w, 1f);
            }

            var h = picture / slot;
            return new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }
    }
}
