using System.Globalization;
using LogistiCore.Localization;

namespace LogistiCore.Map
{
    /// <summary>
    /// The route length on a job or delivery card (İ2): the backend's <c>distanceKm</c>, formatted for the
    /// language and shown as it is. Display only; the client never derives economy from it.
    /// </summary>
    public static class MapRouteDistance
    {
        public const string Separator = " · ";

        /// <summary>"329 km" for the culture, or empty when the backend sent no distance.</summary>
        public static string Format(int distanceKm, CultureInfo culture)
        {
            if (distanceKm < 0 || culture == null)
                return string.Empty;
            return LocalizedFormatting.Distance(distanceKm * 1000d, culture);
        }

        /// <summary><paramref name="route"/> followed by the distance ("Ankara → Amasya · 329 km"), or the route alone.</summary>
        public static string WithDistance(string route, int distanceKm, CultureInfo culture)
        {
            var distance = Format(distanceKm, culture);
            if (distance.Length == 0)
                return route ?? string.Empty;
            return string.IsNullOrEmpty(route) ? distance : route + Separator + distance;
        }
    }
}
