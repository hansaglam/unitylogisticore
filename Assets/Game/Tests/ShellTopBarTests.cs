using System.Collections;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The shared top bar off the map (Company, later Facility): the LogistiCore brand, the region
    /// chip that reopens the map with its region menu, and the map's HUD clusters.
    /// Editor geometry is not a physical-touch PASS.
    /// </summary>
    public sealed class ShellTopBarTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";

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
            new Rect(32f, 16f, 868f, 398f)
        };

        static readonly string[] Clusters =
        {
            MapTopHud.LevelRootName,
            MapTopHud.BalanceRootName,
            MapTopHud.GoldRootName,
            MapTopHud.NotificationsName,
            MapTopHud.SettingsName
        };

        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        GameObject _root;
        ShellTopBar _bar;

        [SetUp]
        public void SetUp()
        {
            MapCompanyEconomyRead.ResetForTests();
            AppNavigation.ClearMapRequest();
            AppNavigation.RememberRegion(AppNavigation.DefaultRegion);
            // These tests start off the map (the Company screen's bar); a map scene an earlier fixture could not close
            // (the last loaded scene) is closed here, as MapRegionalReliefTests.OpenMapScene does.
            TestScenes.CloseLeftover(AppNavigation.MapScenePath);
        }

        [TearDown]
        public void TearDown()
        {
            DestroyBar();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.ClearMapRequest();
            AppNavigation.RememberRegion(AppNavigation.DefaultRegion);
            MapCompanyEconomyRead.ResetForTests();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void GoldSlot_ShowsTheGoldBar()
        {
            var bar = Build();
            var sign = Find(bar.Header, "GoldSign").GetComponent<RawImage>();
            Assert.IsNotNull(sign.texture);
            Assert.AreSame(MapPackPictures.Gold, sign.texture);
            Assert.AreEqual("gold", sign.texture.name);
            Assert.IsNull(Find(bar.Header, "GoldIcon"), "the old coin is gone");
            Assert.AreEqual(MapTopHud.GoldPlaceholder, Find(bar.Header, "GoldValue").GetComponent<Text>().text);
        }

        [Test]
        public void TopBar_ShowsTheBrandAndARegionChipInsideTheHeader()
        {
            var bar = Build();
            Assert.AreEqual("LogistiCore", bar.BrandText);
            Assert.IsNotNull(bar.RegionChip);
            Assert.AreEqual(ShellTopBar.RegionChipName, bar.RegionChip.name);
            Assert.IsTrue(bar.RegionChip.transform.IsChildOf(bar.Header));
            Assert.IsTrue(bar.RegionChip.interactable);
            Assert.AreEqual(0, bar.RegionChip.onClick.GetPersistentEventCount());
            var chipTransform = bar.RegionChip.transform;
            Assert.IsNotNull(chipTransform.Find("Face"));
            Assert.IsNotNull(chipTransform.Find("Name"));
            Assert.AreSame(MapRegionGlyphs.Globe, chipTransform.Find("Glyph").GetComponent<Image>().sprite);
            Assert.AreSame(MapRegionGlyphs.Chevron, chipTransform.Find("Chevron").GetComponent<Image>().sprite);
            // Visual identity (16 Dec): the face is a glass chip like the others, not the old plate.
            Assert.IsNotNull(chipTransform.Find(UiTopChips.FaceName + "/" + UiTopChips.GlassName + "/Fill"));
            Assert.IsNull(chipTransform.Find("Face").GetComponent<Image>());

            // Only the chip itself takes the touch.
            var graphics = bar.RegionChip.GetComponentsInChildren<Graphic>(true);
            for (var i = 0; i < graphics.Length; i++)
            {
                if (graphics[i].gameObject == bar.RegionChip.gameObject)
                    Assert.IsTrue(graphics[i].raycastTarget);
                else
                    Assert.IsFalse(graphics[i].raycastTarget, graphics[i].name);
            }

            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                bar.Apply(w, h, Safes[s]);
                Canvas.ForceUpdateCanvases();
                var header = bar.Header;
                var chip = (RectTransform)bar.RegionChip.transform;
                var brand = Find(header, "Brand") as RectTransform;
                var core = Find(header, "BrandCore") as RectTransform;
                Assert.IsNotNull(brand, label);
                Assert.IsNotNull(core, label);
                Assert.IsTrue(chip.gameObject.activeInHierarchy, label);

                // The face (what shows) is inside the header band. The button around it is the 44 pt touch
                // area: it reaches at most 5 pt under the band and stays under the header's top and inside its
                // sides.
                var headerRect = World(header);
                var chipRect = World(chip);
                var faceRect = World((RectTransform)chip.Find(UiTopChips.FaceName));
                var scale = MapHudLayout.CanvasScale(w, h);
                var unit = UiScale.Unit(h, scale);
                var world = header.rect.height > 0.01f ? headerRect.height / header.rect.height : 1f;
                var reach = (UiMetrics.MinTouch - UiMetrics.TopChipHeight) * 0.5f * unit * world;
                Assert.IsTrue(Contains(headerRect, faceRect), label + " face " + faceRect + " header " + headerRect);
                Assert.IsTrue(Contains(chipRect, faceRect), label + " face inside its touch area");
                Assert.GreaterOrEqual(chipRect.xMin, headerRect.xMin - 0.5f, label + " chip " + chipRect + " header " + headerRect);
                Assert.LessOrEqual(chipRect.xMax, headerRect.xMax + 0.5f, label + " chip " + chipRect + " header " + headerRect);
                Assert.LessOrEqual(chipRect.yMax, headerRect.yMax + 0.5f, label + " chip " + chipRect + " header " + headerRect);
                Assert.GreaterOrEqual(chipRect.yMin, headerRect.yMin - reach - 0.5f, label + " chip " + chipRect + " header " + headerRect);
                Assert.IsTrue(Contains(headerRect, World(brand)), label + " brand");
                Assert.IsTrue(Contains(headerRect, World(core)), label + " core");

                // At least one touch target, in screen pixels.
                var touch = Mathf.Max(MapCommandLayout.TouchPixels(w, h), UiMetrics.MinTouch * UiScale.Screen(h));
                Assert.GreaterOrEqual(chip.sizeDelta.x * scale, touch - 1f, label);
                Assert.GreaterOrEqual(chip.sizeDelta.y * scale, touch - 1f, label);

                // Brand, then the chip, then the level group.
                Assert.GreaterOrEqual(chipRect.xMin, World(core).xMax - 0.5f, label);
                Assert.Greater(World(core).xMin, World(brand).xMin, label);
                Assert.IsFalse(MapTopHud.Overlaps(brand, chip), label);
                Assert.IsFalse(MapTopHud.Overlaps(core, chip), label);
                var level = Find(header, MapTopHud.LevelRootName) as RectTransform;
                if (level.gameObject.activeInHierarchy)
                    Assert.LessOrEqual(chipRect.xMax, World(level).xMin + 0.5f, label);
                var balance = Find(header, MapTopHud.BalanceRootName) as RectTransform;
                Assert.IsTrue(balance.gameObject.activeInHierarchy, label);
                Assert.LessOrEqual(chipRect.xMax, World(balance).xMin + 0.5f, label);

                for (var c = 0; c < Clusters.Length; c++)
                {
                    var cluster = Find(header, Clusters[c]) as RectTransform;
                    Assert.IsNotNull(cluster, label + " " + Clusters[c]);
                    Assert.IsFalse(MapTopHud.Overlaps(chip, cluster), label + " chip/" + Clusters[c]);
                    Assert.IsFalse(MapTopHud.Overlaps(brand, cluster), label + " brand/" + Clusters[c]);
                    Assert.IsFalse(MapTopHud.Overlaps(core, cluster), label + " core/" + Clusters[c]);
                }
            }
        }

        [UnityTest]
        public IEnumerator RegionChip_NamesTheRegionTheMapShowedLast()
        {
            MapSceneSetup.EnsureLocalization();
            LocaleService.TrySelect(LocaleCodes.English);

            var expected = new[] { "Europe", "World", "Turkey" };
            var regions = new[] { 2, 0, AppNavigation.DefaultRegion };
            for (var r = 0; r < regions.Length; r++)
            {
                AppNavigation.RememberRegion(regions[r]);
                Assert.AreEqual(regions[r], AppNavigation.LastRegion);
                var bar = Build();
                bar.Subscribe();
                bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                for (var frame = 0; frame < 300 && bar.RegionLabel != expected[r]; frame++)
                    yield return null;

                Assert.AreEqual(expected[r], bar.RegionLabel, "region " + regions[r]);
                Assert.AreEqual(
                    expected[r],
                    bar.RegionChip.transform.Find("Name").GetComponent<Text>().text,
                    "region " + regions[r]);
                DestroyBar();
            }
        }

        [Test]
        public void RememberRegion_IgnoresOutOfRangeIndexes()
        {
            Assert.AreEqual(1, AppNavigation.DefaultRegion);
            Assert.AreEqual(MapContent.ViewTurkey, MapContent.RegionViews[AppNavigation.DefaultRegion]);
            Assert.AreEqual(AppNavigation.DefaultRegion, AppNavigation.LastRegion);

            AppNavigation.RememberRegion(3);
            Assert.AreEqual(3, AppNavigation.LastRegion);
            AppNavigation.RememberRegion(-1);
            Assert.AreEqual(3, AppNavigation.LastRegion);
            AppNavigation.RememberRegion(MapContent.RegionViews.Length);
            Assert.AreEqual(3, AppNavigation.LastRegion);
            AppNavigation.RememberRegion(int.MaxValue);
            Assert.AreEqual(3, AppNavigation.LastRegion);
            AppNavigation.RememberRegion(int.MinValue);
            Assert.AreEqual(3, AppNavigation.LastRegion);
            AppNavigation.RememberRegion(0);
            Assert.AreEqual(0, AppNavigation.LastRegion);
            AppNavigation.RememberRegion(MapContent.RegionViews.Length - 1);
            Assert.AreEqual(MapContent.RegionViews.Length - 1, AppNavigation.LastRegion);
        }

        [Test]
        public void RegionChip_OpensTheMapWithOnePendingRegionMenuRequest()
        {
            Assert.AreNotEqual(AppNavigation.MapSceneName, SceneManager.GetActiveScene().name);
            var bar = Build();
            var chip = bar.RegionChip;
            AppNavigation.BlockSceneLoad = true;
            AppNavigation.ShowCompany();
            Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());

            chip.onClick.Invoke();
            Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
            Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested);
            Assert.AreEqual(AppTab.WorldMap, AppNavigation.LastTab);
            Assert.IsTrue(AppNavigation.HasMapRequest);

            // The panel request does not take the region-menu request with it.
            Assert.IsTrue(AppNavigation.TryTakeMapRequest(out var module));
            Assert.AreEqual(MapModule.None, module);
            Assert.IsTrue(AppNavigation.TryTakeRegionMenuRequest());
            Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());

            // Clearing the map request drops a pending region menu too.
            AppNavigation.ShowMapRegions();
            AppNavigation.ClearMapRequest();
            Assert.IsFalse(AppNavigation.HasMapRequest);
            Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());

            // A plain map route leaves no region-menu request.
            AppNavigation.ShowMap();
            Assert.IsTrue(AppNavigation.TryTakeMapRequest(out module));
            Assert.AreEqual(MapModule.None, module);
            Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());

            // A later route replaces the region-menu request, so it cannot pop open on an unrelated visit.
            AppNavigation.ShowMapRegions();
            AppNavigation.ShowMapPanel(MapModule.Fleet);
            Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());
            AppNavigation.ClearMapRequest();

            // Dispose removes the chip's listener.
            bar.Dispose();
            _bar = null;
            chip.onClick.Invoke();
            Assert.IsFalse(AppNavigation.HasMapRequest);
            Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());
        }

        [Test]
        public void TakeNavigationRequest_OpensTheRegionMenuInTheOpenMap()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                Assert.IsFalse(shell.RegionMenuOpen);
                AppNavigation.BlockSceneLoad = true;

                // A plain map route does not open the menu.
                AppNavigation.ShowMap();
                Assert.IsFalse(shell.RegionMenuOpen);
                Assert.IsFalse(AppNavigation.HasMapRequest);

                // The open map takes the request at once and opens its region menu.
                AppNavigation.ShowMapRegions();
                Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
                Assert.IsTrue(shell.RegionMenuOpen);
                Assert.IsTrue(Find(shell.transform, "RegionMenu").gameObject.activeSelf);
                Assert.IsFalse(AppNavigation.HasMapRequest);
                Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());

                // A second request keeps the open menu open instead of toggling it shut.
                AppNavigation.ShowMapRegions();
                Assert.IsTrue(shell.RegionMenuOpen);
                Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());

                // An open management panel closes and the menu opens.
                shell.CloseRegionMenu();
                Assert.IsFalse(shell.RegionMenuOpen);
                shell.ShowModule(MapModuleIds.RailIndex(MapModule.Fleet));
                Assert.IsTrue(shell.ManagementOpen);
                AppNavigation.ShowMapRegions();
                Assert.IsFalse(shell.ManagementOpen);
                Assert.IsTrue(shell.RegionMenuOpen);

                // The region the map shows is what the top bar off the map names next.
                Assert.IsTrue(shell.SelectRegion(2));
                Assert.AreEqual(2, AppNavigation.LastRegion);
                Assert.IsFalse(shell.RegionMenuOpen);
                Assert.IsTrue(shell.SelectRegion(0));
                Assert.AreEqual(0, AppNavigation.LastRegion);
            }
            finally
            {
                AppNavigation.BlockSceneLoad = false;
                AppNavigation.ClearMapRequest();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void TopBar_WithoutTrustedEconomyShowsADashAndNeverTheUnavailableCopy()
        {
            var bar = Build();
            for (var s = 0; s < Screens.Length; s++)
            {
                bar.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                AssertNoValue(bar, -1, "fresh " + Screens[s]);
            }

            for (var l = 0; l < Locales.Length; l++)
            {
                var label = Locales[l];
                Assert.IsFalse(MapCompanyStore.HasTrusted, label);
                Bind(bar, l);
                AssertNoValue(bar, l, label + " untrusted");

                // A trusted read without a level shows the short level word with a dash.
                Assert.IsTrue(MapCompanyStore.TryApplyTrusted(Economy("1501000", 0, 0)), label);
                Bind(bar, l);
                StringAssert.Contains("LGC", TextOf(bar, "Economy"), label);
                Assert.AreEqual(NoLevel(l), TextOf(bar, "LevelLabel"), label);
                Assert.AreEqual(MapTopHud.NoValue, TextOf(bar, "ReputationValue"), label);
                AssertNoHoldCopy(bar, label + " trusted");

                // Signed out: back to the dash, never the previous amount.
                MapCompanyEconomyRead.SignOut();
                Bind(bar, l);
                AssertNoValue(bar, l, label + " signed out");
                StringAssert.DoesNotContain("15", TextOf(bar, "Economy"), label);
            }
        }

        [UnityTest]
        public IEnumerator TopBar_LocalizedCopyWithoutTrustedEconomyShowsADash()
        {
            MapSceneSetup.EnsureLocalization();
            var bar = Build();
            bar.Subscribe();
            for (var l = 0; l < Locales.Length; l++)
            {
                LocaleService.TrySelect(Locales[l]);
                bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                var level = NoLevel(l);
                for (var frame = 0; frame < 300 && TextOf(bar, "LevelLabel") != level; frame++)
                    yield return null;

                bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                Assert.AreEqual(level, TextOf(bar, "LevelLabel"), Locales[l]);
                AssertNoValue(bar, l, Locales[l] + " localized");
            }
        }

        [Test]
        public void TopBar_MatchesTheMapHeaderWithItsTabBar()
        {
            // The map lays its header out in the safe band above the tab bar; the bar off the map
            // used the whole safe area, so its header, brand and chip came out larger.
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var map = MapCommandShell.Attach(scene);
                var canvas = map.GetComponentInParent<Canvas>();
                Assert.IsNotNull(map.AttachTabBar(canvas.transform as RectTransform));
                var bar = Build();
                bar.Subscribe();
                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    var label = Screens[s] + " " + Safes[s];
                    map.Apply(w, h, Safes[s]);
                    // The bar's test root is a bare Canvas: give it the map canvas's scale, as the real screens have,
                    // so text widths (and the chip placed after the brand) round the same way.
                    _root.GetComponent<Canvas>().scaleFactor = canvas.scaleFactor;
                    bar.Apply(w, h, Safes[s]);

                    var mapHeader = map.HeaderRect;
                    var shellHeader = ShellTopBar.HeaderMetrics(w, h, Safes[s]).Header;
                    Assert.AreEqual(mapHeader.x, shellHeader.x, 0.5f, label + " header x");
                    Assert.AreEqual(mapHeader.y, shellHeader.y, 0.5f, label + " header y");
                    Assert.AreEqual(mapHeader.width, shellHeader.width, 0.5f, label + " header width");
                    Assert.AreEqual(mapHeader.height, shellHeader.height, 0.5f, label + " header height");
                    var scale = MapHudLayout.CanvasScale(w, h);
                    Assert.AreEqual(mapHeader.height / scale, bar.Header.sizeDelta.y, 0.5f, label + " bar height");

                    var mapBrand = Find(map.transform, "Brand").GetComponent<Text>();
                    Assert.AreEqual(mapBrand.fontSize, bar.BrandLeadText.fontSize, label + " brand size");
                    Assert.AreEqual(mapBrand.fontStyle, bar.BrandLeadText.fontStyle, label + " brand style");

                    var mapChip = (RectTransform)map.RegionButton.transform;
                    var shellChip = (RectTransform)bar.RegionChip.transform;
                    Assert.AreEqual(mapChip.sizeDelta.y, shellChip.sizeDelta.y, 0.5f, label + " chip height");
                    Assert.AreEqual(mapChip.anchoredPosition.x, shellChip.anchoredPosition.x, 1f, label + " chip x");
                    Assert.AreEqual(mapChip.anchoredPosition.y, shellChip.anchoredPosition.y, 0.5f, label + " chip y");
                    var mapName = mapChip.Find("Name").GetComponent<Text>();
                    Assert.AreEqual(mapName.fontSize, bar.RegionText.fontSize, label + " chip name size");
                    Assert.AreEqual(mapName.fontStyle, bar.RegionText.fontStyle, label + " chip name style");
                    string[] parts = { "Glyph", "Chevron" };
                    for (var i = 0; i < parts.Length; i++)
                    {
                        var mapPart = (RectTransform)mapChip.Find(parts[i]);
                        var shellPart = (RectTransform)shellChip.Find(parts[i]);
                        Assert.IsTrue(shellPart.gameObject.activeSelf, label + " " + parts[i]);
                        Assert.IsNotNull(shellPart.GetComponent<Image>().sprite, label + " " + parts[i]);
                        Assert.AreEqual(mapPart.sizeDelta.x, shellPart.sizeDelta.x, 0.5f, label + " " + parts[i]);
                    }

                    var mapBalance = Find(map.transform, "Economy").GetComponent<Text>();
                    var shellBalance = Find(bar.Header, "Economy").GetComponent<Text>();
                    Assert.AreEqual(mapBalance.fontSize, shellBalance.fontSize, label + " balance size");
                }
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void LevelCopy_FitsItsBandAndIsNeverTruncatedAway()
        {
            var bar = Build();
            Bind(bar, 1);
            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s] + " " + Safes[s];
                bar.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                // Apply re-presents the bar's own copy slots; bind the test's copy after the last Apply.
                Bind(bar, 1);
                Assert.AreEqual("Sv " + MapTopHud.NoValue, TextOf(bar, "LevelLabel"), label);
                string[] names = { "LevelValue", "LevelLabel", "Progress" };
                for (var n = 0; n < names.Length; n++)
                {
                    var text = Find(bar.Header, names[n]).GetComponent<Text>();
                    // Truncate drew nothing when a line was taller than its band: the empty-level bug.
                    Assert.AreEqual(VerticalWrapMode.Overflow, text.verticalOverflow, label + " " + names[n]);
                    if (!text.gameObject.activeInHierarchy)
                        continue;
                    Assert.GreaterOrEqual(text.fontSize, MapTopHud.MinReadableFont, label + " " + names[n]);
                    if (text.fontSize > MapTopHud.MinReadableFont)
                        Assert.LessOrEqual(text.fontSize * 1.15f, text.rectTransform.rect.height + 0.5f, label + " " + names[n]);
                }
            }
        }

        ShellTopBar Build()
        {
            DestroyBar();
            _root = new GameObject("ShellTopBarRoot", typeof(RectTransform), typeof(Canvas));
            _bar = ShellTopBar.Build((RectTransform)_root.transform, ShellWidgets.Builtin());
            Assert.IsNotNull(_bar);
            Assert.IsNotNull(_bar.Header);
            Assert.IsTrue(_bar.Hud.Intact);
            return _bar;
        }

        void DestroyBar()
        {
            if (_bar != null)
                _bar.Dispose();
            _bar = null;
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
        }

        static void Bind(ShellTopBar bar, int locale)
        {
            bar.Hud.BindCopy(
                Copy(OpsContent.HudLevel, locale),
                Copy(OpsContent.HudXp, locale),
                Copy(OpsContent.HudLoading, locale),
                Copy(OpsContent.HudUnavailable, locale),
                Copy(OpsContent.HudReputation, locale));
            bar.Hud.BindLevelShortCopy(Copy(OpsContent.HudLevelShort, locale));
            bar.Hud.Present();
        }

        /// <summary>The level label without a level: "Lv —", "Sv —", "St. —".</summary>
        static string NoLevel(int locale)
        {
            return Copy(OpsContent.HudLevelShort, locale) + " " + MapTopHud.NoValue;
        }

        static void AssertNoValue(ShellTopBar bar, int locale, string label)
        {
            Assert.AreEqual(MapTopHud.NoValue, TextOf(bar, "Economy"), label);
            Assert.AreEqual("–", TextOf(bar, "LevelValue"), label);
            if (locale >= 0)
                Assert.AreEqual(NoLevel(locale), TextOf(bar, "LevelLabel"), label);
            Assert.IsTrue(Find(bar.Header, "BalanceIcon").GetComponent<Image>().sprite != null, label);
            Assert.AreSame(MapHudIcons.Get(MapHudIcons.Wallet), Find(bar.Header, "BalanceIcon").GetComponent<Image>().sprite, label);
            AssertNoHoldCopy(bar, label);
        }

        static void AssertNoHoldCopy(ShellTopBar bar, string label)
        {
            var texts = bar.Header.GetComponentsInChildren<Text>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                var value = texts[i].text ?? string.Empty;
                for (var l = 0; l < Locales.Length; l++)
                {
                    var unavailable = Copy(OpsContent.HudUnavailable, l);
                    var loading = Copy(OpsContent.HudLoading, l);
                    StringAssert.DoesNotContain(unavailable, value, label + " " + texts[i].name);
                    StringAssert.DoesNotContain(loading, value, label + " " + texts[i].name);
                }
            }
        }

        static string Copy(string key, int locale)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key != key)
                    continue;

                switch (locale)
                {
                    case 1:
                        return line.Turkish;
                    case 2:
                        return line.German;
                    default:
                        return line.English;
                }
            }

            Assert.Fail("Missing " + key);
            return null;
        }

        static string TextOf(ShellTopBar bar, string name)
        {
            var item = Find(bar.Header, name);
            Assert.IsNotNull(item, name);
            return item.GetComponent<Text>().text;
        }

        static ClientEconomyState Economy(string balance, int xp, int level)
        {
            return new ClientEconomyState(true, true, "co_test", balance, "LGC", 2, xp, level, "cfg", "rules");
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static bool Contains(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin - 0.5f
                && inner.yMin >= outer.yMin - 0.5f
                && inner.xMax <= outer.xMax + 0.5f
                && inner.yMax <= outer.yMax + 0.5f;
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
