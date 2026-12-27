using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>One notification to come: when, how many trucks it speaks for, and where the first one is.</summary>
    internal readonly struct ArrivalNotice
    {
        public ArrivalNotice(DateTime at, int trucks, string cityId)
        {
            At = at;
            Trucks = trucks;
            CityId = cityId;
        }

        public DateTime At { get; }
        public int Trucks { get; }
        public string CityId { get; }
    }

    /// <summary>
    /// "Your truck is arriving" while the game is closed (owner, 27 Dec). When the player leaves, the arrivals the backend
    /// gave (<c>expectedArrivalAt</c>) are handed to the phone, which shows them at their time; on return the rest is kept
    /// until the player leaves again. Only the player who turned notifications on, only the signed-in company's trucks (never
    /// the demo's), and nothing while the game is in front.
    /// <para>
    /// Quiet by rule: trucks that arrive within a quarter of an hour share one notification, there are at most three a day,
    /// and an arrival at night is told in the morning (Türkiye time, as everywhere in the game). A delay the backend had
    /// not told yet can still move the arrival, so the words are "is arriving", never "your reward is ready".
    /// </para>
    /// </summary>
    internal static class MapArrivalNotices
    {
        internal const string PlannedKey = "logisticore.notify.arrivals";
        internal const string ToldKey = "logisticore.notify.told";

        /// <summary>Slots on the phone: a day's three and the next day's.</summary>
        internal const int Slots = 6;
        internal const int PerDay = 3;
        internal static readonly TimeSpan Together = TimeSpan.FromMinutes(15);

        /// <summary>Türkiye time: from the evening hour to the morning hour nothing sounds.</summary>
        internal const int QuietFrom = 22;
        internal const int QuietUntil = 9;

        /// <summary>The server's clock is only estimated between reads: a moment after the countdown's end.</summary>
        static readonly TimeSpan Grace = TimeSpan.FromSeconds(5);

        static readonly List<DateTime> Planned = new List<DateTime>(Slots);
        static readonly List<DateTime> Told = new List<DateTime>(Slots);
        static readonly List<KeyValuePair<DateTime, string>> Arrivals = new List<KeyValuePair<DateTime, string>>();
        static readonly List<ArrivalNotice> Notices = new List<ArrivalNotice>(Slots);
        static bool _loaded;
        static bool _begun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Planned.Clear();
            Told.Clear();
            _loaded = false;
            _begun = false;
        }

        internal static void ResetForTests()
        {
            Reset();
            PlayerPrefs.DeleteKey(PlannedKey);
            PlayerPrefs.DeleteKey(ToldKey);
        }

        /// <summary>As after a new start: only what was saved is known.</summary>
        internal static void UseSavedForTests()
        {
            Reset();
        }

        /// <summary>Every frame, once per start: <see cref="Return"/>.</summary>
        internal static void Begin()
        {
            if (_begun)
                return;
            _begun = true;
            Return();
        }

        /// <summary>The game starts or comes back: what was shown meanwhile is counted and cleared from the phone's list.</summary>
        internal static void Return()
        {
            var device = AppNotifications.Device;
            if (!device.Available)
                return;
            Load();
            var now = ClientServerClock.UtcNow;
            var shown = false;
            for (var i = Planned.Count - 1; i >= 0; i--)
            {
                if (Planned[i] > now)
                    continue;
                Told.Add(Planned[i]);
                Planned.RemoveAt(i);
                shown = true;
            }

            if (!shown)
                return;
            for (var i = 0; i < Slots; i++)
                device.Clear(i);
            Save();
        }

        /// <summary>The player leaves: the coming arrivals go to the phone. Before the deliveries were read the last plan stays.</summary>
        internal static void Leave()
        {
            var device = AppNotifications.Device;
            if (!device.Available)
                return;
            Load();
            if (!AppNotifications.Enabled)
            {
                Forget();
                return;
            }

            // What came due while the game was in front was not shown.
            var now = ClientServerClock.UtcNow;
            Planned.RemoveAll(time => time <= now);
            var road = MapRoadDeliveryStore.Current;
            if (road.Synthetic || MapDispatch.Demo || (road.Status != MapRoadDeliveryStatus.Ready && road.Status != MapRoadDeliveryStatus.Empty))
                return;
            Arrivals.Clear();
            for (var i = 0; road.Items != null && i < road.Items.Length; i++)
            {
                var item = road.Items[i];
                if (item.Lifecycle == MapRoadLifecycle.Active && !item.ArrivalReady
                    && MapCountdownCopy.TryUtc(item.ExpectedArrivalAt, out var arrival) && arrival > now)
                    Arrivals.Add(new KeyValuePair<DateTime, string>(arrival, item.DestinationCityId));
            }

            Plan(Arrivals, Told, Notices);
            for (var i = 0; i < Slots; i++)
                device.Cancel(i);
            Planned.Clear();
            for (var i = 0; i < Notices.Count; i++)
            {
                var notice = Notices[i];
                Planned.Add(notice.At);
                device.Schedule(i, Ops(OpsContent.ArrivalNoticeChannel), Title(notice), Body(notice), notice.At - now, Stamp(notice.At));
            }

            Save();
        }

        /// <summary>Another player, or none: the last one's trucks are not announced.</summary>
        internal static void Forget()
        {
            Load();
            if (Planned.Count == 0)
                return;
            var device = AppNotifications.Device;
            for (var i = 0; device.Available && i < Slots; i++)
                device.Cancel(i);
            Planned.Clear();
            Save();
        }

        /// <summary>Which notifications the arrivals make, in order; <paramref name="told"/> counts against its day.</summary>
        internal static void Plan(List<KeyValuePair<DateTime, string>> arrivals, List<DateTime> told, List<ArrivalNotice> into)
        {
            into.Clear();
            arrivals.Sort((a, b) => a.Key.CompareTo(b.Key));
            var i = 0;
            while (i < arrivals.Count && into.Count < Slots)
            {
                var first = Awake(arrivals[i].Key + Grace);
                var at = first;
                var trucks = 0;
                var city = arrivals[i].Value;
                for (; i < arrivals.Count; i++)
                {
                    var next = Awake(arrivals[i].Key + Grace);
                    if (next - first > Together)
                        break;
                    at = next;
                    trucks++;
                }

                var day = Day(at);
                var today = 0;
                for (var t = 0; t < told.Count; t++)
                    today += Day(told[t]) == day ? 1 : 0;
                for (var n = 0; n < into.Count; n++)
                    today += Day(into[n].At) == day ? 1 : 0;
                if (today < PerDay)
                    into.Add(new ArrivalNotice(at, trucks, city));
            }
        }

        /// <summary>The time itself, or the morning after for a time at night.</summary>
        internal static DateTime Awake(DateTime utc)
        {
            var local = utc + LocalizedFormatting.GameUtcOffset;
            if (local.Hour >= QuietUntil && local.Hour < QuietFrom)
                return utc;
            var morning = local.Date.AddHours(QuietUntil);
            if (local.Hour >= QuietFrom)
                morning = morning.AddDays(1);
            return morning - LocalizedFormatting.GameUtcOffset;
        }

        static DateTime Day(DateTime utc)
        {
            return (utc + LocalizedFormatting.GameUtcOffset).Date;
        }

        internal static string Title(ArrivalNotice notice)
        {
            return notice.Trucks == 1
                ? Ops(OpsContent.ArrivalNoticeOne)
                : OverlayWidgets.Format(Ops(OpsContent.ArrivalNoticeMany), notice.Trucks.ToString("N0", LocaleService.CurrentCulture));
        }

        internal static string Body(ArrivalNotice notice)
        {
            return notice.Trucks == 1
                ? OverlayWidgets.Format(Ops(OpsContent.ArrivalNoticeOneBody), MapPackCopy.CityName(notice.CityId))
                : Ops(OpsContent.ArrivalNoticeManyBody);
        }

        static string Ops(string key)
        {
            return FacilityHud.Lookup(OpsContent.Table, key);
        }

        // ---------------------------------------------------------------- what the phone was given, across starts

        static string Stamp(DateTime utc)
        {
            return new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        }

        static void Save()
        {
            var today = Day(ClientServerClock.UtcNow);
            Told.RemoveAll(time => Day(time) < today);
            PlayerPrefs.SetString(PlannedKey, Write(Planned));
            PlayerPrefs.SetString(ToldKey, Write(Told));
            PlayerPrefs.Save();
        }

        static void Load()
        {
            if (_loaded)
                return;
            _loaded = true;
            Read(PlannedKey, Planned);
            Read(ToldKey, Told);
        }

        static string Write(List<DateTime> times)
        {
            var text = new StringBuilder();
            for (var i = 0; i < times.Count; i++)
                text.Append(i > 0 ? "," : "").Append(Stamp(times[i]));
            return text.ToString();
        }

        static void Read(string key, List<DateTime> into)
        {
            into.Clear();
            foreach (var part in PlayerPrefs.GetString(key, "").Split(','))
            {
                if (long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds < 253402300800L)
                    into.Add(DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime);
            }
        }
    }
}
