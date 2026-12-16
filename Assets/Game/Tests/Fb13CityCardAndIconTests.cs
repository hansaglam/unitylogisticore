using System.Collections.Generic;
using System.IO;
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
    /// FB13 (owner decisions, 14 Dec) and the İ5 wiring.
    /// Decision 2: the city cards show no cargo and stay two lines (pinned here).
    /// Decision 3: the destination on a city card is never cut and never ends with "…": the route tag ("2 rota" /
    /// "Tek rota") moves to line 2, beside reward · duration (both step down together), or to a short line of its own
    /// under line 2; it never takes room from the destination. Afyonkarahisar and Kahramanmaraş in en/tr/de at 844×390
    /// and 1920×1080, the first frame after the tap, the real scene, emulator-shaped offers, with and without the
    /// snowflake.
    /// İ5: a city with a drawing in Resources/CityIcons shows it in the city panel's image slot, centred and square,
    /// loaded once per city; a city without one keeps the placeholder; the fb12 panel checks still pass.
    /// </summary>
    public sealed class Fb13CityCardAndIconTests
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

        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        static readonly string[] LongDestinations = { "tr-03-afyonkarahisar", "tr-46-kahramanmaras" };

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapWarehouseStore.ClearOverride();
            MapCityIcons.ResetForTests();
            // These pin the İ5 drawing (a city's fallback): banners off until TearDown.
            MapCityBanners.ResetForTests();
            MapCityBanners.DisableForTests();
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
        public void CityCard_DestinationIsNeverCut_AfyonkarahisarAndKahramanmaras_844And1920_EnTrDe_WithAndWithoutSnowflake()
        {
            // The fb12 page (Afyonkarahisar cold, Kahramanmaraş two routes) and the long page with and without cold.
            var pages = new[]
            {
                Fb12OfferFixture.AnkaraOffers(),
                Fb12OfferFixture.LongDestinations(true),
                Fb12OfferFixture.LongDestinations(false)
            };
            var coldSeen = new HashSet<string>();
            var plainSeen = new HashSet<string>();
            InMapScene(shell =>
            {
                for (var p = 0; p < pages.Length; p++)
                {
                    Fb12OfferFixture.Show(pages[p]);
                    foreach (var locale in Locales)
                    {
                        Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                        for (var s = 0; s < Screens.Length; s++)
                        {
                            shell.CloseContext();
                            Fb12CityPanelAndCargoTests.PinScale(shell, Screens[s].x, Screens[s].y);
                            shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                            // The first frame after the tap: what ShowCity lays out, before any LateUpdate refit.
                            shell.ShowCity(Fb12OfferFixture.Origin);
                            var panel = shell.CityPanel;
                            var where = "page " + p + " " + locale + " " + Screens[s].x + "x" + Screens[s].y;
                            var found = 0;
                            for (var i = 0; i < panel.OfferRowCount; i++)
                            {
                                var destination = Destination(pages[p], panel.OfferId(i));
                                if (System.Array.IndexOf(LongDestinations, destination) < 0)
                                    continue;
                                found++;
                                Assert.IsTrue(MapCities.TryGet(destination, out var city), destination);
                                var name = MapCities.Name(city, locale);
                                var cold = panel.OfferColdVisible(i);
                                (cold ? coldSeen : plainSeen).Add(destination);
                                AssertDestinationWhole(panel, i, name, where + " " + destination + (cold ? " cold" : ""));
                            }

                            Assert.AreEqual(2, found, where + " both long destinations are on cards");
                            Fb12CityPanelAndCargoTests.AssertNoLabelCut(panel, where);
                        }
                    }
                }
            });

            CollectionAssert.AreEquivalent(LongDestinations, coldSeen, "both destinations with the snowflake");
            CollectionAssert.AreEquivalent(LongDestinations, plainSeen, "both destinations without the snowflake");
        }

        /// <summary>
        /// Step 5 (owner, 16 Dec; reverses fb13's "no cargo on the card"): a card is two lines, 44 pt. At the left the
        /// destination over cargo · weight; at the right the reward over the duration. The reward, the duration and
        /// the destination are never cut and never cover each other.
        /// </summary>
        [Test]
        public void CityCard_ShowsCargoAndWeightAndStaysTwoLines_844And1920_EnTrDe()
        {
            var pages = new[] { Fb12OfferFixture.AnkaraOffers(), Fb12OfferFixture.LongDestinations(true) };
            InMapScene(shell =>
            {
                foreach (var page in pages)
                {
                    Fb12OfferFixture.Show(page);
                    for (var l = 0; l < Locales.Length; l++)
                    {
                        Assert.IsTrue(LocaleService.TrySelect(Locales[l]), Locales[l]);
                        for (var s = 0; s < Screens.Length; s++)
                        {
                            shell.CloseContext();
                            Fb12CityPanelAndCargoTests.PinScale(shell, Screens[s].x, Screens[s].y);
                            shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                            shell.ShowCity(Fb12OfferFixture.Origin);
                            var panel = shell.CityPanel;
                            Assert.Greater(panel.OfferRowCount, 0);
                            var unit = UiScale.Unit(Screens[s].y, MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y));
                            for (var i = 0; i < panel.OfferRowCount; i++)
                            {
                                var where = Locales[l] + " " + Screens[s].x + "x" + Screens[s].y + " card " + i;
                                var card = panel.OfferRect(i);
                                Assert.AreEqual(UiMetrics.CardHeight * unit, card.rect.height, 0.01f, where + " a 44 pt card");
                                foreach (var text in card.GetComponentsInChildren<Text>(false))
                                    StringAssert.DoesNotContain("\n", text.text, where + " " + text.name + " one line");

                                // Left: the destination over cargo · weight.
                                Assert.IsTrue(MapCities.TryGet(Destination(page, panel.OfferId(i)), out var city), where);
                                Assert.AreEqual(MapCities.Name(city, Locales[l]), panel.OfferTitle(i), where + " the destination");
                                // The weight is never cut. On a phone the cargo's name is whole too; on the narrow
                                // 1920×1080 panel a long name may end with "…" before the weight.
                                var cargo = CargoName(page, panel.OfferId(i), l);
                                var line = panel.OfferMeta(i);
                                var split = line.LastIndexOf(" · ", System.StringComparison.Ordinal);
                                Assert.Greater(split, 0, where + " cargo · weight: \"" + line + "\"");
                                var shownCargo = line.Substring(0, split);
                                var shownWeight = line.Substring(split + 3);
                                StringAssert.IsMatch("^[0-9]+([.,][0-9]+)? t$", shownWeight, where + " the whole weight in tonnes");
                                if (shownCargo.EndsWith("…"))
                                {
                                    Assert.AreEqual(1, s, where + " a cargo name is shortened only on the narrow 1920×1080 panel");
                                    Assert.GreaterOrEqual(shownCargo.Length, 4, where + " enough of the cargo's name to read: \"" + shownCargo + "\"");
                                    StringAssert.StartsWith(shownCargo.Substring(0, shownCargo.Length - 1), cargo, where + " the start of the cargo's name");
                                }
                                else
                                {
                                    Assert.AreEqual(cargo, shownCargo, where + " the cargo's whole name");
                                }

                                Assert.LessOrEqual(MapTextFit.Width(panel.OfferMetaLabel(i), line), panel.OfferMetaLabel(i).rectTransform.rect.width + 0.5f, where + " line 2 fits its room");
                                var title = MapCityPanelFeedbackTests.WorldRect(panel.OfferTitleLabel(i).rectTransform);
                                var meta = MapCityPanelFeedbackTests.WorldRect(panel.OfferMetaLabel(i).rectTransform);
                                Assert.IsTrue(panel.OfferMetaLabel(i).gameObject.activeInHierarchy, where + " line 2 is shown");
                                Assert.LessOrEqual(meta.yMax, title.yMin + 0.5f, where + " cargo · weight under the destination");

                                // Right: the reward over the duration, as the backend gave them, never cut.
                                Assert.IsEmpty(panel.OfferDurationBelow(i), where + " the duration takes no line of its own");
                                Assert.IsNotEmpty(panel.OfferReward(i), where + " reward");
                                Assert.IsNotEmpty(panel.OfferDuration(i), where + " duration");
                                Assert.AreEqual(panel.OfferReward(i), panel.OfferRewardLabel(i).text, where + " the whole reward");
                                Assert.AreEqual(panel.OfferDuration(i), panel.OfferDurationLabel(i).text, where + " the whole duration");
                                AssertFitsItsLine(panel.OfferRewardLabel(i), where + " reward");
                                AssertFitsItsLine(panel.OfferDurationLabel(i), where + " duration");
                                var reward = MapCityPanelFeedbackTests.WorldRect(panel.OfferRewardLabel(i).rectTransform);
                                var duration = MapCityPanelFeedbackTests.WorldRect(panel.OfferDurationLabel(i).rectTransform);
                                Assert.LessOrEqual(duration.yMax, reward.yMin + 0.5f, where + " the duration under the reward");
                                Assert.LessOrEqual(title.xMax, reward.xMin + 0.5f, where + " the destination leaves the reward alone");
                                Assert.LessOrEqual(meta.xMax, Mathf.Min(reward.xMin, duration.xMin) + 0.5f, where + " line 2 leaves the right column alone");
                                var box = MapCityPanelFeedbackTests.WorldRect(card);
                                foreach (var rect in new[] { title, meta, reward, duration })
                                    Assert.IsTrue(rect.yMin >= box.yMin - 0.5f && rect.yMax <= box.yMax + 0.5f && rect.xMin >= box.xMin - 0.5f && rect.xMax <= box.xMax + 0.5f, where + " inside the card: " + rect + " in " + box);
                            }
                        }
                    }
                }
            });
        }

        [Test]
        public void CityIcons_EveryCatalogCityWithAnIconFileGetsItsSprite()
        {
            var folder = Path.Combine(Application.dataPath, "Game", "Map", "Resources", "CityIcons");
            Assert.IsTrue(Directory.Exists(folder), "tools/copy-city-icons.py copied the icons");
            var withFile = 0;
            var plates = new HashSet<string>();
            foreach (var city in MapCities.All)
            {
                plates.Add(city.Plate);
                var file = Path.Combine(folder, city.Plate + ".png");
                var sprite = MapCityIcons.Get(city.Id);
                if (!File.Exists(file))
                {
                    Assert.IsNull(sprite, city.Id + " has no drawing yet");
                    continue;
                }

                withFile++;
                Assert.IsNotNull(sprite, city.Id + " loads its drawing " + city.Plate + ".png");
                Assert.AreEqual(256f, sprite.rect.width, city.Id + " the 256 px export");
                Assert.AreEqual(sprite.rect.width, sprite.rect.height, city.Id + " square");
                Assert.IsTrue(File.Exists(file + ".meta"), city.Id + " .meta");
            }

            Assert.GreaterOrEqual(withFile, 22, "the first 22 drawings (01–20, 34, 35)");
            foreach (var plate in new[] { "01", "06", "20", "34", "35" })
                Assert.IsTrue(File.Exists(Path.Combine(folder, plate + ".png")), plate);
            foreach (var file in Directory.GetFiles(folder, "*.png"))
                Assert.IsTrue(plates.Contains(Path.GetFileNameWithoutExtension(file)), file + " belongs to a catalog city");
            Assert.IsNull(MapCityIcons.Get("tr-99-nowhere"), "an unknown city has no drawing");
        }

        [Test]
        public void CityPanel_ShowsTheCitysDrawingCentredAndSquare_LoadedOncePerCity_FirstFrame_844And1920()
        {
            InMapScene(shell =>
            {
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var where = locale + " " + Screens[s].x + "x" + Screens[s].y;
                        shell.CloseContext();
                        Fb12CityPanelAndCargoTests.PinScale(shell, Screens[s].x, Screens[s].y);
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        foreach (var cityId in new[] { "tr-06-ankara", "tr-34-istanbul", "tr-03-afyonkarahisar" })
                        {
                            shell.ShowCity(cityId);
                            var panel = shell.CityPanel;
                            var drawing = MapCityIcons.Get(cityId);
                            Assert.IsNotNull(drawing, cityId + " has a drawing");
                            Assert.IsFalse(panel.ImageIsPlaceholder, where + " " + cityId + " the drawing, not the placeholder");
                            Assert.AreSame(drawing, panel.ImageSprite, where + " " + cityId);
                            Assert.IsTrue(panel.IconVisible, where + " " + cityId);
                            AssertCentredSquare(panel, where + " " + cityId);
                            Fb12CityPanelAndCargoTests.AssertNoLabelCut(panel, where + " " + cityId);
                        }
                    }
                }

                // Three cities, shown 3 locales × 2 screens each, and the panel's repaints: one load per city.
                Assert.AreEqual(3, MapCityIcons.Loads, "each city's drawing is loaded once");
            });
        }

        [Test]
        public void CityPanel_ACityWithoutADrawingKeepsThePlaceholder()
        {
            // A catalog city with no file yet (until all 81 are drawn); then a city whose file is taken away.
            string missing = null;
            var folder = Path.Combine(Application.dataPath, "Game", "Map", "Resources", "CityIcons");
            foreach (var city in MapCities.All)
            {
                if (!File.Exists(Path.Combine(folder, city.Plate + ".png")))
                {
                    missing = city.Id;
                    break;
                }
            }

            InMapScene(shell =>
            {
                shell.CloseContext();
                Fb12CityPanelAndCargoTests.PinScale(shell, Screens[0].x, Screens[0].y);
                shell.Apply(Screens[0].x, Screens[0].y, Safes[0]);
                shell.ShowCity("tr-06-ankara");
                Assert.IsFalse(shell.CityPanel.ImageIsPlaceholder, "precondition: Ankara has its drawing");
                if (missing != null)
                {
                    shell.ShowCity(missing);
                    AssertPlaceholder(shell.CityPanel, missing);
                }

                MapCityIcons.ForgetForTests("tr-27-gaziantep");
                shell.ShowCity("tr-27-gaziantep");
                AssertPlaceholder(shell.CityPanel, "tr-27-gaziantep without a file");
                shell.ShowCity("tr-06-ankara");
                Assert.IsFalse(shell.CityPanel.ImageIsPlaceholder, "back to Ankara: its drawing again");
            });
        }

        static void AssertPlaceholder(MapCityPanel panel, string where)
        {
            Assert.IsTrue(panel.ImageIsPlaceholder, where + " keeps the placeholder");
            Assert.IsTrue(panel.IconVisible, where + " the placeholder is shown");
            Assert.AreSame(UiIcons.Get(UiIcons.City), panel.ImageSprite, where);
            Fb12CityPanelAndCargoTests.AssertNoLabelCut(panel, where);
        }

        /// <summary>The drawing: a square, centred in the image slot, inside it, at least 80% of its height, not stretched.</summary>
        static void AssertCentredSquare(MapCityPanel panel, string where)
        {
            var slot = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect);
            var icon = MapCityPanelFeedbackTests.WorldRect(panel.ImageIcon.rectTransform);
            Assert.AreEqual(icon.width, icon.height, 0.5f, where + " square");
            Assert.AreEqual(slot.center.x, icon.center.x, 0.5f, where + " centred across");
            Assert.AreEqual(slot.center.y, icon.center.y, 0.5f, where + " centred down");
            Assert.IsTrue(slot.Contains(icon.min) && slot.Contains(icon.max), where + " inside the slot");
            Assert.GreaterOrEqual(icon.height, slot.height * 0.8f, where + " a sensible size");
            Assert.IsTrue(panel.ImageIcon.preserveAspect, where + " never stretched");
            Assert.AreEqual(Color.white, panel.ImageIcon.color, where + " the drawing's own colours");
        }

        static void AssertFitsItsLine(Text label, string where)
        {
            StringAssert.DoesNotContain("…", label.text, where);
            Assert.LessOrEqual(MapTextFit.Width(label, label.text), label.rectTransform.rect.width + 0.5f, where + " fits its line");
        }

        static string CargoName(MapJobsSnapshot jobs, string contractId, int locale)
        {
            for (var i = 0; i < jobs.Items.Length; i++)
            {
                if (jobs.Items[i].ContractId != contractId)
                    continue;
                foreach (var cargo in Fb12OfferFixture.Cargo)
                {
                    if (cargo[0] == jobs.Items[i].CargoId)
                        return cargo[1 + locale];
                }
            }

            Assert.Fail(contractId + " has no known cargo");
            return "";
        }

        static void AssertDestinationWhole(MapCityPanel panel, int i, string expected, string where)
        {
            Assert.AreEqual(expected, panel.OfferTitle(i), where + " the whole destination");
            StringAssert.DoesNotEndWith("…", panel.OfferTitle(i), where);
            Assert.IsTrue(panel.DestinationFits(i), where + " drawn whole inside line 1");
            Assert.IsFalse(panel.OfferRoutesOnTitleLine(i), where + " the route tag is never on line 1");
            var title = panel.OfferTitleLabel(i);
            Assert.GreaterOrEqual(title.fontSize, 11, where + " readable");
            var titleRect = MapCityPanelFeedbackTests.WorldRect(title.rectTransform);
            var card = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(i));
            Assert.IsTrue(card.Contains(titleRect.min) && card.Contains(titleRect.max), where + " line 1 inside the card");
            var meta = MapCityPanelFeedbackTests.WorldRect(panel.OfferMetaLabel(i).rectTransform);
            // Step 5: the reward and the duration are the card's right column; the destination never runs under them.
            var reward = MapCityPanelFeedbackTests.WorldRect(panel.OfferRewardLabel(i).rectTransform);
            var duration = MapCityPanelFeedbackTests.WorldRect(panel.OfferDurationLabel(i).rectTransform);
            Assert.IsFalse(titleRect.Overlaps(reward), where + " the destination leaves the reward alone");
            Assert.IsFalse(titleRect.Overlaps(duration), where + " the destination leaves the duration alone");
            if (panel.OfferColdVisible(i))
            {
                // The snowflake: at the end of line 1, or moved to line 2 when the whole name needs the room.
                var cold = MapCityPanelFeedbackTests.WorldRect(panel.OfferColdRect(i));
                Assert.IsTrue(card.Contains(cold.min) && card.Contains(cold.max), where + " the snowflake is inside the card");
                Assert.IsFalse(cold.Overlaps(titleRect), where + " the snowflake leaves the destination alone");
                Assert.IsFalse(cold.Overlaps(meta), where + " the snowflake leaves cargo · weight alone");
                Assert.IsFalse(cold.Overlaps(reward), where + " the snowflake leaves the reward alone");
                Assert.IsFalse(cold.Overlaps(duration), where + " the snowflake leaves the duration alone");
                if (panel.OfferRoutes(i).Length > 0)
                    Assert.IsFalse(cold.Overlaps(MapCityPanelFeedbackTests.WorldRect(panel.OfferRoutesRect(i))), where + " the snowflake beside the tag");
                if (panel.OfferColdOnLine2(i))
                    Assert.LessOrEqual(cold.yMax, titleRect.yMin + 0.5f, where + " a moved snowflake is under line 1");
                else
                    Assert.GreaterOrEqual(cold.xMin, titleRect.xMax - 0.5f, where + " the snowflake at the end of line 1");
            }
            else
            {
                Assert.IsFalse(panel.OfferColdOnLine2(i), where);
            }

            var routes = panel.OfferRoutes(i);
            if (routes.Length == 0)
                return;
            var tag = MapCityPanelFeedbackTests.WorldRect(panel.OfferRoutesRect(i));
            Assert.IsFalse(tag.Overlaps(titleRect), where + " the tag leaves the destination alone");
            Assert.LessOrEqual(tag.yMax, titleRect.yMin + 0.5f, where + " the tag is under line 1");
            Assert.IsFalse(tag.Overlaps(meta), where + " the tag leaves reward · duration alone");
            Assert.IsTrue(card.Contains(tag.min) && card.Contains(tag.max), where + " the tag is inside the card");
            Assert.LessOrEqual(panel.OfferRoutesLabel(i).fontSize, panel.OfferMetaLabel(i).fontSize, where + " a small tag");
            StringAssert.DoesNotContain("…", routes, where + " the tag is whole");
            StringAssert.DoesNotEndWith("…", panel.OfferMeta(i), where + " the weight whole");
        }

        static string Destination(MapJobsSnapshot jobs, string contractId)
        {
            for (var i = 0; i < jobs.Items.Length; i++)
            {
                if (jobs.Items[i].ContractId == contractId)
                    return jobs.Items[i].DestinationCityId;
            }

            return "";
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
