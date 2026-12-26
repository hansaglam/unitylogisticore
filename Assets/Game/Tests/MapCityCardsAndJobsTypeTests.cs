using System.Globalization;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The owner's 2nd Unity test on İ4 (12 Dec): a job opens with the shortest route picked (one orange line from
    /// the start); the city panel's job cards are two lines, "→ destination" (the only text that may end with "…")
    /// over reward · duration, which are never cut, in en/tr/de at three resolutions with long names
    /// (Kahramanmaraş, Afyonkarahisar); a small warehouse bonus line under the jobs shows the backend's own
    /// percentage; the expanded Contracts panel uses the same type sizes as the city and Fleet panels, and its text
    /// stays whole.
    /// </summary>
    public sealed class MapCityCardsAndJobsTypeTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2532f, 1170f),
            new Vector2(1920f, 1080f),
            new Vector2(844f, 390f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(141f, 63f, 2250f, 1107f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(47f, 21f, 750f, 369f)
        };

        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        /// <summary>The three cards of the city panel tests, in their order.</summary>
        static readonly string[] Destinations = { "tr-46-kahramanmaras", "tr-03-afyonkarahisar", "tr-77-yalova" };

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapRoutePreview.Clear();
            LocaleService.TrySelect(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        // --- city panel cards (engine) -------------------------------------------------------------------------

        [Test]
        public void CityCards_TwoLinesRewardAndDurationNeverCut_ThreeResolutionsEnTrDeLongNames()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[]
                {
                    Offer("c-kahramanmaras", "tr-46-kahramanmaras", "2992000", true, new[]
                    {
                        Option("rt-06-46-shortest", MapRouteKind.Shortest, 9945000, 500),
                        Option("rt-06-46-fastest", MapRouteKind.Fastest, 9000000, 500),
                        Option("rt-06-46-nomotorway", MapRouteKind.NoMotorway, 11000000, 500)
                    }),
                    Offer("c-afyon", "tr-03-afyonkarahisar", "992050", false, new[]
                    {
                        Option("rt-06-03-shortest", MapRouteKind.Shortest, 201000, 1500),
                        Option("rt-06-03-fastest", MapRouteKind.Fastest, 199800, 1500)
                    }),
                    Offer("c-yalova", "tr-77-yalova", "412500", false, new[]
                    {
                        Option("rt-06-77-shortest", MapRouteKind.Shortest, 201000, 1500)
                    })
                }));

                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                        shell.CloseContext();
                        Fb12CityPanelAndCargoTests.PinScale(shell, Screens[s].x, Screens[s].y);
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        shell.ShowCity("tr-06-ankara");
                        var panel = shell.CityPanel;
                        Assert.IsTrue(panel.gameObject.activeInHierarchy, label);
                        Assert.AreEqual(3, panel.OfferRowCount, label);
                        var scale = MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y);
                        var readable = MapJobsLayout.MinReadablePoints / scale - 0.5f;
                        for (var i = 0; i < panel.OfferRowCount; i++)
                        {
                            var where = label + " card " + i;
                            var title = panel.OfferTitleLabel(i);
                            var meta = panel.OfferMetaLabel(i);
                            Assert.AreEqual(HorizontalWrapMode.Overflow, title.horizontalOverflow, where + " line 1 is one line");
                            Assert.AreEqual(HorizontalWrapMode.Overflow, meta.horizontalOverflow, where + " line 2 is one line");
                            var cardRect = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(i));
                            var titleRect = MapCityPanelFeedbackTests.WorldRect(title.rectTransform);
                            var metaRect = MapCityPanelFeedbackTests.WorldRect(meta.rectTransform);
                            Assert.LessOrEqual(metaRect.yMax, titleRect.yMin + 0.01f, where + " line 2 under line 1");
                            Assert.GreaterOrEqual(metaRect.yMin, cardRect.yMin - 0.01f, where + " inside the card");
                            Assert.LessOrEqual(titleRect.yMax, cardRect.yMax + 0.01f, where + " inside the card");
                            AssertFits(title, where + " title");
                            AssertFits(meta, where + " meta");
                            // Step 5 (16 Dec): line 1 is the destination's name (after the origin where it fits), never
                            // cut; line 2 is cargo · weight; the reward and the duration are the card's right column.
                            Assert.IsTrue(MapCities.TryGet(Destinations[i], out var city), where);
                            Assert.AreEqual(MapCities.Name(city, locale), panel.OfferTitle(i), where + " the whole destination");
                            Assert.IsTrue(panel.DestinationFits(i), where + " the destination is drawn whole");
                            StringAssert.EndsWith("18 t", panel.OfferMeta(i), where + " the weight on line 2");

                            // Reward and duration are whole, each on its own label.
                            var reward = panel.OfferReward(i);
                            var duration = panel.OfferDuration(i);
                            Assert.IsFalse(string.IsNullOrEmpty(reward), where);
                            Assert.IsFalse(string.IsNullOrEmpty(duration), where + " the picked route's game time");
                            Assert.IsEmpty(panel.OfferDurationBelow(i), where + " the duration takes no line of its own");
                            AssertWhole(panel.OfferRewardLabel(i), reward, where + " reward");
                            AssertWhole(panel.OfferDurationLabel(i), duration, where + " duration");
                            var rewardRect = MapCityPanelFeedbackTests.WorldRect(panel.OfferRewardLabel(i).rectTransform);
                            var durationRect = MapCityPanelFeedbackTests.WorldRect(panel.OfferDurationLabel(i).rectTransform);
                            Assert.LessOrEqual(durationRect.yMax, rewardRect.yMin + 0.01f, where + " the duration under the reward");
                            Assert.GreaterOrEqual(durationRect.yMin, cardRect.yMin - 0.01f, where + " inside the card");
                            Assert.LessOrEqual(rewardRect.yMax, cardRect.yMax + 0.01f, where + " inside the card");
                            Assert.LessOrEqual(titleRect.xMax, rewardRect.xMin + 0.5f, where + " the destination leaves the reward alone");
                            Assert.LessOrEqual(MapTextFit.Width(meta, meta.text), meta.rectTransform.rect.width + 0.5f, where + " line 2 fits its room");
                            Assert.LessOrEqual(metaRect.xMax, Mathf.Min(rewardRect.xMin, durationRect.xMin) + 0.5f, where + " line 2 leaves the right column alone");
                            StringAssert.DoesNotEndWith("…", panel.OfferMeta(i), where + " the weight is never cut");
                            Assert.GreaterOrEqual(meta.fontSize, readable, where + " at least 12 pt");
                            Assert.GreaterOrEqual(panel.OfferRewardLabel(i).fontSize, readable, where + " reward at least 12 pt");
                            Assert.GreaterOrEqual(panel.OfferDurationLabel(i).fontSize, readable, where + " duration at least 12 pt");
                            var hit = MapManagementLayout.HitRect(panel.OfferRect(i), scale);
                            Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, where);
                        }

                        Assert.IsTrue(panel.OfferColdVisible(0), label + " the cold job carries the cold icon");
                        Assert.IsFalse(panel.OfferColdVisible(1), label);
                        // 9920.50: whole LGC, the fraction dropped toward zero (12 Dec, fb3 b).
                        StringAssert.EndsWith("920 LGC", panel.OfferReward(1), label + " whole LGC");
                        StringAssert.DoesNotContain("50", panel.OfferReward(1), label + " no decimals");
                        StringAssert.DoesNotContain(",00", panel.OfferReward(2), label + " whole LGC without zero decimals");
                        StringAssert.DoesNotContain(".00", panel.OfferReward(2), label);

                        // The bonus badge in the warehouse row, over the jobs: the backend's lowest–highest percentage.
                        Assert.IsTrue(panel.BonusFromBackend, label);
                        StringAssert.Contains("5", panel.BonusText, label);
                        StringAssert.Contains("15", panel.BonusText, label);
                        StringAssert.Contains("–", panel.BonusText, label);
                        StringAssert.DoesNotContain("…", panel.BonusText, label + " the badge is whole");
                        var bonus = panel.BonusLabel;
                        AssertFits(bonus, label + " bonus badge");
                        Assert.LessOrEqual(MapTextFit.Width(bonus, bonus.text), bonus.rectTransform.rect.width + 0.5f, label + " the badge text fits the badge");
                        var firstCard = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(0));
                        var bonusRect = MapCityPanelFeedbackTests.WorldRect(bonus.rectTransform);
                        var image = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect);
                        Assert.GreaterOrEqual(bonusRect.yMin, firstCard.yMax - 0.01f, label + " over the jobs");
                        Assert.LessOrEqual(bonusRect.yMax, image.yMin + 0.01f, label + " under the banner");
                        var font = MapCommandLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s], true).CanvasFont;
                        Assert.Less(bonus.fontSize, font, label + " a small badge");
                    }
                }

                // A route pick repaints the open panel: the card shows that route's time and is fitted again.
                Assert.IsTrue(MapDispatch.ChooseRoute("c-afyon", "rt-06-03-fastest"));
                var picked = shell.CityPanel;
                Assert.AreEqual(MapDispatchCopy.Duration(199800, LocaleService.CurrentCulture), picked.OfferDuration(1));
                AssertWhole(picked.OfferDurationLabel(1), picked.OfferDuration(1), "after a route pick");
                AssertFits(picked.OfferMetaLabel(1), "after a route pick");
                AssertFits(picked.OfferTitleLabel(0), "after a route pick");

                // Without a backend bonus there is no bonus copy at all: the client never writes a share of its own.
                LocaleService.TrySelect(LocaleCodes.Turkish);
                MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[]
                {
                    Offer("c-yalova", "tr-77-yalova", "412500", false, new[] { Option("rt-06-77-shortest", MapRouteKind.Shortest, 201000, 0) })
                }));
                shell.ShowCity("tr-06-ankara");
                Assert.IsFalse(shell.CityPanel.BonusFromBackend);
                Assert.IsEmpty(shell.CityPanel.BonusText, "no bonus badge without the backend's share");
                Assert.IsFalse(shell.CityPanel.BonusLabel.gameObject.activeInHierarchy, "no bonus badge without the backend's share");
            }
            finally
            {
                LocaleService.TrySelect(LocaleCodes.English);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>
        /// Owner decision 12 Dec (fb3 c): the city panel keeps its width; cold cargo is the snowflake icon only (no
        /// "Soğuk yük" word). Step 5 (16 Dec): the card carries no route-count tag any more ("2 rota", "Tek rota");
        /// the route is chosen on the job screen. The destination, the reward and the duration stay whole.
        /// </summary>
        [Test]
        public void CityCards_ColdIsOnlyTheIconAndThereIsNoRouteTag_ThreeResolutionsEnTrDe()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[]
                {
                    Offer("c-kahramanmaras", "tr-46-kahramanmaras", "2992000", true, new[]
                    {
                        Option("rt-06-46-shortest", MapRouteKind.Shortest, 9945000, 500),
                        Option("rt-06-46-fastest", MapRouteKind.Fastest, 9000000, 500),
                        Option("rt-06-46-nomotorway", MapRouteKind.NoMotorway, 11000000, 500)
                    }),
                    Offer("c-afyon", "tr-03-afyonkarahisar", "992050", true, new[]
                    {
                        Option("rt-06-03-shortest", MapRouteKind.Shortest, 201000, 1500),
                        Option("rt-06-03-fastest", MapRouteKind.Fastest, 199800, 1500)
                    }),
                    Offer("c-yalova", "tr-77-yalova", "412500", false, new[]
                    {
                        Option("rt-06-77-shortest", MapRouteKind.Shortest, 201000, 1500)
                    })
                }));

                var coldWords = new[] { "Cold cargo", "Soğuk yük", "Kühlfracht" };
                var widths = new float[Screens.Length];
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                        shell.CloseContext();
                        Fb12CityPanelAndCargoTests.PinScale(shell, Screens[s].x, Screens[s].y);
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        var before = shell.CityPanel != null ? ((RectTransform)shell.CityPanel.transform).rect.width : 0f;
                        shell.ShowCity("tr-06-ankara");
                        var panel = shell.CityPanel;
                        Assert.AreEqual(3, panel.OfferRowCount, label);
                        var width = ((RectTransform)panel.transform).rect.width;
                        if (before > 1f)
                            Assert.AreEqual(before, width, 0.5f, label + " the panel keeps its width");
                        if (widths[s] < 1f)
                            widths[s] = width;
                        Assert.AreEqual(widths[s], width, 0.5f, label + " the same width in every language");

                        Assert.IsTrue(panel.OfferColdVisible(0), label + " the snowflake marks cold cargo");
                        Assert.IsTrue(panel.OfferColdVisible(1), label);
                        Assert.IsFalse(panel.OfferColdVisible(2), label);
                        for (var i = 0; i < panel.OfferRowCount; i++)
                        {
                            var where = label + " card " + i;
                            Assert.IsEmpty(panel.OfferRoutes(i), where + " no route tag on the card");
                            var tagRect = panel.OfferRoutesRect(i);
                            Assert.IsTrue(tagRect == null || !tagRect.gameObject.activeInHierarchy, where + " no route tag on the card");
                            foreach (var text in panel.OfferRect(i).GetComponentsInChildren<Text>(false))
                            {
                                for (var w = 0; w < coldWords.Length; w++)
                                    StringAssert.DoesNotContain(coldWords[w], text.text, where + " " + text.name + " no cold word");
                                StringAssert.DoesNotContain("rota", text.text, where + " " + text.name + " no route count");
                                StringAssert.DoesNotContain("Route", text.text, where + " " + text.name);
                                StringAssert.DoesNotContain("route", text.text, where + " " + text.name);
                            }

                            StringAssert.EndsWith("18 t", panel.OfferMeta(i), where + " the weight is never cut");
                            StringAssert.DoesNotContain("…", panel.OfferTitle(i), where + " the destination is never cut");
                            Assert.IsTrue(panel.DestinationFits(i), where + " the destination is drawn whole");
                            AssertWhole(panel.OfferRewardLabel(i), panel.OfferReward(i), where + " reward");
                            AssertWhole(panel.OfferDurationLabel(i), panel.OfferDuration(i), where + " duration");

                            var card = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(i));
                            var meta = MapCityPanelFeedbackTests.WorldRect(panel.OfferMetaLabel(i).rectTransform);
                            var title = MapCityPanelFeedbackTests.WorldRect(panel.OfferTitleLabel(i).rectTransform);
                            var reward = MapCityPanelFeedbackTests.WorldRect(panel.OfferRewardLabel(i).rectTransform);
                            var duration = MapCityPanelFeedbackTests.WorldRect(panel.OfferDurationLabel(i).rectTransform);
                            Assert.IsFalse(title.Overlaps(reward), where + " the destination leaves the reward alone");
                            Assert.IsFalse(meta.Overlaps(duration), where + " line 2 leaves the duration alone");
                            if (panel.OfferColdVisible(i))
                            {
                                var cold = MapCityPanelFeedbackTests.WorldRect(panel.OfferColdRect(i));
                                Assert.IsTrue(card.Contains(cold.min) && card.Contains(cold.max), where + " the snowflake is inside the card");
                                Assert.IsFalse(cold.Overlaps(title), where + " the snowflake leaves the destination alone");
                                Assert.IsFalse(cold.Overlaps(meta), where + " the snowflake leaves cargo · weight alone");
                                Assert.IsFalse(cold.Overlaps(reward), where + " the snowflake leaves the reward alone");
                                Assert.IsFalse(cold.Overlaps(duration), where + " the snowflake leaves the duration alone");
                                Assert.GreaterOrEqual(cold.xMin, title.xMax - 0.5f, where + " the snowflake at the end of line 1");
                            }

                            var metaLabel = panel.OfferMetaLabel(i);
                            Assert.LessOrEqual(MapTextFit.Width(metaLabel, metaLabel.text), metaLabel.rectTransform.rect.width + 0.5f, where + " line 2 fits its room");
                        }
                    }
                }
            }
            finally
            {
                LocaleService.TrySelect(LocaleCodes.English);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>
        /// fb9: on the first open the plate, warehouse and card lines stood whole, cut at the panel's edge without "…"
        /// and over the route tags: new copy reached the labels without a layout. The panel now fits stale copy again
        /// on its next frame, with the shell's last layout.
        /// </summary>
        [Test]
        public void CityPanel_FitsCopyThatCameWithoutALayout_844And1920()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                MapDispatchDemo.Begin();
                for (var s = 1; s < Screens.Length; s++)
                {
                    var label = Screens[s].x + "x" + Screens[s].y;
                    shell.CloseContext();
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    shell.ShowCity("tr-06-ankara");
                    var panel = shell.CityPanel;
                    Assert.IsTrue(panel.Fitted, label + " the shell lays the panel out");
                    Assert.IsFalse(panel.RefitIfStale(), label + " nothing to fit again");

                    // A repaint puts the whole copy back; without a layout it would stay whole.
                    panel.Present("tr-06-ankara");
                    Assert.IsFalse(panel.Fitted, label);
                    Assert.IsTrue(panel.RefitIfStale(), label + " the next frame fits it");
                    Assert.IsTrue(panel.Fitted, label);
                    foreach (var text in panel.GetComponentsInChildren<Text>(false))
                    {
                        if (string.IsNullOrEmpty(text.text) || text.horizontalOverflow != HorizontalWrapMode.Overflow)
                            continue;
                        Assert.LessOrEqual(
                            MapTextFit.Width(text, text.text),
                            text.rectTransform.rect.width + 0.5f,
                            label + " " + text.name + " \"" + text.text + "\" fits its line");
                    }
                }
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        // --- expanded Contracts panel type (engine) -------------------------------------------------------------

        [Test]
        [JobsListScreen]
        public void JobsPanel_ExpandedUsesTheContextPanelTypeAndKeepsItsTextWhole_ThreeResolutions()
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
                MapDispatchDemo.Begin();
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var w = Screens[s].x;
                        var h = Screens[s].y;
                        var label = locale + " " + w + "x" + h;
                        shell.Apply(w, h, Safes[s]);
                        bar.Apply(w, h, Safes[s]);
                        bar.TabButton(AppTab.Contracts).onClick.Invoke();
                        Assert.IsTrue(shell.Management.Expanded, label);
                        var jobs = shell.Management.Jobs;
                        jobs.SetCategory(MapJobCategory.Available);
                        jobs.Select(MapDispatchDemo.JobYalova);
                        Assert.IsTrue(jobs.DetailVisible, label);

                        // The shell lays out above the tab bar (2f2d3ef, 8 Dec), so its context font, the token
                        // the city panel and Fleet use, comes from that area, not the whole safe area.
                        var metrics = MapCommandLayout.Evaluate(w, h, AppTabBarLayout.Above(w, h, Safes[s]), shell.ContextOpen);
                        var body = metrics.CanvasFont;
                        var name = Mathf.Max(metrics.CanvasTitle, body);
                        var small = Mathf.RoundToInt(body * 0.92f);

                        // The same tokens as the city panel and Fleet (the old caps kept it near half on 2532×1170).
                        Assert.GreaterOrEqual(jobs.RowTitleLabel(0).fontSize, name - 3, label + " row title");
                        Assert.GreaterOrEqual(jobs.RowMetaLabel(0).fontSize, small, label + " row meta");
                        Assert.GreaterOrEqual(jobs.DetailNameLabel.fontSize, name, label + " detail name");
                        if (jobs.HeadShowsReward)
                            // fb13 (owner decision): on a short viewport the reward reads in the pinned head's line, in
                            // the compact form that fits beside the whole name: never below the label size.
                            Assert.GreaterOrEqual(jobs.DetailHeadTailLabel.fontSize, small, label + " reward in the head");
                        else
                            Assert.GreaterOrEqual(jobs.DetailRewardLabel.fontSize, name, label + " reward");
                        AssertFits(jobs.RowTitleLabel(0), label + " row title");
                        AssertFits(jobs.RowMetaLabel(0), label + " row meta");
                        AssertFits(jobs.OriginLabel, label + " show origin");
                        AssertFits(jobs.DestinationLabel, label + " show destination");
                        AssertFits(jobs.AcceptLabel, label + " accept");
                        Assert.GreaterOrEqual(jobs.AcceptLabel.fontSize, small, label + " accept");

                        var card = jobs.RouteCard;
                        Assert.AreEqual(3, card.OptionCount, label);
                        Assert.IsTrue(card.OptionSelected(0), label + " the shortest is preselected");
                        Assert.AreEqual(MapDispatchCopy.SelectedOptionColor, card.OptionColor(0), label);
                        Assert.AreEqual(0, MapRoutePreview.Picked, label + " its map line is orange");
                        for (var i = 0; i < card.OptionCount; i++)
                        {
                            var title = card.OptionTitleLabel(i);
                            var facts = card.OptionFactsLabel(i);
                            Assert.GreaterOrEqual(title.fontSize, body - 3, label + " option title " + i);
                            Assert.GreaterOrEqual(facts.fontSize, small - 2, label + " option facts " + i);
                            AssertFits(title, label + " option title " + i);
                            AssertFits(facts, label + " option facts " + i);
                            Assert.LessOrEqual(facts.preferredHeight, facts.rectTransform.rect.height + 1f,
                                label + " option facts " + i + " every line shows: \"" + facts.text + "\"");
                        }
                    }
                }
            }
            finally
            {
                MapDispatchDemo.End();
                LocaleService.TrySelect(LocaleCodes.English);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        // --- helpers -------------------------------------------------------------------------------------------

        /// <summary>The label shows <paramref name="expected"/> whole: the same text, no "…", inside its own rect.</summary>
        static void AssertWhole(Text text, string expected, string label)
        {
            Assert.IsNotNull(text, label);
            Assert.IsTrue(text.gameObject.activeInHierarchy, label + " is shown");
            Assert.AreEqual(expected, text.text, label + " whole");
            StringAssert.DoesNotContain("…", text.text, label);
            Assert.LessOrEqual(MapTextFit.Width(text, text.text), text.rectTransform.rect.width + 0.5f, label + " fits its line at size " + text.fontSize);
        }

        static void AssertFits(Text text, string label)
        {
            if (text == null || !text.gameObject.activeInHierarchy || string.IsNullOrEmpty(text.text))
                return;
            Assert.IsTrue(MapTextFit.WordsFit(text), label + ": \"" + text.text + "\" breaks inside a word or overflows at size " + text.fontSize);
        }

        internal static MapRouteOption Option(string id, MapRouteKind kind, long durationMs, int bonusBps)
        {
            var settlement = new MapDeliverySettlement(
                "500000", "90000", "50000", "20000", "70000", "230000", "270000", "LGC", 2,
                bonusBps, bonusBps > 0 ? "40500" : "");
            return new MapRouteOption(id, kind, default, 433, 365, false, 335, durationMs, 22, settlement, new string[0]);
        }

        internal static MapJobsItem Offer(string id, string destination, string reward, bool cold, MapRouteOption[] options)
        {
            return new MapJobsItem(
                id,
                MapJobContractStatus.Offered,
                false,
                "tr-06-ankara",
                destination,
                "general_freight",
                "18",
                "t",
                reward,
                "LGC",
                2,
                "",
                MapJobDeliveryStatus.None,
                "",
                "",
                coldChain: cold,
                routeOptions: options);
        }
    }

    /// <summary>The engine-free half of <see cref="MapCityCardsAndJobsTypeTests"/>: preselect, card values, compact money.</summary>
    public sealed class MapCityCardsModelTests
    {
        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatch.ResetForTests();
            MapJobsStore.ClearOverride();
        }

        // --- shortest route preselected (engine-free) ---------------------------------------------------------

        [Test]
        public void Preselect_IsTheBackendsShortestRouteAndThePlayersPickWins()
        {
            var options = new[]
            {
                MapCityCardsAndJobsTypeTests.Option("rt-06-46-fastest", MapRouteKind.Fastest, 180000, 1500),
                MapCityCardsAndJobsTypeTests.Option("rt-06-46-shortest", MapRouteKind.Shortest, 201000, 1500),
                MapCityCardsAndJobsTypeTests.Option("rt-06-46-nomotorway", MapRouteKind.NoMotorway, 240000, 1500)
            };
            var item = MapCityCardsAndJobsTypeTests.Offer("c1", "tr-46-kahramanmaras", "992000", false, options);
            MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[] { item }));

            Assert.AreEqual(1, MapDispatch.PreselectedIndex(item), "the option the backend calls shortest, wherever it is");
            Assert.AreEqual("rt-06-46-shortest", MapDispatch.ChosenRoute(item));
            Assert.AreEqual(1, MapDispatch.ChosenIndex(item));
            Assert.IsTrue(MapDispatch.RouteReady(item), "accept needs no extra tap");

            Assert.IsTrue(MapDispatch.ChooseRoute("c1", "rt-06-46-fastest"));
            Assert.AreEqual(0, MapDispatch.ChosenIndex(item), "the player's pick wins");

            var noKind = MapCityCardsAndJobsTypeTests.Offer("c2", "tr-03-afyonkarahisar", "100", false, new[]
            {
                MapCityCardsAndJobsTypeTests.Option("rt-a", MapRouteKind.Unknown, 1000, 0),
                MapCityCardsAndJobsTypeTests.Option("rt-b", MapRouteKind.Fastest, 900, 0)
            });
            Assert.AreEqual(0, MapDispatch.PreselectedIndex(noKind), "without a shortest kind: the backend's first");
            var none = MapCityCardsAndJobsTypeTests.Offer("c3", "tr-34-istanbul", "100", false, new MapRouteOption[0]);
            Assert.AreEqual(-1, MapDispatch.PreselectedIndex(none));
            Assert.AreEqual("", MapDispatch.ChosenRoute(none), "an older contract has nothing to pick");
            Assert.IsTrue(MapDispatch.RouteReady(none));
        }

        [Test]
        public void CityOffers_CarryThePickedRoutesDurationAndBackendBonus()
        {
            var item = MapCityCardsAndJobsTypeTests.Offer("c1", "tr-46-kahramanmaras", "992000", true, new[]
            {
                MapCityCardsAndJobsTypeTests.Option("rt-06-46-shortest", MapRouteKind.Shortest, 201000, 500),
                MapCityCardsAndJobsTypeTests.Option("rt-06-46-fastest", MapRouteKind.Fastest, 180000, 700)
            });
            MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[] { item }));

            var offers = MapCityPanelModel.Offers(MapDispatch.Jobs, "tr-06-ankara");
            Assert.AreEqual(1, offers.Count);
            Assert.AreEqual(201000, offers[0].DurationMs, "the shortest route's game time");
            Assert.AreEqual(500, offers[0].WarehouseBonusBps, "the backend's pinned bonus, not a client value");
            Assert.IsTrue(offers[0].Cold);
            Assert.AreEqual(2, offers[0].OptionCount);

            Assert.IsTrue(MapDispatch.ChooseRoute("c1", "rt-06-46-fastest"));
            offers = MapCityPanelModel.Offers(MapDispatch.Jobs, "tr-06-ankara");
            Assert.AreEqual(180000, offers[0].DurationMs, "follows the player's pick");
            Assert.AreEqual(700, offers[0].WarehouseBonusBps);

            var old = MapCityCardsAndJobsTypeTests.Offer("c2", "tr-34-istanbul", "100", false, new MapRouteOption[0]);
            MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[] { old }));
            offers = MapCityPanelModel.Offers(MapDispatch.Jobs, "tr-06-ankara");
            Assert.IsFalse(offers[0].HasDuration, "no route options: no duration");
            Assert.AreEqual(0, offers[0].WarehouseBonusBps);
        }

        [Test]
        public void CityCardMoney_IsWholeLgcWithoutDecimals()
        {
            // Owner decision 12 Dec (fb3 b): no decimals anywhere; the fraction is dropped toward zero (10 Dec rule).
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var en = CultureInfo.GetCultureInfo("en-US");
            Assert.AreEqual("9.920 LGC", MapDispatchCopy.Money("992000", "LGC", 2, tr));
            Assert.AreEqual("9,920 LGC", MapDispatchCopy.Money("992000", "LGC", 2, en));
            Assert.AreEqual("9.920 LGC", MapDispatchCopy.Money("992099", "LGC", 2, tr), "the fraction is dropped, never rounded up");
            Assert.AreEqual("", MapDispatchCopy.Money("12.5", "LGC", 2, tr));
        }
    }
}
