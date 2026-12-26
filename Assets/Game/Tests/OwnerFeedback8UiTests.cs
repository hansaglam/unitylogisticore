using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner's Unity test of integration/v2-isler 9b24db2 (fb8), ui items: 3 the Contracts list and job detail are
    /// opaque; 4 the job detail starts with "Ankara → Yalova · 433 km" (the picked route's backend km) and no detail
    /// row is cut at 844×390, 1920×1080 and 2532×1170 in en/tr/de; 6 city names keep clear of the bottom-left
    /// transport button (İzmir); 7 "No live operations are connected." only in development builds; 8 the top bar
    /// shows the demo company's LGC, level and XP, marked demo, without a live session. Every screen is posed here;
    /// nothing reads the Editor's Game view.
    /// </summary>
    public sealed class OwnerFeedback8UiTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";

        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(1920f, 1080f),
            new Vector2(2532f, 1170f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(47f, 21f, 750f, 369f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(141f, 63f, 2250f, 1107f)
        };

        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            MapTransportMenu.LiveModesForTests = null;
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            DevBuild.OverrideForTests = null;
            MapTopHud.DemoProbeForTests = null;
            MapCompanyStore.ClearTrusted();
            MapOperationStrip.ClearOverride();
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        // --- 3: opaque panels (engine) ----------------------------------------------------------------------------

        [Test]
        [JobsListScreen]
        public void ContractsListAndDetailAreOpaque_TheCityPanelIsGlass_CompactAndExpanded()
        {
            WithMapScene((shell, bar) =>
            {
                MapDispatchDemo.Begin();
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = Screens[s].x + "x" + Screens[s].y;
                    Pose(shell, bar, s);
                    OpenJobs(shell, bar);
                    // Owner request (21 Dec, the Fleet pattern; was: the panel's own plate): the opaque surface is the
                    // Jobs screen's card, as wide as the panel; the panel's square plate steps back under its corners.
                    var jobs = shell.Management.Jobs;
                    var panel = jobs.CardFill;
                    Assert.IsTrue(shell.Management.Expanded, label);
                    Assert.AreEqual(1f, panel.color.a, 0.0001f, label + " expanded");
                    AssertCardCoversPanel(shell, jobs, label + " expanded");
                    jobs.Select(MapDispatchDemo.JobYalova);
                    Assert.IsTrue(jobs.DetailVisible, label);
                    Assert.AreEqual(1f, panel.color.a, 0.0001f, label + " with the detail");
                    // The pinned step tabs' backdrop is the same opaque surface.
                    var steps = jobs.RouteCard.StepsRow.GetComponent<Image>();
                    Assert.AreEqual(1f, steps.color.a, 0.0001f, label + " pinned tabs");

                    shell.Management.SetExpanded(false);
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    Assert.IsTrue(shell.Management.IsOpen, label);
                    Assert.IsFalse(shell.Management.Expanded, label);
                    Assert.AreEqual(1f, panel.color.a, 0.0001f, label + " compact");
                    AssertCardCoversPanel(shell, jobs, label + " compact");
                    shell.Management.SetExpanded(true);
                }

                // Visual identity step 5 (owner, 16 Dec; was: opaque): the city panel (context panel) is floating glass
                // at 80 %. Its own image only takes the touch; the glass plate under it carries the colour.
                var context = Find(shell.transform, "ContextPanel").GetComponent<Image>();
                Assert.AreEqual(0f, context.color.a, 0.0001f, "city panel: no plate of its own");
                Assert.IsTrue(context.raycastTarget, "city panel: a touch on it does not reach the map");
                var glass = context.transform.Find(UiTopChips.GlassName + "/Fill");
                Assert.IsNotNull(glass, "city panel: glass");
                Assert.AreEqual(MapHudPalette.Glass, glass.GetComponent<Image>().color, "city panel: the shared glass");
                Assert.AreEqual(0.80f, MapHudPalette.GlassAlpha, 0.0001f, "glass at 80 %");
            });
        }

        /// <summary>The Jobs card fills the management panel's frame, so no corner of the map shows inside it.</summary>
        static void AssertCardCoversPanel(MapCommandShell shell, MapJobsView jobs, string label)
        {
            Canvas.ForceUpdateCanvases();
            var card = CardWorld(jobs.CardRect);
            var panel = CardWorld(shell.Management.PanelRect);
            Assert.AreEqual(panel.xMin, card.xMin, 0.5f, label + " card left");
            Assert.AreEqual(panel.xMax, card.xMax, 0.5f, label + " card right");
            Assert.AreEqual(panel.yMin, card.yMin, 0.5f, label + " card bottom");
            Assert.AreEqual(panel.yMax, card.yMax, 0.5f, label + " card top");
        }

        static Rect CardWorld(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // --- 4: the job detail's title and rows (engine) ----------------------------------------------------------

        [Test]
        [JobsListScreen]
        public void JobDetail_StartsWithTheTitleAndCutsNoRow_ThreeScreensEnTrDe()
        {
            WithMapScene((shell, bar) =>
            {
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                        MapDispatchDemo.End();
                        MapDispatch.ResetForTests();
                        MapJobsEquipmentSelection.Clear();
                        MapDispatchDemo.Begin();
                        Pose(shell, bar, s);
                        OpenJobs(shell, bar);
                        var jobs = shell.Management.Jobs;
                        jobs.Select(MapDispatchDemo.JobYalova);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(jobs.DetailVisible, label);
                        Assert.AreEqual(0f, jobs.DetailScrollY, 0.01f, label + " opens at the top");

                        // The title: "Ankara → Yalova · 433 km" in the language, the shortest route's backend km.
                        var title = jobs.DetailNameLabel;
                        var route = CityName("tr-06-ankara") + " → " + CityName("tr-77-yalova");
                        Assert.AreEqual(
                            MapRouteDistance.WithDistance(route, 433, LocaleService.CurrentCulture),
                            title.text,
                            label);
                        StringAssert.Contains("433", title.text, label);
                        var rows = Rows(jobs);
                        Assert.Greater(rows.Count, 4, label);
                        var first = Band(jobs, title);
                        foreach (var row in rows)
                            Assert.GreaterOrEqual(row.Top, first.Top - 0.5f, label + " nothing sits above the title: " + row.Name);
                        AssertNoRowCut(jobs, label + " at the top");
                        AssertEveryRowReachable(jobs, label);

                        // Another route: the title follows its km.
                        Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-fastest"), label);
                        jobs.Refresh();
                        StringAssert.Contains("444", title.text, label + " the picked route's km");

                        // The places the detail scrolls to by itself: the accept goes to Depart, then each step tab.
                        Assert.IsTrue(jobs.TryAccept(), label);
                        Canvas.ForceUpdateCanvases();
                        AssertNoRowCut(jobs, label + " after the accept");
                        StringAssert.Contains("444", title.text, label + " the accepted route's km");
                        for (var step = 0; step < 3; step++)
                        {
                            jobs.RouteCard.StepButton(step).onClick.Invoke();
                            Canvas.ForceUpdateCanvases();
                            AssertNoRowCut(jobs, label + " step " + step);
                        }

                        AssertEveryRowReachable(jobs, label + " accepted");
                    }
                }
            });
        }

        // --- 6: İzmir and the transport button (engine) -----------------------------------------------------------

        [Test]
        public void Izmir_ShowsClearOfTheTransportButtonAndItsList_844And1920()
        {
            // Visual identity step 6 (owner, 17 December): the map shows no transport control while road is the
            // only live mode. This test measures the control as it returns with a second mode (rail).
            MapTransportMenu.LiveModesForTests = 2;
            WithMapScene((shell, bar) =>
            {
                var scene = shell.gameObject.scene;
                var camera = CameraIn(scene);
                var layer = FindInScene<MapMarkerLayer>(scene);
                // The marker layer sits on the world "Cities" object; its names live on the canvas that holds CityLabels.
                var canvas = LabelCanvas(scene);
                for (var s = 0; s < 2; s++)
                {
                    var width = (int)Screens[s].x;
                    var height = (int)Screens[s].y;
                    var label = width + "x" + height;
                    Pose(shell, bar, s);
                    if (shell.Transport.Open)
                        shell.Transport.Toggle();
                    PoseTurkey(camera, width, height, Safes[s]);
                    canvas.scaleFactor = MapHudLayout.CanvasScale(width, height);
                    layer.PosedSafeArea = Safes[s];
                    layer.ApplyViewport(width, height, true);

                    Assert.IsTrue(shell.TryTransportScreenRects(width, height, out var button, out var list), label);
                    Assert.AreEqual(0f, list.width, label + " the list is closed");
                    Assert.IsTrue(layer.TryLabelRect("izmir", out var izmir), label + " İzmir's name shows");
                    TestContext.WriteLine(label + " izmir=" + izmir + " button=" + button);
                    Assert.IsFalse(izmir.Overlaps(button), label + " İzmir sits under the transport button");

                    // The open list is an obstacle too: the names are placed again when it opens.
                    shell.Transport.Toggle();
                    Assert.IsTrue(shell.Transport.Open, label);
                    layer.ApplyViewport(width, height, false);
                    Assert.IsTrue(shell.TryTransportScreenRects(width, height, out button, out list), label);
                    Assert.Greater(list.width, 0f, label + " the list is open");
                    if (layer.TryLabelRect("izmir", out izmir))
                    {
                        Assert.IsFalse(izmir.Overlaps(button), label + " open: İzmir under the button");
                        Assert.IsFalse(izmir.Overlaps(list), label + " open: İzmir under the list");
                    }

                    shell.Transport.Toggle();
                    layer.ApplyViewport(width, height, false);
                    Assert.IsTrue(layer.TryLabelRect("izmir", out izmir), label + " closed again: İzmir shows");
                    Assert.IsFalse(izmir.Overlaps(button), label);
                }
            });
        }

        // --- 7: the development line (engine) ---------------------------------------------------------------------

        [Test]
        public void NoLiveOperationsLine_ShowsInNoBuild_AndTheStripSpeaksOnlyWhenItHasSomethingToSay()
        {
            // Visual identity step 6 (owner, 17 December): "No live operations are connected." shows nowhere,
            // development builds included. The strip stays for loading, a failed read and deliveries.
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            _root = new GameObject("Fb8StripRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            var shell = _root.GetComponent<MapCommandShell>();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));

            DevBuild.OverrideForTests = true;
            shell.PresentStripForTests(MapOperationSnapshot.Unconfigured());
            Assert.IsFalse(shell.SummaryVisible, "development: no strip while operations are unconfigured");
            Assert.AreEqual(string.Empty, shell.SummaryText, "development: the line is gone");

            DevBuild.OverrideForTests = false;
            shell.PresentStripForTests(MapOperationSnapshot.Unconfigured());
            Assert.IsFalse(shell.SummaryVisible, "release: no strip while operations are unconfigured");
            Assert.AreEqual(string.Empty, shell.SummaryText, "release: never the development line");

            // Other states still use the strip, in every build.
            foreach (var development in new[] { false, true })
            {
                DevBuild.OverrideForTests = development;
                shell.PresentStripForTests(MapOperationSnapshot.Loading());
                Assert.IsTrue(shell.SummaryVisible, "loading, development " + development);
                Assert.IsFalse(string.IsNullOrWhiteSpace(shell.SummaryText), "loading, development " + development);
                Assert.AreNotEqual("No live operations are connected.", shell.SummaryText);

                // A read that really failed: the plain warning.
                shell.PresentStripForTests(MapOperationSnapshot.Error());
                Assert.IsTrue(shell.SummaryVisible, "failed read, development " + development);
                Assert.IsFalse(string.IsNullOrWhiteSpace(shell.SummaryText), "failed read, development " + development);
                Assert.AreNotEqual("No live operations are connected.", shell.SummaryText);
            }

            foreach (var locale in Locales)
            {
                LocaleService.TrySelect(locale);
                foreach (var development in new[] { false, true })
                {
                    DevBuild.OverrideForTests = development;
                    shell.PresentStripForTests(MapOperationSnapshot.Unconfigured());
                    Assert.IsFalse(shell.SummaryVisible, locale + " development " + development);
                    Assert.AreEqual(string.Empty, shell.SummaryText, locale + " development " + development);
                }
            }
        }

        // --- 8: the demo company in the top bar (engine) ----------------------------------------------------------

        [Test]
        public void TopBar_ShowsTheDemoCompanyWithoutALiveSessionAndTheBackendWithOne()
        {
            _root = new GameObject("Fb8HudRoot", typeof(RectTransform), typeof(Canvas));
            var header = new GameObject("Header", typeof(RectTransform));
            header.transform.SetParent(_root.transform, false);
            var hud = MapTopHud.Build((RectTransform)header.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            hud.BindCopy("Level", "XP", "", "", "");
            hud.BindLevelShortCopy("Lv");
            hud.BindDemoCopy("Demo");

            // A live session that has not read yet: dashes, never invented values.
            MapTopHud.DemoProbeForTests = () => false;
            hud.Present();
            Assert.IsFalse(hud.ShowsDemo);
            Assert.IsFalse(hud.DemoBadge.gameObject.activeSelf, "dashes carry no demo mark");
            Assert.AreEqual(MapTopHud.NoValue, hud.BalanceText.text);
            Assert.AreEqual("–", hud.LevelText);

            // No live session: the demo company, marked demo.
            MapTopHud.DemoProbeForTests = () => true;
            hud.Present();
            Assert.IsTrue(hud.ShowsDemo);
            Assert.AreEqual(RewardMoments.DemoLevel.ToString(), hud.LevelText);
            Assert.AreEqual("Level " + RewardMoments.DemoLevel, hud.LevelLabelText);
            Assert.AreEqual("XP " + RewardMoments.DemoXp, hud.ProgressText.text);
            Assert.IsTrue(MapJobsMoney.TryFormatWhole(
                RewardMoments.DemoBalanceMinor, RewardMoments.DemoCurrency, RewardMoments.DemoScale, LocaleService.CurrentCulture, out var whole));
            // Visual identity (16 Dec): the "Demo" mark is a badge beside the amount, never part of the number.
            Assert.AreEqual(whole, hud.BalanceText.text);
            Assert.IsTrue(hud.DemoBadge.gameObject.activeSelf, "the demo company is marked");
            Assert.AreEqual("Demo", hud.DemoBadgeText);
            StringAssert.Contains("LGC", hud.BalanceText.text);
            Assert.AreNotEqual(MapTopHud.NoValue, hud.BalanceText.text);
            Assert.IsFalse(MapCompanyStore.HasTrusted, "display only");

            // A trusted backend read always wins.
            MapCompanyStore.TryApplyTrusted(new ClientEconomyState(true, true, "c-1", "2500000", "LGC", 2, 90, 5, "1", "1"));
            hud.Present();
            Assert.IsFalse(hud.ShowsDemo);
            Assert.AreEqual("5", hud.LevelText);
            StringAssert.DoesNotContain("Demo", hud.BalanceText.text);
            Assert.IsFalse(hud.DemoBadge.gameObject.activeSelf, "a backend value carries no demo mark");
        }

        [Test]
        public void TopBar_DemoMarkIsLocalizedOnTheMapAndOffIt()
        {
            MapTopHud.DemoProbeForTests = () => true;
            WithMapScene((shell, bar) =>
            {
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        Pose(shell, bar, s);
                        var economy = Find(shell.transform, "Economy").GetComponent<Text>().text;
                        var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                        // The mark is a badge beside the amount (visual identity, 16 Dec), in the player's language.
                        var badge = Find(shell.transform, MapTopHud.DemoBadgeName);
                        Assert.IsNotNull(badge, label);
                        Assert.IsTrue(badge.gameObject.activeInHierarchy, label + " the demo badge shows");
                        Assert.AreEqual(Copy(OpsContent.HudDemo, locale), badge.Find("Label").GetComponent<Text>().text, label);
                        StringAssert.DoesNotContain(Copy(OpsContent.HudDemo, locale), economy, label);
                        StringAssert.EndsWith("LGC", economy, label);
                        Assert.AreEqual(RewardMoments.DemoLevel.ToString(), Find(shell.transform, "LevelValue").GetComponent<Text>().text, label);
                    }
                }
            });
        }

        // --- helpers -----------------------------------------------------------------------------------------------

        struct RowBand
        {
            public string Name;
            public float Top;
            public float Bottom;
        }

        void WithMapScene(System.Action<MapCommandShell, AppTabBar> body)
        {
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                body(shell, bar);
            }
            finally
            {
                MapDispatchDemo.End();
                LocaleService.TrySelect(LocaleCodes.English);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void Pose(MapCommandShell shell, AppTabBar bar, int s)
        {
            var canvas = shell.GetComponentInParent<Canvas>();
            if (canvas != null)
                canvas.scaleFactor = MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y);
            shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
            bar.Apply(Screens[s].x, Screens[s].y, Safes[s]);
        }

        static void OpenJobs(MapCommandShell shell, AppTabBar bar)
        {
            if (!shell.Management.IsOpen || shell.Management.Module != MapModule.Jobs)
                bar.TabButton(AppTab.Contracts).onClick.Invoke();
            Assert.IsTrue(shell.Management.IsOpen);
            Assert.AreEqual(MapModule.Jobs, shell.Management.Module);
            if (!shell.Management.Expanded)
                shell.Management.SetExpanded(true);
            var jobs = shell.Management.Jobs;
            if (jobs.Category != MapJobCategory.Available)
                jobs.SetCategory(MapJobCategory.Available);
        }

        /// <summary>The detail's rows (text lines and buttons) from the content's top, canvas units downward.</summary>
        static List<RowBand> Rows(MapJobsView jobs)
        {
            var rows = new List<RowBand>();
            foreach (var graphic in jobs.DetailContent.GetComponentsInChildren<Graphic>(false))
            {
                var text = graphic as Text;
                if (text != null ? string.IsNullOrEmpty(text.text) : graphic.GetComponent<Selectable>() == null)
                    continue;
                var band = Band(jobs, graphic);
                if (band.Bottom - band.Top > 0.5f)
                    rows.Add(band);
            }

            return rows;
        }

        static RowBand Band(MapJobsView jobs, Graphic graphic)
        {
            var corners = new Vector3[4];
            graphic.rectTransform.GetWorldCorners(corners);
            var content = jobs.DetailContent;
            var a = content.InverseTransformPoint(corners[0]).y;
            var b = content.InverseTransformPoint(corners[1]).y;
            return new RowBand
            {
                Name = graphic.name + (graphic is Text t ? " \"" + t.text + "\"" : ""),
                Top = -Mathf.Max(a, b),
                Bottom = -Mathf.Min(a, b)
            };
        }

        /// <summary>The content y the player sees first at scroll <paramref name="scroll"/> (under pinned tabs).</summary>
        static float VisibleTop(MapJobsView jobs, float scroll)
        {
            var steps = jobs.DetailStepsTop;
            var pinned = steps >= 0f && scroll > steps + 0.5f;
            return scroll + (pinned ? jobs.RouteCard.StepsHeight : 0f);
        }

        /// <summary>At the current scroll no row crosses the visible top or the viewport's bottom edge.</summary>
        static void AssertNoRowCut(MapJobsView jobs, string label)
        {
            var scroll = jobs.DetailScrollY;
            var top = VisibleTop(jobs, scroll);
            var bottom = scroll + jobs.DetailViewport.rect.height;
            foreach (var row in Rows(jobs))
            {
                Assert.IsFalse(
                    row.Top < top - 0.5f && row.Bottom > top + 0.5f,
                    label + ": the top edge cuts " + row.Name + " [" + row.Top + ", " + row.Bottom + "] at " + top);
                if (scroll < 0.5f)
                {
                    Assert.IsFalse(
                        row.Top < bottom - 0.5f && row.Bottom > bottom + 0.5f,
                        label + ": the bottom edge cuts " + row.Name + " [" + row.Top + ", " + row.Bottom + "] at " + bottom);
                }
            }
        }

        /// <summary>Every row is whole in the viewport at scroll 0, or at some scroll the detail allows.</summary>
        static void AssertEveryRowReachable(MapJobsView jobs, string label)
        {
            var height = jobs.DetailViewport.rect.height;
            var room = Mathf.Max(0f, jobs.DetailContent.sizeDelta.y - height);
            var tabs = jobs.RouteCard != null ? jobs.RouteCard.StepsHeight : 0f;
            foreach (var row in Rows(jobs))
            {
                var candidates = new[] { 0f, row.Bottom - height, row.Top, row.Top - tabs };
                var reachable = false;
                foreach (var candidate in candidates)
                {
                    var scroll = Mathf.Clamp(candidate, 0f, room);
                    if (row.Top >= VisibleTop(jobs, scroll) - 0.5f && row.Bottom <= scroll + height + 0.5f)
                    {
                        reachable = true;
                        break;
                    }
                }

                Assert.IsTrue(reachable, label + ": " + row.Name + " [" + row.Top + ", " + row.Bottom + "] is never whole (viewport " + height + ", room " + room + ", pinned tabs " + tabs + ")");
            }
        }

        static string CityName(string cityId)
        {
            return MapCommandShell.LoadedLine(MapContent.Table, MapContent.CityKey(cityId));
        }

        static string Copy(string key, string locale)
        {
            foreach (var line in OpsContent.Lines)
            {
                if (line.Key == key)
                    return locale == LocaleCodes.Turkish ? line.Turkish : locale == LocaleCodes.German ? line.German : line.English;
            }

            return key;
        }

        static void PoseTurkey(Camera camera, int width, int height, Rect safe)
        {
            var aspect = width / (float)height;
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            MapViewMath.Fit(turkeyMin, turkeyMax, aspect, MapFrames.TurkeyFocusPadding, out var center, out var size);
            size = MapViewMath.ClampSize(size, MapFrames.MinimumOrthographicSize(aspect), MapFrames.MaximumOrthographicSize(aspect));
            MapCameraRig.PresentationTravel(MapScope.Turkey, size, width, height, safe, worldMin, worldMax, out var travelMin, out var travelMax);
            center = MapViewMath.ClampCenter(center, size, aspect, travelMin, travelMax);
            MapCameraRig.FitCitiesInside(center, size, aspect, width, height, safe, worldMin, worldMax, out center, out size);
            camera.orthographic = true;
            camera.aspect = aspect;
            camera.orthographicSize = size;
            camera.transform.position = new Vector3(center.x, center.y, MapCameraRig.CameraZ);
        }

        static Camera CameraIn(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var rig = root.GetComponentInChildren<MapCameraRig>(true);
                if (rig != null)
                    return rig.GetComponent<Camera>();
            }

            Assert.Fail("no map camera");
            return null;
        }

        static Canvas LabelCanvas(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.transform.Find("CityLabels") != null && root.TryGetComponent<Canvas>(out var canvas))
                    return canvas;
            }

            Assert.Fail("no canvas with CityLabels");
            return null;
        }

        static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            Assert.Fail("no " + typeof(T).Name);
            return null;
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }
    }

    /// <summary>The engine-free parts of <see cref="OwnerFeedback8UiTests"/> (they run without a scene).</summary>
    public sealed class OwnerFeedback8UiPureTests
    {
        [TearDown]
        public void TearDown()
        {
            DevBuild.OverrideForTests = null;
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
        }

        // --- 4: the job title's distance (pure) -------------------------------------------------------------------

        [Test]
        public void HudDemoKey_IsInTheCodeTableForAllThreeLanguages()
        {
            var found = false;
            foreach (var line in OpsContent.Lines)
            {
                if (line.Key != OpsContent.HudDemo)
                    continue;
                found = true;
                Assert.AreEqual("Demo", line.English);
                Assert.AreEqual("Demo", line.Turkish);
                Assert.AreEqual("Demo", line.German);
            }

            Assert.IsTrue(found);
            CollectionAssert.Contains(OpsContent.Keys, OpsContent.HudDemo);
        }

        [Test]
        public void JobTitle_DistanceIsThePickedRoutesBackendKm()
        {
            // The route demo's Yalova job: shortest 433 km, fastest 444 km (backend-shaped demo values).
            MapDispatch.ResetForTests();
            MapDispatchDemo.Begin();
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobYalova, out var item));
            Assert.AreEqual(433, MapJobsView.TitleDistanceKm(item), "the preselected shortest route");
            Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-fastest"));
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobYalova, out item));
            Assert.AreEqual(444, MapJobsView.TitleDistanceKm(item), "the route the player picked");

            var offer = MapCityCardsAndJobsTypeTests.Offer("fb8-title", "tr-77-yalova", "412500", false, new[]
            {
                Route("rt-short", MapRouteKind.Shortest, 433),
                Route("rt-fast", MapRouteKind.Fastest, 444)
            });
            Assert.AreEqual(433, MapJobsView.TitleDistanceKm(offer), "a live offer: the backend's shortest route");

            var plain = MapCityCardsAndJobsTypeTests.Offer("fb8-plain", "tr-77-yalova", "412500", false, new MapRouteOption[0]);
            Assert.AreEqual(plain.DistanceKm, MapJobsView.TitleDistanceKm(plain), "without route options: the contract's own km");
        }

        // --- 6: obstacles for city names (pure) -------------------------------------------------------------------

        [Test]
        public void CityNames_MoveOffAnObstacleAndHideOnlyWhenNoSideIsClear()
        {
            var screen = new[] { new Vector2(200f, 200f) };
            var eligible = new[] { true };
            var half = new[] { new Vector2(40f, 12f) };
            var order = new[] { 0 };
            var side = new[] { -1 };
            var open = new bool[1];
            var center = new Vector2[1];
            var viewport = new Rect(0f, 0f, 800f, 400f);

            MapCityLabelLod.Place(1, screen, eligible, half, -1, order, viewport, side, open, center, null, 0);
            Assert.IsTrue(open[0]);
            Assert.AreEqual(0, side[0], "with nothing in the way the name sits above its dot");
            var above = center[0];

            // A control right over the name's usual place: it moves to another side, clear of the control.
            var control = new Rect(above.x - 50f, above.y - 16f, 100f, 32f);
            side[0] = -1;
            MapCityLabelLod.Place(1, screen, eligible, half, -1, order, viewport, side, open, center, new[] { control }, 1);
            Assert.IsTrue(open[0], "the name found another side");
            Assert.AreNotEqual(0, side[0]);
            Assert.IsFalse(MapCityLabelLod.HitsObstacle(center[0], half[0], control), "the name is clear of the control");

            // A name that held its side gives it up once a control covers it (the transport list opened).
            side[0] = 0;
            MapCityLabelLod.Place(1, screen, eligible, half, -1, order, viewport, side, open, center, new[] { control }, 1);
            Assert.IsFalse(MapCityLabelLod.HitsObstacle(center[0], half[0], control));

            // Every side covered: the name hides like any other collision.
            var everywhere = new Rect(0f, 0f, 800f, 400f);
            MapCityLabelLod.Place(1, screen, eligible, half, -1, order, viewport, side, open, center, new[] { everywhere }, 1);
            Assert.IsFalse(open[0]);
            Assert.AreEqual(-1, side[0]);

            // An empty control rect (a closed list) blocks nothing.
            Assert.IsFalse(MapCityLabelLod.HitsObstacle(above, half[0], new Rect(above.x, above.y, 0f, 0f)));
        }

        // --- 7: the development line (pure part) ------------------------------------------------------------------

        [Test]
        public void DevBuild_SeamSwitchesBetweenReleaseAndDevelopment()
        {
            Assert.IsTrue(DevBuild.Active, "the editor counts as a development build");
            DevBuild.OverrideForTests = false;
            Assert.IsFalse(DevBuild.Active, "a store/release player");
            DevBuild.OverrideForTests = true;
            Assert.IsTrue(DevBuild.Active);
        }

        // --- 8: the demo company (pure part) ----------------------------------------------------------------------

        [Test]
        public void DemoEconomy_IsTheDemoPanelsValues()
        {
            var demo = MapTopHud.DemoEconomy;
            Assert.IsTrue(demo.HasBalance);
            Assert.AreEqual(RewardMoments.DemoLevel, demo.Level);
            Assert.AreEqual(RewardMoments.DemoXp, demo.Xp);
            Assert.AreEqual(RewardMoments.DemoCurrency, demo.Currency);
            Assert.AreEqual(RewardMoments.DemoScale, demo.Scale);
            Assert.AreEqual(RewardMoments.DemoBalanceMinor, demo.Balance);
            Assert.IsFalse(MapCompanyStore.HasTrusted, "showing it writes nothing to the store");
        }

        static MapRouteOption Route(string id, MapRouteKind kind, int km)
        {
            var settlement = new MapDeliverySettlement(
                "500000", "90000", "50000", "20000", "70000", "230000", "270000", "LGC", 2, 0, "");
            return new MapRouteOption(id, kind, default, km, 365, false, 335, 201000, 22, settlement, new string[0]);
        }
    }
}
