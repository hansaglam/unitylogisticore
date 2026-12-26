using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Contracts tab on landscape phones: the Jobs panel opens expanded with the list and the
    /// selected contract side by side, every control is a 44 pt touch target, type is readable, and
    /// the panel stays between the map header and the tab bar.
    /// </summary>
    public sealed class MapJobsLandscapeTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2868f, 1320f),
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(186f, 60f, 2496f, 1200f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(59f, 21f, 814f, 409f)
        };

        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapFleetStore.ClearOverride();
            MapJobsEquipmentSelection.Clear();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        [Test]
        public void Layout_DecidesTheSplitInPoints()
        {
            Assert.AreEqual(1f, MapJobsLayout.CanvasPerPoint(44f), 0.0001f);
            Assert.AreEqual(2f, MapJobsLayout.CanvasPerPoint(88f), 0.0001f);
            Assert.AreEqual(1f, MapJobsLayout.CanvasPerPoint(0f), 0.0001f);

            Assert.IsFalse(MapJobsLayout.Split(MapJobsLayout.SplitMinPoints - 1f, 1f));
            Assert.IsTrue(MapJobsLayout.Split(MapJobsLayout.SplitMinPoints, 1f));
            Assert.IsFalse(MapJobsLayout.Split(MapJobsLayout.SplitMinPoints * 2f - 4f, 2f), "same points on a denser canvas");
            Assert.IsTrue(MapJobsLayout.Split(MapJobsLayout.SplitMinPoints * 2f, 2f));

            float[] widths = { 520f, 640f, 800f, 1200f, 1900f };
            for (var i = 0; i < widths.Length; i++)
            {
                var fraction = MapJobsLayout.ListFraction(widths[i], 1f);
                var list = widths[i] * fraction;
                Assert.GreaterOrEqual(fraction, 0.25f, widths[i].ToString());
                Assert.LessOrEqual(fraction, 0.6f, widths[i].ToString());
                Assert.GreaterOrEqual(list, MapJobsLayout.ListMinPoints - 0.5f, widths[i] + " list");
                Assert.GreaterOrEqual(widths[i] - list, MapJobsLayout.DetailMinPoints - 0.5f, widths[i] + " detail");
                Assert.AreEqual(fraction, MapJobsLayout.ListFraction(widths[i] * 3f, 3f), 0.0001f, "points, not pixels");
            }

            var three = 3f * MapJobsLayout.ActionMinPoints + 2f * MapJobsLayout.ActionGap;
            Assert.IsTrue(MapJobsLayout.ActionsInOneRow(three, 1f, 3));
            Assert.IsFalse(MapJobsLayout.ActionsInOneRow(three - 1f, 1f, 3));
            Assert.IsTrue(MapJobsLayout.ActionsInOneRow(10f, 1f, 1));

            Assert.AreEqual(19, MapJobsLayout.Font(15f, 1f, 19), "never smaller than before");
            Assert.AreEqual(34, MapJobsLayout.Font(15f, 2.275f, 14), "15 pt on a 932x430 canvas");
        }

        [Test]
        public void ContractsTab_OpensExpandedWithTheListBesideTheDetail()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                Assert.IsNotNull(canvas);
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                Assert.IsNotNull(bar);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                MapJobsStore.Override(MapJobsFixtures.Mixed());

                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    var safe = Safes[s];
                    var label = w + "x" + h;
                    shell.Apply(w, h, safe);
                    bar.Apply(w, h, safe);

                    bar.TabButton(AppTab.Contracts).onClick.Invoke();
                    Assert.IsTrue(shell.ManagementOpen, label);
                    Assert.AreEqual(MapModule.Jobs, shell.ActiveModule, label);
                    Assert.AreEqual(AppTab.Contracts, bar.Active, label);
                    Assert.IsTrue(shell.Management.Expanded, label + " the Contracts tab uses the whole width");

                    var jobs = shell.Management.Jobs;
                    Assert.AreEqual(6, jobs.ActiveRowCount, label);
                    Assert.IsTrue(jobs.SplitActive, label);
                    Assert.IsTrue(jobs.ListVisible, label);
                    Assert.IsTrue(jobs.DetailVisible, label + " the selected contract opens beside the list");
                    Assert.IsTrue(jobs.ListBesideDetail, label);
                    Assert.AreEqual("offer_izmir_istanbul", jobs.SelectedId, label);

                    AssertBetweenTheBars(shell, w, h, safe, label);
                    AssertTouchTargets(shell, w, h, label);
                    AssertReadable(jobs, w, h, label);
                    Assert.IsFalse(jobs.RowTitleOverlapsMeta(0), label);
                    Assert.IsFalse(jobs.DetailBlocksOverlap(), label);
                    Assert.IsFalse(jobs.ActionsOverlap(), label);
                    Assert.IsTrue(jobs.OriginActive, label);
                    Assert.IsTrue(jobs.DestinationActive, label);
                    Assert.IsTrue(jobs.ActionsOneRow, label + " the route actions share one row");

                    // Closing keeps the detail closed; a row opens it again beside the list.
                    jobs.CloseDetail();
                    Assert.IsFalse(jobs.DetailVisible, label);
                    Assert.IsTrue(jobs.ListVisible, label);
                    jobs.Refresh();
                    Assert.IsFalse(jobs.DetailVisible, label);
                    jobs.SetCategory(MapJobCategory.Active);
                    Assert.AreEqual("active_ankara_bursa", jobs.SelectedId, label);
                    Assert.IsTrue(jobs.DetailVisible, label + " a new category opens its selection");
                    jobs.Select("active_ankara_bursa");
                    Assert.IsTrue(jobs.ListBesideDetail, label);
                    Assert.IsFalse(jobs.DetailBlocksOverlap(), label);
                    jobs.SetCategory(MapJobCategory.Available);

                    // Fleet opens wide too; the other tabs keep the compact panel.
                    bar.TabButton(AppTab.Fleet).onClick.Invoke();
                    Assert.AreEqual(MapModule.Fleet, shell.ActiveModule, label);
                    Assert.IsTrue(shell.Management.Expanded, label);
                    bar.TabButton(AppTab.Facility).onClick.Invoke();
                    Assert.AreEqual(MapModule.Warehouses, shell.ActiveModule, label);
                    Assert.IsFalse(shell.Management.Expanded, label);
                    shell.CloseContext();
                    Assert.IsFalse(shell.ManagementOpen, label);
                }
            }
            finally
            {
                MapJobsStore.ClearOverride();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void NarrowPanel_StillStacksTheDetailWithABackButton()
        {
            var view = Attach(480f, 320f);
            MapJobsStore.Override(MapJobsFixtures.Mixed());
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            Assert.IsFalse(view.SplitActive);
            Assert.IsTrue(view.ListVisible);
            Assert.IsFalse(view.DetailVisible, "no automatic detail without room beside the list");

            view.Select("offer_izmir_istanbul");
            Assert.IsTrue(view.DetailVisible);
            Assert.IsFalse(view.ListVisible);
            view.ShowList();
            Assert.IsTrue(view.ListVisible);
            Assert.IsFalse(view.DetailVisible);
        }

        [Test]
        public void WidePanel_OpensTheSelectionAndCompactPanelKeepsItsList()
        {
            var view = Attach(1280f, 720f);
            MapJobsStore.Override(MapJobsFixtures.Mixed());
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            Assert.IsTrue(view.SplitActive);
            Assert.IsTrue(view.DetailVisible);
            Assert.IsTrue(view.ListBesideDetail);
            Assert.AreEqual(MapJobsLayout.ListShare, view.ListFractionShown, 0.0001f);

            // Compact (the rail's narrow panel) is unchanged: list only, the route in the status line.
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, false);
            Assert.IsFalse(view.SplitActive);
            Assert.IsFalse(view.DetailVisible);
            Assert.IsTrue(view.ListVisible);
        }

        [Test]
        [JobsListScreen]
        public void EquipmentSelectAndDetailClose_AreFullTouchTargets()
        {
            var view = Attach(1280f, 720f);
            MapFleetStore.Override(MapFleetSnapshot.Fixture(
                MapFleetStatus.Ready,
                new[]
                {
                    MapFleetFixtures.Truck("starter_truck", "do-not-show", true, false, MapFleetAssetStatus.Operational),
                    MapFleetFixtures.Driver("starter_driver", "do-not-show", true, false)
                }));
            var item = MapJobsFixtures.AcceptedDriverTruck();
            MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[] { item }, item.ContractId, MapJobCategory.Active));
            const float touch = 44f;
            view.Place(8f, 40f, 14f, 16f, touch, 1f, true);
            view.SetCategory(MapJobCategory.Active);
            view.Select(item.ContractId);
            Assert.IsTrue(view.DetailVisible);
            Assert.IsTrue(view.EquipmentVisible);
            Assert.Greater(view.EquipmentRowCount, 0);
            for (var i = 0; i < view.EquipmentRowCount; i++)
            {
                var hit = view.EquipmentSelectHitPixels(i);
                Assert.GreaterOrEqual(hit.height, touch - 0.5f, "select " + i);
                Assert.GreaterOrEqual(hit.width, touch - 0.5f, "select " + i);
            }

            // Owner request (21 Dec, the Fleet pattern): one close, the panel's; the detail has no × of its own (the panel's × is checked where the view sits in the panel).
            Assert.IsFalse(view.DetailCloseVisible);
            Assert.IsFalse(view.DetailBlocksOverlap());
            Assert.IsFalse(view.ActionsOverlap());
        }

        // --- Owner request (21 Dec): the Jobs screen in the Fleet pattern -------------------------------------------

        static readonly Vector2[] PatternScreens = { new Vector2(844f, 390f), new Vector2(1920f, 1080f) };
        static readonly Rect[] PatternSafes = { new Rect(47f, 21f, 750f, 369f), new Rect(0f, 0f, 1920f, 1080f) };
        static readonly string[] PatternLocales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        /// <summary>
        /// Fleet's card at 844×390 and 1920×1080 in en, tr and de: one opaque card as large as the panel, between the
        /// top bar and the tab bar; the title row with the title left and minimise and the one close right; the
        /// Open / Active / History tabs under it, whole; the list and the job detail inside the card.
        /// </summary>
        [Test]
        public void JobsTab_IsFleetsCard_TitleRowTabsListAndDetailInside_844And1920_EnTrDe()
        {
            WithPatternScene(MapJobsFixtures.Mixed(), (shell, bar, w, h, safe, label) =>
            {
                var jobs = shell.Management.Jobs;
                var management = shell.Management;
                Assert.IsTrue(management.Expanded, label);
                Assert.IsTrue(jobs.ListVisible, label);
                Assert.IsTrue(jobs.DetailVisible, label);
                Assert.IsFalse(jobs.StateVisible, label + " rows: no state block");

                // The card: opaque, as large as the panel, between the bars.
                Assert.AreEqual(1f, jobs.CardFill.color.a, 0.0001f, label + " the card is opaque");
                var card = WorldOf(jobs.CardRect);
                var panel = WorldOf(management.PanelRect);
                Assert.AreEqual(panel.xMin, card.xMin, 0.5f, label);
                Assert.AreEqual(panel.xMax, card.xMax, 0.5f, label);
                Assert.AreEqual(panel.yMin, card.yMin, 0.5f, label);
                Assert.AreEqual(panel.yMax, card.yMax, 0.5f, label);
                AssertBetweenTheBars(shell, w, h, safe, label);

                // The title row: title left, then minimise, then the one close at the right; one row.
                var title = WorldOf((RectTransform)management.SwitchButton.transform);
                var expand = WorldOf((RectTransform)management.ExpandButton.transform);
                var close = WorldOf((RectTransform)management.CloseButton.transform);
                Assert.Less(title.xMax, expand.xMin + 0.5f, label + " title left of minimise");
                Assert.Less(expand.xMax, close.xMin + 0.5f, label + " minimise left of close");
                Assert.AreEqual(title.center.y, close.center.y, 0.5f, label + " one title row");
                Assert.AreEqual(expand.center.y, close.center.y, 0.5f, label + " one title row");
                AssertInside(card, title, label + " title");
                AssertInside(card, close, label + " close");
                Assert.AreEqual(Copy(OpsContent.TitleJobs), management.SwitchButton.GetComponentInChildren<Text>(true).text, label + " title");
                var titleLabel = management.SwitchButton.GetComponentInChildren<Text>(true);
                Assert.LessOrEqual(titleLabel.preferredWidth, titleLabel.rectTransform.rect.width + 0.5f, label + " title whole");
                Assert.AreEqual(1, CloseIcons(management), label + " one close");
                Assert.IsFalse(jobs.DetailCloseVisible, label + " no second close");

                // The tabs under the title row, whole, in the card.
                var tabs = WorldOf(jobs.CategoriesRect);
                Assert.LessOrEqual(tabs.yMax, Mathf.Min(title.yMin, close.yMin) + 0.5f, label + " tabs under the title row");
                AssertInside(card, tabs, label + " tabs");
                string[] keys = { OpsContent.JobsAvailable, OpsContent.JobsActive, OpsContent.JobsHistory };
                for (var i = 0; i < keys.Length; i++)
                {
                    var tab = jobs.CategoryLabel(i);
                    Assert.AreEqual(Copy(keys[i]), tab.text, label + " tab " + i + " whole");
                    Assert.LessOrEqual(tab.preferredWidth, tab.rectTransform.rect.width + 0.5f, label + " tab " + i + " fits");
                }

                Assert.AreEqual(MapHudPalette.CyanFill, jobs.CategoryFace(0).color, label + " the open tab is lit");

                // The list and the detail in the card, under the tabs.
                var row = WorldOf(jobs.RowRect(0));
                AssertInside(card, row, label + " row");
                Assert.LessOrEqual(row.yMax, tabs.yMin + 0.5f, label + " rows under the tabs");
                var detail = WorldOf((RectTransform)jobs.DetailViewport.parent.parent);
                AssertInside(card, detail, label + " detail");
                Assert.IsFalse(jobs.RowTitleOverlapsMeta(0), label);
                Assert.IsFalse(jobs.ActionsOverlap(), label);
                if (jobs.AcceptVisible)
                    AssertInside(detail, WorldOf((RectTransform)jobs.AcceptButton.transform), label + " accept inside the detail card");
            });
        }

        /// <summary>
        /// Owner's Play at 75076f6 (5): "Yeni şehir bonusu: +1.550 LGC · yalnız bu şehre ilk sevkiyatta" was the last
        /// line of the Route tab's facts, below the fold in the first frame at 844×390. It is now its own line right
        /// under the head, inside the detail's viewport before any scroll, and the list card carries "+1.550 LGC bonus"
        /// on its title line, whole. 844×390 and 1920×1080, en/tr/de; the amounts are the backend's city read.
        /// </summary>
        [Test]
        public void CityBonus_ShowsInTheDetailsFirstFrame_AndOnTheCard_844And1920_EnTrDe()
        {
            var cities = new[]
            {
                new LogistiCore.Backend.ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false),
                new LogistiCore.Backend.ClientCityTerms("tr-35-izmir", true, 1, "620000", 2, true, "155000", true),
                new LogistiCore.Backend.ClientCityTerms("tr-34-istanbul", true, 2, "1240000", 4, false, "155000", false)
            };
            MapCityStore.Override(MapCitySnapshot.Fixture(new LogistiCore.Backend.ClientCityState("tr-06-ankara", "city_unlock_v1", "LGC", 2, cities)));
            try
            {
                WithPatternScene(MapJobsFixtures.Mixed(), (shell, bar, w, h, safe, label) =>
                {
                    var jobs = shell.Management.Jobs;
                    Assert.AreEqual("offer_izmir_istanbul", jobs.SelectedId, label);
                    var money = MapDispatchCopy.Money("155000", "LGC", 2, LocaleService.CurrentCulture);
                    Assert.IsNotEmpty(money, label);

                    // The detail: its own line, whole, in the viewport of the first frame (no scroll).
                    var line = jobs.DetailBonusLabel;
                    Assert.IsTrue(line.gameObject.activeInHierarchy, label);
                    Assert.AreEqual(MapDispatchCopy.Format(Copy(OpsContent.JobsCityBonus), money, LocaleService.CurrentCulture), line.text, label);
                    StringAssert.DoesNotContain(money, jobs.DetailBodyLabel.text, label + " not twice");
                    Assert.LessOrEqual(line.preferredHeight, line.rectTransform.rect.height + 0.5f, label + " whole");
                    var viewport = WorldOf(jobs.DetailViewport);
                    var bonus = WorldOf(line.rectTransform);
                    Assert.GreaterOrEqual(bonus.yMin, viewport.yMin - 0.5f, label + " shown in the first frame");
                    Assert.LessOrEqual(bonus.yMax, viewport.yMax + 0.5f, label);
                    var status = WorldOf(jobs.DetailStatusLabel.rectTransform);
                    Assert.GreaterOrEqual(bonus.yMin, status.yMax - 0.5f, label + " above the status");
                    Assert.IsFalse(jobs.DetailBlocksOverlap(), label);

                    // The card: "+X bonus" on the title line, whole, beside the title and the reward.
                    var index = -1;
                    for (var i = 0; i < jobs.ActiveRowCount; i++)
                    {
                        if (jobs.RowBonusText(i).Length > 0)
                        {
                            Assert.AreEqual(-1, index, label + " only the bonus job's card");
                            index = i;
                        }
                    }

                    Assert.GreaterOrEqual(index, 0, label + " the card carries the mark");
                    var mark = jobs.RowBonusLabel(index);
                    Assert.AreEqual(MapDispatchCopy.Format(Copy(OpsContent.JobsCityBonusShort), money, LocaleService.CurrentCulture), mark.text, label);
                    Assert.LessOrEqual(mark.preferredWidth, mark.rectTransform.rect.width + 0.5f, label + " the mark whole");
                    var row = WorldOf(jobs.RowRect(index));
                    var markRect = WorldOf(mark.rectTransform);
                    AssertInside(row, markRect, label + " mark in its card");
                    Assert.LessOrEqual(WorldOf(jobs.RowTitleLabel(index).rectTransform).xMax, markRect.xMin + 0.5f, label + " the title ends before the mark");
                    var reward = jobs.RowRewardLabel(index);
                    if (reward.gameObject.activeSelf)
                        Assert.LessOrEqual(markRect.xMax, WorldOf(reward.rectTransform).xMin + 0.5f, label + " the mark ends before the reward");
                    AssertReadable(jobs, w, h, label);
                });
            }
            finally
            {
                MapCityStore.ClearOverride();
            }
        }

        /// <summary>
        /// With nothing to list the card shows Fleet's state in its middle: an icon, the message whole, and "Try again"
        /// (a read asked again, never a command); while loading there is no button. 844×390 and 1920×1080, en/tr/de.
        /// </summary>
        [Test]
        public void JobsTab_EmptyOrError_ShowsFleetsStateWithTryAgain_844And1920_EnTrDe()
        {
            var offerOnly = MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[]
            {
                MapJobsFixtures.Contract("offer_ankara_bursa", MapJobContractStatus.Offered, "ankara", "bursa")
            });
            var cases = new[]
            {
                new { Name = "error", Snapshot = MapJobsFixtures.Error(), Key = OpsContent.JobsError, Retry = true, Category = MapJobCategory.Available },
                new { Name = "empty", Snapshot = MapJobsFixtures.Empty(), Key = OpsContent.JobsEmpty, Retry = true, Category = MapJobCategory.Available },
                new { Name = "empty tab", Snapshot = offerOnly, Key = OpsContent.JobsCategoryEmpty, Retry = true, Category = MapJobCategory.History },
                new { Name = "loading", Snapshot = MapJobsFixtures.Loading(), Key = OpsContent.JobsLoading, Retry = false, Category = MapJobCategory.Available }
            };

            foreach (var c in cases)
            {
                WithPatternScene(c.Snapshot, (shell, bar, w, h, safe, label) =>
                {
                    label = c.Name + " " + label;
                    var jobs = shell.Management.Jobs;
                    if (c.Category != MapJobCategory.Available)
                        jobs.SetCategory(c.Category);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(jobs.StateVisible, label + " the state block");
                    Assert.IsFalse(jobs.ListVisible, label);
                    Assert.AreEqual(Copy(c.Key), jobs.StateTitleText, label + " the message whole");
                    var message = jobs.StateTitleLabel;
                    Assert.LessOrEqual(message.preferredHeight, message.rectTransform.rect.height + 0.5f, label + " the message fits");
                    var card = WorldOf(jobs.CardRect);
                    var state = WorldOf(jobs.StateRect);
                    AssertInside(card, state, label + " state in the card");
                    AssertInside(state, WorldOf(message.rectTransform), label + " message in the state");
                    AssertBetweenTheBars(shell, w, h, safe, label);
                    Assert.AreEqual(1f, jobs.CardFill.color.a, 0.0001f, label + " opaque");
                    if (jobs.CategoriesRect != null)
                        Assert.LessOrEqual(state.yMax, WorldOf(jobs.CategoriesRect).yMin + 0.5f, label + " under the tabs");

                    var retry = jobs.StateRetryButton;
                    if (!c.Retry)
                    {
                        Assert.IsNull(retry, label + " no button while loading");
                        return;
                    }

                    Assert.IsNotNull(retry, label + " Try again");
                    var face = retry.GetComponent<UiButtonFace>();
                    Assert.AreEqual(Copy(OpsContent.FleetRetry), face.Label.text, label);
                    Assert.LessOrEqual(face.Label.preferredWidth, face.Label.rectTransform.rect.width + 0.5f, label + " Try again whole");
                    AssertInside(state, WorldOf((RectTransform)retry.transform), label + " button in the state");
                    var need = MapCommandLayout.TouchPixels(w, h) - 0.5f;
                    var hit = face.Hit != null ? face.Hit : (RectTransform)retry.transform;
                    Assert.GreaterOrEqual(hit.rect.height * shell.Management.PlacedCanvasScale, need, label + " 44 pt");
                    var invokes = MapJobsAccept.InvokeCount;
                    retry.onClick.Invoke();
                    Assert.AreEqual(invokes, MapJobsAccept.InvokeCount, label + " Try again never sends a command");
                });
            }
        }

        /// <summary>
        /// Owner (21 Dec, İ1): every card in the Jobs list shows at its right the reward (LGC, whole) and under it the
        /// backend's km and the route's duration (a duration, not a clock); the cold cargo mark stays. All of it whole
        /// and clear of the route title, the meta line and the cold icon, at 844×390 and 1920×1080 in en, tr and de.
        /// </summary>
        [Test]
        [JobsListScreen]
        public void JobsTab_EveryCardShowsRewardKmAndDurationAtTheRight_ColdMarkStays_844And1920_EnTrDe()
        {
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapDispatchDemo.Begin();
            try
            {
                WithPatternScene(MapJobsFixtures.Mixed(), (shell, bar, w, h, safe, label) =>
                {
                    var jobs = shell.Management.Jobs;
                    jobs.SetCategory(MapJobCategory.Available);
                    Canvas.ForceUpdateCanvases();
                    var snapshot = MapDispatch.Jobs;
                    var culture = LocaleService.CurrentCulture;
                    var cold = Copy(OpsContent.ColdChain);
                    Assert.IsTrue(jobs.ListVisible, label);
                    Assert.Greater(jobs.ActiveRowCount, 1, label);
                    var coldSeen = false;
                    for (var i = 0; i < jobs.ActiveRowCount; i++)
                    {
                        var at = label + " row " + i;
                        Assert.IsTrue(snapshot.TryGet(jobs.RowContractId(i), out var item), at);

                        // The values: the backend's, formatted for the language; nothing computed.
                        Assert.IsTrue(MapJobsMoney.TryFormatWhole(item.Reward, item.Currency, item.Scale, culture, out var reward), at + " reward");
                        var km = MapRouteDistance.Format(MapJobsView.TitleDistanceKm(item), culture);
                        var chosen = MapDispatch.ChosenIndex(item);
                        Assert.GreaterOrEqual(chosen, 0, at + " a route is picked");
                        Assert.IsTrue(item.RouteOptions[chosen].HasDuration, at + " the demo route has a duration");
                        var duration = LocalizedFormatting.Duration(System.TimeSpan.FromMilliseconds(item.RouteOptions[chosen].DurationMs), culture);
                        Assert.IsNotEmpty(km, at + " km");
                        Assert.IsNotEmpty(duration, at + " duration");
                        StringAssert.DoesNotContain(":", duration, at + " a duration, not a clock");

                        var rewardLabel = jobs.RowRewardLabel(i);
                        var factsLabel = jobs.RowFactsLabel(i);
                        Assert.IsTrue(rewardLabel.gameObject.activeInHierarchy, at + " reward shown");
                        Assert.IsTrue(factsLabel.gameObject.activeInHierarchy, at + " km and duration shown");
                        Assert.AreEqual(reward, rewardLabel.text, at + " the reward whole");
                        StringAssert.EndsWith("LGC", rewardLabel.text.Trim(), at + " in LGC");
                        Assert.AreEqual(MapDispatchCopy.Join(km, duration), factsLabel.text, at + " km and duration whole");
                        Assert.LessOrEqual(MapTextFit.Width(rewardLabel, rewardLabel.text), rewardLabel.rectTransform.rect.width + 0.5f, at + " reward fits");
                        Assert.LessOrEqual(MapTextFit.Width(factsLabel, factsLabel.text), factsLabel.rectTransform.rect.width + 0.5f, at + " facts fit");
                        var floor = MapJobsLayout.MinReadablePoints * MapJobsLayout.CanvasPerPoint(shell.Management.Jobs.CanvasTouch) - 0.5f;
                        Assert.GreaterOrEqual(rewardLabel.fontSize, floor, at + " reward readable");
                        Assert.GreaterOrEqual(factsLabel.fontSize, floor, at + " facts readable");

                        // At the right of the card, clear of the left column and the cold icon.
                        var rowRect = WorldOf(jobs.RowRect(i));
                        var rewardRect = WorldOf(rewardLabel.rectTransform);
                        var factsRect = WorldOf(factsLabel.rectTransform);
                        AssertInside(rowRect, rewardRect, at + " reward in the card");
                        AssertInside(rowRect, factsRect, at + " facts in the card");
                        Assert.Greater(rewardRect.center.x, rowRect.center.x, at + " reward at the right");
                        Assert.Greater(factsRect.center.x, rowRect.center.x, at + " facts at the right");
                        Assert.Greater(rewardRect.center.y, factsRect.center.y, at + " reward over the facts");
                        var titleRect = WorldOf(jobs.RowTitleRect(i));
                        var metaRect = WorldOf(jobs.RowMetaLabel(i).rectTransform);
                        Assert.LessOrEqual(titleRect.xMax, rewardRect.xMin + 0.5f, at + " title left of the reward");
                        Assert.LessOrEqual(metaRect.xMax, factsRect.xMin + 0.5f, at + " meta left of the facts");
                        Assert.IsFalse(jobs.RowTitleOverlapsMeta(i), at);
                        Assert.IsTrue(MapTextFit.WordsFit(jobs.RowTitleLabel(i)), at + " title fits");
                        Assert.IsTrue(MapTextFit.WordsFit(jobs.RowMetaLabel(i)), at + " meta fits");

                        Assert.AreEqual(item.ColdChain, jobs.RowColdVisible(i), at + " the cold mark");
                        if (!item.ColdChain)
                            continue;
                        coldSeen = true;
                        var icon = WorldOf(jobs.RowColdRect(i));
                        AssertInside(rowRect, icon, at + " cold icon in the card");
                        Assert.IsFalse(icon.Overlaps(rewardRect), at + " cold icon clear of the reward");
                        Assert.IsFalse(icon.Overlaps(titleRect), at + " cold icon clear of the title");
                        StringAssert.StartsWith(cold, jobs.RowMetaText(i), at + " the cold row says so");
                    }

                    Assert.IsTrue(coldSeen, label + " the demo's cold job is in the list");
                });
            }
            finally
            {
                MapDispatchDemo.End();
                MapDispatch.ResetForTests();
            }
        }

        void WithPatternScene(MapJobsSnapshot snapshot, System.Action<MapCommandShell, AppTabBar, float, float, Rect, string> check)
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                foreach (var locale in PatternLocales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < PatternScreens.Length; s++)
                    {
                        MapJobsStore.Override(snapshot);
                        var w = PatternScreens[s].x;
                        var h = PatternScreens[s].y;
                        var safe = PatternSafes[s];
                        shell.Apply(w, h, safe);
                        bar.Apply(w, h, safe);
                        bar.TabButton(AppTab.Contracts).onClick.Invoke();
                        shell.Apply(w, h, safe);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(shell.ManagementOpen, locale);
                        Assert.AreEqual(MapModule.Jobs, shell.ActiveModule, locale);
                        check(shell, bar, w, h, safe, locale + " " + w + "x" + h);
                        shell.CloseManagementPanel();
                    }
                }
            }
            finally
            {
                if (LocaleService.IsReady)
                    LocaleService.TrySelect(LocaleCodes.English);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static int CloseIcons(MapManagementPanel management)
        {
            var sprite = MapPanelIcons.Get(MapPanelIcons.Close);
            var count = 0;
            foreach (var image in management.GetComponentsInChildren<Image>(false))
            {
                if (image.gameObject.activeInHierarchy && image.sprite != null && sprite != null && image.sprite.name == sprite.name)
                    count++;
            }

            return count;
        }

        static string Copy(string key)
        {
            var text = LocalizationSettings.StringDatabase.GetLocalizedString(OpsContent.Table, key);
            return string.IsNullOrEmpty(text) ? key : text;
        }

        static Rect WorldOf(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static void AssertInside(Rect outer, Rect inner, string label)
        {
            Assert.GreaterOrEqual(inner.xMin, outer.xMin - 0.5f, label + " left " + inner + " in " + outer);
            Assert.LessOrEqual(inner.xMax, outer.xMax + 0.5f, label + " right " + inner + " in " + outer);
            Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.5f, label + " bottom " + inner + " in " + outer);
            Assert.LessOrEqual(inner.yMax, outer.yMax + 0.5f, label + " top " + inner + " in " + outer);
        }

        MapJobsView Attach(float width, float height)
        {
            _root = new GameObject("JobsLandscapeRoot", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)_root.transform;
            root.sizeDelta = new Vector2(width, height);
            return MapJobsView.Attach(root);
        }

        static void AssertBetweenTheBars(MapCommandShell shell, float w, float h, Rect safe, string label)
        {
            var frame = shell.Management.PlacedScreenFrame;
            var tabTop = AppTabBarLayout.Evaluate(w, h, safe).Top;
            Assert.Greater(frame.width, 1f, label);
            Assert.GreaterOrEqual(frame.yMin, tabTop - 0.5f, label + " under the tab bar " + frame);
            Assert.LessOrEqual(frame.yMax, shell.HeaderRect.yMin + 0.5f, label + " under the top bar " + frame);
            Assert.GreaterOrEqual(frame.xMin, safe.xMin - 0.5f, label + " left safe " + frame);
            Assert.LessOrEqual(frame.xMax, safe.xMax + 0.5f, label + " right safe " + frame);
        }

        static void AssertTouchTargets(MapCommandShell shell, float w, float h, string label)
        {
            var need = MapCommandLayout.TouchPixels(w, h) - 0.5f;
            var jobs = shell.Management.Jobs;
            AssertTouch(jobs.RowHitPixels(0), need, label + " row");
            AssertTouch(jobs.CategoryHitPixels(0), need, label + " category");
            // Owner request (21 Dec, the Fleet pattern): one close, the panel's; the detail has no × of its own: the panel close below is the one close.
            Assert.IsFalse(jobs.DetailCloseVisible, label + " no detail close");
            AssertTouch(jobs.OriginHitPixels(), need, label + " origin");
            AssertTouch(jobs.DestinationHitPixels(), need, label + " destination");
            AssertTouch(shell.Management.CloseHitPixels(), need, label + " panel close");
            AssertTouch(shell.Management.ExpandHitPixels(), need, label + " panel expand");
            AssertTouch(shell.Management.ChipHitPixels(), need, label + " module chip");
        }

        static void AssertTouch(Rect hit, float need, string label)
        {
            Assert.GreaterOrEqual(hit.height, need, label + " " + hit);
            Assert.GreaterOrEqual(hit.width, need, label + " " + hit);
        }

        static void AssertReadable(MapJobsView jobs, float w, float h, string label)
        {
            var scale = MapHudLayout.CanvasScale(w, h);
            var point = MapCommandLayout.PointScale(w, h);
            var texts = jobs.GetComponentsInChildren<Text>(false);
            var checkedAny = false;
            for (var i = 0; i < texts.Length; i++)
            {
                if (!texts[i].enabled || string.IsNullOrEmpty(texts[i].text))
                    continue;

                checkedAny = true;
                var points = texts[i].fontSize * scale / point;
                Assert.GreaterOrEqual(points, MapJobsLayout.MinReadablePoints * 0.95f, label + " " + texts[i].name + " " + points + " pt");
            }

            Assert.IsTrue(checkedAny, label);
        }
    }
}
