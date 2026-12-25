using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The badges (ACHIEVEMENT_CONTRACT, 25 Dec): the client shows what the backend counted and counts nothing itself. The
    /// button on the Company picture stays clear of the depot's name and the words; the screen shows all twelve at once,
    /// whole in three languages on phones with and without a notch.
    /// </summary>
    public sealed class AchievementTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2532f, 1170f), new Vector2(1334f, 750f), new Vector2(2868f, 1320f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 844f, 390f), new Rect(0f, 0f, 1920f, 1080f), new Rect(141f, 63f, 2250f, 1107f), new Rect(0f, 0f, 1334f, 750f), new Rect(186f, 60f, 2496f, 1200f)
        };

        Scene _company;
        string _seen;

        [SetUp]
        public void SetUp()
        {
            _seen = PlayerPrefs.GetString(AchievementSource.SeenKey, "");
            PlayerPrefs.DeleteKey(AchievementSource.SeenKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (_seen.Length > 0)
                PlayerPrefs.SetString(AchievementSource.SeenKey, _seen);
            else
                PlayerPrefs.DeleteKey(AchievementSource.SeenKey);
            CompanyShell.LeaderboardNoticeDismissed = false;
            if (_company.IsValid() && _company.isLoaded)
                EditorSceneManager.CloseScene(_company, true);
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        // ---- The answer ----

        [Test]
        public void Parser_KeepsTheRowsAsTheyCame()
        {
            Assert.IsTrue(ClientAchievementParser.TryParse(Answer(Row("first_delivery", 1, 1, true), Row("region_full", 6, 13, false, "ic_anadolu"), Row("later_badge", 2, 9, false)), out var rows));
            Assert.AreEqual(3, rows.Length);
            Assert.IsTrue(rows[0].Earned);
            Assert.AreEqual("ic_anadolu", rows[1].Region);
            Assert.AreEqual(6, rows[1].Progress);
            Assert.AreEqual(13, rows[1].Target);
            Assert.AreEqual(-1, AchievementCopy.Index(rows[2].Id), "a badge of a later version is known to have no picture here");
        }

        [Test]
        public void Parser_RefusesWhatContradictsItself()
        {
            Assert.IsFalse(ClientAchievementParser.TryParse(null, out _));
            Assert.IsFalse(ClientAchievementParser.TryParse("text", out _));
            var early = Answer(Row("first_delivery", 0, 1, false));
            early["achievementsReady"] = false;
            Assert.IsFalse(ClientAchievementParser.TryParse(early, out _), "the company is not ready");
            Assert.IsFalse(ClientAchievementParser.TryParse(Answer(Row("trucks_2", 3, 2, true)), out _), "past its target");
            Assert.IsFalse(ClientAchievementParser.TryParse(Answer(Row("trucks_2", 1, 2, true)), out _), "earned too early");
            Assert.IsFalse(ClientAchievementParser.TryParse(Answer(Row("trucks_2", 2, 2, false)), out _), "reached but not earned");
            Assert.IsFalse(ClientAchievementParser.TryParse(Answer(Row("trucks_2", 0, 0, true)), out _), "no target");
            Assert.IsFalse(ClientAchievementParser.TryParse(Answer(Row("", 0, 1, false)), out _), "no name");
        }

        [Test]
        public void Source_ShowsNothingUntilItIsRead_AndABrokenAnswerChangesNothing()
        {
            var source = AchievementSource.Live(new ClientReadSession());
            Assert.IsFalse(source.TryGet(out _));
            Assert.IsTrue(source.Apply(Answer(Row("first_delivery", 1, 1, true), Row("trucks_2", 1, 2, false))));
            var version = source.Version;
            Assert.IsFalse(source.Apply("broken"));
            Assert.AreEqual(version, source.Version);
            Assert.IsTrue(source.TryGet(out var rows));
            Assert.AreEqual(2, rows.Length);
        }

        [Test]
        public void ABadgeIsNewUntilItWasLookedAt()
        {
            var source = AchievementSource.Live(new ClientReadSession());
            source.Apply(Answer(Row("first_delivery", 1, 1, true), Row("trucks_2", 1, 2, false)));
            source.TryGet(out var rows);
            Assert.IsTrue(source.IsNew(rows[0]));
            Assert.IsFalse(source.IsNew(rows[1]), "not earned");
            source.MarkSeen();
            Assert.IsFalse(source.IsNew(rows[0]));
            source.Apply(Answer(Row("first_delivery", 1, 1, true), Row("trucks_2", 2, 2, true)));
            source.TryGet(out rows);
            Assert.IsFalse(source.IsNew(rows[0]));
            Assert.IsTrue(source.IsNew(rows[1]), "earned since");

            var demo = AchievementSource.Demo();
            demo.TryGet(out rows);
            Assert.IsFalse(demo.IsNew(rows[0]));
        }

        [Test]
        public void TheScreenSpeaksFirstOfANewBadge_ElseOfTheNearestGoal()
        {
            ClientAchievement[] rows =
            {
                new ClientAchievement("first_delivery", 1, 1, true, ""), new ClientAchievement("deliveries_25", 18, 25, false, ""),
                new ClientAchievement("trucks_4", 2, 4, false, ""), new ClientAchievement("trucks_2", 2, 2, true, "")
            };
            Assert.AreEqual(1, AchievementsPanel.First(rows, new bool[4]));
            Assert.AreEqual(3, AchievementsPanel.First(rows, new[] { false, false, false, true }));
        }

        [Test]
        public void EveryBadgeHasItsPicture()
        {
            AchievementSource.Demo().TryGet(out var rows);
            Assert.AreEqual(AchievementsPanel.Columns * AchievementsPanel.Rows, rows.Length);
            var pictures = new HashSet<Sprite>();
            for (var i = 0; i < rows.Length; i++)
            {
                Assert.AreEqual(i, AchievementCopy.Index(rows[i].Id), "the contract's order");
                var picture = AchievementCopy.Picture(rows[i]);
                Assert.IsNotNull(picture, rows[i].Id);
                Assert.IsTrue(pictures.Add(picture), rows[i].Id + " has a picture of its own");
            }
        }

        // ---- On the screen ----

        [Test]
        public void TheButton_IsClearOfTheNameAndTheWords([Values("en", "tr", "de")] string code)
        {
            var shell = Open(code);
            shell.BindScore(CompanyScoreSource.Demo());
            shell.BindBadges(AchievementSource.Demo());
            for (var s = 0; s < Screens.Length * 2; s++)
            {
                CompanyShell.LeaderboardNoticeDismissed = s >= Screens.Length;
                var screen = Screens[s % Screens.Length];
                shell.Apply(screen.x, screen.y, Safes[s % Screens.Length]);
                var label = code + " " + screen + (CompanyShell.LeaderboardNoticeDismissed ? "" : " strip");
                Assert.AreEqual("3 / 12", shell.BadgesText, label);
                var m = CompanyShellLayout.Evaluate(screen.x, screen.y, Safes[s % Screens.Length], !CompanyShell.LeaderboardNoticeDismissed);
                var place = World((RectTransform)shell.BadgesButton.transform);
                Assert.IsTrue(ShellFrameLayout.Contains(World(shell.SceneRect), place), label + " on the picture");
                var perPoint = World(shell.SceneRect).width / m.Scene.width * m.Point;
                Assert.GreaterOrEqual(Mathf.Min(place.width, place.height), UiMetrics.MinTouch * perPoint - 0.5f, label + " a touch target");
                Assert.IsFalse(place.Overlaps(World(shell.BoardLabel.rectTransform)), label + " clear of the name on the depot");
                foreach (var text in shell.Words)
                    Assert.IsFalse(place.Overlaps(Drawn(text)), label + " clear of " + text.name);
                foreach (var text in shell.BadgesButton.GetComponentsInChildren<Text>(false))
                    Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 1f, label + " " + text.name + " fits");
            }
        }

        [Test]
        public void TheButton_WaitsForAnAnswer_AndGivesWayToTryAgain()
        {
            var shell = Open(LocaleCodes.German);
            var badges = AchievementSource.Live(new ClientReadSession());
            shell.BindBadges(badges);
            shell.Apply(844f, 390f, Safes[0]);
            Assert.AreEqual("", shell.BadgesText, "nothing read, nothing shown");
            shell.OpenBadges();
            Assert.IsFalse(shell.Badges.IsOpen);

            badges.Apply(Answer(Row("first_delivery", 1, 1, true), Row("trucks_2", 1, 2, false)));
            shell.Apply(844f, 390f, Safes[0]);
            Assert.AreEqual("1 / 2", shell.BadgesText);

            var score = CompanyScoreSource.Live(new ClientReadSession());
            shell.BindScore(score);
            score.MarkFailed();
            shell.Apply(844f, 390f, Safes[0]);
            Assert.IsTrue(shell.RetryVisible);
            Assert.AreEqual("", shell.BadgesText, "the message stands there");
        }

        [Test]
        public void TheScreen_ShowsAllBadgesWhole([Values("en", "tr", "de")] string code)
        {
            var shell = Open(code);
            shell.BindBadges(AchievementSource.Demo());
            for (var s = 0; s < Screens.Length; s++)
            {
                var screen = Screens[s];
                var label = code + " " + screen;
                shell.Apply(screen.x, screen.y, Safes[s]);
                shell.OpenBadges();
                var panel = shell.Badges;
                Assert.IsTrue(panel.IsOpen, label);
                Assert.AreEqual(12, panel.Count, label);
                Assert.AreEqual(4, panel.Selected, label + " the nearest goal first");
                var frame = World(panel.PanelRect);
                var perPoint = UiScale.Factor(screen.y) * World(shell.CardRect).width / CompanyShellLayout.Evaluate(screen.x, screen.y, Safes[s], true).Notice.width;
                for (var i = 0; i < panel.Count; i++)
                {
                    var cell = World((RectTransform)panel.Cell(i).transform);
                    Assert.IsTrue(ShellFrameLayout.Contains(frame, cell), label + " badge " + i + " on the screen");
                    Assert.GreaterOrEqual(Mathf.Min(cell.width, cell.height), UiMetrics.MinTouch * perPoint, label + " badge " + i + " a touch target");
                    for (var j = 0; j < i; j++)
                        Assert.IsFalse(cell.Overlaps(World((RectTransform)panel.Cell(j).transform)), label + " " + i + " over " + j);
                    panel.Cell(i).onClick.Invoke();
                    Assert.AreEqual(i, panel.Selected, label);
                    Assert.IsNotEmpty(panel.HowText, label + " " + i);
                    StringAssert.DoesNotContain("ops.", panel.HowText);
                    StringAssert.DoesNotContain("{", panel.HowText);
                    foreach (var text in panel.Texts)
                    {
                        StringAssert.DoesNotContain("ops.", text.text, label);
                        StringAssert.DoesNotContain("…", text.text, label);
                        var box = text.rectTransform.rect;
                        if (text.horizontalOverflow == HorizontalWrapMode.Overflow)
                            Assert.LessOrEqual(text.preferredWidth, box.width + 1f, label + " '" + text.text + "' fits");
                        else
                            Assert.LessOrEqual(text.preferredHeight, box.height + 2f, label + " '" + text.text + "' fits");
                    }
                }

                panel.CloseButton.onClick.Invoke();
                Assert.IsFalse(panel.IsOpen, label);
                Assert.AreEqual(0, panel.Texts.Length, label + " nothing is left behind");
            }
        }

        [Test]
        public void ANewBadge_IsMarked_AndIsNotNewAfterClosing()
        {
            var shell = Open(LocaleCodes.Turkish);
            var badges = AchievementSource.Live(new ClientReadSession());
            badges.Apply(Answer(Row("first_delivery", 1, 1, true), Row("trucks_2", 1, 2, false), Row("cold_room", 1, 1, true)));
            badges.MarkSeen();
            badges.Apply(Answer(Row("first_delivery", 1, 1, true), Row("trucks_2", 2, 2, true), Row("cold_room", 1, 1, true)));
            shell.BindBadges(badges);
            shell.Apply(844f, 390f, Safes[0]);
            shell.OpenBadges();
            Assert.AreEqual(1, shell.Badges.Selected, "it speaks of the new one");
            Assert.IsNotNull(shell.Badges.Cell(1).transform.Find("New"));
            Assert.IsNull(shell.Badges.Cell(0).transform.Find("New"));
            shell.Badges.Close();
            badges.TryGet(out var rows);
            Assert.IsFalse(badges.IsNew(rows[1]));
        }

        CompanyShell Open(string code)
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Assert.IsTrue(LocaleService.TrySelect(code), code);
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

        static Dictionary<string, object> Answer(params object[] rows)
        {
            return new Dictionary<string, object>
            {
                { "hasCompany", true }, { "achievementsReady", true }, { "policy", "achievements_v1" }, { "earned", 0 }, { "achievements", new List<object>(rows) }
            };
        }

        static Dictionary<string, object> Row(string id, int progress, int target, bool earned, string region = null)
        {
            var row = new Dictionary<string, object> { { "achievementId", id }, { "progress", progress }, { "target", target }, { "earned", earned } };
            if (region != null)
                row["region"] = region;
            return row;
        }

        static Rect Drawn(Text text)
        {
            var box = World(text.rectTransform);
            var width = text.preferredWidth * box.width / Mathf.Max(0.001f, text.rectTransform.rect.width);
            return new Rect(text.alignment == TextAnchor.MiddleRight ? box.xMax - width : box.xMin, box.yMin, width, box.height);
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
