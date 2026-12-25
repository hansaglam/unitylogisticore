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
        /// Owner, 25 Dec ("daha kompakt"): the page needs no scroll on a phone. Every row, for a guest and for a linked
        /// player, shows whole under the title row, is a full touch target and touches no other, in three languages.
        /// </summary>
        [TestCase(667f, 375f)]
        [TestCase(844f, 390f)]
        [TestCase(932f, 430f)]
        [TestCase(1920f, 1080f)]
        public void EveryRow_IsInSightAtOnce_AndAFullTouchTarget(float width, float height)
        {
            AccountFeatures.SignIn = true;
            var settings = Open(width, height, out _, out _);
            var touch = MapCommandLayout.TouchPixels(width, height) / settings.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            for (var i = 0; i < AppSettingsPanel.LanguageCount; i++)
            {
                settings.Choose(i);
                settings.Fit(width, height);
                var where = width + "x" + height + " " + AppSettingsPanel.LanguageCode(i) + " ";
                Assert.IsFalse(settings.BodyScroll.vertical, where + "nothing to scroll");
                Assert.AreEqual(0f, settings.MaxScroll, 0.5f, where + "the card holds its rows");
                var rows = Rows(settings);
                Assert.GreaterOrEqual(rows.Length, 11, where + "every row");
                var card = settings.CardRect.rect;
                for (var a = 0; a < rows.Length; a++)
                {
                    var one = Local(settings.CardRect, rows[a]);
                    Assert.IsTrue(Shown(settings, rows[a]), where + rows[a].name + " shows whole");
                    Assert.GreaterOrEqual(one.xMin, card.xMin - 0.5f, where + rows[a].name);
                    Assert.LessOrEqual(one.xMax, card.xMax + 0.5f, where + rows[a].name);
                    Assert.GreaterOrEqual(one.width, touch - 0.5f, where + rows[a].name + " wide enough to touch");
                    Assert.GreaterOrEqual(one.height, touch - 0.5f, where + rows[a].name + " high enough to touch");
                    for (var b = a + 1; b < rows.Length; b++)
                    {
                        var other = Local(settings.CardRect, rows[b]);
                        var over = Mathf.Min(Mathf.Min(one.xMax, other.xMax) - Mathf.Max(one.xMin, other.xMin), Mathf.Min(one.yMax, other.yMax) - Mathf.Max(one.yMin, other.yMin));
                        Assert.LessOrEqual(over, 0.5f, where + rows[a].name + " and " + rows[b].name + " overlap");
                    }
                }
            }
        }

        /// <summary>Every text of the page is whole in its box, and a label never runs into its value, in three languages.</summary>
        [TestCase(667f, 375f, false)]
        [TestCase(844f, 390f, false)]
        [TestCase(1920f, 1080f, false)]
        [TestCase(667f, 375f, true)]
        [TestCase(844f, 390f, true)]
        [TestCase(1920f, 1080f, true)]
        public void EveryText_FitsItsBox(float width, float height, bool off)
        {
            var settings = Open(width, height, out _, out _);
            settings.UseAudioPreferences(new AudioPreferences(new AudioPreferencesTests.MemoryStore()));
            if (off)
                settings.ToggleVibration();
            for (var i = 0; i < AppSettingsPanel.LanguageCount; i++)
            {
                settings.Choose(i);
                settings.Fit(width, height);
                foreach (var text in settings.GetComponentsInChildren<Text>(false))
                {
                    if (text.text.Length == 0)
                        continue;
                    var where = width + "x" + height + " " + AppSettingsPanel.LanguageCode(i) + " " + text.transform.parent.name + " '" + text.text + "'";
                    Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 1f, where + " width");
                    Assert.LessOrEqual(text.fontSize * 0.9f, text.rectTransform.rect.height + 0.5f, where + " height");
                }

                var pairs = new[]
                {
                    (settings.EffectsLabel, settings.EffectsValue),
                    (settings.AudioLabel(0), settings.AudioValue(0)), (settings.AudioLabel(1), settings.AudioValue(1)), (settings.AudioLabel(2), settings.AudioValue(2)),
                    (settings.NotificationsRow.Find("Label").GetComponent<Text>(), settings.NotificationsRow.Find("Value").GetComponent<Text>())
                };
                foreach (var (label, value) in pairs)
                    Assert.LessOrEqual(Local(settings.CardRect, label.rectTransform).xMax, Local(settings.CardRect, value.rectTransform).xMin + 0.5f, label.text + " | " + value.text);
            }
        }

        /// <summary>A screen too narrow for three columns puts Account under Sound; the rows then scroll under the title row.</summary>
        [Test]
        public void ANarrowScreen_PutsAccountUnderSound_AndScrolls()
        {
            AccountFeatures.SignIn = true;
            var settings = Open(520f, 390f, out _, out _);
            var sound = Local(settings.CardRect, settings.AudioRow(AppSettingsPanel.AudioVibration));
            var account = Local(settings.CardRect, settings.AccountSectionRect);
            Assert.LessOrEqual(account.yMax, sound.yMin + 0.5f, "Account under Sound");
            Assert.AreEqual(sound.xMin, Local(settings.CardRect, settings.AccountRow(AppSettingsPanel.AccountDeleteRow)).xMin, 0.5f, "in its column");
            Assert.IsTrue(settings.BodyScroll.vertical);
            Assert.IsFalse(settings.BodyScroll.horizontal);
            settings.ContentRect.anchoredPosition = new Vector2(0f, settings.MaxScroll);
            Assert.IsTrue(Shown(settings, settings.AccountRow(AppSettingsPanel.AccountDeleteRow)), "Delete account is in reach");
        }

        /// <summary>The card's rows, top to bottom per column, every shown Account button, Delete account last.</summary>
        static RectTransform[] Rows(AppSettingsPanel settings)
        {
            var rows = new List<RectTransform>
            {
                settings.LanguageRow(0), settings.LanguageRow(1), settings.LanguageRow(2),
                settings.AudioRow(AppSettingsPanel.AudioMusic), settings.AudioRow(AppSettingsPanel.AudioSfx), settings.AudioRow(AppSettingsPanel.AudioVibration),
                settings.GuideRow, settings.EffectsRow, settings.NotificationsRow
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
