using System;
using System.Globalization;
using System.Text.RegularExpressions;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner decision after the third Unity test (fb3): an arrival is a countdown everywhere ("Varışa 12 dk"), and
    /// detail screens add the Türkiye clock time ("Varışa 12 dk (17:42)"). Türkiye time is UTC+3 all year, taken
    /// from the backend's UTC value, never from the device time zone. No raw UTC/ISO date reaches the player.
    /// </summary>
    public sealed class OwnerFeedback3Tests
    {
        static readonly CultureInfo Turkish = LocalizedFormatting.CultureForLocale(LocaleCodes.Turkish);
        static readonly CultureInfo English = LocalizedFormatting.CultureForLocale(LocaleCodes.English);
        static readonly CultureInfo German = LocalizedFormatting.CultureForLocale(LocaleCodes.German);
        static readonly DateTime Server = new DateTime(2026, 12, 12, 14, 30, 0, DateTimeKind.Utc);
        static readonly Regex IsoLike = new Regex(@"\d{4}-\d{2}-\d{2}|T\d{2}:\d{2}|Z\b|UTC|\d{1,2}[./]\d{1,2}[./]\d{2,4}");

        GameObject _root;
        DateTime _now;
        Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            ClientServerClock.ResetForTests();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _resolve = MapDispatchCard.Resolve;
            _now = Server;
            ClientServerClock.DeviceUtc = () => _now;
            MapDispatchDemo.UseClockForTests(() => _now);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatchCard.Resolve = _resolve;
            MapDispatchDemo.UseClockForTests(null);
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            ClientServerClock.ResetForTests();
        }

        [Test]
        public void GameClock_IsTurkeyTimeUtcPlusThreeInTheLanguagePattern()
        {
            Assert.AreEqual(TimeSpan.FromHours(3), LocalizedFormatting.GameUtcOffset);
            var utc = new DateTime(2026, 12, 12, 14, 42, 0, DateTimeKind.Utc);
            Assert.AreEqual("17:42", LocalizedFormatting.GameClockTime(utc, Turkish));
            Assert.AreEqual("17:42", LocalizedFormatting.GameClockTime(utc, German));
            Assert.AreEqual(new DateTime(2026, 12, 12, 17, 42, 0).ToString("t", English), LocalizedFormatting.GameClockTime(utc, English));
            // Past midnight in Türkiye while it is still the evening before in UTC.
            Assert.AreEqual("01:30", LocalizedFormatting.GameClockTime(new DateTime(2026, 12, 12, 22, 30, 0, DateTimeKind.Utc), Turkish));
            // Summer: Türkiye has no daylight saving time, still UTC+3.
            Assert.AreEqual("12:00", LocalizedFormatting.GameClockTime(new DateTime(2026, 7, 1, 9, 0, 0, DateTimeKind.Utc), Turkish));
        }

        [Test]
        public void GameClock_ComesFromTheBackendUtcValueNotTheDeviceZone()
        {
            // The backend sends "…Z"; parsed, it is UTC and the clock adds three hours, whatever the device zone is.
            Assert.IsTrue(MapCountdownCopy.TryUtc("2026-12-12T14:42:00.000Z", out var utc));
            Assert.AreEqual(DateTimeKind.Utc, utc.Kind);
            Assert.AreEqual("17:42", LocalizedFormatting.GameClockTime(utc, Turkish));
            // An offset in the ISO value is honoured: 17:42+03:00 is the same instant.
            Assert.IsTrue(MapCountdownCopy.TryUtc("2026-12-12T17:42:00+03:00", out var offset));
            Assert.AreEqual("17:42", LocalizedFormatting.GameClockTime(offset, Turkish));
        }

        [Test]
        public void ArrivalWithClock_ReadsCountdownAndTurkeyTimeInEveryLanguage()
        {
            var arrival = Server.AddMinutes(12);
            Assert.AreEqual("Varışa 12 dk (17:42)", MapCountdownCopy.ArrivalWithClock(arrival, Turkish, Copy("tr")));
            Assert.AreEqual("Ankunft in 12 Min. (17:42)", MapCountdownCopy.ArrivalWithClock(arrival, German, Copy("de")));
            Assert.AreEqual(
                "Arrives in 12 min (" + new DateTime(2026, 12, 12, 17, 42, 0).ToString("t", English) + ")",
                MapCountdownCopy.ArrivalWithClock(arrival, English, Copy("en")));

            Assert.AreEqual("Varışa 1 dk'dan az (17:30)", MapCountdownCopy.ArrivalWithClock(Server.AddSeconds(30), Turkish, Copy("tr")));
            // Once due, only "arriving now": a clock time in the past would read as a mistake.
            Assert.AreEqual("Varmak üzere", MapCountdownCopy.ArrivalWithClock(Server.AddMinutes(-3), Turkish, Copy("tr")));
        }

        /// <summary>2 Jan 2027: beside the label "Arrival" the words "arrives in" are not said twice; in German they ran onto the picture.</summary>
        [Test]
        public void LeftWithClock_IsTheCountdownAndTurkeyTimeAlone()
        {
            var arrival = Server.AddMinutes(12);
            Assert.AreEqual("12 dk (17:42)", MapCountdownCopy.LeftWithClock(arrival, Turkish, Copy("tr")));
            Assert.AreEqual("12 Min. (17:42)", MapCountdownCopy.LeftWithClock(arrival, German, Copy("de")));
            Assert.AreEqual("1 dk'dan az (17:30)", MapCountdownCopy.LeftWithClock(Server.AddSeconds(30), Turkish, Copy("tr")));
            Assert.AreEqual("Varmak üzere", MapCountdownCopy.LeftWithClock(Server.AddMinutes(-3), Turkish, Copy("tr")));
        }

        [Test]
        public void ArrivalWithClock_CountsByTheBackendClock()
        {
            // The device clock is 10 minutes behind the backend: the countdown follows the backend's serverTime.
            _now = Server.AddMinutes(-10);
            ClientServerClock.Observe("2026-12-12T14:30:00.000Z");
            Assert.AreEqual("Varışa 12 dk (17:42)", MapCountdownCopy.ArrivalWithClock(Server.AddMinutes(12), Turkish, Copy("tr")));
        }

        [Test]
        public void RouteCard_RunningDeliveryAndReroutesShowCountdownsWithTurkeyTimeAndNoRawDate()
        {
            // The card formats with the selected language's culture and reads its lines through Resolve: both Turkish
            // here, or the Editor's language (English: "3 min (5:33 PM)") would mix into the Turkish lines.
            var previous = LocalizationSettings.SelectedLocale;
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.Turkish), "the Turkish locale is available");
            Assert.AreEqual(LocaleCodes.Turkish, LocaleService.CurrentCode);
            try
            {
                MapDispatchCard.Resolve = Copy("tr");
                MapDispatchDemo.Begin();
                var card = Card();
                MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-shortest");
                Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
                var accepted = Job(MapDispatchDemo.JobYalova);
                MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
                card.Present(accepted, MapDispatch.Road, true);
                Assert.IsTrue(card.TapDepart());
                card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);

                var arrival = card.ArrivalText;
                StringAssert.IsMatch(@"^Varışa .+ \(\d{2}:\d{2}\)$", arrival);
                Assert.IsFalse(IsoLike.IsMatch(arrival), arrival);

                _now = Server.AddSeconds(MapDispatchDemo.DelayAfterSeconds + 1d);
                MapDispatchDemo.Advance();
                card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
                Assert.IsTrue(card.TapChangeRoute());
                card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
                Assert.Greater(card.RerouteOptionCount, 0);
                for (var i = 0; i < card.RerouteOptionCount; i++)
                {
                    var title = card.RerouteTitle(i);
                    StringAssert.IsMatch(@"Varışa .+ \(\d{2}:\d{2}\)$", title);
                    Assert.IsFalse(IsoLike.IsMatch(title), title);
                }
            }
            finally
            {
                if (previous != null)
                    LocalizationSettings.SelectedLocale = previous;
            }
        }

        [Test]
        public void RouteCard_RepaintsWhenTheShownMinuteChanges()
        {
            MapDispatchCard.Resolve = Copy("tr");
            MapDispatchDemo.Begin();
            var card = Card();
            MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-shortest");
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            var accepted = Job(MapDispatchDemo.JobYalova);
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            card.Present(accepted, MapDispatch.Road, true);
            Assert.IsTrue(card.TapDepart());
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            Assert.IsFalse(card.CountdownChanged(), "nothing changed yet");
            _now = Server.AddSeconds(61d);
            Assert.IsTrue(card.CountdownChanged(), "a minute later the countdown reads differently");
        }

        MapDispatchCard Card()
        {
            _root = new GameObject("RouteCardRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(640f, 900f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return MapDispatchCard.Create(_root.transform, font, null);
        }

        static MapJobsItem Job(string id)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(id, out var item), id);
            return item;
        }

        static Func<string, string> Copy(string code)
        {
            return key =>
            {
                for (var i = 0; i < OpsContent.Lines.Length; i++)
                {
                    var line = OpsContent.Lines[i];
                    if (line.Key != key)
                        continue;
                    return code == "tr" ? line.Turkish : code == "de" ? line.German : line.English;
                }

                return "";
            };
        }
    }
}
