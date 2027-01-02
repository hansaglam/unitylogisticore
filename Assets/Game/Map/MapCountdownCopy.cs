using System;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;

namespace LogistiCore.Map
{
    /// <summary>
    /// Countdowns the player reads instead of a raw backend timestamp (owner feedback 2): "Teklif bitişine 14 dk",
    /// "Varışa 1 sa 5 dk", "… 1 dk'dan az", "Süresi doldu". The time left is the backend's ISO time minus the
    /// backend clock (<see cref="ClientServerClock"/>, from the envelopes' serverTime), so neither the device clock
    /// nor its time zone moves it. Detail screens add the Türkiye clock time (<see cref="ArrivalWithClock"/>). Display only: whether an offer is still open is the backend's <c>expired</c> flag.
    /// </summary>
    public static class MapCountdownCopy
    {
        /// <summary>No countdown (no time, or one that cannot be read).</summary>
        public const long NoBucket = long.MinValue;

        static readonly TimeSpan OneMinute = TimeSpan.FromMinutes(1);

        /// <summary>A backend ISO time as UTC; false for an empty or unreadable value (then nothing is shown).</summary>
        public static bool TryUtc(string iso, out DateTime utc)
        {
            utc = default;
            return !string.IsNullOrEmpty(iso) && ClientIsoTime.TryParse(iso, out utc);
        }

        /// <summary>
        /// A value that changes exactly when the shown text changes: −1 expired, 0 under a minute, else the whole
        /// minutes left. Callers poll it (at most once a second) and repaint only on a change.
        /// </summary>
        public static long Bucket(TimeSpan remaining)
        {
            switch (LocalizedFormatting.CountdownStateOf(remaining))
            {
                case CountdownState.Expired:
                    return -1L;
                case CountdownState.UnderMinute:
                    return 0L;
                default:
                    return LocalizedFormatting.CountdownMinutes(remaining);
            }
        }

        /// <summary>"Teklif bitişine 14 dk" / "Offer ends in 1 h 5 min" / "Süresi doldu".</summary>
        public static string Offer(TimeSpan remaining, CultureInfo culture, Func<string, string> line)
        {
            return Phrase(remaining, culture, line, OpsContent.CountdownOfferEnds, OpsContent.CountdownExpired);
        }

        /// <summary>
        /// fb13: the time left alone, for a one-line head: "14 dk" / "1 h 5 min" / "1 dk'dan az"; empty once expired
        /// (the caller keeps its full line, "Süresi doldu").
        /// </summary>
        public static string Short(TimeSpan remaining, CultureInfo culture, Func<string, string> line)
        {
            if (line == null)
                return "";
            culture = culture ?? CultureInfo.InvariantCulture;
            switch (LocalizedFormatting.CountdownStateOf(remaining))
            {
                case CountdownState.Expired:
                    return "";
                case CountdownState.UnderMinute:
                    return MapDispatchCopy.Format(line(OpsContent.CountdownUnderMinute), LocalizedFormatting.Countdown(OneMinute, culture), culture);
                default:
                    return LocalizedFormatting.Countdown(remaining, culture);
            }
        }

        /// <summary>
        /// fb14 (owner test): the time left named as the offer's, for the phone's one-line head: "Teklif 14 dk" /
        /// "Offer 14 min" / "Angebot 14 Min." / "Teklif 1 dk'dan az"; empty once expired, as <see cref="Short"/>.
        /// </summary>
        public static string OfferShort(TimeSpan remaining, CultureInfo culture, Func<string, string> line)
        {
            var value = Short(remaining, culture, line);
            if (value.Length == 0)
                return "";
            return MapDispatchCopy.Format(line(OpsContent.CountdownOfferShort), value, culture ?? CultureInfo.InvariantCulture);
        }

