using System;
using System.Globalization;

namespace LogistiCore.Localization
{
    /// <summary>
    /// Display formatting only. Domain values stay numeric, and currency is never converted.
    /// Language locales map to a formatting culture: en-US, tr-TR, de-DE.
    /// The currency ISO code is independent of that culture.
    /// </summary>
    public static class LocalizedFormatting
    {
        public const string Missing = "\u2014";

        public static CultureInfo CultureForLocale(string localeCode)
        {
            switch (LocaleCodes.Normalize(localeCode))
            {
                case LocaleCodes.Turkish:
                    return CultureInfo.GetCultureInfo("tr-TR");
                case LocaleCodes.German:
                    return CultureInfo.GetCultureInfo("de-DE");
                default:
                    return CultureInfo.GetCultureInfo("en-US");
            }
        }

        public static string Number(double value, CultureInfo culture, int decimalPlaces = 2)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));
            if (decimalPlaces < 0 || decimalPlaces > 6)
                throw new ArgumentOutOfRangeException(nameof(decimalPlaces));
            if (!double.IsFinite(value))
                return Missing;

            return value.ToString("N" + decimalPlaces.ToString(CultureInfo.InvariantCulture), culture);
        }

        public static string Currency(decimal amount, string currencyCode, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));

            var code = NormalizeCurrencyCode(currencyCode);
            if (code == null)
                return Missing;

            return amount.ToString("N2", culture) + " " + code;
        }

        /// <summary>
        /// Game money as the player sees it everywhere (city cards, job detail, route options, reward screen, top
        /// bar, fleet and facility prices): whole units only, grouped per the language, then the ISO code
        /// ("9,920 LGC", "9.920 LGC"). Owner decision 12 Dec (fb3 b), with the 10 Dec reward screen rule: the
        /// fraction is dropped, rounding toward zero, never up, so a shown amount is never more than the backend's.
        /// Display only: the backend value stays in minor units.
        /// </summary>
        public static string Money(decimal amount, string currencyCode, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));

            var code = NormalizeCurrencyCode(currencyCode);
            if (code == null)
                return Missing;

            return WholeAmount(amount, culture) + " " + code;
        }

        /// <summary>The number part of <see cref="Money"/> without the currency code ("10,000"; toward zero).</summary>
        public static string WholeAmount(decimal amount, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));

            var whole = decimal.Truncate(amount);
            // A fraction under one (either sign) shows as a plain 0, never "-0".
            return (whole == 0m ? 0m : whole).ToString("N0", culture);
        }

        /// <summary>
        /// A ratio as a percent in the game's pattern per language: en "15%", tr "%15", de "15 %"
        /// (10 Dec decision). The runtime's own percent patterns differ between Mono, IL2CPP and
        /// .NET, so only the number comes from the culture; the sign placement is fixed here.
        /// </summary>
        public static string Percent(double ratio, CultureInfo culture, int decimals = 1)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));
            if (!double.IsFinite(ratio))
                return Missing;

            var digits = decimals < 0 ? 0 : decimals > 4 ? 4 : decimals;
            var number = (ratio * 100.0).ToString("N" + digits, culture);
            switch (culture.TwoLetterISOLanguageName)
            {
                case "tr":
                    return "%" + number;
                case "de":
                    return number + " %";
                default:
                    return number + "%";
            }
        }

        /// <summary>A percent with a plus sign in front of the whole pattern ("+15%", "+%15", "+15 %").</summary>
        public static string SignedPercent(double ratio, CultureInfo culture, int decimals = 1)
        {
            var text = Percent(ratio, culture, decimals);
            return text == Missing ? text : "+" + text;
        }

        public static string Distance(double meters, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));
            if (!double.IsFinite(meters))
                return Missing;

            if (Math.Abs(meters) >= 1000d)
                return (meters / 1000d).ToString("0.#", culture) + " km";

            return meters.ToString("0.#", culture) + " m";
        }

        public static string Weight(double kilograms, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));
            if (!double.IsFinite(kilograms))
                return Missing;

            if (Math.Abs(kilograms) >= 1000d)
                return (kilograms / 1000d).ToString("0.#", culture) + " t";

            return kilograms.ToString("0.#", culture) + " kg";
        }

        public static string Duration(TimeSpan value, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));
            if (value < TimeSpan.Zero)
                return Missing;

            var units = UnitsFor(culture);
            if (value.Ticks == 0)
                return "0" + units.Minute;

            if (value.Days == 0 && value.Hours == 0 && value.Minutes == 0)
                return value.Seconds.ToString(CultureInfo.InvariantCulture) + units.Second;

            return Join(
                value.Days, units.Day,
                value.Hours, units.Hour,
                value.Minutes, units.Minute,
                value.Seconds, units.Second);
        }

        /// <summary>
        /// The state of a countdown: <see cref="CountdownState.Expired"/> at or below zero,
        /// <see cref="CountdownState.UnderMinute"/> under one minute, else <see cref="CountdownState.Running"/>.
        /// </summary>
        public static CountdownState CountdownStateOf(TimeSpan remaining)
        {
            if (remaining <= TimeSpan.Zero)
                return CountdownState.Expired;
            return remaining < TimeSpan.FromMinutes(1) ? CountdownState.UnderMinute : CountdownState.Running;
        }

        /// <summary>
        /// Whole minutes left in a running countdown (minutes not yet fully passed are not counted, so 14:59 shows
        /// 14); 0 when under a minute or expired. Callers compare it to repaint only when the shown value changes.
        /// </summary>
        public static long CountdownMinutes(TimeSpan remaining)
        {
            return CountdownStateOf(remaining) == CountdownState.Running ? (long)Math.Floor(remaining.TotalMinutes) : 0L;
        }

        /// <summary>
        /// The time left of a running countdown in the language's short units: "14 dk", "1 sa 5 dk" (tr),
        /// "14 min", "1 h 5 min" (en), "14 Min.", "1 Std. 5 Min." (de). Hours from 60 minutes on, days and hours
        /// from 24 hours on ("1 g 2 sa"); whole minutes, no seconds. Empty under one minute or once expired: the caller shows its own
        /// "less than a minute" / "expired" copy for those (<see cref="CountdownStateOf"/>).
        /// </summary>
        public static string Countdown(TimeSpan remaining, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));
            var minutes = CountdownMinutes(remaining);
            if (minutes <= 0L)
                return string.Empty;

            var units = CountdownUnitsFor(culture);
            var hours = minutes / 60L;
            var rest = minutes % 60L;
            if (hours == 0L)
                return minutes.ToString(culture) + " " + units.Minute;
            if (hours >= 24L)
            {
                // A day or more: days and hours, the minutes no longer matter.
                var days = hours / 24L;
                var dayHours = hours % 24L;
                var dayText = days.ToString(culture) + " " + units.Day;
                return dayHours == 0L ? dayText : dayText + " " + dayHours.ToString(culture) + " " + units.Hour;
            }

            var text = hours.ToString(culture) + " " + units.Hour;
            return rest == 0L ? text : text + " " + rest.ToString(culture) + " " + units.Minute;
        }

        /// <summary>
        /// The game's time zone in v2.0: Türkiye, UTC+3 all year (Europe/Istanbul has had no daylight saving time
        /// since 2016). Fixed, so neither the device time zone nor its rules move a shown clock time.
        /// </summary>
        public static readonly TimeSpan GameUtcOffset = TimeSpan.FromHours(3);

        /// <summary>
        /// The clock time of a backend UTC instant in Türkiye (<see cref="GameUtcOffset"/>), in the language's short
        /// time pattern: "17:42" (tr, de), "5:42 PM" (en). The device time zone is never used.
        /// </summary>
        public static string GameClockTime(DateTime utc, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));

            var instant = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
            return instant.ToOffset(GameUtcOffset).ToString("t", culture);
        }

        /// <summary>
        /// The calendar date of a backend UTC instant in Türkiye (<see cref="GameUtcOffset"/>), in the language's short
        /// date pattern, date only (e.g. "21.12.2026" in tr and de, "12/21/2026" in en). An instant after 21:00 UTC is the next
        /// day in Türkiye. The device time zone is never used.
        /// </summary>
        public static string GameDate(DateTime utc, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));

            var instant = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
            return instant.ToOffset(GameUtcOffset).ToString("d", culture);
        }

        /// <summary>
        /// Formats the offset's own clock time. It does not convert to the device time zone.
        /// </summary>
        public static string DateAndTime(DateTimeOffset value, CultureInfo culture)
        {
            if (culture == null)
                throw new ArgumentNullException(nameof(culture));

            return value.ToString("g", culture);
        }

        static string NormalizeCurrencyCode(string currencyCode)
        {
            if (string.IsNullOrWhiteSpace(currencyCode))
                return null;

            var trimmed = currencyCode.Trim();
            if (trimmed.Length != 3)
                return null;

            for (var i = 0; i < trimmed.Length; i++)
            {
                if (!char.IsLetter(trimmed[i]))
                    return null;
            }

            return trimmed.ToUpperInvariant();
        }

        static string Join(int days, string dayUnit, int hours, string hourUnit, int minutes, string minuteUnit, int seconds, string secondUnit)
        {
            var result = string.Empty;
            Append(ref result, days, dayUnit);
            Append(ref result, hours, hourUnit);
            Append(ref result, minutes, minuteUnit);
            Append(ref result, seconds, secondUnit);
            return result;
        }

        static void Append(ref string result, int amount, string unit)
        {
            if (amount <= 0)
                return;

            var piece = amount.ToString(CultureInfo.InvariantCulture) + unit;
            result = result.Length == 0 ? piece : result + " " + piece;
        }

        static DurationUnits UnitsFor(CultureInfo culture)
        {
            switch (culture.TwoLetterISOLanguageName)
            {
                case LocaleCodes.Turkish:
                    return new DurationUnits("g", "sa", "dk", "sn");
                case LocaleCodes.German:
                    return new DurationUnits("T", "Std", "Min", "Sek");
                default:
                    return new DurationUnits("d", "h", "m", "s");
            }
        }

        static DurationUnits CountdownUnitsFor(CultureInfo culture)
        {
            switch (culture.TwoLetterISOLanguageName)
            {
                case LocaleCodes.Turkish:
                    return new DurationUnits("g", "sa", "dk", "sn");
                case LocaleCodes.German:
                    return new DurationUnits("T.", "Std.", "Min.", "Sek.");
                default:
                    return new DurationUnits("d", "h", "min", "s");
            }
        }

        readonly struct DurationUnits
        {
            public readonly string Day;
            public readonly string Hour;
            public readonly string Minute;
            public readonly string Second;

            public DurationUnits(string day, string hour, string minute, string second)
            {
                Day = day;
                Hour = hour;
                Minute = minute;
                Second = second;
            }
        }
    }

    /// <summary>A countdown's state for display (<see cref="LocalizedFormatting.CountdownStateOf"/>).</summary>
    public enum CountdownState
    {
        Expired,
        UnderMinute,
        Running
    }
}
