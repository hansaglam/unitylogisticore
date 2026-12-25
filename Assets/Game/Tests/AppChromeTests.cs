using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// v2.0 shared chrome: the bottom tab bar, the shared top bar, and the transport menu that replaced the rail.
    /// Editor geometry is not a physical-touch PASS.
    /// </summary>
    public sealed class AppChromeTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(1920f, 1080f),
            new Vector2(1280f, 720f),
            new Vector2(844f, 390f),
            new Vector2(2868f, 1320f),
            new Vector2(1024f, 768f),
            new Vector2(2048f, 1536f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(0f, 0f, 1280f, 720f),
            new Rect(47f, 21f, 750f, 369f),
            new Rect(186f, 60f, 2496f, 1200f),
            new Rect(0f, 0f, 1024f, 768f),
            new Rect(0f, 20f, 2048f, 1496f)
        };

        // Not in the top bar: fuel and energy (fuel is a per-delivery cost) and any diamond currency.
        static readonly string[] TopBarForbidden =
        {
            "fuel", "energy", "yakıt", "yakit", "enerji", "energie", "kraftstoff", "treibstoff",
            "elmas", "diamond", "diamant"
        };

        // The premium currency is Altın; no copy anywhere names a diamond currency.
        static readonly string[] CurrencyForbidden = { "elmas", "diamond", "diamant" };

        [TearDown]
        public void TearDown()
        {
            MapTransportMenu.LiveModesForTests = null;
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        [Test]
        public void Tabs_RouteToTheirScreensAndMapPanels()
        {
            Assert.AreEqual(6, AppNavigation.TabCount);
            Assert.AreEqual(AppNavigation.TabCount, AppNavigation.Tabs.Length);
            Assert.AreEqual(AppNavigation.TabCount, ShellContent.TabKeys.Length);
            Assert.AreEqual(AppNavigation.TabCount, AppTabBar.TabNames.Length);
            Assert.AreEqual(AppTab.WorldMap, AppNavigation.Tabs[0]);
            Assert.AreEqual(AppTab.Facility, AppNavigation.Tabs[1]);
            Assert.AreEqual(AppTab.Contracts, AppNavigation.Tabs[2]);
            Assert.AreEqual(AppTab.Fleet, AppNavigation.Tabs[3]);
            Assert.AreEqual(AppTab.Company, AppNavigation.Tabs[4]);
            Assert.AreEqual(AppTab.Shop, AppNavigation.Tabs[5]);

            AppNavigation.BlockSceneLoad = true;
            AppNavigation.SceneAvailableOverride = _ => false;

            ExpectMapTab(AppTab.WorldMap, MapModule.None);
            ExpectMapTab(AppTab.Contracts, MapModule.Jobs);
            ExpectMapTab(AppTab.Fleet, MapModule.Fleet);
            Assert.IsFalse(AppNavigation.TryTakeShopRequest(), "Fleet's tab does not ask for the Shop");

            // The Shop is a page of the Fleet panel; the request says which of the two is meant, once.
            AppNavigation.ShowTab(AppTab.Shop);
            Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
            Assert.AreEqual(AppTab.Shop, AppNavigation.LastTab);
            Assert.IsTrue(AppNavigation.TryTakeMapRequest(out var shop));
            Assert.AreEqual(MapModule.Fleet, shop);
            Assert.IsTrue(AppNavigation.TryTakeShopRequest());
            Assert.IsFalse(AppNavigation.TryTakeShopRequest());
            AppNavigation.ShowTab(AppTab.Shop);
            AppNavigation.ShowTab(AppTab.Fleet);
            Assert.IsFalse(AppNavigation.TryTakeShopRequest(), "the next request replaces the Shop's");
            AppNavigation.ClearMapRequest();

            // Facility is not in the build on this branch: the warehouse panel stands in for it.
            Assert.IsFalse(AppNavigation.FacilityAvailable);
            AppNavigation.ShowTab(AppTab.Facility);
            Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
            Assert.AreEqual(AppTab.Facility, AppNavigation.LastTab);
            Assert.IsTrue(AppNavigation.TryTakeMapRequest(out var fallback));
            Assert.AreEqual(MapModule.Warehouses, fallback);
            Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.TabDestination(AppTab.Facility).SceneName);

            AppNavigation.SceneAvailableOverride = name => name == AppNavigation.FacilitySceneName;
            Assert.IsTrue(AppNavigation.FacilityAvailable);
            AppNavigation.ShowTab(AppTab.Facility);
            Assert.AreEqual(AppNavigation.FacilitySceneName, AppNavigation.LastDestination.SceneName);
            Assert.AreEqual(AppTab.Facility, AppNavigation.LastTab);
            Assert.IsFalse(AppNavigation.HasMapRequest);
            Assert.AreEqual(MapModule.None, AppNavigation.MapModuleFor(AppTab.Facility));

            AppNavigation.ShowTab(AppTab.Company);
            Assert.AreEqual(AppNavigation.CompanySceneName, AppNavigation.LastDestination.SceneName);
            Assert.AreEqual(AppTab.Company, AppNavigation.LastTab);
            Assert.IsFalse(AppNavigation.HasMapRequest);

            // Market moved under Company; Road stays on the world map.
            Assert.AreEqual(AppTab.Contracts, AppNavigation.TabFor(MapModule.Jobs));
            Assert.AreEqual(AppTab.Fleet, AppNavigation.TabFor(MapModule.Fleet));
            Assert.AreEqual(AppTab.Facility, AppNavigation.TabFor(MapModule.Warehouses));
            Assert.AreEqual(AppTab.Company, AppNavigation.TabFor(MapModule.Market));
            Assert.AreEqual(AppTab.WorldMap, AppNavigation.TabFor(MapModule.Road));
            Assert.AreEqual(AppTab.WorldMap, AppNavigation.TabFor(MapModule.None));

            // A request is taken once.
            AppNavigation.ShowTab(AppTab.Fleet);
            Assert.IsTrue(AppNavigation.TryTakeMapRequest(out _));
            Assert.IsFalse(AppNavigation.TryTakeMapRequest(out _));

            // Leaving for Company drops a pending panel and a pending region menu.
            AppNavigation.ShowTab(AppTab.Contracts);
            AppNavigation.ShowCompany();
            Assert.IsFalse(AppNavigation.HasMapRequest);
            Assert.AreEqual(AppTab.Company, AppNavigation.LastTab);
            AppNavigation.ShowMapRegions();
            AppNavigation.ShowCompany();
            Assert.IsFalse(AppNavigation.HasMapRequest);
            Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());

            // No tab means the map; ShowTab(None) routes nowhere.
            Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.TabDestination(AppTab.None).SceneName);
            Assert.AreEqual(MapModule.None, AppNavigation.MapModuleFor(AppTab.None));
            AppNavigation.ShowTab(AppTab.None);
            Assert.AreEqual(AppNavigation.CompanySceneName, AppNavigation.LastDestination.SceneName);
            Assert.IsFalse(AppNavigation.HasMapRequest);
        }

        [Test]
        public void EveryDestination_IsLandscape()
        {
            Assert.AreEqual(ScreenLayoutMode.Landscape, AppNavigation.MapDestination.Layout);
            Assert.AreEqual(ScreenLayoutMode.Landscape, AppNavigation.CompanyDestination.Layout);
            Assert.AreEqual(ScreenLayoutMode.Landscape, AppNavigation.FacilityDestination.Layout);

            AppNavigation.BlockSceneLoad = true;
            for (var available = 0; available < 2; available++)
            {
                var facility = available == 1;
                AppNavigation.SceneAvailableOverride = _ => facility;
                for (var i = 0; i < AppNavigation.Tabs.Length; i++)
                {
                    var tab = AppNavigation.Tabs[i];
                    Assert.AreEqual(ScreenLayoutMode.Landscape, AppNavigation.TabDestination(tab).Layout, tab.ToString());
                    AppNavigation.ShowTab(tab);
                    Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested, tab.ToString());
                    Assert.AreEqual(AppNavigation.TabDestination(tab).SceneName, AppNavigation.LastDestination.SceneName, tab.ToString());
                    AppNavigation.ShowMap();
                    Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested, tab.ToString());
                    Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName, tab.ToString());
                }
            }
        }

        [Test]
        public void MapTabs_OpenTheirPanelInTheOpenMapAndTheBarFollows()
        {
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                Assert.IsNotNull(canvas);
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                Assert.IsNotNull(bar);
                Assert.AreSame(bar, shell.AttachTabBar(canvas.transform as RectTransform));
                Assert.AreSame(bar, shell.TabBar);
                Assert.AreEqual(1, CountInScene<AppTabBar>(scene));

                var safe = new Rect(186f, 60f, 2496f, 1200f);
                shell.Apply(2868f, 1320f, safe);
                bar.Apply(2868f, 1320f, safe);
                var tabs = AppTabBarLayout.Evaluate(2868f, 1320f, safe);
                Assert.AreEqual(tabs.Top, shell.TabBarTop, 0.5f);
                Assert.GreaterOrEqual(shell.Viewport.yMin, tabs.Top - 0.5f);
                // The transport button replaced the rail; it sits in the map viewport above the tab bar.
                var above = AppTabBarLayout.Above(2868f, 1320f, safe);
                var transport = TransportGeometry.ButtonScreenRect(shell, 2868f, 1320f, above);
                Assert.GreaterOrEqual(transport.yMin, tabs.Top - 0.5f);
                Assert.GreaterOrEqual(transport.yMin, shell.Viewport.yMin - 0.5f);
                Assert.GreaterOrEqual(transport.xMin, shell.Viewport.xMin - 0.5f);
                Assert.LessOrEqual(transport.yMax, shell.Viewport.yMax + 0.5f);
                Assert.AreEqual(AppTab.WorldMap, bar.Active);

                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;

                bar.TabButton(AppTab.Contracts).onClick.Invoke();
                Assert.IsTrue(shell.ManagementOpen);
                Assert.AreEqual(MapModule.Jobs, shell.ActiveModule);
                Assert.AreEqual(AppTab.Contracts, bar.Active);
                Assert.IsFalse(AppNavigation.HasMapRequest);

                bar.TabButton(AppTab.Fleet).onClick.Invoke();
                Assert.AreEqual(MapModule.Fleet, shell.ActiveModule);
                Assert.AreEqual(AppTab.Fleet, bar.Active);

                bar.TabButton(AppTab.Facility).onClick.Invoke();
                Assert.AreEqual(MapModule.Warehouses, shell.ActiveModule);
                Assert.AreEqual(AppTab.Facility, bar.Active);

                bar.TabButton(AppTab.WorldMap).onClick.Invoke();
                Assert.IsFalse(shell.ManagementOpen);
                Assert.AreEqual(AppTab.WorldMap, bar.Active);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void Transport_ReplacesTheRailAndKeepsOnlyRoadLive()
        {
            // Visual identity step 6 (owner, 17 December): the map shows no transport control while road is the
            // only live mode. This test measures the control as it returns with a second mode (rail).
            MapTransportMenu.LiveModesForTests = 2;
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                for (var s = 0; s < Screens.Length; s++)
                {
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    var label = Screens[s].ToString();
                    Assert.IsFalse(Find(shell.transform, "ModuleRail").gameObject.activeSelf, label);
                    Assert.AreEqual(0f, shell.RailRect.width, 0.01f, label);
                    Assert.AreEqual(Safes[s].xMin, shell.Viewport.xMin, 0.5f, label);
                    var transport = shell.Transport;
                    Assert.IsNotNull(transport, label);
                    Assert.IsTrue(transport.Root.gameObject.activeInHierarchy, label);
                    for (var i = 0; i < MapTransportMenu.ModeCount; i++)
                        Assert.AreEqual(i == MapTransportMenu.Road, transport.Row(i).interactable, label + " Mode" + i);
                }

                // The four management modules open from the tab bar; Road opens from the transport menu.
                for (var i = 0; i < MapContent.FutureModes.Length; i++)
                {
                    if (!MapModuleIds.IsTabbed(i))
                        continue;

                    Assert.IsTrue(MapModuleIds.TryFromRail(i, out var module));
                    Assert.AreNotEqual(AppTab.WorldMap, AppNavigation.TabFor(module), module.ToString());
                }

                Assert.IsTrue(MapModuleIds.IsTabbed(0));
                Assert.IsTrue(MapModuleIds.IsTabbed(3));
                Assert.IsFalse(MapModuleIds.IsTabbed(4));
                shell.Transport.ChooseRoad();
                Assert.AreEqual(MapModule.Road, shell.ActiveModule);
                Assert.AreEqual(AppTab.WorldMap, AppNavigation.TabFor(shell.ActiveModule));
                shell.CloseContext();
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void TabBar_KeepsTouchTargetsAndLabelsInsideTheSafeArea()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                var label = w + "x" + h;
                var m = AppTabBarLayout.Evaluate(w, h, safe);
                var touch = MapCommandLayout.TouchPixels(w, h);
                Assert.AreEqual(touch, m.TouchPixels, 0.01f, label);
                // Visual identity (16 Dec): a glass bar that floats centred inside the safe area; what is behind
                // shows to its sides. It no longer fills the screen's bottom edge.
                Assert.IsTrue(ShellFrameLayout.Contains(safe, m.Bar), label + " bar " + m.Bar + " in " + safe);
                Assert.AreEqual(safe.center.x, m.Bar.center.x, 0.01f, label + " centred");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Bar, m.Band), label + " cells inside the bar");
                Assert.Less(m.Top, safe.yMax - safe.height * 0.6f, label);
                var minTouch = Mathf.Max(touch, UiMetrics.MinTouch * m.PointPixels);
                for (var i = 0; i < AppNavigation.TabCount; i++)
                {
                    var tab = m.Tab(i);
                    Assert.IsTrue(ShellFrameLayout.Contains(safe, tab), label + " tab " + i);
                    if (i > 0)
                        Assert.GreaterOrEqual(tab.xMin, m.Tab(i - 1).xMax - 0.01f, label + " tab " + i);

                    // A tab takes touches over the bar's whole height: at least one touch target each way,
                    // inside the safe area.
                    var hit = m.Touch(i);
                    Assert.IsTrue(ShellFrameLayout.Contains(safe, hit), label + " touch " + i + " " + hit);
                    Assert.GreaterOrEqual(hit.width, minTouch - 0.01f, label + " touch width " + i);
                    Assert.GreaterOrEqual(hit.height, minTouch - 0.01f, label + " touch height " + i);
                }

                Assert.GreaterOrEqual(m.LabelPixels, AppTabBarLayout.MinLabelPoints * MapCommandLayout.PointScale(w, h) - 0.01f, label);
                Assert.GreaterOrEqual(m.LabelPixels, UiType.MinPoints * m.PointPixels - 0.01f, label + " labels are 12 pt at least");

                // Every label gets its width in its own cell, in three languages: the bar widens for a long set
                // and still stays inside the safe area. (The drawn widths are checked in TopChipsAndTabBarTests;
                // here the wide per-letter estimate.)
                for (var l = 0; l < 3; l++)
                {
                    var widths = new float[ShellContent.TabKeys.Length];
                    var names = new string[ShellContent.TabKeys.Length];
                    for (var i = 0; i < widths.Length; i++)
                    {
                        var line = Line(ShellContent.TabKeys[i]);
                        names[i] = l == 0 ? line.English : l == 1 ? line.Turkish : line.German;
                        widths[i] = MapCommandLayout.TextWidth(names[i], m.LabelPixels);
                    }

                    var fitted = AppTabBarLayout.Evaluate(w, h, safe, widths);
                    Assert.IsTrue(ShellFrameLayout.Contains(safe, fitted.Bar), label + " bar for " + names[0]);
                    for (var i = 0; i < widths.Length; i++)
                    {
                        Assert.GreaterOrEqual(fitted.Touch(i).width, minTouch - 0.01f, label + " " + names[i]);
                        Assert.GreaterOrEqual(
                            fitted.CellWidth(i),
                            widths[i] + UiMetrics.TabLabelPad * fitted.PointPixels * 2f - 0.5f,
                            label + " " + names[i]);
                    }
                }

                var above = AppTabBarLayout.Above(w, h, safe);
                Assert.AreEqual(m.Top, above.yMin, 0.01f, label);
                Assert.AreEqual(safe.yMax, above.yMax, 0.01f, label);
            }
        }

        [Test]
        public void TabBar_BuildsSixTabsThatTakeTouchesOnlyOnTheTab()
        {
            var root = new GameObject("TabRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var bar = AppTabBar.Attach((RectTransform)root.transform);
                Assert.AreSame(bar, AppTabBar.Attach((RectTransform)root.transform));
                Assert.AreEqual(1, root.GetComponentsInChildren<AppTabBar>(true).Length);
                Assert.AreEqual(AppNavigation.TabCount, bar.TabCount);
                Assert.AreEqual(AppNavigation.TabCount, bar.GetComponentsInChildren<Button>(true).Length);
                bar.SetActive(AppTab.Fleet);
                Assert.AreEqual(AppTab.Fleet, bar.Active);

                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    bar.Apply(w, h, Safes[s]);
                    var scale = MapHudLayout.CanvasScale(w, h);
                    var touch = MapCommandLayout.TouchPixels(w, h);
                    for (var i = 0; i < AppNavigation.TabCount; i++)
                    {
                        var button = bar.TabButton((AppTab)i);
                        Assert.IsNotNull(button);
                        Assert.AreEqual(AppTabBar.TabNames[i], button.name);
                        Assert.AreEqual(0, button.onClick.GetPersistentEventCount());
                        var rect = (RectTransform)button.transform;
                        Assert.GreaterOrEqual(rect.sizeDelta.x * scale, touch - 1f, w + " " + button.name);
                        Assert.GreaterOrEqual(rect.sizeDelta.y * scale, touch - 1f, w + " " + button.name);
                        var graphics = button.GetComponentsInChildren<Graphic>(true);
                        for (var g = 0; g < graphics.Length; g++)
                        {
                            if (graphics[g].gameObject == button.gameObject)
                                Assert.IsTrue(graphics[g].raycastTarget);
                            else
                                Assert.IsFalse(graphics[g].raycastTarget, graphics[g].name);
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MapTopBar_KeepsGoldAndTheOnlyPlusHiddenAndHasNoFuelOrEnergy()
        {
            MapSceneSetup.EnsureLocalization();
            var previous = LocaleService.CurrentCode;
            var root = new GameObject("TopBarRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            try
            {
                var shell = root.GetComponent<MapCommandShell>();
                var locales = new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };
                var gold = new[] { "Gold", "Altın", "Gold" };
                for (var l = 0; l < locales.Length; l++)
                {
                    LocaleService.TrySelect(locales[l]);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        Canvas.ForceUpdateCanvases();
                        var header = Find(shell.transform, "CommandHeader") as RectTransform;
                        AssertTopBar(header, Screens[s].x, Screens[s].y, locales[l] + " " + Screens[s]);
                        if (LocaleService.IsReady)
                            Assert.AreEqual(gold[l], Find(header, "GoldLabel").GetComponent<Text>().text, locales[l]);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (LocaleService.IsReady)
                    LocaleService.TrySelect(string.IsNullOrEmpty(previous) ? LocaleCodes.English : previous);
            }
        }

        [Test]
        public void ShellTopBars_ShareTheMapClustersAndTheTabBar()
        {
            var company = EditorSceneManager.OpenScene(AppNavigation.CompanyScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(company);
                var shell = FindInScene<CompanyShell>(company);
                shell.BuildIfNeeded();
                for (var s = 0; s < Screens.Length; s++)
                {
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsNotNull(shell.TopBar);
                    Assert.IsTrue(shell.TopBar.Hud.Intact);
                    AssertTopBar(shell.TopBar.Header, Screens[s].x, Screens[s].y, "company " + Screens[s]);
                    var frame = ShellFrameLayout.Frame(Screens[s].x, Screens[s].y, Safes[s]);
                    Assert.AreEqual(shell.TopBar.Bottom, frame.yMax, 0.5f);
                    Assert.AreEqual(shell.TabBar.Metrics.Top, frame.yMin, 0.5f);
                }

                shell.Apply(844f, 390f, new Rect(47f, 21f, 750f, 369f));
                Canvas.ForceUpdateCanvases();
                AssertTopBar(shell.TopBar.Header, 844f, 390f, "company");
                Assert.AreEqual(AppTab.Company, shell.TabBar.Active);
                Assert.AreEqual(1, CountInScene<AppTabBar>(company));

                AppNavigation.BlockSceneLoad = true;
                shell.TabBar.TabButton(AppTab.WorldMap).onClick.Invoke();
                Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
                Assert.IsTrue(AppNavigation.TryTakeMapRequest(out var module));
                Assert.AreEqual(MapModule.None, module);
                // Button listeners are added in play; Edit Mode calls the handler they run. The Marketplace is
                // locked: it navigates nowhere and only shows its note.
                var before = AppNavigation.LastDestination.SceneName;
                var tab = AppNavigation.LastTab;
                shell.ShowMarketNote();
                Assert.AreEqual(before, AppNavigation.LastDestination.SceneName);
                Assert.AreEqual(tab, AppNavigation.LastTab);
                Assert.IsFalse(AppNavigation.TryTakeMapRequest(out module));
                Assert.IsTrue(shell.MarketNoteVisible);
            }
            finally
            {
                if (company.IsValid() && company.isLoaded)
                    EditorSceneManager.CloseScene(company, true);
            }
        }

        [Test]
        public void Copy_HasTurkishTabsAndAltinAndNoDiamondCurrency()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            Assert.AreEqual("Dünya Haritası", Line(ShellContent.TabWorldMap).Turkish);
            Assert.AreEqual("Tesis", Line(ShellContent.TabFacility).Turkish);
            // The jobs screen has one name everywhere (visual identity, 16 Dec): the tab says what the panel says.
            Assert.AreEqual("İşler", Line(ShellContent.TabContracts).Turkish);
            Assert.AreEqual("Jobs", Line(ShellContent.TabContracts).English);
            Assert.AreEqual("Aufträge", Line(ShellContent.TabContracts).German);
            Assert.AreEqual("Filo", Line(ShellContent.TabFleet).Turkish);
            Assert.AreEqual("Şirket", Line(ShellContent.TabCompany).Turkish);
            Assert.AreEqual("Pazar", Line(ShellContent.CompanyMarket).Turkish);

            var gold = false;
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key != OpsContent.HudGold)
                    continue;

                gold = true;
                Assert.AreEqual("Gold", line.English);
                Assert.AreEqual("Altın", line.Turkish);
                Assert.AreEqual("Gold", line.German);
            }

            Assert.IsTrue(gold);

            var shell = LocalizationEditorSettings.GetStringTableCollection(ShellContent.Table);
            for (var i = 0; i < ShellContent.TabKeys.Length; i++)
            {
                var line = Line(ShellContent.TabKeys[i]);
                Assert.AreEqual(line.English, Value(shell, "en", line.Key));
                Assert.AreEqual(line.Turkish, Value(shell, "tr", line.Key));
                Assert.AreEqual(line.German, Value(shell, "de", line.Key));
            }

            var ops = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.AreEqual("Altın", Value(ops, "tr", OpsContent.HudGold));
            Assert.AreEqual("Gold", Value(ops, "en", OpsContent.HudGold));
            Assert.AreEqual("Gold", Value(ops, "de", OpsContent.HudGold));

            AssertNoForbidden(shell);
            AssertNoForbidden(ops);
            AssertNoForbidden(LocalizationEditorSettings.GetStringTableCollection(MapContent.Table));
        }

        static void ExpectMapTab(AppTab tab, MapModule module)
        {
            AppNavigation.ShowTab(tab);
            Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName, tab.ToString());
            Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested, tab.ToString());
            Assert.AreEqual(tab, AppNavigation.LastTab, tab.ToString());
            Assert.AreEqual(module, AppNavigation.MapModuleFor(tab), tab.ToString());
            Assert.IsTrue(AppNavigation.TryTakeMapRequest(out var taken), tab.ToString());
            Assert.AreEqual(module, taken, tab.ToString());
        }

        static void AssertTopBar(RectTransform header, float width, float height, string label)
        {
            Assert.IsNotNull(header, label);
            var scale = MapHudLayout.CanvasScale(width, height);
            var touch = MapCommandLayout.TouchPixels(width, height);
            var goldRoot = Find(header, MapTopHud.GoldRootName) as RectTransform;
            var balance = Find(header, MapTopHud.BalanceRootName) as RectTransform;
            var add = Find(header, MapTopHud.GoldAddName) as RectTransform;
            var notifications = Find(header, MapTopHud.NotificationsName) as RectTransform;
            var settings = Find(header, MapTopHud.SettingsName) as RectTransform;
            Assert.IsNotNull(goldRoot, label);
            Assert.IsTrue(balance.gameObject.activeInHierarchy, label);
            Assert.AreEqual(MapTopHud.GoldPlaceholder, Find(goldRoot, "GoldValue").GetComponent<Text>().text, label);
            Assert.IsTrue(add.IsChildOf(goldRoot), label);

            // v2.0 shows no control that does nothing when tapped (visual identity, 16 Dec): the gold slot, its
            // "+" and the bell are built for later and stay hidden. They are still plain buttons with no wiring.
            Assert.IsFalse(goldRoot.gameObject.activeInHierarchy, label + " gold waits for its backend read");
            var waiting = new[] { add, notifications };
            for (var i = 0; i < waiting.Length; i++)
            {
                Assert.IsNotNull(waiting[i], label + " " + i);
                Assert.IsFalse(waiting[i].gameObject.activeInHierarchy, label + " " + waiting[i].name + " is not shown");
                var button = waiting[i].GetComponent<Button>();
                Assert.IsNotNull(button, label + " " + waiting[i].name);
                Assert.AreEqual(0, button.onClick.GetPersistentEventCount(), label + " " + waiting[i].name);
            }

            // What is shown and takes a touch is one touch target at least, and only the button takes it.
            var point = UiScale.Screen(height);
            var minTouch = Mathf.Max(touch, UiMetrics.MinTouch * point);
            var hits = new[] { settings };
            for (var i = 0; i < hits.Length; i++)
            {
                Assert.IsNotNull(hits[i], label + " " + i);
                Assert.IsTrue(hits[i].gameObject.activeInHierarchy, label + " " + hits[i].name);
                var button = hits[i].GetComponent<Button>();
                Assert.IsNotNull(button, label + " " + hits[i].name);
                Assert.IsTrue(button.interactable, label + " " + hits[i].name);
                Assert.AreEqual(0, button.onClick.GetPersistentEventCount(), label + " " + hits[i].name);
                Assert.GreaterOrEqual(hits[i].rect.width * scale, minTouch - 1f, label + " " + hits[i].name);
                Assert.GreaterOrEqual(hits[i].rect.height * scale, minTouch - 1f, label + " " + hits[i].name);
                var graphics = hits[i].GetComponentsInChildren<Graphic>(true);
                for (var g = 0; g < graphics.Length; g++)
                {
                    if (graphics[g].gameObject != hits[i].gameObject)
                        Assert.IsFalse(graphics[g].raycastTarget, label + " " + graphics[g].name);
                }
            }

            Assert.LessOrEqual(settings.anchoredPosition.x + settings.sizeDelta.x, header.rect.width + 0.5f, label);
            Assert.IsFalse(MapTopHud.Overlaps(balance, settings), label + " balance / settings");
            var level = Find(header, MapTopHud.LevelRootName) as RectTransform;
            Assert.IsFalse(MapTopHud.Overlaps(level, balance), label + " level / balance");
            Assert.IsFalse(MapTopHud.Overlaps(level, settings), label + " level / settings");
            Assert.IsFalse(Find(header, MapTopHud.ReputationRootName).gameObject.activeSelf, label);

            // Exactly one "+": the gold slot's add button.
            var plus = MapHudIcons.Get(MapHudIcons.Plus);
            var plusCount = 0;
            var images = header.GetComponentsInChildren<Image>(true);
            for (var i = 0; i < images.Length; i++)
            {
                if (images[i].sprite != plus)
                    continue;

                plusCount++;
                Assert.IsTrue(images[i].transform.IsChildOf(add), label);
            }

            Assert.AreEqual(1, plusCount, label);
            var texts = header.GetComponentsInChildren<Text>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                StringAssert.DoesNotContain("+", texts[i].text, label + " " + texts[i].name);
                AssertClean(texts[i].text, TopBarForbidden, label + " " + texts[i].name);
            }

            var nodes = header.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < nodes.Length; i++)
            {
                AssertClean(nodes[i].name, TopBarForbidden, label);
                if (nodes[i] != add && nodes[i].name.Contains("Add"))
                    Assert.Fail(label + " extra add control " + nodes[i].name);
            }
        }

        static void AssertClean(string text, string[] forbidden, string label)
        {
            if (string.IsNullOrEmpty(text))
                return;

            var lower = text.ToLowerInvariant();
            for (var i = 0; i < forbidden.Length; i++)
                StringAssert.DoesNotContain(forbidden[i], lower, label + " " + text);
        }

        static void AssertNoForbidden(StringTableCollection collection)
        {
            Assert.IsNotNull(collection);
            foreach (var table in collection.StringTables)
            {
                foreach (var entry in table.Values)
                {
                    if (entry != null)
                        AssertClean(entry.Value, CurrencyForbidden, collection.TableCollectionName + " " + table.LocaleIdentifier.Code + " " + entry.Key);
                }
            }
        }

        static ShellContent.Line Line(string key)
        {
            for (var i = 0; i < ShellContent.Lines.Length; i++)
            {
                if (ShellContent.Lines[i].Key == key)
                    return ShellContent.Lines[i];
            }

            Assert.Fail("Missing " + key);
            return default;
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code == code)
                    return table.GetEntry(key).Value;
            }

            Assert.Fail("Missing table " + code);
            return null;
        }

        static T FindInScene<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            Assert.Fail("Missing " + typeof(T).Name);
            return null;
        }

        static int CountInScene<T>(Scene scene) where T : Component
        {
            var count = 0;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<T>(true).Length;

            return count;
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
