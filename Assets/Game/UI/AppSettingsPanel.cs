using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Settings, opened from the top bar's gear: a card on a dark scrim that lets the map show faintly
    /// (<see cref="OverlayWidgets.Dim"/>), between the top band and the tab bar (<see cref="Frame"/>), so nothing of it sits
    /// under the chips or the bar. A tap on the scrim closes it. The card is Fleet's panel glass with an opaque fill.
    /// Owner, 25 Dec: everything is in sight at once on a phone, in three columns of quiet rows on shared plates:
    /// - Language: the three languages in one segmented line; under it the Game guide (opens <see cref="AppTutorial"/>), the
    ///   Effects quality (a tap moves Low → Medium → High, <see cref="FacilityEffectsSettings"/>) and Notifications (B3).
    /// - Sound: Music and Sound effects as sliders (0–100 in any step, 0 is off) and Vibration, stored in
    ///   <see cref="AudioPreferences"/> through the screen's <see cref="UiSoundPlayer"/> so they apply at once. Letting go of
    ///   the Sound effects slider plays one sample; the value is saved on release. Dragging does not allocate: the percent
    ///   texts are made once per language. The whole row is the slider's hit area.
    /// - Account (İ9, v2.0 G3): Sign in with Apple and Google for a guest, Sign out for a linked player with the provider beside
    ///   the header, Restore purchases while a store is connected, and always last Delete account (the kit's irreversible
    ///   button), which opens <see cref="AccountDeletePanel"/> whatever <see cref="AccountFeatures.SignIn"/> says.
    /// Every row is a full touch target. A screen too narrow for three columns puts Account under Sound and scrolls.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AppSettingsPanel : MonoBehaviour
    {
        public const string ObjectName = "SettingsPanel";
        public const string CardName = "SettingsCard";
        public const string CloseName = "SettingsClose";
        /// <summary>The scrolling body under the title row (Fleet's list pattern) and the content it moves.</summary>
        public const string BodyName = "SettingsBody";
        public const string ContentName = "SettingsContent";
        public const string HelpName = "SettingsHelp";
        public const string GuideName = "SettingsGuide";
        public const string EffectsName = "SettingsEffects";
        public const string NotificationsName = "SettingsNotifications";
        public const string MusicName = "SettingsMusic";
        public const string SfxName = "SettingsSfx";
        public const string VibrationName = "SettingsVibration";
        public const string AccountSignOutName = "SettingsAccountSignOut";
        public const string AccountAppleName = "SettingsAccountApple";
        public const string AccountGoogleName = "SettingsAccountGoogle";
        public const string AccountRestoreName = "SettingsAccountRestore";
        public const string AccountStatusName = "SettingsAccountStatus";
        public const string AccountDeleteName = "SettingsAccountDelete";
        public const string AccountSectionName = "SettingsAccountSection";
        public const string AccountSectionIconName = "AccountIcon";

        /// <summary>
        /// The Account section's buttons (v2.0 G3): Sign out (a linked player), the İ9 delete button (everyone), and
        /// Sign in with Apple / with Google (a guest). The first and the last two follow <see cref="AccountFeatures.SignIn"/>.
        /// </summary>
        public const int AccountSignOutRow = 0;
        public const int AccountDeleteRow = 1;
        public const int AccountAppleRow = 2;
        public const int AccountGoogleRow = 3;

        /// <summary>"Restore purchases" (STORE_PURCHASE_CONTRACT §9): above Delete account while the device has a connected store.</summary>
        public const int AccountRestoreRow = 4;
        public const int AccountRowCount = 5;

        /// <summary>The Sound column's rows, top to bottom.</summary>
        public const int AudioMusic = 0;
        public const int AudioSfx = 1;
        public const int AudioVibration = 2;
        public const int AudioRowCount = 3;

        static readonly string[] AudioNames = { MusicName, SfxName, VibrationName };
        static readonly string[] AudioKeys = { ShellContent.SettingsMusic, ShellContent.SettingsSfx, ShellContent.SettingsVibration };
        static readonly string[] AudioIcons = { UiIcons.Music, UiIcons.Volume, UiIcons.Vibration };

        // The card's measures, in design points.
        public const float TitleBand = 46f;
        public const float CardPad = 12f;
        const float HelpWidth = 92f;
        const float HelpFace = 30f;
        public const float ColumnGap = 10f;
        public const float HeaderRow = 22f;
        /// <summary>The air between a header's line and what stands under it, part of <see cref="HeaderRow"/>.</summary>
        const float HeaderAir = 3f;
        public const float BlockGap = 4f;
        public const float BottomPad = 10f;
        /// <summary>The language line's drawn height; its cells take the touch at a full row.</summary>
        public const float SegmentHeight = 38f;
        /// <summary>A volume row: label and value over its slider. Two of them and Vibration end level with the first column.</summary>
        public const float VolumeRow = 68f;
        const float VolumeTextBand = 38f;
        const float VolumeTrackCentre = 20f;
        const float VolumeTrackThickness = 4f;
        const float VolumeThumb = 16f;
        const float VolumeValueWidth = 54f;
        /// <summary>A row's icon and text insets.</summary>
        const float RowPad = 10f;
        const float RowLabelLeft = RowPad + UiMetrics.IconRow + 8f;
        /// <summary>A column narrower than the first number drops to two columns; wider than the second it stops growing.</summary>
        public const float MinColumn = 190f;
        public const float MaxColumn = 236f;

        static readonly Color Track = new Color(0.16f, 0.24f, 0.31f, 1f);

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

        // Properties, not fields: the palette needs the engine, and the pure Measure/AccountLayout must not.
        /// <summary>The scrim around the card: dark, the map faintly visible through it (owner, 21 Dec).</summary>
        internal static Color Backdrop => OverlayWidgets.Dim;

        /// <summary>The card's fill: the Fleet glass colour made opaque, so the map never shows through the card.</summary>
        internal static Color CardFill => new Color(MapHudPalette.Glass.r, MapHudPalette.Glass.g, MapHudPalette.Glass.b, 1f);

        /// <summary>The card's own parts (Fleet's panel glass), named as <see cref="UiGlass"/> names them.</summary>
        public const string CardFillName = "Fill";
        public const string CardLineName = "Line";
        public const string CloseFaceName = "GlassFace";

        Text _title;
        Text _section;
        readonly Button[] _languages = new Button[3];
        readonly Text[] _languageLabels = new Text[3];
        readonly Image[] _checks = new Image[3];
        Button _close;
        Button _help;
        Button _guide;
        Text _guideLabel;
        Image _guideIcon;
        LocalizedString _guideSource;
        Button _effects;
        Text _effectsLabel;
        Text _effectsValue;
        Image _effectsIcon;
        // B3 (owner, 21 Dec): the notifications switch, the left column's row under Effects quality.
        Button _notify;
        Text _notifyLabel;
        Text _notifyValue;
        Image _notifyIcon;
        bool _paintedBlocked;
        bool _paintedEnabled;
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
        RectTransform _body;
        RectTransform _content;
        ScrollRect _scroll;
        RectMask2D _bodyMask;
        RectTransform _closeRect;
        Image _sectionIcon;
        /// <summary>The language rows: English, Türkçe, Deutsch.</summary>
        internal const int LanguageCount = 3;

        readonly RectTransform[] _rows = new RectTransform[LanguageCount];
        Image _languageTrack;
        RectTransform _generalPlate;
        RectTransform _soundPlate;
        RectTransform _accountPlate;
        readonly System.Collections.Generic.List<Image> _rules = new System.Collections.Generic.List<Image>();
        readonly Image[] _accountRules = new Image[AccountRowCount];
        Vector2Int _fittedScreen;
        Text _soundSection;
        Image _soundIcon;
        LocalizedString _soundSource;
        readonly Button[] _audio = new Button[AudioRowCount];
        readonly RectTransform[] _audioRows = new RectTransform[AudioRowCount];
        readonly UiVolumeSlider[] _sliders = new UiVolumeSlider[2];
        readonly RectTransform[] _tracks = new RectTransform[2];
        readonly RectTransform[] _handleAreas = new RectTransform[2];
        readonly RectTransform[] _handles = new RectTransform[2];
        readonly string[] _percentTexts = new string[AudioPreferences.MaxPercent + 1];
        string _percentCode;
        bool _volumeUnsaved;
        readonly Text[] _audioLabels = new Text[AudioRowCount];
        readonly Text[] _audioValues = new Text[AudioRowCount];
        readonly Image[] _audioIcons = new Image[AudioRowCount];
        readonly LocalizedString[] _audioSources = new LocalizedString[AudioRowCount];
        LocalizedString _onSource;
        LocalizedString _offSource;
        string _onText = string.Empty;
        string _offText = string.Empty;
        AudioPreferences _audioPreferences;
        readonly Button[] _account = new Button[AccountRowCount];
        readonly Text[] _accountLabels = new Text[AccountRowCount];
        readonly Image[] _accountIcons = new Image[AccountRowCount];
        IAccountAuthenticator _authenticator;
        ClientCommandAsyncInvoker _deleteInvoker;
        Text _accountSection;
        Image _accountSectionIcon;
        float _deleteUnit;
        Text _deleteReason;
        float _accountLeft;
        float _accountRight;
        float _accountTop;
        float _accountHeight;
        float _accountGap;
        float _accountSignInTop;
        float _accountHeaderLeft;
        RectTransform _accountStatus;
        Text _accountStatusLabel;
        Image _accountStatusIcon;
        bool _accountBusy;
        bool _accountFailed;
        int _accountBusyRow = -1;
        int _fittedAccountRows = -1;
        Rect _fittedSafe;
        float _cardUnit;
        RectTransform _closeFace;
        // The text sizes of the last Fit (0 before it): the panel owns them and puts them back (KeepTextSizes).
        int _titleSize;
        int _sectionSize;
        int _labelSize;

        public bool IsOpen => gameObject.activeSelf;
        public Button CloseButton => _close;
        /// <summary>Opens <see cref="HelpCard"/>: how to reach us, the player's number, the privacy policy.</summary>
        public Button HelpButton => _help;
        public Button GuideButton => _guide;
        public string GuideText => _guideLabel != null ? _guideLabel.text : string.Empty;
        public Button EffectsButton => _effects;
        public string EffectsText => _effectsLabel != null ? _effectsLabel.text : string.Empty;
        public string EffectsValueText => _effectsValue != null ? _effectsValue.text : string.Empty;

        /// <summary>The Vibration row's button (the volume rows are sliders: <see cref="AudioSlider"/>).</summary>
        public Button AudioButton(int row) => row >= 0 && row < AudioRowCount ? _audio[row] : null;

        /// <summary>The Music or Sound effects slider (null for Vibration).</summary>
        public UiVolumeSlider AudioSlider(int row) => row >= 0 && row < _sliders.Length ? _sliders[row] : null;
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
        /// A volume slider moved to <paramref name="value"/> (0–100): applies at once, unsaved until release, no
        /// sound while dragging. Rows other than Music and Sound effects are ignored.
        /// </summary>
        public void SetVolume(int row, float value)
        {
            if (row != AudioMusic && row != AudioSfx)
                return;
            var percent = AudioPreferences.ClampPercent(float.IsNaN(value) ? 0 : Mathf.RoundToInt(value));
            var preferences = AudioPreferences;
            if (row == AudioMusic)
                preferences.SetMusicPercent(percent, false);
            else
                preferences.SetSfxPercent(percent, false);
            _volumeUnsaved = true;
            if (_audioValues[row] != null)
                _audioValues[row].text = VolumeText(percent);
        }

        /// <summary>
        /// A volume slider let go: the value is saved, and the Sound effects slider plays one sample sound at the
        /// new level (silent at 0). The music needs none: it already follows the drag.
        /// </summary>
        public void ReleaseVolume(int row)
        {
            if (row != AudioMusic && row != AudioSfx)
                return;
            SaveVolume();
            if (row == AudioSfx)
                UiSoundPlayer.Play(this, UiSoundCue.Select);
        }

        /// <summary>
        /// B3: the notifications switch. On asks the system (at once when it was allowed before); off leaves every topic.
        /// The value shows the player's choice once the system answers. Blocked in the phone's own settings, the row says so
        /// and a tap goes there (phone notes, item 9).
        /// </summary>
        public void ToggleNotifications()
        {
            AppNotifications.Switch(_ =>
            {
                if (this != null)
                    PaintNotifications();
            });
            PaintNotifications();
            UiSoundPlayer.Play(this, UiSoundCue.Select);
        }

        void PaintNotifications()
        {
            _paintedBlocked = AppNotifications.BlockedByPhone;
            _paintedEnabled = AppNotifications.Enabled;
            if (_notifyValue != null)
                _notifyValue.text = _paintedBlocked ? FacilityHud.Lookup(ShellContent.Table, ShellContent.SettingsBlocked) : _paintedEnabled ? _onText : _offText;
            if (_notify != null)
                _notify.interactable = !AppNotifications.Asking;
            PlaceValues();
        }

        /// <summary>The Vibration row's tap: on ↔ off, confirmed with the select sound.</summary>
        public void ToggleVibration()
        {
            var preferences = AudioPreferences;
            preferences.SetHaptics(!preferences.HapticsEnabled);
            PaintAudio();
            UiSoundPlayer.Play(this, UiSoundCue.Select);
        }

        void SaveVolume()
        {
            if (!_volumeUnsaved)
                return;
            _volumeUnsaved = false;
            AudioPreferences.Save();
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

        /// <summary>Closes the panel on the root canvas above <paramref name="anchor"/> when it is open.</summary>
        public static void Close(Transform anchor)
        {
            var canvas = anchor != null ? anchor.GetComponentInParent<Canvas>() : null;
            var panel = canvas != null ? canvas.rootCanvas.transform.Find(ObjectName) : null;
            if (panel != null && panel.gameObject.activeSelf && panel.TryGetComponent<AppSettingsPanel>(out var settings))
                settings.SetOpen(false);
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

            // Closed in the middle of a drag: keep what was chosen. Saved here as well as in OnDisable, which
            // Unity skips in Edit mode; SaveVolume writes only an unsaved value, so it never saves twice.
            if (!open)
                SaveVolume();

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
            MapPackPurchase.ForgetRestore();
            MapPackPurchase.Changed -= OnStore;
            MapPackPurchase.Changed += OnStore;
            Paint();
        }

        void OnStore()
        {
            if (this != null)
                PaintAccount();
        }

        void OnDisable()
        {
            Subscribe(false);
            MapPackPurchase.Changed -= OnStore;
            // Closed in the middle of a drag: keep what was chosen.
            SaveVolume();
        }

        void LateUpdate()
        {
            if (_painted != LocaleService.CurrentCode)
                Paint();
            else
                KeepTextSizes();
            // The player may come back from the phone's settings with another answer.
            if (_paintedBlocked != AppNotifications.BlockedByPhone || _paintedEnabled != AppNotifications.Enabled)
                PaintNotifications();
            if (_fittedScreen.x != Screen.width || _fittedScreen.y != Screen.height)
                Fit(Screen.width, Screen.height);
        }

        /// <summary>
        /// An account button: the sign-in row (İ7; inactive while <see cref="AccountFeatures.SignIn"/> is off) or the
        /// delete button (İ9; always active).
        /// </summary>
        public Button AccountButton(int row) => row >= 0 && row < AccountRowCount ? _account[row] : null;
        public string AccountText(int row) => row >= 0 && row < AccountRowCount && _accountLabels[row] != null ? _accountLabels[row].text : string.Empty;
        internal RectTransform AccountRow(int row) => row >= 0 && row < AccountRowCount && _account[row] != null ? (RectTransform)_account[row].transform : null;

        /// <summary>The Account section header's text ("Account", "Hesap", "Konto").</summary>
        public string AccountSectionText => _accountSection != null ? _accountSection.text : string.Empty;
        internal RectTransform AccountSectionRect => _accountSection != null ? _accountSection.rectTransform : null;
        internal Text AccountDeleteLabel => _accountLabels[AccountDeleteRow];
        internal Text AccountSignOutLabel => _accountLabels[AccountSignOutRow];

        /// <summary>The status beside the Account header: the linked provider, or a short failure line; empty when hidden.</summary>
        public string AccountStatusText => _accountStatus != null && _accountStatus.gameObject.activeSelf ? _accountStatusLabel.text : string.Empty;
        internal RectTransform AccountStatusRect => _accountStatus;
        internal Text AccountStatusLabel => _accountStatusLabel;
        internal Text AccountSectionLabel => _accountSection;
        internal string NotifyLabelText => _notifyLabel != null ? _notifyLabel.text : string.Empty;

        /// <summary>
        /// The delete button's disabled-reason line (the kit's hidden "Reason" label, <see cref="UiButtons"/>): it keeps
        /// its own designed size, <see cref="UiType.Reason"/> at the button's unit, not one of the fitted sizes.
        /// </summary>
        internal Text AccountDeleteReason => _deleteReason;

        /// <summary>The delete button's reason line size: <see cref="UiType.Reason"/> at the unit the button was made at.</summary>
        internal int ReasonTextSize => _deleteUnit > 0f ? UiType.Reason.FontSize(_deleteUnit) : 0;

        /// <summary>The rows' text size from the last <see cref="Fit"/>: every row label, value and account button label.</summary>
        internal int RowTextSize => _labelSize;

        /// <summary>The section headers' text size from the last <see cref="Fit"/> (Language, Sound, Account).</summary>
        internal int SectionTextSize => _sectionSize;

        /// <summary>The title's text size from the last <see cref="Fit"/>.</summary>
        internal int TitleTextSize => _titleSize;

        IAccountAuthenticator Authenticator => _authenticator ??= new FirebaseAccountAuthenticator();

        /// <summary>Uses <paramref name="authenticator"/> and the delete <paramref name="invoker"/> instead of Firebase (tests).</summary>
        internal void UseAccount(IAccountAuthenticator authenticator, ClientCommandAsyncInvoker invoker)
        {
            _authenticator = authenticator;
            _deleteInvoker = invoker;
            PaintAccount();
        }

        /// <summary>Sign out's tap (a linked player): signs out and shows the guest's buttons again.</summary>
        public void AccountSignOut()
        {
            if (!AccountFeatures.SignIn || Authenticator.Link == AccountLink.None)
                return;
            Authenticator.SignOut();
            _accountFailed = false;
            PaintAccount();
        }

        /// <summary>
        /// Sign in with Apple's or Google's tap (a guest): one sign-in at a time, only with the provider's token source;
        /// a guest's company is linked, not replaced (<see cref="FirebaseAccountAuthenticator"/>). The tapped button says
        /// "Signing in…" meanwhile; a failure shows the short line beside the header, a cancel shows nothing.
        /// </summary>
        internal void AccountProviderSignIn(AccountProvider provider)
        {
            if (!AccountFeatures.SignIn || _accountBusy || Authenticator.Link != AccountLink.None || !Authenticator.IsAvailable(provider))
                return;
            _accountBusy = true;
            _accountFailed = false;
            _accountBusyRow = provider == AccountProvider.Apple ? AccountAppleRow : AccountGoogleRow;
            PaintAccount();
            Authenticator.SignIn(provider, OnAccountSignedIn);
        }

        void OnAccountSignedIn(AccountSignInResult result)
        {
            _accountBusy = false;
            _accountBusyRow = -1;
            if (this == null)
                return;
            // G2: the account already has a company: the player chooses; nothing is merged or deleted.
            if (result.CanSwitch)
            {
                _accountFailed = false;
                PaintAccount();
                AccountCollisionDialog.Open(transform, result, switched =>
                {
                    if (this != null)
                        PaintAccount();
                });
                return;
            }

            _accountFailed = !result.Succeeded && result.Outcome != AccountSignInOutcome.Cancelled;
            PaintAccount();
        }

        /// <summary>
        /// "Restore purchases": the store is asked once; the button itself says how it went. What comes back is shown as any
        /// other delivery (<see cref="MapPackCheckout"/>).
        /// </summary>
        public void AccountRestore()
        {
            MapPackPurchase.TryRestore();
            PaintAccount();
        }

        static bool CanRestore => MapPackShopRead.Front != null;

        static string RestoreKey()
        {
            switch (MapPackPurchase.Restoring)
            {
                case MapRestorePhase.Working: return OpsContent.StoreRestoreBusy;
                case MapRestorePhase.Done: return OpsContent.StoreRestoreDone;
                case MapRestorePhase.Nothing: return OpsContent.StoreRestoreNothing;
                case MapRestorePhase.Failed: return OpsContent.StoreRestoreFailed;
                default: return OpsContent.StoreRestore;
            }
        }

        static int[] ButtonOrder(AccountLink link)
        {
            var order = AccountButtonOrder(AccountFeatures.SignIn, link);
            if (!CanRestore)
                return order;
            var with = new int[order.Length + 1];
            System.Array.Copy(order, with, order.Length - 1);
            with[order.Length - 1] = AccountRestoreRow;
            with[order.Length] = AccountDeleteRow;
            return with;
        }

        /// <summary>The Account section's buttons below its header, top to bottom, for the flag and the link; Delete account last.</summary>
        internal static int[] AccountButtonOrder(bool flag, AccountLink link)
        {
            if (!flag)
                return new[] { AccountDeleteRow };
            if (link != AccountLink.None)
                return new[] { AccountSignOutRow, AccountDeleteRow };
            return new[] { AccountAppleRow, AccountGoogleRow, AccountDeleteRow };
        }

        /// <summary>The status key beside the Account header: the linked provider, else a failure; empty for none.</summary>
        internal static string AccountStatusKey(bool flag, AccountLink link, bool failed)
        {
            if (!flag)
                return string.Empty;
            switch (link)
            {
                case AccountLink.Apple:
                    return ShellContent.AccountLinkedApple;
                case AccountLink.Google:
                    return ShellContent.AccountLinkedGoogle;
                case AccountLink.Other:
                    return ShellContent.AccountLinkedOther;
            }

            return failed ? ShellContent.AccountSignInFailedShort : string.Empty;
        }

        /// <summary>
        /// The delete button's tap: opens the typed-confirmation dialog above Settings, for guests and signed-in
        /// players alike (İ9). The dialog sends deleteMyAccount once per confirmed tap; LIVE_HOLD answers it while
        /// live commands are off.
        /// </summary>
        public AccountDeletePanel AccountDelete()
        {
            var panel = AccountOverlay.FindOrCreate<AccountDeletePanel>(transform, AccountDeletePanel.ObjectName);
            if (panel == null)
                return null;
            var authenticator = Authenticator;
            panel.Use(_deleteInvoker, () =>
            {
                authenticator.SignOut();
                PaintAccount();
            });
            panel.SetOpen(true);
            return panel;
        }

        void PaintAccount()
        {
            if (_account[0] == null)
                return;
            var on = AccountFeatures.SignIn;
            var link = on ? Authenticator.Link : AccountLink.None;
            var order = ButtonOrder(link);
            for (var i = 0; i < AccountRowCount; i++)
                SetActive(_account[i].gameObject, System.Array.IndexOf(order, i) >= 0);
            Copy(_accountSection, ShellContent.AccountSection);
            Copy(_accountLabels[AccountDeleteRow], ShellContent.AccountDelete);
            Copy(_accountLabels[AccountSignOutRow], ShellContent.AccountSignOut);
            Copy(_accountLabels[AccountAppleRow], _accountBusyRow == AccountAppleRow ? ShellContent.SignInBusy : ShellContent.SignInApple);
            Copy(_accountLabels[AccountGoogleRow], _accountBusyRow == AccountGoogleRow ? ShellContent.SignInBusy : ShellContent.SignInGoogle);
            var restore = FacilityHud.Lookup(OpsContent.Table, RestoreKey());
            if (restore.Length > 0)
                _accountLabels[AccountRestoreRow].text = restore;
            _account[AccountRestoreRow].interactable = MapPackPurchase.Restoring != MapRestorePhase.Working;
            _account[AccountAppleRow].interactable = !_accountBusy && Authenticator.IsAvailable(AccountProvider.Apple);
            _account[AccountGoogleRow].interactable = !_accountBusy && Authenticator.IsAvailable(AccountProvider.Google);
            var status = AccountStatusKey(on, link, _accountFailed);
            SetActive(_accountStatus.gameObject, status.Length > 0);
            if (status.Length > 0)
            {
                Copy(_accountStatusLabel, status);
                _accountStatusIcon.sprite = UiIcons.Get(link != AccountLink.None ? UiIcons.Check : UiIcons.SignIn);
            }

            // A different number of rows changes the card's height: lay it out again.
            if (_fittedAccountRows >= 0 && order.Length != _fittedAccountRows && _fittedScreen.x > 0)
                Fit(_fittedScreen.x, _fittedScreen.y, _fittedSafe);
            else
                PlaceAccountButtons();
        }

        /// <summary>
        /// Places the Account section (<see cref="AccountLayout"/>): its rows on one plate, Delete account under them with a
        /// small gap, and the status in the header's line, from just after the header's text to the column's right edge. The
        /// header's width is measured in the current language, so this runs again when the copy changes
        /// (<see cref="PaintAccount"/>).
        /// </summary>
        void PlaceAccountButtons()
        {
            if (_accountHeight <= 0f || _account[AccountDeleteRow] == null)
                return;
            var headerEnd = _accountHeaderLeft + (_accountSection != null ? _accountSection.preferredWidth : 0f);
            var slots = AccountLayout(_card.sizeDelta.x, _accountLeft, _accountRight, headerEnd, _accountGap);
            var order = ButtonOrder(AccountFeatures.SignIn ? Authenticator.Link : AccountLink.None);
            var rows = order.Length - 1;
            for (var i = 0; i < rows; i++)
            {
                Place((RectTransform)_account[order[i]].transform, slots.DeleteLeft, slots.DeleteRight, _accountTop + i * _accountHeight, _accountHeight);
                _accountRules[order[i]].enabled = i > 0;
            }

            SetActive(_accountPlate.gameObject, rows > 0);
            Place(_accountPlate, slots.DeleteLeft, slots.DeleteRight, _accountTop, rows * _accountHeight);
            var delete = _accountTop + rows * _accountHeight + (rows > 0 ? _accountGap : 0f);
            Place((RectTransform)_account[AccountDeleteRow].transform, slots.DeleteLeft, slots.DeleteRight, delete, _accountHeight);
            if (_accountStatus != null)
                Place(_accountStatus, slots.SignInLeft, slots.SignInRight, _accountSignInTop, (HeaderRow - HeaderAir) * _cardUnit);
        }

        /// <summary>The Account section's two slots, as insets from the card's left and right edges.</summary>
        internal readonly struct AccountSlots
        {
            public readonly float SignInLeft;
            public readonly float SignInRight;
            public readonly float DeleteLeft;
            public readonly float DeleteRight;

            public AccountSlots(float signInLeft, float signInRight, float deleteLeft, float deleteRight)
            {
                SignInLeft = signInLeft;
                SignInRight = signInRight;
                DeleteLeft = deleteLeft;
                DeleteRight = deleteRight;
            }
        }

        /// <summary>
        /// Where the Account section's buttons go in a <paramref name="cardWidth"/> card whose Sound column runs from
        /// <paramref name="left"/> to <paramref name="right"/> (insets): plain arithmetic, so tests check it without
        /// Unity. The delete button always gets the whole column, with the flag on or off, so its label keeps the
        /// width that fits every language. The sign-in row shares the header's band instead: it starts a
        /// <paramref name="gap"/> after the header's text ends (<paramref name="headerEnd"/>, from the card's left edge)
        /// and runs to the column's right edge.
        /// </summary>
        internal static AccountSlots AccountLayout(float cardWidth, float left, float right, float headerEnd, float gap)
        {
            var signInLeft = Mathf.Clamp(headerEnd + gap, left, Mathf.Max(left, cardWidth - right - 1f));
            return new AccountSlots(signInLeft, right, left, right);
        }

        /// <summary>
        /// Canvas units per design point for the kit's delete button: the rows' own unit, so it is as tall as they are. Its label
        /// takes their text size (<paramref name="labelSize"/>, <see cref="UiType.Body"/>) instead of the kit's.
        /// </summary>
        internal static float DeleteButtonUnit(int labelSize)
        {
            return Mathf.Max(0.01f, labelSize / UiType.Body.Size);
        }

        /// <summary>
        /// Makes the delete button with the button kit at <paramref name="unit"/>: the kit takes its sizes when a
        /// button is made, so a screen whose scale changed gets a new one (as the Facility panels do).
        /// </summary>
        void BuildDeleteButton(float unit)
        {
            var old = _account[AccountDeleteRow];
            if (old != null)
            {
                var item = old.gameObject;
                if (Application.isPlaying)
                {
                    item.transform.SetParent(null, false);
                    Destroy(item);
                }
                else
                {
                    DestroyImmediate(item);
                }
            }

            _deleteUnit = unit;
            var button = UiButtons.Secondary(_content, AccountDeleteName, unit, true);
            button.onClick.AddListener(() => AccountDelete());
            _account[AccountDeleteRow] = button;
            var face = button.GetComponent<UiButtonFace>();
            var label = face.Label;
            _accountLabels[AccountDeleteRow] = label;
            if (_labelSize > 0)
                label.fontSize = _labelSize;
            _deleteReason = face.Reason;
            Copy(label, ShellContent.AccountDelete);
            PlaceAccountButtons();
        }

        static void SetActive(GameObject item, bool active)
        {
            if (item.activeSelf != active)
                item.SetActive(active);
        }

        public RectTransform CardRect => _card;

        /// <summary>The body's scroll (Fleet's list pattern): on when the rows are taller than the card's frame.</summary>
        internal ScrollRect BodyScroll => _scroll;

        /// <summary>The rows' parent: it has the card's full logical height and scrolls under the title row.</summary>
        internal RectTransform ContentRect => _content;

        /// <summary>The title band the body's mask keeps clear, from the card's top (canvas units).</summary>
        internal float VisibleTop => _bodyMask != null ? _bodyMask.padding.w : 0f;

        /// <summary>How far the rows scroll at most (canvas units): their height less the card's.</summary>
        internal float MaxScroll => _content != null && _card != null ? Mathf.Max(0f, _content.rect.height - _card.sizeDelta.y) : 0f;

        /// <summary>The card's opaque fill (the Fleet glass plate) and its border line.</summary>
        internal Image CardFillImage => _card != null ? _card.Find(CardFillName)?.GetComponent<Image>() : null;
        internal Image CardLineImage => _card != null ? _card.Find(CardLineName)?.GetComponent<Image>() : null;
        internal Text TitleLabel => _title;
        internal RectTransform CloseRect => _closeRect;

        /// <summary>
        /// Canvas units per design point for the card's glass (corner, line, shadow) and the close button's face: the
        /// card's rows are one touch target high, so a row is <see cref="UiMetrics.MinTouch"/> points.
        /// </summary>
        internal static float CardUnit(float row)
        {
            return Mathf.Max(0.01f, row / UiMetrics.MinTouch);
        }

        internal RectTransform LanguageRow(int index) => index >= 0 && index < _rows.Length ? _rows[index] : null;
        internal RectTransform GuideRow => _guide != null ? (RectTransform)_guide.transform : null;
        internal RectTransform EffectsRow => _effects != null ? (RectTransform)_effects.transform : null;
        internal RectTransform NotificationsRow => _notify != null ? (RectTransform)_notify.transform : null;
        internal Button NotificationsButton => _notify;
        internal string NotificationsText => _notifyLabel != null ? _notifyLabel.text : string.Empty;
        internal string NotificationsValueText => _notifyValue != null ? _notifyValue.text : string.Empty;
        internal Text EffectsLabel => _effectsLabel;
        internal Text EffectsValue => _effectsValue;
        internal RectTransform AudioRow(int row) => row >= 0 && row < AudioRowCount ? _audioRows[row] : null;
        internal RectTransform AudioTrack(int row) => row >= 0 && row < _tracks.Length ? _tracks[row] : null;
        internal RectTransform AudioThumb(int row) => row >= 0 && row < _handles.Length ? _handles[row] : null;
        internal Text AudioLabel(int row) => row >= 0 && row < AudioRowCount ? _audioLabels[row] : null;
        internal Text AudioValue(int row) => row >= 0 && row < AudioRowCount ? _audioValues[row] : null;
        internal RectTransform SoundSectionRect => _soundSection != null ? _soundSection.rectTransform : null;

        /// <summary>The card's measures for one screen, in canvas units (see <see cref="Measure"/>).</summary>
        internal readonly struct CardMeasure
        {
            /// <summary>Canvas units per design point.</summary>
            public readonly float Unit;
            public readonly int Columns;
            public readonly float ColumnWidth;

            public CardMeasure(float unit, int columns, float columnWidth)
            {
                Unit = unit;
                Columns = columns;
                ColumnWidth = columnWidth;
            }

            public float Row => UiMetrics.MinTouch * Unit;
            public float Pad => CardPad * Unit;
            public int Label => UiType.Body.FontSize(Unit);
            public int Title => UiType.PanelTitle.FontSize(Unit);
            public int Section => UiType.Section.FontSize(Unit);
            public float CardWidth => Pad * 2f + ColumnWidth * Columns + ColumnGap * Unit * (Columns - 1);

            /// <summary>A column's left edge, from the card's left edge.</summary>
            public float ColumnLeft(int column) => Pad + column * (ColumnWidth + ColumnGap * Unit);

            /// <summary>A column's inset from the card's right edge.</summary>
            public float ColumnRight(int column) => CardWidth - ColumnLeft(column) - ColumnWidth;

            /// <summary>The Account section's column: its own, or under Sound where there are two.</summary>
            public int AccountColumn => Columns - 1;

            /// <summary>The first and the Sound column's height: both end on the same line.</summary>
            public float ColumnHeight => (HeaderRow + UiMetrics.MinTouch * 4f + BlockGap) * Unit;

            /// <summary>Where the Account header's line starts, from the card's top.</summary>
            public float AccountTop => TitleBand * Unit + (Columns > 2 ? 0f : ColumnHeight + ColumnGap * Unit);

            /// <summary>The card's rows in full, with <paramref name="accountButtons"/> in the Account section (Delete account included).</summary>
            public float CardHeight(int accountButtons)
            {
                var account = HeaderRow + accountButtons * UiMetrics.MinTouch + (accountButtons > 1 ? BlockGap : 0f);
                return Mathf.Max(TitleBand * Unit + ColumnHeight, AccountTop + account * Unit) + BottomPad * Unit;
            }
        }

        /// <summary>
        /// The card's measures for a <paramref name="screenWidth"/> × <paramref name="screenHeight"/> screen whose root canvas has
        /// <paramref name="scale"/>, in a frame <paramref name="room"/> canvas units wide: plain arithmetic, so tests can check it.
        /// </summary>
        internal static CardMeasure Measure(float screenWidth, float screenHeight, float scale, float room)
        {
            if (scale < 0.0001f)
                scale = 1f;
            var unit = CardUnit(MapCommandLayout.TouchPixels(screenWidth, screenHeight) / scale);
            // Inside the frame, and as far from the screen's edges as the top chips are.
            var points = Mathf.Min(room, screenWidth / scale - UiMetrics.Edge * 2f * unit) / unit - CardPad * 2f;
            var third = (points - ColumnGap * 2f) / 3f;
            return third >= MinColumn
                ? new CardMeasure(unit, 3, Mathf.Min(MaxColumn, third) * unit)
                : new CardMeasure(unit, 2, Mathf.Max(1f, Mathf.Min(MaxColumn, (points - ColumnGap) * 0.5f)) * unit);
        }

        /// <summary>
        /// Sizes the card from the screen's touch target, so every row and the close button are one touch target high; a card
        /// taller than its frame scrolls under its title row.
        /// </summary>
        public void Fit(float screenWidth, float screenHeight)
        {
            var whole = new Rect(0f, 0f, screenWidth, screenHeight);
            var safe = Application.isPlaying
                && Mathf.RoundToInt(screenWidth) == Screen.width
                && Mathf.RoundToInt(screenHeight) == Screen.height
                    ? Screen.safeArea
                    : whole;
            Fit(screenWidth, screenHeight, safe);
        }

        /// <summary>
        /// The card's frame in screen pixels: Fleet's expanded panel frame (the map viewport under the top band and
        /// above the tab bar, a small inset in), so nothing of the card sits under the top chips or the tab bar.
        /// </summary>
        internal static Rect Frame(float screenWidth, float screenHeight, Rect safeArea)
        {
            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight))
                : safeArea;
            var metrics = MapCommandLayout.Evaluate(screenWidth, screenHeight, AppTabBarLayout.Above(screenWidth, screenHeight, safe), false);
            return MapManagementLayout.Expanded(metrics.Viewport, metrics.FontPixels);
        }

        /// <summary>Help stands left of the close button; its touch is a full row, its face the kit's.</summary>
        void FitHelp(float unit, float row, float top)
        {
            _help = UiButtons.AtUnit(_help, unit);
            var rect = (RectTransform)_help.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(HelpWidth * unit, HelpFace * unit);
            rect.anchoredPosition = new Vector2(-(CardPad - 7f) * unit - row - 2f * unit, -(top - HelpFace * unit) * 0.5f);
            Resize(HelpLabel, _sectionSize);
            Resize(HelpReason, _sectionSize);
            PaintHelp();
        }

        Text HelpLabel => _help != null ? _help.GetComponent<UiButtonFace>().Label : null;
        Text HelpReason => _help != null ? _help.GetComponent<UiButtonFace>().Reason : null;

        void PaintHelp()
        {
            var label = HelpLabel;
            if (label != null)
                label.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.HelpTitle);
        }

        public void Fit(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            _fittedScreen = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            _fittedSafe = safeArea;
            var canvas = GetComponentInParent<Canvas>();
            var scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale < 0.0001f)
                scale = 1f;

            var frame = Frame(screenWidth, screenHeight, safeArea);
            var measure = Measure(screenWidth, screenHeight, scale, frame.width / scale);
            var unit = measure.Unit;
            var row = measure.Row;
            var accountButtons = ButtonOrder(AccountFeatures.SignIn ? Authenticator.Link : AccountLink.None).Length;
            _fittedAccountRows = accountButtons;
            var cardH = measure.CardHeight(accountButtons);
            var shown = Mathf.Min(cardH, Mathf.Max(row * 2f, frame.height / scale));
            _card.sizeDelta = new Vector2(measure.CardWidth, shown);
            _card.anchoredPosition = (frame.center - new Vector2(screenWidth, screenHeight) * 0.5f) / scale;
            _content.offsetMin = new Vector2(0f, -cardH);
            _content.offsetMax = Vector2.zero;
            var scrolls = cardH > shown + 0.5f;
            _scroll.vertical = scrolls;
            _scroll.scrollSensitivity = row * 0.5f;
            if (!scrolls)
                _content.anchoredPosition = Vector2.zero;
            var top = TitleBand * unit;
            _bodyMask.padding = new Vector4(0f, 0f, 0f, top);
            FitGlass(unit);
            _titleSize = measure.Title;
            _sectionSize = measure.Section;
            _labelSize = measure.Label;
            ApplyTextSizes();

            Pin(_title.rectTransform, measure.Pad, 0f, -(row + UiMetrics.Edge * unit + HelpWidth * unit), top);
            FitHelp(unit, row, top);
            _closeRect.sizeDelta = new Vector2(row, row);
            _closeRect.anchoredPosition = new Vector2(-(CardPad - 7f) * unit, -(top - row) * 0.5f);
            var glyph = _closeRect.Find("Glyph") as RectTransform;
            if (glyph != null)
                glyph.sizeDelta = new Vector2(UiMetrics.IconNav * unit, UiMetrics.IconNav * unit);

            // Language: the header, the three languages in one line, then the guide, the effects and the notifications.
            var left = measure.ColumnLeft(0);
            var right = measure.ColumnRight(0);
            FitHeader(_sectionIcon, _section, left, right, top, unit);
            var y = top + HeaderRow * unit;
            var track = _languageTrack.rectTransform;
            Place(track, left, right, y, SegmentHeight * unit);
            const float inset = 2f;
            var cell = (measure.ColumnWidth - inset * 2f * unit) / _rows.Length;
            for (var i = 0; i < _rows.Length; i++)
            {
                var cellLeft = left + inset * unit + cell * i;
                Place(_rows[i], cellLeft, measure.CardWidth - cellLeft - cell, y, row);
                var under = row - SegmentHeight * unit;
                OverlayWidgets.Stretch(_checks[i].rectTransform);
                _checks[i].rectTransform.offsetMin = new Vector2(0f, under + inset * unit);
                _checks[i].rectTransform.offsetMax = new Vector2(0f, -inset * unit);
                OverlayWidgets.Stretch(_languageLabels[i].rectTransform);
                _languageLabels[i].rectTransform.offsetMin = new Vector2(0f, under);
            }

            y += row + BlockGap * unit;
            Place(_generalPlate, left, right, y, row * 3f);
            FitRow((RectTransform)_guide.transform, _guideIcon, _guideLabel, left, right, y, unit);
            FitRow((RectTransform)_effects.transform, _effectsIcon, _effectsLabel, left, right, y + row, unit);
            FitRow((RectTransform)_notify.transform, _notifyIcon, _notifyLabel, left, right, y + row * 2f, unit);

            // Sound: the two volumes, a taller row each, and Vibration.
            left = measure.ColumnLeft(1);
            right = measure.ColumnRight(1);
            FitHeader(_soundIcon, _soundSection, left, right, top, unit);
            y = top + HeaderRow * unit;
            var volume = VolumeRow * unit;
            Place(_soundPlate, left, right, y, volume * _sliders.Length + row);
            for (var i = 0; i < AudioRowCount; i++)
            {
                FitRow(_audioRows[i], _audioIcons[i], _audioLabels[i], left, right, y, unit);
                if (i >= _sliders.Length)
                    continue;
                var band = VolumeTextBand * unit;
                Place(_audioRows[i], left, right, y, volume);
                Pin(_audioLabels[i].rectTransform, RowLabelLeft * unit, 0f, -(RowPad + VolumeValueWidth) * unit, band);
                _audioIcons[i].rectTransform.anchoredPosition = new Vector2(RowPad * unit, (volume - band) * 0.5f);
                var value = _audioValues[i].rectTransform;
                value.anchorMin = value.anchorMax = value.pivot = Vector2.one;
                value.sizeDelta = new Vector2(VolumeValueWidth * unit, band);
                value.anchoredPosition = new Vector2(-RowPad * unit, 0f);
                FitSlider(i, unit);
                y += volume;
            }

            // Account: its header and status, the rows this player has, Delete account last (PlaceAccountButtons).
            _accountLeft = measure.ColumnLeft(measure.AccountColumn);
            _accountRight = measure.ColumnRight(measure.AccountColumn);
            _accountSignInTop = measure.AccountTop;
            _accountTop = _accountSignInTop + HeaderRow * unit;
            _accountHeight = row;
            _accountGap = BlockGap * unit;
            _accountHeaderLeft = _accountLeft + HeaderTextLeft * unit;
            FitHeader(_accountSectionIcon, _accountSection, _accountLeft, _accountRight, _accountSignInTop, unit);
            for (var i = 0; i < AccountRowCount; i++)
            {
                if (i != AccountDeleteRow)
                    FitRow((RectTransform)_account[i].transform, _accountIcons[i], _accountLabels[i], _accountLeft, _accountRight, _accountTop, unit);
            }

            Pin(_accountStatusLabel.rectTransform, (UiMetrics.IconInline + UiMetrics.GapIcon) * unit, 0f, 0f, row, true);
            _accountStatusIcon.rectTransform.sizeDelta = new Vector2(UiMetrics.IconInline * unit, UiMetrics.IconInline * unit);
            _accountStatusIcon.rectTransform.anchoredPosition = Vector2.zero;
            for (var i = 0; i < _rules.Count; i++)
            {
                var rule = _rules[i].rectTransform;
                rule.offsetMin = new Vector2(RowLabelLeft * unit, -UiMetrics.LineWidth * unit);
                rule.offsetMax = new Vector2(-RowPad * unit, 0f);
            }

            PlaceValues();
            var deleteUnit = DeleteButtonUnit(_labelSize);
            if (Mathf.Abs(deleteUnit - _deleteUnit) > 0.0005f)
                BuildDeleteButton(deleteUnit);
            else
                PlaceAccountButtons();
        }

        /// <summary>A section header's text, after its icon.</summary>
        const float HeaderTextLeft = 2f + UiMetrics.IconRow + 6f;

        static void FitHeader(Image icon, Text text, float left, float right, float top, float unit)
        {
            var size = UiMetrics.IconRow * unit;
            var height = HeaderRow * unit;
            icon.rectTransform.sizeDelta = new Vector2(size, size);
            icon.rectTransform.anchoredPosition = new Vector2(left + 2f * unit, -(top + (height - HeaderAir * unit - size) * 0.5f));
            Pin(text.rectTransform, left + HeaderTextLeft * unit, -top, -right, height - HeaderAir * unit);
        }

        /// <summary>A row on its column's plate: the icon, then the label. A value takes its width from the label (<see cref="PlaceValues"/>).</summary>
        static void FitRow(RectTransform rect, Image icon, Text label, float left, float right, float top, float unit)
        {
            Place(rect, left, right, top, UiMetrics.MinTouch * unit);
            icon.rectTransform.sizeDelta = new Vector2(UiMetrics.IconRow * unit, UiMetrics.IconRow * unit);
            icon.rectTransform.anchoredPosition = new Vector2(RowPad * unit, 0f);
            Pin(label.rectTransform, RowLabelLeft * unit, 0f, -RowPad * unit, UiMetrics.MinTouch * unit, true);
        }

        /// <summary>The values at the right of their rows take what their text needs; the label gets the rest.</summary>
        void PlaceValues()
        {
            if (_cardUnit <= 0f || _labelSize <= 0)
                return;
            PlaceValue(_effectsLabel, _effectsValue);
            PlaceValue(_notifyLabel, _notifyValue);
            PlaceValue(_audioLabels[AudioVibration], _audioValues[AudioVibration]);
        }

        void PlaceValue(Text label, Text value)
        {
            var width = Mathf.Ceil(value.preferredWidth) + 1f;
            var rect = value.rectTransform;
            rect.sizeDelta = new Vector2(width, UiMetrics.MinTouch * _cardUnit);
            rect.anchoredPosition = new Vector2(-RowPad * _cardUnit, 0f);
            label.rectTransform.offsetMax = new Vector2(-(RowPad + UiMetrics.GapIcon) * _cardUnit - width, 0f);
        }

        /// <summary>
        /// Fits the card's glass and the close button's glass face to <paramref name="unit"/>: corners, line and shadow
        /// keep their points (<see cref="UiGlass.Refit"/>), the face is the kit's 30 pt icon-button box.
        /// </summary>
        void FitGlass(float unit)
        {
            if (Mathf.Abs(unit - _cardUnit) < 0.0005f)
                return;
            _cardUnit = unit;
            UiGlass.Refit(_card, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, unit);
            UiGlass.Refit(_generalPlate, UiMetrics.RadiusCard, 0f, 0f, unit);
            UiGlass.Refit(_soundPlate, UiMetrics.RadiusCard, 0f, 0f, unit);
            UiGlass.Refit(_accountPlate, UiMetrics.RadiusCard, 0f, 0f, unit);
            UiShapes.Round(_languageTrack, UiShapes.Fill(), UiMetrics.RadiusIconButton * unit);
            for (var i = 0; i < _checks.Length; i++)
                UiShapes.Round(_checks[i], UiShapes.Fill(), (UiMetrics.RadiusIconButton - 2f) * unit);
            if (_closeFace == null)
                return;
            var box = UiMetrics.IconButtonBox * unit;
            _closeFace.sizeDelta = new Vector2(box, box);
            var plate = _closeFace.GetComponent<Image>();
            if (plate != null)
                plate.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, UiMetrics.RadiusIconButton * unit);
            var line = _closeFace.Find(CardLineName);
            var lineImage = line != null ? line.GetComponent<Image>() : null;
            if (lineImage != null)
                lineImage.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, UiMetrics.RadiusIconButton * unit);
        }

        /// <summary>
        /// Puts the sizes of the last <see cref="Fit"/> back on every text of the panel and, when one had changed, places
        /// the account buttons again (the sign-in row starts after the header's measured text). A safety net: where the
        /// map shell is the root canvas Settings sits on (Edit Mode fixtures), its relayout (<c>MapCommandShell.Place</c>,
        /// run on a language change) set every Text under it to the map's canvas font, about 37 pt at 1920 × 1080, and
        /// made "Çıkış yap", "Konto löschen" and the "Hesap" header 37 pt (owner's run, 21 Dec). The shell now skips
        /// Settings (<c>OnRootOverlay</c>); this puts the sizes back after any other outside change. <see cref="Paint"/>
        /// (the language tap) and every <see cref="LateUpdate"/> run it; it allocates nothing and Text ignores a size
        /// it already has.
        /// </summary>
        internal void KeepTextSizes()
        {
            if (ApplyTextSizes())
                PlaceAccountButtons();
        }

        /// <summary>Sets every text of the panel to its size from the last <see cref="Fit"/>; true when one had changed.</summary>
        bool ApplyTextSizes()
        {
            if (_labelSize <= 0 || !_built)
                return false;
            var changed = Resize(_title, _titleSize);
            changed |= Resize(_section, _sectionSize);
            changed |= Resize(_soundSection, _sectionSize);
            changed |= Resize(_accountSection, _sectionSize);
            for (var i = 0; i < _languageLabels.Length; i++)
                changed |= Resize(_languageLabels[i], _sectionSize);
            changed |= Resize(_guideLabel, _labelSize);
            changed |= Resize(_effectsLabel, _labelSize);
            changed |= Resize(_effectsValue, _labelSize);
            changed |= Resize(_notifyLabel, _labelSize);
            changed |= Resize(_notifyValue, _labelSize);
            for (var i = 0; i < AudioRowCount; i++)
            {
                changed |= Resize(_audioLabels[i], _labelSize);
                changed |= Resize(_audioValues[i], _labelSize);
            }

            // The delete button's label too: the kit made it at this size (DeleteButtonUnit), the shell's relayout does not keep it.
            for (var i = 0; i < AccountRowCount; i++)
                changed |= Resize(_accountLabels[i], _labelSize);
            changed |= Resize(_accountStatusLabel, _sectionSize);
            changed |= Resize(HelpLabel, _sectionSize);
            // Never shown on this button; kept in step with the panel's sizes all the same.
            Resize(HelpReason, _sectionSize);

            // The button's reason line keeps the kit's designed size at the button's unit; it is under the delete
            // button, so it does not move the account row (no relayout for it).
            if (ReasonTextSize > 0)
                Resize(_deleteReason, ReasonTextSize);
            return changed;
        }

        static bool Resize(Text text, int size)
        {
            if (text == null || text.fontSize == size)
                return false;
            text.fontSize = size;
            return true;
        }

        /// <summary>The slider of volume row <paramref name="index"/>: from the label's left edge to the value's right edge, under the text.</summary>
        void FitSlider(int index, float unit)
        {
            var left = RowLabelLeft * unit;
            var right = RowPad * unit;
            var centre = VolumeTrackCentre * unit;
            var thumb = VolumeThumb * unit;
            Band(_tracks[index], left, right, centre, VolumeTrackThickness * unit);
            Band(_handleAreas[index], left + thumb * 0.5f, right + thumb * 0.5f, centre, thumb);
            _handles[index].sizeDelta = new Vector2(thumb, 0f);
            UiShapes.Round(_tracks[index].GetComponent<Image>(), UiShapes.Fill(), VolumeTrackThickness * 0.5f * unit);
            UiShapes.Round(_sliders[index].fillRect.GetComponent<Image>(), UiShapes.Fill(), VolumeTrackThickness * 0.5f * unit);
            UiShapes.Round(_handles[index].GetComponent<Image>(), UiShapes.Fill(), thumb * 0.5f);
        }

        /// <summary>A bottom-anchored horizontal band: insets from the row's sides, centred <paramref name="centre"/> above its bottom.</summary>
        static void Band(RectTransform rect, float left, float right, float centre, float height)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, centre - height * 0.5f);
            rect.offsetMax = new Vector2(-right, centre + height * 0.5f);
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

            // The card: Fleet's panel glass (shadow, fill, line, top light) with an opaque fill. Its own image is clear
            // and only takes taps; Fit refits the glass to the screen.
            var card = Box(transform, CardName, OverlayWidgets.Clear);
            _card = card;
            MapPanelCover.Mark(card);
            BuildGlass(card, 1f);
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

            // Owner, 21 Dec: the card sits between the top band and the tab bar like Fleet's card, so on a short
            // screen its rows scroll under the fixed title row, as Fleet's list does. The body covers the whole card
            // and its mask's top padding keeps the title band clear, so every row keeps its place from the card's top.
            _body = Box(card, BodyName, OverlayWidgets.Clear);
            _body.anchorMin = Vector2.zero;
            _body.anchorMax = Vector2.one;
            _body.offsetMin = Vector2.zero;
            _body.offsetMax = Vector2.zero;
            _body.GetComponent<Image>().raycastTarget = true;
            _bodyMask = _body.gameObject.AddComponent<RectMask2D>();
            var contentObject = new GameObject(ContentName, typeof(RectTransform));
            contentObject.hideFlags = HideFlags.DontSave;
            contentObject.transform.SetParent(_body, false);
            _content = (RectTransform)contentObject.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = new Vector2(0f, -380f);
            _content.offsetMax = Vector2.zero;
            _scroll = _body.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = _body;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = true;
            var body = _content;

            // The title row as on Fleet: the title in the panel-title style on the left, the close button on the right.
            _title = Label(card, "Title", UiFonts.For(UiType.PanelTitle.SemiBold), 30, FontStyle.Normal, UiType.PanelTitle.Color);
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
            _closeFace = CloseFace(_close.transform, 1f);
            _help = UiButtons.Secondary(card, HelpName, 1f);
            _help.onClick.AddListener(() => HelpCard.Open(transform));

            // The plates first: the rows of a column lie on them. Fit places and sizes everything.
            _languageTrack = UiGlass.Badge(body, "LanguageTrack", 1f, out _).GetComponent<Image>();
            _generalPlate = UiGlass.Card(body, "GeneralPlate", 1f, out _);
            _soundPlate = UiGlass.Card(body, "SoundPlate", 1f, out _);
            _accountPlate = UiGlass.Card(body, "AccountPlate", 1f, out _);

            _sectionIcon = Header(body, "LanguageIcon", UiIcons.Language, "Section", out _section);
            for (var i = 0; i < Codes.Length; i++)
            {
                var cell = Box(body, "Language" + i, OverlayWidgets.Clear);
                _rows[i] = cell;
                // The language in use: its cell is lit, as an open part's is in the Shop's line.
                _checks[i] = OverlayWidgets.Image(cell, "Check", MapHudPalette.CyanFill, false, false);
                OverlayWidgets.Stretch(_checks[i].rectTransform);
                var button = cell.gameObject.AddComponent<Button>();
                button.targetGraphic = cell.GetComponent<Image>();
                var slot = i;
                button.onClick.AddListener(() => Choose(slot));
                _languages[i] = button;
                _languageLabels[i] = Label(cell, "Label", UiFonts.SemiBold, 24, FontStyle.Normal, MapHudPalette.InkSecondary);
                _languageLabels[i].alignment = TextAnchor.MiddleCenter;
            }

            _guide = RowButton(body, GuideName, UiIcons.Restore, false, () => OpenGuide(), out _guideIcon, out _guideLabel);
            _effects = RowButton(body, EffectsName, UiIcons.Settings, true, CycleEffects, out _effectsIcon, out _effectsLabel);
            _effectsValue = Value(_effects.transform);
            _notify = RowButton(body, NotificationsName, UiIcons.Notifications, true, ToggleNotifications, out _notifyIcon, out _notifyLabel);
            _notifyValue = Value(_notify.transform);

            _soundIcon = Header(body, "SoundIcon", UiIcons.Volume, "SoundSection", out _soundSection);
            for (var i = 0; i < AudioRowCount; i++)
            {
                if (i < _sliders.Length)
                {
                    _audioRows[i] = RowBox(body, AudioNames[i], AudioIcons[i], i > 0, out _audioIcons[i], out _audioLabels[i]);
                    BuildSlider(_audioRows[i], i);
                }
                else
                {
                    _audio[i] = RowButton(body, AudioNames[i], AudioIcons[i], true, ToggleVibration, out _audioIcons[i], out _audioLabels[i]);
                    _audioRows[i] = (RectTransform)_audio[i].transform;
                }

                _audioValues[i] = Value(_audioRows[i]);
            }

            // İ9 Account section: the rows this player has (behind the sign-in flag and the store) and the always-shown
            // delete button from the button kit.
            _accountSectionIcon = Header(body, AccountSectionIconName, UiIcons.StaffManager, AccountSectionName, out _accountSection);
            AccountRowButton(body, AccountSignOutRow, AccountSignOutName, UiIcons.SignOut, () => AccountSignOut());
            AccountRowButton(body, AccountAppleRow, AccountAppleName, UiIcons.SignIn, () => AccountProviderSignIn(AccountProvider.Apple));
            AccountRowButton(body, AccountGoogleRow, AccountGoogleName, UiIcons.SignIn, () => AccountProviderSignIn(AccountProvider.Google));
            AccountRowButton(body, AccountRestoreRow, AccountRestoreName, UiIcons.Restore, AccountRestore);
            // The status beside the header: an icon and a line, not a button.
            _accountStatus = Box(body, AccountStatusName, OverlayWidgets.Clear);
            _accountStatus.GetComponent<Image>().raycastTarget = false;
            _accountStatusIcon = RowIcon(_accountStatus, UiIcons.Check);
            _accountStatusIcon.color = MapHudPalette.Cyan;
            _accountStatusLabel = Label(_accountStatus, "Label", UiFonts.Regular, 24, FontStyle.Normal, MapHudPalette.InkSecondary);
            _accountStatus.gameObject.SetActive(false);
            // Made again at the rows' size by the first Fit.
            BuildDeleteButton(DeleteButtonUnit(24));

            _soundSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsSound);
            for (var i = 0; i < AudioRowCount; i++)
                _audioSources[i] = new LocalizedString(ShellContent.Table, AudioKeys[i]);
            _onSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsOn);
            _offSource = new LocalizedString(ShellContent.Table, ShellContent.SettingsOff);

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
            }
        }

        void OnTitle(string value)
        {
            _title.text = value ?? string.Empty;
            PaintHelp();
        }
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

        /// <summary>
        /// The Sound column's values and slider positions: a volume as the language writes a percent ("Off" at 0),
        /// vibration On/Off.
        /// </summary>
        void PaintAudio()
        {
            if (_audioValues[0] == null)
                return;
            PreparePercentTexts();
            var preferences = AudioPreferences;
            var music = preferences.MusicPercent;
            var sfx = preferences.SfxPercent;
            _audioValues[AudioMusic].text = VolumeText(music);
            _audioValues[AudioSfx].text = VolumeText(sfx);
            _audioValues[AudioVibration].text = preferences.HapticsEnabled ? _onText : _offText;
            PaintNotifications();
            _sliders[AudioMusic].SetValueWithoutNotify(music);
            _sliders[AudioSfx].SetValueWithoutNotify(sfx);
        }

        /// <summary>
        /// The 100 percent texts of the current language (LocalizedFormatting: "75%", "%75", "75 %"), made when the
        /// language changes so a drag only picks one.
        /// </summary>
        void PreparePercentTexts()
        {
            var code = LocaleService.CurrentCode;
            if (_percentCode == code)
                return;
            _percentCode = code;
            var culture = LocalizedFormatting.CultureForLocale(code);
            for (var i = 1; i < _percentTexts.Length; i++)
                _percentTexts[i] = LocalizedFormatting.Percent(i / 100.0, culture, 0);
        }

        /// <summary>The value text of a volume: "Off" at 0, else the language's percent text.</summary>
        internal string VolumeText(int percent)
        {
            if (percent <= 0)
                return _offText;
            if (percent > AudioPreferences.MaxPercent)
                percent = AudioPreferences.MaxPercent;
            return _percentTexts[percent] ?? string.Empty;
        }

        /// <summary>Builds the slider of volume row <paramref name="index"/> inside <paramref name="row"/>; the row's image is its hit area.</summary>
        void BuildSlider(RectTransform row, int index)
        {
            var track = Box(row, "Track", Track);
            track.GetComponent<Image>().raycastTarget = false;
            _tracks[index] = track;
            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.hideFlags = HideFlags.DontSave;
            fillArea.transform.SetParent(track, false);
            var fillAreaRect = (RectTransform)fillArea.transform;
            fillAreaRect.anchorMin = Vector2.zero;
            fillAreaRect.anchorMax = Vector2.one;
            fillAreaRect.offsetMin = Vector2.zero;
            fillAreaRect.offsetMax = Vector2.zero;
            var fill = Box(fillAreaRect, "Fill", MapHudPalette.Cyan);
            fill.GetComponent<Image>().raycastTarget = false;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.hideFlags = HideFlags.DontSave;
            handleArea.transform.SetParent(row, false);
            _handleAreas[index] = (RectTransform)handleArea.transform;
            var handle = Box(_handleAreas[index], "Thumb", MapHudPalette.Ink);
            var handleImage = handle.GetComponent<Image>();
            handleImage.raycastTarget = false;
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = new Vector2(0f, 1f);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.sizeDelta = new Vector2(20f, 0f);
            handle.anchoredPosition = Vector2.zero;
            _handles[index] = handle;

            var slider = row.gameObject.AddComponent<UiVolumeSlider>();
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = AudioPreferences.MaxPercent;
            slider.wholeNumbers = true;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            var slot = index;
            slider.onValueChanged.AddListener(value => SetVolume(slot, value));
            slider.Released += _ => ReleaseVolume(slot);
            _sliders[index] = slider;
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
            PlaceValues();
        }

        void Paint()
        {
            if (!_built)
                return;

            // A language change has just relaid the map shell, which resizes every text on the canvas: sizes first, so
            // PaintAccount places the sign-in row after the header at its own size.
            ApplyTextSizes();
            var current = LocaleService.CurrentCode;
            for (var i = 0; i < Codes.Length; i++)
            {
                if (_checks[i] == null)
                    continue;
                _checks[i].enabled = Codes[i] == current;
                _languageLabels[i].color = Codes[i] == current ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
            }

            // Both tables: the account rows read Foundation and Ops.
            _painted = LocaleService.LoadedCode(OpsContent.Table).Length > 0 ? LocaleService.LoadedCode(ShellContent.Table) : string.Empty;
            PaintCopy();
            PaintEffects();
            PaintAudio();
            PaintAccount();
        }

        /// <summary>
        /// Writes the panel's copy in the current language from the loaded table, as the account rows do. The
        /// StringChanged handlers bound in OnEnable only run in play mode and may arrive a frame later; this makes an
        /// opened (or re-languaged) panel show its copy at once. An empty entry keeps the text the label has.
        /// </summary>
        void PaintCopy()
        {
            if (!LocaleService.IsReady)
                return;
            // The panel opens or changes language on a tap: finish loading the Foundation table now (a no-op once
            // it is loaded) so the copy below is the new language's, not the last one's.
            var database = LocalizationSettings.StringDatabase;
            if (database == null)
                return;
            var table = database.GetTableAsync(ShellContent.Table);
            if (!table.IsDone)
                table.WaitForCompletion();

            Copy(_title, ShellContent.SettingsTitle);
            PaintHelp();
            Copy(_section, ShellContent.SettingsLanguage);
            for (var i = 0; i < CodeKeys.Length; i++)
                Copy(_languageLabels[i], CodeKeys[i]);
            Copy(_guideLabel, ShellContent.SettingsGuide);
            Copy(_effectsLabel, ShellContent.SettingsEffects);
            Copy(_notifyLabel, ShellContent.SettingsNotifications);
            for (var i = 0; i < QualityKeys.Length; i++)
            {
                var quality = FacilityHud.Lookup(ShellContent.Table, QualityKeys[i]);
                if (quality.Length > 0)
                    _qualityTexts[i] = quality;
            }

            Copy(_soundSection, ShellContent.SettingsSound);
            Copy(_accountSection, ShellContent.AccountSection);
            for (var i = 0; i < AudioRowCount; i++)
                Copy(_audioLabels[i], AudioKeys[i]);
            var on = FacilityHud.Lookup(ShellContent.Table, ShellContent.SettingsOn);
            if (on.Length > 0)
                _onText = on;
            var off = FacilityHud.Lookup(ShellContent.Table, ShellContent.SettingsOff);
            if (off.Length > 0)
                _offText = off;
        }

        static void Copy(Text label, string key)
        {
            if (label == null)
                return;
            var text = FacilityHud.Lookup(ShellContent.Table, key);
            if (text.Length > 0)
                label.text = text;
        }

        /// <summary>An Account row, shown only for a player who has it (<see cref="PaintAccount"/>).</summary>
        void AccountRowButton(Transform parent, int index, string name, string icon, UnityEngine.Events.UnityAction tap)
        {
            _account[index] = RowButton(parent, name, icon, true, tap, out _accountIcons[index], out _accountLabels[index]);
            _accountRules[index] = _rules[_rules.Count - 1];
            _account[index].gameObject.SetActive(false);
        }

        /// <summary>A row on its column's plate that takes a tap.</summary>
        Button RowButton(Transform parent, string name, string icon, bool rule, UnityEngine.Events.UnityAction tap, out Image glyph, out Text label)
        {
            var row = RowBox(parent, name, icon, rule, out glyph, out label);
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = row.GetComponent<Image>();
            button.onClick.AddListener(tap);
            return button;
        }

        /// <summary>A row on its column's plate: clear itself, an icon, a label and, under another row, a thin line over it.</summary>
        RectTransform RowBox(Transform parent, string name, string icon, bool rule, out Image glyph, out Text label)
        {
            var row = Box(parent, name, OverlayWidgets.Clear);
            if (rule)
            {
                var line = OverlayWidgets.Image(row, "Rule", MapHudPalette.LineQuiet, false, false);
                line.rectTransform.anchorMin = new Vector2(0f, 1f);
                line.rectTransform.anchorMax = Vector2.one;
                _rules.Add(line);
            }

            glyph = RowIcon(row, icon);
            label = Label(row, "Label", UiFonts.Regular, 24, FontStyle.Normal, MapHudPalette.Ink);
            return row;
        }

        static Text Value(Transform row)
        {
            var value = Label(row, "Value", UiFonts.SemiBold, 24, FontStyle.Normal, MapHudPalette.Cyan);
            value.alignment = TextAnchor.MiddleRight;
            value.rectTransform.anchorMin = value.rectTransform.anchorMax = value.rectTransform.pivot = new Vector2(1f, 0.5f);
            return value;
        }

        /// <summary>A section's header: its icon and its name in the quiet header style.</summary>
        static Image Header(Transform parent, string iconName, string icon, string name, out Text text)
        {
            var glyph = Glyph(parent, iconName, UiIcons.Get(icon), MapHudPalette.Cyan);
            glyph.rectTransform.anchorMin = glyph.rectTransform.anchorMax = glyph.rectTransform.pivot = new Vector2(0f, 1f);
            text = Label(parent, name, UiFonts.SemiBold, 22, FontStyle.Normal, UiType.Section.Color);
            return glyph;
        }

        static Image RowIcon(RectTransform row, string icon)
        {
            var glyph = Glyph(row, "Icon", UiIcons.Get(icon), MapHudPalette.InkSecondary);
            glyph.rectTransform.anchorMin = glyph.rectTransform.anchorMax = glyph.rectTransform.pivot = new Vector2(0f, 0.5f);
            return glyph;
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

        /// <summary>The card's glass, built as <see cref="UiGlass.Panel(Transform,string,float,out Image)"/> builds it, with an opaque fill.</summary>
        static void BuildGlass(RectTransform card, float unit)
        {
            UiGlass.Shadow(card, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, MapHudPalette.Shadow, unit);
            UiGlass.Plate(card, CardFillName, CardFill, UiMetrics.RadiusPanel, unit, false);
            UiGlass.Outline(card, MapHudPalette.Line, UiMetrics.RadiusPanel, UiMetrics.LineWidth, unit);
            UiGlass.TopLight(card, MapHudPalette.TopLight, UiMetrics.RadiusPanel, unit);
        }

        /// <summary>The close button's face as on Fleet's title row: a 30 pt glass box with a line, under the glyph.</summary>
        static RectTransform CloseFace(Transform button, float unit)
        {
            var plate = UiGlass.Plate(button, CloseFaceName, MapHudPalette.CardGlass, UiMetrics.RadiusIconButton, unit, false);
            var face = (RectTransform)plate.transform;
            face.anchorMin = new Vector2(0.5f, 0.5f);
            face.anchorMax = new Vector2(0.5f, 0.5f);
            face.pivot = new Vector2(0.5f, 0.5f);
            face.anchoredPosition = Vector2.zero;
            face.sizeDelta = new Vector2(UiMetrics.IconButtonBox * unit, UiMetrics.IconButtonBox * unit);
            UiGlass.Outline(face, MapHudPalette.Line, UiMetrics.RadiusIconButton, UiMetrics.LineWidth, unit);
            face.SetAsFirstSibling();
            return face;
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
            var glyph = Glyph(item.transform, "Glyph", sprite, MapHudPalette.Ink);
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
