using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Settings → "Effects quality": one row under "Game guide" whose tap moves Low → Medium → High, stored as a local
    /// display preference; copy in English, Turkish and German; and at 2868×1320, 1920×1080 and 932×430 (the game's
    /// 1920×1080 match-0.5 canvas scale) the row fits the card, the existing rows keep their size, and the longest
    /// label and level fit.
    /// </summary>
    public sealed class AppSettingsEffectsTests
    {
        sealed class MemoryPreferences : IFacilityEffectsPreferences
        {
            public bool Has;
            public int Value;

            public bool TryRead(out int value)
            {
                value = Value;
                return Has;
            }

            public void Write(int value)
            {
                Has = true;
                Value = value;
            }

            public void Clear()
            {
                Has = false;
            }
        }

        static readonly Vector2[] Screens = DailyLayoutTests.Screens;

        static readonly string[] LongestLabels = { "Effects quality", "Efekt kalitesi", "Effektqualität" };
        static readonly string[] LongestLevels = { "Medium", "Yüksek", "Niedrig" };

        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        /// <summary>The CanvasScaler's scale for the game's 1920×1080 reference with match 0.5 (geometric mean).</summary>
        static float GameScale(Vector2 screen)
        {
            return Mathf.Sqrt(screen.x / 1920f * (screen.y / 1080f));
        }

        AppSettingsPanel Open(Vector2 screen, MemoryPreferences store)
        {
            _root = new GameObject("SettingsRoot", typeof(RectTransform), typeof(Canvas));
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.scaleFactor = GameScale(screen);
            var rect = (RectTransform)_root.transform;
            rect.sizeDelta = screen / canvas.scaleFactor;
            var panel = AppSettingsPanel.FindOrCreate(_root.transform);
            panel.UseEffectsSettings(new FacilityEffectsSettings(store, new FacilityDeviceCapability(1900, 4, 50)));
            panel.SetOpen(true);
            panel.Fit(screen.x, screen.y);
            return panel;
        }

        [Test]
        public void EffectsRow_TapCyclesLowMediumHigh_AndStoresTheChoice()
        {
            var store = new MemoryPreferences();
            var panel = Open(Screens[1], store);
            var button = panel.EffectsButton;
            Assert.IsNotNull(button);
            Assert.AreEqual(AppSettingsPanel.EffectsName, button.name);
            Assert.IsTrue(button.interactable);
            Assert.IsTrue(button.targetGraphic.raycastTarget);
            Assert.AreEqual(FacilityEffectsQuality.Low, panel.EffectsQuality, "an old device starts on Low");
            Assert.IsFalse(store.Has, "the default is not stored until the player chooses");

            button.onClick.Invoke();
            Assert.AreEqual(FacilityEffectsQuality.Medium, panel.EffectsQuality);
            Assert.AreEqual((int)FacilityEffectsQuality.Medium, store.Value);
            button.onClick.Invoke();
            Assert.AreEqual(FacilityEffectsQuality.High, panel.EffectsQuality);
            button.onClick.Invoke();
            Assert.AreEqual(FacilityEffectsQuality.Low, panel.EffectsQuality);

            panel.ChooseEffects(FacilityEffectsQuality.High);
            Assert.AreEqual((int)FacilityEffectsQuality.High, store.Value);
            Assert.IsTrue(panel.IsOpen, "choosing keeps Settings open");
        }

        [Test]
        public void EffectsRow_ShowsTheLevelInTheCurrentLanguage()
        {
            var store = new MemoryPreferences { Has = true, Value = (int)FacilityEffectsQuality.Medium };
            var panel = Open(Screens[1], store);
            Settle();
            Assert.AreEqual("Effects quality", panel.EffectsText);
            Assert.AreEqual("Medium", panel.EffectsValueText);

            panel.Choose(1);
            Settle();
            Assert.AreEqual("Efekt kalitesi", panel.EffectsText);
            Assert.AreEqual("Orta", panel.EffectsValueText);
            panel.ChooseEffects(FacilityEffectsQuality.High);
            Assert.AreEqual("Yüksek", panel.EffectsValueText);

            panel.Choose(2);
            Settle();
            Assert.AreEqual("Effektqualität", panel.EffectsText);
            Assert.AreEqual("Hoch", panel.EffectsValueText);
        }

        [Test]
        public void Copy_ExistsInEnglishTurkishAndGerman()
        {
            var keys = new[] { ShellContent.SettingsEffects, ShellContent.SettingsEffectsLow, ShellContent.SettingsEffectsMedium, ShellContent.SettingsEffectsHigh };
            var english = new[] { "Effects quality", "Low", "Medium", "High" };
            var turkish = new[] { "Efekt kalitesi", "Düşük", "Orta", "Yüksek" };
            var german = new[] { "Effektqualität", "Niedrig", "Mittel", "Hoch" };
            Assert.AreEqual("shell.settings.effects", ShellContent.SettingsEffects);
            var collection = LocalizationEditorSettings.GetStringTableCollection(ShellContent.Table);
            Assert.IsNotNull(collection);
            for (var i = 0; i < keys.Length; i++)
            {
                CollectionAssert.Contains(ShellContent.Keys, keys[i]);
                Assert.AreEqual(english[i], Value(collection, "en", keys[i]), keys[i]);
                Assert.AreEqual(turkish[i], Value(collection, "tr", keys[i]), keys[i]);
                Assert.AreEqual(german[i], Value(collection, "de", keys[i]), keys[i]);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void EffectsRow_FitsTheCard_AndKeepsTheOtherRowsAtTheirSize(int screenIndex)
        {
            var screen = Screens[screenIndex];
            var panel = Open(screen, new MemoryPreferences());
            var scale = _root.GetComponent<Canvas>().rootCanvas.scaleFactor;
            Assert.AreEqual(GameScale(screen), scale, 0.001f, "the game's canvas scale");
            var touch = MapCommandLayout.TouchPixels(screen.x, screen.y) / scale;

            // The rows' parent: the card's scrolled content, with the card's full logical size (owner, 21 Dec: the
            // card keeps to its frame between the top band and the tab bar, and its rows scroll under the title row).
            var card = panel.ContentRect;
            var effects = panel.EffectsRow;
            var guide = panel.GuideRow;
            Assert.IsNotNull(effects);
            Assert.AreEqual(card, effects.parent);

            // Every row is one touch target high.
            for (var i = 0; i < 3; i++)
                Assert.AreEqual(touch, panel.LanguageRow(i).rect.height, 0.5f, "language row " + i + " at " + screen);
            Assert.AreEqual(touch, guide.rect.height, 0.5f, "guide row at " + screen);
            Assert.AreEqual(touch, effects.rect.height, 0.5f, "effects row at " + screen);
            Assert.GreaterOrEqual(effects.rect.height, touch - 0.5f, "a full touch target");

            // Below the guide row, inside the card, no overlap.
            var guideBottom = guide.anchoredPosition.y - guide.rect.height;
            Assert.LessOrEqual(effects.anchoredPosition.y, guideBottom + 0.1f, "under the guide row at " + screen);
            var effectsBottom = -effects.anchoredPosition.y + effects.rect.height;
            Assert.LessOrEqual(effectsBottom, card.rect.height + 0.5f, "inside the card at " + screen);

            // The card still fits the screen. Since the card keeps to its frame and its rows scroll (cbd7752), and a
            // guest's Apple and Google rows make the rows taller (v2.0 G3), that is the shown card, not its rows.
            var canvasHeight = screen.y / scale;
            Assert.LessOrEqual(panel.CardRect.sizeDelta.y, canvasHeight * 0.94f + 0.5f, "card fits at " + screen);

            // The longest label and level fit their boxes, at a readable size, and the boxes do not overlap.
            var label = panel.EffectsLabel;
            var value = panel.EffectsValue;
            Assert.GreaterOrEqual(label.fontSize, MapTopHud.MinReadableFont);
            for (var i = 0; i < LongestLabels.Length; i++)
            {
                label.text = LongestLabels[i];
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, LongestLabels[i] + " at " + screen);
            }

            // The level takes the width its text needs, the label the rest: fit again with each long level.
            for (var i = 0; i < LongestLevels.Length; i++)
            {
                label.text = LongestLabels[i];
                value.text = LongestLevels[i];
                panel.Fit(screen.x, screen.y);
                Assert.LessOrEqual(value.preferredWidth, value.rectTransform.rect.width + 0.5f, LongestLevels[i] + " at " + screen);
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, LongestLabels[i] + " beside " + LongestLevels[i] + " at " + screen);
            }

            var rowWidth = effects.rect.width;
            var labelRight = label.rectTransform.offsetMin.x + label.rectTransform.rect.width;
            var valueLeft = rowWidth + value.rectTransform.anchoredPosition.x - value.rectTransform.rect.width;
            Assert.LessOrEqual(labelRight, valueLeft + 0.5f, "label and level side by side at " + screen);
        }

        /// <summary>Waits for the selected locale's Foundation table, so the panel's localized strings have arrived.</summary>
        static void Settle()
        {
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != code)
                    continue;

                var entry = table.GetEntry(key);
                Assert.IsNotNull(entry, code + " " + key);
                return entry.Value;
            }

            Assert.Fail("Missing table " + code);
            return null;
        }
    }
}
