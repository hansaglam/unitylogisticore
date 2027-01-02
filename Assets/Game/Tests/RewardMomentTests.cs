using System;
using System.Collections;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 8 reward and level-up screens: claim results parse into popups (LGC and XP the claim credited, a
    /// level-up only when the result's level is above the level read before), construction unlocks come from
    /// the backend's build options, the popup sits inside the safe area at 2868×1320, 1920×1080 and 932×430,
    /// pops in and is skippable, a level is celebrated once, the level watcher ignores its first read, and the
    /// Daily screen opens the popup after a confirmed claim. No ad button anywhere.
    /// </summary>
    public sealed class RewardMomentTests
    {
        static readonly Vector2[] Screens = DailyLayoutTests.Screens;
        static readonly Rect[] Safes = DailyLayoutTests.Safes;

        GameObject _root;
        Scene _company;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
            _root = null;
            CompanyShell.LeaderboardNoticeDismissed = false;
            if (_company.IsValid() && _company.isLoaded)
                EditorSceneManager.CloseScene(_company, true);
        }

        // ---- Parser and moments (pure) ----

        [Test]
        public void DailyClaimResult_ParsesTheCreditedRewardAndTheLevelAfter()
        {
            var result = Map(
                "dayKey", "2026-12-11", "slot", "medium", "questId", "q", "status", "claimed",
                "rewardMinor", "150000", "rewardXp", 40, "currency", "LGC", "scale", 2,
                "balance", "999", "xp", 260, "level", 4, "operationId", "op", "unknownField", true);
            Assert.IsTrue(ClientRewardParser.TryDailyClaim(result, out var reward));
            Assert.AreEqual("150000", reward.RewardMinor);
            Assert.AreEqual("LGC", reward.Currency);
            Assert.AreEqual(2, reward.Scale);
            Assert.AreEqual(40, reward.RewardXp);
            Assert.AreEqual(260, reward.Xp);
            Assert.AreEqual(4, reward.Level);
            Assert.IsTrue(reward.HasMoney);

            // A malformed amount reads as no money, never as an invented one; absent numbers are -1.
            Assert.IsTrue(ClientRewardParser.TryDailyClaim(Map("status", "claimed", "rewardMinor", "1.5", "currency", "LGC", "scale", 2), out var bad));
            Assert.IsFalse(bad.HasMoney);
            Assert.AreEqual(-1, bad.RewardXp);
            Assert.AreEqual(-1, bad.Level);
            Assert.IsFalse(ClientRewardParser.TryDailyClaim(Map("status", "pending"), out _), "only a claimed result");
            Assert.IsFalse(ClientRewardParser.TryDailyClaim(null, out _));
        }

        [Test]
        public void DailyClaimOutcome_CarriesTheRewardToTheScreen()
        {
            var result = Map("status", "claimed", "rewardMinor", "100000", "rewardXp", 0, "currency", "LGC", "scale", 2, "level", 3);
            var outcome = new ClientCommandOutcome(ClientCallableFault.None, new ClientEnvelope(1, "2026-12-11T00:00:00.000Z", result), "", 1);
            var claim = DailyClaimResult.From(outcome);
            Assert.IsTrue(claim.Ok);
            Assert.IsTrue(claim.HasReward);
            Assert.AreEqual("100000", claim.Reward.RewardMinor);
            Assert.AreEqual(OpsContent.DailyDone, claim.MessageKey);
            Assert.IsFalse(DailyClaimResult.From(new ClientCommandOutcome(ClientCallableFault.ConnectionHold, default, "", 0)).HasReward, "LIVE_HOLD has no reward");
        }

        [Test]
        public void FromDailyClaim_AddsALevelUpOnlyWhenTheBackendLevelRose()
        {
            var moments = new List<RewardMoment>();
            var reward = new ClientClaimReward("150000", "LGC", 2, 40, 260, 4);
            Assert.AreEqual(2, RewardMoments.FromDailyClaim(reward, false, 3, moments));
            Assert.AreEqual(RewardMomentKind.Reward, moments[0].Kind);
            Assert.AreEqual(RewardSource.DailyQuest, moments[0].Source);
            Assert.AreEqual(OpsContent.RewardTitleQuest, moments[0].TitleKey);
            Assert.AreEqual(40, moments[0].Xp);
            Assert.AreEqual(RewardMomentKind.LevelUp, moments[1].Kind);
            Assert.AreEqual(4, moments[1].Level);
            Assert.AreEqual(OpsContent.LevelUpTitle, moments[1].TitleKey);

            moments.Clear();
            Assert.AreEqual(1, RewardMoments.FromDailyClaim(reward, true, 4, moments), "same level: no level-up");
            Assert.AreEqual(OpsContent.RewardTitleLogin, moments[0].TitleKey);
            moments.Clear();
            Assert.AreEqual(1, RewardMoments.FromDailyClaim(reward, true, 0, moments), "unknown level before: no level-up");
            moments.Clear();
            Assert.AreEqual(0, RewardMoments.FromDailyClaim(new ClientClaimReward("", "", 0, 0, -1, -1), true, 3, moments), "nothing credited: no popup");
            Assert.IsFalse(RewardMoments.LeveledUp(5, 4));
            Assert.IsFalse(RewardMoments.LeveledUp(-1, 4));
        }

        [Test]
        public void FromConstruction_ListsTheBuildOptionsTheNewLevelOpened()
        {
            var options = new[]
            {
                Option(FacilityBuildTypes.ExtraRamp, 3, false),
                Option(FacilityBuildTypes.ColdRoom, 5, false),
                Option("unknown_type", 3, false)
            };
            var moments = new List<RewardMoment>();
            Assert.AreEqual(2, RewardMoments.FromConstruction(60, 2, 3, options, moments));
            Assert.AreEqual(RewardSource.Construction, moments[0].Source);
            Assert.AreEqual(OpsContent.RewardTitleConstruction, moments[0].TitleKey);
            Assert.AreEqual(60, moments[0].Xp);
            Assert.AreEqual(1, moments[1].Unlocks.Length, "only the ramp's requiredLevel 3 is in (2, 3]");
            Assert.AreEqual(OpsContent.BuildStructureExtraRamp, moments[1].Unlocks[0].NameKey);

            Assert.AreEqual(2, RewardMoments.UnlocksBetween(2, 5, options).Length);
            Assert.AreEqual(0, RewardMoments.UnlocksBetween(3, 4, options).Length);
            Assert.AreEqual(0, RewardMoments.UnlocksBetween(2, 5, new[] { Option(FacilityBuildTypes.ExtraRamp, 3, true) }).Length, "a maxed type opens nothing");

            moments.Clear();
            Assert.AreEqual(1, RewardMoments.FromConstruction(-1, 3, 3, options, moments), "no level change: the reward alone");
            Assert.IsFalse(moments[0].IsEmpty, "construction complete shows even when the XP is unknown");
        }

        [Test]
        public void Moments_MoneyIsValidatedAndDemoIsMarked()
        {
            Assert.IsFalse(RewardMoment.Reward(RewardSource.Delivery, "abc", "LGC", 2, 0).HasMoney);
            Assert.IsTrue(RewardMoment.Reward(RewardSource.Delivery, "abc", "LGC", 2, 0).IsEmpty);
            Assert.IsTrue(RewardMoment.LevelUp(0, null).IsEmpty);
            Assert.AreEqual(OpsContent.RewardTitleDelivery, RewardMoment.Reward(RewardSource.Delivery, "100", "LGC", 2, 0).TitleKey);
            Assert.IsTrue(RewardMoments.DemoReward().IsDemo);
            Assert.IsTrue(RewardMoments.DemoReward().HasMoney);
            Assert.IsTrue(RewardMoments.DemoLevelUp().IsDemo);
            Assert.AreEqual(RewardMoments.DemoLevel, RewardMoments.DemoLevelUp().Level);
            Assert.IsNotNull(UiIcons.Get(RewardMoments.DemoReward().Icon));
            Assert.IsNotNull(UiIcons.Get(RewardMoments.DemoLevelUp().Icon));
        }

        // ---- Layout (pure) ----

        [Test]
        public void Layout_CardStaysInsideTheSafeAreaAtEveryResolution()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s].x + "x" + Screens[s].y;
                var m = RewardOverlayLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s]);
                Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], m.Card), label + " card");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Card, m.Icon), label + " icon");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Card, m.Hint), label + " hint");
                for (var i = 0; i < RewardOverlayLayout.UnlockRows; i++)
                {
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Card, m.Row(i)), label + " row " + i);
                    Assert.LessOrEqual(m.Row(i).yMin, (i == 0 ? m.Sub : m.Row(i - 1)).yMin + 0.5f, label + " order");
                    Assert.GreaterOrEqual(m.Row(i).yMin, m.Hint.yMax - 0.5f, label + " rows above the hint");
                }

                Assert.Greater(m.Title.yMin, m.Headline.yMin, label);
                Assert.Greater(m.Headline.yMin, m.Sub.yMin, label);
                // Landscape and readable: type at least 12 pt on screen.
                Assert.GreaterOrEqual(m.CanvasFont(RewardOverlayLayout.HintTextPoints) * m.CanvasScale, 12f * m.Point - 1f, label);
                Assert.Greater(Screens[s].x, Screens[s].y);
            }
        }

        // ---- Popup ----

        [Test]
        public void City_ShowsItsOwnPictureNameAndXp_AtEveryResolution()
        {
            MapSceneSetup.EnsureLocalization();
            Assert.IsTrue(RewardMoment.City("", 15).IsCity == false && !RewardMoment.City("tr-65-van", 15).IsEmpty);
            foreach (var code in new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German })
            {
                Assert.IsTrue(LocaleService.TrySelect(code));
                for (var s = 0; s < Screens.Length; s++)
                {
                    if (_root != null)
                        UnityEngine.Object.DestroyImmediate(_root);
                    var label = code + " " + Screens[s];
                    var overlay = Overlay();
                    Assert.IsTrue(overlay.Show(RewardMoment.City("tr-03-afyonkarahisar", 15)), label);
                    overlay.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    overlay.RefreshCopy();
                    Assert.AreEqual("Afyonkarahisar", overlay.HeadlineText, label);
                    StringAssert.Contains("+15", overlay.SubText, label);
                    Assert.IsNotEmpty(overlay.TitleText, label);
                    Assert.AreSame(LogistiCore.Map.MapCityBanners.Get("tr-03-afyonkarahisar"), overlay.CityPicture, label);
                    var m = overlay.Metrics;
                    Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], m.Card), label + " card");
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Card, m.Icon), label + " picture");
                    Assert.AreEqual(LogistiCore.Map.MapCityBanners.Width / (float)LogistiCore.Map.MapCityBanners.Height, m.Icon.width / m.Icon.height, 0.02f, label + " its own shape");
                    Assert.GreaterOrEqual(m.Sub.yMin, m.Hint.yMax - 0.5f, label + " the XP above the hint");

                    // The next moment has its own picture again.
                    Assert.IsTrue(overlay.Show(RewardMoment.LevelUp(3, null)), label);
                    overlay.Skip();
                    overlay.Skip();
                    Assert.AreEqual(RewardMomentKind.LevelUp, overlay.Current.Kind, label);
                    Assert.IsNull(overlay.CityPicture, label);
                    Assert.IsNotNull(overlay.Picture, label);
                }
            }

            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.English));
        }

        [UnityTest]
        public IEnumerator Popup_ShowsTheRewardPopsInSkipsAndQueues()
        {
            MapSceneSetup.EnsureLocalization();
            var overlay = Overlay();
            Assert.IsFalse(overlay.gameObject.activeSelf, "hidden until something is shown");
            Assert.IsFalse(overlay.Show(RewardMoment.Reward(RewardSource.Other, "", "", 0, 0)), "an empty moment opens nothing");
            Assert.IsFalse(overlay.IsOpen);

            Assert.IsTrue(overlay.Show(RewardMoments.DemoReward()));
            Assert.IsTrue(overlay.Show(RewardMoments.DemoLevelUp()));
            overlay.Apply(Screens[2].x, Screens[2].y, Safes[2]);
            Assert.IsTrue(overlay.IsOpen);
            Assert.AreEqual(1, overlay.Waiting);
            Assert.IsTrue(overlay.Animating);
            Assert.Less(overlay.CardScale, 1f, "pops in from smaller");
            yield return WaitForCopy(overlay);
            StringAssert.StartsWith("+", overlay.HeadlineText);
            StringAssert.Contains("1", overlay.HeadlineText);
            StringAssert.Contains("40", overlay.SubText);
            Assert.IsNotEmpty(overlay.TitleText);
            Assert.IsNotEmpty(overlay.HintText);
            Assert.IsNotEmpty(overlay.DemoText, "the demo says so");

            overlay.Step(RewardOverlay.AnimationSeconds * 0.5f);
            Assert.IsTrue(overlay.Animating);
            overlay.Skip();
            Assert.IsFalse(overlay.Animating, "the first tap finishes the pop-in");
            Assert.AreEqual(1f, overlay.CardScale, 0.001f);
            Assert.AreEqual(RewardMomentKind.Reward, overlay.Current.Kind, "and stays on the reward");

            overlay.Skip();
            Assert.AreEqual(RewardMomentKind.LevelUp, overlay.Current.Kind, "the next tap shows the level-up");
            yield return WaitForCopy(overlay);
            StringAssert.Contains(RewardMoments.DemoLevel.ToString(), overlay.HeadlineText);
            Assert.AreEqual(1, overlay.UnlocksShown);
            Assert.IsNotEmpty(overlay.UnlockText(0));
            overlay.Step(RewardOverlay.AnimationSeconds);
            overlay.Skip();
            Assert.IsFalse(overlay.IsOpen, "the last tap closes");
            Assert.IsFalse(overlay.gameObject.activeSelf);

            // No buttons at all (a tap anywhere skips) and so no ad button.
            Assert.IsFalse(UiFeatures.RewardedAds);
            Assert.AreEqual(0, overlay.GetComponentsInChildren<Button>(true).Length);
        }

        /// <summary>10 Dec decision: the reward screen shows whole LGC, never the kuruş (150099 minor = 1,500 LGC).</summary>
        [UnityTest]
        public IEnumerator Popup_ShowsTheRewardInWholeLgc()
        {
            MapSceneSetup.EnsureLocalization();
            var cases = new[]
            {
                new[] { LocaleCodes.English, "+1,500 LGC" },
                new[] { LocaleCodes.Turkish, "+1.500 LGC" },
                new[] { LocaleCodes.German, "+1.500 LGC" }
            };
            try
            {
                for (var i = 0; i < cases.Length; i++)
                {
                    var overlay = Overlay();
                    Assert.IsTrue(overlay.Show(RewardMoment.Reward(RewardSource.Delivery, "150099", "LGC", 2, 40)));
                    overlay.Apply(Screens[1].x, Screens[1].y, Safes[1]);
                    Assert.IsTrue(LocaleService.TrySelect(cases[i][0]), cases[i][0]);
                    yield return WaitForCopy(overlay);
                    overlay.RefreshCopy();
                    Assert.AreEqual(cases[i][1], overlay.HeadlineText, cases[i][0]);
                    UnityEngine.Object.DestroyImmediate(_root);
                    _root = null;
                }
            }
            finally
            {
                LocaleService.TrySelect(LocaleCodes.English);
            }
        }

        [Test]
        public void Popup_ShowsThePictureOfWhatWasEarned_AndEndsUnderItsWords()
        {
            var overlay = Overlay();
            Assert.IsTrue(overlay.Show(RewardMoment.LevelUp(4, null)));
            overlay.Apply(Screens[0].x, Screens[0].y, Safes[0]);
            Assert.AreSame(CompanyPictures.Get(CompanyPictures.Score), overlay.Picture, "the cup");
            Assert.AreEqual(Color.white, overlay.PictureTint, "in its own colours");
            var short0 = overlay.Metrics.Card.height;
            Assert.IsTrue(ShellFrameLayout.Contains(Safes[0], overlay.Metrics.Card));
            Assert.Greater(overlay.Metrics.Sub.yMin, overlay.Metrics.Hint.yMax - 0.5f);
            Assert.Less(overlay.Metrics.Sub.yMin - overlay.Metrics.Hint.yMax, 12f * overlay.Metrics.Point, "no empty foot where no unlock is listed");
            overlay.Close();

            Assert.IsTrue(overlay.Show(RewardMoment.Reward(RewardSource.Construction, "", "", 0, 30)));
            overlay.Apply(Screens[0].x, Screens[0].y, Safes[0]);
            Assert.AreSame(DailyPictures.Get(DailyPictures.Build), overlay.Picture, "the digger for a finished building");
            Assert.Less(overlay.Metrics.Card.height, short0, "one line less");
            overlay.Close();
        }

        [Test]
        public void Popup_CelebratesALevelOnce()
        {
            var overlay = Overlay();
            Assert.IsTrue(overlay.Show(RewardMoment.LevelUp(4, null)));
            Assert.IsTrue(overlay.HasCelebrated(4));
            Assert.IsTrue(overlay.HasCelebrated(3));
            Assert.IsFalse(overlay.Show(RewardMoment.LevelUp(4, null)), "the same level is not shown twice");
            Assert.AreEqual(0, overlay.Waiting);
            Assert.IsTrue(overlay.Show(RewardMoment.LevelUp(5, null)));
            Assert.AreEqual(1, overlay.Waiting);
            Assert.AreSame(overlay, RewardOverlay.Attach((RectTransform)_root.transform), "one overlay per screen");
        }

        [Test]
        public void Popup_CardMatchesTheLayoutAtEveryResolution()
        {
            var overlay = Overlay();
            overlay.Show(RewardMoments.DemoLevelUp());
            for (var s = 0; s < Screens.Length; s++)
            {
                overlay.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var m = overlay.Metrics;
                var size = overlay.CardRect.rect.size * m.CanvasScale;
                Assert.AreEqual(m.Card.width, size.x, 1f, Screens[s] + " width");
                Assert.AreEqual(m.Card.height, size.y, 1f, Screens[s] + " height");
                Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], m.Card), Screens[s] + " inside the safe area");
            }
        }

        [Test]
        public void LevelWatch_FirstReadIsABaselineAndARiseShowsTheLevelUp()
        {
            var bar = AppTabBar.Attach((RectTransform)_rootTransform());
            var moments = AppMoments.Attach(bar);
            Assert.IsNotNull(moments);
            Assert.AreSame(moments, bar.GetComponent<AppMoments>(), "the tab bar carries it");
            Assert.IsFalse(moments.WatchLevel(true, "co_a", 3), "first read: baseline");
            Assert.IsFalse(moments.WatchLevel(true, "co_a", 3));
            Assert.IsNull(_root.transform.Find(RewardOverlay.ObjectName), "nothing built until needed");
            Assert.IsTrue(moments.WatchLevel(true, "co_a", 4), "a rise opens the level-up");
            var overlay = _root.transform.Find(RewardOverlay.ObjectName).GetComponent<RewardOverlay>();
            Assert.AreEqual(4, overlay.Current.Level);
            Assert.IsFalse(moments.WatchLevel(true, "co_a", 4));
            Assert.IsFalse(moments.WatchLevel(true, "co_b", 9), "another company: new baseline");
            Assert.IsFalse(moments.WatchLevel(false, null, 0), "signed out");
            Assert.IsFalse(moments.WatchLevel(true, "co_b", 10), "after sign-out the next read is a baseline again");
            overlay.Close();
            Assert.IsFalse(moments.WatchLevel(true, "co_b", 10));
        }

        [Test]
        public void LevelWatch_DoesNotRepeatALevelTheClaimPopupShowed()
        {
            var bar = AppTabBar.Attach((RectTransform)_rootTransform());
            var moments = AppMoments.Attach(bar);
            moments.NoteLevelShown(5);
            Assert.IsFalse(moments.WatchLevel(true, "co_a", 3), "before a baseline the note changes nothing: first read is the baseline");
            moments.NoteLevelShown(4);
            Assert.IsFalse(moments.WatchLevel(true, "co_a", 4), "the Facility claim already celebrated level 4");
            Assert.IsNull(_root.transform.Find(RewardOverlay.ObjectName), "no second popup");
            moments.NoteLevelShown(2);
            Assert.IsTrue(moments.WatchLevel(true, "co_a", 5), "a later rise still celebrates");
        }

        // ---- Daily screen ----

        [UnityTest]
        public IEnumerator Daily_ConfirmedClaimOpensTheRewardAndTheLevelUp()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = OpenCompany();
            var source = new ReplySource();
            shell.Daily.Bind(source);
            shell.Daily.Apply(Screens[1].x, Screens[1].y, Safes[1]);
            Assert.IsTrue(shell.Daily.Open());
            shell.Daily.Refresh();
            var claimable = -1;
            for (var i = 0; i < DailyLayout.Quests && claimable < 0; i++)
            {
                if (shell.Daily.RowInteractable(i))
                    claimable = i;
            }

            Assert.GreaterOrEqual(claimable, 0, "the demo state has one claimable quest");
            Assert.IsTrue(shell.Daily.ClaimQuest(claimable));
            source.Reply(DailyClaimResult.Success(new ClientClaimReward("150000", "LGC", 2, 40, 300, 4)));
            var overlay = shell.transform.Find(RewardOverlay.ObjectName).GetComponent<RewardOverlay>();
            Assert.IsTrue(overlay.IsOpen);
            Assert.AreEqual(RewardSource.DailyQuest, overlay.Current.Source);
            Assert.AreEqual(1, overlay.Waiting, "the demo state's level is 3; the result's 4 is a level-up");
            Assert.AreEqual(overlay.transform.parent.childCount - 1, overlay.transform.GetSiblingIndex(), "drawn above the Daily screen");
            yield return null;

            // LIVE_HOLD (the live-commands-off state) shows no reward popup.
            overlay.Close();
            shell.Daily.Refresh();
            Assert.IsTrue(shell.Daily.ClaimQuest(claimable));
            source.Reply(DailyClaimResult.Failure("LIVE_HOLD"));
            Assert.IsFalse(overlay.IsOpen);
            Assert.AreEqual(OpsContent.ErrorLiveHold, shell.Daily.MessageKey);
        }

        // ---- Keys ----

        [Test]
        public void RewardKeys_HaveCopyInEnglishTurkishAndGerman()
        {
            string[] keys =
            {
                OpsContent.RewardTitle, OpsContent.RewardTitleLogin, OpsContent.RewardTitleQuest,
                OpsContent.RewardTitleConstruction, OpsContent.RewardTitleDelivery, OpsContent.RewardContinue,
                OpsContent.RewardDemo, OpsContent.LevelUpTitle, OpsContent.LevelUpLevel, OpsContent.LevelUpUnlocks,
                OpsContent.LevelUpNone
            };
            Day8Keys.AssertOps(keys);
            Assert.AreEqual("Seviye atladın!", Day8Keys.OpsLine(OpsContent.LevelUpTitle).Turkish);
            Assert.AreEqual("Stufe {0}", Day8Keys.OpsLine(OpsContent.LevelUpLevel).German);
        }

        // ---- Helpers ----

        Transform _rootTransform()
        {
            if (_root == null)
            {
                _root = new GameObject("RewardTestRoot", typeof(RectTransform), typeof(Canvas));
                _root.hideFlags = HideFlags.DontSave;
                _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            }

            return _root.transform;
        }

        RewardOverlay Overlay()
        {
            return RewardOverlay.Attach((RectTransform)_rootTransform());
        }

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

        static IEnumerator WaitForCopy(RewardOverlay overlay)
        {
            for (var frame = 0; frame < 300 && (overlay.TitleText.Length == 0 || overlay.CopyPending); frame++)
            {
                overlay.RefreshCopy();
                if (overlay.TitleText.Length == 0 || overlay.CopyPending)
                    yield return null;
            }
        }

        static FacilityBuildOption Option(string type, int requiredLevel, bool limitReached)
        {
            return new FacilityBuildOption(type, 1, "100000", "LGC", 2, 60000, requiredLevel, 1, 1, true, limitReached, new FacilityBuildEffect[0]);
        }

        static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>();
            for (var i = 0; i + 1 < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }

        /// <summary>The demo daily state; each claim waits until the test replies.</summary>
        sealed class ReplySource : IDailySource
        {
            readonly ClientDailyState _state = DailyDemoSource.BuildState();
            Action<DailyClaimResult> _pending;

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
                _pending = done;
            }

            public void ClaimQuest(string slot, Action<DailyClaimResult> done)
            {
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
