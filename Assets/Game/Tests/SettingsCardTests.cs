using System.Collections.Generic;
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
    /// One design pattern (owner, 21 Dec, item 3): Settings keeps its content but becomes a Fleet-style card: centred,
    /// bordered and round-cornered with an opaque fill, on a dark scrim that lets the map show faintly; its title row
    /// has "Settings" on the left and the close button on the right. Nothing of it sits under the tab bar or the top
    /// chips: it draws above both. Checked at 844×390 and 1920×1080 in English, Turkish and German.
    /// </summary>
    public sealed class SettingsCardTests
    {
        GameObject _canvas;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
        }

        [TearDown]
        public void TearDown()
        {
            if (_canvas != null)
                Object.DestroyImmediate(_canvas);
            _canvas = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
            AccountFeatures.SignIn = AccountFeatures.V20Default;
        }

        [TestCase(844f, 390f, LocaleCodes.English)]
        [TestCase(844f, 390f, LocaleCodes.Turkish)]
        [TestCase(844f, 390f, LocaleCodes.German)]
        [TestCase(1920f, 1080f, LocaleCodes.English)]
        [TestCase(1920f, 1080f, LocaleCodes.Turkish)]
        [TestCase(1920f, 1080f, LocaleCodes.German)]
        public void Settings_IsAnOpaqueBorderedCardOnAScrim_AboveTheBarAndChips(float width, float height, string code)
        {
            Assert.IsTrue(LocaleService.TrySelect(code), code);
            var settings = Open(width, height, out var shell, out var bar);
            var root = (RectTransform)_canvas.transform;

            // The scrim: dark and see-through (the map shows faintly), and it closes the panel.
            var scrim = settings.GetComponent<Image>();
            Assert.AreEqual(OverlayWidgets.Dim, scrim.color, code);
            Assert.Less(scrim.color.a, 1f, "the map shows through the scrim");
            Assert.Greater(scrim.color.a, 0.5f, "the scrim darkens the map");
            Assert.IsTrue(scrim.raycastTarget, "a tap on the scrim closes Settings");

            // The card: Fleet's panel glass with an opaque fill and a border line, round corners.
            var fill = settings.CardFillImage;
            Assert.IsNotNull(fill, "card fill");
            Assert.AreEqual(1f, fill.color.a, 1e-4f, "the card is opaque");
            Assert.IsNotNull(fill.sprite, "round corners");
            var line = settings.CardLineImage;
            Assert.IsNotNull(line, "card border");
            Assert.Greater(line.color.a, 0f, "the border shows");
            Assert.AreEqual(MapHudPalette.Line, line.color, "Fleet's panel line");
            Assert.IsNotNull(settings.CardRect.Find("Shadow"), "Fleet's panel shadow");

            // The card fits the screen.
            var card = settings.CardRect.sizeDelta;
            Assert.LessOrEqual(card.x, width + 0.5f, "card width");
            Assert.LessOrEqual(card.y, height + 0.5f, "card height");

            // Owner, 21 Dec (Play at c21851b): the card covered the top chips and the tab bar. Like Fleet's card it
            // now sits between the top band and the tab bar: it overlaps neither.
            var cardScreen = ScreenRect(settings, width, height);
            var safe = new Rect(0f, 0f, width, height);
            var tabBar = AppTabBarLayout.Evaluate(width, height, safe).Bar;
            var band = MapCommandLayout.Evaluate(width, height, AppTabBarLayout.Above(width, height, safe), false).Header;
            Assert.IsFalse(cardScreen.Overlaps(tabBar), code + " the card clears the tab bar " + cardScreen + " / " + tabBar);
            Assert.IsFalse(cardScreen.Overlaps(band), code + " the card clears the top chips' band " + cardScreen + " / " + band);
            Assert.GreaterOrEqual(cardScreen.yMin, tabBar.yMax - 0.5f, code + " above the tab bar");
            Assert.LessOrEqual(cardScreen.yMax, band.yMin + 0.5f, code + " under the top band");

            // The title row: the title on the left, the close button on the right, the title not clipped.
            var title = settings.TitleLabel;
            Assert.IsFalse(string.IsNullOrEmpty(title.text), "title copy");
            Assert.AreEqual(UiFonts.SemiBold, title.font, "the panel-title font");
            var titleRect = Local(settings.CardRect, title.rectTransform);
            var closeRect = Local(settings.CardRect, settings.CloseRect);
            Assert.Less(titleRect.xMin, closeRect.xMin, "title left of close");
            Assert.LessOrEqual(titleRect.xMax, closeRect.xMin + 0.5f, "the title stops before the close button");
            Assert.LessOrEqual(title.preferredWidth, titleRect.width + 0.5f, code + " title fits");
            // Local() is the card's centre-pivot space (x from -w/2 to +w/2): the right half is x > 0. The old bound,
            // > w/2, was the card's right edge itself and could never hold (owner's run at c21851b).
            Assert.Greater(closeRect.center.x, 0f, "close on the right half");
            Assert.LessOrEqual(closeRect.xMax, card.x * 0.5f + 0.5f, "close inside the card");
            Assert.Less(Mathf.Abs(closeRect.center.y - titleRect.center.y), closeRect.height * 0.5f, "close on the title row");
            Assert.IsNotNull(settings.CloseRect.Find(AppSettingsPanel.CloseFaceName), "the glass icon-button face");

            // Nothing under the tab bar or the top chips: Settings draws above both, however often they lay out again.
            bar.Apply(width, height, new Rect(0f, 0f, width, height));
            shell.Apply(width, height, new Rect(0f, 0f, width, height));
            Assert.AreEqual(root.childCount - 1, settings.transform.GetSiblingIndex(), "Settings drawn last");
            Assert.Greater(settings.transform.GetSiblingIndex(), bar.transform.GetSiblingIndex(), "above the tab bar");
            Assert.Greater(settings.transform.GetSiblingIndex(), shell.transform.GetSiblingIndex(), "above the top chips");
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void Settings_KeepsItsContent(float width, float height)
        {
            var settings = Open(width, height, out _, out _);
            for (var i = 0; i < 3; i++)
                Assert.IsNotNull(settings.Language(i), "language " + i);
            Assert.IsNotNull(settings.GuideButton, "guide");
            Assert.IsNotNull(settings.EffectsButton, "effects");
            Assert.IsNotNull(settings.AudioSlider(AppSettingsPanel.AudioMusic), "music");
            Assert.IsNotNull(settings.AudioSlider(AppSettingsPanel.AudioSfx), "sound effects");
            Assert.IsNotNull(settings.AudioButton(AppSettingsPanel.AudioVibration), "vibration");
            Assert.IsNotNull(settings.AccountButton(AppSettingsPanel.AccountDeleteRow), "delete account");

            // Every row sits in the card's body under the title row. A card that its frame (between the top band and
            // the tab bar) makes shorter than its rows scrolls them, as Fleet's list does: then the rows sit in the
            // scrolled content and the body scrolls.
            var cardHeight = settings.ContentRect.rect.height;
            var shownHeight = settings.CardRect.sizeDelta.y;
            Assert.AreEqual(cardHeight > shownHeight + 0.5f, settings.BodyScroll.vertical, "the body scrolls only when its rows are taller than the card");
            Assert.IsFalse(settings.BodyScroll.horizontal, "never sideways");
            var titleBottom = Local(settings.CardRect, settings.TitleLabel.rectTransform).yMin;
            var rows = new[]
            {
                (RectTransform)settings.Language(0).transform,
                (RectTransform)settings.EffectsButton.transform,
                (RectTransform)settings.AccountButton(AppSettingsPanel.AccountDeleteRow).transform
            };
            for (var i = 0; i < rows.Length; i++)
            {
                var rect = Local(settings.CardRect, rows[i]);
                Assert.LessOrEqual(rect.yMax, titleBottom + 0.5f, rows[i].name + " under the title row");
                Assert.GreaterOrEqual(rect.yMin, shownHeight * 0.5f - cardHeight - 0.5f, rows[i].name + " inside the card's rows");
                Assert.IsTrue(rows[i].IsChildOf(settings.ContentRect), rows[i].name + " scrolls with the body");
            }
        }

        /// <summary>
        /// Owner's Play at 3eac5a9 (ayarlar-844x390): between the top band and the tab bar the card ends at the guide
        /// row and the whole Account section is below the fold. The body scrolls (touch and wheel), its edge cuts a row
        /// as Fleet's list does, and every row, "Delete account" last, scrolls fully into view under the title band.
        /// </summary>
        [TestCase(LocaleCodes.Turkish)]
        [TestCase(LocaleCodes.English)]
        [TestCase(LocaleCodes.German)]
        public void EveryRow_ScrollsFullyIntoView_At844x390(string code)
        {
            Assert.IsTrue(LocaleService.TrySelect(code), code);
            // v2.0 (G3): the account rows are on; a guest has Apple, Google and Delete account, the most rows.
            AccountFeatures.SignIn = true;
            var settings = Open(844f, 390f, out _, out _);
            Assert.IsTrue(settings.AccountRow(AppSettingsPanel.AccountAppleRow).gameObject.activeSelf, "a guest's Apple row");
            Assert.IsTrue(settings.AccountRow(AppSettingsPanel.AccountGoogleRow).gameObject.activeSelf, "a guest's Google row");
            var scroll = settings.BodyScroll;
            Assert.IsTrue(scroll.vertical, code + " the rows are taller than the card: the body scrolls");
            Assert.IsFalse(scroll.horizontal);
            Assert.AreSame(settings.ContentRect, scroll.content);
            Assert.IsTrue(scroll.enabled && scroll.isActiveAndEnabled, "touch drags and the wheel reach the scroll");
            Assert.GreaterOrEqual(scroll.scrollSensitivity, settings.LanguageRow(0).rect.height * 0.25f, "a wheel notch moves a fair part of a row");
            Assert.AreEqual(0f, settings.ContentRect.anchoredPosition.y, 0.01f, "opens at the top");

            var delete = settings.AccountRow(AppSettingsPanel.AccountDeleteRow);
            Assert.IsNotNull(delete);
            Assert.IsTrue(delete.gameObject.activeSelf);
            Assert.IsFalse(Shown(settings, delete), code + " Delete account starts below the fold (owner's screenshot)");

            // Fleet's cue that there is more: the card's bottom edge cuts a row, a third to two thirds of it showing.
            var rows = Rows(settings);
            var cut = false;
            var shown = settings.CardRect.sizeDelta.y;
            for (var i = 0; i < rows.Length; i++)
            {
                var r = Local(settings.CardRect, rows[i]);
                var bottomEdge = -shown * 0.5f;
                if (r.yMin < bottomEdge - 0.5f && r.yMax > bottomEdge + 0.5f)
                {
                    var part = (r.yMax - bottomEdge) / r.height;
                    Assert.GreaterOrEqual(part, 1f / 3f - 0.01f, rows[i].name + " shows enough to read as cut");
                    cut = true;
                }
            }

            Assert.IsTrue(cut, code + " the card's edge cuts a row");

            // Every row, from the first language to Delete account, scrolls fully into view.
            for (var i = 0; i < rows.Length; i++)
            {
                Assert.IsTrue(settings.ScrollIntoView(rows[i]), code + " " + rows[i].name + " scrolls into view");
                Assert.IsTrue(Shown(settings, rows[i]), code + " " + rows[i].name + " shows whole after the scroll");
                Assert.LessOrEqual(settings.ContentRect.anchoredPosition.y, settings.MaxScroll + 0.01f, "inside the scroll range");
                Assert.GreaterOrEqual(settings.ContentRect.anchoredPosition.y, -0.01f);
            }

            Assert.Greater(settings.ContentRect.anchoredPosition.y, 0.5f, "the last row needed a scroll");
        }

        /// <summary>
        /// Wherever the frame puts the card's bottom edge, a scrolling card ends on a row cut a third to two thirds of
        /// the way, never in a gap or on a sliver (Fleet's list cue). Plain arithmetic at the phones' sizes.
        /// </summary>
        [TestCase(844f, 390f)]
        [TestCase(932f, 430f)]
        [TestCase(2868f, 1320f)]
        public void CutRow_AlwaysEndsTheCardOnACutRow(float width, float height)
        {
            var m = AppSettingsPanel.Measure(width, height, 1f);
            var rowsTop = m.Pad * 0.5f + m.Row * 1.75f + m.Gap;
            for (var edge = rowsTop + m.Row; edge < m.CardHeight; edge += m.Row * 0.05f)
            {
                var shown = AppSettingsPanel.CutRow(edge, m.Row, m.Pad, m.Gap);
                Assert.LessOrEqual(shown, edge + 0.001f, "the card never grows past its frame");
                // The left column's rows: three languages, the guide row (a gap more), the effects row.
                var cut = false;
                for (var i = 0; i < 5; i++)
                {
                    var top = rowsTop + i * (m.Row + m.Gap) + (i >= 3 ? m.Gap : 0f);
                    if (top < shown && top + m.Row > shown)
                    {
                        Assert.GreaterOrEqual(shown - top, m.Row / 3f - 0.01f, "edge " + edge + ": a third of the row shows");
                        cut = true;
                    }
                }

                Assert.IsTrue(cut || shown >= rowsTop + 4f * (m.Row + m.Gap) + m.Gap + m.Row, "edge " + edge + " ends on a cut row");
            }
        }

        /// <summary>
        /// The guide row's band also holds the Account header in the Sound column (three quarters of a row, on the
        /// band's bottom): wherever the edge falls, a cut header shows at least a third of itself (red at 9562591,
        /// 0.31 at 844x390). Plain arithmetic, with and without the guest's two extra Account rows.
        /// </summary>
        [TestCase(844f, 390f, 0)]
        [TestCase(844f, 390f, 2)]
        [TestCase(932f, 430f, 2)]
        [TestCase(2868f, 1320f, 1)]
        public void CutRow_TheAccountHeaderShowsAThirdWhenCut(float width, float height, int extraRows)
        {
            var m = AppSettingsPanel.Measure(width, height, 1f);
            var rowsTop = m.Pad * 0.5f + m.Row * 1.75f + m.Gap;
            var guideTop = rowsTop + 3f * (m.Row + m.Gap) + m.Gap;
            var header = m.Row * 0.75f;
            var headerTop = guideTop + m.Row - header;
            var cuts = 0;
            for (var edge = rowsTop + m.Row; edge < m.CardHeight + extraRows * (m.Row + m.Gap); edge += m.Row * 0.01f)
            {
                var shown = AppSettingsPanel.CutRow(edge, m.Row, m.Pad, m.Gap, extraRows);
                Assert.LessOrEqual(shown, edge + 0.001f, "the card never grows past its frame");
                if (shown > headerTop && shown < headerTop + header)
                {
                    Assert.GreaterOrEqual((shown - headerTop) / header, 1f / 3f - 0.001f, "edge " + edge + ": the header shows a third");
                    cuts++;
                }
            }

            Assert.Greater(cuts, 0, "some edges do cut the header");
        }

        /// <summary>The card's rows, top to bottom per column, every shown Account button, Delete account last.</summary>
        static RectTransform[] Rows(AppSettingsPanel settings)
        {
            var rows = new List<RectTransform>
            {
                settings.LanguageRow(0), settings.LanguageRow(1), settings.LanguageRow(2),
                settings.AudioRow(AppSettingsPanel.AudioMusic), settings.AudioRow(AppSettingsPanel.AudioSfx), settings.AudioRow(AppSettingsPanel.AudioVibration),
                settings.GuideRow, settings.AccountSectionRect, settings.EffectsRow
            };
            int[] account = { AppSettingsPanel.AccountAppleRow, AppSettingsPanel.AccountGoogleRow, AppSettingsPanel.AccountSignOutRow };
            for (var i = 0; i < account.Length; i++)
            {
                var row = settings.AccountRow(account[i]);
                if (row != null && row.gameObject.activeSelf)
                    rows.Add(row);
            }

            rows.Add(settings.AccountRow(AppSettingsPanel.AccountDeleteRow));
            return rows.ToArray();
        }

        /// <summary>True when <paramref name="row"/> shows whole between the title band and the card's bottom edge.</summary>
        static bool Shown(AppSettingsPanel settings, RectTransform row)
        {
            var r = Local(settings.CardRect, row);
            var half = settings.CardRect.sizeDelta.y * 0.5f;
            return r.yMax <= half - settings.VisibleTop + 0.5f && r.yMin >= -half - 0.5f;
        }

        AppSettingsPanel Open(float width, float height, out MapCommandShell shell, out AppTabBar bar)
        {
            _canvas = new GameObject("SettingsCardRoot", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)_canvas.transform;
            var safe = new Rect(0f, 0f, width, height);
            var shellObject = new GameObject("CommandShell", typeof(RectTransform));
            shellObject.transform.SetParent(root, false);
            shell = shellObject.AddComponent<MapCommandShell>();
            shell.Apply(width, height, safe);
            bar = shell.AttachTabBar(root);
            bar.Apply(width, height, safe);
            var settings = AppSettingsPanel.Toggle(shell.transform);
            Assert.IsTrue(settings.IsOpen);
            settings.Fit(width, height);
            return settings;
        }

        /// <summary>
        /// The card in screen pixels (y up) on a <paramref name="width"/> × <paramref name="height"/> screen: the overlay
        /// spans the screen and Fit places the card from its centre.
        /// </summary>
        static Rect ScreenRect(AppSettingsPanel settings, float width, float height)
        {
            var scale = settings.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            var overlay = new Vector2(width, height);
            var size = settings.CardRect.sizeDelta * scale;
            var centre = overlay * 0.5f + settings.CardRect.anchoredPosition * scale;
            return new Rect(centre - size * 0.5f, size);
        }

        /// <summary><paramref name="rect"/> in <paramref name="card"/>'s local space (centre pivot, y up).</summary>
        static Rect Local(RectTransform card, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var min = card.InverseTransformPoint(corners[0]);
            var max = card.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
