using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>A badge's name, what earns it, and its picture. The numbers in both are the server's targets.</summary>
    internal static class AchievementCopy
    {
        // In the contract's order, which is the pictures' order too (AchievementPictures).
        static readonly string[] Ids =
        {
            "first_delivery", "trucks_2", "first_city", "cold_room", "deliveries_25", "trucks_4",
            "ramps_5", "deliveries_100", "region_full", "days_30", "deliveries_500", "cities_all"
        };

        /// <summary>Its place among the pictures, or -1 for a badge this version does not know.</summary>
        public static int Index(string id) => System.Array.IndexOf(Ids, id);

        public static Sprite Picture(in ClientAchievement row) => AchievementPictures.Get(Index(row.Id));

        public static string Name(in ClientAchievement row, CultureInfo culture)
        {
            return OverlayWidgets.Format(Ops(NameKey(row.Id)), Number(row.Target, culture));
        }

        public static string How(in ClientAchievement row, CultureInfo culture)
        {
            if (row.Id == "region_full")
                return OverlayWidgets.Format(Ops(OpsContent.BadgeRegionHow), row.Region.Length > 0 ? Ops(OpsContent.CityRegionPrefix + row.Region) : LocalizedFormatting.Missing);
            return OverlayWidgets.Format(Ops(HowKey(row.Id)), Number(row.Target, culture));
        }

        /// <summary>"18 / 25".</summary>
        public static string Progress(in ClientAchievement row, CultureInfo culture)
        {
            return Number(row.Progress, culture) + " / " + Number(row.Target, culture);
        }

        public static string Number(int value, CultureInfo culture)
        {
            return culture != null ? value.ToString("N0", culture) : LocalizedFormatting.Missing;
        }

        static string NameKey(string id)
        {
            switch (id)
            {
                case "first_delivery": return OpsContent.BadgeFirstName;
                case "trucks_2":
                case "trucks_4": return OpsContent.BadgeTrucksName;
                case "first_city": return OpsContent.BadgeCityName;
                case "cold_room": return OpsContent.BadgeColdName;
                case "ramps_5": return OpsContent.BadgeRampsName;
                case "region_full": return OpsContent.BadgeRegionName;
                case "days_30": return OpsContent.BadgeDaysName;
                case "cities_all": return OpsContent.BadgeAllName;
                default: return OpsContent.BadgeDeliveriesName;
            }
        }

        static string HowKey(string id)
        {
            switch (id)
            {
                case "first_delivery": return OpsContent.BadgeFirstHow;
                case "trucks_2":
                case "trucks_4": return OpsContent.BadgeTrucksHow;
                case "first_city": return OpsContent.BadgeCityHow;
                case "cold_room": return OpsContent.BadgeColdHow;
                case "ramps_5": return OpsContent.BadgeRampsHow;
                case "days_30": return OpsContent.BadgeDaysHow;
                case "cities_all": return OpsContent.BadgeAllHow;
                default: return OpsContent.BadgeDeliveriesHow;
            }
        }

        static string Ops(string key) => FacilityHud.Lookup(OpsContent.Table, key);
    }
}
