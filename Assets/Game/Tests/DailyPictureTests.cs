using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Daily screen's pictures (25 Dec): each day and each kind of quest has its own, today's reward stands large until
    /// it is collected and tomorrow's after that, and no word is cut or lies on another in three languages, from a 16:9
    /// phone to a notched one, whatever the quests are.
    /// </summary>
    public sealed class DailyPictureTests
    {
        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f), new Vector2(2532f, 1170f), new Vector2(1920f, 1080f), new Vector2(1334f, 750f), new Vector2(2868f, 1320f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 844f, 390f), new Rect(141f, 63f, 2250f, 1107f), new Rect(0f, 0f, 1920f, 1080f), new Rect(0f, 0f, 1334f, 750f), new Rect(186f, 60f, 2496f, 1200f)
        };

        static readonly Dictionary<string, string> Titles = new Dictionary<string, string>
        {
            { LocaleCodes.English, "Daily rewards" }, { LocaleCodes.Turkish, "Günlük ödüller" }, { LocaleCodes.German, "Tägliche Belohnungen" }
        };

        // Every quest the backend's rules can give, three to a screen; the longest city name with them.
        static readonly string[][] Quests =
        {
            new[] { "delivery", "0", "", "" }, new[] { "delivery", "450", "", "" }, new[] { "city", "0", "istanbul", "" },
            new[] { "city", "0", "afyonkarahisar", "" }, new[] { "build", "0", "", "" }, new[] { "staff", "0", "", "" },
            new[] { "fleet", "0", "", "" }, new[] { "road", "0", "", "avoid_event" }, new[] { "road", "0", "", "reroute_event" },
            new[] { "road", "0", "", "winter_pass" }, new[] { "facility", "0", "", "" }, new[] { "weekly_chain", "0", "", "" }
        };

        GameObject _root;
        DailyPanel _panel;

        [SetUp]
        public void SetUp()
        {
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            MapSceneSetup.EnsureLocalization();
            _root = new GameObject("DailyPictures", typeof(RectTransform), typeof(Canvas));
            _panel = DailyPanel.Attach((RectTransform)_root.transform, UiFonts.For(false));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            Select(LocaleCodes.English);
        }

        [Test]
        public void Sheet_HoldsEveryDayAndQuest()
        {
            var sheet = Resources.Load<Texture2D>(DailyPictures.Resource);
            Assert.IsNotNull(sheet);
            Assert.AreEqual(DailyPictures.Cell * DailyPictures.Columns, sheet.width);
            Assert.AreEqual(DailyPictures.Cell * DailyPictures.Rows, sheet.height);
            var seen = new HashSet<Sprite>();
            for (var day = 1; day <= DailyLayout.Days; day++)
                Assert.IsTrue(seen.Add(DailyPictures.Day(day)) && DailyPictures.Day(day) != null, "day " + day + " has its own picture");
            foreach (var quest in Quests)
            {
                var picture = DailyPictures.Quest(Quest(quest, "easy", 1, 0, false));
                Assert.IsNotNull(picture, quest[0] + " " + quest[3]);
                if (quest[0] != "city" && quest[0] != "weekly_chain")
                    Assert.IsTrue(seen.Add(picture), quest[0] + " " + quest[3] + " is not drawn as something else");
            }
        }

        [Test]
        public void TheLargeCard_ShowsToday_ThenTomorrow_AndTheWeekStartsOver()
        {
            Select(LocaleCodes.English);
            Show(4, false, 0);
            Place(0);
            Assert.AreSame(DailyPictures.Day(4), _panel.TodayPicture);
            Assert.AreEqual("Day 4", _panel.TodayTitleText);
            StringAssert.Contains("3,000", _panel.TodayNextText, "what tomorrow brings");
            Assert.IsTrue(_panel.ClaimInteractable);

            Show(6, true, 0);
            Assert.AreSame(DailyPictures.Day(7), _panel.TodayPicture, "collected: tomorrow's reward");
            StringAssert.Contains("10,000", _panel.TodayTitleText);
            StringAssert.Contains("5", _panel.TodayTitleText, "with its Gold");
            Assert.IsFalse(_panel.ClaimInteractable);

            Show(7, true, 0);
            Assert.AreSame(DailyPictures.Day(1), _panel.TodayPicture, "after the seventh day the first");
            StringAssert.Contains("1,000", _panel.TodayTitleText);
        }

        [Test]
        public void EveryWordIsWhole_InEveryLanguage_OnEveryPhone()
        {
            foreach (var locale in Locales)
            {
                Select(locale);
                for (var s = 0; s < Screens.Length; s++)
                {
                    for (var first = 0; first < Quests.Length; first += DailyLayout.Quests)
                    {
                        // Today's largest reward to claim, then the longest "come back tomorrow".
                        Show(first == 0 ? 7 : 6, first != 0, first);
                        Place(s);
                        var label = locale + " " + Screens[s] + " quests from " + first;
                        Assert.AreEqual(Titles[locale], _panel.TitleText, label);
                        AssertWhole(label);
                        if (first != 0)
                            continue;
                        // The longest thing the header ever says.
                        Assert.IsTrue(_panel.ClaimLogin(), label);
                        Assert.AreEqual(OpsContent.DailyUncertain, _panel.MessageKey);
                        _panel.Refresh();
                        AssertWhole(label + " unconfirmed claim");
                    }
                }
            }
        }

        void AssertWhole(string label)
        {
            var m = _panel.Metrics;
            var least = m.CanvasFont(DailyLayout.MinReadablePoints);
            foreach (var text in _panel.Texts)
            {
                if (!text.gameObject.activeInHierarchy || text.text.Length == 0)
                    continue;
                var what = label + " " + text.name + " \"" + text.text + "\"";
                StringAssert.DoesNotContain("…", text.text.Replace("Sending…", ""), what + " is whole");
                Assert.GreaterOrEqual(text.fontSize, least - 1, what + " is readable");
                var room = text.rectTransform.rect;
                if (text.horizontalOverflow == HorizontalWrapMode.Overflow)
                    Assert.LessOrEqual(text.preferredWidth, room.width + 1.5f, what + " fits its place");
                else
                    Assert.LessOrEqual(text.preferredHeight, room.height * 1.12f, what + " fits its place");
            }

            for (var i = 0; i < DailyLayout.Quests; i++)
            {
                var title = _panel.RowTitleLabel(i);
                var what = label + " \"" + title.text + "\"";
                var generator = new TextGenerator();
                var size = title.rectTransform.rect.size;
                generator.Populate(title.text, title.GetGenerationSettings(new Vector2(size.x, 1000f)));
                Assert.LessOrEqual(generator.lineCount, 2, what + " takes two lines at most");
                Assert.LessOrEqual(title.preferredHeight, size.y * 1.12f, what + " stands over its bar");
                Assert.IsTrue(_panel.RowPictured(i), what + " has its picture");
                var words = World(title.rectTransform);
                Assert.LessOrEqual(words.xMax, World(_panel.RowButtonRect(i)).xMin + 0.5f, what + " ends before the button");
                Assert.LessOrEqual(World(_panel.RowRewardLabel(i).rectTransform).yMax, words.yMin + 0.5f, what + " stands over its reward");
                Assert.GreaterOrEqual(World(_panel.RowRewardLabel(i).rectTransform).yMin, World(_panel.RowRect(i)).yMin - 0.5f, what + " its reward is in the row");
            }
        }

        // ---- Helpers ----

        void Place(int screen)
        {
            _panel.Apply(Screens[screen].x, Screens[screen].y, Safes[screen]);
            _panel.Refresh();
        }

        void Show(int day, bool collected, int first)
        {
            var source = new StateSource(State(day, collected, first));
            _panel.Bind(source);
            _panel.Open();
            _panel.Refresh();
            _panel.Refresh();
        }

        static ClientDailyState State(int day, bool collected, int first)
        {
            var demo = DailyDemoSource.BuildState();
            var rewards = demo.Login.Rewards;
            var login = new ClientDailyLogin(collected ? day : day - 1, collected, !collected, day, rewards[day - 1].RewardMinor, rewards);
            var slots = new[] { ClientDailySlots.Easy, ClientDailySlots.Medium, ClientDailySlots.Hard };
            var quests = new ClientDailyQuest[DailyLayout.Quests];
            for (var i = 0; i < quests.Length; i++)
                quests[i] = Quest(Quests[first + i], slots[i], 10, i == 1 ? 10 : 4, i == 1);
            return new ClientDailyState(demo.DayKey, demo.DayStartsAt, demo.NextResetAt, demo.RulesVersion, demo.Level, quests, login, demo.Currency, demo.Scale);
        }

        static ClientDailyQuest Quest(string[] quest, string slot, int target, int progress, bool claimable)
        {
            return new ClientDailyQuest(slot, "q_" + quest[0] + quest[3], quest[0], slot, target, progress, claimable, claimable, false, "300000", 80, int.Parse(quest[1]), quest[2], quest[3]);
        }

        static void Select(string code)
        {
            LocaleService.TrySelect(code);
            var locale = LocalizationSettings.SelectedLocale;
            LocalizationSettings.StringDatabase.GetTable(OpsContent.Table, locale);
            LocalizationSettings.StringDatabase.GetTable(MapContent.Table, locale);
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        internal sealed class StateSource : IDailySource
        {
            readonly ClientDailyState _state;

            public StateSource(ClientDailyState state)
            {
                _state = state;
            }

            public bool IsDemo => true;
            public bool Loading => false;
            public bool Failed => false;

            public bool TryGetState(out ClientDailyState state)
            {
                state = _state;
                return true;
            }

            public double ResetSeconds(float realtime) => 23d * 3600d + 59d * 60d;

            public void Refresh()
            {
            }

            public void ClaimLogin(System.Action<DailyClaimResult> done)
            {
                done(DailyClaimResult.Failure("UNCERTAIN"));
            }

            public void ClaimQuest(string slot, System.Action<DailyClaimResult> done)
            {
            }
        }
    }
}
