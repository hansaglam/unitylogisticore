using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace LogistiCore.Tests
{
    /// <summary>
    /// "Your truck is arriving" on the phone: which notifications the arrivals make (together, three a day, never at night),
    /// what is handed to the phone when the player leaves, and what is taken back. Türkiye is three hours ahead of UTC.
    /// </summary>
    public sealed class ArrivalNoticeTests
    {
        sealed class Phone : IDeviceNotifications
        {
            public readonly SortedDictionary<int, string> Waiting = new SortedDictionary<int, string>();
            public int Clears;
            public int Asks;
            public Action<bool> Answer;
            public bool Available { get; set; } = true;
            public string OpenedWith { get; set; } = "";

            public void RequestPermission(Action<bool> done)
            {
                Asks++;
                Answer = done;
            }

            public void Pump()
            {
            }

            public void Schedule(int slot, string channelName, string title, string text, TimeSpan wait, string mark)
            {
                Assert.IsFalse(Waiting.ContainsKey(slot), "the old one was taken back first");
                Assert.Greater(wait, TimeSpan.Zero);
                Waiting[slot] = (int)wait.TotalMinutes + " " + title + " | " + text;
            }

            public bool Blocked { get; set; }
            public int SettingsOpened;
            public void OpenSettings() => SettingsOpened++;

            public void Cancel(int slot) => Waiting.Remove(slot);
            public void Clear(int slot) => Clears++;
        }

        /// <summary>A build without Firebase Cloud Messaging.</summary>
        sealed class NoMessaging : INotificationPlatform
        {
            public bool Available => false;
            public void Start(Action opened) => Assert.Fail("messaging must not start");
            public void RequestPermission(Action<bool> done) => Assert.Fail("messaging must not ask");
            public void Subscribe(string topic) => Assert.Fail("no topic");
            public void Unsubscribe(string topic) => Assert.Fail("no topic");
        }

        /// <summary>Noon in Türkiye.</summary>
        static readonly DateTime Noon = new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc);

        DateTime _now;
        Phone _phone;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Speak(LocaleCodes.Turkish);
            FirebaseClient.ResetForTests();
            MapDispatch.ResetForTests();
            MapRoadDeliveryStore.ClearOverride();
            MapRoadDeliveryStore.ClearTrusted();
            MapArrivalNotices.ResetForTests();
            AppNotifications.ResetForTests();
            _phone = new Phone();
            AppNotifications.UsePlatformForTests(new NoMessaging(), _phone);
            _now = Noon;
            ClientServerClock.ResetForTests();
            ClientServerClock.DeviceUtc = () => _now;
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatch.ResetForTests();
            MapRoadDeliveryStore.ClearTrusted();
            MapArrivalNotices.ResetForTests();
            AppNotifications.ResetForTests();
            ClientServerClock.ResetForTests();
            FirebaseClient.ResetForTests();
            Speak(LocaleCodes.English);
        }

        static void Speak(string code)
        {
            Assert.IsTrue(LocaleService.TrySelect(code));
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
        }

        void TurnOn()
        {
            AppNotifications.Accept();
            Assert.AreEqual(1, _phone.Asks, "the phone's own prompt");
            _phone.Answer(true);
            Assert.IsTrue(AppNotifications.Enabled);
        }

        static MapRoadDeliveryItem Truck(string id, string cityId, DateTime arrival, bool arrived = false)
        {
            return new MapRoadDeliveryItem(id, "c-" + id, MapRoadLifecycle.Active, "ankara", cityId, "truck-" + id, arrival.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"), arrived);
        }

        static void Read(params MapRoadDeliveryItem[] trucks)
        {
            Assert.IsTrue(MapRoadDeliveryStore.TryApplyTrusted(new MapRoadDeliverySnapshot(
                trucks.Length > 0 ? MapRoadDeliveryStatus.Ready : MapRoadDeliveryStatus.Empty, trucks, "", false)));
        }

        static List<ArrivalNotice> Plan(List<DateTime> told, params DateTime[] arrivals)
        {
            var list = new List<KeyValuePair<DateTime, string>>();
            foreach (var arrival in arrivals)
                list.Add(new KeyValuePair<DateTime, string>(arrival, "izmir"));
            var plan = new List<ArrivalNotice>();
            MapArrivalNotices.Plan(list, told, plan);
            return plan;
        }

        [Test]
        public void Plan_TrucksThatArriveTogetherShareOne()
        {
            var plan = Plan(new List<DateTime>(), Noon.AddMinutes(40), Noon.AddMinutes(10), Noon.AddMinutes(24), Noon.AddMinutes(26));
            Assert.AreEqual(2, plan.Count);
            Assert.AreEqual(2, plan[0].Trucks);
            Assert.AreEqual(Noon.AddMinutes(24).AddSeconds(5), plan[0].At, "when both are there");
            Assert.AreEqual(2, plan[1].Trucks);
            Assert.AreEqual(Noon.AddMinutes(40).AddSeconds(5), plan[1].At);
        }

        [Test]
        public void Plan_AtMostThreeADayWithTheOnesAlreadyShown()
        {
            var arrivals = new[] { Noon.AddHours(1), Noon.AddHours(2), Noon.AddHours(3), Noon.AddHours(4), Noon.AddHours(5) };
            Assert.AreEqual(3, Plan(new List<DateTime>(), arrivals).Count);
            var plan = Plan(new List<DateTime> { Noon.AddHours(-1), Noon.AddHours(-20) }, arrivals);
            Assert.AreEqual(2, plan.Count, "yesterday's does not count");
            Assert.AreEqual(Noon.AddHours(1).AddSeconds(5), plan[0].At, "the first ones");
        }

        [Test]
        public void Plan_AnArrivalAtNightIsToldInTheMorning()
        {
            // 22:30, 03:00 and 08:50 in Türkiye: one notification at nine. 21:30 still sounds.
            var plan = Plan(new List<DateTime>(), Noon.AddHours(9.5), Noon.AddHours(10.5), Noon.AddHours(15), Noon.AddHours(20).AddMinutes(50));
            Assert.AreEqual(2, plan.Count);
            Assert.AreEqual(Noon.AddHours(9.5).AddSeconds(5), plan[0].At);
            Assert.AreEqual(Noon.AddHours(21), plan[1].At, "09:00 in Türkiye");
            Assert.AreEqual(3, plan[1].Trucks);
            Assert.AreEqual(Noon, MapArrivalNotices.Awake(Noon));
        }

        [Test]
        public void Leave_HandsTheComingArrivalsToThePhone()
        {
            Read(Truck("a", "izmir", Noon.AddMinutes(30)), Truck("b", "bursa", Noon.AddHours(2)), Truck("c", "konya", Noon.AddHours(2).AddMinutes(5)),
                Truck("d", "ankara", Noon.AddMinutes(-1), true));
            MapArrivalNotices.Leave();
            Assert.AreEqual(0, _phone.Waiting.Count, "the player has not turned them on");
            TurnOn();
            MapArrivalNotices.Leave();
            CollectionAssert.AreEqual(new[] { "30 Tırın varıyor | İzmir · Ödülünü almaya gel", "125 2 tırın varıyor | Ödüllerini almaya gel" }, _phone.Waiting.Values);

            MapArrivalNotices.Leave();
            Assert.AreEqual(2, _phone.Waiting.Count, "leaving again replaces them");
            Read(Truck("b", "bursa", Noon.AddHours(2)));
            MapArrivalNotices.Leave();
            CollectionAssert.AreEqual(new[] { "120 Tırın varıyor | Bursa · Ödülünü almaya gel" }, _phone.Waiting.Values);
            AppNotifications.SetEnabled(false);
            MapArrivalNotices.Leave();
            Assert.AreEqual(0, _phone.Waiting.Count, "off takes them back");
        }

        [Test]
        public void Return_CountsWhatWasShown_AndAShortVisitKeepsTheRest()
        {
            TurnOn();
            Read(Truck("a", "izmir", Noon.AddHours(1)), Truck("b", "bursa", Noon.AddHours(2)), Truck("c", "konya", Noon.AddHours(3)), Truck("d", "ankara", Noon.AddHours(4)));
            MapArrivalNotices.Leave();
            Assert.AreEqual(3, _phone.Waiting.Count);

            // The game was closed, two were shown, and it starts again without having read the deliveries yet.
            _now = Noon.AddHours(2.5);
            MapArrivalNotices.UseSavedForTests();
            MapRoadDeliveryStore.ClearTrusted();
            MapArrivalNotices.Begin();
            Assert.AreEqual(MapArrivalNotices.Slots, _phone.Clears, "they leave the phone's list");
            MapArrivalNotices.Leave();
            Assert.AreEqual(3, _phone.Waiting.Count, "nothing is known yet: the last plan stays");
            Read(Truck("c", "konya", Noon.AddHours(3)), Truck("d", "ankara", Noon.AddHours(4)));
            MapArrivalNotices.Leave();
            Assert.AreEqual(1, _phone.Waiting.Count, "two of today's three were shown");
        }

        [Test]
        public void WhatCameDueInFrontOfThePlayer_IsNotCounted()
        {
            TurnOn();
            Read(Truck("a", "izmir", Noon.AddHours(1)), Truck("b", "bursa", Noon.AddHours(2)), Truck("c", "konya", Noon.AddHours(3)), Truck("d", "ankara", Noon.AddHours(4)));
            MapArrivalNotices.Leave();
            MapArrivalNotices.Return();
            _now = Noon.AddHours(2.5);
            MapArrivalNotices.Leave();
            Assert.AreEqual(2, _phone.Waiting.Count, "both of the rest");
        }

        [Test]
        public void AnotherPlayer_IsNotToldAboutTheLastOnesTrucks()
        {
            TurnOn();
            Read(Truck("a", "izmir", Noon.AddHours(1)));
            MapArrivalNotices.Leave();
            MapDeliveryClaim.SignOut();
            Assert.AreEqual(1, _phone.Waiting.Count, "a start before the sign-in is known changes nothing");
            MapDeliveryClaim.HandleAuth("uid-a", default, null);
            Assert.AreEqual(1, _phone.Waiting.Count);
            MapDeliveryClaim.HandleAuth("uid-b", default, null);
            Assert.AreEqual(0, _phone.Waiting.Count);

            MapArrivalNotices.Leave();
            Assert.AreEqual(1, _phone.Waiting.Count);
            MapDeliveryClaim.SignOut();
            Assert.AreEqual(0, _phone.Waiting.Count);
        }

        [Test]
        public void DemoTrucks_AreNeverAnnounced()
        {
            TurnOn();
            MapDispatchDemo.Begin();
            Read(Truck("a", "izmir", Noon.AddHours(1)));
            MapArrivalNotices.Leave();
            Assert.AreEqual(0, _phone.Waiting.Count);
        }

        [Test]
        public void ATapOnOne_OpensTheMapOnce()
        {
            for (var i = 0; i < 40; i++)
                AppNotifications.Tick(LocaleCodes.Turkish);
            Assert.IsFalse(AppNotifications.TakeOpened());
            _phone.OpenedWith = "1798000000";
            AppNotifications.Tick(LocaleCodes.Turkish);
            Assert.IsFalse(AppNotifications.TakeOpened(), "looked for only after a return");
            for (var visit = 0; visit < 2; visit++)
            {
                AppNotifications.Returned();
                for (var i = 0; i < 40; i++)
                    AppNotifications.Tick(LocaleCodes.Turkish);
                Assert.AreEqual(visit == 0, AppNotifications.TakeOpened(), "the same tap counts once");
            }
        }

        [TestCase(LocaleCodes.English, "Your truck is arriving", "İzmir · Come and collect your reward", "3 trucks are arriving", "Come and collect your rewards")]
        [TestCase(LocaleCodes.Turkish, "Tırın varıyor", "İzmir · Ödülünü almaya gel", "3 tırın varıyor", "Ödüllerini almaya gel")]
        [TestCase(LocaleCodes.German, "Dein Lkw kommt an", "İzmir · Hol dir deine Belohnung", "3 Lkw kommen an", "Hol dir deine Belohnungen")]
        public void Words(string code, string one, string oneBody, string many, string manyBody)
        {
            Speak(code);
            var single = new ArrivalNotice(Noon, 1, "izmir");
            var several = new ArrivalNotice(Noon, 3, "izmir");
            Assert.AreEqual(one, MapArrivalNotices.Title(single));
            Assert.AreEqual(oneBody, MapArrivalNotices.Body(single));
            Assert.AreEqual(many, MapArrivalNotices.Title(several));
            Assert.AreEqual(manyBody, MapArrivalNotices.Body(several));
        }

        [Test]
        public void Phone_AsksNothingByItselfAndNeedsNoSpecialPermission()
        {
            Assert.IsTrue(DeviceNotifications.On(true, false));
            Assert.IsFalse(DeviceNotifications.On(false, false));
            Assert.IsFalse(DeviceNotifications.On(true, true));
            var settings = System.IO.File.ReadAllText("ProjectSettings/NotificationsSettings.asset");
            Assert.AreEqual("False", Value(settings, "UnityNotificationRequestAuthorizationOnAppLaunch"), "iOS asks only after our explainer");
            Assert.AreEqual("0", Value(settings, "UnityNotificationAndroidScheduleExactAlarms"), "no exact-alarm permission");
            StringAssert.Contains(DeviceNotifications.SmallIcon, settings);
        }

        /// <summary>
        /// The phone notes, item 9: with Firebase's activity as the launcher the package found no activity to open from a
        /// notification ("Multiple choices for activity"), did not start and scheduled nothing. It is told by name.
        /// </summary>
        [Test]
        public void Android_ANotificationOpensTheActivityTheGameStartsWith()
        {
            var manifest = new System.Xml.XmlDocument();
            manifest.Load("Assets/Plugins/Android/AndroidManifest.xml");
            var names = new System.Xml.XmlNamespaceManager(manifest.NameTable);
            names.AddNamespace("android", "http://schemas.android.com/apk/res/android");
            var launcher = manifest.SelectSingleNode("//activity[intent-filter/category/@android:name='android.intent.category.LAUNCHER']/@android:name", names);
            Assert.NotNull(launcher);
            var settings = System.IO.File.ReadAllText("ProjectSettings/NotificationsSettings.asset");
            Assert.AreEqual("True", Value(settings, "UnityNotificationAndroidUseCustomActivity"));
            Assert.AreEqual(launcher.Value, Value(settings, "UnityNotificationAndroidCustomActivityString"));
        }

        /// <summary>
        /// The phone notes, item 9, iPhone: Firebase's own request ends with Apple's push registration, not with the
        /// player's answer, so a yes could stay "off" and a wait could never end. The phone itself is asked.
        /// </summary>
        [Test]
        public void TheAnswerIsThePhones_NotThePushRegistrations()
        {
            var push = new NeverAnswers();
            AppNotifications.UsePlatformForTests(push, _phone);
            AppNotifications.Accept();
            Assert.AreEqual(1, _phone.Asks);
            Assert.AreEqual(0, push.Requests, "nothing of Firebase's before the player's yes");
            _phone.Answer(true);
            Assert.IsTrue(AppNotifications.Enabled);
            Assert.IsFalse(AppNotifications.Asking, "the push registration is not waited for");
            Assert.AreEqual(1, push.Requests, "announcements still register");
            CollectionAssert.IsNotEmpty(push.Topics);

            push = new NeverAnswers();
            AppNotifications.ResetForTests();
            AppNotifications.UsePlatformForTests(push, _phone);
            AppNotifications.Accept();
            _phone.Answer(false);
            Assert.IsFalse(AppNotifications.Enabled);
            Assert.AreEqual(0, push.Requests);
        }

        sealed class NeverAnswers : INotificationPlatform
        {
            public readonly List<string> Topics = new List<string>();
            public int Requests;
            public bool Available => true;
            public void Start(Action opened)
            {
            }

            public void RequestPermission(Action<bool> done) => Requests++;
            public void Subscribe(string topic) => Topics.Add(topic);
            public void Unsubscribe(string topic) => Topics.Remove(topic);
        }

        [Test]
        public void BlockedByThePhone_TheSwitchSaysSoAndOpensThePhonesSettings()
        {
            TurnOn();
            Assert.IsFalse(AppNotifications.BlockedByPhone);
            _phone.Blocked = true;
            AppNotifications.Returned();
            Assert.IsTrue(AppNotifications.BlockedByPhone, "turned off in the phone's own settings");
            AppNotifications.Switch();
            Assert.AreEqual(1, _phone.SettingsOpened, "nothing else in the game can turn them on");
            Assert.IsTrue(AppNotifications.Enabled, "the player's own choice stays");
            _phone.Blocked = false;
            AppNotifications.Returned();
            Assert.IsFalse(AppNotifications.BlockedByPhone);
            AppNotifications.Switch();
            Assert.IsFalse(AppNotifications.Enabled, "an ordinary switch again");
        }

        [Test]
        public void RefusedByThePhone_TheNextTapOpensItsSettings_AndComingBackTurnsThemOn()
        {
            AppNotifications.Switch();
            _phone.Blocked = true;
            _phone.Answer(false);
            Assert.IsFalse(AppNotifications.Enabled);
            Assert.IsTrue(AppNotifications.BlockedByPhone, "a tap that did nothing would look broken");
            AppNotifications.Switch();
            Assert.AreEqual(1, _phone.SettingsOpened);
            AppNotifications.Returned();
            Assert.IsTrue(AppNotifications.BlockedByPhone, "came back without allowing them");
            _phone.Blocked = false;
            AppNotifications.Returned();
            _phone.Answer(true);
            Assert.IsTrue(AppNotifications.Enabled, "what the player asked for before leaving");
            Assert.IsFalse(AppNotifications.BlockedByPhone);
        }

        /// <summary>The package keeps its settings as a list of keys and a list of values beside it.</summary>
        static string Value(string settings, string key)
        {
            var lists = System.Text.RegularExpressions.Regex.Matches(settings, "\\[([^\\]{}]*)\\]");
            for (var i = 0; i + 1 < lists.Count; i += 2)
            {
                var keys = lists[i].Groups[1].Value.Split(',');
                for (var k = 0; k < keys.Length; k++)
                {
                    if (keys[k].Trim().Trim('"') == key)
                        return lists[i + 1].Groups[1].Value.Split(',')[k].Trim().Trim('"');
                }
            }

            return null;
        }
    }

    /// <summary>Crash reports (Firebase Crashlytics) stay off until the live launch, and the iOS build step cannot stop a build.</summary>
    public sealed class CrashReportTests
    {
        [Test]
        public void OnlyTheLiveProjectWithTheOwnersSwitch()
        {
            Assert.IsFalse(ClientLaunchSwitches.CrashReports, "off in the repo until the owner opens it");
            foreach (ClientConnectionDecision decision in Enum.GetValues(typeof(ClientConnectionDecision)))
            {
                Assert.IsFalse(CrashReports.Wanted(false, decision));
                Assert.AreEqual(decision == ClientConnectionDecision.ConnectToProduction, CrashReports.Wanted(true, decision), decision.ToString());
            }
        }

        [Test]
        public void IosSymbols_WarnWithoutTheOwnersFile()
        {
            StringAssert.Contains("FirebaseCrashlytics/run", IosCrashSymbols.Script, "the package looks for this before it adds its own step");
            var guard = IosCrashSymbols.Script.IndexOf("exit 0", StringComparison.Ordinal);
            Assert.Greater(guard, 0);
            Assert.Less(guard, IosCrashSymbols.Script.IndexOf("\"$RUN\" -gsp", StringComparison.Ordinal));
            StringAssert.DoesNotContain("exit 1", IosCrashSymbols.Script);
        }
    }
}
