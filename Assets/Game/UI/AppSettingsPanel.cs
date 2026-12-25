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
    /// Settings overlay opened from the top bar's gear. It holds the language choice
    /// (English, Türkçe, Deutsch), which used to be the editor's game-view locale menu, and the
    /// "Game guide" row that opens the first-run guide (<see cref="AppTutorial"/>) again, and the
    /// "Effects quality" row (Low, Medium, High; a tap moves to the next level) that the Facility's
    /// effects read (<see cref="FacilityEffectsSettings"/>, a local display preference on this device).
    /// A second column, "Sound", holds Music and Sound effects volume as sliders (15 Dec: drag 0–100 in any
    /// step, 0 is off; the row shows the value in the language's percent pattern, "Off" at 0) and Vibration
    /// (On/Off), stored in <see cref="AudioPreferences"/> through the screen's <see cref="UiSoundPlayer"/> so they
    /// apply at once (the music follows the drag). Releasing the Sound effects slider plays one sample sound at
    /// the new level; the value is saved on release. Dragging does not allocate: the percent texts are made once
    /// per language. The column sits beside the existing rows: every row keeps its size and the card keeps its
    /// height; only the card gets wider. Each slider fills its whole row as the hit area.
    /// Built on the screen's root canvas when first opened; a tap on the dimmed backdrop closes it.
    /// İ9 (owner, 21 Dec): the bottom of the Sound column is the "Account" section for every player, guests
    /// (anonymous) included: its header (the same icon-and-label style as Language and Sound) level with the guide
    /// row, and under it, level with the effects row, the destructive "Delete account" button (the button kit's
    /// irreversible secondary button, <see cref="UiButtons.Secondary"/>, warning colour). It opens
    /// <see cref="AccountDeletePanel"/> whatever <see cref="AccountFeatures.SignIn"/> says. v2.0 G3 (owner, 21 Dec), with
    /// the flag on: a guest gets "Sign in with Apple" and "Sign in with Google" from the effects row's band down the
    /// column, Delete account under them; a linked player reads "Linked to Apple" / "Linked to Google" beside the
    /// header and gets "Sign out", Delete account under it. Delete account is always the last row and spans the whole
    /// column (half of it was too narrow for the German label). Extra rows make the scrolled rows taller.
    /// One design pattern (owner, 21 Dec): Settings is a card like the Fleet screen's, centred on a dark scrim
    /// (<see cref="OverlayWidgets.Dim"/>) that lets the map show faintly instead of the opaque full-screen ground.
    /// The card is the Fleet glass's bordered, round-cornered panel (<see cref="UiGlass"/>: shadow, line, top light)
    /// with an opaque fill, so no map text shows through it; its title row has "Settings" on the left and the close
    /// button, a glass icon button as on Fleet, on the right. The content is unchanged.
    /// Owner, 21 Dec (Play at c21851b): nothing sits under the top chips or the tab bar. The card keeps to Fleet's
    /// frame between the top band and the tab bar (<see cref="Frame"/>); where its rows are taller than that frame
    /// they scroll under the fixed title row, as Fleet's list does.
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

        /// <summary>Width of the effects level on the right of its row, in row heights.</summary>
        public const float EffectsValueRows = 2f;

        /// <summary>A volume row: the label and value share the top band (this share of the row), the slider runs under them.</summary>
        public const float VolumeLabelBand = 0.56f;

        /// <summary>Slider track centre above the row's bottom, its thickness and the thumb size, in row heights.</summary>
        public const float VolumeTrackCentre = 0.22f;
        public const float VolumeTrackThickness = 0.1f;
        public const float VolumeThumb = 0.32f;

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
        // B3 (owner, 21 Dec): the notifications switch, the left column's row under Effects quality.
        Button _notify;
        Text _notifyLabel;
        Text _notifyValue;
        Image _notifyIcon;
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

        /// <summary>The Vibration row's tap: on ↔ off, confirmed with the select sound.</summary>
        /// <summary>
        /// B3: the notifications switch. On asks the system (at once when it was allowed before); off leaves every topic.
        /// The value shows the player's choice once the system answers.
        /// </summary>
        public void ToggleNotifications()
        {
            AppNotifications.SetEnabled(!AppNotifications.Enabled, _ =>
            {
                if (this != null)
                    PaintNotifications();
            });
            PaintNotifications();
            UiSoundPlayer.Play(this, UiSoundCue.Select);
        }

        void PaintNotifications()
        {
            if (_notifyValue != null)
                _notifyValue.text = AppNotifications.Enabled ? _onText : _offText;
            if (_notify != null)
                _notify.interactable = !AppNotifications.Asking;
        }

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
        /// Places the Account section's buttons (<see cref="AccountLayout"/>): the delete button across the whole column
        /// in the bottom slot (level with the effects row), and with the flag on the sign-in row in the header's band,
        /// from just after the header's text to the column's right edge. The header's width is measured in the current
        /// language, so this runs again when the copy changes (<see cref="PaintAccount"/>).
        /// </summary>
        void PlaceAccountButtons()
        {
            if (_accountHeight <= 0f || _account[AccountDeleteRow] == null)
                return;
            var headerEnd = _accountHeaderLeft + (_accountSection != null ? _accountSection.preferredWidth : 0f);
            var slots = AccountLayout(_card.sizeDelta.x, _accountLeft, _accountRight, headerEnd, _accountGap);
            var order = ButtonOrder(AccountFeatures.SignIn ? Authenticator.Link : AccountLink.None);
            for (var i = 0; i < order.Length; i++)
                Place((RectTransform)_account[order[i]].transform, slots.DeleteLeft, slots.DeleteRight, _accountTop + i * (_accountHeight + _accountGap), _accountHeight);
            if (_accountStatus != null)
                Place(_accountStatus, slots.SignInLeft, slots.SignInRight, _accountSignInTop, _accountHeight);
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
        /// Canvas units per design point for the kit's delete button: Settings sizes its rows from the touch target,
        /// not from <see cref="UiScale"/>, so the button takes the unit at which its label (<see cref="UiType.ButtonSecondary"/>)
        /// is exactly the size of the other rows' labels (<paramref name="labelSize"/>), and fits their row height.
        /// </summary>
        internal static float DeleteButtonUnit(int labelSize)
        {
            return Mathf.Max(0.01f, labelSize / UiType.ButtonSecondary.Size);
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

        /// <summary>
        /// The tops and bottoms (from the content's top) of the rows of the left column, which the right column's rows
        /// sit level with: three languages, the guide row, the effects row.
        /// </summary>
        internal static float[] RowBands(float row, float pad, float gap, int extraRows)
        {
            var rowsTop = pad * 0.5f + row + row * 0.75f + gap;
            var bands = new float[(LanguageCount + 2 + extraRows) * 2];
            for (var i = 0; i < LanguageCount; i++)
            {
                bands[i * 2] = rowsTop + i * (row + gap);
                bands[i * 2 + 1] = bands[i * 2] + row;
            }

            var guide = rowsTop + LanguageCount * (row + gap) + gap;
            bands[LanguageCount * 2] = guide;
            bands[LanguageCount * 2 + 1] = guide + row;
            bands[LanguageCount * 2 + 2] = guide + row + gap;
            bands[LanguageCount * 2 + 3] = guide + row + gap + row;
            // The Account section's further buttons, under the effects row's band in the Sound column.
            for (var i = 0; i < extraRows; i++)
            {
                var top = guide + (row + gap) * (2 + i);
                bands[(LanguageCount + 2 + i) * 2] = top;
                bands[(LanguageCount + 2 + i) * 2 + 1] = top + row;
            }

            return bands;
        }

        /// <summary>
        /// Fleet's cue that a list goes on: its edge cuts a card. When the card's bottom edge (<paramref name="shown"/>
        /// from the top) would fall in a gap, or show under a third of the next row, it moves up into the row above,
        /// cutting it in half, so a scrolling card always ends on a cut row.
        /// The guide row's band also holds, in the Sound column, the Account header: a section header (three quarters
        /// of a row) sitting on the band's bottom. An edge there must show a third of the header too, not only of the
        /// guide row (owner's red at 9562591: at 844x390 the header showed 0.31 of itself).
        /// </summary>
        internal static float CutRow(float shown, float row, float pad, float gap, int extraRows = 0)
        {
            var bands = RowBands(row, pad, gap, extraRows);
            var guideBand = LanguageCount * 2;
            var header = row * 0.75f;
            for (var i = 0; i < bands.Length; i += 2)
            {
                var top = bands[i];
                var bottom = bands[i + 1];
                if (bottom <= shown)
                    continue;
                var needed = i == guideBand ? Mathf.Max(row / 3f, row - header + header / 3f) : row / 3f;
                if (shown - top >= needed)
                    return shown;
                return i > 0 ? Mathf.Max(row * 2f, bands[i - 2] + row * 0.5f) : shown;
            }

            return shown;
        }

        /// <summary>
        /// Scrolls the rows so <paramref name="item"/> (a row of the card) shows whole between the title band and the
        /// card's bottom edge; true when it does.
        /// </summary>
        internal bool ScrollIntoView(RectTransform item)
        {
            if (item == null || _content == null || !item.IsChildOf(_content))
                return false;
            var corners = new Vector3[4];
            item.GetWorldCorners(corners);
            var low = _content.InverseTransformPoint(corners[0]).y;
            var high = _content.InverseTransformPoint(corners[2]).y;
            var top = _content.rect.yMax - high;
            var bottom = _content.rect.yMax - low;
            var shown = _card.sizeDelta.y;
            var scroll = _content.anchoredPosition.y;
            if (bottom > scroll + shown)
                scroll = bottom - shown;
            if (top < scroll + VisibleTop)
                scroll = top - VisibleTop;
            scroll = Mathf.Clamp(scroll, 0f, MaxScroll);
            _content.anchoredPosition = new Vector2(0f, scroll);
            return top >= scroll + VisibleTop - 0.5f && bottom <= scroll + shown + 0.5f;
        }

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

        /// <summary>One column's card width before the Sound column was added: the rows keep this width.</summary>
        internal static float ColumnCardWidth(float row)
        {
            return Mathf.Max(row * 8f, 360f);
        }

        /// <summary>The card's measures for one screen, in canvas units (see <see cref="Measure"/>).</summary>
        internal readonly struct CardMeasure
        {
            public readonly float Row;
            public readonly float Pad;
            public readonly float Gap;
            public readonly int Label;
            public readonly int Title;
            public readonly int Section;
            public readonly float CardWidth;
            public readonly float CardHeight;
            public readonly float ColumnWidth;

            public CardMeasure(float row, float pad, float gap, int label, int title, int section, float cardWidth, float cardHeight, float columnWidth)
            {
                Row = row;
                Pad = pad;
                Gap = gap;
                Label = label;
                Title = title;
                Section = section;
                CardWidth = cardWidth;
                CardHeight = cardHeight;
                ColumnWidth = columnWidth;
            }

            /// <summary>The Sound column's left edge, from the card's left edge (the Language column's right inset too).</summary>
            public float SoundLeft => Pad * 2f + ColumnWidth;

            /// <summary>Where the Account header's text starts, from the card's left edge: after the section icon (60 % of a section line).</summary>
            public float AccountHeaderLeft => SoundLeft + Row * 0.75f * 0.6f + Pad * 0.5f;

            /// <summary>A row label's left inset inside its row, after the row's icon (the sign-in row's too); its right inset is <see cref="Pad"/>.</summary>
            public float RowLabelLeft => Pad + Row * 0.6f;
        }

        /// <summary>
        /// The card's measures for a <paramref name="screenWidth"/> × <paramref name="screenHeight"/> screen whose root
        /// canvas has <paramref name="scale"/>: plain arithmetic with no engine calls, so tests can check the layout
        /// without Unity (the Account section's widths, for one: <see cref="AccountLayout"/>).
        /// </summary>
        internal static CardMeasure Measure(float screenWidth, float screenHeight, float scale)
        {
            if (scale < 0.0001f)
                scale = 1f;
            var canvasW = Mathf.Max(1f, screenWidth / scale);
            var touch = MapCommandLayout.TouchPixels(screenWidth, screenHeight) / scale;
            var row = Mathf.Max(touch, 48f);
            // title row + section line + three language rows + the guide row + the effects row + gaps and padding, in row units
            var units = 1f + 0.75f + 3f + 0.2f * 2f + 0.45f * 2f + 0.2f + 1f + 0.2f + 1f;
            // The rows are never squeezed under a touch target: a card taller than its frame scrolls (Fit).
            var pad = row * 0.45f;
            var gap = row * 0.2f;
            var label = Mathf.Max(MapTopHud.MinReadableFont, Mathf.RoundToInt(row * 0.38f));
            var title = Mathf.Max(label + 2, Mathf.RoundToInt(row * 0.48f));
            var section = Mathf.Max(MapTopHud.MinReadableFont, label - 2);
            // Two columns (Language, guide and effects | Sound) of the width one column had, side by side.
            var cardW = Mathf.Min(canvasW * 0.9f, ColumnCardWidth(row) * 2f - pad);
            var columnW = Mathf.Max(1f, (cardW - pad * 3f) * 0.5f);
            return new CardMeasure(row, pad, gap, label, title, section, cardW, row * units, columnW);
        }

        /// <summary>
        /// Sizes the card from the screen's touch target so every row and the close button stay at
        /// least one touch target and the text stays readable; a card taller than its frame scrolls.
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

        public void Fit(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            _fittedScreen = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            _fittedSafe = safeArea;
            var canvas = GetComponentInParent<Canvas>();
            var scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale < 0.0001f)
                scale = 1f;

            var measure = Measure(screenWidth, screenHeight, scale);
            var row = measure.Row;
            var pad = measure.Pad;
            var gap = measure.Gap;
            var label = measure.Label;
            var title = measure.Title;
            var section = measure.Section;
            var cardW = measure.CardWidth;
            // The Account section's buttons run down the Sound column from the effects row's band; each one past
            // the first makes the rows a row and a gap taller (v2.0 G3: a guest has Apple, Google, Delete account).
            var accountRows = ButtonOrder(AccountFeatures.SignIn ? Authenticator.Link : AccountLink.None).Length;
            _fittedAccountRows = accountRows;
            // B3: the notifications row under Effects quality takes the first extra band in the left column.
            var extraRows = Mathf.Max(accountRows - 1, 1);
            var cardH = measure.CardHeight + extraRows * (measure.Row + measure.Gap);
            var leftRight = measure.SoundLeft;
            var rightLeft = measure.SoundLeft;

            // The card fills at most its frame (centred in it); taller rows scroll under the title row.
            var frame = Frame(screenWidth, screenHeight, safeArea);
            var shown = Mathf.Min(cardH, Mathf.Max(row * 2f, frame.height / scale));
            if (cardH > shown + 0.5f)
                shown = CutRow(shown, row, pad, gap, extraRows);
            _card.sizeDelta = new Vector2(cardW, shown);
            _card.anchoredPosition = (frame.center - new Vector2(screenWidth, screenHeight) * 0.5f) / scale;
            _content.offsetMin = new Vector2(0f, -cardH);
            _content.offsetMax = Vector2.zero;
            var scrolls = cardH > shown + 0.5f;
            _scroll.vertical = scrolls;
            // Fleet's lists move 24 units a wheel notch on their canvas; here half a row, whatever the scale.
            _scroll.scrollSensitivity = row * 0.5f;
            if (!scrolls)
                _content.anchoredPosition = Vector2.zero;
            _bodyMask.padding = new Vector4(0f, 0f, 0f, pad * 0.5f + row);
            FitGlass(CardUnit(row));
            _titleSize = title;
            _sectionSize = section;
            _labelSize = label;
            ApplyTextSizes();
            Pin(_title.rectTransform, pad, -pad * 0.5f, -(row + pad * 0.5f), row);
            _closeRect.sizeDelta = new Vector2(row, row);
            _closeRect.anchoredPosition = new Vector2(-pad * 0.25f, -pad * 0.25f);
            var glyph = _closeRect.Find("Glyph") as RectTransform;
            if (glyph != null)
            {
                var glyphSize = UiMetrics.IconNav * CardUnit(row);
                glyph.sizeDelta = new Vector2(glyphSize, glyphSize);
            }

            var sectionTop = pad * 0.5f + row;
            var sectionH = row * 0.75f;
            var iconSize = sectionH * 0.6f;
            _sectionIcon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            _sectionIcon.rectTransform.anchoredPosition = new Vector2(pad, -(sectionTop + (sectionH - iconSize) * 0.5f));
            Pin(_section.rectTransform, pad + iconSize + pad * 0.5f, -sectionTop, -leftRight, sectionH);
            _soundIcon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            _soundIcon.rectTransform.anchoredPosition = new Vector2(rightLeft, -(sectionTop + (sectionH - iconSize) * 0.5f));
            Pin(_soundSection.rectTransform, rightLeft + iconSize + pad * 0.5f, -sectionTop, -pad, sectionH);

            var rowsTop = sectionTop + sectionH + gap;
            for (var i = 0; i < _rows.Length; i++)
            {
                var rect = _rows[i];
                Place(rect, pad, leftRight, rowsTop + i * (row + gap), row);
                Pin(_languageLabels[i].rectTransform, pad, 0f, -(row * 0.9f), row, true);
                var check = _checks[i].rectTransform;
                check.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
                check.anchoredPosition = new Vector2(-pad * 0.6f, 0f);
            }

            // The guide row under the languages, a row and a gap further down.
            var guide = (RectTransform)_guide.transform;
            Place(guide, pad, leftRight, rowsTop + _rows.Length * (row + gap) + gap, row);
            Pin(_guideLabel.rectTransform, pad + row * 0.6f, 0f, -pad, row, true);
            var guideIcon = _guideIcon.rectTransform;
            guideIcon.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
            guideIcon.anchoredPosition = new Vector2(pad * 0.6f, 0f);

            // The effects row under the guide: label on the left, the current level on the right.
            var effects = (RectTransform)_effects.transform;
            Place(effects, pad, leftRight, rowsTop + _rows.Length * (row + gap) + gap + row + gap, row);
            Pin(_effectsLabel.rectTransform, pad + row * 0.6f, 0f, -(row * EffectsValueRows + pad), row, true);
            var value = _effectsValue.rectTransform;
            value.sizeDelta = new Vector2(row * EffectsValueRows, row);
            value.anchoredPosition = new Vector2(-pad * 0.6f, 0f);
            var effectsIcon = _effectsIcon.rectTransform;
            effectsIcon.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
            effectsIcon.anchoredPosition = new Vector2(pad * 0.6f, 0f);

            // B3: the notifications switch under the effects row, laid out like it (the first extra row band).
            var notify = (RectTransform)_notify.transform;
            Place(notify, pad, leftRight, rowsTop + _rows.Length * (row + gap) + gap + (row + gap) * 2f, row);
            Pin(_notifyLabel.rectTransform, pad + row * 0.6f, 0f, -(row * EffectsValueRows + pad), row, true);
            var notifyValue = _notifyValue.rectTransform;
            notifyValue.sizeDelta = new Vector2(row * EffectsValueRows, row);
            notifyValue.anchoredPosition = new Vector2(-pad * 0.6f, 0f);
            var notifyIcon = _notifyIcon.rectTransform;
            notifyIcon.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
            notifyIcon.anchoredPosition = new Vector2(pad * 0.6f, 0f);

            // The Sound column: its rows level with the language rows. Vibration is laid out like the effects row;
            // a volume row puts label and value in its top band and the slider under them, all inside the row.
            var band = row * VolumeLabelBand;
            for (var i = 0; i < AudioRowCount; i++)
            {
                var audio = _audioRows[i];
                Place(audio, rightLeft, pad, rowsTop + i * (row + gap), row);
                var slider = i < _sliders.Length;
                if (slider)
                    Pin(_audioLabels[i].rectTransform, pad + row * 0.6f, 0f, -(row * EffectsValueRows + pad), band);
                else
                    Pin(_audioLabels[i].rectTransform, pad + row * 0.6f, 0f, -(row * EffectsValueRows + pad), row, true);
                var audioValue = _audioValues[i].rectTransform;
                var valueY = slider ? 1f : 0.5f;
                audioValue.anchorMin = new Vector2(1f, valueY);
                audioValue.anchorMax = new Vector2(1f, valueY);
                audioValue.pivot = new Vector2(1f, valueY);
                audioValue.sizeDelta = new Vector2(row * EffectsValueRows, slider ? band : row);
                audioValue.anchoredPosition = new Vector2(-pad * 0.6f, 0f);
                var audioIcon = _audioIcons[i].rectTransform;
                audioIcon.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
                audioIcon.anchoredPosition = new Vector2(pad * 0.6f, 0f);
                if (slider)
                    FitSlider(i, row, pad + row * 0.6f, pad * 0.6f);
            }

            // İ9 Account section, the last one in the Sound column: its header in the guide row's band (sitting on
            // its bottom, like the Language and Sound headers sit on their rows), with the sign-in row (flag on) after
            // it in the same band; the delete button level with the effects row.
            var guideTop = rowsTop + _rows.Length * (row + gap) + gap;
            var headerTop = guideTop + row - sectionH;
            _accountSectionIcon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            _accountSectionIcon.rectTransform.anchoredPosition = new Vector2(rightLeft, -(headerTop + (sectionH - iconSize) * 0.5f));
            Pin(_accountSection.rectTransform, measure.AccountHeaderLeft, -headerTop, -pad, sectionH);

            // The Account section (PlaceAccountButtons): the status beside the header in the guide row's band; the
            // buttons across the whole column from the effects row's band down, a row and a gap apart, Delete last.
            _accountLeft = rightLeft;
            _accountRight = pad;
            _accountHeaderLeft = measure.AccountHeaderLeft;
            _accountSignInTop = guideTop;
            _accountTop = guideTop + row + gap;
            _accountHeight = row;
            _accountGap = gap;
            for (var i = 0; i < AccountRowCount; i++)
            {
                if (i == AccountDeleteRow)
                    continue;
                Pin(_accountLabels[i].rectTransform, measure.RowLabelLeft, 0f, -pad, row, true);
                var accountIcon = _accountIcons[i].rectTransform;
                accountIcon.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
                accountIcon.anchoredPosition = new Vector2(pad * 0.6f, 0f);
            }

            // The status shares its line with the header's text: tighter than a row, so "Linked to Google" stays whole.
            Pin(_accountStatusLabel.rectTransform, pad * 0.25f + row * 0.55f, 0f, -pad * 0.4f, row, true);
            _accountStatusIcon.rectTransform.sizeDelta = new Vector2(row * 0.5f, row * 0.5f);
            _accountStatusIcon.rectTransform.anchoredPosition = new Vector2(pad * 0.25f, 0f);
            var unit = DeleteButtonUnit(label);
            if (Mathf.Abs(unit - _deleteUnit) > 0.0005f)
                BuildDeleteButton(unit);
            else
                PlaceAccountButtons();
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
                changed |= Resize(_languageLabels[i], _labelSize);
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
            changed |= Resize(_accountStatusLabel, _labelSize);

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
        void FitSlider(int index, float row, float left, float right)
        {
            var centre = row * VolumeTrackCentre;
            var thickness = Mathf.Max(4f, row * VolumeTrackThickness);
            var thumb = row * VolumeThumb;
            Band(_tracks[index], left, right, centre, thickness);
            Band(_handleAreas[index], left + thumb * 0.5f, right + thumb * 0.5f, centre, thumb);
            _handles[index].sizeDelta = new Vector2(thumb, 0f);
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

            var sectionIcon = Glyph(body, "LanguageIcon", UiIcons.Get(UiIcons.Language), MapHudPalette.Accent);
            _sectionIcon = sectionIcon;
            sectionIcon.rectTransform.anchorMin = new Vector2(0f, 1f);
            sectionIcon.rectTransform.anchorMax = new Vector2(0f, 1f);
            sectionIcon.rectTransform.pivot = new Vector2(0f, 1f);
            sectionIcon.rectTransform.sizeDelta = new Vector2(28f, 28f);
            sectionIcon.rectTransform.anchoredPosition = new Vector2(28f, -92f);
            _section = Label(body, "Section", font, 22, FontStyle.Normal, MapHudPalette.TextMuted);
            Pin(_section.rectTransform, 66f, -88f, -28f, 36f);

            for (var i = 0; i < Codes.Length; i++)
            {
                var row = Box(body, "Language" + i, Row);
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

            var guideRow = Box(body, GuideName, Row);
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

            var effectsRow = Box(body, EffectsName, Row);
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

            var notifyRow = Box(body, NotificationsName, Row);
            Place(notifyRow, 24f, 24f, 136f + Codes.Length * 76f + 12f + 152f, 64f);
            _notify = notifyRow.gameObject.AddComponent<Button>();
            _notify.targetGraphic = notifyRow.GetComponent<Image>();
            _notify.onClick.AddListener(ToggleNotifications);
            _notifyIcon = Glyph(notifyRow, "Icon", UiIcons.Get(UiIcons.Notifications), MapHudPalette.Accent);
            var notifyIconRect = _notifyIcon.rectTransform;
            notifyIconRect.anchorMin = new Vector2(0f, 0.5f);
            notifyIconRect.anchorMax = new Vector2(0f, 0.5f);
            notifyIconRect.pivot = new Vector2(0f, 0.5f);
            notifyIconRect.sizeDelta = new Vector2(32f, 32f);
            notifyIconRect.anchoredPosition = new Vector2(20f, 0f);
            _notifyLabel = Label(notifyRow, "Label", font, 24, FontStyle.Bold, MapHudPalette.Text);
            Pin(_notifyLabel.rectTransform, 64f, 0f, -160f, 64f, true);
            _notifyValue = Label(notifyRow, "Value", font, 24, FontStyle.Bold, MapHudPalette.Accent);
            _notifyValue.alignment = TextAnchor.MiddleRight;
            var notifyValueRect = _notifyValue.rectTransform;
            notifyValueRect.anchorMin = new Vector2(1f, 0.5f);
            notifyValueRect.anchorMax = new Vector2(1f, 0.5f);
            notifyValueRect.pivot = new Vector2(1f, 0.5f);
            notifyValueRect.sizeDelta = new Vector2(150f, 64f);
            notifyValueRect.anchoredPosition = new Vector2(-20f, 0f);

            var soundIcon = Glyph(body, "SoundIcon", UiIcons.Get(UiIcons.Volume), MapHudPalette.Accent);
            _soundIcon = soundIcon;
            soundIcon.rectTransform.anchorMin = new Vector2(0f, 1f);
            soundIcon.rectTransform.anchorMax = new Vector2(0f, 1f);
            soundIcon.rectTransform.pivot = new Vector2(0f, 1f);
            soundIcon.rectTransform.sizeDelta = new Vector2(28f, 28f);
            _soundSection = Label(body, "SoundSection", font, 22, FontStyle.Normal, MapHudPalette.TextMuted);
            for (var i = 0; i < AudioRowCount; i++)
            {
                var audioRow = Box(body, AudioNames[i], Row);
                _audioRows[i] = audioRow;
                Place(audioRow, 24f, 24f, 136f + i * 76f, 64f);
                if (i < _sliders.Length)
                {
                    BuildSlider(audioRow, i);
                }
                else
                {
                    var button = audioRow.gameObject.AddComponent<Button>();
                    button.targetGraphic = audioRow.GetComponent<Image>();
                    button.onClick.AddListener(ToggleVibration);
                    _audio[i] = button;
                }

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

            // İ9 Account section: header like Language and Sound, then the İ7 sign-in row (behind the flag) and the
            // always-shown delete button from the button kit. Fit places them.
            var accountIcon = Glyph(body, AccountSectionIconName, UiIcons.Get(UiIcons.StaffManager), MapHudPalette.Accent);
            _accountSectionIcon = accountIcon;
            accountIcon.rectTransform.anchorMin = new Vector2(0f, 1f);
            accountIcon.rectTransform.anchorMax = new Vector2(0f, 1f);
            accountIcon.rectTransform.pivot = new Vector2(0f, 1f);
            accountIcon.rectTransform.sizeDelta = new Vector2(28f, 28f);
            _accountSection = Label(body, AccountSectionName, font, 22, FontStyle.Normal, MapHudPalette.TextMuted);

            AccountRowButton(body, AccountSignOutRow, AccountSignOutName, UiIcons.SignOut, font, () => AccountSignOut());
            AccountRowButton(body, AccountAppleRow, AccountAppleName, UiIcons.SignIn, font, () => AccountProviderSignIn(AccountProvider.Apple));
            AccountRowButton(body, AccountGoogleRow, AccountGoogleName, UiIcons.SignIn, font, () => AccountProviderSignIn(AccountProvider.Google));
            AccountRowButton(body, AccountRestoreRow, AccountRestoreName, UiIcons.Restore, font, AccountRestore);
            // The status beside the header: the row's look without its plate, not a button.
            _accountStatus = Box(body, AccountStatusName, OverlayWidgets.Clear);
            _accountStatus.GetComponent<Image>().raycastTarget = false;
            _accountStatusIcon = RowIcon(_accountStatus, UiIcons.Check);
            _accountStatusLabel = Label(_accountStatus, "Label", font, 24, FontStyle.Normal, MapHudPalette.TextMuted);
            Pin(_accountStatusLabel.rectTransform, 64f, 0f, -20f, 64f, true);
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
            var fill = Box(fillAreaRect, "Fill", MapHudPalette.Accent);
            fill.GetComponent<Image>().raycastTarget = false;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.hideFlags = HideFlags.DontSave;
            handleArea.transform.SetParent(row, false);
            _handleAreas[index] = (RectTransform)handleArea.transform;
            var handle = Box(_handleAreas[index], "Thumb", MapHudPalette.Text);
            var handleImage = handle.GetComponent<Image>();
            handleImage.raycastTarget = false;
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = new Vector2(0f, 1f);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.sizeDelta = new Vector2(20f, 0f);
            handle.anchoredPosition = Vector2.zero;
            _handles[index] = handle;
            Band(track, 64f, 20f, 14f, 6f);
            Band(_handleAreas[index], 74f, 30f, 14f, 20f);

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
                if (_checks[i] != null)
                    _checks[i].enabled = Codes[i] == current;
            }

            _painted = current;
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

        /// <summary>An Account row button like the other rows: the row plate, an icon on the left, a bold label.</summary>
        void AccountRowButton(Transform parent, int index, string name, string icon, Font font, UnityEngine.Events.UnityAction tap)
        {
            var rowRect = Box(parent, name, Row);
            Place(rowRect, 24f, 24f, 136f + AudioRowCount * 76f + 12f, 64f);
            var button = rowRect.gameObject.AddComponent<Button>();
            button.targetGraphic = rowRect.GetComponent<Image>();
            button.onClick.AddListener(tap);
            _account[index] = button;
            _accountIcons[index] = RowIcon(rowRect, icon);
            _accountLabels[index] = Label(rowRect, "Label", font, 24, FontStyle.Bold, MapHudPalette.Text);
            Pin(_accountLabels[index].rectTransform, 64f, 0f, -20f, 64f, true);
            rowRect.gameObject.SetActive(false);
        }

        Image RowIcon(RectTransform rowRect, string icon)
        {
            var glyph = Glyph(rowRect, "Icon", UiIcons.Get(icon), MapHudPalette.Accent);
            var rect = glyph.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(32f, 32f);
            rect.anchoredPosition = new Vector2(20f, 0f);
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
