using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Visual identity step 5 (owner, 16 Dec), the city panel's list. As the list is scrolled up the banner folds
    /// softly into a thin strip (36 pt, fitted around its middle, never stretched, nothing drawn on it) and more
    /// jobs come into view; back at the top it is whole again. The list fades out just above the fixed "Go to job"
    /// button while there are jobs further down, so the card cut off there dissolves. While the warehouse read has
    /// not arrived there is no warehouse row at all and the banner takes the room; a banner drawn narrower than the
    /// panel sits centred in a thin glass frame, like a card.
    /// The real map scene with the canvas scale pinned to each screen, so the numbers do not follow the editor's
    /// Game view size.
    /// </summary>
    public sealed class CityPanelScrollTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(932f, 430f),
            new Vector2(1920f, 1080f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 844f, 390f),
            new Rect(59f, 21f, 814f, 409f),
            new Rect(0f, 0f, 1920f, 1080f)
        };

        [SetUp]
        public void SetUp()
        {
            Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Reset();
            LocaleService.TrySelect(LocaleCodes.English);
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
            MapJobsStore.ClearTrusted();
            MapWarehouseStore.ClearOverride();
            MapRoutePreview.Clear();
            MapCityIcons.ResetForTests();
            MapCityBanners.ResetForTests();
        }

        [Test]
        public void Scrolling_FoldsTheBannerToAStripAndShowsMoreJobs_TheTopBringsItBackWhole_ThreeScreens()
        {
            InMapScene((shell, canvas) =>
            {
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                Fb12OfferFixture.ShowAnkaraWarehouse();
                for (var s = 0; s < Screens.Length; s++)
                {
                    var where = Screens[s].x + "x" + Screens[s].y;
                    var panel = Open(shell, canvas, s, Fb12OfferFixture.Origin);
                    var unit = UiScale.Unit(Screens[s].y, MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y));
                    var gap = UiMetrics.GapCards * unit;
                    var body = ((RectTransform)panel.Viewport.GetChild(0)).rect.width;
                    Assert.AreEqual(MapCityPanel.MaxOfferRows, panel.OfferRowCount, where + " four cards");

                    // Open: the banner whole, the first two cards and the top of the third.
                    var open = panel.BannerOpenHeight;
                    var strip = panel.BannerStripHeight;
                    var fold = open - strip;
                    Assert.AreEqual(0f, panel.Scrolled, 0.01f, where + " opens at the top");
                    Assert.AreEqual(MapCityPanel.BannerStripPoints * unit, strip, 0.01f, where + " a 36 pt strip");
                    Assert.Greater(fold, UiMetrics.CardHeight * unit * 0.5f, where + " folding gives back room for the jobs");
                    Assert.GreaterOrEqual(panel.ScrollRange, fold - 0.01f, where + " the list scrolls past the fold");
                    AssertBannerWhole(panel, where + " open");
                    Fb14PhoneTopBarAndCityPanelTests.AssertOpenCards(panel, where + " open");
                    var seenOpen = WholeCards(panel);
                    Assert.AreEqual(MapCityPanel.OpenWholeCards, seenOpen, where + " two whole cards when it opens");
                    var listOpen = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
                    var goOpen = MapCityPanelFeedbackTests.WorldRect((RectTransform)panel.GoButton.transform);
                    var cardOpen = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(0));
                    var world = listOpen.width / panel.Viewport.rect.width;

                    // Half way: the banner is that much lower, the cards moved with the finger, the picture is not
                    // squeezed, and the warehouse row follows right under it.
                    panel.ScrollTo(fold * 0.5f);
                    Assert.AreEqual(open - fold * 0.5f, panel.BannerHeight, 0.01f, where + " half folded");
                    AssertNotStretched(panel, where + " half folded");
                    AssertDepotUnderBanner(panel, gap, where + " half folded");
                    var cardHalf = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(0));
                    Assert.AreEqual(fold * 0.5f * world, cardHalf.yMax - cardOpen.yMax, 0.5f, where + " the cards move with the finger");
                    AssertFixedParts(panel, listOpen, goOpen, where + " half folded");

                    // Folded: a strip as wide as the panel, fitted around the picture's middle, no frame left.
                    panel.ScrollTo(fold);
                    Assert.AreEqual(strip, panel.BannerHeight, 0.01f, where + " folded to the strip");
                    Assert.AreEqual(strip, panel.ImageRect.rect.height, 0.01f, where + " the strip");
                    Assert.AreEqual(body, panel.ImageRect.rect.width, 0.01f, where + " the strip is as wide as the panel");
                    AssertNotStretched(panel, where + " folded");
                    var uv = panel.BannerImage.uvRect;
                    Assert.Less(uv.height, 1f, where + " the strip shows a band of the picture");
                    Assert.AreEqual(0.5f, uv.center.y, 0.01f, where + " around its middle");
                    Assert.AreEqual(0, panel.BannerImage.transform.childCount, where + " nothing is drawn on the banner");
                    AssertDepotUnderBanner(panel, gap, where + " folded");
                    AssertFixedParts(panel, listOpen, goOpen, where + " folded");
                    var seenFolded = WholeCards(panel);
                    Assert.Greater(seenFolded, seenOpen, where + " more jobs in view: " + seenFolded + " after " + seenOpen);
                    Assert.GreaterOrEqual(seenFolded, 3, where + " at least three whole cards under the strip");

                    // To the end: the strip stays, the last card is whole and nothing fades any more.
                    panel.ScrollTo(panel.ScrollRange);
                    Assert.AreEqual(strip, panel.BannerHeight, 0.01f, where + " the strip stays to the end");
                    var last = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(panel.OfferRowCount - 1));
                    Assert.GreaterOrEqual(last.yMin, listOpen.yMin - 0.5f, where + " the last card is whole at the end");
                    Assert.AreEqual(0f, panel.ListFade, 0.01f, where + " no fade at the list's end");
                    AssertFixedParts(panel, listOpen, goOpen, where + " at the end");

                    // A drag reaches the panel through the scroll view's own event.
                    var scroll = panel.GetComponent<ScrollRect>();
                    Assert.IsNotNull(scroll, where + " the list is a scroll view");
                    Assert.AreSame(panel.Viewport, scroll.viewport, where);
                    scroll.content.anchoredPosition = new Vector2(0f, fold * 0.25f);
                    scroll.onValueChanged.Invoke(scroll.normalizedPosition);
                    Assert.AreEqual(open - fold * 0.25f, panel.BannerHeight, 0.01f, where + " the banner follows a drag");
                    Assert.IsTrue(panel.ImageRect.GetComponent<Image>().raycastTarget, where + " a drag that starts on the picture scrolls the list");

                    // Back at the top: whole again, exactly as it opened.
                    panel.ScrollTo(0f);
                    Assert.AreEqual(open, panel.BannerHeight, 0.01f, where + " whole again at the top");
                    AssertBannerWhole(panel, where + " back at the top");
                    var cardBack = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(0));
                    Assert.AreEqual(cardOpen.yMax, cardBack.yMax, 0.01f, where + " the cards are where they opened");
                    Assert.AreEqual(seenOpen, WholeCards(panel), where);

                    // A new city opens at the top with its banner whole, whatever the last one was scrolled to.
                    panel.ScrollTo(panel.ScrollRange);
                    shell.ShowCity("tr-27-gaziantep");
                    Assert.AreEqual(0f, shell.CityPanel.Scrolled, 0.01f, where + " a new city opens at the top");
                    Assert.AreEqual(shell.CityPanel.BannerOpenHeight, shell.CityPanel.BannerHeight, 0.01f, where + " with its banner whole");
                    AssertBannerWhole(shell.CityPanel, where + " the next city");
                }
            });
        }

        [Test]
        public void Scrolling_AllocatesNothing_844x390()
        {
            InMapScene((shell, canvas) =>
            {
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                Fb12OfferFixture.ShowAnkaraWarehouse();
                var panel = Open(shell, canvas, 0, Fb12OfferFixture.Origin);
                var range = panel.ScrollRange;
                Assert.Greater(range, 1f, "the list scrolls");
                // Once through first: the font atlas and the mask's lists are warm, as after the first drag on a phone.
                for (var i = 0; i <= 64; i++)
                    panel.ScrollTo(range * i / 64f);
                for (var i = 64; i >= 0; i--)
                    panel.ScrollTo(range * i / 64f);

                Assert.That(() =>
                {
                    for (var i = 0; i <= 64; i++)
                        panel.ScrollTo(range * i / 64f);
                    for (var i = 64; i >= 0; i--)
                        panel.ScrollTo(range * i / 64f);
                }, Is.Not.AllocatingGCMemory(), "scrolling the list lays nothing out again and allocates nothing");
                Assert.AreEqual(panel.BannerOpenHeight, panel.BannerHeight, 0.01f, "back at the top");
            });
        }

        [Test]
        public void List_FadesAboveTheGoButton_OnlyWhileThereAreJobsFurtherDown_ThreeScreens()
        {
            InMapScene((shell, canvas) =>
            {
                Fb12OfferFixture.ShowAnkaraWarehouse();
                for (var s = 0; s < Screens.Length; s++)
                {
                    var where = Screens[s].x + "x" + Screens[s].y;
                    var unit = UiScale.Unit(Screens[s].y, MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y));
                    var fade = MapCityPanel.ListFadePoints * unit;

                    // Four cards: the list scrolls, so it fades above the button.
                    Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                    var panel = Open(shell, canvas, s, Fb12OfferFixture.Origin);
                    Assert.GreaterOrEqual(MapCityPanel.ListFadePoints, 12f, "a 12 to 16 pt fade");
                    Assert.LessOrEqual(MapCityPanel.ListFadePoints, 16f, "a 12 to 16 pt fade");
                    Assert.Greater(panel.ScrollRange, fade, where + " the list scrolls");
                    Assert.AreEqual(fade, panel.ListFade, 0.01f, where + " fades when it opens");
                    var mask = panel.ListMask;
                    Assert.IsNotNull(mask, where + " the soft mask");
                    Assert.AreSame(panel.Viewport.gameObject, mask.gameObject, where + " on the list's window");
                    // A rect mask fades over half its softness, at both of its edges.
                    Assert.AreEqual(Mathf.RoundToInt(fade * 2f), mask.softness.y, where + " the fade's length");
                    Assert.AreEqual(0, mask.softness.x, where + " no fade at the sides");
                    Assert.LessOrEqual(mask.padding.w, -fade, where + " the soft edge at the top is lifted out of the window");
                    Assert.AreEqual(0f, mask.padding.y, 0.001f, where + " the soft edge at the bottom is the window's own");
                    var hard = panel.Viewport.GetComponent<Mask>();
                    Assert.IsNotNull(hard, where + " the hard mask keeps the window's top edge");
                    Assert.IsFalse(hard.showMaskGraphic, where + " the hard mask draws nothing");

                    // Only the card that is cut off there fades: the two whole cards stay clear of it, and the
                    // button under the list is never faded (it is not in the list).
                    var list = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
                    var world = list.width / panel.Viewport.rect.width;
                    var second = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(MapCityPanel.OpenWholeCards - 1));
                    Assert.GreaterOrEqual(second.yMin - list.yMin, fade * world - 0.5f, where + " the two whole cards are above the fade");
                    Assert.IsFalse(panel.GoButton.transform.IsChildOf(panel.Viewport), where + " the button is outside the list");
                    var go = MapCityPanelFeedbackTests.WorldRect((RectTransform)panel.GoButton.transform);
                    Assert.LessOrEqual(go.yMax, list.yMin + 0.5f, where + " the button is under the fade");

                    // Scrolled into the fold the fade is still there; over the list's last points it runs out with
                    // what is left, so the last card ends whole.
                    panel.ScrollTo(panel.ScrollRange * 0.5f);
                    Assert.AreEqual(fade, panel.ListFade, 0.01f, where + " still fading half way");
                    panel.ScrollTo(panel.ScrollRange - fade * 0.5f);
                    Assert.AreEqual(fade * 0.5f, panel.ListFade, 0.01f, where + " as long as what is left");
                    Assert.AreEqual(Mathf.RoundToInt(fade), mask.softness.y, where);
                    panel.ScrollTo(panel.ScrollRange);
                    Assert.AreEqual(0f, panel.ListFade, 0.01f, where + " none at the end");
                    Assert.AreEqual(0, mask.softness.y, where + " none at the end");
                    panel.ScrollTo(0f);
                    Assert.AreEqual(fade, panel.ListFade, 0.01f, where + " back at the top");

                    // Two cards that fit: nothing to scroll to, so nothing fades.
                    Fb12OfferFixture.Show(Fb12OfferFixture.TwoOffers());
                    panel = Open(shell, canvas, s, Fb12OfferFixture.TwoOfferOrigin);
                    Assert.AreEqual(2, panel.OfferRowCount, where);
                    Assert.AreEqual(0f, panel.ScrollRange, 0.01f, where + " two cards fit" + Describe(panel, unit));
                    Assert.AreEqual(0f, panel.ListFade, 0.01f, where + " no fade without more jobs");
                    Assert.AreEqual(0, panel.ListMask.softness.y, where + " no fade without more jobs");

                    // No jobs at all: no fade either.
                    panel = Open(shell, canvas, s, "tr-58-sivas");
                    Assert.AreEqual(0, panel.OfferRowCount, where);
                    Assert.AreEqual(0f, panel.ListFade, 0.01f, where + " no fade on an empty list");
                }
            });
        }

        [Test]
        public void WithoutWarehouseData_ThereIsNoWarehouseRow_AndANarrowBannerSitsInAGlassFrame_844x390_EnTrDe()
        {
            string[] locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };
            InMapScene((shell, canvas) =>
            {
                // Four jobs without a backend bonus, so nothing but the warehouse read decides the row.
                MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[]
                {
                    Job("c-yalova", "tr-77-yalova"),
                    Job("c-kayseri", "tr-38-kayseri"),
                    Job("c-antalya", "tr-07-antalya"),
                    Job("c-cankiri", "tr-18-cankiri")
                }));
                for (var l = 0; l < locales.Length; l++)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locales[l]), locales[l]);
                    var where = locales[l] + " 844x390";

                    // The warehouse read has not arrived.
                    MapWarehouseStore.ClearOverride();
                    Assert.AreEqual(MapCityWarehouse.Unknown, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, Fb12OfferFixture.Origin), where + " precondition: no warehouse data");
                    var panel = Open(shell, canvas, 0, Fb12OfferFixture.Origin);
                    Assert.AreEqual(4, panel.OfferRowCount, where);
                    Assert.IsFalse(panel.DepotRow.gameObject.activeInHierarchy, where + " no warehouse row");
                    Assert.IsEmpty(panel.WarehouseText, where + " no warehouse line");
                    Assert.IsEmpty(panel.BonusText, where + " no bonus without the backend's share");
                    Assert.IsEmpty(panel.RampsText, where);
                    Assert.IsEmpty(panel.TruckCountText, where);
                    var unloaded = Fb12CityPanelAndCargoTests.Copy(OpsContent.CityWarehouseUnknown, l);
                    foreach (var text in panel.GetComponentsInChildren<Text>(false))
                        StringAssert.DoesNotContain(unloaded, text.text, where + " \"" + unloaded + "\" is not shown");
                    // The banner takes the room: as wide as the panel, whole, no frame.
                    Assert.AreEqual(1f, panel.BannerShare, 0.005f, where + " the banner at the panel's width");
                    Assert.IsFalse(panel.BannerFramed, where + " no frame at full width");
                    AssertBannerWhole(panel, where + " no warehouse data");
                    Fb14PhoneTopBarAndCityPanelTests.AssertOpenCards(panel, where + " no warehouse data");
                    var first = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(0));
                    var image = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect);
                    var world = image.width / panel.ImageRect.rect.width;
                    var unit = UiScale.Unit(Screens[0].y, MapHudLayout.CanvasScale(Screens[0].x, Screens[0].y));
                    Assert.AreEqual(UiMetrics.GapCards * unit * world, image.yMin - first.yMax, 0.5f, where + " the cards right under the banner, one gap away");

                    // The player's warehouse is in the city: the row takes room, so the banner is narrower and sits
                    // centred in a thin glass frame with a card's corner.
                    Fb12OfferFixture.ShowAnkaraWarehouse();
                    panel = Open(shell, canvas, 0, Fb12OfferFixture.Origin);
                    Assert.IsTrue(panel.DepotRow.gameObject.activeInHierarchy, where + " the warehouse row");
                    Assert.AreEqual(Fb12CityPanelAndCargoTests.Copy(OpsContent.CityWarehouseOwn, l), panel.WarehouseText, where);
                    Assert.Less(panel.BannerShare, 1f, where + " the banner makes room for the row");
                    Assert.IsTrue(panel.BannerFramed, where + " a narrower banner is framed");
                    var frame = panel.BannerFrameRect.GetComponent<Image>();
                    Assert.AreEqual(MapHudPalette.CardGlass, frame.color, where + " the frame is card glass");
                    Assert.AreEqual(Image.Type.Sliced, frame.type, where + " a rounded plate");
                    Assert.AreEqual(CardCorner(panel, frame.sprite), frame.pixelsPerUnitMultiplier, 0.001f, where + " the same corner as a job card");
                    Assert.IsNotNull(panel.BannerFrameRect.parent.Find("CityImageFrameLine"), where + " a thin line around it");
                    AssertBannerWhole(panel, where + " framed");
                    Fb14PhoneTopBarAndCityPanelTests.AssertImageSlot(shell, panel, Screens[0], where + " framed");
                    Fb14PhoneTopBarAndCityPanelTests.AssertOpenCards(panel, where + " framed");

                    // Folding it away widens the card to the panel and thins the frame to nothing.
                    panel.ScrollTo(panel.BannerOpenHeight - panel.BannerStripHeight);
                    Assert.AreEqual(panel.BannerFrameRect.rect.width, panel.ImageRect.rect.width, 0.01f, where + " no frame left on the strip");
                    Assert.AreEqual(((RectTransform)panel.Viewport.GetChild(0)).rect.width, panel.ImageRect.rect.width, 0.01f, where + " the strip is as wide as the panel");
                    panel.ScrollTo(0f);
                }
            });
        }

        /// <summary>The open banner: the slot has the picture's own shape and shows all of it; nothing is drawn on it.</summary>
        static void AssertBannerWhole(MapCityPanel panel, string where)
        {
            Assert.IsTrue(panel.BannerVisible, where + " the banner");
            var slot = panel.ImageRect.rect;
            Assert.AreEqual(MapCityPanel.BannerAspect, slot.width / slot.height, 0.01f, where + " the banner's own shape");
            var uv = panel.BannerImage.uvRect;
            Assert.AreEqual(0f, uv.xMin, 0.005f, where + " the whole picture");
            Assert.AreEqual(0f, uv.yMin, 0.005f, where + " the whole picture");
            Assert.AreEqual(1f, uv.width, 0.01f, where + " the whole picture");
            Assert.AreEqual(1f, uv.height, 0.01f, where + " the whole picture");
            Assert.AreEqual(0, panel.BannerImage.transform.childCount, where + " nothing is drawn on the banner");
            Assert.GreaterOrEqual(panel.BannerShare, MapCityPanel.BannerMinShare - 0.0001f, where);
        }

        /// <summary>Whatever the fold, the part of the picture shown has the slot's own shape and lies inside the picture.</summary>
        static void AssertNotStretched(MapCityPanel panel, string where)
        {
            var slot = panel.ImageRect.rect;
            var uv = panel.BannerImage.uvRect;
            var shown = MapCityBanners.Width * uv.width / (MapCityBanners.Height * uv.height);
            Assert.AreEqual(slot.width / slot.height, shown, 0.02f, where + " not stretched");
            Assert.GreaterOrEqual(uv.xMin, -1e-4f, where);
            Assert.LessOrEqual(uv.xMax, 1f + 1e-4f, where);
            Assert.GreaterOrEqual(uv.yMin, -1e-4f, where);
            Assert.LessOrEqual(uv.yMax, 1f + 1e-4f, where);
            var image = MapCityPanelFeedbackTests.WorldRect(panel.BannerImage.rectTransform);
            var area = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect);
            Assert.AreEqual(area.width, image.width, 0.5f, where + " the banner fills its slot");
            Assert.AreEqual(area.height, image.height, 0.5f, where + " the banner fills its slot");
        }

        /// <summary>The warehouse row follows the banner: one gap under it, never under the list's cards.</summary>
        static void AssertDepotUnderBanner(MapCityPanel panel, float gap, string where)
        {
            Assert.IsTrue(panel.DepotRow.gameObject.activeInHierarchy, where + " the warehouse row");
            var top = panel.BannerFramed ? panel.BannerFrameRect : panel.ImageRect;
            Assert.AreEqual(-top.anchoredPosition.y + panel.BannerHeight + gap, -panel.DepotRow.anchoredPosition.y, 0.01f, where + " the warehouse row one gap under the banner");
            var row = MapCityPanelFeedbackTests.WorldRect(panel.DepotRow);
            var list = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
            for (var i = 0; i < panel.OfferRowCount; i++)
            {
                // What is drawn of a card is the part inside the list's window.
                var card = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(i));
                var drawnTop = Mathf.Min(card.yMax, list.yMax);
                var drawnBottom = Mathf.Max(card.yMin, list.yMin);
                if (drawnTop - drawnBottom <= 0.5f)
                    continue;
                Assert.LessOrEqual(drawnTop, row.yMin + 0.5f, where + " card " + i + " is not drawn over the warehouse row");
            }
        }

        /// <summary>The corner of a job card's plate (the rounded plate that shares <paramref name="plate"/>'s sprite).</summary>
        static float CardCorner(MapCityPanel panel, Sprite plate)
        {
            foreach (var image in panel.OfferRect(0).GetComponentsInChildren<Image>(true))
            {
                if (image.sprite == plate && image.type == Image.Type.Sliced)
                    return image.pixelsPerUnitMultiplier;
            }

            Assert.Fail("the job card has a rounded plate");
            return 0f;
        }

        /// <summary>The list's window and the "Go to job" button never move with a scroll; the button keeps its 44 pt.</summary>
        static void AssertFixedParts(MapCityPanel panel, Rect list, Rect go, string where)
        {
            var listNow = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
            var goNow = MapCityPanelFeedbackTests.WorldRect((RectTransform)panel.GoButton.transform);
            Assert.AreEqual(list.yMin, listNow.yMin, 0.01f, where + " the list's lower edge stays");
            Assert.AreEqual(go.yMin, goNow.yMin, 0.01f, where + " the button stays");
            Assert.AreEqual(go.yMax, goNow.yMax, 0.01f, where + " the button stays");
            Assert.IsTrue(panel.GoVisible, where + " the button stays in view");
            var touch = UiButtons.TouchSize(panel.GoButton);
            var unit = panel.GoButton.GetComponent<UiButtonFace>().Unit;
            Assert.GreaterOrEqual(touch.y, UiMetrics.MinTouch * unit - 0.5f, where + " the button's touch area is 44 pt high");
        }

        /// <summary>The cards seen whole right now: between the warehouse row (or the banner) and the list's lower edge.</summary>
        static int WholeCards(MapCityPanel panel)
        {
            var list = MapCityPanelFeedbackTests.WorldRect(panel.Viewport);
            var roof = MapCityPanelFeedbackTests.WorldRect(panel.ImageRect).yMin;
            if (panel.DepotRow.gameObject.activeInHierarchy)
                roof = MapCityPanelFeedbackTests.WorldRect(panel.DepotRow).yMin;
            var count = 0;
            for (var i = 0; i < panel.OfferRowCount; i++)
            {
                var card = MapCityPanelFeedbackTests.WorldRect(panel.OfferRect(i));
                if (card.yMax <= roof + 0.5f && card.yMin >= list.yMin - 0.5f)
                    count++;
            }

            return count;
        }

        static string Describe(MapCityPanel panel, float unit)
        {
            var content = (RectTransform)panel.Viewport.GetChild(0);
            var text = " [title=" + panel.TitleShown + " share=" + panel.BannerShare.ToString("0.000") + " open list=" + (panel.OpenListHeight / unit).ToString("0.0")
                + " pt content=" + (content.sizeDelta.y / unit).ToString("0.0") + " pt window=" + (panel.Viewport.rect.height / unit).ToString("0.0")
                + " pt banner=" + (panel.BannerOpenHeight / unit).ToString("0.0") + " pt";
            for (var i = 0; i < content.childCount; i++)
            {
                var child = (RectTransform)content.GetChild(i);
                if (child.gameObject.activeSelf)
                    text += " " + child.name + "@" + (-child.anchoredPosition.y / unit).ToString("0.0") + "+" + (child.rect.height / unit).ToString("0.0");
            }

            return text + "]";
        }

        static MapJobsItem Job(string id, string destination)
        {
            return MapCityCardsAndJobsTypeTests.Offer(id, destination, "412500", false, new[]
            {
                MapCityCardsAndJobsTypeTests.Option("rt-" + id, MapRouteKind.Shortest, 201000, 0)
            });
        }

        /// <summary>The city's panel on screen <paramref name="s"/>, the canvas at that screen's own scale.</summary>
        static MapCityPanel Open(MapCommandShell shell, Canvas canvas, int s, string cityId)
        {
            shell.CloseContext();
            canvas.scaleFactor = MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y);
            shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
            shell.ShowCity(cityId);
            var panel = shell.CityPanel;
            Assert.IsNotNull(panel, cityId);
            Assert.IsTrue(panel.gameObject.activeInHierarchy, cityId);
            Assert.AreEqual(0f, panel.Scrolled, 0.01f, cityId + " opens at the top");
            return panel;
        }

        static void InMapScene(System.Action<MapCommandShell, Canvas> body)
        {
            MapSceneSetup.EnsureLocalization();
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
