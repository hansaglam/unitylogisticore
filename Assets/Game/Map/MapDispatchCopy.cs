using System;
using System.Globalization;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Display helpers of the İ4 job card and city panel: which copy key, icon and colour goes with a route kind,
    /// an event type or a region, and how a backend value is formatted (LocalizedFormatting). Nothing here derives
    /// one number from another: a duration is the backend's ms or minutes shown as a duration, money is the backend's
    /// minor units shown as money, a time is the backend's ISO time shown as it is (no device time zone shift).
    /// </summary>
    public static class MapDispatchCopy
    {
        public const string Separator = " · ";

        /// <summary>
        /// The selected route is the ROAD orange of the day-13 lines; every other option is grey (owner feedback on
        /// İ4: one orange line, the alternatives grey). The kind is told by its label (Shortest, Fastest, No motorway),
        /// not by a colour.
        /// </summary>
        public static readonly Color SelectedRouteColor = MapTransportStyles.RoadOrange;
        public static readonly Color OtherRouteColor = new Color(0.62f, 0.65f, 0.70f, 1f);

        /// <summary>
        /// The left line of the picked option on the job card. Owner (21 Dec): cyan, not the road orange; amber-like
        /// colours are only for rewards and the primary button. The map's route line keeps <see cref="SelectedRouteColor"/>.
        /// </summary>
        public static readonly Color SelectedOptionColor = MapHudPalette.Cyan;

        /// <summary>The card's option line: cyan for the picked option, grey for the others.</summary>
        public static Color OptionColor(bool selected)
        {
            return selected ? SelectedOptionColor : OtherRouteColor;
        }

        /// <summary>
        /// The warning pink of road events and a later arrival (Görev 8: amber is only for rewards and the primary
        /// button).
        /// </summary>
        public static readonly Color EventColor = MapHudPalette.Warn;

        /// <summary>
        /// The colour of an error line (a refused or failed command). Owner (21 Dec): errors stay pink, but under their
        /// own name, so the event colour can change without touching the errors.
        /// </summary>
        public static readonly Color ErrorColor = MapHudPalette.Warn;

        /// <summary>Orange for the selected option, grey for the others (also before any option is picked).</summary>
        public static Color RouteColor(bool selected)
        {
            return selected ? SelectedRouteColor : OtherRouteColor;
        }

        public static string KindKey(MapRouteKind kind)
        {
            switch (kind)
            {
                case MapRouteKind.Shortest:
                    return OpsContent.RouteKindShortest;
                case MapRouteKind.Fastest:
                    return OpsContent.RouteKindFastest;
                case MapRouteKind.NoMotorway:
                    return OpsContent.RouteKindNoMotorway;
                default:
                    return OpsContent.RouteKindUnknown;
            }
        }

        /// <summary>The icon of a route's kind (Material Symbols): straight, bolt, a road struck out; a plain route else.</summary>
        public static string KindIcon(MapRouteKind kind)
        {
            switch (kind)
            {
                case MapRouteKind.Shortest:
                    return UiIcons.RouteShortest;
                case MapRouteKind.Fastest:
                    return UiIcons.RouteFastest;
                case MapRouteKind.NoMotorway:
                    return UiIcons.RouteNoMotorway;
                default:
                    return UiIcons.RouteKind;
            }
        }

        public static string EventKey(MapRoadEventType type)
        {
            switch (type)
            {
                case MapRoadEventType.RoadWorks:
                    return OpsContent.RouteEventRoadWorks;
                case MapRoadEventType.Accident:
                    return OpsContent.RouteEventAccident;
                case MapRoadEventType.Snow:
                    return OpsContent.RouteEventSnow;
                case MapRoadEventType.PassClosure:
                    return OpsContent.RouteEventPassClosure;
                case MapRoadEventType.ClearRoad:
                    return OpsContent.RouteEventClearRoad;
                case MapRoadEventType.Fog:
                    return OpsContent.RouteEventFog;
                case MapRoadEventType.Storm:
                    return OpsContent.RouteEventStorm;
                case MapRoadEventType.Flock:
                    return OpsContent.RouteEventFlock;
                case MapRoadEventType.Traffic:
                    return OpsContent.RouteEventTraffic;
                case MapRoadEventType.Convoy:
                    return OpsContent.RouteEventConvoy;
                default:
                    return OpsContent.RouteEventUnknown;
            }
        }

        /// <summary>The Material Symbols icon of an event type (map marker and card rows).</summary>
        public static string EventIcon(MapRoadEventType type)
        {
            switch (type)
            {
                case MapRoadEventType.RoadWorks:
                    return UiIcons.EventRoadWorks;
                case MapRoadEventType.Accident:
                    return UiIcons.EventAccident;
                case MapRoadEventType.Snow:
                    return UiIcons.EventSnow;
                case MapRoadEventType.PassClosure:
                    return UiIcons.EventPassClosure;
                case MapRoadEventType.ClearRoad:
                    return UiIcons.EventClearRoad;
                default:
                    return UiIcons.RoadEvent;
            }
        }

        /// <summary>The event's own picture, the one on the map; the icon of its type when it has none.</summary>
        public static Sprite EventPicture(MapRoadEventType type)
        {
            var picture = MapEventSheet.Get(type);
            return picture != null ? picture : UiIcons.Get(EventIcon(type));
        }

        /// <summary>A picture keeps its own colours; an icon takes the event's tone.</summary>
        public static Color EventPictureTint(MapRoadEventType type)
        {
            return MapEventSheet.Get(type) != null ? Color.white : EventTone(type);
        }

        /// <summary>
        /// The map's tone of an event (Canlı Yollar, serin cam): the warning pink for every event that slows a truck,
        /// the palette's cyan for the good surprise. Never amber: amber is only the reward and the primary button.
        /// </summary>
        public static Color EventTone(MapRoadEventType type)
        {
            return type == MapRoadEventType.ClearRoad ? MapHudPalette.Cyan : MapHudPalette.Warn;
        }

        public static string RegionKey(string region)
        {
            switch (region)
            {
                case "marmara":
                    return OpsContent.CityRegionMarmara;
                case "ege":
                    return OpsContent.CityRegionEge;
                case "akdeniz":
                    return OpsContent.CityRegionAkdeniz;
                case "ic_anadolu":
                    return OpsContent.CityRegionIcAnadolu;
                case "karadeniz":
                    return OpsContent.CityRegionKaradeniz;
                case "dogu_anadolu":
                    return OpsContent.CityRegionDoguAnadolu;
                case "guneydogu_anadolu":
                    return OpsContent.CityRegionGuneydoguAnadolu;
                default:
                    return "";
            }
        }

        /// <summary>The Ops key of a road junction's name (<c>tr-j-gerede</c> → <c>ops.junction.gerede</c>); empty for other ids.</summary>
        public static string JunctionKey(string nodeId)
        {
            const string prefix = "tr-j-";
            if (string.IsNullOrEmpty(nodeId) || !nodeId.StartsWith(prefix, StringComparison.Ordinal) || nodeId.Length == prefix.Length)
                return "";
            return "ops.junction." + nodeId.Substring(prefix.Length);
        }

        /// <summary>The backend's game time in ms as a duration ("3 min 21 s"); empty when absent.</summary>
        public static string Duration(long ms, CultureInfo culture)
        {
            if (ms < 0 || culture == null)
                return "";
            return LocalizedFormatting.Duration(TimeSpan.FromMilliseconds(ms), culture);
        }

        /// <summary>The backend's minutes (drive minutes, an event's extra minutes) as a duration; empty when absent.</summary>
        public static string Minutes(int minutes, CultureInfo culture)
        {
            if (minutes < 0 || culture == null)
                return "";
            return LocalizedFormatting.Duration(TimeSpan.FromMinutes(minutes), culture);
        }

        public static string Km(int km, CultureInfo culture)
        {
            return MapRouteDistance.Format(km, culture);
        }

        /// <summary>Backend minor units as money; empty when the value is not valid.</summary>
        public static string Money(string minorUnits, string currency, int scale, CultureInfo culture)
        {
            if (string.IsNullOrEmpty(minorUnits) || culture == null)
                return "";
            var text = MapDeliveryResult.MoneyText(minorUnits, currency, scale, culture);
            return text == LocalizedFormatting.Missing ? "" : text;
        }

        /// <summary>True when <paramref name="next"/> is a later time than <paramref name="previous"/> (both backend ISO times).</summary>
        public static bool IsLater(string next, string previous)
        {
            return TryTime(next, out var a) && TryTime(previous, out var b) && a > b;
        }

        public static bool TryTime(string iso, out DateTimeOffset value)
        {
            value = default;
            if (string.IsNullOrEmpty(iso))
                return false;
            return DateTimeOffset.TryParse(
                iso,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out value);
        }

        /// <summary>
        /// One option's facts in a line: game time, km, mountain pass, toll and net (the option's own settlement).
        /// <paramref name="tollFormat"/>/<paramref name="netFormat"/>/<paramref name="mountain"/> are the localized
        /// copy ("Toll {0}", "Net {0}", "Mountain pass").
        /// </summary>
        public static string OptionFacts(
            MapRouteOption option,
            CultureInfo culture,
            string tollFormat,
            string netFormat,
            string mountain,
            bool withDuration = true,
            string premiumFormat = "")
        {
            var line = "";
            if (withDuration)
                line = Join(line, Duration(option.DurationMs, culture));
            line = Join(line, Km(option.DistanceKm, culture));
            if (option.MountainPass)
                line = Join(line, mountain);
            var settlement = option.Settlement;
            if (settlement.Present)
            {
                var toll = Money(settlement.TollCost, settlement.Currency, settlement.Scale, culture);
                if (toll.Length > 0 && !string.IsNullOrEmpty(tollFormat))
                    line = Join(line, Format(tollFormat, toll, culture));
                var net = Money(settlement.NetReward, settlement.Currency, settlement.Scale, culture);
                if (net.Length > 0 && !string.IsNullOrEmpty(netFormat))
                    line = Join(line, Format(netFormat, net, culture));

                // İ6: the backend's speed premium, already inside the net above; shown only when it is above zero,
                // on its own line so a narrow card never cuts it off.
                if (settlement.HasSpeedPremium && !string.IsNullOrEmpty(premiumFormat))
                {
                    var premium = Format(premiumFormat, settlement.SpeedPremiumText(culture), culture);
                    line = line.Length > 0 ? line + "\n" + premium : premium;
                }
            }

            return line;
        }

        public static string Format(string pattern, string value, CultureInfo culture)
        {
            if (string.IsNullOrEmpty(pattern))
                return value ?? "";
            try
            {
                return string.Format(culture ?? CultureInfo.InvariantCulture, pattern, value ?? "");
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        public static string Format(string pattern, string a, string b, CultureInfo culture)
        {
            if (string.IsNullOrEmpty(pattern))
                return (a ?? "") + " " + (b ?? "");
            try
            {
                return string.Format(culture ?? CultureInfo.InvariantCulture, pattern, a ?? "", b ?? "");
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        public static string Join(string line, string part)
        {
            if (string.IsNullOrEmpty(part))
                return line ?? "";
            return string.IsNullOrEmpty(line) ? part : line + Separator + part;
        }
    }
}
