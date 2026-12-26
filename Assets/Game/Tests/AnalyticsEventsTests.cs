using System;
using System.Text.RegularExpressions;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 9 analytics facade (no package): event names and keys in Firebase's shape, session_start /
    /// session_return from the local last-session day, integer-only parameters (money in minor units),
    /// the in-memory debug sink, a failing sink never reaching the UI, and the UI hooks (guide, reward
    /// popup, tab bar). Also the day-9 performance guards that need no scene: the map strip's cached route
    /// line and the transport menu that no longer re-sorts the canvas every frame while hidden.
    /// </summary>
    public sealed class AnalyticsEventsTests
    {
        static readonly Regex NamePattern = new Regex("^[a-z][a-z0-9_]{0,39}$");
        static readonly DateTimeOffset Noon = new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);

        GameObject _root;
        bool _hadSeen;
        int _seenValue;

        [SetUp]
        public void SetUp()
        {
            _hadSeen = PlayerPrefs.HasKey(AppTutorial.SeenKey);
            _seenValue = PlayerPrefs.GetInt(AppTutorial.SeenKey, 0);
        }

        [TearDown]
        public void TearDown()
        {
            AppAnalytics.Restore();
            AppNavigation.BlockSceneLoad = false;
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
            _root = null;
            if (_hadSeen)
                PlayerPrefs.SetInt(AppTutorial.SeenKey, _seenValue);
            else
                PlayerPrefs.DeleteKey(AppTutorial.SeenKey);
            PlayerPrefs.Save();
        }

        // ---- Names and parameters ----

        [Test]
        public void NamesAndKeys_FitFirebaseRulesAndAreUnique()
        {
            // The basic v2.0 set (12), Ş12's hq_selected and city_unlocked (CITY_UNLOCK_CONTRACT §11) and the eleven
            // of the fuller set (owner, 25 Dec: where players stop and what they want to buy), store_purchase (the backend delivered)
            // and road_moment (26 Dec: which answer players like).
            Assert.AreEqual(27, AnalyticsNames.All.Length, "the v2.0 set");
            CollectionAssert.AllItemsAreUnique(AnalyticsNames.All);
            CollectionAssert.AllItemsAreUnique(AnalyticsKeys.All);
            foreach (var name in AnalyticsNames.All)
            {
                StringAssert.IsMatch(NamePattern.ToString(), name);
                Assert.IsFalse(name.StartsWith("firebase_") || name.StartsWith("google_") || name.StartsWith("ga_"), name);
            }

            foreach (var key in AnalyticsKeys.All)
            {
                StringAssert.IsMatch(NamePattern.ToString(), key);
                foreach (var banned in new[] { "uid", "user", "token", "email", "device", "name" })
                {
                    if (key == AnalyticsKeys.ScreenName && banned == "name")
                        continue;
                    StringAssert.DoesNotContain(banned, key, "no personal data in parameter keys");
                }
            }
        }

        [Test]
        public void Params_AreIntegersOrShortText()
        {
            var text = AnalyticsParam.Str("k", new string('a', 300));
            Assert.AreEqual(AnalyticsParam.MaxTextLength, text.Text.Length);
            Assert.IsTrue(text.IsText);
            Assert.AreEqual(1, AnalyticsParam.Flag("k", true).Number);
            Assert.AreEqual(0, AnalyticsParam.Flag("k", false).Number);
            Assert.AreEqual(1500000, AnalyticsEvents.Minor("1500000"), "15000.00 LGC in minor units");
            Assert.AreEqual(-250, AnalyticsEvents.Minor("-250"));
            Assert.AreEqual(-1, AnalyticsEvents.Minor("12.5"), "never a float");
            Assert.AreEqual(-1, AnalyticsEvents.Minor(""));
            Assert.AreEqual(-1, AnalyticsEvents.Minor(null));
            foreach (var field in typeof(AnalyticsParam).GetFields())
            {
                Assert.AreNotEqual(typeof(float), field.FieldType, field.Name);
                Assert.AreNotEqual(typeof(double), field.FieldType, field.Name);
                Assert.AreNotEqual(typeof(decimal), field.FieldType, field.Name);
            }
        }

        // ---- Session ----

        [Test]
        public void SessionStart_FirstRunHasNoReturn()
        {
            var sink = new DebugAnalyticsSink();
            var memory = new MemoryAnalyticsSessionMemory();
            var events = new AnalyticsEvents(sink, memory, () => Noon);
            events.SessionStart();
            events.SessionStart();

            Assert.AreEqual(1, sink.Count, "once per app run");
            Assert.AreEqual(AnalyticsNames.SessionStart, sink[0].Name);
            Assert.AreEqual(1, sink[0].Number(AnalyticsKeys.FirstSession));
            Assert.IsTrue(memory.TryGetLastSessionDay(out var day));
            Assert.AreEqual(AnalyticsEvents.DayNumber(Noon), day);
        }

        [Test]
        public void SessionReturn_CountsWholeDaysOnTheUtcPlus3Boundary()
        {
            // 20:59 UTC is 23:59 in UTC+3; 21:00 UTC is the next game day.
            var lastEvening = new DateTimeOffset(2026, 12, 1, 20, 59, 0, TimeSpan.Zero);
            var memory = new MemoryAnalyticsSessionMemory(AnalyticsEvents.DayNumber(lastEvening));
            var sink = new DebugAnalyticsSink();
            new AnalyticsEvents(sink, memory, () => new DateTimeOffset(2026, 12, 8, 21, 0, 0, TimeSpan.Zero)).SessionStart();

            Assert.AreEqual(2, sink.Count);
            Assert.AreEqual(0, sink[0].Number(AnalyticsKeys.FirstSession));
            Assert.AreEqual(AnalyticsNames.SessionReturn, sink[1].Name);
            Assert.AreEqual(8, sink[1].Number(AnalyticsKeys.DaysSinceLast), "Dec 1 → Dec 9 (UTC+3)");

            var same = new DebugAnalyticsSink();
            new AnalyticsEvents(same, new MemoryAnalyticsSessionMemory(AnalyticsEvents.DayNumber(Noon)), () => Noon).SessionStart();
            Assert.AreEqual(0, same[1].Number(AnalyticsKeys.DaysSinceLast), "the same day");

            var back = new DebugAnalyticsSink();
            new AnalyticsEvents(back, new MemoryAnalyticsSessionMemory(AnalyticsEvents.DayNumber(Noon) + 5), () => Noon).SessionStart();
            Assert.AreEqual(0, back[1].Number(AnalyticsKeys.DaysSinceLast), "a clock moved back is never negative");
        }

        // ---- Sinks ----

        [Test]
        public void DebugSink_KeepsTheLastEventsOnly()
        {
            var sink = new DebugAnalyticsSink();
            var events = new AnalyticsEvents(sink);
            for (var i = 0; i < DebugAnalyticsSink.Capacity + 10; i++)
                events.ScreenView(AppTab.Fleet);
            events.ScreenView(AppTab.Company);
            Assert.AreEqual("shop", AnalyticsEvents.TabName(AppTab.Shop));
            events.ScreenView(AppTab.None);

            Assert.AreEqual(DebugAnalyticsSink.Capacity, sink.Count);
            Assert.AreEqual("company", sink.Last.Text(AnalyticsKeys.ScreenName), "None is not a screen");
            Assert.AreEqual(DebugAnalyticsSink.Capacity, sink.CountOf(AnalyticsNames.ScreenView));
            sink.Clear();
            Assert.AreEqual(0, sink.Count);
        }

        [Test]
        public void FailingSink_NeverReachesTheCaller()
        {
            var events = new AnalyticsEvents(new ThrowingSink());
            LogAssert.Expect(LogType.Error, new Regex("Sink failed for daily_open"));
            Assert.DoesNotThrow(() => events.DailyOpen(true, 3));
            Assert.DoesNotThrow(() => new AnalyticsEvents(new NoOpAnalyticsSink()).DailyOpen(true, 3));
        }

        [Test]
        public void Events_CarryTheirParameters()
        {
            var sink = new DebugAnalyticsSink();
            var events = new AnalyticsEvents(sink);

            events.ContractAcceptIntent("lc_dev_general_freight_v1", true, "1250000", false);
            var accept = sink.Last;
            Assert.AreEqual(AnalyticsNames.ContractAcceptIntent, accept.Name);
            Assert.AreEqual("lc_dev_general_freight_v1", accept.Text(AnalyticsKeys.CargoId));
            Assert.AreEqual(1, accept.Number(AnalyticsKeys.ColdChain));
            Assert.AreEqual(1250000, accept.Number(AnalyticsKeys.RewardMinor));
            Assert.AreEqual(0, accept.Number(AnalyticsKeys.Sent), "LIVE_HOLD: intent recorded, nothing sent");

            events.DeliveryResultView("cargo", false, "900000", "-12000", 1174);
            Assert.AreEqual(-12000, sink.Last.Number(AnalyticsKeys.NetMinor));
            Assert.AreEqual(1174, sink.Last.Number(AnalyticsKeys.CompanyScore));
            events.DeliveryResultView("cargo", false, "900000", "", MapDeliveryResult.NoCompanyScore);
            Assert.AreEqual(-1, sink.Last.Number(AnalyticsKeys.NetMinor));
            Assert.AreEqual(-1, sink.Last.Number(AnalyticsKeys.CompanyScore));

            events.BuildPlaceIntent("extra_ramp", true);
            Assert.AreEqual("extra_ramp", sink.Last.Text(AnalyticsKeys.StructureType));
            events.DailyOpen(false, -7);
            Assert.AreEqual(-1, sink.Last.Number(AnalyticsKeys.StreakDay));
            events.LevelUpView(4, 2, false);
            Assert.AreEqual(4, sink.Last.Number(AnalyticsKeys.Level));
            events.RewardView(RewardSource.DailyLogin, "100000", "LGC", 25, false);
            Assert.AreEqual("daily_login", sink.Last.Text(AnalyticsKeys.Source));
            Assert.AreEqual("LGC", sink.Last.Text(AnalyticsKeys.Currency));
            events.TutorialStep(0, 5, AppTab.WorldMap, false);
            Assert.AreEqual(1, sink.Last.Number(AnalyticsKeys.Step), "1-based");
            Assert.AreEqual("world_map", sink.Last.Text(AnalyticsKeys.Tab));
        }

        [Test]
        public void Background_SaysWhereThePlayerStoppedAndHowLongTheyPlayed()
        {
            var sink = new DebugAnalyticsSink();
            var now = Noon;
            var events = new AnalyticsEvents(sink, null, () => now);
            events.Background(AppTab.Fleet, 1);
            Assert.AreEqual(0, sink.Count, "no session yet");
            events.SessionStart();
            now = now.AddSeconds(95.8);
            events.Background(AppTab.Fleet, 2);
            events.Background(AppTab.Fleet, 2);
            Assert.AreEqual(1, sink.CountOf(AnalyticsNames.AppBackground), "once until the game is back");
            Assert.AreEqual("fleet", sink.Last.Text(AnalyticsKeys.ScreenName));
            Assert.AreEqual(95, sink.Last.Number(AnalyticsKeys.Seconds));
            Assert.AreEqual(2, sink.Last.Number(AnalyticsKeys.TrucksOnRoad));

            now = now.AddHours(3);
            events.Foreground();
            now = now.AddSeconds(10);
            events.Background(AppTab.WorldMap, 0);
            Assert.AreEqual(10, sink.Last.Number(AnalyticsKeys.Seconds), "the time away is not play time");
            now = now.AddDays(-1);
            events.Foreground();
            now = now.AddSeconds(-5);
            events.Background(AppTab.WorldMap, -3);
            Assert.AreEqual(0, sink.Last.Number(AnalyticsKeys.Seconds), "a clock moved back is never negative");
            Assert.AreEqual(0, sink.Last.Number(AnalyticsKeys.TrucksOnRoad));
        }

        [Test]
        public void FullerSet_CarriesItsParameters_InSnakeCase()
        {
            var sink = new DebugAnalyticsSink();
            var events = new AnalyticsEvents(sink);
            events.DeliveryStartIntent(MapRouteKind.NoMotorway.ToString(), true);
            Assert.AreEqual("no_motorway", sink.Last.Text(AnalyticsKeys.Route));
            Assert.AreEqual(1, sink.Last.Number(AnalyticsKeys.Sent));
            events.JobsEmptyView(3);
            Assert.AreEqual(3, sink.Last.Number(AnalyticsKeys.TrucksOnRoad));
            events.ShopView("packs");
            Assert.AreEqual("packs", sink.Last.Text(AnalyticsKeys.Section));
            events.VehicleBuyIntent(MapShopOffer.KindTruckWithDriver, "8000000", false);
            Assert.AreEqual("buy_truck_with_driver", sink.Last.Text(AnalyticsKeys.Item));
            Assert.AreEqual(8000000, sink.Last.Number(AnalyticsKeys.PriceMinor));
            events.PackView("pack_karadeniz");
            Assert.AreEqual("pack_karadeniz", sink.Last.Text(AnalyticsKeys.PackId));
            events.StoreBuyIntent("gold_50");
            Assert.AreEqual("gold_50", sink.Last.Text(AnalyticsKeys.ProductId));
            Assert.AreEqual(1, sink.Last.ParamCount, "no price: the store's text is not a number");
            events.RoadDecision("RoadWorks", true, true);
            Assert.AreEqual("road_works", sink.Last.Text(AnalyticsKeys.EventType));
            Assert.AreEqual("reroute", sink.Last.Text(AnalyticsKeys.Choice));
            events.FacilityMomentIntent("DoorStuck", true);
            Assert.AreEqual("door_stuck", sink.Last.Text(AnalyticsKeys.Moment));
            events.GoalDone("FirstDelivery", 0);
            Assert.AreEqual("first_delivery", sink.Last.Text(AnalyticsKeys.Goal));
            events.NotificationAnswer(false);
            Assert.AreEqual("no", sink.Last.Text(AnalyticsKeys.Choice));
            events.TutorialStep(0, 6, AppTab.Contracts, false, AnalyticsEvents.FirstJobFlow);
            Assert.AreEqual("first_job", sink.Last.Text(AnalyticsKeys.Flow));
            Assert.AreEqual("none", AnalyticsEvents.Snake(""));
            Assert.AreEqual("road_works", AnalyticsEvents.Snake("road_works"));
        }

        // ---- UI hooks ----

        [Test]
        public void Tutorial_ReportsStepsCompleteAndSkip()
        {
            var sink = AppAnalytics.InstallDebugForTests();
            AppTutorial.ResetSeen();
            var tutorial = AppTutorial.Attach(Root());
            tutorial.Open();
            Assert.AreEqual(1, sink.CountOf(AnalyticsNames.TutorialStep));
            Assert.AreEqual(0, sink.Last.Number(AnalyticsKeys.Replay), "first run");
            for (var i = 1; i < AppTutorial.Steps.Length; i++)
                tutorial.Next();
            Assert.AreEqual(AppTutorial.Steps.Length, sink.CountOf(AnalyticsNames.TutorialStep));
            Assert.AreEqual("company", sink.Last.Text(AnalyticsKeys.Tab));
            tutorial.Next();
            Assert.IsTrue(sink.TryGetLast(AnalyticsNames.TutorialComplete, out var complete));
            Assert.AreEqual(AppTutorial.Steps.Length, complete.Number(AnalyticsKeys.StepCount));
            Assert.AreEqual(0, sink.CountOf(AnalyticsNames.TutorialSkip));

            // Opened again from Settings: a replay, skipped on step 2.
            tutorial.Open();
            tutorial.Next();
            tutorial.Skip();
            Assert.IsTrue(sink.TryGetLast(AnalyticsNames.TutorialSkip, out var skip));
            Assert.AreEqual(2, skip.Number(AnalyticsKeys.Step));
            Assert.AreEqual(1, skip.Number(AnalyticsKeys.Replay));
            tutorial.Skip();
            Assert.AreEqual(1, sink.CountOf(AnalyticsNames.TutorialSkip), "a closed guide reports nothing");
        }

        [Test]
        public void RewardPopup_ReportsRewardAndLevelUpViews()
        {
            var sink = AppAnalytics.InstallDebugForTests();
            var overlay = RewardOverlay.Attach(Root());
            Assert.IsTrue(overlay.Show(RewardMoment.Reward(RewardSource.DailyQuest, "150000", "LGC", 2, 40)));
            Assert.IsTrue(overlay.Show(RewardMoment.LevelUp(3, null)));
            Assert.IsTrue(sink.TryGetLast(AnalyticsNames.RewardView, out var reward));
            Assert.AreEqual("daily_quest", reward.Text(AnalyticsKeys.Source));
            Assert.AreEqual(150000, reward.Number(AnalyticsKeys.RewardMinor));
            Assert.AreEqual(40, reward.Number(AnalyticsKeys.Xp));
            Assert.AreEqual(0, sink.CountOf(AnalyticsNames.LevelUpView), "queued, not seen yet");

            overlay.Step(RewardOverlay.AnimationSeconds);
            overlay.Skip();
            Assert.IsTrue(sink.TryGetLast(AnalyticsNames.LevelUpView, out var level));
            Assert.AreEqual(3, level.Number(AnalyticsKeys.Level));
            Assert.AreEqual(0, level.Number(AnalyticsKeys.UnlockCount));
        }

        [Test]
        public void TabBar_ReportsScreenView()
        {
            var sink = AppAnalytics.InstallDebugForTests();
            AppNavigation.BlockSceneLoad = true;
            AppNavigation.ShowTab(AppTab.Company);
            Assert.AreEqual(1, sink.CountOf(AnalyticsNames.ScreenView));
            Assert.AreEqual("company", sink.Last.Text(AnalyticsKeys.ScreenName));
        }

        // ---- Performance guards ----

        [Test]
        public void StripRouteLine_IsBuiltOncePerRoute()
        {
            var route = new MapStripRouteLine();
            var first = route.Get("Ankara", "İzmir", "14:20");
            for (var i = 0; i < 60; i++)
                Assert.AreSame(first, route.Get("Ankara", "İzmir", "14:20"), "no new string per frame");
            Assert.AreEqual(1, route.Builds);
            Assert.AreEqual("Ankara → İzmir  14:20", first);
            Assert.AreEqual("Ankara → Bursa", route.Get("Ankara", "Bursa", ""));
            Assert.AreEqual(2, route.Builds);
        }

        [Test]
        public void TransportMenu_HiddenAndClosedDoesNotReorderEveryFrame()
        {
            var root = Root();
            var menu = MapTransportMenu.Build(root, ShellWidgets.Builtin(), null);
            var after = new GameObject("After", typeof(RectTransform));
            after.transform.SetParent(root, false);
            var index = menu.Root.GetSiblingIndex();
            for (var i = 0; i < 5; i++)
                menu.SetVisible(false);
            Assert.AreEqual(index, menu.Root.GetSiblingIndex(), "a closed, hidden menu stays where it is");
            Assert.IsFalse(menu.Open);

            menu.SetVisible(true);
            menu.Button.onClick.Invoke();
            Assert.IsTrue(menu.Open);
            menu.SetVisible(false);
            Assert.IsFalse(menu.Open, "hiding still closes an open list");
            Assert.IsFalse(menu.List.gameObject.activeSelf);
        }

        RectTransform Root()
        {
            if (_root == null)
            {
                _root = new GameObject("AnalyticsTestRoot", typeof(RectTransform), typeof(Canvas));
                _root.hideFlags = HideFlags.DontSave;
                _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            }

            return (RectTransform)_root.transform;
        }

        sealed class ThrowingSink : IAnalyticsSink
        {
            public void Record(in AnalyticsEvent analyticsEvent)
            {
                throw new InvalidOperationException("sink down");
            }
        }
    }

    /// <summary>Ş12 (CITY_UNLOCK_CONTRACT §11): the city events, engine-free (no PlayerPrefs, no scene).</summary>
    public sealed class AnalyticsCityEventsTests
    {
        [Test]
        public void HqSelectedAndCityUnlocked_CarryTheCityRingPriceAndFreeFlag()
        {
            var sink = new DebugAnalyticsSink();
            var events = new AnalyticsEvents(sink);
            events.HeadquartersSelected("tr-50-nevsehir");
            Assert.AreEqual(AnalyticsNames.HqSelected, sink.Last.Name);
            Assert.IsTrue(sink.Last.TryGet(AnalyticsKeys.CityId, out var city));
            Assert.AreEqual("tr-50-nevsehir", city.Text);

            events.CityUnlocked("tr-04-agri", 4, "2480000", false);
            var e = sink.Last;
            Assert.AreEqual(AnalyticsNames.CityUnlocked, e.Name);
            Assert.IsTrue(e.TryGet(AnalyticsKeys.Ring, out var ring));
            Assert.AreEqual(4, ring.Number);
            Assert.IsTrue(e.TryGet(AnalyticsKeys.PriceMinor, out var price));
            Assert.AreEqual(2480000, price.Number, "money in minor units, as every analytics amount");
            Assert.IsTrue(e.TryGet(AnalyticsKeys.Free, out var free));
            Assert.AreEqual(0, free.Number);

            Assert.IsTrue(e.TryGet(AnalyticsKeys.PayWith, out var wallet));
            Assert.AreEqual("lgc", wallet.Text);

            events.CityUnlocked("tr-04-agri", 4, "0", false, true);
            Assert.IsTrue(sink.Last.TryGet(AnalyticsKeys.PayWith, out wallet));
            Assert.AreEqual("gold", wallet.Text);
            events.StorePurchase("karadeniz_hatti_pack", true);
            Assert.AreEqual(AnalyticsNames.StorePurchase, sink.Last.Name);
            Assert.IsTrue(sink.Last.TryGet(AnalyticsKeys.ProductId, out var product));
            Assert.AreEqual("karadeniz_hatti_pack", product.Text);
            Assert.IsTrue(sink.Last.TryGet(AnalyticsKeys.Restored, out var restored));
            Assert.AreEqual(1, restored.Number);
            CollectionAssert.DoesNotContain(FirebaseAnalyticsSink.SentNames, AnalyticsNames.StorePurchase);

            events.CityUnlocked("tr-71-kirikkale", -3, "", true);
            Assert.IsTrue(sink.Last.TryGet(AnalyticsKeys.Ring, out ring));
            Assert.AreEqual(0, ring.Number, "unknown ring");
            Assert.IsTrue(sink.Last.TryGet(AnalyticsKeys.PriceMinor, out price));
            Assert.AreEqual(-1, price.Number, "unknown price");
            CollectionAssert.DoesNotContain(FirebaseAnalyticsSink.SentNames, AnalyticsNames.HqSelected, "10 Dec: only the session events are sent");
            CollectionAssert.DoesNotContain(FirebaseAnalyticsSink.SentNames, AnalyticsNames.CityUnlocked);
        }
    }
}
