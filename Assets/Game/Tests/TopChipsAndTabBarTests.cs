using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Visual identity step 4 (16 Dec): the top of every screen is separate glass chips with no bar behind them,
    /// and the tab bar is a floating glass bar whose cells are as wide as their labels.
    /// Editor geometry is not a physical-touch PASS.
    /// </summary>
    public sealed class TopChipsAndTabBarTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f),
            new Vector2(844f, 390f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(32f, 16f, 868f, 398f),
            new Rect(0f, 0f, 844f, 390f)
        };

        static readonly AppTab[] Tabs =
        {
            AppTab.WorldMap, AppTab.Facility, AppTab.Contracts, AppTab.Fleet, AppTab.Company, AppTab.Shop
        };

        GameObject _root;
        ShellTopBar _bar;
        string _previousLocale;

        [SetUp]
        public void SetUp()
        {
            MapCompanyEconomyRead.ResetForTests();
            MapSceneSetup.EnsureLocalization();
            _previousLocale = LocaleService.CurrentCode;
            LocaleService.TrySelect(LocaleCodes.Turkish);
            MapTopHud.DemoProbeForTests = () => true;
        }

        [TearDown]
        public void TearDown()
        {
            MapTransportMenu.LiveModesForTests = null;
            if (_bar != null)
                _bar.Dispose();
            _bar = null;
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            MapTopHud.DemoProbeForTests = null;
            DevBuild.OverrideForTests = null;
            MapOperationStrip.ClearOverride();
            MapCompanyEconomyRead.ResetForTests();
            if (!string.IsNullOrEmpty(_previousLocale))
                LocaleService.TrySelect(_previousLocale);
        }

        [Test]
        public void TabBar_FloatsCentredAboveTheSafeBottom()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                var label = w + "x" + h;
                var point = UiScale.Screen(h);
                var m = AppTabBarLayout.Evaluate(w, h, safe);

                Assert.AreEqual(UiMetrics.TabBarHeight * point, m.Bar.height, 0.01f, label);
                Assert.AreEqual(UiMetrics.TabBarWidth * point, m.Bar.width, 0.01f, label);
                Assert.AreEqual(safe.center.x, m.Bar.center.x, 0.01f, label + " centred");
                Assert.AreEqual(Mathf.Max(safe.yMin, UiMetrics.Edge * point), m.Bar.yMin, 0.01f, label + " floats 8 pt up, or on the safe edge");
                Assert.GreaterOrEqual(m.Bar.yMin, UiMetrics.Edge * point - 0.01f, label);
                Assert.GreaterOrEqual(m.Bar.yMin, safe.yMin - 0.01f, label);
                Assert.AreEqual(m.Bar.yMax, m.Top, 0.01f, label);
                Assert.Less(m.Bar.width, safe.width * 0.5f, label + " leaves the map free at both sides");

                var x = m.Band.xMin;
                for (var i = 0; i < AppNavigation.TabCount; i++)
                {
                    var cell = m.Tab(i);
                    var touch = m.Touch(i);
                    Assert.AreEqual(x, cell.xMin, 0.01f, label + " cell " + i + " follows the one before");
                    Assert.GreaterOrEqual(touch.width, UiMetrics.MinTouch * point - 0.01f, label + " touch width " + i);
                    Assert.GreaterOrEqual(touch.height, UiMetrics.MinTouch * point - 0.01f, label + " touch height " + i);
                    Assert.AreEqual(m.Bar.yMin, touch.yMin, 0.01f, label + " touch " + i);
                    Assert.AreEqual(m.Bar.yMax, touch.yMax, 0.01f, label + " touch " + i);
                    x = cell.xMax;
                }

                Assert.AreEqual(m.Band.xMax, x, 0.05f, label + " cells fill the bar");
            }
        }

        [Test]
        public void TabBar_GivesEveryLabelItsWidthInThreeLanguages()
        {
            _root = new GameObject("TabRoot", typeof(RectTransform), typeof(Canvas));
            var bar = AppTabBar.Attach((RectTransform)_root.transform);
            for (var locale = 0; locale < 3; locale++)
            {
                for (var i = 0; i < Tabs.Length; i++)
                    bar.SetLabelForTests(Tabs[i], TabCopy(i, locale));

                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    var safe = Safes[s];
                    bar.Apply(w, h, safe);
                    var m = bar.Metrics;
                    var point = UiScale.Screen(h);
                    var label = locale + " " + w + "x" + h;
                    Assert.GreaterOrEqual(m.Bar.xMin, safe.xMin + UiMetrics.Edge * point - 0.01f, label);
                    Assert.LessOrEqual(m.Bar.xMax, safe.xMax - UiMetrics.Edge * point + 0.01f, label);
                    for (var i = 0; i < Tabs.Length; i++)
                    {
                        var text = bar.LabelText(Tabs[i]);
                        var drawn = text.preferredWidth * m.CanvasScale;
                        Assert.GreaterOrEqual(text.fontSize * m.CanvasScale, UiType.MinPoints * point - 0.6f, label + " size " + text.text);
                        Assert.GreaterOrEqual(m.CellWidth(i), UiMetrics.MinTouch * point - 0.01f, label + " cell " + text.text);
                        Assert.LessOrEqual(
                            drawn + UiMetrics.TabLabelPad * point * 2f,
                            m.CellWidth(i) + 0.5f,
                            label + " '" + text.text + "' keeps 6 pt at each side");
                    }
                }
            }
        }

        [Test]
        public void TabBar_LongLabelWidensItsCellNotTheOthers()
        {
            var w = 844f;
            var h = 390f;
            var safe = new Rect(0f, 0f, w, h);
            var even = AppTabBarLayout.Evaluate(w, h, safe, new[] { 30f, 30f, 30f, 30f, 30f, 30f });
            var one = AppTabBarLayout.Evaluate(w, h, safe, new[] { 30f, 30f, 120f, 30f, 30f, 30f });
            Assert.AreEqual(even.CellWidth(0), even.CellWidth(2), 0.01f, "equal labels share the bar equally");
            Assert.Greater(one.CellWidth(2), one.CellWidth(0) + 50f, "the long label's cell is the wider one");
            Assert.AreEqual(one.CellWidth(0), one.CellWidth(4), 0.01f);
            Assert.AreEqual(safe.center.x, one.Bar.center.x, 0.01f, "still centred");

            // Labels too long for the default bar widen it, up to 8 pt inside the safe area and no further.
            var wide = AppTabBarLayout.Evaluate(w, h, safe, new[] { 150f, 150f, 150f, 150f, 150f, 150f });
            Assert.Greater(wide.Bar.width, even.Bar.width + 1f);
            Assert.LessOrEqual(wide.Bar.width, safe.width - UiMetrics.Edge * 2f + 0.01f);
        }

        [Test]
        public void TabBar_MarksOnlyTheSelectedTab()
        {
            _root = new GameObject("TabRoot", typeof(RectTransform), typeof(Canvas));
            var bar = AppTabBar.Attach((RectTransform)_root.transform);
            bar.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            foreach (var selected in Tabs)
            {
                bar.SetActive(selected);
                foreach (var tab in Tabs)
                {
                    var on = tab == selected;
                    var label = selected + " / " + tab;
                    Assert.AreEqual(on, bar.Cell(tab).enabled && bar.Cell(tab).gameObject.activeInHierarchy, label + " cell");
                    // The Shop has colour of its own (28 Dec): a warm icon in a warm light and a clear label.
                    var shop = tab == AppTab.Shop;
                    // Painted, it keeps its own colours.
                    var painted = shop && UiPictures.Get(UiPictures.ShopTab) != null;
                    var tint = painted ? Color.white : on ? MapHudPalette.Cyan : shop ? MapHudPalette.Amber : MapHudPalette.InkMuted;
                    Assert.AreEqual(tint, bar.Icon(tab).color, label + " icon");
                    Assert.AreEqual(on || shop ? MapHudPalette.Ink : MapHudPalette.InkMuted, bar.LabelText(tab).color, label + " label");
                    if (shop)
                        Assert.AreEqual(!on, bar.ShopLight.enabled, label + " light");
                    Assert.AreSame(on ? UiFonts.SemiBold : UiFonts.Regular, bar.LabelText(tab).font, label + " weight");
                }
            }

            // The bar is glass, not a strip: nothing of its own image shows.
            Assert.AreEqual(0f, bar.GetComponent<Image>().color.a, 0.001f);
            Assert.IsNotNull(bar.transform.Find("Fill"));
            Assert.IsNotNull(bar.transform.Find("Line"));
            Assert.IsNull(bar.transform.Find("Indicator"), "no marker line over the tab");
        }

        /// <summary>28 Dec: bigger icons in the same bar: whole inside the lit cell and clear of the label's line.</summary>
        [Test]
        public void TabBar_BiggerIconsStayInTheCellAndOffTheLabel()
        {
            _root = new GameObject("TabRoot", typeof(RectTransform), typeof(Canvas));
            var bar = AppTabBar.Attach((RectTransform)_root.transform);
            Assert.Greater(AppTabBarLayout.IconPoints, UiMetrics.IconNav);
            for (var s = 0; s < Screens.Length; s++)
            {
                bar.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var unit = UiScale.Screen(Screens[s].y) / bar.Metrics.CanvasScale;
                foreach (var tab in Tabs)
                {
                    var label = Screens[s] + " " + tab;
                    var icon = Corners(bar.Icon(tab).rectTransform);
                    var text = Corners(bar.LabelText(tab).rectTransform);
                    var cell = Corners(bar.Cell(tab).rectTransform);
                    Assert.AreEqual(AppTabBarLayout.IconPoints * unit, bar.Icon(tab).rectTransform.rect.height, 0.01f, label);
                    Assert.LessOrEqual(icon.yMax, cell.yMax + 0.01f, label + " under the cell's top");
                    Assert.GreaterOrEqual(icon.yMin, text.yMax - 0.01f, label + " over the label");
                    Assert.GreaterOrEqual(text.yMin, cell.yMin - 0.01f, label + " label in the cell");
                }

                var light = Corners(bar.ShopLight.rectTransform);
                var glass = Corners((RectTransform)bar.transform);
                Assert.IsFalse(bar.ShopLight.raycastTarget);
                Assert.GreaterOrEqual(light.yMin, glass.yMin - 0.01f, Screens[s] + " the light ends inside the bar");
                Assert.LessOrEqual(light.yMax, glass.yMax + 0.01f, Screens[s] + " the light ends inside the bar");
                Assert.LessOrEqual(light.xMax, glass.xMax + 0.01f, Screens[s] + " the light ends inside the bar");
            }
        }

        static Rect Corners(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [Test]
        public void TabCopy_NamesTheJobsScreenTheSameEverywhere()
        {
            Assert.AreEqual("Jobs", TabCopy(2, 0));
            Assert.AreEqual("İşler", TabCopy(2, 1));
            Assert.AreEqual("Aufträge", TabCopy(2, 2));
        }

        [Test]
        public void MapHeader_IsSeparateGlassChipsWithNoBarBehindThem()
        {
            var shell = BuildMap();
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                shell.Apply(w, h, safe);
                var label = w + "x" + h;
                var scale = MapHudLayout.CanvasScale(w, h);
                var unit = UiScale.Unit(h, scale);
                var metrics = MapCommandLayout.Evaluate(w, h, safe, false);
                Assert.AreEqual(UiMetrics.TopBand * UiScale.Screen(h), safe.yMax - metrics.Header.yMin, 0.01f, label + " band");
                Assert.AreEqual(safe.yMin, metrics.Summary.yMax, 0.01f, label + " no strip under the map");
                Assert.AreEqual(safe.yMin, metrics.Viewport.yMin, 0.01f, label + " the map reaches the safe area's lower edge");

                var header = (RectTransform)Find(shell.transform, "CommandHeader");
                var image = header.GetComponent<Image>();
                Assert.AreEqual(0f, image.color.a, 0.001f, label + " no bar");
                Assert.IsFalse(image.raycastTarget, label + " the map between the chips takes the touch");

                var brand = In(header, (RectTransform)Find(header, UiTopChips.BrandChipName));
                var region = FaceIn(header, shell.RegionButton);
                var level = In(header, (RectTransform)Find(header, MapTopHud.LevelRootName));
                var balance = In(header, (RectTransform)Find(header, MapTopHud.BalanceRootName));
                var settingsButton = Find(header, MapTopHud.SettingsName).GetComponent<Button>();
                var settings = FaceIn(header, settingsButton);
                var leftPad = safe.xMin / scale;
                var rightEdge = (safe.xMax - metrics.Header.xMin) / scale;

                Assert.AreEqual(leftPad + UiMetrics.Edge * unit, brand.xMin, 0.6f, label + " brand 8 pt in");
                Assert.AreEqual(rightEdge - UiMetrics.Edge * unit, settings.xMax, 0.6f, label + " settings 8 pt in");
                var row = new[] { brand, region, level, balance, settings };
                var names = new[] { "brand", "region", "level", "balance", "settings" };
                for (var i = 0; i < row.Length; i++)
                {
                    Assert.AreEqual(UiMetrics.TopChipHeight * unit, row[i].height, 0.6f, label + " " + names[i] + " 34 pt high");
                    Assert.AreEqual(0f, row[i].yMin, 0.6f, label + " " + names[i] + " sits on the band's lower edge");
                    if (i > 0)
                    {
                        Assert.GreaterOrEqual(
                            row[i].xMin,
                            row[i - 1].xMax + UiMetrics.TopChipGap * unit - 0.6f,
                            label + " " + names[i] + " keeps 6 pt from " + names[i - 1]);
                    }
                }

                Assert.AreEqual(region.xMin, brand.xMax + UiMetrics.TopChipGap * unit, 0.6f, label + " region follows the brand");
                Assert.AreEqual(level.xMin, region.xMax + UiMetrics.TopChipGap * unit, 0.6f, label + " level follows the region");
                Assert.AreEqual(balance.xMax, settings.xMin - UiMetrics.TopChipGap * unit, 0.6f, label + " balance before settings");

                foreach (var chip in new[] { UiTopChips.BrandChipName, MapTopHud.LevelRootName, MapTopHud.BalanceRootName })
                {
                    var fill = Find(header, chip).Find(UiTopChips.GlassName + "/Fill");
                    Assert.IsNotNull(fill, label + " " + chip + " glass");
                    Assert.IsTrue(fill.GetComponent<Image>().raycastTarget, label + " " + chip + " stops a touch reaching the map");
                }

                Assert.IsNotNull(shell.RegionButton.transform.Find(UiTopChips.FaceName + "/" + UiTopChips.GlassName + "/Fill"), label);
                Assert.IsNotNull(settingsButton.transform.Find(UiTopChips.FaceName + "/" + UiTopChips.GlassName + "/Fill"), label);
                var min = UiMetrics.MinTouch * unit - 0.6f;
                var regionTouch = In(header, (RectTransform)shell.RegionButton.transform);
                var settingsTouch = In(header, (RectTransform)settingsButton.transform);
                Assert.GreaterOrEqual(regionTouch.height, min, label + " region touch");
                Assert.GreaterOrEqual(regionTouch.width, min, label + " region touch");
                Assert.GreaterOrEqual(settingsTouch.height, min, label + " settings touch");
                Assert.GreaterOrEqual(settingsTouch.width, min, label + " settings touch");
            }
        }

        [Test]
        public void MapHeader_ShowsNoControlThatDoesNothing()
        {
            var shell = BuildMap();
            for (var s = 0; s < Screens.Length; s++)
            {
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var label = Screens[s].x + "x" + Screens[s].y;
                Assert.IsFalse(Find(shell.transform, MapTopHud.GoldRootName).gameObject.activeSelf, label + " gold slot");
                Assert.IsFalse(Find(shell.transform, MapTopHud.NotificationsName).gameObject.activeSelf, label + " bell");
                Assert.IsFalse(Find(shell.transform, MapTopHud.ReputationRootName).gameObject.activeSelf, label + " reputation");
                Assert.IsTrue(Find(shell.transform, MapTopHud.SettingsName).gameObject.activeInHierarchy, label + " settings");
            }
        }

        [Test]
        public void DemoMark_IsABadgeBesideTheAmountNotPartOfIt()
        {
            var shell = BuildMap();
            shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            var header = (RectTransform)Find(shell.transform, "CommandHeader");
            var economy = Find(header, "Economy").GetComponent<Text>();
            var badge = (RectTransform)Find(header, MapTopHud.DemoBadgeName);
            var badgeText = badge.Find("Label").GetComponent<Text>();

            Assert.IsTrue(badge.gameObject.activeSelf, "the demo company is marked");
            Assert.AreEqual(Copy(OpsContent.HudDemo, 1), badgeText.text);
            Assert.AreEqual(MapHudPalette.Warn, badgeText.color);
            StringAssert.Contains("LGC", economy.text);
            StringAssert.DoesNotContain(badgeText.text, economy.text);
            StringAssert.DoesNotContain("·", economy.text);

            var balance = In(header, (RectTransform)Find(header, MapTopHud.BalanceRootName));
            var amount = In(header, economy.rectTransform);
            var mark = In(header, badge);
            Assert.GreaterOrEqual(mark.xMin, amount.xMax - 0.6f, "after the amount");
            Assert.LessOrEqual(mark.xMax, balance.xMax + 0.6f, "inside the balance chip");
            Assert.GreaterOrEqual(amount.width + 0.6f, economy.preferredWidth, "the whole amount shows");

            // A trusted read is not a demo: no badge, and the chip is as wide as the amount needs.
            MapCompanyStore.TryApplyTrusted(new ClientEconomyState(true, true, "c-1", "2500000", "LGC", 2, 90, 5, "1", "1"));
            shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            Assert.IsFalse(badge.gameObject.activeSelf);
            StringAssert.Contains("LGC", economy.text);
        }

        [Test]
        public void LevelChip_ShowsTheLevelOnADiscOverAThinXpBar()
        {
            var shell = BuildMap();
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                shell.Apply(w, h, Safes[s]);
                var label = w + "x" + h;
                var unit = UiScale.Unit(h, MapHudLayout.CanvasScale(w, h));
                var header = (RectTransform)Find(shell.transform, "CommandHeader");
                var chip = (RectTransform)Find(header, MapTopHud.LevelRootName);
                Assert.IsTrue(chip.gameObject.activeSelf, label);
                var disc = In(header, (RectTransform)chip.Find("LevelBadge"));
                var number = In(header, chip.Find("LevelValue") as RectTransform);
                var name = In(header, chip.Find("LevelLabel") as RectTransform);
                var track = In(header, chip.Find("XpTrack") as RectTransform);
                Assert.AreEqual(MapTopHud.DiscPoints * unit, disc.width, 0.6f, label);
                Assert.AreEqual(disc.center.x, number.center.x, 0.6f, label + " the number is on the disc");
                Assert.AreEqual(MapTopHud.XpBarHeightPoints * unit, track.height, 0.6f, label + " 3 pt bar");
                Assert.GreaterOrEqual(track.width, MapTopHud.XpBarPoints * unit - 0.6f, label);
                Assert.LessOrEqual(track.yMax, name.yMin + 0.6f, label + " the bar is under the level's name");
                Assert.GreaterOrEqual(name.xMin, disc.xMax, label);
                Assert.AreEqual(MapHudPalette.Cyan, chip.Find("XpFill").GetComponent<Image>().color, label);
            }
        }

        [Test]
        public void StatusChip_FloatsOverTheMapBesideTheTransportControl()
        {
            // Visual identity step 6 (owner, 17 December): the map shows no transport control while road is the
            // only live mode. This test measures the control as it returns with a second mode (rail).
            MapTransportMenu.LiveModesForTests = 2;
            // The chip no longer speaks while operations are unconfigured; a read that failed is the state that
            // puts it on the map without a delivery. Its place and look are measured exactly as before.
            MapOperationStrip.Override(MapOperationSnapshot.Error());
            DevBuild.OverrideForTests = true;
            var shell = BuildMap();
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                shell.Apply(w, h, safe);
                var label = w + "x" + h;
                var scale = MapHudLayout.CanvasScale(w, h);
                var point = UiScale.Screen(h);
                Assert.IsTrue(shell.SummaryVisible, label);
                var chip = (RectTransform)Find(shell.transform, "SummaryBar");
                var rect = OnScreen(chip, safe, scale);
                var metrics = MapCommandLayout.Evaluate(w, h, safe, false);
                Assert.AreEqual(UiMetrics.StatusHeight * point, rect.height, 1f, label + " 26 pt");
                Assert.GreaterOrEqual(rect.xMin, metrics.Viewport.xMin - 0.5f, label);
                Assert.LessOrEqual(rect.xMax, metrics.Viewport.xMax - UiMetrics.Edge * point + 1f, label);
                Assert.GreaterOrEqual(rect.yMin, metrics.Viewport.yMin - 0.5f, label);
                Assert.Less(rect.yMax, metrics.Viewport.center.y, label + " in the map's lower half");
                Assert.Less(rect.width, metrics.Viewport.width * 0.5f, label + " as wide as its line, not the screen");
                Assert.AreEqual(0f, chip.GetComponent<Image>().color.a, 0.001f, label + " glass, not a strip");
                Assert.IsNotNull(chip.Find(UiTopChips.GlassName + "/Fill"), label);

                var line = chip.Find("Label").GetComponent<Text>();
                Assert.GreaterOrEqual(line.rectTransform.rect.width + 0.6f, line.preferredWidth, label + " the whole line shows");
            }

            // A panel covers the map: the chip goes with it.
            shell.OpenManagement(MapModule.Jobs);
            Assert.IsFalse(shell.SummaryVisible);
            shell.CloseContext();
            Assert.IsTrue(shell.SummaryVisible);

            // Unconfigured operations: no chip, in a development build or a release player.
            MapOperationStrip.ClearOverride();
            foreach (var development in new[] { true, false })
            {
                DevBuild.OverrideForTests = development;
                shell.RefreshStrip();
                shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
                Assert.IsFalse(shell.SummaryVisible, "no chip while operations are unconfigured, development " + development);
            }
        }

        [Test]
        public void ShellTopBar_PutsItsChipsWhereTheMapHeaderDoes()
        {
            var shell = BuildMap();
            var barRoot = new GameObject("ShellRoot", typeof(RectTransform), typeof(Canvas));
            _bar = ShellTopBar.Build((RectTransform)barRoot.transform, ShellWidgets.Builtin());
            // Loads the bar's copy from the tables, as its shell does: the same Turkish words the map header shows.
            _bar.Subscribe();
            try
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    shell.Apply(w, h, Safes[s]);
                    _bar.Apply(w, h, Safes[s]);
                    var label = w + "x" + h;
                    var mapHeader = (RectTransform)Find(shell.transform, "CommandHeader");
                    Assert.AreEqual(0f, _bar.Header.GetComponent<Image>().color.a, 0.001f, label + " no bar");
                    Assert.IsNull(_bar.Header.Find("TopBarRule"), label + " no rule under the chips");
                    foreach (var chip in new[] { UiTopChips.BrandChipName, MapTopHud.LevelRootName, MapTopHud.BalanceRootName, MapTopHud.SettingsName })
                    {
                        var onMap = In(mapHeader, (RectTransform)Find(mapHeader, chip));
                        var off = In(_bar.Header, (RectTransform)Find(_bar.Header, chip));
                        Assert.AreEqual(onMap.xMin, off.xMin, 0.6f, label + " " + chip);
                        Assert.AreEqual(onMap.xMax, off.xMax, 0.6f, label + " " + chip);
                        Assert.AreEqual(onMap.yMin, off.yMin, 0.6f, label + " " + chip);
                        Assert.AreEqual(onMap.height, off.height, 0.6f, label + " " + chip);
                    }

                    Assert.IsFalse(Find(_bar.Header, MapTopHud.GoldRootName).gameObject.activeSelf, label);
                    Assert.IsFalse(Find(_bar.Header, MapTopHud.NotificationsName).gameObject.activeSelf, label);
                }
            }
            finally
            {
                _bar.Dispose();
                _bar = null;
                Object.DestroyImmediate(barRoot);
            }
        }

        [Test]
        public void ShellTopBar_AsksForAnotherLayoutWhenTheCanvasScaleSettles()
        {
            _root = new GameObject("ShellRoot", typeof(RectTransform), typeof(Canvas));
            _bar = ShellTopBar.Build((RectTransform)_root.transform, ShellWidgets.Builtin());
            Assert.IsFalse(_bar.MeasuredAtAnotherScale, "nothing measured yet");
            _bar.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            Assert.IsFalse(_bar.MeasuredAtAnotherScale);

            // The canvas scaler sets the scale after the first layout; text then measures differently.
            var canvas = _root.GetComponent<Canvas>();
            canvas.scaleFactor = canvas.scaleFactor * 0.4f;
            Assert.IsTrue(_bar.MeasuredAtAnotherScale);
            _bar.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            Assert.IsFalse(_bar.MeasuredAtAnotherScale);
        }

        [Test]
        public void Tutorial_PointsAtTheTabAsTheBarLaidItOut()
        {
            var w = 844f;
            var h = 390f;
            var safe = new Rect(0f, 0f, w, h);
            var tabs = AppTabBarLayout.Evaluate(w, h, safe, new[] { 90f, 30f, 120f, 30f, 30f, 30f });
            var plain = AppTabBarLayout.Evaluate(w, h, safe);
            Assert.Greater(Mathf.Abs(tabs.Tab(3).xMin - plain.Tab(3).xMin), 4f, "the two bars place this tab differently");

            var m = AppTutorialLayout.Evaluate(w, h, safe, AppTab.Fleet, tabs);
            var cell = tabs.Tab(3);
            Assert.LessOrEqual(m.Hole.xMin, cell.xMin + 0.01f);
            Assert.GreaterOrEqual(m.Hole.xMax, cell.xMax - 0.01f);
            Assert.AreEqual(cell.center.x, m.Hole.center.x, 0.5f, "the hole is around the bar's own cell");
        }

        [Test]
        public void MapNameLayers_StayUnderTheShellWhicheverIsAttachedFirst()
        {
            _root = new GameObject("LayerRoot", typeof(RectTransform), typeof(Canvas));
            var shell = new GameObject("CommandShell", typeof(RectTransform), typeof(MapCommandShell));
            shell.transform.SetParent(_root.transform, false);
            var country = new GameObject("CountryLabels", typeof(RectTransform)).transform;
            var water = new GameObject("WaterLabels", typeof(RectTransform)).transform;

            // A screen opened straight into a panel attaches the name layers after the shell has laid out.
            country.SetParent(_root.transform, false);
            MapCommandShell.KeepUnderShell(country);
            water.SetParent(_root.transform, false);
            MapCommandShell.KeepUnderShell(water);
            Assert.Less(country.GetSiblingIndex(), shell.transform.GetSiblingIndex(), "country names under the panels");
            Assert.Less(water.GetSiblingIndex(), shell.transform.GetSiblingIndex(), "sea names under the panels");
            Assert.Less(country.GetSiblingIndex(), water.GetSiblingIndex(), "the layers keep their own order");

            // Already under the shell: nothing moves.
            MapCommandShell.KeepUnderShell(country);
            Assert.AreEqual(0, country.GetSiblingIndex());
            Assert.AreEqual(2, shell.transform.GetSiblingIndex());
        }

        MapCommandShell BuildMap()
        {
            _root = new GameObject("TopChipsRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            return _root.GetComponent<MapCommandShell>();
        }

        /// <summary>An item's rectangle in <paramref name="space"/>'s canvas units, measured from its lower left.</summary>
        static Rect In(RectTransform space, RectTransform item)
        {
            Assert.IsNotNull(item);
            var corners = new Vector3[4];
            item.GetWorldCorners(corners);
            var min = space.InverseTransformPoint(corners[0]);
            var max = space.InverseTransformPoint(corners[2]);
            var origin = space.rect.min;
            return Rect.MinMaxRect(min.x - origin.x, min.y - origin.y, max.x - origin.x, max.y - origin.y);
        }

        /// <summary>The visible face of a chip that is a button (its touch area is larger).</summary>
        static Rect FaceIn(RectTransform space, Button button)
        {
            return In(space, (RectTransform)button.transform.Find(UiTopChips.FaceName));
        }

        /// <summary>An item under the shell's safe root, in screen pixels.</summary>
        static Rect OnScreen(RectTransform item, Rect safe, float scale)
        {
            var parent = (RectTransform)item.parent;
            var local = In(parent, item);
            return new Rect(safe.xMin + local.xMin * scale, safe.yMin + local.yMin * scale, local.width * scale, local.height * scale);
        }

        static string TabCopy(int tab, int locale)
        {
            var key = ShellContent.TabKeys[tab];
            for (var i = 0; i < ShellContent.Lines.Length; i++)
            {
                var line = ShellContent.Lines[i];
                if (line.Key != key)
                    continue;
                return locale == 1 ? line.Turkish : locale == 2 ? line.German : line.English;
            }

            Assert.Fail("Missing " + key);
            return null;
        }

        static string Copy(string key, int locale)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key != key)
                    continue;
                return locale == 1 ? line.Turkish : locale == 2 ? line.German : line.English;
            }

            Assert.Fail("Missing " + key);
            return null;
        }

        static Transform Find(Transform root, string name)
        {
            if (root == null)
                return null;
            if (root.name == name)
                return root;

            for (var i = 0; i < root.childCount; i++)
            {
                var hit = Find(root.GetChild(i), name);
                if (hit != null)
                    return hit;
            }

            return null;
        }
    }
}
