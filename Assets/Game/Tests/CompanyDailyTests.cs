using System;
using System.Collections;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 7 on the Company screen: the Company Score tile (total and this week's score, demo values
    /// without a session) next to the "weekly leaderboard returns soon" notice, and the Daily
    /// rewards screen it opens: the 7-day login strip (today highlighted, collected days checked, the
    /// streak), three daily quests with progress and claim buttons, claims answered by LIVE_HOLD with
    /// the hold copy, no ad button, inside the frame at 2868×1320, 1920×1080 and 932×430, and every key
    /// in English, Turkish and German.
    /// </summary>
    public sealed class CompanyDailyTests
    {
        static readonly Vector2[] Screens = DailyLayoutTests.Screens;
        static readonly Rect[] Safes = DailyLayoutTests.Safes;
        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        static readonly string[] NewKeys =
        {
            OpsContent.CompanyScoreTotal,
            OpsContent.CompanyScoreWeekly,
            OpsContent.CompanyDaily,
            OpsContent.DailyTitle,
            OpsContent.DailyLoginTitle,
            OpsContent.DailyLoginDay,
            OpsContent.DailyLoginToday,
            OpsContent.DailyLoginStreak,
            OpsContent.DailyLoginStreakNone,
            OpsContent.DailyLoginClaim,
            OpsContent.DailyLoginClaimed,
            OpsContent.DailyQuestsTitle,
            OpsContent.DailyReset,
            OpsContent.DailyProgress,
            OpsContent.DailyRewardXp,
            OpsContent.DailyClaim,
            OpsContent.DailyClaimed,
            OpsContent.DailyInProgress,
            OpsContent.DailyEasy,
            OpsContent.DailyMedium,
            OpsContent.DailyHard,
            OpsContent.DailyQuestDelivery,
            OpsContent.DailyQuestDeliveryLong,
            OpsContent.DailyQuestCity,
            OpsContent.DailyQuestBuild,
            OpsContent.DailyQuestStaff,
            OpsContent.DailyQuestFleet,
            OpsContent.DailyQuestOther,
            OpsContent.DailyLoading,
            OpsContent.DailyUnavailable,
            OpsContent.DailyLoadError,
            OpsContent.DailyBusy,
            OpsContent.DailyDone,
            OpsContent.DailyUncertain,
            OpsContent.ErrorDailyQuestsNotReady,
            OpsContent.ErrorQuestNotComplete,
            OpsContent.ErrorQuestAlreadyClaimed,
            OpsContent.ErrorQuestExpired,
            OpsContent.ErrorLoginRewardClaimed
        };

        Scene _company;

        /// <summary>
        /// These checks are about the "no session" screens: the backend is held Unconfigured/offline for each test,
        /// whatever this editor's LocalClientEnvironment or emulator sign-in is, and restored afterwards.
        /// </summary>
        [SetUp]
        public void HoldNoSession()
        {
            ClientJobsRuntime.HoldNoSessionForTests();
        }

        [TearDown]
        public void ReleaseNoSession()
        {
            ClientJobsRuntime.ReleaseNoSessionForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CompanyShell.LeaderboardNoticeDismissed = false;
            if (_company.IsValid() && _company.isLoaded)
                EditorSceneManager.CloseScene(_company, true);
        }

        // ---- The guide (2 Jan 2027) ----

        /// <summary>Every line of "Collect your reward" on this screen reads whole, and its strip never lies on what it points at.</summary>
        [UnityTest]
        public IEnumerator RewardGuide_EveryLineFits_AndLeavesItsButtonFree()
        {
            var shell = OpenCompany();
            yield return null;
            var guide = RewardGuide.Attach((RectTransform)shell.TabBar.transform.parent, shell.TabBar, shell);
            foreach (var locale in Locales)
            {
                LocaleService.TrySelect(locale);
                for (var i = 0; i < 300 && FacilityHud.Lookup(OpsContent.Table, OpsContent.RewardGuidePayTitle).Length == 0; i++)
                    yield return null;
                foreach (var place in new[] { RewardPlace.ArrivalButton, RewardPlace.CompanyTab, RewardPlace.DailyCard, RewardPlace.LoginClaim, RewardPlace.QuestList, RewardPlace.QuestClaim })
                {
                    foreach (var lesson in new[] { RewardLesson.Daily, RewardLesson.Quest })
                    {
                        guide.Show(lesson, place);
                        var label = locale + " " + lesson + " " + place + ": ";
                        var body = guide.StripRect.Find("Body").GetComponent<Text>();
                        var title = guide.StripRect.Find("Title").GetComponent<Text>();
                        Assert.IsNotEmpty(title.text, label);
                        Assert.IsNotEmpty(body.text, label);
                        StringAssert.DoesNotContain("ops.", title.text + body.text, label);
                        StringAssert.DoesNotContain("{", body.text, label);
                        StringAssert.DoesNotContain("…", title.text + body.text, label + "nothing cut");
                        Assert.LessOrEqual(MapTextFit.Width(title, title.text), title.rectTransform.rect.width + 1f, label + title.text);
                        if (body.horizontalOverflow == HorizontalWrapMode.Overflow)
                            Assert.LessOrEqual(MapTextFit.Width(body, body.text), body.rectTransform.rect.width + 1f, label + body.text);
                        else
                            Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height + 1f, label + body.text);
                        Assert.AreEqual(place == RewardPlace.QuestList, guide.GoButton.gameObject.activeSelf, label + "only the last word has a button of its own");
                    }
                }
            }

            guide.Close();
            Assert.IsFalse(RewardGuide.AnyOpen);
        }

        /// <summary>2 Jan: the Daily screen opens over the guide that pointed at its card; the next ring has to be seen on it.</summary>
        [UnityTest]
        public IEnumerator RewardGuide_ComesForward_WhenTheDailyScreenOpens_AndItsLitPartHasRoundCorners()
        {
            var shell = OpenCompany();
            yield return null;
            var guide = RewardGuide.Attach((RectTransform)shell.TabBar.transform.parent, shell.TabBar, shell);
            guide.Show(RewardLesson.Daily, RewardPlace.DailyCard);
            shell.OpenDaily();
            yield return WaitForCopy(shell.Daily);
            Assert.AreSame(guide.transform.parent, shell.Daily.transform.parent);
            foreach (var place in new[] { RewardPlace.LoginClaim, RewardPlace.QuestList })
            {
                shell.Daily.transform.SetAsLastSibling();
                guide.Show(RewardLesson.Daily, place);
                Assert.Greater(guide.transform.GetSiblingIndex(), shell.Daily.transform.GetSiblingIndex(), place + ": the guide lies over the screen");
                for (var i = 0; i < 4; i++)
                {
                    var corner = (RectTransform)guide.transform.Find("Corner" + i);
                    Assert.IsTrue(corner.gameObject.activeSelf, place + " corner " + i);
                    Assert.Greater(corner.rect.width, 1f, place + " corner " + i);
                }
            }

            guide.Close();
        }

        // ---- Keys (pure) ----

        [Test]
        public void NewKeys_HaveCopyInEnglishTurkishAndGerman()
        {
            for (var k = 0; k < NewKeys.Length; k++)
            {
                var key = NewKeys[k];
                CollectionAssert.Contains(OpsContent.Keys, key);
                var line = Line(key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.English), key + " en");
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.Turkish), key + " tr");
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.German), key + " de");
            }

            // The backend's error codes land on these keys through the shared errors.<code> rule.
            Assert.AreEqual(OpsContent.ErrorQuestExpired, ClientCallableErrors.MessageKey("QUEST_EXPIRED"));
            Assert.AreEqual(OpsContent.ErrorQuestNotComplete, ClientCallableErrors.MessageKey("QUEST_NOT_COMPLETE"));
            Assert.AreEqual(OpsContent.ErrorQuestAlreadyClaimed, ClientCallableErrors.MessageKey("QUEST_ALREADY_CLAIMED"));
            Assert.AreEqual(OpsContent.ErrorLoginRewardClaimed, ClientCallableErrors.MessageKey("LOGIN_REWARD_CLAIMED"));
            Assert.AreEqual(OpsContent.ErrorDailyQuestsNotReady, ClientCallableErrors.MessageKey("DAILY_QUESTS_NOT_READY"));
        }

        [Test]
        public void NewKeys_ExistInTheStringTables()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            for (var k = 0; k < NewKeys.Length; k++)
            {
                var key = NewKeys[k];
                var line = Line(key);
                for (var l = 0; l < Locales.Length; l++)
                {
                    var value = Value(collection, Locales[l], key);
                    var expected = l == 0 ? line.English : l == 1 ? line.Turkish : line.German;
                    Assert.AreEqual(expected, value, key + " " + Locales[l]);
                }
            }

            Assert.AreEqual("Günlük ödüller", Value(collection, LocaleCodes.Turkish, OpsContent.DailyTitle));
            Assert.AreEqual("Bu hafta", Value(collection, LocaleCodes.Turkish, OpsContent.CompanyScoreWeekly));
            Assert.AreEqual("Firmenpunkte", Value(collection, LocaleCodes.German, OpsContent.CompanyScoreTotal));
        }

        // ---- Company screen ----

        [UnityTest]
        public IEnumerator Company_ShowsTheScoreNextToTheLeaderboardNotice()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = OpenCompany();
            Assert.IsNotNull(shell.ScoreSource, "a score source from the start");
            Assert.IsTrue(shell.ScoreSource.IsDemo, "no session: demo values");
            yield return WaitForLabels(shell);

            var culture = LocaleService.CurrentCulture;
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                shell.Apply(w, h, Safes[s]);
                shell.PresentScore();
                Assert.IsTrue(shell.ScoreVisible, label);
                Assert.IsTrue(shell.AnnouncementVisible, label + " the notice is still there");
                Assert.AreEqual(CompanyScoreSource.DemoTotal.ToString("N0", culture), shell.ScoreTotalText, label);
                Assert.AreEqual(CompanyScoreSource.DemoWeekly.ToString("N0", culture), shell.ScoreWeeklyText, label);
                Assert.AreEqual(Copy(OpsContent.CompanyScoreTotal), shell.ScoreTotalLabel, label);
                Assert.AreEqual(Copy(OpsContent.CompanyScoreWeekly), shell.ScoreWeeklyLabel, label);
                Assert.AreEqual(Copy(OpsContent.CompanyDaily), shell.DailyButtonText, label);

                // One design pattern (owner, 21 Dec): the score is the first stat tile in the card; the season notice
                // is a thin strip above the card (it used to sit beside the score on one band).
                var m = CompanyShellLayout.Evaluate(w, h, Safes[s], true);
                Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], m.Score), label + " score in safe area");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, m.Score), label + " score in frame");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, m.Announcement), label + " notice in frame");
                Assert.IsFalse(m.Score.Overlaps(m.Announcement), label + " score clear of the notice");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Notice, m.Score), label + " score in the card");
                Assert.LessOrEqual(m.Notice.yMax, m.Announcement.yMin + 0.5f, label + " the strip above the card");
                Assert.IsFalse(m.DailyButton.Overlaps(m.MarketButton), label);
                Assert.IsFalse(m.Score.Overlaps(m.DailyButton), label);
                Assert.GreaterOrEqual(m.DailyButton.height, ShellFrameLayout.MinButtonPixels, label);
                Assert.IsFalse(m.Overflow, label);

                // The caption and the largest total fit beside the tile's picture.
                var tile = shell.ScoreRect;
                var caption = tile.Find("Label").GetComponent<Text>();
                var total = tile.Find("Value").GetComponent<Text>();
                caption.text = "Firmenpunkte";
                total.text = "112.000";
                Assert.LessOrEqual(caption.preferredWidth, caption.rectTransform.rect.width + 0.5f, label);
                Assert.LessOrEqual(total.preferredWidth, total.rectTransform.rect.width + 0.5f, label + " the largest total fits");
                Assert.GreaterOrEqual(UiType.Label.FontSize(m.Unit) * m.CanvasScale, 12f * MapCommandLayout.PointScale(w, h) - 0.6f, label + " readable");
            }

            // The score stays after the notice is closed; a missing backend score shows the dash.
            shell.AnnouncementCloseButton.onClick.Invoke();
            Assert.IsTrue(shell.ScoreVisible);
            shell.BindScore(CompanyScoreSource.Live(new ClientReadSession()));
            Assert.AreEqual(LocalizedFormatting.Missing, shell.ScoreTotalText, "no read yet: the dash, never a guess");
            Assert.AreEqual(LocalizedFormatting.Missing, shell.ScoreWeeklyText);
        }

        [UnityTest]
        public IEnumerator Company_ReadsTheSessionScoreFromGetMyCompanyState()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = OpenCompany();
            yield return WaitForLabels(shell);
            var source = CompanyScoreSource.Live(new ClientReadSession());
            shell.BindScore(source);
            Assert.IsFalse(source.IsDemo);
            Assert.AreEqual(LocalizedFormatting.Missing, shell.ScoreTotalText, "nothing read yet");

            var result = CompanyScoreParserTests.Company();
            result["companyScore"] = CompanyScoreParserTests.Score(23456, 789);
            Assert.IsTrue(source.ApplyResult(result));
            shell.PresentScore();
            var culture = LocaleService.CurrentCulture;
            Assert.AreEqual(23456.ToString("N0", culture), shell.ScoreTotalText);
            Assert.AreEqual(789.ToString("N0", culture), shell.ScoreWeeklyText);

            // Economy not ready: no companyScore, so the dash; a broken result keeps the last score.
            Assert.IsTrue(source.ApplyResult(CompanyScoreParserTests.Company()));
            shell.PresentScore();
            Assert.AreEqual(LocalizedFormatting.Missing, shell.ScoreTotalText);
            Assert.IsFalse(source.ApplyResult("not a map"));
            Assert.IsFalse(CompanyScoreSource.Demo().ApplyResult(result), "the demo keeps its values");
        }

        // ---- Daily screen ----

        [UnityTest]
        public IEnumerator Daily_DemoShowsTheStripAndTheQuests()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = OpenCompany();
            shell.Apply(1920f, 1080f, Safes[1]);
            Assert.IsNotNull(shell.DailyButton);
            // The button's listener is wired in OnEnable, which skips Edit mode; call its target directly.
            shell.OpenDaily();
            var panel = shell.Daily;
            Assert.IsNotNull(panel);
            Assert.IsTrue(panel.IsOpen);
            Assert.IsTrue(panel.Source != null && panel.Source.IsDemo, "no session: the demo state");
            yield return WaitForCopy(panel);

            var culture = LocaleService.CurrentCulture;
            Assert.AreEqual(Copy(OpsContent.DailyTitle), panel.TitleText);
            Assert.IsFalse(string.IsNullOrEmpty(panel.DemoText), "demo data is marked");
            Assert.AreEqual(Copy(OpsContent.DailyLoginTitle), panel.LoginTitleText);
            Assert.AreEqual(Copy(OpsContent.DailyQuestsTitle), panel.QuestTitleText);
            StringAssert.Contains("3", panel.StreakText, "streak day 3 of 7");

            Assert.AreEqual(DailyLayout.Days, panel.TilesShown);
            for (var i = 0; i < DailyLayout.Days; i++)
            {
                Assert.AreEqual(i == 3, panel.TileToday(i), "today is day 4, tile " + i);
                Assert.AreEqual(i < 3, panel.TileClaimedMark(i), "days 1–3 collected, tile " + i);
                Assert.IsFalse(string.IsNullOrEmpty(panel.TileDayText(i)), "tile " + i);
            }

            Assert.AreEqual(Copy(OpsContent.DailyLoginToday), panel.TileDayText(3));
            Assert.AreEqual((1000).ToString("N0", culture), panel.TileAmountText(0));
            Assert.AreEqual((10000).ToString("N0", culture), panel.TileAmountText(6), "day 7: 10,000 LGC (9 Dec decision)");
            Assert.IsTrue(panel.ClaimInteractable, "today's reward is claimable");
            StringAssert.Contains("2", panel.ClaimText, "the button names today's 2,500 LGC");
            StringAssert.Contains("LGC", panel.ClaimText);

            Assert.AreEqual(DailyLayout.Quests, panel.RowsShown);
            StringAssert.Contains(Copy(OpsContent.DailyEasy), panel.RowTitleText(0));
            StringAssert.Contains(Copy(OpsContent.DailyMedium), panel.RowTitleText(1));
            StringAssert.Contains(Copy(OpsContent.DailyHard), panel.RowTitleText(2));
            StringAssert.Contains("450", panel.RowTitleText(2), "the long-route quest names its distance");
            StringAssert.DoesNotContain(LocalizedFormatting.Missing, panel.RowTitleText(1), "the city quest names the city");
            Assert.AreEqual(Format(Copy(OpsContent.DailyProgress), "1", "2"), panel.RowProgressText(0));
            Assert.AreEqual(Format(Copy(OpsContent.DailyProgress), "1", "1"), panel.RowProgressText(1));
            Assert.AreEqual(0.5f, panel.RowFillAmount(0), 0.001f);
            Assert.AreEqual(1f, panel.RowFillAmount(1), 0.001f);
            Assert.AreEqual(0f, panel.RowFillAmount(2), 0.001f);
            StringAssert.Contains("LGC", panel.RowRewardText(0));
            StringAssert.Contains("20", panel.RowRewardText(0));
            Assert.IsFalse(panel.RowInteractable(0), "in progress");
            Assert.IsTrue(panel.RowInteractable(1), "done and not claimed");
            Assert.IsFalse(panel.RowInteractable(2));
            Assert.AreEqual(Copy(OpsContent.DailyInProgress), panel.RowActionText(0));
            Assert.AreEqual(Copy(OpsContent.DailyClaim), panel.RowActionText(1));
            Assert.IsFalse(string.IsNullOrEmpty(panel.ResetText), "the time to the next day shows");
            Assert.AreEqual(Copy(OpsContent.ErrorLiveHold), panel.NoteText, "live commands are off: said up front");
            AssertNoAdButton(panel);
            AssertNoRawKeys(panel);

            panel.CloseButton.onClick.Invoke();
            Assert.IsFalse(panel.IsOpen);
        }

        [UnityTest]
        public IEnumerator Daily_ClaimsSendOneIntentAndShowTheHoldCopy()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = OpenCompany();
            shell.Apply(932f, 430f, Safes[2]);
            var panel = shell.Daily;
            var source = new HoldSource();
            panel.Bind(source);
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);

            panel.ClaimButton.onClick.Invoke();
            Assert.AreEqual(1, source.LoginCalls);
            Assert.IsTrue(panel.Pending);
            Assert.IsFalse(panel.ClaimLogin(), "one intent at a time");
            Assert.IsFalse(panel.ClaimQuest(1));
            Assert.AreEqual(1, source.LoginCalls);
            source.Reply(DailyClaimResult.Failure("LIVE_HOLD"));
            Assert.IsFalse(panel.Pending);
            Assert.AreEqual(OpsContent.ErrorLiveHold, panel.MessageKey);
            Assert.AreEqual(Copy(OpsContent.ErrorLiveHold), panel.NoteText);
            Assert.AreEqual(1, source.LoginCalls, "never retried");

            Assert.IsFalse(panel.ClaimQuest(0), "a quest in progress cannot be claimed");
            panel.RowButton(1).onClick.Invoke();
            Assert.AreEqual(1, source.QuestCalls);
            Assert.AreEqual(ClientDailySlots.Medium, source.LastSlot);
            source.Reply(DailyClaimResult.Failure("QUEST_EXPIRED"));
            Assert.AreEqual(OpsContent.ErrorQuestExpired, panel.MessageKey);
            Assert.AreEqual(Copy(OpsContent.ErrorQuestExpired), panel.NoteText);
            Assert.AreEqual(1, source.QuestCalls, "never retried");

            // The session gate refusing a claim is the hold copy too, never the generic error.
            Assert.AreEqual(OpsContent.ErrorLiveHold, DailyClaimResult.From(new ClientCommandOutcome(ClientCallableFault.ConnectionHold, default, "", 0)).MessageKey);
            Assert.AreEqual(OpsContent.DailyUncertain, DailyClaimResult.From(new ClientCommandOutcome(ClientCallableFault.Timeout, default, "", 0)).MessageKey);
            AssertNoRawKeys(panel);
        }

        /// <summary>Day 9 analytics: opening the Daily screen reports daily_open once, with the streak day it read.</summary>
        [Test]
        public void Daily_OpenReportsDailyOpen()
        {
            var sink = AppAnalytics.InstallDebugForTests();
            try
            {
                var shell = OpenCompany();
                shell.Apply(932f, 430f, Safes[2]);
                var panel = shell.Daily;
                var source = new HoldSource();
                panel.Bind(source);
                Assert.IsTrue(panel.Open());
                Assert.IsFalse(panel.Open(), "already open");
                Assert.AreEqual(1, sink.CountOf(AnalyticsNames.DailyOpen));
                Assert.IsTrue(source.TryGetState(out var state));
                Assert.AreEqual(state.Login.StreakDay, sink.Last.Number(AnalyticsKeys.StreakDay));
                Assert.AreEqual(source.IsDemo ? 1 : 0, sink.Last.Number(AnalyticsKeys.Demo));
            }
            finally
            {
                AppAnalytics.Restore();
            }
        }

        [UnityTest]
        public IEnumerator Daily_FitsTheFrameAtEveryScreen()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = OpenCompany();
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                shell.Apply(w, h, Safes[s]);
                shell.OpenDaily();
                var panel = shell.Daily;
                Assert.IsTrue(panel.IsOpen, label);
                yield return WaitForCopy(panel);

                var m = panel.Metrics;
                Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], m.Panel), label);
                Assert.IsTrue(ShellFrameLayout.Contains(ShellFrameLayout.Frame(w, h, Safes[s]), m.Panel), label);
                var font = m.CanvasFont(DailyLayout.MinReadablePoints);
                var texts = panel.Texts;
                for (var i = 0; i < texts.Length; i++)
                {
                    if (texts[i].gameObject.activeInHierarchy && texts[i].text.Length > 0)
                        Assert.GreaterOrEqual(texts[i].fontSize, font - 2, label + " " + texts[i].name + " readable");
                }

                var scale = m.CanvasScale;
                for (var i = 0; i < DailyLayout.Days; i++)
                    AssertPlaced(panel.TileRect(i), m.Tile(i), m, label + " tile " + i);
                for (var i = 0; i < DailyLayout.Quests; i++)
                {
                    AssertPlaced(panel.RowRect(i), m.Row(i), m, label + " row " + i);
                    var button = panel.RowButtonRect(i).rect;
                    Assert.GreaterOrEqual(button.height * scale, m.Touch - 0.5f, label + " row button " + i);
                    Assert.GreaterOrEqual(button.width * scale, m.Touch - 0.5f, label + " row button " + i);
                }

                AssertPlaced(panel.ClaimRect, m.Claim, m, label + " claim");
                AssertNoRawKeys(panel);
                AssertNoAdButton(panel);
                panel.Close();
            }
        }

        [Test]
        public void DailyCopy_NamesEachQuestType()
        {
            Assert.AreEqual(OpsContent.DailyQuestDelivery, DailyCopy.QuestTitleKey(Quest("delivery", 0, "")));
            Assert.AreEqual(OpsContent.DailyQuestDeliveryLong, DailyCopy.QuestTitleKey(Quest("delivery", 450, "")));
            Assert.AreEqual(OpsContent.DailyQuestCity, DailyCopy.QuestTitleKey(Quest("city", 0, "istanbul")));
            Assert.AreEqual(OpsContent.DailyQuestBuild, DailyCopy.QuestTitleKey(Quest("build", 0, "")));
            Assert.AreEqual(OpsContent.DailyQuestStaff, DailyCopy.QuestTitleKey(Quest("staff", 0, "")));
            Assert.AreEqual(OpsContent.DailyQuestFleet, DailyCopy.QuestTitleKey(Quest("fleet", 0, "")));
            Assert.AreEqual(OpsContent.DailyQuestOther, DailyCopy.QuestTitleKey(Quest("weekly_chain", 0, "")), "an unknown type still shows");
            Assert.AreEqual(OpsContent.DailyEasy, DailyCopy.DifficultyKey("easy"));
            Assert.AreEqual(OpsContent.DailyHard, DailyCopy.DifficultyKey("hard"));
            Assert.AreEqual(string.Empty, DailyCopy.DifficultyKey("legendary"));
            var en = System.Globalization.CultureInfo.GetCultureInfo("en-US");
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            Assert.AreEqual("10,000", DailyCopy.WholeAmount("1000000", 2, en));
            Assert.AreEqual("10.000", DailyCopy.WholeAmount("1000000", 2, tr));
            Assert.AreEqual(LocalizedFormatting.Missing, DailyCopy.WholeAmount("x", 2, en));
        }

        // ---- Helpers ----

        CompanyShell OpenCompany()
        {
            CompanyShell.LeaderboardNoticeDismissed = false;
            _company = EditorSceneManager.OpenScene(AppNavigation.CompanyScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_company);
            CompanyShell shell = null;
            var roots = _company.GetRootGameObjects();
            for (var i = 0; i < roots.Length && shell == null; i++)
                shell = roots[i].GetComponentInChildren<CompanyShell>(true);
            Assert.IsNotNull(shell);
            shell.BuildIfNeeded();
            return shell;
        }

        static ClientDailyQuest Quest(string type, int distance, string city)
        {
            return new ClientDailyQuest("easy", "q", type, "easy", 1, 0, false, false, false, "50000", 20, distance, city);
        }

        static void AssertPlaced(RectTransform rect, Rect expected, DailyLayout.Metrics m, string label)
        {
            Assert.IsNotNull(rect, label);
            var size = rect.rect.size * m.CanvasScale;
            Assert.AreEqual(expected.width, size.x, 1f, label + " width");
            Assert.AreEqual(expected.height, size.y, 1f, label + " height");
        }

        static void AssertNoAdButton(DailyPanel panel)
        {
            Assert.IsFalse(UiFeatures.RewardedAds, "rewarded ads stay hidden in v2.0");
            var buttons = panel.GetComponentsInChildren<Button>(true);
            for (var i = 0; i < buttons.Length; i++)
                StringAssert.DoesNotContain("Ad", buttons[i].name, "no ad button on the Daily screen");
        }

        static IEnumerator WaitForLabels(CompanyShell shell)
        {
            for (var frame = 0; frame < 300 && shell.ScoreTotalLabel.Length == 0; frame++)
            {
                shell.PresentScore();
                if (shell.ScoreTotalLabel.Length == 0)
                    yield return null;
            }
        }

        static IEnumerator WaitForCopy(DailyPanel panel)
        {
            for (var frame = 0; frame < 300 && (panel.TitleText.Length == 0 || panel.CopyPending); frame++)
            {
                panel.Refresh();
                if (panel.TitleText.Length == 0 || panel.CopyPending)
                    yield return null;
            }

            Assert.IsTrue(LocaleService.IsReady || panel.TitleText.Length > 0);
        }

        static void AssertNoRawKeys(DailyPanel panel)
        {
            var texts = panel.Texts;
            for (var i = 0; i < texts.Length; i++)
            {
                StringAssert.DoesNotContain("ops.", texts[i].text, texts[i].name);
                StringAssert.DoesNotContain("errors.", texts[i].text, texts[i].name);
            }
        }

        static string Format(string template, string first, string second)
        {
            return string.Format(LocaleService.CurrentCulture, template, first, second);
        }

        static OpsContent.Line Line(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i];
            }

            Assert.Fail("Missing " + key);
            return default;
        }

        static string Copy(string key)
        {
            var line = Line(key);
            var code = LocaleService.CurrentCode;
            if (code == LocaleCodes.Turkish)
                return line.Turkish;
            if (code == LocaleCodes.German)
                return line.German;
            return line.English;
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != code)
                    continue;

                var entry = table.GetEntry(key);
                return entry != null ? entry.Value : null;
            }

            Assert.Fail(code);
            return null;
        }

        /// <summary>A source that holds each claim until the test replies; the demo state otherwise.</summary>
        sealed class HoldSource : IDailySource
        {
            Action<DailyClaimResult> _pending;
            readonly ClientDailyState _state = DailyDemoSource.BuildState();

            public int LoginCalls;
            public int QuestCalls;
            public string LastSlot = string.Empty;

            public bool IsDemo => false;
            public bool Loading => false;
            public bool Failed => false;

            public bool TryGetState(out ClientDailyState state)
            {
                state = _state;
                return true;
            }

            public double ResetSeconds(float realtime)
            {
                return 3600d;
            }

            public void Refresh()
            {
            }

            public void ClaimLogin(Action<DailyClaimResult> done)
            {
                LoginCalls++;
                _pending = done;
            }

            public void ClaimQuest(string slot, Action<DailyClaimResult> done)
            {
                QuestCalls++;
                LastSlot = slot;
                _pending = done;
            }

            public void Reply(DailyClaimResult result)
            {
                var done = _pending;
                _pending = null;
                done?.Invoke(result);
            }
        }
    }
}
