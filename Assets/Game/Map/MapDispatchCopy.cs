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

        /// <summary>Shortest keeps the ROAD orange of the day-13 lines; the others get their own clear colours.</summary>
        public static readonly Color ShortestColor = MapTransportStyles.RoadOrange;
        public static readonly Color FastestColor = new Color(0.30f, 0.80f, 0.98f, 1f);
        public static readonly Color NoMotorwayColor = new Color(0.52f, 0.88f, 0.42f, 1f);
        public static readonly Color UnknownColor = new Color(0.78f, 0.80f, 0.84f, 1f);

        /// <summary>The warm warning tone of road events and a later arrival.</summary>
        public static readonly Color EventColor = new Color(1f, 0.78f, 0.30f, 1f);

        public static Color KindColor(MapRouteKind kind)
        {
            switch (kind)
            {
                case MapRouteKind.Shortest:
                    return ShortestColor;
                case MapRouteKind.Fastest:
                    return FastestColor;
                case MapRouteKind.NoMotorway:
                    return NoMotorwayColor;
                default:
                    return UnknownColor;
            }
        }

        /// <summary>The colour of option <paramref name="index"/>: its kind's, or a fixed fallback by position.</summary>
        public static Color OptionColor(MapRouteOption option, int index)
        {
            if (option.Kind != MapRouteKind.Unknown)
                return KindColor(option.Kind);
            switch (index)
            {
                case 0:
                    return ShortestColor;
                case 1:
                    return FastestColor;
                default:
                    return NoMotorwayColor;
            }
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
                default:
                    return UiIcons.RoadEvent;
            }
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

        /// <summary>The backend's ISO time as date and clock time (its own offset, no device shift); empty when not a time.</summary>
        public static string Time(string iso, CultureInfo culture)
        {
            if (culture == null || !TryTime(iso, out var value))
                return "";
            return LocalizedFormatting.DateAndTime(value, culture);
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
