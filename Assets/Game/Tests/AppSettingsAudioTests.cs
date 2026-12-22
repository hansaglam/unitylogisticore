using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Settings → Sound: Music and Sound effects volume as sliders (15 Dec: any whole percent 0–100, "Off" at 0,
    /// the language's percent pattern from LocalizedFormatting, saved on release, a sample sound on releasing the
    /// effects slider only, no allocation while dragging) and Vibration (On/Off) in a second column beside the
    /// existing rows, stored as local display preferences; copy in English, Turkish and German; and at
    /// 2868×1320, 1920×1080 and 932×430 (the game's 1920×1080 match-0.5 canvas scale) the rows are one touch
    /// target tall (the slider's hit area is the whole row), sit inside the card beside (not over) the left
    /// column, the existing rows keep their height and width, the card keeps its height, and the longest label,
    /// value and the slider fit inside the row.
    /// </summary>
    public sealed class AppSettingsAudioTests
    {
        static readonly Vector2[] Screens = DailyLayoutTests.Screens;

        static readonly string[] LongestLabels = { "Sound effects", "Ses efektleri", "Soundeffekte", "Vibration", "Titreşim" };
        static readonly string[] LongestValues = { "100\u00A0%", "%100", "Kapalı", "Aus", "Off", "Açık" };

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
        public void Sliders_MoveInAnyStep_StoreClamped_AndSaveOnRelease()
        {
            var panel = Open(Screens[1]);
            Settle();
            var names = new[] { AppSettingsPanel.MusicName, AppSettingsPanel.SfxName, AppSettingsPanel.VibrationName };
            for (var i = 0; i < AppSettingsPanel.AudioRowCount; i++)
                Assert.AreEqual(names[i], panel.AudioRow(i).name);

            var music = panel.AudioSlider(AppSettingsPanel.AudioMusic);
            var sfx = panel.AudioSlider(AppSettingsPanel.AudioSfx);
            Assert.IsNotNull(music);
            Assert.IsNotNull(sfx);
            Assert.IsNull(panel.AudioSlider(AppSettingsPanel.AudioVibration));
            Assert.IsNull(panel.AudioButton(AppSettingsPanel.AudioMusic), "the volume rows are sliders, not step buttons");
            Assert.IsNotNull(panel.AudioButton(AppSettingsPanel.AudioVibration));
            foreach (var slider in new[] { music, sfx })
            {
                Assert.AreEqual(0f, slider.minValue);
                Assert.AreEqual(100f, slider.maxValue);
                Assert.IsTrue(slider.wholeNumbers);
                Assert.AreEqual(Slider.Direction.LeftToRight, slider.direction);
                Assert.IsTrue(slider.interactable);
            }

            Assert.AreEqual(75f, music.value, "music default");
            Assert.AreEqual(100f, sfx.value, "effects default");
            Assert.AreEqual("75%", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            Assert.AreEqual("100%", panel.AudioValueText(AppSettingsPanel.AudioSfx));
            Assert.AreEqual("On", panel.AudioValueText(AppSettingsPanel.AudioVibration));

            // Dragging: any step, applied and shown at once, nothing written to disk yet.
            var saves = _store.Saves;
            music.value = 37f;
            Assert.AreEqual(37, _store.Values[AudioPreferences.MusicKey]);
            Assert.AreEqual("37%", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            music.value = 42.6f;
            Assert.AreEqual(43, _store.Values[AudioPreferences.MusicKey], "whole percent");
            music.value = 0f;
            Assert.AreEqual(0, _store.Values[AudioPreferences.MusicKey]);
            Assert.AreEqual("Off", panel.AudioValueText(AppSettingsPanel.AudioMusic), "0 reads as Off");
            Assert.AreEqual(0f, panel.AudioPreferences.MusicVolume, "0 is off");
            music.value = 1f;
            Assert.AreEqual("1%", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            Assert.AreEqual(saves, _store.Saves, "no save while dragging");
            music.Release();
            Assert.AreEqual(saves + 1, _store.Saves, "saved once on release");

            // Out-of-range input is clamped.
            panel.SetVolume(AppSettingsPanel.AudioSfx, 150f);
            Assert.AreEqual(100, _store.Values[AudioPreferences.SfxKey]);
            panel.SetVolume(AppSettingsPanel.AudioSfx, -5f);
            Assert.AreEqual(0, _store.Values[AudioPreferences.SfxKey]);
            Assert.AreEqual("Off", panel.AudioValueText(AppSettingsPanel.AudioSfx));
            panel.SetVolume(AppSettingsPanel.AudioSfx, float.NaN);
            Assert.AreEqual(0, _store.Values[AudioPreferences.SfxKey]);

            // A stored value (an old 0/25/50/75/100 step or any slider value) shows on the slider when Settings opens.
            _store.Values[AudioPreferences.MusicKey] = 25;
            _store.Values[AudioPreferences.SfxKey] = 63;
            panel.SetOpen(false);
            panel.SetOpen(true);
            Assert.AreEqual(25f, music.value);
            Assert.AreEqual(63f, sfx.value);
            Assert.AreEqual("63%", panel.AudioValueText(AppSettingsPanel.AudioSfx));

            panel.AudioButton(AppSettingsPanel.AudioVibration).onClick.Invoke();
            Assert.AreEqual(0, _store.Values[AudioPreferences.HapticsKey]);
            Assert.AreEqual("Off", panel.AudioValueText(AppSettingsPanel.AudioVibration));
            panel.ToggleVibration();
            Assert.AreEqual("On", panel.AudioValueText(AppSettingsPanel.AudioVibration));
            Assert.IsTrue(panel.IsOpen, "choosing keeps Settings open");

            var writes = _store.Writes;
            panel.SetVolume(7, 50f);
            panel.SetVolume(AppSettingsPanel.AudioVibration, 50f);
            panel.ReleaseVolume(7);
            Assert.AreEqual(writes, _store.Writes, "other rows change nothing");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void PressOnTheIcon_DoesNotSnapToZero_ButTheTrackDoes(int screenIndex)
        {
            var panel = Open(Screens[screenIndex]);
            for (var i = 0; i < 2; i++)
            {
                var slider = panel.AudioSlider(i);
                var icon = panel.AudioRow(i).Find("Icon");
                var onIcon = RectTransformUtility.WorldToScreenPoint(null, icon.position);
                Assert.IsTrue(slider.LeftOfTrack(onIcon, null), "the icon is not part of the track at " + Screens[screenIndex]);
                var track = panel.AudioTrack(i);
                var onTrack = RectTransformUtility.WorldToScreenPoint(null, track.position);
                Assert.IsFalse(slider.LeftOfTrack(onTrack, null), "the track takes the press");
                var label = panel.AudioLabel(i).rectTransform;
                var onLabel = RectTransformUtility.WorldToScreenPoint(null, label.TransformPoint(label.rect.center));
                Assert.IsFalse(slider.LeftOfTrack(onLabel, null), "the row above the track takes the press");
            }
        }

        [Test]
        public void ClosingMidDrag_KeepsTheValue()
        {
            var panel = Open(Screens[1]);
            var saves = _store.Saves;
            panel.AudioSlider(AppSettingsPanel.AudioSfx).value = 58f;
            panel.SetOpen(false);
            Assert.AreEqual(saves + 1, _store.Saves, "saved when Settings closes during a drag");
            Assert.AreEqual(58, _store.Values[AudioPreferences.SfxKey]);
        }

        [Test]
        public void SampleSound_PlaysOnReleaseOnly_AtTheNewEffectsLevel()
        {
            var panel = Open(Screens[1]);
            var player = UiSoundPlayer.Attach(_root.transform);
            Assert.IsNotNull(player.Bank, "the shipped bank");
            player.UsePreferences(panel.AudioPreferences);
            player.SkipSettle();
            var sfx = panel.AudioSlider(AppSettingsPanel.AudioSfx);
            var music = panel.AudioSlider(AppSettingsPanel.AudioMusic);
            var plays = player.Plays;

            // Dragging the effects slider is silent.
            for (var v = 100; v >= 0; v -= 3)
                sfx.value = v;
            Assert.AreEqual(plays, player.Plays, "no sound while dragging");

            // Released at 0: the effects are off, so even the sample is silent.
            sfx.value = 0f;
            sfx.Release();
            Assert.AreEqual(plays, player.Plays, "0 mutes the sample too");

            // The music slider needs no sample: the music itself follows.
            music.value = 20f;
            music.Release();
            Assert.AreEqual(plays, player.Plays, "no sample for the music slider");

            sfx.value = 60f;
            Assert.AreEqual(plays, player.Plays);
            sfx.Release();
            Assert.AreEqual(plays + 1, player.Plays, "one sample on release");
            Assert.AreEqual(UiSoundCue.Select, player.ChromeCue);
            Assert.AreEqual(UiSoundMix.Gain(UiSoundCue.Select) * 0.6f, player.ChromeSource.volume, 0.0001f, "at the new level");
        }

        [Test]
        public void Dragging_DoesNotAllocate()
        {
            var panel = Open(Screens[1]);
            var music = panel.AudioSlider(AppSettingsPanel.AudioMusic);
            var sfx = panel.AudioSlider(AppSettingsPanel.AudioSfx);
            // Warm up: every value once, so the UI's dirty lists have grown.
            for (var warm = 0; warm < 2; warm++)
            {
                for (var v = 0; v <= 100; v++)
                {
                    music.value = v;
                    sfx.value = 100 - v;
                }
            }

            Assert.That(() =>
            {
                for (var v = 0; v <= 100; v++)
                {
                    music.value = v;
                    sfx.value = 100 - v;
                }
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void PercentText_PerLanguage_ForEveryStep()
        {
            var panel = Open(Screens[1]);
            Settle();
            var codes = new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };
            for (var c = 0; c < codes.Length; c++)
            {
                panel.Choose(c);
                Settle();
                Assert.AreEqual(codes[c], LocaleService.CurrentCode);
                for (var p = 1; p <= 100; p++)
                {
                    var expected = c == 0 ? p + "%" : c == 1 ? "%" + p : p + "\u00A0%";
                    Assert.AreEqual(expected, panel.VolumeText(p), codes[c] + " " + p);
                    var culture = LocalizedFormatting.CultureForLocale(codes[c]);
                    Assert.AreEqual(LocalizedFormatting.Percent(p / 100.0, culture, 0), panel.VolumeText(p), "the shared percent format");
                }

                Assert.AreEqual(c == 0 ? "Off" : c == 1 ? "Kapalı" : "Aus", panel.VolumeText(0));
            }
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
            panel.AudioSlider(AppSettingsPanel.AudioMusic).value = 75f;
            Assert.AreEqual("%75", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            panel.AudioSlider(AppSettingsPanel.AudioMusic).value = 50f;

            panel.Choose(2);
            Settle();
            Assert.AreEqual("Ton", panel.SoundText);
            Assert.AreEqual("Soundeffekte", panel.AudioText(AppSettingsPanel.AudioSfx));
            Assert.AreEqual("50\u00A0%", panel.AudioValueText(AppSettingsPanel.AudioMusic));
            Assert.AreEqual("Aus", panel.AudioValueText(AppSettingsPanel.AudioSfx));
            Assert.AreEqual("An", panel.AudioValueText(AppSettingsPanel.AudioVibration));
            panel.AudioSlider(AppSettingsPanel.AudioMusic).value = 75f;
            Assert.AreEqual("75\u00A0%", panel.AudioValueText(AppSettingsPanel.AudioMusic));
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
            // Full 44 pt rows (owner, 22 Dec) on a 16:9 phone: two such columns are wider than the card may be (90 % of the
            // screen), so there each takes half of it.
            oldRowWidth = Mathf.Min(oldRowWidth, (canvasW * 0.9f - pad * 3f) * 0.5f);
            // The rows' parent: the card's scrolled content, with the card's full logical size (owner, 21 Dec: the
            // card keeps to its frame between the top band and the tab bar, and its rows scroll under the title row).
            var card = panel.ContentRect;

            // The card keeps its height (the Sound column is shorter than the left one) and fits the screen. v2.0 G3:
            // every Account button past the first (a guest's Apple and Google above Delete account) adds a row and a
            // gap under the effects row's band; the shown card keeps to its frame and the rows scroll (cbd7752).
            var accountButtons = 0;
            for (var i = 0; i < AppSettingsPanel.AccountRowCount; i++)
                accountButtons += panel.AccountButton(i).gameObject.activeSelf ? 1 : 0;
            Assert.GreaterOrEqual(accountButtons, 1, "Delete account at least");
            // v2.0 B3 (341c4fe): the Notifications row sits under the effects row in the left column, in the first of
            // those extra bands, so there is always at least one (a player with Delete account alone included).
            Assert.IsTrue(panel.NotificationsRow.gameObject.activeSelf, "the Notifications row");
            var extraBands = Mathf.Max(accountButtons - 1, 1);
            var units = 1f + 0.75f + 3f + 0.2f * 2f + 0.45f * 2f + 0.2f + 1f + 0.2f + 1f + extraBands * 1.2f;
            Assert.AreEqual(row * units, card.rect.height, 0.5f, "card height at " + screen);
            Assert.AreEqual(Top(panel.EffectsRow) + row * 1.2f, Top(panel.NotificationsRow), 0.5f, "Notifications a row and a gap under Effects at " + screen);
            Assert.AreEqual(row, panel.NotificationsRow.rect.height, 0.5f);
            Assert.AreEqual(oldRowWidth, panel.NotificationsRow.rect.width, 0.5f, "Notifications row as wide as the others at " + screen);
            Assert.LessOrEqual(Top(panel.NotificationsRow) + row, card.rect.height + 0.5f, "inside the rows at " + screen);
            Assert.LessOrEqual(panel.CardRect.sizeDelta.y, canvasH * 0.94f + 0.5f);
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
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 0.5f, "label height at " + screen);

                var slider = panel.AudioSlider(i);
                if (slider == null)
                    continue;

                // The slider is the row itself: its hit area is the whole row (a full touch target), the row's
                // image takes the touch, and the track and thumb sit inside the row under the text.
                Assert.AreSame(audio, slider.transform, "the row is the slider");
                Assert.IsTrue(audio.GetComponent<Image>().raycastTarget, "the row takes the touch");
                var track = panel.AudioTrack(i);
                var thumb = panel.AudioThumb(i);
                Assert.IsFalse(track.GetComponent<Image>().raycastTarget);
                Assert.IsFalse(thumb.GetComponent<Image>().raycastTarget);
                var trackBottom = track.offsetMin.y;
                var trackTop = track.offsetMax.y;
                var thumbHalf = thumb.rect.width * 0.5f;
                var centre = (trackBottom + trackTop) * 0.5f;
                Assert.GreaterOrEqual(centre - thumbHalf, -0.5f, "thumb inside the row's bottom at " + screen);
                Assert.LessOrEqual(centre + thumbHalf, audio.rect.height - label.rectTransform.rect.height + 0.5f, "thumb under the text band at " + screen);
                Assert.GreaterOrEqual(track.offsetMin.x, 0f);
                Assert.LessOrEqual(track.offsetMax.x, 0f);
                Assert.Greater(track.rect.width, audio.rect.width * 0.6f, "a long track to drag at " + screen);
                Assert.GreaterOrEqual(thumb.rect.width, 14f, "a visible thumb at " + screen);
                Assert.AreEqual(thumb.rect.width, thumb.rect.height, 0.5f, "a round thumb");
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
