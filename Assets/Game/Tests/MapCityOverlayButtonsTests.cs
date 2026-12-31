using System;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner's Play at 75076f6 (844x390, tr): every button of the city overlays was about 15 px tall with 6 px text,
    /// because they were built at unit 1 while the cards were laid out at the map canvas's unit. On the map's own
    /// canvas scale (1920x1080 reference, match 0.5), every button of the HQ panel, its confirm, and the unlock
    /// dialog (confirm and done) must have its face and touch height and a label that fits, in tr/en/de.
    /// </summary>
    public sealed class MapCityOverlayButtonsTests
    {
        static readonly string[] Codes = { LocaleCodes.Turkish, LocaleCodes.English, LocaleCodes.German };

        GameObject _root;
        Action<MapCityCommandOutcome> _reply;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            MapDispatch.ResetForTests();
            MapCityBanners.DisableForTests();
            MapCityStore.Override(MapCitySnapshot.Fixture(MapCityUnlockPureTests.State()));
            _reply = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            MapCityStore.ClearOverride();
            MapCityBanners.ResetForTests();
            MapDispatch.ResetForTests();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        /// <summary>A root canvas at the map canvas's scale for that screen, as the map scene's CanvasScaler sets it.</summary>
        float Root(float width, float height)
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = new GameObject("OverlayRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = MapHudLayout.CanvasScale(width, height);
            canvas.scaleFactor = scale;
            Assert.AreEqual(scale, canvas.rootCanvas.scaleFactor, 0.0001f, "the test canvas takes the map's scale");
            _root.GetComponent<MapCommandShell>().Apply(width, height, new Rect(0f, 0f, width, height));
            return scale;
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2868f, 1320f)]
        public void HeadquartersPanelAndConfirm_ButtonsAreFullSizeAndTheirLabelsFit(float width, float height)
        {
            for (var c = 0; c < Codes.Length; c++)
            {
                Assert.IsTrue(LocaleService.TrySelect(Codes[c]), Codes[c]);
                var scale = Root(width, height);
                var at = Codes[c] + " " + width + "x" + height;
                var panel = MapHeadquartersPanel.Open(_root.transform);
                panel.Send = (city, done) => _reply = done;
                panel.Fit(width, height, new Rect(0f, 0f, width, height));
                panel.Select("tr-42-konya", false);
                AssertButton(panel.ChooseButton, scale, height, at + " choose");

                panel.ChooseButton.onClick.Invoke();
                Assert.IsTrue(panel.ConfirmOpen);
                AssertButton(panel.ConfirmNo, scale, height, at + " confirm no");
                AssertButton(panel.ConfirmYes, scale, height, at + " confirm yes");

                // After a screen change the rebuilt buttons still answer their taps.
                panel.Fit(width + 1f, height, new Rect(0f, 0f, width + 1f, height));
                panel.Fit(width, height, new Rect(0f, 0f, width, height));
                panel.ConfirmYes.onClick.Invoke();
                Assert.IsNotNull(_reply, at + " the confirm still sends");
                _reply(new MapCityCommandOutcome(ClientCallableFault.None, "", 1,
                    new ClientHeadquartersResult("tr-42-konya", null, new[] { "tr-70-karaman", "tr-68-aksaray" }), null));
                Assert.AreEqual(MapHeadquartersPanel.Phase.Done, panel.Current);
                AssertButton(panel.ChooseButton, scale, height, at + " continue");
                _reply = null;
            }
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2868f, 1320f)]
        public void UnlockDialog_ConfirmAndDoneButtonsAreFullSizeAndTheirLabelsFit(float width, float height)
        {
            for (var c = 0; c < Codes.Length; c++)
            {
                Assert.IsTrue(LocaleService.TrySelect(Codes[c]), Codes[c]);
                var scale = Root(width, height);
                var at = Codes[c] + " " + width + "x" + height;
                var dialog = MapCityUnlockDialog.Open(_root.transform, "tr-35-izmir");
                Assert.IsNotNull(dialog);
                dialog.Send = (city, done) => _reply = done;
                dialog.Fit(width, height);
                AssertButton(dialog.No, scale, height, at + " no");
                AssertButton(dialog.Yes, scale, height, at + " yes");

                dialog.Yes.onClick.Invoke();
                Assert.IsNotNull(_reply, at + " the rebuilt Yes still sends");
                _reply(new MapCityCommandOutcome(ClientCallableFault.None, "", 1,
                    null, new ClientCityUnlockResult("tr-35-izmir", "1240000", "260000", "LGC", 2)));
                Assert.AreEqual(MapCityUnlockDialog.Phase.Done, dialog.Current);
                dialog.Fit(width, height);
                Assert.IsFalse(dialog.No.gameObject.activeSelf, at + " the done card has one button");
                AssertButton(dialog.Yes, scale, height, at + " done");
                _reply = null;
            }
        }

        /// <summary>
        /// Owner's Play at 75076f6 (2a): after Select("tr-42-konya") the list showed Kütahya and Malatya, Konya out
        /// of view and unmarked. The chosen row shows whole in the list with Fleet's selection mark (cyan fill and
        /// outline, no other row marked), and stays in view when the screen size changes.
        /// </summary>
        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2868f, 1320f)]
        public void HeadquartersList_TheChosenRowShowsAndIsMarked(float width, float height)
        {
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.Turkish));
            Root(width, height);
            var panel = MapHeadquartersPanel.Open(_root.transform);
            panel.Fit(width, height, new Rect(0f, 0f, width, height));
            panel.Select("tr-42-konya", false);
            AssertInView(panel, "tr-42-konya", width + "x" + height);
            Assert.AreEqual(MapHudPalette.Cyan, panel.RowLine("tr-42-konya").color, "the chosen row's outline");
            Assert.AreEqual(MapHudPalette.CyanFill, panel.RowFill("tr-42-konya").color, "the chosen row's fill");
            Assert.AreNotEqual(MapHudPalette.Cyan, panel.RowLine("tr-43-kutahya").color, "no other row marked");

            // The far end of the list, then a new screen size: the chosen row comes back into view.
            panel.Select("tr-67-zonguldak", false);
            AssertInView(panel, "tr-67-zonguldak", "Zonguldak, the end of the list");
            Assert.AreNotEqual(MapHudPalette.Cyan, panel.RowLine("tr-42-konya").color, "the old mark goes");
            panel.Select("tr-42-konya", false);
            panel.Fit(932f, 430f, new Rect(0f, 0f, 932f, 430f));
            AssertInView(panel, "tr-42-konya", "after a refit");
        }

        /// <summary>
        /// Owner's Play at 75076f6 (7): choosing a headquarters opened two free neighbours the player only learnt of
        /// afterwards. With the backend's preview (getMyCityState headquartersOptions, CITY_UNLOCK_CONTRACT §7) the
        /// selected city's two show under the list and in the confirmation ("Ücretsiz açılacak: Karaman, Aksaray"),
        /// whole, and the map is asked to light exactly those ids. No preview, no line: the client never computes it.
        /// </summary>
        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2868f, 1320f)]
        public void HeadquartersPreview_NamesTheBackendsTwoFreeNeighboursBeforeConfirm(float width, float height)
        {
            MapCityBanners.ResetForTests();
            MapCityStore.Override(MapCitySnapshot.Fixture(PreviewState(true)));
            foreach (var code in Codes)
            {
                Assert.IsTrue(LocaleService.TrySelect(code));
                var label = code + " " + width + "x" + height;
                Root(width, height);
                var panel = MapHeadquartersPanel.Open(_root.transform);
                panel.Fit(width, height, new Rect(0f, 0f, width, height));
                Assert.IsFalse(panel.NeighbourCard(0).gameObject.activeSelf, label + " nothing selected, no neighbours");

                panel.Select("tr-42-konya", false);
                var konya = Free("tr-70-karaman", "tr-68-aksaray");
                if (code == LocaleCodes.Turkish)
                    Assert.AreEqual("Ücretsiz açılacak: Karaman, Aksaray", konya, "the owner's line");
                AssertNeighbours(panel, "tr-70-karaman", "tr-68-aksaray", label);
                Assert.AreEqual(MapHudPalette.Cyan, panel.StatusLabel.color, label);
                Assert.AreEqual("tr-70-karaman", panel.PreviewFirst, label + " the map lights the backend's ids");
                Assert.AreEqual("tr-68-aksaray", panel.PreviewSecond, label);
                AssertWhole(panel.StatusLabel, label + " the line over the two pictures");

                // The longest names the preview can bring, in the line and in the confirmation.
                panel.Select("tr-01-adana", false);
                var adana = Free("tr-46-kahramanmaras", "tr-03-afyonkarahisar");
                AssertNeighbours(panel, "tr-46-kahramanmaras", "tr-03-afyonkarahisar", label + " the longest names");
                panel.Choose();
                Assert.IsTrue(panel.ConfirmOpen, label);
                Assert.AreEqual(adana, panel.ConfirmFreeText, label + " the confirmation names them too");
                AssertWhole(panel.ConfirmFreeLabel, label + " in the confirmation");
                var card = World(panel.ConfirmCardRect);
                var free = World(panel.ConfirmFreeLabel.rectTransform);
                var yes = World((RectTransform)panel.ConfirmYes.transform);
                Assert.GreaterOrEqual(free.yMin, yes.yMax - 0.5f, label + " above the buttons");
                Assert.GreaterOrEqual(yes.yMin, card.yMin - 0.5f, label + " the buttons stay in the card");
                panel.Back();

                // A city the preview does not list: no line, nothing lit.
                panel.Select("tr-06-ankara", false);
                Assert.IsFalse(panel.NeighbourCard(0).gameObject.activeSelf, label);
                Assert.AreEqual(string.Empty, panel.PreviewFirst, label);
                panel.Choose();
                Assert.AreEqual(string.Empty, panel.ConfirmFreeText, label);
                panel.Back();
            }

            // A read without the preview (an older backend): no line, nothing lit.
            MapCityStore.Override(MapCitySnapshot.Fixture(PreviewState(false)));
            Root(width, height);
            var plain = MapHeadquartersPanel.Open(_root.transform);
            plain.Fit(width, height, new Rect(0f, 0f, width, height));
            plain.Select("tr-42-konya", false);
            Assert.IsFalse(plain.NeighbourCard(0).gameObject.activeSelf);
            Assert.AreEqual(string.Empty, plain.PreviewFirst);
        }

        /// <summary>The two pictures under the chosen city, in the backend's order, each with its whole name.</summary>
        static void AssertNeighbours(MapHeadquartersPanel panel, string first, string second, string label)
        {
            var ids = new[] { first, second };
            for (var i = 0; i < 2; i++)
            {
                AssertWhole(panel.NeighbourName(i), label + " " + ids[i]);
                Assert.AreEqual(Name(ids[i]), panel.NeighbourName(i).text, label);
                Assert.IsNotNull(panel.NeighbourPicture(i).texture, label + " " + ids[i] + " its picture");
                var card = World(panel.NeighbourCard(i));
                var name = World(panel.NeighbourName(i).rectTransform);
                Assert.LessOrEqual(name.xMax, card.xMax + 0.5f, label + " " + ids[i] + " inside its picture");
            }
        }

        static ClientCityState PreviewState(bool withOptions)
        {
            var cities = new[]
            {
                new ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false),
                new ClientCityTerms("tr-01-adana", false, 2, "1240000", 4, false, "310000", false),
                new ClientCityTerms("tr-42-konya", false, 2, "1240000", 4, false, "310000", false),
                new ClientCityTerms("tr-70-karaman", false, 3, "1860000", 6, false, "465000", false),
                new ClientCityTerms("tr-68-aksaray", false, 2, "1240000", 4, false, "310000", false),
                new ClientCityTerms("tr-46-kahramanmaras", false, 3, "1860000", 6, false, "465000", false),
                new ClientCityTerms("tr-03-afyonkarahisar", false, 3, "1860000", 6, false, "465000", false)
            };
            var options = withOptions
                ? new System.Collections.Generic.Dictionary<string, string[]>
                {
                    { "tr-42-konya", new[] { "tr-70-karaman", "tr-68-aksaray" } },
                    { "tr-01-adana", new[] { "tr-46-kahramanmaras", "tr-03-afyonkarahisar" } }
                }
                : null;
            return new ClientCityState("", "city_unlock_v1", "LGC", 2, cities, options);
        }

        static string Free(string first, string second)
        {
            var line = LocalizationSettings.StringDatabase.GetLocalizedString(OpsContent.Table, OpsContent.HqFreePreview);
            return OverlayWidgets.Format(line, Name(first), Name(second));
        }

        static string Name(string cityId)
        {
            Assert.IsTrue(MapCities.TryGet(cityId, out var city), cityId);
            return MapCities.Name(city, LocaleService.CurrentCode);
        }

        static void AssertWhole(Text text, string what)
        {
            Assert.IsTrue(text.gameObject.activeInHierarchy, what + ": shown");
            Assert.IsNotEmpty(text.text, what);
            var rect = text.rectTransform.rect;
            Assert.LessOrEqual(text.preferredWidth, rect.width + 0.5f, what + ": whole across");
            Assert.LessOrEqual(text.preferredHeight, rect.height + 0.5f, what + ": whole down");
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static void AssertInView(MapHeadquartersPanel panel, string cityId, string what)
        {
            var row = panel.Row(cityId);
            Assert.IsNotNull(row, cityId);
            Assert.IsTrue(row.gameObject.activeSelf, what + ": the row is in the list");
            var list = panel.List;
            var view = ((RectTransform)list.viewport.transform).rect.height;
            Assert.Greater(view, row.rect.height, what + ": the list shows at least a row");
            var y = list.content.anchoredPosition.y;
            var top = -row.offsetMax.y;
            var bottom = -row.offsetMin.y;
            Assert.GreaterOrEqual(top, y - 0.5f, what + ": " + cityId + " not above the list");
            Assert.LessOrEqual(bottom, y + view + 0.5f, what + ": " + cityId + " not below the list");
        }

        /// <summary>
        /// Owner's Play at 75076f6 (2a, 2b, 4): city names and the map's event icons showed through the HQ panel and
        /// the dialogs. Every card is opaque, and each overlay opens as the root canvas's last child, above the HUD
        /// and the city panel. (The map's markers and event icons are world sprites under a Screen Space Overlay
        /// canvas, so an opaque card is enough to hide them.)
        /// </summary>
        [Test]
        public void Cards_AreOpaque_AndOpenAboveTheRestOfTheCanvas()
        {
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.Turkish));
            Root(844f, 390f);
            var hud = new GameObject("HudAfter", typeof(RectTransform));
            hud.transform.SetParent(_root.transform, false);
            var panel = MapHeadquartersPanel.Open(_root.transform);
            panel.Fit(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            Assert.AreEqual(1f, panel.CardFill.color.a, 0.0001f, "the HQ card is opaque");
            Assert.AreEqual(_root.transform.childCount - 1, panel.transform.GetSiblingIndex(), "the HQ panel draws last");
            panel.Select("tr-42-konya", false);
            panel.ChooseButton.onClick.Invoke();
            Assert.IsTrue(panel.ConfirmOpen);
            Assert.AreEqual(1f, panel.ConfirmFill.color.a, 0.0001f, "the HQ confirm card is opaque");
            panel.SetOpen(false);

            var dialog = MapCityUnlockDialog.Open(_root.transform, "tr-35-izmir");
            Assert.IsNotNull(dialog);
            Assert.AreEqual(1f, dialog.CardFill.color.a, 0.0001f, "the unlock card is opaque");
            Assert.AreEqual(_root.transform.childCount - 1, dialog.transform.GetSiblingIndex(), "the unlock dialog draws last");
        }

        /// <summary>
        /// Screen pixels: the face at least a secondary button's 36 pt, the touch area 44 pt, the label at its
        /// style's size and inside its box. A design point is <see cref="UiScale.Factor(float)"/> pixels.
        /// </summary>
        static void AssertButton(Button button, float scale, float screenHeight, string what)
        {
            Assert.IsNotNull(button, what);
            Assert.IsTrue(button.gameObject.activeInHierarchy, what + " shows");
            var point = UiScale.Factor(screenHeight);
            var face = button.GetComponent<UiButtonFace>();
            Assert.IsNotNull(face, what);
            Assert.AreEqual(point / scale, face.Unit, 0.001f, what + ": built at the layout's unit");
            // Akış 11 (owner): the shared action height, at least 44 pt, drawn as well as touched.
            var plate = face.Face != null ? face.Face : (RectTransform)button.transform;
            var drawn = plate.rect.height + (face.Kind == UiButtonKind.Primary ? UiMetrics.PrimaryEdge * face.Unit : 0f);
            Assert.GreaterOrEqual(drawn * scale, UiMetrics.MinTouch * point - 1f, what + ": drawn height >= 44 pt");
            Assert.GreaterOrEqual(((RectTransform)button.transform).rect.height * scale, UiMetrics.MinTouch * point - 1f, what + ": button height >= 44 pt");
            Assert.GreaterOrEqual(UiButtons.TouchSize(button).y * scale, UiMetrics.MinTouch * point - 1f, what + ": touch height");

            var label = face.Label;
            Assert.IsNotNull(label, what);
            Assert.IsFalse(string.IsNullOrWhiteSpace(label.text), what + ": a label");
            Assert.GreaterOrEqual(label.fontSize * scale, face.LabelStyle.Size * point - 1f, what + ": label size");
            Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, what + ": '" + label.text + "' fits across");
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 0.5f, what + ": '" + label.text + "' fits in height");
        }
    }
}
