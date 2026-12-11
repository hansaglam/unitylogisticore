using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Settings overlay opened from the top bar's gear. It holds the language choice
    /// (English, Türkçe, Deutsch), which used to be the editor's game-view locale menu, and the
    /// "Game guide" row that opens the first-run guide (<see cref="AppTutorial"/>) again, and the
    /// "Effects quality" row (Low, Medium, High; a tap moves to the next level) that the Facility's
    /// effects read (<see cref="FacilityEffectsSettings"/>, a local display preference on this device).
    /// A second column, "Sound", holds Music and Sound effects volume (a tap moves 0 → 25 → 50 → 75 → 100 %
    /// → 0, shown as "Off" at 0) and Vibration (On/Off), stored in <see cref="AudioPreferences"/> through the
    /// screen's <see cref="UiSoundPlayer"/> so they apply at once. The column sits beside the existing rows:
    /// every row keeps its size and the card keeps its height; only the card gets wider.
    /// Built on the screen's root canvas when first opened; a tap on the dimmed backdrop closes it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AppSettingsPanel : MonoBehaviour
    {
        public const string ObjectName = "SettingsPanel";
        public const string CardName = "SettingsCard";
        public const string CloseName = "SettingsClose";
        public const string GuideName = "SettingsGuide";
        public const string EffectsName = "SettingsEffects";
        public const string MusicName = "SettingsMusic";
        public const string SfxName = "SettingsSfx";
        public const string VibrationName = "SettingsVibration";

        /// <summary>The Sound column's rows, top to bottom.</summary>
        public const int AudioMusic = 0;
        public const int AudioSfx = 1;
        public const int AudioVibration = 2;
        public const int AudioRowCount = 3;

        static readonly string[] AudioNames = { MusicName, SfxName, VibrationName };
        static readonly string[] AudioKeys = { ShellContent.SettingsMusic, ShellContent.SettingsSfx, ShellContent.SettingsVibration };
        static readonly string[] AudioIcons = { UiIcons.Music, UiIcons.Volume, UiIcons.Vibration };

        /// <summary>Width of the effects level on the right of its row, in row heights.</summary>
        public const float EffectsValueRows = 2f;

        static readonly string[] QualityKeys =
        {
            ShellContent.SettingsEffectsLow,
            ShellContent.SettingsEffectsMedium,
            ShellContent.SettingsEffectsHigh
        };

        static readonly string[] Codes = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        static readonly string[] CodeKeys =
        {
            LocalizationContent.LanguageEnglish,
            LocalizationContent.LanguageTurkish,
            LocalizationContent.LanguageGerman
        };

        static readonly Color Backdrop = new Color(0f, 0f, 0f, 0.55f);
        static readonly Color Card = new Color(0.035f, 0.075f, 0.11f, 0.98f);
        static readonly Color Row = new Color(0.07f, 0.13f, 0.18f, 1f);

        Text _title;
        Text _section;
        readonly Button[] _languages = new Button[3];
        readonly Text[] _languageLabels = new Text[3];
        readonly Image[] _checks = new Image[3];
        Button _close;
        Button _guide;
        Text _guideLabel;
        Image _guideIcon;
        LocalizedString _guideSource;
        Button _effects;
        Text _effectsLabel;
        Text _effectsValue;
        Image _effectsIcon;
        LocalizedString _effectsSource;
        readonly LocalizedString[] _qualitySources = new LocalizedString[3];
        readonly string[] _qualityTexts = { string.Empty, string.Empty, string.Empty };
        FacilityEffectsSettings _effectsSettings;
        LocalizedString _titleSource;
        LocalizedString _sectionSource;
        readonly LocalizedString[] _languageSources = new LocalizedString[3];
        bool _built;
        string _painted;
        RectTransform _card;
        RectTransform _closeRect;
        Image _sectionIcon;
        readonly RectTransform[] _rows = new RectTransform[3];
        Vector2Int _fittedScreen;
        Text _soundSection;
        Image _soundIcon;
        LocalizedString _soundSource;
        readonly Button[] _audio = new Button[AudioRowCount];
        readonly Text[] _audioLabels = new Text[AudioRowCount];
        readonly Text[] _audioValues = new Text[AudioRowCount];
        readonly Image[] _audioIcons = new Image[AudioRowCount];
        readonly LocalizedString[] _audioSources = new LocalizedString[AudioRowCount];
        LocalizedString _onSource;
        LocalizedString _offSource;
        LocalizedString _percentSource;
        string _onText = string.Empty;
        string _offText = string.Empty;
        string _percentText = "{0}%";
        AudioPreferences _audioPreferences;

        public bool IsOpen => gameObject.activeSelf;
        public Button CloseButton => _close;
        public Button GuideButton => _guide;
        public string GuideText => _guideLabel != null ? _guideLabel.text : string.Empty;
        public Button EffectsButton => _effects;
        public string EffectsText => _effectsLabel != null ? _effectsLabel.text : string.Empty;
        public string EffectsValueText => _effectsValue != null ? _effectsValue.text : string.Empty;

        public Button AudioButton(int row) => row >= 0 && row < AudioRowCount ? _audio[row] : null;
        public string AudioText(int row) => row >= 0 && row < AudioRowCount && _audioLabels[row] != null ? _audioLabels[row].text : string.Empty;
        public string AudioValueText(int row) => row >= 0 && row < AudioRowCount && _audioValues[row] != null ? _audioValues[row].text : string.Empty;
        public string SoundText => _soundSection != null ? _soundSection.text : string.Empty;

        /// <summary>
        /// The audio choices Settings writes: the screen's sound player's, so music and effects change at once;
        /// a stand-alone instance over the same stored preference when the screen has no player.
        /// </summary>
        public AudioPreferences AudioPreferences
        {
            get
            {
                if (_audioPreferences == null)
                {
                    var player = UiSoundPlayer.For(this);
                    _audioPreferences = player != null ? player.Preferences : new AudioPreferences();
                }

                return _audioPreferences;
            }
        }

        /// <summary>Uses <paramref name="preferences"/> instead of the screen's (tests).</summary>
        internal void UseAudioPreferences(AudioPreferences preferences)
        {
            _audioPreferences = preferences;
            PaintAudio();
        }

        /// <summary>
        /// The Sound column's tap on <paramref name="row"/>: Music and Sound effects move to the next volume step,
        /// Vibration switches on or off. A short select sound confirms (at the new effects volume).
        /// </summary>
        public void CycleAudio(int row)
        {
            var preferences = AudioPreferences;
            switch (row)
            {
                case AudioMusic:
                    preferences.SetMusicVolume(AudioPreferences.NextStep(preferences.MusicPercent) / 100f);
                    break;
                case AudioSfx:
                    preferences.SetSfxVolume(AudioPreferences.NextStep(preferences.SfxPercent) / 100f);
                    break;
                case AudioVibration:
                    preferences.SetHaptics(!preferences.HapticsEnabled);
                    break;
                default:
                    return;
            }

            PaintAudio();
            UiSoundPlayer.Play(this, UiSoundCue.Select);
        }

        /// <summary>The effects quality in use (the stored choice, else the device default).</summary>
        public FacilityEffectsQuality EffectsQuality => EffectsSettings.Current;

        FacilityEffectsSettings EffectsSettings => _effectsSettings ??= new FacilityEffectsSettings();

        /// <summary>Uses <paramref name="settings"/> instead of the device's stored preference (tests).</summary>
        internal void UseEffectsSettings(FacilityEffectsSettings settings)
        {
            _effectsSettings = settings;
            PaintEffects();
        }

        /// <summary>Stores <paramref name="quality"/> as the effects level; the Facility picks it up within half a second.</summary>
        public void ChooseEffects(FacilityEffectsQuality quality)
        {
            EffectsSettings.Set(quality);
            PaintEffects();
            UiSoundPlayer.Play(this, UiSoundCue.Select);
        }

        /// <summary>The Effects quality row's tap: Low → Medium → High → Low.</summary>
        public void CycleEffects()
        {
            ChooseEffects(FacilityEffectsLevels.Next(EffectsQuality));
        }

        /// <summary>Closes Settings and opens the first-run guide on the same screen.</summary>
        public AppTutorial OpenGuide()
        {
            SetOpen(false);
            return AppTutorial.OpenOn(transform);
        }

        public Button Language(int index)
        {
            return index >= 0 && index < _languages.Length ? _languages[index] : null;
        }

        public static string LanguageCode(int index)
        {
            return index >= 0 && index < Codes.Length ? Codes[index] : LocaleCodes.English;
        }

        /// <summary>
        /// Opens the panel on the root canvas above <paramref name="anchor"/>, or closes it when it is open.
        /// </summary>
        public static AppSettingsPanel Toggle(Transform anchor)
        {
            var panel = FindOrCreate(anchor);
            if (panel == null)
                return null;

            panel.SetOpen(!panel.IsOpen);
            return panel;
        }

        public static AppSettingsPanel FindOrCreate(Transform anchor)
        {
            if (anchor == null)
                return null;

            var canvas = anchor.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : anchor.root;
            var existing = root.Find(ObjectName);
            if (existing != null && existing.TryGetComponent<AppSettingsPanel>(out var found))
                return found;

            var item = new GameObject(ObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(root, false);
            item.SetActive(false);
            var panel = item.AddComponent<AppSettingsPanel>();
            panel.BuildIfNeeded();
            return panel;
        }

        public void SetOpen(bool open)
        {
            BuildIfNeeded();
            if (open)
            {
                transform.SetAsLastSibling();
                Fit(Screen.width, Screen.height);
                Paint();
            }

            if (gameObject.activeSelf != open)
                gameObject.SetActive(open);
        }

        public void Choose(int index)
        {
            if (index < 0 || index >= Codes.Length)
                return;

            LocaleService.TrySelect(Codes[index]);
            Paint();
            UiSoundPlayer.Play(this, UiSoundCue.Select);
        }

        void OnEnable()
        {
            Subscribe(true);
            Paint();
        }

        void OnDisable()
        {
            Subscribe(false);
        }

        void LateUpdate()
        {
            if (_painted != LocaleService.CurrentCode)
                Paint();
            if (_fittedScreen.x != Screen.width || _fittedScreen.y != Screen.height)
                Fit(Screen.width, Screen.height);
        }

        public RectTransform CardRect => _card;

        internal RectTransform LanguageRow(int index) => index >= 0 && index < _rows.Length ? _rows[index] : null;
        internal RectTransform GuideRow => _guide != null ? (RectTransform)_guide.transform : null;
        internal RectTransform EffectsRow => _effects != null ? (RectTransform)_effects.transform : null;
        internal Text EffectsLabel => _effectsLabel;
        internal Text EffectsValue => _effectsValue;
        internal RectTransform AudioRow(int row) => row >= 0 && row < AudioRowCount && _audio[row] != null ? (RectTransform)_audio[row].transform : null;
        internal Text AudioLabel(int row) => row >= 0 && row < AudioRowCount ? _audioLabels[row] : null;
        internal Text AudioValue(int row) => row >= 0 && row < AudioRowCount ? _audioValues[row] : null;
        internal RectTransform SoundSectionRect => _soundSection != null ? _soundSection.rectTransform : null;

        /// <summary>One column's card width before the Sound column was added: the rows keep this width.</summary>
        internal static float ColumnCardWidth(float row)
        {
            return Mathf.Max(row * 8f, 360f);
        }

        /// <summary>
        /// Sizes the card from the screen's touch target so every row and the close button stay at
        /// least one touch target and the text stays readable; shrinks to fit very short screens.
        /// </summary>
        public void Fit(float screenWidth, float screenHeight)
        {
            BuildIfNeeded();
            _fittedScreen = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            var canvas = GetComponentInParent<Canvas>();
            var scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale < 0.0001f)
                scale = 1f;

            var canvasW = Mathf.Max(1f, screenWidth / scale);
            var canvasH = Mathf.Max(1f, screenHeight / scale);
            var touch = MapCommandLayout.TouchPixels(screenWidth, screenHeight) / scale;
            var row = Mathf.Max(touch, 48f);
            // title row + section line + three language rows + the guide row + the effects row + gaps and padding, in row units
            var units = 1f + 0.75f + 3f + 0.2f * 2f + 0.45f * 2f + 0.2f + 1f + 0.2f + 1f;
            if (row * units > canvasH * 0.94f)
                row = canvasH * 0.94f / units;
            var pad = row * 0.45f;
            var gap = row * 0.2f;
            var label = Mathf.Max(MapTopHud.MinReadableFont, Mathf.RoundToInt(row * 0.38f));
            var title = Mathf.Max(label + 2, Mathf.RoundToInt(row * 0.48f));
            var section = Mathf.Max(MapTopHud.MinReadableFont, label - 2);
            // Two columns (Language, guide and effects | Sound) of the width one column had, side by side.
            var cardW = Mathf.Min(canvasW * 0.9f, ColumnCardWidth(row) * 2f - pad);
            var cardH = row * units;
            var columnW = Mathf.Max(1f, (cardW - pad * 3f) * 0.5f);
            var leftRight = pad * 2f + columnW;
            var rightLeft = pad * 2f + columnW;

            _card.sizeDelta = new Vector2(cardW, cardH);
            _title.fontSize = title;
            Pin(_title.rectTransform, pad, -pad * 0.5f, -(row + pad * 0.5f), row);
            _closeRect.sizeDelta = new Vector2(row, row);
            _closeRect.anchoredPosition = new Vector2(-pad * 0.25f, -pad * 0.25f);
            var glyph = _closeRect.Find("Glyph") as RectTransform;
            if (glyph != null)
                glyph.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);

            var sectionTop = pad * 0.5f + row;
            var sectionH = row * 0.75f;
            var iconSize = sectionH * 0.6f;
            _sectionIcon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            _sectionIcon.rectTransform.anchoredPosition = new Vector2(pad, -(sectionTop + (sectionH - iconSize) * 0.5f));
            _section.fontSize = section;
            Pin(_section.rectTransform, pad + iconSize + pad * 0.5f, -sectionTop, -leftRight, sectionH);
            _soundIcon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            _soundIcon.rectTransform.anchoredPosition = new Vector2(rightLeft, -(sectionTop + (sectionH - iconSize) * 0.5f));
            _soundSection.fontSize = section;
            Pin(_soundSection.rectTransform, rightLeft + iconSize + pad * 0.5f, -sectionTop, -pad, sectionH);

            var rowsTop = sectionTop + sectionH + gap;
            for (var i = 0; i < _rows.Length; i++)
            {
                var rect = _rows[i];
                Place(rect, pad, leftRight, rowsTop + i * (row + gap), row);
                _languageLabels[i].fontSize = label;
                Pin(_languageLabels[i].rectTransform, pad, 0f, -(row * 0.9f), row, true);
                var check = _checks[i].rectTransform;
                check.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
                check.anchoredPosition = new Vector2(-pad * 0.6f, 0f);
            }

            // The guide row under the languages, a row and a gap further down.
            var guide = (RectTransform)_guide.transform;
            Place(guide, pad, leftRight, rowsTop + _rows.Length * (row + gap) + gap, row);
            _guideLabel.fontSize = label;
            Pin(_guideLabel.rectTransform, pad + row * 0.6f, 0f, -pad, row, true);
            var guideIcon = _guideIcon.rectTransform;
            guideIcon.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
            guideIcon.anchoredPosition = new Vector2(pad * 0.6f, 0f);

            // The effects row under the guide: label on the left, the current level on the right.
            var effects = (RectTransform)_effects.transform;
            Place(effects, pad, leftRight, rowsTop + _rows.Length * (row + gap) + gap + row + gap, row);
            _effectsLabel.fontSize = label;
            Pin(_effectsLabel.rectTransform, pad + row * 0.6f, 0f, -(row * EffectsValueRows + pad), row, true);
            _effectsValue.fontSize = label;
            var value = _effectsValue.rectTransform;
            value.sizeDelta = new Vector2(row * EffectsValueRows, row);
            value.anchoredPosition = new Vector2(-pad * 0.6f, 0f);
            var effectsIcon = _effectsIcon.rectTransform;
            effectsIcon.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
            effectsIcon.anchoredPosition = new Vector2(pad * 0.6f, 0f);

            // The Sound column: its rows level with the language rows, laid out like the effects row.
            for (var i = 0; i < AudioRowCount; i++)
            {
                var audio = (RectTransform)_audio[i].transform;
                Place(audio, rightLeft, pad, rowsTop + i * (row + gap), row);
                _audioLabels[i].fontSize = label;
                Pin(_audioLabels[i].rectTransform, pad + row * 0.6f, 0f, -(row * EffectsValueRows + pad), row, true);
                _audioValues[i].fontSize = label;
                var audioValue = _audioValues[i].rectTransform;
                audioValue.sizeDelta = new Vector2(row * EffectsValueRows, row);
                audioValue.anchoredPosition = new Vector2(-pad * 0.6f, 0f);
                var audioIcon = _audioIcons[i].rectTransform;
                audioIcon.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
                audioIcon.anchoredPosition = new Vector2(pad * 0.6f, 0f);
            }
        }

        /// <summary>A row under the card's top edge: <paramref name="left"/> and <paramref name="right"/> insets, <paramref name="top"/> down, <paramref name="height"/> tall.</summary>
        static void Place(RectTransform rect, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -(top + height));
            rect.offsetMax = new Vector2(-right, -top);
        }

        void BuildIfNeeded()
        {
            if (_built)
                return;

            _built = true;
            var font = ShellWidgets.Builtin();
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var backdrop = GetComponent<Image>();
            backdrop.color = Backdrop;
            backdrop.raycastTarget = true;
            var dismiss = gameObject.AddComponent<Button>();
            dismiss.transition = Selectable.Transition.None;
            // The backdrop and the card only route taps: they must not shrink when pressed.
            UiPressFeel.Skip(dismiss);
            dismiss.targetGraphic = backdrop;
            dismiss.onClick.AddListener(() => SetOpen(false));

            var card = Box(transform, CardName, Card);
            _card = card;
            // Opening fades the overlay in (Effects quality Low: at once).
            UiPanelFade.Attach(gameObject);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(520f, 380f);
            // The card swallows taps so only the backdrop closes the panel. A click bubbles up to the
            // nearest handler, so the card needs its own (inert) one or it would reach the backdrop.
            card.GetComponent<Image>().raycastTarget = true;
            var swallow = card.gameObject.AddComponent<Button>();
            swallow.transition = Selectable.Transition.None;
            UiPressFeel.Skip(swallow);
            swallow.navigation = new Navigation { mode = Navigation.Mode.None };
            swallow.targetGraphic = card.GetComponent<Image>();

            _title = Label(card, "Title", font, 30, FontStyle.Bold, MapHudPalette.Text);
            Pin(_title.rectTransform, 28f, -24f, -96f, 44f);
            _close = IconButton(card, CloseName, UiIcons.Get(UiIcons.Close));
            var closeRect = (RectTransform)_close.transform;
            _closeRect = closeRect;
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(64f, 64f);
            closeRect.anchoredPosition = new Vector2(-12f, -12f);
            _close.onClick.AddListener(() => SetOpen(false));

            var sectionIcon = Glyph(card, "LanguageIcon", UiIcons.Get(UiIcons.Language), MapHudPalette.Accent);
            _sectionIcon = sectionIcon;
            sectionIcon.rectTransform.anchorMin = new Vector2(0f, 1f);
            sectionIcon.rectTransform.anchorMax = new Vector2(0f, 1f);
            sectionIcon.rectTransform.pivot = new Vector2(0f, 1f);
            sectionIcon.rectTransform.sizeDelta = new Vector2(28f, 28f);
            sectionIcon.rectTransform.anchoredPosition = new Vector2(28f, -92f);
            _section = Label(card, "Section", font, 22, FontStyle.Normal, MapHudPalette.TextMuted);
            Pin(_section.rectTransform, 66f, -88f, -28f, 36f);

            for (var i = 0; i < Codes.Length; i++)
            {
                var row = Box(card, "Language" + i, Row);
                _rows[i] = row;
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.offsetMin = new Vector2(24f, 0f);
                row.offsetMax = new Vector2(-24f, 0f);
                row.sizeDelta = new Vector2(row.sizeDelta.x, 64f);
                row.anchoredPosition = new Vector2(0f, -136f - i * 76f);
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = row.GetComponent<Image>();
                var slot = i;
                button.onClick.AddListener(() => Choose(slot));
                _languages[i] = button;
                _languageLabels[i] = Label(row, "Label", font, 24, FontStyle.Bold, MapHudPalette.Text);
                Pin(_languageLabels[i].rectTransform, 20f, 0f, -72f, 64f, true);
                _checks[i] = Glyph(row, "Check", UiIcons.Get(UiIcons.Check), MapHudPalette.Accent);
                var checkRect = _checks[i].rectTransform;
                checkRect.anchorMin = new Vector2(1f, 0.5f);
                checkRect.anchorMax = new Vector2(1f, 0.5f);
                checkRect.pivot = new Vector2(1f, 0.5f);
                checkRect.sizeDelta = new Vector2(32f, 32f);
                checkRect.anchoredPosition = new Vector2(-20f, 0f);
            }

            var guideRow = Box(card, GuideName, Row);
            guideRow.anchorMin = new Vector2(0f, 1f);
            guideRow.anchorMax = new Vector2(1f, 1f);
            guideRow.pivot = new Vector2(0.5f, 1f);
            guideRow.offsetMin = new Vector2(24f, 0f);
            guideRow.offsetMax = new Vector2(-24f, 0f);
            guideRow.sizeDelta = new Vector2(guideRow.sizeDelta.x, 64f);
            guideRow.anchoredPosition = new Vector2(0f, -136f - Codes.Length * 76f - 12f);
            _guide = guideRow.gameObject.AddComponent<Button>();
            _guide.targetGraphic = guideRow.GetComponent<Image>();
            _guide.onClick.AddListener(() => OpenGuide());
            _guideIcon = Glyph(guideRow, "Icon", UiIcons.Get(UiIcons.Restore), MapHudPalette.Accent);
            var guideIconRect = _guideIcon.rectTransform;
            guideIconRect.anchorMin = new Vector2(0f, 0.5f);
            guideIconRect.anchorMax = new Vector2(0f, 0.5f);
            guideIconRect.pivot = new Vector2(0f, 0.5f);
            guideIconRect.sizeDelta = new Vector2(32f, 32f);
            guideIconRect.anchoredPosition = new Vector2(20f, 0f);
            _guideLabel = Label(guideRow, "Label", font, 24, FontStyle.Bold, MapHudPalette.Text);
            Pin(_guideLabel.rectTransform, 64f, 0f, -20f, 64f, true);

            var effectsRow = Box(card, EffectsName, Row);
            effectsRow.anchorMin = new Vector2(0f, 1f);
            effectsRow.anchorMax = new Vector2(1f, 1f);
            effectsRow.pivot = new Vector2(0.5f, 1f);
            effectsRow.offsetMin = new Vector2(24f, 0f);
            effectsRow.offsetMax = new Vector2(-24f, 0f);
            effectsRow.sizeDelta = new Vector2(effectsRow.sizeDelta.x, 64f);
            effectsRow.anchoredPosition = new Vector2(0f, -136f - Codes.Length * 76f - 12f - 76f);
            _effects = effectsRow.gameObject.AddComponent<Button>();
            _effects.targetGraphic = effectsRow.GetComponent<Image>();
            _effects.onClick.AddListener(CycleEffects);
            _effectsIcon = Glyph(effectsRow, "Icon", UiIcons.Get(UiIcons.Settings), MapHudPalette.Accent);
            var effectsIconRect = _effectsIcon.rectTransform;
            effectsIconRect.anchorMin = new Vector2(0f, 0.5f);
            effectsIconRect.anchorMax = new Vector2(0f, 0.5f);
            effectsIconRect.pivot = new Vector2(0f, 0.5f);
            effectsIconRect.sizeDelta = new Vector2(32f, 32f);
            effectsIconRect.anchoredPosition = new Vector2(20f, 0f);
            _effectsLabel = Label(effectsRow, "Label", font, 24, FontStyle.Bold, MapHudPalette.Text);
            Pin(_effectsLabel.rectTransform, 64f, 0f, -160f, 64f, true);
            _effectsValue = Label(effectsRow, "Value", font, 24, FontStyle.Bold, MapHudPalette.Accent);
            _effectsValue.alignment = TextAnchor.MiddleRight;
            var valueRect = _effectsValue.rectTransform;
            valueRect.anchorMin = new Vector2(1f, 0.5f);
            valueRect.anchorMax = new Vector2(1f, 0.5f);
            valueRect.pivot = new Vector2(1f, 0.5f);
            valueRect.sizeDelta = new Vector2(150f, 64f);
            valueRect.anchoredPosition = new Vector2(-20f, 0f);

            var soundIcon = Glyph(card, "SoundIcon", UiIcons.Get(UiIcons.Volume), MapHudPalette.Accent);
            _soundIcon = soundIcon;
            soundIcon.rectTransform.anchorMin = new Vector2(0f, 1f);
            soundIcon.rectTransform.anchorMax = new Vector2(0f, 1f);
            soundIcon.rectTransform.pivot = new Vector2(0f, 1f);
            soundIcon.rectTransform.sizeDelta = new Vector2(28f, 28f);
            _soundSection = Label(card, "SoundSection", font, 22, FontStyle.Normal, MapHudPalette.TextMuted);
            for (var i = 0; i < AudioRowCount; i++)
            {
                var audioRow = Box(card, AudioNames[i], Row);
                Place(audioRow, 24f, 24f, 136f + i * 76f, 64f);
                var button = audioRow.gameObject.AddComponent<Button>();
                button.targetGraphic = audioRow.GetComponent<Image>();
                var slot = i;
                button.onClick.AddListener(() => CycleAudio(slot));
                _audio[i] = button;
                _audioIcons[i] = Glyph(audioRow, "Icon", UiIcons.Get(AudioIcons[i]), MapHudPalette.Accent);
                var iconRect = _audioIcons[i].rectTransform;
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.sizeDelta = new Vector2(32f, 32f);
                iconRect.anchoredPosition = new Vector2(20f, 0f);
                _audioLabels[i] = Label(audioRow, "Label", font, 24, FontStyle.Bold, MapHudPalette.Text);
                Pin(_audioLabels[i].rectTransform, 64f, 0f, -160f, 64f, true);
                _audioValues[i] = Label(audioRow, "Value", font, 24, FontStyle.Bold, MapHudPalette.Accent);
                _audioValues[i].alignment = TextAnchor.MiddleRight;
                var audioValueRect = _audioValues[i].rectTransform;
                audioValueRect.anchorMin = new Vector2(1f, 0.5f);
                audioValueRect.anchorMax = new Vector2(1f, 0.5f);
                audioValueRect.pivot = new Vector2(1f, 0.5f);
                audioValueRect.sizeDelta = new Vector2(150f, 64f);
                audioValueRect.anchoredPosition = new Vector2(-20f, 0f);
            }

            _soundSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsSound);
            for (var i = 0; i < AudioRowCount; i++)
                _audioSources[i] = new LocalizedString(ShellContent.Table, AudioKeys[i]);
            _onSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsOn);
            _offSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsOff);
            _percentSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsPercent);

            _titleSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsTitle);
            _guideSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsGuide);
            _sectionSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsLanguage);
            for (var i = 0; i < CodeKeys.Length; i++)
                _languageSources[i] = new LocalizedString(ShellContent.Table, CodeKeys[i]);
            _effectsSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsEffects);
            for (var i = 0; i < QualityKeys.Length; i++)
                _qualitySources[i] = new LocalizedString(ShellContent.Table, QualityKeys[i]);
        }

        void Subscribe(bool on)
        {
            if (_titleSource == null)
                return;

            if (on)
            {
                _titleSource.StringChanged += OnTitle;
                _sectionSource.StringChanged += OnSection;
                _languageSources[0].StringChanged += OnEnglish;
                _languageSources[1].StringChanged += OnTurkish;
                _languageSources[2].StringChanged += OnGerman;
                _guideSource.StringChanged += OnGuide;
                _effectsSource.StringChanged += OnEffects;
                _qualitySources[0].StringChanged += OnQualityLow;
                _qualitySources[1].StringChanged += OnQualityMedium;
                _qualitySources[2].StringChanged += OnQualityHigh;
                _soundSource.StringChanged += OnSound;
                _audioSources[AudioMusic].StringChanged += OnMusic;
                _audioSources[AudioSfx].StringChanged += OnSfx;
                _audioSources[AudioVibration].StringChanged += OnVibration;
                _onSource.StringChanged += OnOn;
                _offSource.StringChanged += OnOff;
                _percentSource.StringChanged += OnPercent;
            }
            else
            {
                _titleSource.StringChanged -= OnTitle;
                _sectionSource.StringChanged -= OnSection;
                _languageSources[0].StringChanged -= OnEnglish;
                _languageSources[1].StringChanged -= OnTurkish;
                _languageSources[2].StringChanged -= OnGerman;
                _guideSource.StringChanged -= OnGuide;
                _effectsSource.StringChanged -= OnEffects;
                _qualitySources[0].StringChanged -= OnQualityLow;
                _qualitySources[1].StringChanged -= OnQualityMedium;
                _qualitySources[2].StringChanged -= OnQualityHigh;
                _soundSource.StringChanged -= OnSound;
                _audioSources[AudioMusic].StringChanged -= OnMusic;
                _audioSources[AudioSfx].StringChanged -= OnSfx;
                _audioSources[AudioVibration].StringChanged -= OnVibration;
                _onSource.StringChanged -= OnOn;
                _offSource.StringChanged -= OnOff;
                _percentSource.StringChanged -= OnPercent;
            }
        }

        void OnTitle(string value) => _title.text = value ?? string.Empty;
        void OnSection(string value) => _section.text = value ?? string.Empty;
        void OnEnglish(string value) => _languageLabels[0].text = value ?? string.Empty;
        void OnTurkish(string value) => _languageLabels[1].text = value ?? string.Empty;
        void OnGerman(string value) => _languageLabels[2].text = value ?? string.Empty;
        void OnGuide(string value) => _guideLabel.text = value ?? string.Empty;
        void OnEffects(string value) => _effectsLabel.text = value ?? string.Empty;
        void OnQualityLow(string value) => OnQuality(FacilityEffectsQuality.Low, value);
        void OnQualityMedium(string value) => OnQuality(FacilityEffectsQuality.Medium, value);
        void OnQualityHigh(string value) => OnQuality(FacilityEffectsQuality.High, value);

        void OnSound(string value) => _soundSection.text = value ?? string.Empty;
        void OnMusic(string value) => _audioLabels[AudioMusic].text = value ?? string.Empty;
        void OnSfx(string value) => _audioLabels[AudioSfx].text = value ?? string.Empty;
        void OnVibration(string value) => _audioLabels[AudioVibration].text = value ?? string.Empty;

        void OnOn(string value)
        {
            _onText = value ?? string.Empty;
            PaintAudio();
        }

        void OnOff(string value)
        {
            _offText = value ?? string.Empty;
            PaintAudio();
        }

        void OnPercent(string value)
        {
            _percentText = string.IsNullOrEmpty(value) ? "{0}%" : value;
            PaintAudio();
        }

        /// <summary>The Sound column's values: a volume as the language writes a percent ("Off" at 0), vibration On/Off.</summary>
        void PaintAudio()
        {
            if (_audioValues[0] == null)
                return;
            var preferences = AudioPreferences;
            _audioValues[AudioMusic].text = VolumeText(preferences.MusicPercent);
            _audioValues[AudioSfx].text = VolumeText(preferences.SfxPercent);
            _audioValues[AudioVibration].text = preferences.HapticsEnabled ? _onText : _offText;
        }

        string VolumeText(int percent)
        {
            if (percent <= 0)
                return _offText;
            return OverlayWidgets.Format(_percentText, percent.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        void OnQuality(FacilityEffectsQuality quality, string value)
        {
            _qualityTexts[(int)quality] = value ?? string.Empty;
            PaintEffects();
        }

        void PaintEffects()
        {
            if (_effectsValue == null)
                return;
            _effectsValue.text = _qualityTexts[(int)EffectsQuality];
        }

        void Paint()
        {
            if (!_built)
                return;

            var current = LocaleService.CurrentCode;
            for (var i = 0; i < Codes.Length; i++)
            {
                if (_checks[i] != null)
                    _checks[i].enabled = Codes[i] == current;
            }

            _painted = current;
            PaintEffects();
            PaintAudio();
        }

        static RectTransform Box(Transform parent, string name, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = MapHudGlyphs.Rounded();
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = true;
            return (RectTransform)item.transform;
        }

        static Image Glyph(Transform parent, string name, Sprite sprite, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        static Button IconButton(Transform parent, string name, Sprite sprite)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var face = item.GetComponent<Image>();
            face.color = new Color(1f, 1f, 1f, 0f);
            face.raycastTarget = true;
            var button = item.GetComponent<Button>();
            button.targetGraphic = face;
            var glyph = Glyph(item.transform, "Glyph", sprite, MapHudPalette.TextMuted);
            glyph.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            glyph.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            glyph.rectTransform.sizeDelta = new Vector2(32f, 32f);
            return button;
        }

        static Text Label(Transform parent, string name, Font font, int size, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// Top-stretched band: left inset, top offset, right inset (negative), height.
        /// With <paramref name="centered"/> the band fills its parent vertically instead.
        /// </summary>
        static void Pin(RectTransform rect, float left, float top, float right, float height, bool centered = false)
        {
            if (centered)
            {
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.offsetMin = new Vector2(left, 0f);
                rect.offsetMax = new Vector2(right, 0f);
                return;
            }

            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, top - height);
            rect.offsetMax = new Vector2(right, top);
        }
    }
}
