using System.IO;
using System.Security.Cryptography;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.Opening;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    public sealed class AppShellTests
    {
        const string MapSha = "e437dc5fbf47f9e7f55b7d76e347fdce63fe1c06bd4506ba931ecfff8bd678a0";

        // The region chip, gold "+", notifications, and settings in the shared top bar.
        const int ShellTopBarButtons = 4;

        static readonly Vector2[] PhoneViewports =
        {
            new Vector2(852f, 393f),
            new Vector2(932f, 430f),
            new Vector2(956f, 440f),
            new Vector2(844f, 390f),
            new Vector2(800f, 360f)
        };

        static readonly Vector2[] TabletViewports =
        {
            new Vector2(1920f, 1080f),
            new Vector2(1280f, 720f),
            new Vector2(1024f, 768f),
            new Vector2(2048f, 1536f)
        };

        static readonly Vector2[] LandscapeViewports =
        {
            new Vector2(844f, 390f),
            new Vector2(932f, 430f),
            new Vector2(2868f, 1320f)
        };

        [Test]
        public void ApplicationBuild_EnablesTheMapCompanyAndFacilityAndDisablesTestScenes()
        {
            // The opening film loads the map behind it (30 Dec); the Home screen is gone.
            Assert.IsFalse(File.Exists("Assets/Game/Scenes/Home.unity"));
            var scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(OpeningView.ScenePath, scenes[0].path);
            Assert.IsTrue(scenes[0].enabled);
            Assert.AreEqual(AppNavigation.MapScenePath, scenes[1].path);
            Assert.IsTrue(scenes[1].enabled);
            Assert.AreEqual(AppNavigation.CompanyScenePath, scenes[2].path);
            Assert.IsTrue(scenes[2].enabled);

            var sample = false;
            var verification = false;
            var facility = false;
            var enabled = 0;
            for (var i = 0; i < scenes.Length; i++)
            {
                StringAssert.DoesNotContain("Home.unity", scenes[i].path);
                if (scenes[i].enabled)
                {
                    enabled++;
                    StringAssert.DoesNotContain("SampleScene.unity", scenes[i].path);
                    StringAssert.DoesNotContain("FoundationVerification.unity", scenes[i].path);
                }

                if (scenes[i].path == "Assets/Scenes/SampleScene.unity")
                {
                    sample = true;
                    Assert.IsFalse(scenes[i].enabled);
                }

                if (scenes[i].path == AppNavigation.FacilityScenePath)
                {
                    facility = true;
                    Assert.IsTrue(scenes[i].enabled, "the Facility tab opens this scene");
                }

                if (scenes[i].path == "Assets/Game/Scenes/FoundationVerification.unity")
                {
                    verification = true;
                    Assert.IsFalse(scenes[i].enabled);
                }
            }

            Assert.IsTrue(sample);
            Assert.IsTrue(verification);
            Assert.IsTrue(facility);
            Assert.AreEqual(4, enabled);
        }

        [Test]
        public void Routes_RequestLandscapeForEveryScreen()
        {
            // Company and Facility load next to the map, which no route unloads (tab switch speed, steps 3 and 4).
            Assert.AreEqual(LoadSceneMode.Additive, AppNavigation.NavigationMode);
            Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.MapDestination.SceneName);
            Assert.AreEqual(ScreenLayoutMode.Landscape, AppNavigation.MapDestination.Layout);
            Assert.AreEqual(ScreenLayoutMode.Landscape, AppNavigation.CompanyDestination.Layout);
            // No tab picked means the map, the screen the game opens on.
            Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.TabDestination(AppTab.None).SceneName);
            Assert.AreEqual(ScreenLayoutMode.Landscape, AppNavigation.TabDestination(AppTab.None).Layout);
            Assert.AreEqual(34f, MapMarkerLod.AggregateScreenPixels);
            Assert.AreEqual(22f, MapMarkerLod.AggregateHitRadius);
            Assert.AreEqual(18f, MapCameraRig.CityClearancePixels);
            Assert.AreEqual(0.46f, MapFrames.ClosestRelativeToTurkeyFrame);

            AppNavigation.BlockSceneLoad = true;
            try
            {
                for (var i = 0; i < 10; i++)
                {
                    AppNavigation.ShowMap();
                    Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested);
                    Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
                    AppNavigation.ShowCompany();
                    Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested);
                    Assert.AreEqual(AppNavigation.CompanySceneName, AppNavigation.LastDestination.SceneName);
                    AppNavigation.ShowTab(AppTab.WorldMap);
                    Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested);
                    Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
                    AppNavigation.ShowTab(AppTab.Company);
                    Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested);
                    Assert.AreEqual(AppNavigation.CompanySceneName, AppNavigation.LastDestination.SceneName);
                }
            }
            finally
            {
                AppNavigation.BlockSceneLoad = false;
                AppNavigation.ClearMapRequest();
            }
        }

        [Test]
        public void CompanyLayout_StaysInsideLandscapeSafeAreas()
        {
            for (var i = 0; i < PhoneViewports.Length; i++)
            {
                var viewport = PhoneViewports[i];
                ExpectCompany(viewport.x, viewport.y, new Rect(0f, 0f, viewport.x, viewport.y), true);
                ExpectCompany(viewport.x, viewport.y, new Rect(59f, 21f, viewport.x - 118f, viewport.y - 21f), true);
            }

            for (var i = 0; i < TabletViewports.Length; i++)
            {
                var viewport = TabletViewports[i];
                ExpectCompany(viewport.x, viewport.y, new Rect(0f, 0f, viewport.x, viewport.y), false);
                ExpectCompany(viewport.x, viewport.y, new Rect(0f, 20f, viewport.x, viewport.y - 44f), false);
            }

            ExpectCompany(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f), false);
        }

        [Test]
        public void MapCommand_FitsTheLandscapeViewports()
        {
            for (var i = 0; i < LandscapeViewports.Length; i++)
            {
                var viewport = LandscapeViewports[i];
                ExpectCommand(viewport.x, viewport.y, new Rect(0f, 0f, viewport.x, viewport.y));
            }

            ExpectCommand(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
            ExpectCommand(844f, 390f, new Rect(28f, 12f, 788f, 366f));
            ExpectCommand(932f, 430f, new Rect(32f, 16f, 868f, 398f));
            ExpectCommand(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            ExpectCommand(1280f, 720f, new Rect(0f, 0f, 1280f, 720f));
            ExpectCommand(960f, 540f, new Rect(0f, 0f, 960f, 540f));
        }

        [Test]
        public void ShellCopy_ExistsInEnglishTurkishAndGermanWithoutChangingTheMap()
        {
            FoundationSetup.EnsureLocalization();

            var shell = LocalizationEditorSettings.GetStringTableCollection(ShellContent.Table);
            Assert.IsNotNull(shell);
            for (var i = 0; i < ShellContent.Lines.Length; i++)
            {
                var line = ShellContent.Lines[i];
                Assert.AreEqual(line.English, Value(shell, "en", line.Key));
                Assert.AreEqual(line.Turkish, Value(shell, "tr", line.Key));
                Assert.AreEqual(line.German, Value(shell, "de", line.Key));
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.English));
                if (line.Key == ShellContent.Brand)
                    continue;

                Assert.AreNotEqual(line.English, line.Turkish, line.Key);
                // "Vibration" (day 14, 881069b) is the German word too, as on iOS and Android; every other line differs.
                if (line.Key == ShellContent.SettingsVibration)
                    Assert.AreEqual("Vibration", line.German, line.Key);
                else if (line.Key == ShellContent.TabShop)
                    Assert.AreEqual("Shop", line.German, "German says Shop too, as the Shop's own title does");
                else
                    Assert.AreNotEqual(line.English, line.German, line.Key);
            }

            var map = LocalizationEditorSettings.GetStringTableCollection(MapContent.Table);
            Assert.AreEqual("Map", Value(map, "en", MapContent.Title));
            Assert.AreEqual("Harita", Value(map, "tr", MapContent.Title));
            Assert.AreEqual("Karte", Value(map, "de", MapContent.Title));
            Assert.AreEqual("World", Value(map, "en", MapContent.ViewWorld));
            Assert.AreEqual("Dünya", Value(map, "tr", MapContent.ViewWorld));
            Assert.AreEqual("Welt", Value(map, "de", MapContent.ViewWorld));

            var unconnected = Value(shell, "en", ShellContent.CompanyUnconnected);
            StringAssert.DoesNotContain("no company", unconnected.ToLowerInvariant());
            StringAssert.DoesNotContain("0", unconnected);
            StringAssert.DoesNotContain("0", Value(shell, "tr", ShellContent.CompanyUnconnected));
            StringAssert.DoesNotContain("0", Value(shell, "de", ShellContent.CompanyUnconnected));
        }

        [Test]
        public void Map_CanBeEnteredTenTimesWithoutDuplicatingOwners()
        {
            Assert.AreEqual(MapSha, Sha(AppNavigation.MapScenePath));
            var mapText = File.ReadAllText(AppNavigation.MapScenePath);
            StringAssert.DoesNotContain("HomeReturn", mapText);
            StringAssert.DoesNotContain("HomeShell", mapText);

            // The map comes right after the opening film: the screen the game opens on.
            var scenes = EditorBuildSettings.scenes;
            Assert.Greater(scenes.Length, 1);
            Assert.AreEqual(AppNavigation.MapScenePath, scenes[1].path);
            Assert.IsTrue(scenes[1].enabled);

            for (var i = 0; i < 10; i++)
            {
                var map = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
                try
                {
                    EditorSceneManager.SetActiveScene(map);
                    var systems = Count<EventSystem>(map);
                    var cameras = Count<MapCameraRig>(map);
                    Assert.AreEqual(1, systems);
                    Assert.AreEqual(1, cameras);
                    var before = Count<MapCommandShell>(map);
                    Assert.AreEqual(0, before);
                    var view = MapCommandShell.Attach(map);
                    var again = MapCommandShell.Attach(map);
                    Assert.AreSame(view, again);
                    Assert.AreEqual(1, Count<MapCommandShell>(map));
                    Assert.AreEqual(systems, Count<EventSystem>(map));
                    Assert.AreEqual(cameras, Count<MapCameraRig>(map));
                    view.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
                    Assert.Greater(view.Viewport.width, 400f);
                    Assert.AreEqual(MapCommandShell.PanelState.Closed, view.State);
                    Assert.IsFalse(view.ContextOpen);
                    Assert.IsNull(FindNamed(view.transform, "Collapse"));
                    Assert.IsNull(FindNamed(view.transform, "Home"));
                    Assert.IsNotNull(view.RegionButton);
                    Assert.IsTrue(view.RegionButton.interactable);
                    Assert.IsNull(FindNamed(view.transform, "TopBar"));
                    Assert.IsNull(FindNamed(view.transform, "CommandRail"));
                    Assert.IsFalse(FindNamed(view.transform, "ModuleRail").gameObject.activeSelf);
                    Assert.IsNotNull(view.Transport);
                    Assert.IsTrue(view.Transport.Intact);
                }
                finally
                {
                    if (map.IsValid() && map.isLoaded)
                        EditorSceneManager.CloseScene(map, true);
                }

                Assert.AreEqual(0, ObjectCount<MapCommandShell>());
                Assert.AreEqual(0, ObjectCount<MapCameraRig>());
            }

            Assert.AreEqual(MapSha, Sha(AppNavigation.MapScenePath));
        }

        [Test]
        public void CompanyScene_ResolvesALandscapeShellWithoutChangingTheMap()
        {
            Assert.AreEqual(MapSha, Sha(AppNavigation.MapScenePath));
            var companyBefore = Sha(AppNavigation.CompanyScenePath);
            var company = EditorSceneManager.OpenScene(AppNavigation.CompanyScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(company);
                CompanyShell shell = null;
                var roots = company.GetRootGameObjects();
                for (var i = 0; i < roots.Length; i++)
                {
                    shell = roots[i].GetComponentInChildren<CompanyShell>(true);
                    if (shell != null)
                        break;
                }

                Assert.IsNotNull(shell);
                shell.BuildIfNeeded();
                shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
                Assert.AreEqual(1, Count<CompanyShell>(company));
                Assert.AreEqual(1, Count<EventSystem>(company));
                Assert.AreEqual(1, Count<Canvas>(company));
                Assert.AreEqual(0, Count<MapCameraRig>(company));
                Assert.IsNotNull(shell.MarketButton);

                // No Home button and no title block: the shared top bar carries the brand.
                Assert.IsNull(FindNamed(shell.transform, "Home"));
                Assert.IsNull(FindNamed(shell.transform, "BrandRow"));
                Assert.IsNull(FindNamed(shell.transform, "Heading"));
                Assert.IsNotNull(shell.TopBar);
                Assert.AreEqual("LogistiCore", shell.TopBar.BrandText);
                Assert.IsNotNull(shell.TopBar.RegionChip);

                var safe = FindNamed(shell.transform, "Safe");
                // On the card and its strip (one design pattern, owner 21 Dec): Daily rewards, Market (hidden until v2.3), the season
                // strip's close button and the title row's "Try again" (hidden until a read fails); the badges on the picture (hidden until they are read).
                Assert.AreEqual(5, safe.GetComponentsInChildren<Button>(true).Length);
                Assert.IsFalse(shell.RetryVisible, "no failed read: no Try again");
                Assert.IsNotNull(shell.DailyButton);
                Assert.IsTrue(shell.DailyButton.transform.IsChildOf(safe));
                // The Daily screen (closed): close, the login claim and one claim per quest.
                Assert.IsNotNull(shell.Daily);
                Assert.IsFalse(shell.Daily.IsOpen);
                Assert.AreEqual(2 + DailyLayout.Quests, shell.Daily.GetComponentsInChildren<Button>(true).Length);
                Assert.AreEqual(
                    5 + AppNavigation.TabCount + ShellTopBarButtons + 2 + DailyLayout.Quests,
                    shell.GetComponentsInChildren<Button>(true).Length);
                Assert.IsNotNull(shell.TabBar);
                Assert.AreEqual(AppTab.Company, shell.TabBar.Active);
                Assert.AreEqual(0, shell.MarketButton.onClick.GetPersistentEventCount());
                AssertTouchesOnlyTheCard(shell.MarketButton);
                Assert.AreNotEqual(shell.MarketButton.colors.normalColor, shell.MarketButton.colors.pressedColor);
                Assert.IsNotNull(FindNamed(shell.MarketButton.transform, "Label"));
                // The one card (owner, 21 Dec): opaque, no "Not connected yet" box.
                Assert.IsNotNull(FindNamed(shell.transform, CompanyShell.CardName));
                Assert.AreEqual(1f, shell.CardFill.color.a, 1e-4f, "the card is opaque");

                // The card opens with the company's own depot (25 Dec); nothing of the picture takes a touch.
                var depot = FindNamed(shell.transform, "Depot");
                Assert.IsNotNull(depot);
                Assert.IsTrue(depot.IsChildOf(FindNamed(shell.transform, "Overview")));
                Assert.IsNotNull(FindNamed(depot, "Yard").GetComponent<RawImage>().texture);
                foreach (var graphic in depot.GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(graphic.raycastTarget, graphic.name);
                // The Marketplace is locked: the lock icon and "Marketplace · Coming soon" (owner, 21 Dec).
                var marketIcon = FindNamed(shell.MarketButton.transform, "Icon").GetComponent<Image>();
                Assert.AreSame(UiIcons.Get(UiIcons.Lock), marketIcon.sprite);
                Assert.IsTrue(shell.MarketLabel.transform.IsChildOf(shell.MarketButton.transform));
                Assert.IsNull(FindNamed(shell.MarketButton.transform, "Motif"));
                var images = safe.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    var sprite = images[i].sprite;
                    // The glass's own shapes (UiShapes: plates, lines, shadows) are drawn, not icons.
                    if (sprite == null || sprite == MapHudGlyphs.Rounded() || sprite.name.StartsWith("UiShape", System.StringComparison.Ordinal))
                        continue;

                    // Our own pictures (owner's exception, 25 Dec): the reward that waits, what the tiles count and the
                    // Founder badge (28 Dec).
                    if (images[i].name == "Picture")
                    {
                        Assert.IsTrue(sprite == UiPictures.Get(UiPictures.FounderBadge) || sprite.name.StartsWith("Daily", System.StringComparison.Ordinal) || sprite.name.StartsWith("Company", System.StringComparison.Ordinal), sprite.name);
                        continue;
                    }

                    Assert.AreSame(UiIcons.Get(sprite.name), sprite, images[i].name);
                }

                Assert.AreEqual(ScreenLayoutMode.Landscape, AppNavigation.CompanyDestination.Layout);
            }
            finally
            {
                if (company.IsValid() && company.isLoaded)
                    EditorSceneManager.CloseScene(company, true);
            }

            Assert.AreEqual(companyBefore, Sha(AppNavigation.CompanyScenePath));
            Assert.AreEqual(MapSha, Sha(AppNavigation.MapScenePath));
            Assert.AreEqual(0, ObjectCount<CompanyShell>());
        }

        static void ExpectCompany(float width, float height, Rect safe, bool phone)
        {
            var label = width + "x" + height + " " + safe;
            var metrics = CompanyShellLayout.Evaluate(width, height, safe);
            var frame = ShellFrameLayout.Frame(width, height, safe);
            // The map's header once its tab bar is attached (laid out in the safe band above the tab bar), which
            // the shared top bar off the map draws too (dd707c5); not the header over the whole safe area.
            var top = ShellTopBar.HeaderMetrics(width, height, safe).Header;
            Assert.AreEqual(MapCommandLayout.Evaluate(width, height, AppTabBarLayout.Above(width, height, safe), false).Header.yMin, top.yMin, 0.01f, label);
            var tabs = AppTabBarLayout.Evaluate(width, height, safe);
            Assert.AreEqual(top.yMin, frame.yMax, 0.5f, label);
            Assert.AreEqual(tabs.Top, frame.yMin, 0.5f, label);
            Assert.AreEqual(frame.yMin, metrics.Frame.yMin, 0.01f, label);
            Assert.AreEqual(frame.yMax, metrics.Frame.yMax, 0.01f, label);
            Assert.IsTrue(ShellFrameLayout.Contains(safe, metrics.Frame), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Frame, metrics.Content), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Content, metrics.Notice), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Content, metrics.MarketButton), label);

            // One design pattern (owner, 21 Dec): one card under the (here closed) season strip. In it the depot's
            // picture with the title row and the identity on its left, Daily rewards on the right,
            // and the stat tiles in one row under both (owner's decision 5).
            Assert.AreEqual(metrics.Content.yMax, metrics.Band.yMax, 0.5f, label);
            Assert.LessOrEqual(metrics.Notice.yMax, metrics.Band.yMin + 0.5f, label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Notice, metrics.Header), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Notice, metrics.Identity), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Notice, metrics.Tiles), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Notice, metrics.DailyButton), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Tiles, metrics.Score), label);
            Assert.LessOrEqual(metrics.Identity.yMax, metrics.Header.yMin + 0.5f, label);
            Assert.LessOrEqual(metrics.Header.xMax, metrics.DailyButton.xMin + 0.5f, label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Notice, metrics.Scene), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Scene, metrics.Identity), label);
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Scene, metrics.Header), label);
            Assert.LessOrEqual(metrics.Scene.xMax, metrics.DailyButton.xMin + 0.5f, label);
            Assert.LessOrEqual(metrics.Tiles.yMax, metrics.Scene.yMin + 0.5f, label);
            Assert.LessOrEqual(metrics.Tiles.yMax, metrics.Identity.yMin + 0.5f, label);
            Assert.LessOrEqual(metrics.Identity.xMax, metrics.DailyButton.xMin + 0.5f, label);
            // Owner's decision 5 (21 Dec): the tiles are one row across the whole card, under both columns.
            Assert.LessOrEqual(metrics.Tiles.yMax, metrics.DailyButton.yMin + 0.5f, label);
            Assert.LessOrEqual(metrics.Tiles.xMin, metrics.Identity.xMin + 0.5f, label);
            Assert.GreaterOrEqual(metrics.Tiles.xMax, metrics.DailyButton.xMax - 0.5f, label);
            // The Marketplace is not on the screen until v2.3 (owner, 27 Dec): Daily rewards has the whole column.
            Assert.AreEqual(0f, metrics.MarketButton.height, 0.01f, label);
            Assert.AreEqual(metrics.Scene.yMin, metrics.DailyButton.yMin, 0.5f, label);
            Assert.GreaterOrEqual(metrics.DailyButton.height, ShellFrameLayout.MinButtonPixels, label);
            Assert.GreaterOrEqual(metrics.Tiles.height, CompanyShellLayout.TileMin * metrics.Point - 0.5f, label);
            Assert.GreaterOrEqual(metrics.Identity.height, CompanyShellLayout.IdentityHeight * metrics.Point - 0.5f, label);
            Assert.IsFalse(metrics.Overflow, label);

            // That the labels fit in every language is checked on the drawn text (CompanyCardTests).
            // The type scale's sizes, never below 12 pt.
            Assert.GreaterOrEqual(metrics.ButtonLabelSize * metrics.CanvasScale, 12f * metrics.Point - 0.6f, label);
        }

        [Test]
        public void PhoneFramebuffer_KeepsReadableTypeAndTouchTargets()
        {
            var safe = new Rect(186f, 60f, 2496f, 1200f);
            var company = CompanyShellLayout.Evaluate(2868f, 1320f, safe);
            Assert.IsTrue(ShellFrameLayout.Contains(safe, company.Notice));
            Assert.IsTrue(ShellFrameLayout.Contains(company.Notice, company.DailyButton));
            Assert.GreaterOrEqual(company.ButtonLabelSize * company.CanvasScale, 48f);
            Assert.IsFalse(company.Overflow);
            CompanyShellLayout.Marketplace = true;
            try
            {
                company = CompanyShellLayout.Evaluate(2868f, 1320f, safe);
            }
            finally
            {
                CompanyShellLayout.Marketplace = false;
            }

            // Once it shows (v2.3), the Marketplace sits in the one card (owner, 21 Dec), under Daily rewards.
            Assert.IsTrue(ShellFrameLayout.Contains(safe, company.MarketButton));
            Assert.IsTrue(ShellFrameLayout.Contains(company.Notice, company.MarketButton));
            Assert.GreaterOrEqual(company.MarketButton.height, 132f);
            Assert.GreaterOrEqual(company.MarketButton.yMin, company.Content.yMin - 0.01f);
            Assert.LessOrEqual(company.MarketButton.yMax, company.DailyButton.yMin + 0.5f);
            Assert.AreEqual(company.DailyButton.width, company.MarketButton.width, 0.5f);
            Assert.Greater(company.DailyButton.height, company.MarketButton.height);
            Assert.IsFalse(company.Overflow);
        }

        /// <summary>
        /// The leaderboard's place on the Company screen holds a small notice ("The weekly leaderboard
        /// returns soon with a new season."), closable for the session, inside the frame at every
        /// screen and never over the market button.
        /// </summary>
        [Test]
        public void CompanyShell_ShowsTheLeaderboardNoticeUntilDismissedForTheSession()
        {
            MapSceneSetup.EnsureLocalization();
            CompanyShell.LeaderboardNoticeDismissed = false;
            var company = EditorSceneManager.OpenScene(AppNavigation.CompanyScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(company);
                var shell = FindShell<CompanyShell>(company);
                shell.BuildIfNeeded();
                Vector2[] screens = { new Vector2(2868f, 1320f), new Vector2(1920f, 1080f), new Vector2(932f, 430f) };
                Rect[] safes = { new Rect(186f, 60f, 2496f, 1200f), new Rect(0f, 0f, 1920f, 1080f), new Rect(59f, 21f, 814f, 409f) };
                for (var s = 0; s < screens.Length; s++)
                {
                    var label = screens[s].x + "x" + screens[s].y;
                    shell.Apply(screens[s].x, screens[s].y, safes[s]);
                    Assert.IsTrue(shell.AnnouncementVisible, label);
                    var m = CompanyShellLayout.Evaluate(screens[s].x, screens[s].y, safes[s], true);
                    Assert.Greater(m.Announcement.height, 1f, label);
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, m.Announcement), label);
                    Assert.IsFalse(m.Announcement.Overlaps(m.MarketButton), label);
                    Assert.IsFalse(m.Announcement.Overlaps(m.Notice), label);
                    Assert.IsFalse(m.Overflow, label);
                }

                var text = shell.AnnouncementText;
                if (text.Length > 0)
                {
                    StringAssert.DoesNotContain("ops.", text);
                    Assert.IsTrue(
                        text == "The weekly leaderboard returns soon with a new season." ||
                        text == "Haftalık sıralama yeni sezonla yakında dönüyor." ||
                        text == "Die Wochenrangliste kehrt bald mit einer neuen Saison zurück.", text);
                }

                Assert.IsNotNull(shell.AnnouncementCloseButton);
                // The close button's listener is wired in OnEnable, which skips Edit mode; call its target directly.
                shell.DismissAnnouncement();
                Assert.IsFalse(shell.AnnouncementVisible);
                Assert.IsTrue(CompanyShell.LeaderboardNoticeDismissed, "dismissed for the session");
                shell.Apply(932f, 430f, safes[2]);
                Assert.IsFalse(shell.AnnouncementVisible, "stays closed after a relayout");
                var closed = CompanyShellLayout.Evaluate(932f, 430f, safes[2], false);
                Assert.AreEqual(0f, closed.Announcement.height, 0.01f);
            }
            finally
            {
                CompanyShell.LeaderboardNoticeDismissed = false;
                if (company.IsValid() && company.isLoaded)
                    EditorSceneManager.CloseScene(company, true);
            }
        }

        [Test]
        public void CompanyShell_RoutesThroughTheExistingNavigation()
        {
            var company = EditorSceneManager.OpenScene(AppNavigation.CompanyScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(company);
                var shell = FindShell<CompanyShell>(company);
                shell.BuildIfNeeded();
                shell.BuildIfNeeded();
                Assert.AreEqual(1, Count<EventSystem>(company));
                Assert.AreEqual(1, Count<AppTabBar>(company));
                Assert.AreEqual(1, Count<CompanyShell>(company));
                AppNavigation.BlockSceneLoad = true;
                // The locked Marketplace opens no screen and sends nothing; it shows a short note.
                shell.ShowMarketNote();
                Assert.IsTrue(shell.MarketNoteVisible);
                Assert.IsFalse(AppNavigation.TryTakeMapRequest(out var module));
                Assert.AreEqual(MapModule.None, module);
                Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());
                shell.TickNote(CompanyShell.NoteSeconds + 0.1f);
                Assert.IsFalse(shell.MarketNoteVisible, "the note hides by itself");

                // Back to Company and to the map through the tab bar: there is no Home step in between.
                shell.TabBar.TabButton(AppTab.Company).onClick.Invoke();
                Assert.AreEqual(AppNavigation.CompanySceneName, AppNavigation.LastDestination.SceneName);
                shell.TabBar.TabButton(AppTab.WorldMap).onClick.Invoke();
                Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
                Assert.AreEqual(ScreenLayoutMode.Landscape, ScreenLayouts.Requested);
                Assert.IsTrue(AppNavigation.TryTakeMapRequest(out module));
                Assert.AreEqual(MapModule.None, module);
                Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());

                // The region chip opens the map with its region menu.
                shell.TopBar.RegionChip.onClick.Invoke();
                Assert.AreEqual(AppNavigation.MapSceneName, AppNavigation.LastDestination.SceneName);
                Assert.IsTrue(AppNavigation.TryTakeMapRequest(out module));
                Assert.AreEqual(MapModule.None, module);
                Assert.IsTrue(AppNavigation.TryTakeRegionMenuRequest());
            }
            finally
            {
                AppNavigation.BlockSceneLoad = false;
                AppNavigation.ClearMapRequest();
                if (company.IsValid() && company.isLoaded)
                    EditorSceneManager.CloseScene(company, true);
            }

            Assert.AreEqual(MapSha, Sha(AppNavigation.MapScenePath));
        }

        static void ExpectCommand(float width, float height, Rect safe)
        {
            ExpectCommandState(width, height, safe, false);
            ExpectCommandState(width, height, safe, true);
        }

        static void ExpectCommandState(float width, float height, Rect safe, bool requestedOpen)
        {
            var metrics = MapCommandLayout.Evaluate(width, height, safe, requestedOpen);
            Assert.AreEqual(0f, metrics.Header.xMin, 0.5f, width + "x" + height);
            Assert.AreEqual(width, metrics.Header.xMax, 0.5f, width + "x" + height);
            Assert.AreEqual(height, metrics.Header.yMax, 0.5f, width + "x" + height);
            Assert.LessOrEqual(metrics.Header.yMin, safe.yMax - 28f, width + "x" + height);
            Assert.AreEqual(0f, metrics.Summary.xMin, 0.5f, width + "x" + height);
            Assert.AreEqual(width, metrics.Summary.xMax, 0.5f, width + "x" + height);
            Assert.AreEqual(0f, metrics.Summary.yMin, 0.5f, width + "x" + height);
            // Visual identity (16 Dec): no strip at the bottom. The operations status is a small chip that
            // floats over the map, so nothing is kept above the safe area's lower edge and the map reaches it.
            Assert.AreEqual(safe.yMin, metrics.Summary.yMax, 0.5f, width + "x" + height);
            Assert.AreEqual(safe.yMin, metrics.Viewport.yMin, 0.5f, width + "x" + height);
            Assert.Less(metrics.Summary.yMax - safe.yMin, safe.height * 0.1f, width + "x" + height);
            // The left rail is gone: it has no width and the map viewport starts at the safe-area edge.
            Assert.AreEqual(0f, metrics.Rail.xMin, 0.5f, width + "x" + height);
            Assert.AreEqual(0f, metrics.Rail.width, 0.01f, width + "x" + height);
            Assert.AreEqual(safe.xMin, metrics.Viewport.xMin, 0.5f, width + "x" + height);
            Assert.IsTrue(ShellFrameLayout.Contains(safe, metrics.Viewport), width + "x" + height);
            Assert.IsTrue(ShellFrameLayout.Contains(safe, metrics.Home), metrics.Home.ToString());
            Assert.IsTrue(ShellFrameLayout.Contains(metrics.Header, metrics.Home), metrics.Home.ToString());
            Assert.GreaterOrEqual(metrics.Home.height, 28f, width + "x" + height);
            Assert.GreaterOrEqual(metrics.Home.width, 28f, width + "x" + height);
            Assert.LessOrEqual(metrics.Home.width, Mathf.Max(metrics.Home.height, MapCommandLayout.MinTouchPixels) + 0.5f, width + "x" + height);
            Assert.Greater(metrics.Viewport.width, safe.width * 0.4f, width + "x" + height);
            Assert.Greater(metrics.Viewport.height, safe.height * 0.55f, width + "x" + height);
            if (height < 640f || width < 1100f)
                Assert.IsFalse(metrics.FutureModes, width + "x" + height);
            else
                Assert.IsTrue(metrics.FutureModes, width + "x" + height);
            Assert.IsFalse(Overlaps(metrics.Viewport, metrics.Header));
            Assert.IsFalse(Overlaps(metrics.Viewport, metrics.Rail));
            Assert.IsFalse(Overlaps(metrics.Viewport, metrics.Summary));
            Assert.IsFalse(Overlaps(metrics.Viewport, metrics.Context));
            Assert.IsFalse(MapCommandLayout.LabelFits(MapCommandLayout.LongestHome, metrics.FontPixels, metrics.Home.width), width.ToString());
            Assert.IsTrue(MapCommandLayout.LabelFits(MapCommandLayout.LongestSummary, metrics.FontPixels, safe.width - 32f), width.ToString());
            if (!requestedOpen)
            {
                Assert.IsFalse(metrics.ContextOpen, width + "x" + height);
                Assert.Less(metrics.Context.width, 1f, width + "x" + height);
                Assert.AreEqual(safe.xMax, metrics.Viewport.xMax, 1f, width + "x" + height);
                return;
            }

            Assert.IsTrue(metrics.ContextOpen, width + "x" + height);
            // Visual identity step 5 (16 Dec): the panel is floating glass inside the safe area (was: a strip that ran
            // to the screen's right edge): 8 pt from the safe area's right edge, 35 % of the screen wide and 360 pt
            // at most; the map viewport ends where it begins.
            var point = UiScale.Screen(height);
            var edge = UiMetrics.Edge * point;
            Assert.AreEqual(safe.xMax - edge, metrics.Context.xMax, 0.5f, width + "x" + height);
            Assert.AreEqual(Mathf.Min(UiMetrics.PanelWidthPixels(width, point), safe.width - edge * 2f), metrics.Context.width, 0.5f, width + "x" + height);
            Assert.IsTrue(ShellFrameLayout.Contains(safe, metrics.Context), width + "x" + height + " the panel inside the safe area: " + metrics.Context);
            Assert.IsFalse(Overlaps(metrics.Context, metrics.Summary), width + "x" + height);
            Assert.LessOrEqual(metrics.Viewport.xMax, metrics.Context.xMin + 0.5f, width + "x" + height + " the map viewport ends at the panel");
            var contextSafe = Mathf.Min(metrics.Context.xMax, safe.xMax) - Mathf.Max(metrics.Context.xMin, safe.xMin);
            var inner = contextSafe - metrics.FontPixels * 2.4f;
            Assert.Greater(inner, 72f, width.ToString());
            var lines = Mathf.Ceil(MapCommandLayout.TextWidth(MapCommandLayout.LongestUnavailable, metrics.FontPixels) / inner);
            Assert.LessOrEqual(lines * metrics.FontPixels * 1.35f, metrics.Context.height * 0.62f, width.ToString());
        }

        static bool Overlaps(Rect a, Rect b)
        {
            return a.xMin < b.xMax - 0.5f && a.xMax > b.xMin + 0.5f && a.yMin < b.yMax - 0.5f && a.yMax > b.yMin + 0.5f;
        }

        static void AssertTouchesOnlyTheCard(Button button)
        {
            Assert.IsTrue(button.interactable);
            var graphics = button.GetComponentsInChildren<Graphic>(true);
            for (var i = 0; i < graphics.Length; i++)
            {
                var graphic = graphics[i];
                if (graphic == null)
                    continue;
                if (graphic.gameObject == button.gameObject)
                    Assert.IsTrue(graphic.raycastTarget);
                else
                    Assert.IsFalse(graphic.raycastTarget, graphic.name);
            }
        }

        static T FindShell<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var shell = roots[i].GetComponentInChildren<T>(true);
                if (shell != null)
                    return shell;
            }

            Assert.Fail("Missing " + typeof(T).Name);
            return null;
        }

        static Transform FindNamed(Transform root, string name)
        {
            if (root.name == name)
                return root;

            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindNamed(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }

        static int Count<T>(Scene scene) where T : Component
        {
            var count = 0;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<T>(true).Length;

            return count;
        }

        static int ObjectCount<T>() where T : Object
        {
            return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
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

        static OpsContent.Line OpsLine(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i];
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

        static string Sha(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                var text = new System.Text.StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++)
                    text.Append(hash[i].ToString("x2"));
                return text.ToString();
            }
        }
    }
}
