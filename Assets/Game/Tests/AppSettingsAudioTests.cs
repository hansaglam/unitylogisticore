using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Settings;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Settings → Sound: Music and Sound effects volume (0 → 25 → 50 → 75 → 100 %, "Off" at 0) and Vibration
    /// (On/Off) in a second column beside the existing rows, stored as local display preferences; copy in
    /// English, Turkish and German; and at 2868×1320, 1920×1080 and 932×430 (the game's 1920×1080 match-0.5
    /// canvas scale) the new rows are one touch target tall, sit inside the card beside (not over) the left
    /// column, the existing rows keep their height and width, the card keeps its height, and the longest
    /// label and value fit.
    /// </summary>
    public sealed class AppSettingsAudioTests
    {
        static readonly Vector2[] Screens = DailyLayoutTests.Screens;

        static readonly string[] LongestLabels = { "Sound effects", "Ses efektleri", "Soundeffekte", "Vibration", "Titreşim" };
        static readonly string[] LongestValues = { "100 %", "%100", "Kapalı", "Aus", "Off", "Açık" };

        GameObject _root;
        AudioPreferencesTests.MemoryStore _store;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            _store = new AudioPreferencesTests.MemoryStore();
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

        static float GameScale(Vector2 screen)
        {
            return Mathf.Sqrt(screen.x / 1920f * (screen.y / 1080f));
        }

        AppSettingsPanel Open(Vector2 screen)
        {
            _root = new GameObject("SettingsRoot", typeof(RectTransform), typeof(Canvas));
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.scaleFactor = GameScale(screen);
            var rect = (RectTransform)_root.transform;
            rect.sizeDelta = screen / canvas.scaleFactor;
            var panel = AppSettingsPanel.FindOrCreate(_root.transform);
            panel.UseEffectsSettings(new FacilityEffectsSettings(new MemoryEffects(), new FacilityDeviceCapability(4000, 6, 50)));
            panel.UseAudioPreferences(new AudioPreferences(_store));
            panel.SetOpen(true);
            panel.Fit(screen.x, screen.y);
            return panel;
        }

        sealed class MemoryEffects : IFacilityEffectsPreferences
        {
            public bool TryRead(out int value)
            {
                value = 0;
                return false;
            }

            public void Write(int value)
            {
            }

            public void Clear()
            {
            }
        }

        [Test]
        public void Rows_TapCyclesTheSteps_AndVibrationOnOff()
        {
            var panel = Open(Screens[1]);
            Settle();
            var names = new[] { AppSettingsPanel.MusicName, AppSettingsPanel.SfxName, AppSettingsPanel.VibrationName };
            for (var i = 0; i < AppSettingsPanel.AudioRowCount; i++)
            {
                var button = panel.AudioButton(i);
                Assert.IsNotNull(button);
                Assert.AreEqual(names[i], button.name);
                Assert.IsTrue(button.interactable);
                Assert.IsTrue(button.targetGraphic.raycastTarget);
            }

            Assert.AreEqual("75%", panel.AudioValueText(AppSettingsPanel.AudioMusic), "music default");
            Assert.AreEqual("100%", panel.AudioValueText(AppSettingsPanel.AudioSfx), "effects default");
            Assert.AreEqual("On", panel.AudioValueText(AppSettingsPanel.AudioVibration));

            var music = panel.AudioButton(AppSettingsPanel.AudioMusic);
            music.onClick.Invoke();
            Assert.AreEqual(100, _store.Values[AudioPreferences.MusicKey]);
            Assert.AreEqual("100%", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            music.onClick.Invoke();
            Assert.AreEqual(0, _store.Values[AudioPreferences.MusicKey]);
            Assert.AreEqual("Off", panel.AudioValueText(AppSettingsPanel.AudioMusic), "0 % reads as Off");
            music.onClick.Invoke();
            Assert.AreEqual(25, _store.Values[AudioPreferences.MusicKey]);
            Assert.AreEqual("25%", panel.AudioValueText(AppSettingsPanel.AudioMusic));

            var sfx = panel.AudioButton(AppSettingsPanel.AudioSfx);
            sfx.onClick.Invoke();
            Assert.AreEqual(0, _store.Values[AudioPreferences.SfxKey]);
            Assert.AreEqual("Off", panel.AudioValueText(AppSettingsPanel.AudioSfx));

            panel.AudioButton(AppSettingsPanel.AudioVibration).onClick.Invoke();
            Assert.AreEqual(0, _store.Values[AudioPreferences.HapticsKey]);
            Assert.AreEqual("Off", panel.AudioValueText(AppSettingsPanel.AudioVibration));
            panel.CycleAudio(AppSettingsPanel.AudioVibration);
            Assert.AreEqual("On", panel.AudioValueText(AppSettingsPanel.AudioVibration));
            Assert.IsTrue(panel.IsOpen, "choosing keeps Settings open");

            var writes = _store.Writes;
            panel.CycleAudio(7);
            Assert.AreEqual(writes, _store.Writes, "an unknown row changes nothing");
        }

        [Test]
        public void Rows_ShowTheCurrentLanguage()
        {
            _store.Values[AudioPreferences.MusicKey] = 50;
            _store.Values[AudioPreferences.SfxKey] = 0;
            _store.Values[AudioPreferences.HapticsKey] = 1;
            var panel = Open(Screens[1]);
            Settle();
            Assert.AreEqual("Sound", panel.SoundText);
            Assert.AreEqual("Music", panel.AudioText(AppSettingsPanel.AudioMusic));
            Assert.AreEqual("Sound effects", panel.AudioText(AppSettingsPanel.AudioSfx));
            Assert.AreEqual("Vibration", panel.AudioText(AppSettingsPanel.AudioVibration));
            Assert.AreEqual("50%", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            Assert.AreEqual("Off", panel.AudioValueText(AppSettingsPanel.AudioSfx));

            panel.Choose(1);
            Settle();
            Assert.AreEqual("Ses", panel.SoundText);
            Assert.AreEqual("Müzik", panel.AudioText(AppSettingsPanel.AudioMusic));
            Assert.AreEqual("Ses efektleri", panel.AudioText(AppSettingsPanel.AudioSfx));
            Assert.AreEqual("Titreşim", panel.AudioText(AppSettingsPanel.AudioVibration));
            Assert.AreEqual("%50", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            Assert.AreEqual("Kapalı", panel.AudioValueText(AppSettingsPanel.AudioSfx));
            Assert.AreEqual("Açık", panel.AudioValueText(AppSettingsPanel.AudioVibration));

            panel.Choose(2);
            Settle();
            Assert.AreEqual("Ton", panel.SoundText);
            Assert.AreEqual("Soundeffekte", panel.AudioText(AppSettingsPanel.AudioSfx));
            Assert.AreEqual("50 %", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            Assert.AreEqual("Aus", panel.AudioValueText(AppSettingsPanel.AudioSfx));
            Assert.AreEqual("An", panel.AudioValueText(AppSettingsPanel.AudioVibration));
        }

        [Test]
        public void Copy_ExistsInEnglishTurkishAndGerman()
        {
            var keys = new[]
            {
                ShellContent.SettingsSound, ShellContent.SettingsMusic, ShellContent.SettingsSfx, ShellContent.SettingsVibration,
                ShellContent.SettingsOn, ShellContent.SettingsOff, ShellContent.SettingsPercent
            };
            var english = new[] { "Sound", "Music", "Sound effects", "Vibration", "On", "Off", "{0}%" };
            var turkish = new[] { "Ses", "Müzik", "Ses efektleri", "Titreşim", "Açık", "Kapalı", "%{0}" };
            var german = new[] { "Ton", "Musik", "Soundeffekte", "Vibration", "An", "Aus", "{0} %" };
            var collection = LocalizationEditorSettings.GetStringTableCollection(ShellContent.Table);
            Assert.IsNotNull(collection);
            for (var i = 0; i < keys.Length; i++)
            {
                StringAssert.StartsWith("shell.settings.", keys[i]);
                CollectionAssert.Contains(ShellContent.Keys, keys[i]);
                Assert.AreEqual(english[i], Value(collection, "en", keys[i]), keys[i]);
                Assert.AreEqual(turkish[i], Value(collection, "tr", keys[i]), keys[i]);
                Assert.AreEqual(german[i], Value(collection, "de", keys[i]), keys[i]);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void SoundColumn_FitsBesideTheRows_WhichKeepTheirSize(int screenIndex)
        {
            var screen = Screens[screenIndex];
            var panel = Open(screen);
            var scale = _root.GetComponent<Canvas>().rootCanvas.scaleFactor;
            var canvasW = screen.x / scale;
            var canvasH = screen.y / scale;
            var touch = MapCommandLayout.TouchPixels(screen.x, screen.y) / scale;
            var row = Mathf.Max(touch, 48f);
            var pad = row * 0.45f;
            // The width a row had before the Sound column: one column card less its padding.
            var oldRowWidth = Mathf.Min(canvasW * 0.9f, AppSettingsPanel.ColumnCardWidth(row)) - pad * 2f;
            var card = panel.CardRect;

            // The card keeps its height (the Sound column is shorter than the left one) and fits the screen.
            var units = 1f + 0.75f + 3f + 0.2f * 2f + 0.45f * 2f + 0.2f + 1f + 0.2f + 1f;
            Assert.AreEqual(row * units, card.rect.height, 0.5f, "card height at " + screen);
            Assert.LessOrEqual(card.rect.height, canvasH * 0.94f + 0.5f);
            Assert.LessOrEqual(card.rect.width, canvasW * 0.9f + 0.5f, "card fits the width at " + screen);

            // The approved rows keep their height and width.
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(row, panel.LanguageRow(i).rect.height, 0.5f, "language row " + i);
                Assert.AreEqual(oldRowWidth, panel.LanguageRow(i).rect.width, 0.5f, "language row width " + i + " at " + screen);
            }

            Assert.AreEqual(oldRowWidth, panel.GuideRow.rect.width, 0.5f, "guide row width at " + screen);
            Assert.AreEqual(oldRowWidth, panel.EffectsRow.rect.width, 0.5f, "effects row width at " + screen);
            Assert.AreEqual(row, panel.EffectsRow.rect.height, 0.5f);

            var leftRight = Right(panel.LanguageRow(0), card);
            var previousBottom = float.NegativeInfinity;
            for (var i = 0; i < AppSettingsPanel.AudioRowCount; i++)
            {
                var audio = panel.AudioRow(i);
                Assert.IsNotNull(audio);
                Assert.AreEqual(card, audio.parent);
                Assert.AreEqual(row, audio.rect.height, 0.5f, "audio row " + i + " at " + screen);
                Assert.GreaterOrEqual(audio.rect.height, touch - 0.5f, "a full touch target");
                Assert.AreEqual(oldRowWidth, audio.rect.width, 0.5f, "audio row as wide as the others at " + screen);

                // Beside the left column, inside the card, one under the other.
                Assert.GreaterOrEqual(Left(audio, card), leftRight + pad * 0.5f, "right of the left column at " + screen);
                Assert.LessOrEqual(Right(audio, card), card.rect.width + 0.5f, "inside the card at " + screen);
                var top = Top(audio);
                Assert.GreaterOrEqual(top, previousBottom - 0.1f, "no overlap");
                previousBottom = top + audio.rect.height;
                Assert.LessOrEqual(previousBottom, card.rect.height + 0.5f);
                Assert.AreEqual(Top(panel.LanguageRow(i)), top, 0.5f, "level with language row " + i);

                // The longest label and value fit their boxes, side by side, at a readable size.
                var label = panel.AudioLabel(i);
                var value = panel.AudioValue(i);
                Assert.GreaterOrEqual(label.fontSize, MapTopHud.MinReadableFont);
                Assert.AreEqual(panel.EffectsLabel.fontSize, label.fontSize, "same text size as the effects row");
                for (var n = 0; n < LongestLabels.Length; n++)
                {
                    label.text = LongestLabels[n];
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, LongestLabels[n] + " at " + screen);
                }

                for (var n = 0; n < LongestValues.Length; n++)
                {
                    value.text = LongestValues[n];
                    Assert.LessOrEqual(value.preferredWidth, value.rectTransform.rect.width + 0.5f, LongestValues[n] + " at " + screen);
                }

                var labelRight = label.rectTransform.offsetMin.x + label.rectTransform.rect.width;
                var valueLeft = audio.rect.width + value.rectTransform.anchoredPosition.x - value.rectTransform.rect.width;
                Assert.LessOrEqual(labelRight, valueLeft + 0.5f, "label and value side by side at " + screen);
            }

            // The Sound heading sits over the column, clear of the language heading.
            var sound = panel.SoundSectionRect;
            Assert.GreaterOrEqual(Left(sound, card), leftRight, "Sound heading over the right column at " + screen);
        }

        /// <summary>Distance from the card's left edge to the rect's left edge.</summary>
        static float Left(RectTransform rect, RectTransform card)
        {
            return rect.offsetMin.x + rect.anchorMin.x * card.rect.width;
        }

        static float Right(RectTransform rect, RectTransform card)
        {
            return rect.offsetMax.x + rect.anchorMax.x * card.rect.width;
        }

        /// <summary>Distance from the card's top edge to the rect's top edge (rows are top-anchored).</summary>
        static float Top(RectTransform rect)
        {
            return -rect.offsetMax.y;
        }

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
