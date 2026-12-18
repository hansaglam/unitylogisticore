using System.Collections;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// FB12, owner's Unity test at 5e48160 (emulator sign-in, 1920×1080), ui items 3 and 4.
    /// 3: the city panel cut "Plate 06 · Central Ana…" and "Your warehouse is…" with "…" and clipped the top of the
    /// plate row. The older city panel tests stayed green because they asserted the old design ("plate is one line",
    /// "warehouse is one short line"), counted an ellipsised line as fitting, used demo data whose copy happened to fit,
    /// and never compared a label's height with the height of its drawn text or the viewport's top edge.
    /// These tests use the real scene, the emulator DTO through the client's parser, the first frame after a tap
    /// (no refit, no LateUpdate, no scroll), en/tr/de, 844×390 and 1920×1080.
    /// 4: the backend's FB12 cargo ids and kg quantities read as the cargo's name and a weight everywhere.
    /// </summary>
    public sealed class Fb12CityPanelAndCargoTests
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

        /// <summary>Ankara (Central Anatolia, the owner's case), Gaziantep (Southeastern Anatolia), Erzurum (Eastern Anatolia).</summary>
        static readonly string[] Cities = { "tr-06-ankara", "tr-27-gaziantep", "tr-25-erzurum" };

        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapWarehouseStore.ClearOverride();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapWarehouseStore.ClearOverride();
            LocaleService.TrySelect(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        /// <summary>
        /// fb15 (owner run at 6312d80): the panels drew no cards and "Warehouse status isn't loaded" because a page read
        /// through ClientStoreBridge is a trusted snapshot, which MapJobsStore/MapWarehouseStore.Override ignore without a
        /// word. The fixture now marks its pages as fixtures and checks they are on the map; this runs without the engine.
        /// </summary>
        [Test]
        public void Fixture_PutsTheEmulatorPagesOnTheMap_AnkaraAndKayseri()
        {
            MapJobsStore.Override(Fb12OfferFixture.AnkaraOffers());
            MapWarehouseStore.Override(Fb12OfferFixture.AnkaraWarehouse());
            Assert.IsFalse(MapJobsStore.HasOverride, "a page read like the emulator's is trusted, never an override");
            Assert.IsFalse(MapWarehouseStore.HasOverride, "the same for the warehouse");

            Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
            Fb12OfferFixture.ShowAnkaraWarehouse();
            Assert.AreEqual(5, MapCityPanelModel.Offers(MapDispatch.Jobs, Fb12OfferFixture.Origin).Count, "five offers leave Ankara");
            Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, Fb12OfferFixture.Origin));
            Assert.AreEqual(MapCityWarehouse.None, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, Fb12OfferFixture.TwoOfferOrigin));

            Fb12OfferFixture.Show(Fb12OfferFixture.TwoOffers());
            Assert.AreEqual(2, MapCityPanelModel.Offers(MapDispatch.Jobs, Fb12OfferFixture.TwoOfferOrigin).Count, "two offers leave Kayseri");
            Fb12OfferFixture.Show(Fb12OfferFixture.LongDestinations(true));
            Assert.AreEqual(2, MapCityPanelModel.Offers(MapDispatch.Jobs, Fb12OfferFixture.Origin).Count);
        }

        [Test]
        public void CityPanel_FirstFrameWithEmulatorOffers_NoLineEndsWithEllipsisOrIsCut_844And1920_EnTrDe()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                Fb12OfferFixture.ShowAnkaraWarehouse();
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        shell.CloseContext();
                        Fb12CityPanelAndCargoTests.PinScale(shell, Screens[s].x, Screens[s].y);
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        foreach (var cityId in Cities)
                        {
                            var where = locale + " " + Screens[s].x + "x" + Screens[s].y + " " + cityId;
                            // The first frame after the tap: what ShowCity lays out, before any LateUpdate refit.
                            shell.ShowCity(cityId);
                            var panel = shell.CityPanel;
                            Assert.IsTrue(panel.gameObject.activeInHierarchy, where);
                            AssertPlateAndRegionWhole(panel, cityId, locale, where);
                            AssertWarehouseWhole(panel, cityId, locale, where);
                            AssertNoLabelCut(panel, where);
                            if (cityId == Fb12OfferFixture.Origin)
                            {
                                Assert.AreEqual(4, panel.OfferRowCount, where + " four cards from the emulator offers");
                                StringAssert.DoesNotContain("…", panel.MoreText, where + " more line");
                                Assert.IsTrue(panel.BonusFromBackend, where + " the backend's bonus share");
                            }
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

        [Test]
        public void CityPanel_ANewCityOpensAtTheTopNotAtTheLastCitysScroll_844x390()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                Fb12OfferFixture.ShowAnkaraWarehouse();
                shell.CloseContext();
                Fb12CityPanelAndCargoTests.PinScale(shell, Screens[0].x, Screens[0].y);
                shell.Apply(Screens[0].x, Screens[0].y, Safes[0]);
                shell.ShowCity(Fb12OfferFixture.Origin);
                var panel = shell.CityPanel;
                var content = Content(panel);
                Assert.Greater(content.rect.height, panel.Viewport.rect.height + 40f,
                    "precondition: at 844x390 Ankara's panel scrolls (four cards, bonus line)");

                // The player scrolled down to the cards, then taps another city on the map.
                content.anchoredPosition = new Vector2(0f, 60f);
                shell.ShowCity("tr-27-gaziantep");
                Assert.AreEqual(0f, content.anchoredPosition.y, 0.01f, "the new city's panel opens at its top");
                AssertNoLabelCut(panel, "gaziantep after a scrolled Ankara");

                content.anchoredPosition = new Vector2(0f, 60f);
                shell.ShowCity(Fb12OfferFixture.Origin);
                Assert.AreEqual(0f, content.anchoredPosition.y, 0.01f, "and back to Ankara at its top");
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void CargoKeys_ExistInEnglishTurkishAndGermanWithTheAgreedNames()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            foreach (var cargo in Fb12OfferFixture.Cargo)
            {
                var key = OpsContent.CargoKey(cargo[0]);
                Assert.AreEqual("ops.jobs.cargo." + cargo[0], key, cargo[0]);
                CollectionAssert.Contains(OpsContent.Keys, key);
                Assert.AreEqual(cargo[1], Value(collection, LocaleCodes.English, key), key + " en");
                Assert.AreEqual(cargo[2], Value(collection, LocaleCodes.Turkish, key), key + " tr");
                Assert.AreEqual(cargo[3], Value(collection, LocaleCodes.German, key), key + " de");
            }

            Assert.AreEqual(OpsContent.JobsCargoGeneralFreight, OpsContent.CargoKey("lc_dev_general_freight_v1"), "the old id stays");
            Assert.AreEqual("", OpsContent.CargoKey("lc_cargo_plutonium_v1"));
            Assert.AreEqual(OpsContent.JobsCargoUnknown, MapCargoCopy.NameKey("lc_cargo_plutonium_v1"));
        }

        [Test]
        public void Weight_KgFromTheBackendReadsInTonnesFrom1000Kg_EnTrDe()
        {
            var en = LocalizedFormatting.CultureForLocale(LocaleCodes.English);
            var tr = LocalizedFormatting.CultureForLocale(LocaleCodes.Turkish);
            var de = LocalizedFormatting.CultureForLocale(LocaleCodes.German);
            Assert.IsTrue(MapCargoCopy.TryWeight("14500", "kg", en, out var text));
            Assert.AreEqual("14.5 t", text);
            Assert.IsTrue(MapCargoCopy.TryWeight("14500", "kg", tr, out text));
            Assert.AreEqual("14,5 t", text);
            Assert.IsTrue(MapCargoCopy.TryWeight("14500", "kg", de, out text));
            Assert.AreEqual("14,5 t", text);
            Assert.IsTrue(MapCargoCopy.TryWeight("22000", "kg", tr, out text));
            Assert.AreEqual("22 t", text);
            Assert.IsTrue(MapCargoCopy.TryWeight("850", "kg", en, out text));
            Assert.AreEqual("850 kg", text);
            Assert.IsFalse(MapCargoCopy.TryWeight("14.5", "kg", en, out _), "a backend quantity is a whole number of kg");
            Assert.IsFalse(MapCargoCopy.TryWeight("-1", "kg", en, out _));
            Assert.IsFalse(MapCargoCopy.TryWeight("12", "t", en, out _), "only kg is read as a weight");
        }

        [Test]
        public void Contracts_RowAndDetailShowTheBackendCargoNameAndWeight_EveryIdEnTrDe()
        {
            MapSceneSetup.EnsureLocalization();
            _root = new GameObject("Fb12JobsRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1280f, 720f);
            var view = MapJobsView.Attach((RectTransform)_root.transform);
            string[] weights = { "14.5 t", "14,5 t", "14,5 t" };
            for (var l = 0; l < Locales.Length; l++)
            {
                Assert.IsTrue(LocaleService.TrySelect(Locales[l]), Locales[l]);
                for (var c = 0; c <= Fb12OfferFixture.Cargo.Length; c++)
                {
                    var known = c < Fb12OfferFixture.Cargo.Length;
                    var id = known ? Fb12OfferFixture.Cargo[c][0] : "lc_cargo_plutonium_v1";
                    var name = known ? Fb12OfferFixture.Cargo[c][1 + l] : Copy(OpsContent.JobsCargoUnknown, l);
                    var cold = known && (id.Contains("frozen") || id.Contains("dairy") || id.Contains("fresh") || id.Contains("pharma"));
                    var where = Locales[l] + " " + id;
                    Fb12OfferFixture.Show(Fb12OfferFixture.OneOffer("c-fb12-" + c, id, "14500", cold));
                    view.Place(8f, 48f, 16f, 22f, 44f, 1f, true);
                    view.Select("c-fb12-" + c);
                    view.Refresh();

                    var detail = view.DetailBody;
                    StringAssert.Contains(name + " · " + weights[l], detail, where + " detail");
                    StringAssert.DoesNotContain(id, detail, where);
                    StringAssert.DoesNotContain("ops.jobs", detail, where);
                    StringAssert.DoesNotContain("14,500", detail, where + " no raw kg");
                    StringAssert.DoesNotContain("14.500", detail, where + " no raw kg");

                    var meta = view.RowMetaText(0);
                    var full = (cold ? Copy(OpsContent.ColdChain, l) + " · " : "") + name + " · " + weights[l];
                    if (meta.EndsWith("…"))
                        StringAssert.StartsWith(meta.TrimEnd('…').TrimEnd(), full, where + " row (cut at the end only)");
                    else
                        Assert.AreEqual(full, meta, where + " row");
                }
            }
        }

        [UnityTest]
        public IEnumerator FacilityShipmentCard_ShowsTheBackendCargoNameAndWeight_EnTrDe()
        {
            MapSceneSetup.EnsureLocalization();
            var snapshot = Fb12OfferFixture.OneOffer("c-fb12-facility", "lc_cargo_frozen_food_v1", "14500", true, "accepted");
            var source = new FacilityContractShipmentSource(() => snapshot, new FakeFacilityContract());
            Assert.IsTrue(source.TryNextBackendShipment(out var shipment), "an accepted emulator contract docks");
            Assert.IsTrue(shipment.AmountInKilograms, "the backend's quantity is kg");
            Assert.AreEqual(14500, shipment.CargoUnits);
            var hud = FacilityHudAdapter.ToHud(shipment);
            Assert.AreEqual("ops.jobs.cargo.lc_cargo_frozen_food_v1", hud.CargoKey);
            Assert.IsTrue(hud.AmountInKilograms);

            var demo = FacilityHudAdapter.ToHud(new FakeFacilityContract().Next());
            Assert.IsFalse(demo.AmountInKilograms, "demo shipments keep their units");

            var scene = TestScenes.NewAdditive();
            try
            {
                var shell = FacilityShell.Ensure(scene);
                shell.BuildIfNeeded();
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                var fixedSource = new FixedSource { Shipment = hud };
                shell.Hud.Bind(fixedSource, null);
                shell.Hud.Tick(0.1f);
                // The Ops table may load a few editor frames late (as in FacilityHudTests).
                for (var frame = 0; frame < 300 && shell.Hud.RowLabelText(0).Length == 0; frame++)
                {
                    if (LocaleService.IsReady)
                        LocaleService.TrySelect(LocaleCodes.English);
                    shell.Hud.Refresh();
                    // Visual identity step 7: the card is one summary row; its detail rows show once it is opened.
                    shell.Hud.SetShipmentExpanded(true);
                    if (shell.Hud.RowLabelText(0).Length == 0)
                        yield return null;
                }

                Assert.IsTrue(shell.Hud.HasShipmentShown, "the docked truck's shipment is on the card");
                string[] names = { "Frozen food", "Dondurulmuş gıda", "Tiefkühlkost" };
                string[] weights = { "14.5 t", "14,5 t", "14,5 t" };
                for (var l = 0; l < Locales.Length; l++)
                {
                    Assert.IsTrue(LocaleService.TrySelect(Locales[l]), Locales[l]);
                    // fb15: Edit mode runs no OnEnable, so the HUD does not hear the locale change and Refresh kept the
                    // English copy ("Frozen food · Cold cargo" in tr). As in FacilityHudTests, Apply marks its copy dirty
                    // until the new language's Ops table is in (a few editor frames at most).
                    var title = Copy(OpsContent.FacilityShipmentTitle, l);
                    for (var frame = 0; frame < 300 && shell.Hud.CardTitleText != title; frame++)
                    {
                        shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                        shell.Hud.Refresh();
                        if (shell.Hud.CardTitleText != title)
                            yield return null;
                    }

                    Assert.AreEqual(title, shell.Hud.CardTitleText, Locales[l] + " the card is in this language");
                    Assert.IsTrue(shell.Hud.RowLabelText(0).Length > 0, "the Ops table did not load");
                    StringAssert.StartsWith(names[l], shell.Hud.RowValueText(1), Locales[l] + " cargo");
                    Assert.AreEqual(weights[l], shell.Hud.RowValueText(3), Locales[l] + " weight, not 14,500 units");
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
        /// The canvas at the screen's own scale. Legacy text is measured with the canvas's real scale, so without this
        /// a layout test follows the size of the editor's Game view (found 16 Dec): the same code was green at one
        /// Game view size and red at another.
        /// </summary>
        internal static void PinScale(MapCommandShell shell, float width, float height)
        {
            var canvas = shell.GetComponentInParent<Canvas>();
            Assert.IsNotNull(canvas, "the shell's canvas");
            canvas.scaleFactor = MapHudLayout.CanvasScale(width, height);
        }

        static void AssertPlateAndRegionWhole(MapCityPanel panel, string cityId, string locale, string where)
        {
            Assert.IsTrue(MapCities.TryGet(cityId, out var city), cityId);
            var region = Copy(MapDispatchCopy.RegionKey(city.Region), LocaleIndex(locale));
            // Step 5 (owner, 16 Dec): the plate and the region are two badges on the header's one line, beside the
            // city's name. A badge is whole or not there (on a narrow panel the region makes room first); neither is
            // ever cut or wrapped.
            var shown = panel.PlateText;
            StringAssert.DoesNotContain("…", shown, where + " badges");
            StringAssert.DoesNotContain("\n", shown, where + " the badges are on one line");
            Assert.AreEqual(city.Plate, panel.PlateLabel.gameObject.activeInHierarchy ? panel.PlateLabel.text : "", where + " the plate badge");
            if (panel.RegionLabel.gameObject.activeInHierarchy)
            {
                Assert.AreEqual(region, panel.RegionLabel.text, where + " the whole region");
                Assert.LessOrEqual(MapTextFit.Width(panel.RegionLabel, region), panel.RegionLabel.rectTransform.rect.width + 0.5f, where + " the region fits its badge");
                var plate = MapCityPanelFeedbackTests.WorldRect(panel.PlateLabel.rectTransform);
                var badge = MapCityPanelFeedbackTests.WorldRect(panel.RegionLabel.rectTransform);
                Assert.AreEqual(plate.center.y, badge.center.y, 0.5f, where + " plate and region on one line");
                Assert.GreaterOrEqual(badge.xMin, plate.xMax - 0.01f, where + " the region after the plate");
            }
        }

        internal static void AssertWarehouseWhole(MapCityPanel panel, string cityId, string locale, string where)
        {
            var owned = cityId == Fb12OfferFixture.Origin;
            // Step 5 (owner, 16 Dec): the warehouse row is one line at every size: "Your warehouse" ("Deponuz") with
            // its ramps, bonus badge and fleet totals in the warehouse city, one quiet line elsewhere.
            var key = owned ? OpsContent.CityWarehouseOwn : OpsContent.CityWarehouseNo;
            Assert.AreEqual(Copy(key, LocaleIndex(locale)), panel.WarehouseText, where + " the whole warehouse line");
            StringAssert.DoesNotContain("\n", panel.WarehouseText, where + " the warehouse row is one line");
            Assert.LessOrEqual(MapTextFit.Width(panel.WarehouseLabel, panel.WarehouseText), panel.WarehouseLabel.rectTransform.rect.width + 0.5f, where + " the warehouse line fits its room");
        }

        /// <summary>
        /// Every shown label of the panel: no "…", every word whole, the label as tall as the text it draws (the top
        /// of a line is never cut), and in step 5's order from the top at scroll 0: the header's badges over the
        /// banner, the warehouse row under it, then the list's own lines; all seen whole without scrolling.
        /// </summary>
        internal static void AssertNoLabelCut(MapCityPanel panel, string where)
        {
            var list = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
            var image = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect);
            Assert.AreEqual(0f, Content(panel).anchoredPosition.y, 0.01f, where + " opens at the top");
            Text[] labels = { panel.PlateLabel, panel.RegionLabel, panel.WarehouseLabel, panel.BonusLabel, panel.OffersTitleLabel, panel.EmptyLabel };
            var rowBottom = image.yMin;
            for (var i = 0; i < labels.Length; i++)
            {
                var label = labels[i];
                if (label == null || !label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text))
                    continue;
                var name = where + " " + label.name + " \"" + label.text + "\"";
                StringAssert.DoesNotContain("…", label.text, name);
                Assert.IsTrue(MapTextFit.WordsFit(label), name + " breaks inside a word");
                AssertTall(label, name);
                var rect = MapCityPanelFeedbackTests.WorldRect(label.rectTransform);
                Assert.GreaterOrEqual(rect.yMin, list.yMin - 0.01f, name + " seen whole without scrolling");
                if (i < 2)
                {
                    Assert.GreaterOrEqual(rect.yMin, image.yMax - 0.01f, name + " on the header line, over the banner");
                }
                else if (i < 4)
                {
                    Assert.LessOrEqual(rect.yMax, image.yMin + 0.01f, name + " under the banner");
                    rowBottom = Mathf.Min(rowBottom, rect.yMin);
                }
                else
                {
                    Assert.LessOrEqual(rect.yMax, rowBottom + 0.01f, name + " under the warehouse row");
                    Assert.LessOrEqual(rect.yMax, list.yMax + 0.01f, name + " inside the list");
                }
            }

            for (var i = 0; i < panel.OfferRowCount; i++)
            {
                AssertTall(panel.OfferTitleLabel(i), where + " card title " + i);
                AssertTall(panel.OfferMetaLabel(i), where + " card meta " + i);
                // Step 5: line 2 is cargo · weight. The weight is never cut; only a cargo name too long for a narrow
                // card may end with "…" before it. The reward and the duration have their own labels, always whole.
                StringAssert.DoesNotEndWith("…", panel.OfferMeta(i), where + " card meta " + i + " ends with the whole weight");
                StringAssert.DoesNotContain("…", panel.OfferRewardLabel(i).text, where + " card reward " + i);
                StringAssert.DoesNotContain("…", panel.OfferDurationLabel(i).text, where + " card duration " + i);
                AssertTall(panel.OfferRewardLabel(i), where + " card reward " + i);
                AssertTall(panel.OfferDurationLabel(i), where + " card duration " + i);
            }
        }

        static void AssertTall(Text label, string name)
        {
            if (label == null || !label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text))
                return;
            var needed = MapCityPanel.TextHeight(label);
            Assert.GreaterOrEqual(label.rectTransform.rect.height + 0.5f, needed,
                name + ": rect " + label.rectTransform.rect.height + " is shorter than its text " + needed + " at size " + label.fontSize);
        }

        static RectTransform Content(MapCityPanel panel)
        {
            Assert.Greater(panel.Viewport.childCount, 0);
            return (RectTransform)panel.Viewport.GetChild(0);
        }

        internal static int LocaleIndex(string locale)
        {
            return locale == LocaleCodes.Turkish ? 1 : locale == LocaleCodes.German ? 2 : 0;
        }

        internal static string Copy(string key, int locale)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key == key)
                    return locale == 1 ? line.Turkish : locale == 2 ? line.German : line.English;
            }

            Assert.Fail(key);
            return "";
        }

        internal static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != code)
                    continue;
                var entry = table.GetEntry(key);
                return entry != null ? entry.Value : null;
            }

            return null;
        }

        sealed class FixedSource : IFacilityHudSource
        {
            public FacilityHudShipment Shipment;

            public FacilityHudDockState DockState => FacilityHudDockState.Docked;
            public float LoadProgress => 0.5f;
            public Transform Truck => null;
            public bool IsDemo => false;

            public bool TryGetShipment(out FacilityHudShipment shipment)
            {
                shipment = Shipment;
                return !Shipment.IsEmpty;
            }
        }
    }
}