        /// <summary>"Yeni işler 7 dk sonra" / "New jobs in 7 min"; "Yeni işler birazdan" in the last minute and once due.</summary>
        public static string NextJobs(TimeSpan remaining, CultureInfo culture, Func<string, string> line)
        {
            if (line == null)
                return "";
            culture = culture ?? CultureInfo.InvariantCulture;
            return LocalizedFormatting.CountdownStateOf(remaining) == CountdownState.Expired || remaining < OneMinute
                ? line(OpsContent.JobsNextSoon) ?? ""
                : MapDispatchCopy.Format(line(OpsContent.JobsNext), LocalizedFormatting.Countdown(remaining, culture), culture);
        }

        /// <summary>"Varışa 14 dk" / "Arrives in 1 h 5 min" / "Varmak üzere".</summary>
        public static string Arrival(TimeSpan remaining, CultureInfo culture, Func<string, string> line)
        {
            return Phrase(remaining, culture, line, OpsContent.CountdownArrival, OpsContent.CountdownArrivalDue);
        }

        /// <summary>
        /// The arrival countdown with the Türkiye clock time of the backend's UTC arrival, for detail screens
        /// (owner decision, fb3): "Varışa 12 dk (17:42)", "Arrives in 12 min (5:42 PM)". Once due only
        /// "Varmak üzere" shows. The clock time is UTC+3 (<see cref="LocalizedFormatting.GameUtcOffset"/>), never the
        /// device time zone.
        /// </summary>
        public static string ArrivalWithClock(DateTime arrivalUtc, CultureInfo culture, Func<string, string> line)
        {
            if (line == null)
                return "";
            culture = culture ?? CultureInfo.InvariantCulture;
            var remaining = ClientServerClock.Until(arrivalUtc);
            return WithClock(Arrival(remaining, culture, line), remaining, arrivalUtc, culture, line);
        }

        /// <summary>
        /// The same beside a label that already says "Arrival" (2 January 2027: in German the line ran onto the picture):
        /// "12 dk (17:42)", "12 Min. (17:42)", and "Varmak üzere" once due.
        /// </summary>
        public static string LeftWithClock(DateTime arrivalUtc, CultureInfo culture, Func<string, string> line)
        {
            if (line == null)
                return "";
            culture = culture ?? CultureInfo.InvariantCulture;
            var remaining = ClientServerClock.Until(arrivalUtc);
            var state = LocalizedFormatting.CountdownStateOf(remaining);
            var text = state == CountdownState.Expired ? line(OpsContent.CountdownArrivalDue) ?? ""
                : state == CountdownState.UnderMinute ? UnderMinute(culture, line)
                : LocalizedFormatting.Countdown(remaining, culture);
            return WithClock(text, remaining, arrivalUtc, culture, line);
        }

        static string WithClock(string text, TimeSpan remaining, DateTime arrivalUtc, CultureInfo culture, Func<string, string> line)
        {
            if (text.Length == 0 || LocalizedFormatting.CountdownStateOf(remaining) == CountdownState.Expired)
                return text;
            return MapDispatchCopy.Format(line(OpsContent.CountdownArrivalClock), text, LocalizedFormatting.GameClockTime(arrivalUtc, culture), culture);
        }

        /// <summary>"{0}'dan az" with {0} = "1 dk": the copy holds no digits, the number is formatted.</summary>
        static string UnderMinute(CultureInfo culture, Func<string, string> line)
        {
            return MapDispatchCopy.Format(line(OpsContent.CountdownUnderMinute), LocalizedFormatting.Countdown(OneMinute, culture), culture);
        }

        static string Phrase(TimeSpan remaining, CultureInfo culture, Func<string, string> line, string formatKey, string doneKey)
        {
            if (line == null)
                return "";
            culture = culture ?? CultureInfo.InvariantCulture;
            switch (LocalizedFormatting.CountdownStateOf(remaining))
            {
                case CountdownState.Expired:
                    return line(doneKey) ?? "";
                case CountdownState.UnderMinute:
                    return MapDispatchCopy.Format(line(formatKey), UnderMinute(culture, line), culture);
                default:
                    return MapDispatchCopy.Format(line(formatKey), LocalizedFormatting.Countdown(remaining, culture), culture);
            }
        }
    }
}
