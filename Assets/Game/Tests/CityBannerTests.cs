using System.Collections.Generic;
using System.IO;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// City banners (15 Dec, owner): every catalog city has a painted banner in Resources/CityBanners (768×328, with
    /// its .meta), the city panel shows it across the image area at 844×390 and 1920×1080, cropped around the landmark
    /// and never stretched, loaded once per city; a city without one shows its İ5 drawing; the fb12 panel checks still
    /// pass.
    /// </summary>
    public sealed class CityBannerTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(1920f, 1080f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(47f, 21f, 750f, 369f),
            new Rect(0f, 0f, 1920f, 1080f)
        };

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapWarehouseStore.ClearOverride();
            MapCityIcons.ResetForTests();
            MapCityBanners.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapWarehouseStore.ClearOverride();
            MapCityIcons.ResetForTests();
            MapCityBanners.ResetForTests();
            LocaleService.TrySelect(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        [Test]
        public void EveryCatalogCityHasItsBanner_768x328_WithMeta()
        {
            var folder = Path.Combine(Application.dataPath, "Game", "Map", "Resources", "CityBanners");
            Assert.IsTrue(Directory.Exists(folder), "tools/copy-city-banners.py copied the banners");
            var plates = new HashSet<string>();
            foreach (var city in MapCities.All)
            {
                plates.Add(city.Plate);
                var file = Path.Combine(folder, city.Plate + ".jpg");
                Assert.IsTrue(File.Exists(file), city.Id + " has a banner " + city.Plate + ".jpg");
                Assert.IsTrue(File.Exists(file + ".meta"), city.Id + " .meta");
                var banner = MapCityBanners.Get(city.Id);
                Assert.IsNotNull(banner, city.Id + " loads its banner");
                Assert.AreEqual(MapCityBanners.Width, banner.width, city.Id);
                Assert.AreEqual(MapCityBanners.Height, banner.height, city.Id);
            }

            Assert.AreEqual(81, plates.Count, "81 provinces");
            foreach (var file in Directory.GetFiles(folder, "*.jpg"))
                Assert.IsTrue(plates.Contains(Path.GetFileNameWithoutExtension(file)), file + " belongs to a catalog city");
            Assert.IsNull(MapCityBanners.Get("tr-99-nowhere"), "an unknown city has no banner");
        }

        [Test]
        public void Crop_FillsTheSlotWithoutStretching_AroundTheLandmark()
        {
            // A wide slot (the 1920×1080 panel): the whole width, a band across the middle.
            var wide = MapCityBanners.Crop(768f, 328f, 400f, 120f);
            Assert.AreEqual(0f, wide.x, 1e-4f);
            Assert.AreEqual(1f, wide.width, 1e-4f);
            Assert.AreEqual(400f / 120f, 768f * wide.width / (328f * wide.height), 1e-3f, "slot aspect kept");
            Assert.AreEqual(0.5f, wide.y + wide.height * 0.5f, 1e-4f, "centred up and down");

            // A square (a landscape phone): the whole height, a strip centred on the landmark.
            var square = MapCityBanners.Crop(768f, 328f, 60f, 60f);
            Assert.AreEqual(1f, square.height, 1e-4f);
            Assert.AreEqual(1f, 768f * square.width / (328f * square.height), 1e-3f, "square kept");
            Assert.AreEqual(MapCityBanners.FocusX, square.x + square.width * 0.5f, 1e-4f, "centred on the landmark");
            Assert.LessOrEqual(square.xMax, 1f + 1e-4f, "inside the picture");

            // A slot narrower than tall never leaves the picture either.
            var tall = MapCityBanners.Crop(768f, 328f, 30f, 120f);
            Assert.GreaterOrEqual(tall.x, -1e-4f);
            Assert.LessOrEqual(tall.xMax, 1f + 1e-4f);
        }

        [Test]
        public void CityPanel_ShowsTheBannerAcrossTheImageArea_LoadedOncePerCity_844And1920()
        {
            InMapScene(shell =>
            {
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                for (var s = 0; s < Screens.Length; s++)
                {
                    var where = Screens[s].x + "x" + Screens[s].y;
                    shell.CloseContext();
                    Fb12CityPanelAndCargoTests.PinScale(shell, Screens[s].x, Screens[s].y);
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    foreach (var cityId in new[] { "tr-06-ankara", "tr-58-sivas", "tr-81-duzce" })
                    {
                        var label = where + " " + cityId;
                        shell.ShowCity(cityId);
                        var panel = shell.CityPanel;
                        Assert.IsTrue(panel.BannerVisible, label + " banner");
                        Assert.AreSame(MapCityBanners.Get(cityId), panel.BannerTexture, label);
                        Assert.IsFalse(panel.ImageIsPlaceholder, label);
                        Assert.IsTrue(panel.IconVisible, label + " image area shown");
                        Assert.IsFalse(panel.ImageIcon.gameObject.activeSelf, label + " the İ5 drawing is under the banner");

                        // The banner fills the slot exactly.
                        var slot = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect);
                        var image = MapCityPanelFeedbackTests.WorldRect(panel.BannerImage.rectTransform);
                        Assert.AreEqual(slot.width, image.width, 0.5f, label + " full width");
                        Assert.AreEqual(slot.height, image.height, 0.5f, label + " full height");
                        Assert.AreEqual(slot.center.x, image.center.x, 0.5f, label);
                        Assert.AreEqual(slot.center.y, image.center.y, 0.5f, label);

                        // Never stretched: the part shown has the slot's own aspect.
                        var uv = panel.BannerImage.uvRect;
                        var shown = MapCityBanners.Width * uv.width / (MapCityBanners.Height * uv.height);
                        var rect = panel.ImageRect.rect;
                        Assert.AreEqual(rect.width / rect.height, shown, 0.01f, label + " not stretched");
                        Assert.GreaterOrEqual(uv.xMin, -1e-4f, label);
                        Assert.LessOrEqual(uv.xMax, 1f + 1e-4f, label);
                        Assert.GreaterOrEqual(uv.yMin, -1e-4f, label);
                        Assert.LessOrEqual(uv.yMax, 1f + 1e-4f, label);
                        // Step 5: the open panel never crops the banner, at any size.
                        Assert.AreEqual(0f, uv.xMin, 0.005f, label + " the whole picture");
                        Assert.AreEqual(1f, uv.width, 0.01f, label + " the whole picture");
                        Assert.AreEqual(0f, uv.yMin, 0.005f, label + " the whole picture");
                        Assert.AreEqual(1f, uv.height, 0.01f, label + " the whole picture");
                        Assert.AreEqual(0, panel.BannerImage.transform.childCount, label + " nothing is drawn on the banner");
                        Fb12CityPanelAndCargoTests.AssertNoLabelCut(panel, label);
                    }
                }

                Assert.AreEqual(3, MapCityBanners.Loads, "each city's banner is loaded once");
            });
        }

        [Test]
        public void CityPanel_ACityWithoutABannerShowsItsDrawing()
        {
            InMapScene(shell =>
            {
                shell.CloseContext();
                Fb12CityPanelAndCargoTests.PinScale(shell, Screens[1].x, Screens[1].y);
                shell.Apply(Screens[1].x, Screens[1].y, Safes[1]);
                shell.ShowCity("tr-06-ankara");
                Assert.IsTrue(shell.CityPanel.BannerVisible, "precondition: Ankara has its banner");

                MapCityBanners.ForgetForTests("tr-27-gaziantep");
                shell.ShowCity("tr-27-gaziantep");
                var panel = shell.CityPanel;
                Assert.IsFalse(panel.BannerVisible, "Gaziantep without a banner");
                Assert.IsTrue(panel.ImageIcon.gameObject.activeSelf, "its İ5 drawing shows");
                Assert.AreSame(MapCityIcons.Get("tr-27-gaziantep"), panel.ImageSprite);
                Assert.AreEqual(MapCityIcons.Get("tr-27-gaziantep") == null, panel.ImageIsPlaceholder);
                Assert.IsTrue(panel.IconVisible);

                shell.ShowCity("tr-06-ankara");
                Assert.IsTrue(shell.CityPanel.BannerVisible, "back to Ankara: its banner again");
                Assert.IsFalse(shell.CityPanel.ImageIcon.gameObject.activeSelf);
            });
        }

        static void InMapScene(System.Action<MapCommandShell> body)
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                Fb12OfferFixture.ShowAnkaraWarehouse();
                body(shell);
            }
            finally
            {
                LocaleService.TrySelect(LocaleCodes.English);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
