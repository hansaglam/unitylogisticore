using System;
using System.Globalization;
using LogistiCore.Localization;

namespace LogistiCore.Map
{
    /// <summary>
    /// FB12: how a job's cargo reads wherever it is shown (Contracts rows and detail, active list, facility
    /// shipment card). The name comes from the backend's cargo id (<see cref="OpsContent.CargoKey"/>; an unknown
    /// id reads "Unknown cargo"). A quantity in kg (the backend sends a decimal integer string and
    /// <c>unit:"kg"</c>) reads as a weight through the project's one formatter,
    /// <see cref="LocalizedFormatting.Weight"/>: tonnes from 1000 kg ("14.5 t", "14,5 t"), else kg ("850 kg").
    /// Display only: nothing is computed from the value.
    /// </summary>
    public static class MapCargoCopy
    {
        public const string Kilograms = "kg";

        /// <summary>The Ops key of the cargo's name: its own key, or "Unknown cargo" for an id the client does not know.</summary>
        public static string NameKey(string cargoId)
        {
            var key = OpsContent.CargoKey(cargoId);
            return string.IsNullOrEmpty(key) ? OpsContent.JobsCargoUnknown : key;
        }

        /// <summary>True when <paramref name="unit"/> is the backend's kg unit.</summary>
        public static bool IsKilograms(string unit)
        {
            return string.Equals(unit, Kilograms, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// A kg quantity as a weight ("14.5 t", "14,5 t", "850 kg"); false unless <paramref name="quantity"/> is a
        /// non-negative decimal integer and <paramref name="unit"/> is kg.
        /// </summary>
        public static bool TryWeight(string quantity, string unit, CultureInfo culture, out string text)
        {
            text = "";
            if (culture == null || !IsKilograms(unit) || string.IsNullOrEmpty(quantity))
                return false;
            if (!long.TryParse(quantity, NumberStyles.None, CultureInfo.InvariantCulture, out var kilograms))
                return false;
            text = LocalizedFormatting.Weight(kilograms, culture);
            return true;
        }

        /// <summary>Whole kilograms as a weight ("14.5 t", "850 kg").</summary>
        public static string Weight(long kilograms, CultureInfo culture)
        {
            return LocalizedFormatting.Weight(kilograms < 0 ? 0 : kilograms, culture);
        }
    }
}
