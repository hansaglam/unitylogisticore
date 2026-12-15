using System;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The owner's Unity test feedback on İ4 (12 Dec): the city panel has an image area on top, plate and region on
    /// one line, a short warehouse line and job cards, never coordinates; text fits at three resolutions in en, tr
    /// and de without breaking inside a word (Afyonkarahisar, Kahramanmaraş, German copy); the job card puts the
    /// route section above truck &amp; driver and depart below them; route lines are orange when selected and grey
    /// otherwise; a tapped road event icon shows a short chip.
    /// </summary>
    public sealed class MapCityPanelFeedbackTests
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
        static readonly string[] LongCities = { "tr-03-afyonkarahisar", "tr-46-kahramanmaras", "tr-06-ankara" };

        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapCityBanners.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapCityBanners.ResetForTests();
            MapRoutePreview.Clear();
            MapRoadEventsStore.ClearDemo();
            LocaleService.TrySelect(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        [Test]
        public void CityPanel_ImageOnTopPlateAndRegionOnOneLineNoCoordinatesAndTextFits_ThreeResolutionsEnTrDe()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                        MapDispatch.ResetForTests();
                        shell.CloseContext();
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        var metrics = MapCommandLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s], true);
                        foreach (var cityId in LongCities)
                        {
                            var where = label + " " + cityId;
                            shell.ShowCity(cityId);
                            var panel = shell.CityPanel;
                            Assert.IsTrue(panel.gameObject.activeInHierarchy, where);
                            Assert.IsFalse(shell.CoordinatesVisible, where + " no coordinates");
                            AssertNoCoordinates(shell, cityId, where);

                            // Image area on top, then plate · region on one line, then the warehouse line.
                            Assert.IsTrue(panel.IconVisible, where + " image area");
                            // İ5 (fb13): the city's drawing when it has one, else the placeholder (was: always the placeholder).
                            Assert.AreEqual(MapCityIcons.Get(cityId) == null, panel.ImageIsPlaceholder, where + " drawing or placeholder");
                            Assert.AreSame(MapCityIcons.Get(cityId) ?? UiIcons.Get(UiIcons.City), panel.ImageSprite, where + " the slot's sprite");
                            var image = panel.ImageRect;
                            Assert.AreEqual(0f, image.anchoredPosition.y, 0.01f, where + " image first");
                            Assert.Greater(image.rect.height, 0f, where);
                            var plate = panel.PlateLabel;
                            if (panel.CompactHead)
                            {
                                // fb14 (owner test at 89a0863): on a short viewport the image is a square at the left
                                // and plate · region start at its top, at its right (was: under a full-width image).
                                Assert.IsTrue(MapCityPanel.CompactPanel(panel.Viewport.rect.height, MapCommandLayout.MinTouchPixels / MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y)), where + " only on a short viewport");
                                Assert.AreEqual(image.rect.width, image.rect.height, 0.5f, where + " a square image");
                                Assert.AreEqual(0f, -plate.rectTransform.anchoredPosition.y, 0.01f, where + " plate from the image's top");
                                Assert.GreaterOrEqual(plate.rectTransform.offsetMin.x, image.rect.width - 0.5f, where + " plate right of the image");
                            }
                            else
                            {
                                Assert.GreaterOrEqual(-plate.rectTransform.anchoredPosition.y, image.rect.height - 0.5f, where + " plate under the image");
                            }
                            // FB12 (owner test at 5e48160): plate · region on one line when it fits, else the plate
                            // on line 1 and the region on line 2; never "…" (was: always one line, cut with "…").
                            MapCities.TryGet(cityId, out var city);
                            StringAssert.Contains(city.Plate, panel.PlateText, where);
                            StringAssert.DoesNotContain("…", panel.PlateText, where + " plate row is never cut");
                            if (panel.PlateText.IndexOf('\n') < 0)
                            {
                                Assert.AreEqual(HorizontalWrapMode.Overflow, plate.horizontalOverflow, where + " plate is one line");
                                Assert.Less(plate.rectTransform.rect.height, plate.fontSize * 2f, where + " one line high");
                            }
                            else
                            {
                                Assert.AreEqual(2, panel.PlateText.Split('\n').Length, where + " plate, then region");
                                Assert.GreaterOrEqual(plate.rectTransform.rect.height, plate.fontSize * 2f, where + " two lines high");
                            }
                            var warehouse = panel.WarehouseLabel;
                            Assert.Greater(-warehouse.rectTransform.anchoredPosition.y, -plate.rectTransform.anchoredPosition.y, where + " warehouse under plate");
                            // FB12: the warehouse line wraps at words instead of ending with "…".
                            StringAssert.DoesNotContain("…", panel.WarehouseText, where + " warehouse line is never cut");

                            // Same sizes as the context panel: never above its font, at most three points below.
                            Assert.LessOrEqual(plate.fontSize, metrics.CanvasFont, where);
                            Assert.GreaterOrEqual(plate.fontSize, Mathf.Max(11, metrics.CanvasFont - 3), where);
                            AssertFits(plate, where + " plate");
                            AssertFits(warehouse, where + " warehouse");
                            AssertFits(panel.OffersTitleLabel, where + " offers title");
                            AssertFits(panel.EmptyLabel, where + " empty");
                            AssertFits(shell.CityNameLabel, where + " city name");
                            Assert.LessOrEqual(shell.CityNameLabel.fontSize, metrics.CanvasTitle, where);
                            if (shell.CityNameLabel.text.IndexOf('…') < 0)
                                Assert.AreEqual(MapCities.Name(city, locale), shell.CityNameLabel.text, where + " the whole name");
                        }

                        Assert.IsTrue(shell.CityPanel.TapDemo(), label);
                        shell.ShowCity("tr-06-ankara");
                        AssertCards(shell, Screens[s], label);
                        MapDispatchDemo.End();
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

        static void AssertCards(MapCommandShell shell, Vector2 screen, string label)
        {
            var panel = shell.CityPanel;
            // Four demo jobs leave Ankara since 5082f4f (İ6): Yalova, Kayseri, Antalya and the single-route Çankırı.
            Assert.AreEqual(4, panel.OfferRowCount, label + " the jobs leaving Ankara are cards");
            var scale = MapHudLayout.CanvasScale(screen.x, screen.y);
            // Positions in world space (y up); HitRect only gives sizes (it always starts at 0,0).
            var context = WorldRect((RectTransform)panel.transform.parent);
            var title = WorldRect(panel.OffersTitleLabel.rectTransform);
            var above = title.yMin;
            for (var i = 0; i < panel.OfferRowCount; i++)
            {
                var hit = MapManagementLayout.HitRect(panel.OfferRect(i), scale);
                Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " card " + i);
                var card = WorldRect(panel.OfferRect(i));
                Assert.GreaterOrEqual(card.xMin, context.xMin - 0.01f, label);
                Assert.LessOrEqual(card.xMax, context.xMax + 0.01f, label);
                Assert.LessOrEqual(card.yMax, above + 0.01f, label + " cards follow the title in order");
                above = card.yMin;
                AssertFits(panel.OfferTitleLabel(i), label + " card title " + i);
                AssertFits(panel.OfferMetaLabel(i), label + " card meta " + i);
                StringAssert.StartsWith("→ ", panel.OfferTitle(i), label);
            }
        }

        /// <summary>The rect in world space (y up): positions to compare, unlike HitRect, which only gives sizes.</summary>
        internal static Rect WorldRect(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static void AssertFits(Text text, string label)
        {
            if (text == null || !text.gameObject.activeInHierarchy || string.IsNullOrEmpty(text.text))
                return;
            Assert.IsTrue(MapTextFit.WordsFit(text), label + ": \"" + text.text + "\" breaks inside a word or overflows at size " + text.fontSize);
        }

        static void AssertNoCoordinates(MapCommandShell shell, string cityId, string label)
        {
            MapCities.TryGet(cityId, out var city);
            var culture = LocaleService.CurrentCulture;
            var latitude = LocalizedFormatting.Number(city.Latitude, culture, 2);
            var texts = shell.GetComponentsInChildren<Text>(false);
            for (var i = 0; i < texts.Length; i++)
                StringAssert.DoesNotContain(latitude, texts[i].text, label + " " + texts[i].name);
        }

        [Test]
        public void CityPanel_TakesACityDrawingInTheSameSlot()
        {
            // The İ5 drawing slot (a city without a banner): banners off until TearDown.
            MapCityBanners.DisableForTests();
            _root = new GameObject("CityPanelRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(420f, 700f);
            var panel = MapCityPanel.Create((RectTransform)_root.transform, ShellWidgets.Builtin(), null);
            panel.Present("tr-06-ankara");
            panel.Layout(0f, 16f, 16f, 16, 20, 44f);
            // İ5 (fb13): Ankara opens with its own drawing (was: the placeholder until İ5).
            Assert.IsFalse(panel.ImageIsPlaceholder);
            Assert.AreSame(MapCityIcons.Get("tr-06-ankara"), panel.ImageSprite);
            panel.SetCityImage(null);
            Assert.IsTrue(panel.ImageIsPlaceholder);
            var slot = panel.ImageRect;
            var drawing = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.one * 0.5f);
            try
            {
                panel.SetCityImage(drawing);
                panel.Layout(0f, 16f, 16f, 16, 20, 44f);
                Assert.IsFalse(panel.ImageIsPlaceholder);
                Assert.IsTrue(panel.IconVisible);
                Assert.AreSame(slot, panel.ImageRect, "the same slot receives the drawing");
                panel.SetCityImage(null);
                Assert.IsTrue(panel.ImageIsPlaceholder);
                Assert.IsTrue(panel.IconVisible);
            }
            finally
            {
                Object.DestroyImmediate(drawing);
            }
        }

        [Test]
        public void TextFit_NeverBreaksInsideAWord()
        {
            _root = new GameObject("FitRoot", typeof(RectTransform), typeof(Canvas));
            var host = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            host.transform.SetParent(_root.transform, false);
            var text = host.GetComponent<Text>();
            text.font = ShellWidgets.Builtin();
            var rect = text.rectTransform;
            rect.sizeDelta = new Vector2(96f, 80f);

            MapTextFit.Line(text, "Kahramanmaraş · Doğu Anadolu Bölgesi", 18, 15);
            Assert.AreEqual(HorizontalWrapMode.Overflow, text.horizontalOverflow);
            Assert.IsTrue(MapTextFit.WordsFit(text), text.text);
            StringAssert.EndsWith("…", text.text, "too long for one line: ends with an ellipsis");

            MapTextFit.Words(text, "Gerade gibt es keine offenen Aufträge aus dieser Stadt.", 18, 14);
            Assert.AreEqual(HorizontalWrapMode.Wrap, text.horizontalOverflow);
            Assert.IsTrue(MapTextFit.WordsFit(text), text.text + " at " + text.fontSize);
            Assert.GreaterOrEqual(text.fontSize, 14);

            rect.sizeDelta = new Vector2(40f, 80f);
            MapTextFit.Words(text, "Afyonkarahisar", 18, 15);
            Assert.IsTrue(MapTextFit.WordsFit(text), "a word wider than the line at the smallest size becomes one clipped line");
            Assert.AreEqual(HorizontalWrapMode.Overflow, text.horizontalOverflow);

            rect.sizeDelta = new Vector2(400f, 80f);
            MapTextFit.Line(text, "Afyonkarahisar", 18, 15);
            Assert.AreEqual("Afyonkarahisar", text.text, "a name that fits is never cut");
            Assert.AreEqual(18, text.fontSize, "and keeps its size");
        }

        [Test]
        public void JobCard_RouteSectionSitsAboveTruckAndDriverAndDepartBelow_ThreeResolutions()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s].x + "x" + Screens[s].y;
                MapDispatch.ResetForTests();
                MapJobsEquipmentSelection.Clear();
                MapDispatchDemo.Begin();
                if (_root != null)
                    Object.DestroyImmediate(_root);
                _root = new GameObject("JobsOrderRoot", typeof(RectTransform), typeof(Canvas));
                var scale = MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y);
                var root = (RectTransform)_root.transform;
                root.sizeDelta = new Vector2(Safes[s].width / scale, Safes[s].height * 2f / scale);
                var view = MapJobsView.Attach(root);
                var touch = MapCommandLayout.MinTouchPixels / scale;
                view.Place(8f, 40f, 14f, 16f, touch, scale, true);
                Assert.IsTrue(MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-shortest"), label);
                Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova), label);
                view.SetCategory(MapJobCategory.Active);
                view.Select(MapDispatchDemo.JobYalova);
                view.Refresh();
                Assert.IsTrue(view.EquipmentVisible, label + " truck & driver shown for the accepted job");
                var card = view.RouteCard;
                Assert.IsTrue(card.Visible, label);
                Assert.Greater(card.OptionCount, 0, label);
                Assert.IsTrue(card.DepartVisible, label);
                Assert.GreaterOrEqual(view.EquipmentTop, view.RouteSectionBottom, label + " route section first");

                var lowestOption = float.PositiveInfinity;
                for (var i = 0; i < card.OptionCount; i++)
                    lowestOption = Mathf.Min(lowestOption, WorldRect(card.OptionRect(i)).yMin);
                var equipment = WorldRect(view.EquipmentRect);
                var depart = WorldRect(card.DepartRect);
                Assert.GreaterOrEqual(lowestOption, equipment.yMax - 0.01f, label + " routes above truck & driver");
                Assert.GreaterOrEqual(equipment.yMin, depart.yMax - 0.01f, label + " depart below truck & driver");
                Assert.AreEqual(MapDispatchCopy.SelectedRouteColor, card.OptionColor(0), label + " picked route orange");
                for (var i = 1; i < card.OptionCount; i++)
                    Assert.AreEqual(MapDispatchCopy.OtherRouteColor, card.OptionColor(i), label + " other routes grey");
                MapDispatchDemo.End();
            }
        }

        [Test]
        public void RoadEventChip_ShowsTheEventNameAndExtraTimeOnATapAndHides()
        {
            Assert.GreaterOrEqual(MapRoadEventLayer.HitRadiusPixels * 2f, MapCommandLayout.MinTouchPixels, "a touch-sized hit area");
            MapDispatchDemo.Begin();
            MapRoadEventsStore.ApplyDemo(MapDispatchDemo.EventsSnapshot());
            _root = new GameObject("EventChipRoot", typeof(RectTransform), typeof(Canvas));
            var layerHost = new GameObject("Events");
            layerHost.transform.SetParent(_root.transform, false);
            var layer = MapRoadEventLayer.Create(layerHost, null);
            layer.Tick(12f, 1080f);
            Assert.Greater(layer.ShownCount, 0, "the demo events are drawn");
            var chipHost = new GameObject("Chip", typeof(RectTransform));
            chipHost.transform.SetParent(_root.transform, false);
            var chip = MapRoadEventChip.Create(chipHost, null);

            foreach (var locale in Locales)
            {
                Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                var at = layer.PositionAt(0);
                var centre = new Vector2(at.x, at.y);
                var middle = new Vector2(960f, 540f);
                Assert.IsFalse(chip.Tap(layer, middle + new Vector2(MapRoadEventLayer.HitRadiusPixels + 30f, 0f), centre, 12f, 1920f, 1080f), "a tap beside the icon misses");
                Assert.IsFalse(chip.Showing);
                Assert.IsTrue(chip.Tap(layer, middle + new Vector2(MapRoadEventLayer.HitRadiusPixels - 4f, 0f), centre, 12f, 1920f, 1080f), "a tap within the touch radius hits");
                Assert.IsTrue(chip.Showing);
                var name = MapDispatchCard.Resolve(MapDispatchCopy.EventKey(layer.TypeAt(0)));
                var extra = MapDispatchCopy.Minutes(layer.MinutesAt(0), LocaleService.CurrentCulture);
                Assert.IsNotEmpty(name, locale);
                StringAssert.StartsWith(name, chip.CopyText, locale);
                StringAssert.Contains("+" + extra, chip.CopyText, locale + " the DTO's extra time");
                Assert.AreEqual(UiIcons.Get(MapDispatchCopy.EventIcon(layer.TypeAt(0))), chip.IconSprite, locale);

                chip.Tick(MapRoadEventChip.ShowSeconds * 0.5f, 1920, 1080);
                Assert.IsTrue(chip.Showing);
                Assert.AreEqual(1f, chip.Alpha, 0.001f);
                chip.Tick(MapRoadEventChip.ShowSeconds * 0.5f - MapRoadEventChip.FadeSeconds * 0.5f, 1920, 1080);
                Assert.Less(chip.Alpha, 1f, "fades out at the end");
                chip.Tick(MapRoadEventChip.FadeSeconds, 1920, 1080);
                Assert.IsFalse(chip.Showing, "auto-hides");
            }

            Assert.IsTrue(chip.Tap(layer, new Vector2(960f, 540f), new Vector2(layer.PositionAt(0).x, layer.PositionAt(0).y), 12f, 1920f, 1080f));
            chip.Tick(0f, 1920, 1080);
            layer.Tick(12f, 1080f);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 120; i++)
            {
                chip.Tick(1f / 120f, 1920, 1080);
                layer.Tick(12f + (i % 2) * 0.5f, 1080f);
            }

            Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before, "no allocation per frame");
        }

        [Test]
        public void RoadEventChip_CopyIsTheLocalizedNameAndExtraTime()
        {
            var resolve = MapDispatchCard.Resolve;
            try
            {
                MapDispatchCard.Resolve = key => key == OpsContent.RoadEventChip ? "{0} · +{1}" : key == OpsContent.RouteEventRoadWorks ? "Yol çalışması" : key;
                var copy = MapRoadEventChip.Copy(MapRoadEventType.RoadWorks, 25);
                StringAssert.StartsWith("Yol çalışması · +", copy);
                StringAssert.Contains("25", copy);
                Assert.AreEqual("Yol çalışması", MapRoadEventChip.Copy(MapRoadEventType.RoadWorks, 0), "no extra time: the name only");
            }
            finally
            {
                MapDispatchCard.Resolve = resolve;
            }
        }
    }
}
