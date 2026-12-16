using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// fb14 (owner Unity test at 89a0863, 844×390, Turkish). Item 1: on a phone the top bar's "+" (Altın), bell and
    /// gear drew about 9 pt glyphs (their size was clamped in canvas units, canvas scale about 0.4); each control must
    /// be a touch target of at least 44 × 44 pt (the hit rect), show a readable glyph, overlap nothing and sit inside
    /// the safe area, on the map header and on the shared top bar off the map. Item 4: on a phone the city panel's
    /// image area took so much height that one job card fitted; at least two cards must be whole without scrolling on
    /// the first frame, the city's drawing still square and recognisable. The real scenes, the first layout after the
    /// tap (no LateUpdate refit), en/tr/de, 844×390 and 932×430. 1920×1080 is pinned unchanged for the city panel.
    /// Visual identity step 4 (16 Dec): the top bar became separate glass chips. What is shown and takes a touch (the
    /// region chip and the gear) is still a 44 × 44 pt target with a readable glyph inside the safe area; the gold
    /// "+" and the bell are hidden in v2.0, and 1920×1080 follows the same point sizes as a phone.
    /// </summary>
    public sealed class Fb14PhoneTopBarAndCityPanelTests
    {
        static readonly Vector2[] Phones =
        {
            new Vector2(844f, 390f),
            new Vector2(844f, 390f),
            new Vector2(932f, 430f),
            new Vector2(932f, 430f)
        };

        // The Game view the owner tests in (no insets), then the phones' landscape safe areas.
        static readonly Rect[] PhoneSafes =
        {
            new Rect(0f, 0f, 844f, 390f),
            new Rect(47f, 21f, 750f, 369f),
            new Rect(0f, 0f, 932f, 430f),
            new Rect(59f, 21f, 814f, 409f)
        };

        static readonly string[] Locales = { LocaleCodes.Turkish, LocaleCodes.English, LocaleCodes.German };

        /// <summary>The smallest drawing side, in points, that still reads as the city's landmark.</summary>
        const float RecognisablePoints = 28f;

        /// <summary>
        /// The smallest glyph of a top-bar icon button on a phone, in points: the guide's icon-button size
        /// (20 pt, approved 16 Dec; they were about 9 pt before fb14).
        /// </summary>
        const float GlyphPoints = UiMetrics.IconNav;

        [SetUp]
        public void SetUp()
        {
            MapCompanyEconomyRead.ResetForTests();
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
            MapCompanyEconomyRead.ResetForTests();
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapWarehouseStore.ClearOverride();
            MapCityIcons.ResetForTests();
            MapCityBanners.ResetForTests();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        // ---- Item 1: the top bar on phones -------------------------------------------------------------------------

        [Test]
        public void TopBar_OnPhones_EveryControlIsA44PtTargetWithAReadableGlyph_NothingOverlaps_InsideTheSafeArea_MapAndCompany_EnTrDe()
        {
            // The longest balance the bar shows, so the clusters compete for the most room.
            MapCompanyStore.TryApplyTrusted(Economy("150100000"));
            InScene(AppNavigation.MapScenePath, scene =>
            {
                var shell = MapCommandShell.Attach(scene);
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Phones.Length; s++)
                    {
                        // The first layout for this screen: one Apply, nothing laid out again.
                        shell.Apply(Phones[s].x, Phones[s].y, PhoneSafes[s]);
                        var header = Find(shell.transform, "CommandHeader") as RectTransform;
                        AssertPhoneBar(header, "RegionChip", Phones[s], PhoneSafes[s], "map " + Where(locale, s));
                    }
                }
            });

            InScene(AppNavigation.CompanyScenePath, scene =>
            {
                var company = FindInScene<CompanyShell>(scene);
                company.BuildIfNeeded();
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Phones.Length; s++)
                    {
                        company.Apply(Phones[s].x, Phones[s].y, PhoneSafes[s]);
                        AssertPhoneBar(company.TopBar.Header, ShellTopBar.RegionChipName, Phones[s], PhoneSafes[s], "company " + Where(locale, s));
                    }
                }
            });
        }

        [Test]
        public void TopBar_ShortViewportRule_PhonesOnly()
        {
            Assert.IsTrue(MapTopHud.CompactBar(844f, 390f), "844×390");
            Assert.IsTrue(MapTopHud.CompactBar(932f, 430f), "932×430");
            Assert.IsTrue(MapTopHud.CompactBar(2868f, 1320f), "2868×1320 is a 3x phone (440 pt)");
            Assert.IsFalse(MapTopHud.CompactBar(1920f, 1080f), "1920×1080 keeps its bar");
            Assert.IsFalse(MapTopHud.CompactBar(1280f, 720f), "1280×720 keeps its bar");
            Assert.IsFalse(MapTopHud.CompactBar(2532f, 1170f), "2532×1170 keeps its bar");
        }

        /// <summary>
        /// 1920×1080 follows the guide (visual identity, 16 Dec): the same point sizes as a phone times the screen
        /// scale, on the map and off it. It no longer keeps the pre-fb14 desktop formulas.
        /// </summary>
        [Test]
        public void TopBar_1920x1080_UsesTheGuideSizes_MapAndCompany()
        {
            MapCompanyStore.TryApplyTrusted(Economy("1501000"));
            var screen = new Vector2(1920f, 1080f);
            var safe = new Rect(0f, 0f, 1920f, 1080f);
            InScene(AppNavigation.MapScenePath, scene =>
            {
                var shell = MapCommandShell.Attach(scene);
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    shell.Apply(screen.x, screen.y, safe);
                    AssertDesktopBar(Find(shell.transform, "CommandHeader") as RectTransform, "map " + locale);
                }
            });

            InScene(AppNavigation.CompanyScenePath, scene =>
            {
                var company = FindInScene<CompanyShell>(scene);
                company.BuildIfNeeded();
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    company.Apply(screen.x, screen.y, safe);
                    AssertDesktopBar(company.TopBar.Header, "company " + locale);
                }
            });
        }

        static void AssertPhoneBar(RectTransform header, string chipName, Vector2 screen, Rect safe, string where)
        {
            Assert.IsNotNull(header, where);
            var scale = MapHudLayout.CanvasScale(screen.x, screen.y);
            var point = MapCommandLayout.PointScale(screen.x, screen.y);
            var unit = UiScale.Unit(screen.y, scale);
            var headerRect = World(header);
            // World units per canvas unit, for sizes compared against world rects.
            var world = header.rect.height > 0.01f ? headerRect.height / header.rect.height : 1f;

            // v2.0 shows no control that does nothing when tapped: the gold "+" and the bell are built but hidden.
            foreach (var hidden in new[] { MapTopHud.GoldAddName, MapTopHud.NotificationsName })
            {
                var waiting = Find(header, hidden) as RectTransform;
                Assert.IsNotNull(waiting, where + " " + hidden);
                Assert.IsFalse(waiting.gameObject.activeInHierarchy, where + " " + hidden + " is not shown in v2.0");
            }

            var controls = new[]
            {
                Find(header, chipName) as RectTransform,
                Find(header, MapTopHud.SettingsName) as RectTransform
            };

            for (var i = 0; i < controls.Length; i++)
            {
                var control = controls[i];
                Assert.IsNotNull(control, where + " control " + i);
                var name = where + " " + control.name;
                Assert.IsTrue(control.gameObject.activeInHierarchy, name + " is shown");
                var button = control.GetComponent<Button>();
                Assert.IsNotNull(button, name + " is a button");
                Assert.IsTrue(button.interactable, name);
                var hit = control.GetComponent<Graphic>();
                Assert.IsNotNull(hit, name + " has a hit graphic");
                Assert.IsTrue(hit.raycastTarget, name + " the button itself takes the touch");

                // The hit rect, in points: at least one touch target each way (and 44 of the guide's points).
                var widthPt = control.rect.width * scale / point;
                var heightPt = control.rect.height * scale / point;
                Assert.GreaterOrEqual(widthPt, MapCommandLayout.MinTouchPixels - 0.5f, name + " hit width " + widthPt + " pt");
                Assert.GreaterOrEqual(heightPt, MapCommandLayout.MinTouchPixels - 0.5f, name + " hit height " + heightPt + " pt");
                Assert.GreaterOrEqual(control.rect.width, UiMetrics.MinTouch * unit - 0.5f, name + " hit width");
                Assert.GreaterOrEqual(control.rect.height, UiMetrics.MinTouch * unit - 0.5f, name + " hit height");

                // The face (what shows) is a 34 pt chip inside the header band. The touch area is 44 pt around
                // it, so it reaches at most 5 pt under the band, and it stays inside the safe area: under its
                // top, and across inside its sides.
                var face = control.Find(UiTopChips.FaceName) as RectTransform;
                Assert.IsNotNull(face, name + " face");
                Assert.AreEqual(UiMetrics.TopChipHeight * unit, face.rect.height, 0.6f, name + " 34 pt face");
                var faceRect = World(face);
                Assert.IsTrue(Inside(headerRect, faceRect), name + " face " + faceRect + " inside the bar " + headerRect);
                var rect = World(control);
                Assert.IsTrue(Inside(rect, faceRect), name + " face inside its hit rect");
                var reach = (UiMetrics.MinTouch - UiMetrics.TopChipHeight) * 0.5f * unit * world;
                Assert.GreaterOrEqual(rect.yMin, headerRect.yMin - reach - 0.5f, name + " " + rect + " reaches 5 pt under the bar " + headerRect + " at most");
                var hitTop = screen.y - (headerRect.yMax - rect.yMax) / world * scale;
                Assert.LessOrEqual(hitTop, safe.yMax + 0.5f, name + " top edge " + hitTop + " inside the safe area");
                var span = ScreenSpan(header, control, scale);
                Assert.GreaterOrEqual(span.x, safe.xMin - 0.5f, name + " left edge " + span.x + " inside the safe area");
                Assert.LessOrEqual(span.y, safe.xMax + 0.5f, name + " right edge " + span.y + " inside the safe area");

                if (i == 0)
                    continue;

                // The glyph: readable on a phone, inside its own button, square, not stretched.
                var glyph = control.Find("Glyph") as RectTransform;
                Assert.IsNotNull(glyph, name + " glyph");
                var glyphPt = glyph.rect.height * scale / point;
                Assert.GreaterOrEqual(glyphPt, GlyphPoints - 0.01f, name + " glyph " + glyphPt + " pt (was about 9 pt)");
                Assert.AreEqual(glyph.rect.width, glyph.rect.height, 0.01f, name + " square glyph");
                Assert.IsTrue(glyph.GetComponent<Image>().preserveAspect, name + " glyph never stretched");
                Assert.IsTrue(Inside(rect, World(glyph)), name + " glyph inside its hit rect");
                Assert.IsTrue(Inside(faceRect, World(glyph)), name + " glyph on its face");
            }

            // No two controls overlap.
            for (var a = 0; a < controls.Length; a++)
            {
                for (var b = a + 1; b < controls.Length; b++)
                    Assert.IsFalse(MapTopHud.Overlaps(controls[a], controls[b]), where + " " + controls[a].name + " / " + controls[b].name);
            }

            // Nor do their touch areas cover the brand or the value chips.
            var clusters = new[] { "Brand", "BrandCore", MapTopHud.LevelRootName, MapTopHud.BalanceRootName };
            for (var c = 0; c < clusters.Length; c++)
            {
                var cluster = Find(header, clusters[c]) as RectTransform;
                Assert.IsNotNull(cluster, where + " " + clusters[c]);
                for (var i = 0; i < controls.Length; i++)
                    Assert.IsFalse(MapTopHud.Overlaps(controls[i], cluster), where + " " + controls[i].name + " / " + clusters[c]);
            }

            var balance = Find(header, MapTopHud.BalanceRootName) as RectTransform;
            var level = Find(header, MapTopHud.LevelRootName) as RectTransform;
            Assert.IsTrue(balance.gameObject.activeInHierarchy, where + " the balance is shown");
            Assert.IsFalse(MapTopHud.Overlaps(level, balance), where + " level / balance");
            var amount = Find(balance, "Economy").GetComponent<Text>();
            Assert.GreaterOrEqual(amount.rectTransform.rect.width, amount.preferredWidth - 1f, where + " the whole balance");
            Assert.GreaterOrEqual(amount.fontSize * scale, UiType.MinPoints * UiScale.Screen(screen.y) - 0.6f, where + " the balance is 12 pt at least");
            StringAssert.DoesNotContain("…", amount.text, where);
        }

        static void AssertDesktopBar(RectTransform header, string where)
        {
            Assert.IsNotNull(header, where);
            // 1920×1080: canvas scale 1, no insets. The guide's points times the screen scale (height / 390).
            var unit = UiScale.Unit(1080f, MapHudLayout.CanvasScale(1920f, 1080f));
            var settings = Find(header, MapTopHud.SettingsName) as RectTransform;
            Assert.IsNotNull(settings, where);
            Assert.IsTrue(settings.gameObject.activeInHierarchy, where + " settings");
            Assert.AreEqual(UiMetrics.MinTouch * unit, settings.rect.width, 0.01f, where + " settings touch width");
            Assert.AreEqual(UiMetrics.MinTouch * unit, settings.rect.height, 0.01f, where + " settings touch height");
            var face = settings.Find(UiTopChips.FaceName) as RectTransform;
            Assert.IsNotNull(face, where + " settings face");
            Assert.AreEqual(UiMetrics.TopChipHeight * unit, face.rect.width, 0.01f, where + " settings face width");
            Assert.AreEqual(UiMetrics.TopChipHeight * unit, face.rect.height, 0.01f, where + " settings face height");
            var glyph = settings.Find("Glyph") as RectTransform;
            Assert.AreEqual(UiTopChips.ButtonGlyphPoints * unit, glyph.rect.width, 0.01f, where + " gear");
            Assert.AreEqual(UiTopChips.ButtonGlyphPoints * unit, glyph.rect.height, 0.01f, where + " gear");

            var wallet = Find(header, "BalanceIcon") as RectTransform;
            Assert.IsNotNull(wallet, where + " wallet");
            Assert.AreEqual(UiTopChips.GlyphPoints * unit, wallet.rect.width, 0.01f, where + " wallet");
            foreach (var name in new[] { MapTopHud.LevelRootName, MapTopHud.BalanceRootName })
            {
                var chip = Find(header, name) as RectTransform;
                Assert.IsNotNull(chip, where + " " + name);
                Assert.IsTrue(chip.gameObject.activeInHierarchy, where + " " + name);
                Assert.AreEqual(UiMetrics.TopChipHeight * unit, chip.rect.height, 0.01f, where + " " + name + " 34 pt");
            }

            // Built for later, not shown in v2.0.
            foreach (var name in new[] { MapTopHud.GoldRootName, MapTopHud.GoldAddName, MapTopHud.NotificationsName })
            {
                var waiting = Find(header, name) as RectTransform;
                Assert.IsNotNull(waiting, where + " " + name);
                Assert.IsFalse(waiting.gameObject.activeInHierarchy, where + " " + name + " is not shown in v2.0");
            }
        }

        // ---- Item 4: the city panel on phones ----------------------------------------------------------------------

        [Test]
        public void CityPanel_OnPhones_TheFirstTwoCardsAreWholeOnTheFirstFrame_TheDrawingStaysRecognisable_AnkaraAndKayseri_EnTrDe()
        {
            var pages = new[] { Fb12OfferFixture.AnkaraOffers(), Fb12OfferFixture.TwoOffers() };
            var origins = new[] { Fb12OfferFixture.Origin, Fb12OfferFixture.TwoOfferOrigin };
            var rows = new[] { MapCityPanel.MaxOfferRows, 2 };
            InMapScene(shell =>
            {
                for (var p = 0; p < pages.Length; p++)
                {
                    Fb12OfferFixture.Show(pages[p]);
                    foreach (var locale in Locales)
                    {
                        Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                        for (var s = 0; s < Phones.Length; s++)
                        {
                            var where = origins[p] + " " + Where(locale, s);
                            shell.CloseContext();
                            shell.Apply(Phones[s].x, Phones[s].y, PhoneSafes[s]);
                            // The first frame after the tap: what ShowCity lays out, before any LateUpdate refit.
                            shell.ShowCity(origins[p]);
                            var panel = shell.CityPanel;
                            Assert.IsTrue(panel.gameObject.activeInHierarchy, where);
                            Assert.AreEqual(rows[p], panel.OfferRowCount, where + " cards");
                            Assert.IsTrue(panel.CompactHead, where + " a short viewport gets the compact head");
                            Assert.IsFalse(panel.ImageIsPlaceholder, where + " the city's own drawing");

                            var viewport = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
                            Assert.AreEqual(0f, ((RectTransform)panel.Viewport.GetChild(0)).anchoredPosition.y, 0.01f, where + " opens at the top");
                            for (var i = 0; i < MapCityPanel.CompactWholeCards; i++)
                            {
                                var card = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(i));
                                Assert.LessOrEqual(card.yMax, viewport.yMax + 0.5f, where + " card " + i + " top " + card + " in " + viewport);
                                Assert.GreaterOrEqual(card.yMin, viewport.yMin - 0.5f,
                                    where + " card " + i + " is whole without scrolling: " + card + " in " + viewport + " (head " + panel.Head + ")");
                            }

                            AssertCompactImage(shell, panel, Phones[s], where);
                            AssertSmallTitleOnlyWhenItFits(panel, Phones[s], where);
                            Fb12CityPanelAndCargoTests.AssertWarehouseWhole(panel, origins[p], locale, where);
                            Fb12CityPanelAndCargoTests.AssertNoLabelCut(panel, where);
                        }
                    }
                }
            });
        }

        [Test]
        public void CityPanel_ShortViewportRule_PhonesOnly()
        {
            // 44 pt in canvas units at each screen, as the map shell hands it to the panel.
            var phone = MapCommandLayout.MinTouchPixels / MapHudLayout.CanvasScale(844f, 390f);
            var desk = MapCommandLayout.MinTouchPixels / MapHudLayout.CanvasScale(1920f, 1080f);
            Assert.IsTrue(MapCityPanel.CompactPanel(478f, phone), "844×390 with insets: about 190 pt");
            Assert.IsTrue(MapCityPanel.CompactPanel(531f, phone), "844×390: about 212 pt");
            Assert.IsFalse(MapCityPanel.CompactPanel(723f, desk), "1920×1080: about 720 pt");
            Assert.IsFalse(MapCityPanel.CompactPanel(0f, phone), "not laid out yet");
        }

        /// <summary>
        /// 1920×1080 is unchanged: the image area spans the panel on top, panel width × 0.42 high (held between the
        /// old font multiples), the drawing centred and square in it, plate · region under it, and the jobs title shown.
        /// </summary>
        [Test]
        public void CityPanel_1920x1080_KeepsTheFullWidthImageOnTop_EnTrDe()
        {
            var screen = new Vector2(1920f, 1080f);
            var safe = new Rect(0f, 0f, 1920f, 1080f);
            InMapScene(shell =>
            {
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    var where = locale + " 1920x1080";
                    shell.CloseContext();
                    shell.Apply(screen.x, screen.y, safe);
                    shell.ShowCity(Fb12OfferFixture.Origin);
                    var panel = shell.CityPanel;
                    var content = (RectTransform)panel.Viewport.GetChild(0);
                    var width = content.rect.width;
                    var font = ShellTopBar.HeaderMetrics(screen.x, screen.y, safe).CanvasFont;
                    var slot = panel.ImageRect;
                    Assert.AreEqual(0f, slot.anchorMin.x, 0.0001f, where + " the area spans the panel");
                    Assert.AreEqual(1f, slot.anchorMax.x, 0.0001f, where + " the area spans the panel");
                    Assert.AreEqual(width, slot.rect.width, 0.5f, where + " full width");
                    Assert.AreEqual(Mathf.Clamp(width * 0.42f, font * 3.6f, font * 6.5f), slot.rect.height, 0.01f, where + " width × 0.42");
                    Assert.AreEqual(0f, slot.anchoredPosition.y, 0.01f, where + " on top");
                    var drawing = panel.ImageIcon.rectTransform.rect;
                    Assert.AreEqual(slot.rect.height * 0.84f, drawing.height, 0.5f, where + " the drawing at the old size");
                    Assert.AreEqual(drawing.width, drawing.height, 0.01f, where + " square");
                    Assert.GreaterOrEqual(-panel.PlateLabel.rectTransform.anchoredPosition.y, slot.rect.height - 0.5f, where + " plate under the image");
                    Assert.AreEqual(0f, panel.PlateLabel.rectTransform.offsetMin.x, 0.01f, where + " plate from the panel's left edge");
                    Assert.IsTrue(panel.OffersTitleLabel.gameObject.activeInHierarchy, where + " the jobs title is shown");
                    Assert.IsNotEmpty(panel.OffersTitle, where);
                    Fb12CityPanelAndCargoTests.AssertNoLabelCut(panel, where);
                }
            });
        }

        /// <summary>The compact image: a square at the panel's left, the drawing centred, square, recognisable; the text at its right.</summary>
        static void AssertCompactImage(MapCommandShell shell, MapCityPanel panel, Vector2 screen, string where)
        {
            var scale = MapHudLayout.CanvasScale(screen.x, screen.y);
            var point = MapCommandLayout.PointScale(screen.x, screen.y);
            var slot = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect);
            var icon = MapCityPanelFeedbackTests.WorldRect(panel.ImageIcon.rectTransform);
            var viewport = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
            Assert.IsTrue(panel.IconVisible, where + " image shown");
            Assert.AreEqual(slot.width, slot.height, 0.5f, where + " square slot");
            Assert.AreEqual(viewport.xMin, slot.xMin, 0.5f, where + " at the panel's left");
            Assert.AreEqual(viewport.yMax, slot.yMax, 0.5f, where + " at the panel's top");
            Assert.AreEqual(icon.width, icon.height, 0.5f, where + " square drawing");
            Assert.AreEqual(slot.center.x, icon.center.x, 0.5f, where + " centred across");
            Assert.AreEqual(slot.center.y, icon.center.y, 0.5f, where + " centred down");
            Assert.IsTrue(slot.Contains(icon.min) && slot.Contains(icon.max), where + " inside the slot");
            Assert.IsTrue(panel.ImageIcon.preserveAspect, where + " never stretched");
            var side = panel.ImageIcon.rectTransform.rect.height * scale / point;
            Assert.GreaterOrEqual(side, RecognisablePoints, where + " the drawing is " + side + " pt");

            // The plate at the right of the square, starting at its top; nothing of the text covers the image.
            var plate = MapCityPanelFeedbackTests.WorldRect(panel.PlateLabel.rectTransform);
            Assert.GreaterOrEqual(plate.xMin, slot.xMax - 0.5f, where + " plate right of the image");
            Assert.LessOrEqual(plate.yMax, slot.yMax + 0.5f, where + " plate from the image's top");
            Assert.Greater(plate.yMax, slot.yMin, where + " plate beside the image");
            var warehouse = MapCityPanelFeedbackTests.WorldRect(panel.WarehouseLabel.rectTransform);
            Assert.IsFalse(warehouse.Overlaps(slot), where + " the warehouse line leaves the image alone");
            Assert.IsFalse(plate.Overlaps(slot), where + " plate leaves the image alone");

            // The cards follow the head (fb15: a small jobs title may stand between them, AssertSmallTitleOnlyWhenItFits).
            var card = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(0));
            Assert.LessOrEqual(card.yMax, Mathf.Min(slot.yMin, warehouse.yMin) + 0.5f, where + " the cards under the head");
            Assert.IsTrue(shell.CityNameLabel.enabled, where + " the city name stays above the panel");
        }

        /// <summary>
        /// fb15 (owner, 15 Dec): on a phone the jobs title ("Bu şehirden çıkan işler") comes back as a SMALL title when
        /// the first two cards stay whole with it (was fb14: never on a phone). Shown: small (the cards' readable floor,
        /// under the plate's size), whole on one line, between the head and the first card. Hidden: with this
        /// arrangement it really would push the second card out of view. The numbers go to the test output.
        /// </summary>
        static void AssertSmallTitleOnlyWhenItFits(MapCityPanel panel, Vector2 screen, string where)
        {
            var viewport = panel.Viewport.rect.height;
            var title = panel.OffersTitleLabel;
            TestContext.WriteLine(where + " head=" + panel.Head + " title=" + (panel.CompactTitled ? "shown" : "hidden")
                + " viewport=" + viewport.ToString("0.0") + " cards bottom=" + panel.CardsBottom.ToString("0.0")
                + " with the title=" + panel.TitledCardsBottom.ToString("0.0"));
            if (!panel.CompactTitled)
            {
                Assert.IsFalse(title.gameObject.activeInHierarchy, where + " the title is hidden");
                Assert.Greater(panel.TitledCardsBottom, viewport + 0.5f, where + " hidden only when it would push card 2 out of view");
                return;
            }

            Assert.IsTrue(title.gameObject.activeInHierarchy, where + " the small title is shown");
            Assert.IsNotEmpty(panel.OffersTitle, where);
            StringAssert.DoesNotContain("\n", panel.OffersTitle, where + " the title is one line");
            StringAssert.DoesNotContain("…", panel.OffersTitle, where + " the title is whole");
            Assert.AreEqual(panel.CardsBottom, panel.TitledCardsBottom, 0.01f, where);
            Assert.LessOrEqual(panel.CardsBottom, viewport + 0.5f, where + " the two cards stay whole with it");
            Assert.Less(title.fontSize, panel.PlateLabel.fontSize, where + " a small title");
            var points = title.fontSize * MapHudLayout.CanvasScale(screen.x, screen.y) / MapCommandLayout.PointScale(screen.x, screen.y);
            Assert.GreaterOrEqual(points, MapJobsLayout.MinReadablePoints - 0.5f, where + " still readable: " + points + " pt");
            var rect = MapCityPanelFeedbackTests.WorldRect(title.rectTransform);
            var warehouse = MapCityPanelFeedbackTests.WorldRect(panel.WarehouseLabel.rectTransform);
            var image = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect);
            var card = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(0));
            Assert.LessOrEqual(rect.yMax, Mathf.Min(warehouse.yMin, image.yMin) + 0.5f, where + " the title under the head");
            Assert.LessOrEqual(card.yMax, rect.yMin + 0.5f, where + " the first card under the title");
        }

        /// <summary>fb15 (owner, 15 Dec): the short warehouse lines of a phone, as agreed, in all three tables.</summary>
        [Test]
        public void CityPanel_ShortWarehouseCopy_IsInEnglishTurkishAndGerman()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = UnityEditor.Localization.LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            string[][] agreed =
            {
                new[] { OpsContent.CityWarehouseYesShort, "Your warehouse", "Deponuz var", "Dein Lager" },
                new[] { OpsContent.CityWarehouseNoShort, "No warehouse", "Deponuz yok", "Kein Lager" }
            };
            foreach (var line in agreed)
            {
                CollectionAssert.Contains(OpsContent.Keys, line[0]);
                Assert.AreEqual(line[1], Fb12CityPanelAndCargoTests.Value(collection, LocaleCodes.English, line[0]), line[0] + " en");
                Assert.AreEqual(line[2], Fb12CityPanelAndCargoTests.Value(collection, LocaleCodes.Turkish, line[0]), line[0] + " tr");
                Assert.AreEqual(line[3], Fb12CityPanelAndCargoTests.Value(collection, LocaleCodes.German, line[0]), line[0] + " de");
                for (var l = 0; l < 3; l++)
                    Assert.AreEqual(line[1 + l], Fb12CityPanelAndCargoTests.Copy(line[0], l), line[0] + " OpsContent " + l);
            }
        }

        static string Where(string locale, int s)
        {
            return locale + " " + Phones[s].x + "x" + Phones[s].y + (PhoneSafes[s].xMin > 0f ? " insets" : "");
        }

        static ClientEconomyState Economy(string balance)
        {
            return new ClientEconomyState(true, true, "co_test", balance, "LGC", 2, 120, 3, "cfg", "rules");
        }

        static void InMapScene(System.Action<MapCommandShell> body)
        {
            InScene(AppNavigation.MapScenePath, scene =>
            {
                var shell = MapCommandShell.Attach(scene);
                Fb12OfferFixture.ShowAnkaraWarehouse();
                body(shell);
            });
        }

        static void InScene(string path, System.Action<Scene> body)
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                body(scene);
            }
            finally
            {
                LocaleService.TrySelect(LocaleCodes.English);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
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

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static bool Inside(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin - 0.5f && inner.xMax <= outer.xMax + 0.5f
                && inner.yMin >= outer.yMin - 0.5f && inner.yMax <= outer.yMax + 0.5f;
        }

        /// <summary>The control's left and right edges in screen pixels (the bar starts at the screen's left edge).</summary>
        static Vector2 ScreenSpan(RectTransform header, RectTransform control, float scale)
        {
            var corners = new Vector3[4];
            control.GetWorldCorners(corners);
            var left = header.InverseTransformPoint(corners[0]).x - header.rect.xMin;
            var right = header.InverseTransformPoint(corners[2]).x - header.rect.xMin;
            return new Vector2(left * scale, right * scale);
        }
    }
}
