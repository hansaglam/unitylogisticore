using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// City character on the client (CITY_UNLOCK_CONTRACT §7 <c>typicalCargoIds</c>; owner, 24 Dec): the cargo a city
    /// is known for comes from getMyCityState alone. Read leniently (a missing or odd field hides that city's line and
    /// never fails the read), named in en, tr and de, shown in the city panel (open and locked cities) and at the right
    /// of each city's row on the headquarters screen; nothing is shown without the backend's cargo.
    /// </summary>
    public sealed class MapCityCharacterTests
    {
        static readonly string[] Dry =
        {
            "lc_cargo_general_v1", "lc_cargo_textiles_v1", "lc_cargo_machinery_v1", "lc_cargo_building_v1",
            "lc_cargo_furniture_v1", "lc_cargo_dry_food_v1"
        };

        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };
        static readonly string[] Leads = { "Known for: ", "Öne çıkan: ", "Typisch: " };

        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f), new Vector2(844f, 390f), new Vector2(932f, 430f), new Vector2(1024f, 768f), new Vector2(1920f, 1080f)
        };

        // Without insets, then the phones' landscape safe areas.
        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 844f, 390f), new Rect(47f, 21f, 750f, 369f), new Rect(59f, 21f, 814f, 409f),
            new Rect(0f, 0f, 1024f, 768f), new Rect(0f, 0f, 1920f, 1080f)
        };

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Select(LocaleCodes.English);
            Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Reset();
            Select(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        static void Reset()
        {
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapWarehouseStore.ClearOverride();
            MapCityStore.ClearOverride();
            MapRoutePreview.Clear();
        }

        // ----- The read -----

        [Test]
        public void Read_TakesExactlyTwoDifferentIds_AndNeverFailsForThisField()
        {
            var terms = Parse(new List<object> { "lc_cargo_dry_food_v1", "lc_cargo_fresh_produce_v1" });
            Assert.IsTrue(terms.HasTypicalCargo);
            Assert.AreEqual("lc_cargo_dry_food_v1", terms.TypicalDryCargoId, "the dry one first");
            Assert.AreEqual("lc_cargo_fresh_produce_v1", terms.TypicalColdCargoId);

            var odd = new object[]
            {
                null, "lc_cargo_dry_food_v1", 7L, new List<object>(), new List<object> { "lc_cargo_dry_food_v1" },
                new List<object> { "lc_cargo_dry_food_v1", "lc_cargo_dairy_v1", "lc_cargo_pharma_v1" },
                new List<object> { "lc_cargo_dry_food_v1", 3L }, new List<object> { "lc_cargo_dry_food_v1", "" },
                new List<object> { "lc_cargo_dry_food_v1", "lc_cargo_dry_food_v1" }
            };
            for (var i = 0; i < odd.Length; i++)
            {
                terms = Parse(odd[i]);
                Assert.IsFalse(terms.HasTypicalCargo, "shape " + i);
                Assert.AreEqual("", terms.TypicalDryCargoId, "shape " + i);
                Assert.AreEqual("", terms.TypicalColdCargoId, "shape " + i);
                Assert.AreEqual("1240000", terms.PriceMinor, "shape " + i + ": the rest of the city's row stays");
            }

            Assert.IsFalse(default(ClientCityTerms).HasTypicalCargo);
        }

        [Test]
        public void Copy_NamesBothCargosInThreeLanguages_AndIsEmptyWithoutTheBackendsAnswer()
        {
            var dries = new[] { "Dry food", "Kuru gıda", "Trockenware" };
            var colds = new[] { "Fresh produce", "Taze meyve-sebze", "Frisches Obst und Gemüse" };
            var ready = MapCitySnapshot.Fixture(State("lc_cargo_dry_food_v1", "lc_cargo_fresh_produce_v1", ""));
            for (var l = 0; l < Locales.Length; l++)
            {
                Select(Locales[l]);
                Assert.IsTrue(Names(ready, "tr-33-mersin", out var dry, out var cold), Locales[l]);
                Assert.AreEqual(dries[l], dry, Locales[l]);
                Assert.AreEqual(colds[l], cold, Locales[l]);
                Assert.IsTrue(Names(ready, "izmir", out _, out _), Locales[l] + " the old ids too");
            }

            AssertNoNames(MapCitySnapshot.Unconfigured(), "no read: nothing guessed");
            AssertNoNames(new MapCitySnapshot(MapCityStateStatus.Loading, null, false), "still loading");
            AssertNoNames(MapCitySnapshot.Fixture(State("", "", "")), "an older backend");
            AssertNoNames(MapCitySnapshot.Fixture(State("lc_cargo_plutonium_v1", "lc_cargo_dairy_v1", "")), "a cargo without a name here, never \"Unknown cargo\"");
        }

        static void AssertNoNames(MapCitySnapshot cities, string why)
        {
            Assert.IsFalse(Names(cities, "tr-33-mersin", out var dry, out var cold), why);
            Assert.AreEqual("", dry + cold, why);
        }

        // ----- The city panel -----

        /// <summary>
        /// Every pair with the longest cold cargo, on every screen and in every language, in a locked city and in the
        /// warehouse city with its job cards: one whole line under the warehouse row, or both names beside the banner
        /// where the cards leave the line no room (the long phones); the panel still opens with two whole cards and the
        /// top of the next.
        /// </summary>
        [Test]
        public void CityPanel_ShowsItWholeInOpenAndLockedCities_AndTheCardsKeepTheirPlace()
        {
            InMapScene((shell, canvas) =>
            {
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                Fb12OfferFixture.ShowAnkaraWarehouse();
                var beside = new bool[Screens.Length];
                for (var l = 0; l < Locales.Length; l++)
                {
                    Select(Locales[l]);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        for (var d = 0; d < Dry.Length; d++)
                        {
                            MapCityStore.Override(MapCitySnapshot.Fixture(State(Dry[d], "lc_cargo_fresh_produce_v1", "tr-06-ankara")));
                            foreach (var city in new[] { "tr-06-ankara", "tr-33-mersin" })
                            {
                                var where = Locales[l] + " " + Screens[s] + " #" + s + " " + city + " " + Dry[d];
                                var panel = Open(shell, canvas, s, city);
                                if (panel.TypicalBeside)
                                    AssertBeside(panel, l, Dry[d], where);
                                else
                                    AssertLine(panel, l, Dry[d], where);
                                beside[s] |= panel.TypicalBeside;
                                if (city == "tr-06-ankara")
                                    Fb14PhoneTopBarAndCityPanelTests.AssertOpenCards(panel, where);
                                else
                                    Assert.IsFalse(panel.TypicalBeside, where + " a locked city has no cards: the line has its room");
                            }
                        }
                    }
                }

                CollectionAssert.AreEqual(new[] { true, true, true, false, false }, beside, "beside the banner on today's long phones, under the warehouse row on the narrower 4:3 and 16:9 panels");
            });
        }

        /// <summary>
        /// On a phone the list folds the banner as before: the names beside it go once it is lower than
        /// they are, whole or not at all (the list may rest anywhere), and only then it widens over their place; back
        /// at the top they are there again.
        /// </summary>
        [Test]
        public void CityPanel_BesideTheBanner_GoesBeforeTheBannerWidens()
        {
            InMapScene((shell, canvas) =>
            {
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                Fb12OfferFixture.ShowAnkaraWarehouse();
                MapCityStore.Override(MapCitySnapshot.Fixture(State("lc_cargo_dry_food_v1", "lc_cargo_fresh_produce_v1", "tr-06-ankara")));
                var panel = Open(shell, canvas, 1, "tr-06-ankara");
                Assert.IsTrue(panel.TypicalBeside);
                Assert.AreEqual(1f, panel.TypicalSideAlpha, 0.001f);
                var fold = panel.BannerOpenHeight - panel.BannerStripHeight;
                for (var step = 0; step <= 20; step++)
                {
                    panel.ScrollTo(fold * step / 20f);
                    Assert.IsTrue(panel.TypicalSideAlpha == 0f || panel.TypicalSideAlpha == 1f, "step " + step + " never half faded");
                    if (panel.TypicalSideAlpha == 0f)
                        continue;
                    var banner = MapCityPanelFeedbackTests.WorldRect(panel.BannerFrameRect);
                    var side = MapCityPanelFeedbackTests.WorldRect(panel.TypicalSide);
                    Assert.LessOrEqual(side.yMax, banner.yMax + 0.5f, "step " + step + " as high as the banner");
                    Assert.GreaterOrEqual(side.yMin, banner.yMin - 0.5f, "step " + step + " as high as the banner");
                    Assert.GreaterOrEqual(side.xMin, banner.xMax, "step " + step + " never under the banner while it can be seen");
                }

                Assert.AreEqual(0f, panel.TypicalSideAlpha, 0.001f, "folded: gone");
                Assert.AreEqual(((RectTransform)panel.Viewport.GetChild(0)).rect.width, panel.BannerFrameRect.rect.width, 0.5f, "folded: the strip is as wide as the panel");
                panel.ScrollTo(0f);
                Assert.AreEqual(1f, panel.TypicalSideAlpha, 0.001f, "back at the top");
            });
        }

        static void AssertBeside(MapCityPanel panel, int locale, string dry, string where)
        {
            var names = panel.TypicalSideNames;
            var text = MapDispatchCard.Resolve(OpsContent.CargoKey(dry)) + "\n" + MapDispatchCard.Resolve(OpsContent.JobsCargoFreshProduce);
            Assert.AreEqual(Leads[locale].TrimEnd(' ', ':') + "\n" + text, panel.TypicalText, where + " whole");
            Assert.IsTrue(MapTextFit.WordsFit(names), where + " no word is broken");
            Assert.LessOrEqual(names.preferredHeight, names.rectTransform.rect.height + 0.5f, where + " as tall as its text");
            Assert.AreEqual("", panel.TypicalLabel.gameObject.activeInHierarchy ? panel.TypicalLabel.text : "", where + " once, not twice");
            var side = MapCityPanelFeedbackTests.WorldRect(panel.TypicalSide);
            var banner = MapCityPanelFeedbackTests.WorldRect(panel.BannerFrameRect);
            var list = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
            Assert.GreaterOrEqual(side.xMin, banner.xMax, where + " right of the banner");
            Assert.LessOrEqual(side.xMax, list.xMax + 0.5f, where + " inside the panel");
            Assert.LessOrEqual(side.yMax, banner.yMax + 0.5f, where + " as high as the banner");
            Assert.GreaterOrEqual(side.yMin, banner.yMin - 0.5f, where + " as high as the banner");
            Assert.AreEqual(MapCityPanel.BannerMinShare, panel.BannerShare, 0.001f, where + " the banner no smaller than its least");
        }

        [Test]
        public void CityPanel_WithoutTheBackendsCargo_HasNoLineAndTheOldPlaces()
        {
            InMapScene((shell, canvas) =>
            {
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                Fb12OfferFixture.ShowAnkaraWarehouse();
                MapCityStore.Override(MapCitySnapshot.Fixture(State("", "", "tr-06-ankara")));
                var panel = Open(shell, canvas, 0, "tr-06-ankara");
                Assert.AreEqual("", panel.TypicalText);
                var unit = UiScale.Unit(Screens[0].y, MapHudLayout.CanvasScale(Screens[0].x, Screens[0].y));
                Assert.AreEqual(MapCityPanel.DepotRowPoints * unit, panel.DepotRow.rect.height, 0.01f, "the warehouse row alone");

                // The read arrives while the panel is open: the line comes, and it goes with the read.
                MapCityStore.Override(MapCitySnapshot.Fixture(State("lc_cargo_dry_food_v1", "lc_cargo_dairy_v1", "tr-06-ankara")));
                Assert.AreEqual("Known for\nDry food\nDairy", panel.TypicalText);
                MapCityStore.Override(MapCitySnapshot.Fixture(State("lc_cargo_unheard_of_v1", "lc_cargo_dairy_v1", "tr-06-ankara")));
                Assert.AreEqual("", panel.TypicalText);
            });
        }

        static void AssertLine(MapCityPanel panel, int locale, string dry, string where)
        {
            var label = panel.TypicalLabel;
            var text = panel.TypicalText;
            var lookupDry = MapDispatchCard.Resolve(OpsContent.CargoKey(dry));
            var names = lookupDry + " · " + MapDispatchCard.Resolve(OpsContent.JobsCargoFreshProduce);
            StringAssert.EndsWith(names, text, where + " both names, whole");
            Assert.IsTrue(text == names || text == Leads[locale] + names, where + " \"" + text + "\"");
            var room = label.rectTransform.rect.width + 0.5f;
            if (text == names)
                Assert.Greater(MapTextFit.Width(label, Leads[locale] + names), room - 1f, where + " the lead word goes only without room");
            else if (MapTextFit.Width(label, text) > room)
                Assert.Greater(MapTextFit.Width(label, names), room - 1f, where + " two lines only when the names alone have no room on one");
            Assert.IsTrue(MapTextFit.WordsFit(label), where + " no word is cut");
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 2f, where + " as tall as its text");
            Assert.AreNotEqual(MapHudPalette.Amber, label.color, where + " amber stays for rewards");
            var line = MapCityPanelFeedbackTests.WorldRect(label.rectTransform);
            var row = MapCityPanelFeedbackTests.WorldRect(panel.DepotRow);
            var above = MapCityPanelFeedbackTests.WorldRect(panel.WarehouseLabel.rectTransform);
            Assert.LessOrEqual(line.yMax, above.yMin + 0.01f, where + " under the warehouse row");
            Assert.GreaterOrEqual(line.yMin, row.yMin - 0.01f, where + " inside the row that follows the banner");
            var list = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
            Assert.GreaterOrEqual(line.yMin, list.yMin, where + " seen when the panel opens");
        }

        // ----- The headquarters screen -----

        [Test]
        public void Headquarters_EveryRowNamesTheBackendsCargoWhole_OnEveryScreenAndLanguage()
        {
            InHeadquarters((shell, panel) =>
            {
                var table = BackendTable();
                MapCityStore.Override(MapCitySnapshot.Fixture(State(null, null, "")));
                for (var l = 0; l < Locales.Length; l++)
                {
                    Select(Locales[l]);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        panel.Fit(Screens[s].x, Screens[s].y, Safes[s]);
                        panel.PaintForTests();
                        for (var i = 0; i < MapCities.All.Length; i++)
                        {
                            var id = MapCities.All[i].Id;
                            var where = Locales[l] + " " + Screens[s] + " #" + s + " " + id;
                            var label = panel.RowTypical(id);
                            var pair = table[id];
                            Assert.IsTrue(label.gameObject.activeSelf, where + " shown");
                            Assert.AreEqual(MapDispatchCard.Resolve(OpsContent.CargoKey(pair[0])) + "\n" + MapDispatchCard.Resolve(OpsContent.CargoKey(pair[1])), label.text, where);
                            Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, where + " fits its place");
                            var row = MapCityPanelFeedbackTests.WorldRect(panel.Row(id));
                            var names = MapCityPanelFeedbackTests.WorldRect(label.rectTransform);
                            var city = panel.RowName(id);
                            var cityEnd = MapCityPanelFeedbackTests.WorldRect(city.rectTransform).xMin + MapTextFit.Width(city, city.text) * city.rectTransform.lossyScale.x;
                            Assert.GreaterOrEqual(names.xMin, cityEnd, where + " never over the city's name");
                            Assert.LessOrEqual(names.xMax, row.xMax, where + " inside the row");
                            Assert.LessOrEqual(names.yMax, row.yMax, where + " inside the row");
                            Assert.GreaterOrEqual(names.yMin, row.yMin, where + " inside the row");
                            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 0.5f, where + " as tall as its two lines");
                        }
                    }
                }
            });
        }

        /// <summary>The list's last row is cut below its name on a short screen: its cargo waits until both lines are whole.</summary>
        [Test]
        public void Headquarters_ACutRowNeverShowsHalfItsCargo()
        {
            InHeadquarters((shell, panel) =>
            {
                MapCityStore.Override(MapCitySnapshot.Fixture(State(null, null, "")));
                panel.PaintForTests();
                var view = MapCityPanelFeedbackTests.WorldRect(panel.List.viewport);
                var cut = 0;
                for (var i = 0; i < MapCities.All.Length; i++)
                {
                    var id = panel.ShownCityId(i);
                    var label = panel.RowTypical(id);
                    var line = MapCityPanelFeedbackTests.WorldRect(label.rectTransform);
                    if (line.yMax < view.yMin)
                        break;
                    if (line.yMin < view.yMin - 1f)
                    {
                        cut++;
                        Assert.IsFalse(label.enabled, id + " cut: not drawn");
                    }
                    else
                    {
                        Assert.IsTrue(label.enabled, id + " whole: drawn");
                    }
                }

                Assert.AreEqual(1, cut, "the short phone's last row is cut under its name");
            });
        }

        [Test]
        public void Headquarters_WithoutTheBackendsCargo_ShowsTheNameAlone()
        {
            InHeadquarters((shell, panel) =>
            {
                MapCityStore.Override(MapCitySnapshot.Fixture(State("", "", "")));
                panel.PaintForTests();
                Assert.IsFalse(panel.RowTypical("tr-33-mersin").gameObject.activeSelf);

                MapCityStore.Override(MapCitySnapshot.Fixture(State("lc_cargo_dry_food_v1", "lc_cargo_dairy_v1", "")));
                panel.PaintForTests();
                Assert.IsTrue(panel.RowTypical("tr-33-mersin").gameObject.activeSelf);
                Assert.AreEqual("Dry food\nDairy", panel.RowTypical("tr-33-mersin").text, "the read arrived while the screen is open");
                Assert.IsFalse(panel.RowTypical("tr-33-mersin").raycastTarget, "the row stays one button");
            });
        }

        // ----- Fixtures -----

        static void Select(string code)
        {
            Assert.IsTrue(LocaleService.TrySelect(code), code);
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
        }

        static bool Names(MapCitySnapshot cities, string cityId, out string dry, out string cold)
        {
            return MapCargoCopy.TryTypical(cities, cityId, MapDispatchCard.Resolve, out dry, out cold);
        }

        static ClientCityTerms Parse(object typical)
        {
            var row = new Dictionary<string, object>
            {
                { "cityId", "tr-33-mersin" }, { "open", false }, { "ring", 2L }, { "price", "1240000" }, { "requiredLevel", 4L },
                { "freeNeighbour", false }, { "firstDeliveryBonus", "310000" }, { "firstDeliveryBonusPaid", false }
            };
            if (typical != null)
                row["typicalCargoIds"] = typical;
            var raw = new Dictionary<string, object>
            {
                { "headquartersCityId", null }, { "rulesVersion", "city_unlock_v1" }, { "currency", "LGC" }, { "scale", 2L },
                { "cities", new List<object> { row } }
            };
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out var state), "the read stays valid");
            Assert.IsTrue(state.TryGet("tr-33-mersin", out var terms));
            return terms;
        }

        /// <summary>
        /// The backend's own table (backend/functions/src/cityCargo.ts), read here so the test checks the cities as
        /// they are; the game itself never has it.
        /// </summary>
        static Dictionary<string, string[]> BackendTable()
        {
            var source = File.ReadAllText(Path.Combine(Application.dataPath, "../backend/functions/src/cityCargo.ts"));
            var ids = new Dictionary<string, string>();
            foreach (Match match in Regex.Matches(source, "([A-Z_]+) = \"(lc_cargo_[a-z_]+_v1)\""))
                ids[match.Groups[1].Value] = match.Groups[2].Value;
            var table = new Dictionary<string, string[]>();
            foreach (Match match in Regex.Matches(source, "\\[\"(tr-[0-9]{2}-[a-z]+)\", ([A-Z_]+), ([A-Z_]+)\\]"))
                table[match.Groups[1].Value] = new[] { ids[match.Groups[2].Value], ids[match.Groups[3].Value] };
            Assert.AreEqual(MapCities.All.Length, table.Count, "the backend's table has every city");
            return table;
        }

        /// <summary>All 81 cities, Ankara open and the others locked; every city with the given cargo, or the backend's for null.</summary>
        static ClientCityState State(string dry, string cold, string headquarters)
        {
            var table = dry == null ? BackendTable() : null;
            var cities = new ClientCityTerms[MapCities.All.Length];
            for (var i = 0; i < cities.Length; i++)
            {
                var id = MapCities.All[i].Id;
                var d = table != null ? table[id][0] : dry;
                var c = table != null ? table[id][1] : cold;
                cities[i] = id == "tr-06-ankara"
                    ? new ClientCityTerms(id, true, 0, "", 0, false, "", false, d, c)
                    : new ClientCityTerms(id, false, 2, "1240000", 4, false, "310000", false, d, c);
            }

            return new ClientCityState(headquarters, "city_unlock_v1", "LGC", 2, cities);
        }

        static MapCityPanel Open(MapCommandShell shell, Canvas canvas, int s, string cityId)
        {
            shell.CloseContext();
            canvas.scaleFactor = MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y);
            shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
            shell.ShowCity(cityId);
            Assert.IsNotNull(shell.CityPanel, cityId);
            return shell.CityPanel;
        }

        static void InHeadquarters(System.Action<MapCommandShell, MapHeadquartersPanel> body)
        {
            var root = new GameObject("HqRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            try
            {
                var shell = root.GetComponent<MapCommandShell>();
                shell.Apply(Screens[0].x, Screens[0].y, Safes[0]);
                var panel = MapHeadquartersPanel.Open(shell.transform);
                panel.Fit(Screens[0].x, Screens[0].y, Safes[0]);
                body(shell, panel);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void InMapScene(System.Action<MapCommandShell, Canvas> body)
        {
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                Assert.IsNotNull(canvas, "the shell's canvas");
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                body(shell, canvas);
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
