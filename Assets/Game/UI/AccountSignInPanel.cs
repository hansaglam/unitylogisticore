using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// G1 (owner, 21 Dec): the first-run welcome is shown once, before the headquarters screen, while sign-in is on,
    /// at least one provider can give a token on this device and the player is not linked yet. "Continue as guest",
    /// a sign-in or a collision choice marks it seen (PlayerPrefs, this device).
    /// </summary>
    public static class AccountWelcome
    {
        internal const string SeenKey = "logisticore.welcome.seen";
        static int _seen = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _seen = -1;
            AwaitingSession = false;
        }

        /// <summary>
        /// This play session's welcome closed on a sign-in that has a session coming (a guest, Apple or Google user),
        /// not yet seen by first setup; the first run waits for it (<see cref="AppFirstRun.SignInHoldSeconds"/>).
        /// Not stored: a later launch reads the signed-in user at startup.
        /// </summary>
        public static bool AwaitingSession { get; private set; }

        internal static void AwaitSession()
        {
            AwaitingSession = true;
        }

        /// <summary>First setup has the session (its step left Idle): nothing more to wait for.</summary>
        internal static void SessionReached()
        {
            AwaitingSession = false;
        }

        /// <summary>Read from PlayerPrefs once, then kept (the first-run check asks every frame).</summary>
        public static bool Seen
        {
            get
            {
                if (_seen < 0)
                    _seen = PlayerPrefs.GetInt(SeenKey, 0) != 0 ? 1 : 0;
                return _seen == 1;
            }
        }

        public static void MarkSeen()
        {
            _seen = 1;
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
        }

        internal static void ResetForTests()
        {
            _seen = -1;
            AwaitingSession = false;
            PlayerPrefs.DeleteKey(SeenKey);
        }

        /// <summary>Pure: the welcome is due with the flag on, not seen, a provider on this device and no link yet.</summary>
        public static bool Due(bool signInOn, bool seen, bool anyProvider, bool linked)
        {
            return signInOn && !seen && anyProvider && !linked;
        }
    }

    /// <summary>
    /// İ7 sign-in panel (landscape, safe area): a title, one line of copy, "Sign in with Apple" and "Sign in with
    /// Google" and a status line. A provider button shows only when <see cref="AccountFeatures.SignIn"/> is on and
    /// the authenticator has a token source for it, so with the flag off nothing here is reachable and both buttons
    /// stay hidden. Akış 9 (owner): the provider buttons follow Apple's and Google's own rules
    /// (<see cref="SignInBrandButtons"/>, docs/release/giris-dugmeleri.md), Apple first and both the same size; the
    /// welcome shows the dimmed map behind it and the top bar's "LogistiCore" mark on top. Laid out in points
    /// (<see cref="Fit"/>), every button 44 pt tall.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AccountSignInPanel : MonoBehaviour
    {
        public const string ObjectName = "AccountSignInPanel";
        public const string CardName = "AccountSignInCard";
        public const string AppleName = "SignInApple";
        public const string GoogleName = "SignInGoogle";
        public const string CloseName = "SignInClose";
        public const string GuestName = "SignInGuest";

        static AccountSignInPanel _shown;

        /// <summary>True while a sign-in panel (the welcome included) is on screen.</summary>
        public static bool AnyOpen => _shown != null && _shown.gameObject.activeSelf;

        public const float Pad = 14f;
        public const float WordRow = 34f;
        public const float TitleRow = 24f;
        public const float BodyRow = 44f;
        public const float MinBodyRow = 30f;
        public const float StatusRow = 18f;
        public const float Gap = 8f;
        public const float ButtonWidth = 320f;
        public const float CardMaxWidth = 460f;

        /// <summary>The welcome's wordmark: the top bar's brand style, this much larger.</summary>
        public const float WordScale = 1.5f;

        IAccountAuthenticator _authenticator;
        RectTransform _card;
        Image _backdrop;
        Text _wordLead;
        Text _wordTail;
        Image _appleLogo;
        Image _googleLogo;
        Vector2Int _fitted;
        float _unit = 1f;
        Text _title;
        Text _body;
        Text _status;
        Text _appleLabel;
        Text _googleLabel;
        Button _apple;
        Button _google;
        Button _close;
        Button _guest;
        Text _guestLabel;
        bool _welcome;
        string _statusKey = string.Empty;
        string _painted;
        bool _busy;
        bool _built;

        public bool IsOpen => gameObject.activeSelf;
        public Button AppleButton => _apple;
        public Button GoogleButton => _google;
        public Button CloseButton => _close;
        public Button GuestButton => _guest;
        public bool Welcome => _welcome;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string StatusText => _status != null ? _status.text : string.Empty;
        internal string StatusKey => _statusKey;
        internal RectTransform CardRect => _card;
        internal Image Backdrop => _backdrop;
        internal Text WordLead => _wordLead;
        internal Text WordTail => _wordTail;
        internal Text AppleLabel => _appleLabel;
        internal Text GoogleLabel => _googleLabel;
        internal Image AppleLogo => _appleLogo;
        internal Image GoogleLogo => _googleLogo;
        internal float Unit => _unit;
        internal bool Busy => _busy;

        /// <summary>Raised after a successful sign-in or link (Settings repaints its account rows).</summary>
        internal event System.Action SignedIn;

        internal IAccountAuthenticator Authenticator => _authenticator ??= new FirebaseAccountAuthenticator();

        /// <summary>Uses <paramref name="authenticator"/> instead of Firebase (tests, Settings).</summary>
        internal void UseAuthenticator(IAccountAuthenticator authenticator)
        {
            _authenticator = authenticator;
            PaintButtons();
        }

        /// <summary>Opens the panel on the root canvas above <paramref name="anchor"/>; null when the flag is off.</summary>
        public static AccountSignInPanel Open(Transform anchor)
        {
            if (!AccountFeatures.SignIn)
                return null;
            var panel = AccountOverlay.FindOrCreate<AccountSignInPanel>(anchor, ObjectName);
            if (panel != null)
            {
                panel.SetWelcome(false);
                panel.SetOpen(true);
            }

            return panel;
        }

        /// <summary>
        /// G1: the first-run welcome: the same panel with the welcome copy, no close button and "Continue as guest".
        /// Null when the flag is off.
        /// </summary>
        public static AccountSignInPanel OpenWelcome(Transform anchor)
        {
            if (!AccountFeatures.SignIn)
                return null;
            var panel = AccountOverlay.FindOrCreate<AccountSignInPanel>(anchor, ObjectName);
            if (panel != null)
            {
                panel.SetWelcome(true);
                panel.SetOpen(true);
            }

            return panel;
        }

        void SetWelcome(bool welcome)
        {
            BuildIfNeeded();
            _welcome = welcome;
            _close.gameObject.SetActive(!welcome);
            _guest.gameObject.SetActive(welcome);
            _wordLead.gameObject.SetActive(welcome);
            _wordTail.gameObject.SetActive(welcome);
            // Akış 9: the welcome lets the map show through, dimmed; the Settings sign-in keeps the panel backdrop.
            _backdrop.color = welcome ? OverlayWidgets.Dim : OverlayWidgets.PanelBackdrop;
            Paint();
            Fit(Screen.width, Screen.height);
        }

        /// <summary>
        /// G1, owner 22 Dec: "Continue as guest" opens an anonymous Firebase session (or keeps the one there is); then
        /// the welcome is seen and closes and the guest plays on. Without a Firebase app (the demo) it closes as before.
        /// </summary>
        public void ContinueAsGuest()
        {
            if (_busy)
                return;
            _busy = true;
            _statusKey = ShellContent.SignInBusy;
            Paint();
            Authenticator.SignInAsGuest(OnGuest);
        }

        void OnGuest(AccountSignInResult result)
        {
            _busy = false;
            if (this == null)
                return;
            Apply(AppFirstRun.AfterWelcomeSignIn(true, result.Outcome));
        }

        /// <summary>Closes (seen) or stays (unseen, with the retry line or none) as <see cref="AppFirstRun.AfterWelcomeSignIn"/> says.</summary>
        void Apply(WelcomeAfterSignIn after)
        {
            switch (after)
            {
                case WelcomeAfterSignIn.Close:
                case WelcomeAfterSignIn.CloseWithoutSession:
                    _statusKey = string.Empty;
                    FinishWelcome(after == WelcomeAfterSignIn.Close);
                    SetOpen(false);
                    return;
                default:
                    _statusKey = after == WelcomeAfterSignIn.StayWithError ? ShellContent.SignInFailed : string.Empty;
                    Paint();
                    return;
            }
        }

        /// <summary>The welcome is seen; with a session coming (not the demo's guest), the first run waits for it.</summary>
        void FinishWelcome(bool sessionComing = true)
        {
            if (!_welcome)
                return;
            AccountWelcome.MarkSeen();
            if (sessionComing)
                AccountWelcome.AwaitSession();
        }

        public void SetOpen(bool open)
        {
            BuildIfNeeded();
            if (open)
            {
                transform.SetAsLastSibling();
                _statusKey = string.Empty;
                _shown = this;
                Paint();
                Fit(Screen.width, Screen.height);
            }

            if (gameObject.activeSelf != open)
                gameObject.SetActive(open);
        }

        /// <summary>A provider button's tap: one sign-in at a time; the result's copy goes to the status line.</summary>
        public void SignIn(int provider)
        {
            var which = (AccountProvider)provider;
            if (_busy || !Authenticator.IsAvailable(which))
                return;
            _busy = true;
            _statusKey = ShellContent.SignInBusy;
            Paint();
            Authenticator.SignIn(which, OnSignedIn);
        }

        void OnSignedIn(AccountSignInResult result)
        {
            _busy = false;
            if (this == null)
                return;
            if (result.Succeeded)
            {
                _statusKey = string.Empty;
                FinishWelcome();
                SignedIn?.Invoke();
                SetOpen(false);
                return;
            }

            // G2: the account already has a company: the player chooses; nothing is merged or deleted.
            if (result.CanSwitch)
            {
                _statusKey = string.Empty;
                Paint();
                AccountCollisionDialog.Open(transform, result, switched =>
                {
                    if (this == null)
                        return;
                    FinishWelcome();
                    if (switched)
                        SignedIn?.Invoke();
                    SetOpen(false);
                });
                return;
            }

            // A cancelled native sheet says nothing; everything else gets the one retry-by-hand line.
            _statusKey = result.Outcome == AccountSignInOutcome.Cancelled ? string.Empty : ShellContent.SignInFailed;
            Paint();
        }

        void LateUpdate()
        {
            if (_painted != LocaleService.CurrentCode || (_title != null && _title.text.Length == 0))
            {
                Paint();
                Fit(Screen.width, Screen.height);
            }
            else if (_built && (_fitted.x != Screen.width || _fitted.y != Screen.height))
            {
                Fit(Screen.width, Screen.height);
            }
        }

        /// <summary>
        /// Lays the card out in points (the game calls it on open and when the screen or the language changes; tests
        /// call it): the welcome's wordmark, the title, the copy, Apple then Google (44 pt, the same width), the
        /// guest button and the status line, centred in the safe area. The copy gives up height first on a short screen.
        /// </summary>
        public void Fit(float screenWidth, float screenHeight)
        {
            BuildIfNeeded();
            _fitted = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            var canvas = GetComponentInParent<Canvas>();
            var scale = canvas != null && canvas.rootCanvas.scaleFactor > 0.0001f ? canvas.rootCanvas.scaleFactor : 1f;
            var point = Application.isPlaying ? UiScale.Screen(screenHeight) : UiScale.Factor(screenHeight);
            var u = point / scale;
            _unit = u;

            // The safe area in play; the given screen in the editor (tests), where the game view's size is not the screen's.
            var area = ((RectTransform)_card.parent).rect;
            var live = Application.isPlaying && area.width > 1f && area.height > 1f;
            var areaWidth = live ? area.width : screenWidth / scale;
            var areaHeight = live ? area.height : screenHeight / scale;
            var buttons = _welcome ? 3 : 2;
            var fixedRows = Pad * 2f + (_welcome ? WordRow : 0f) + TitleRow + Gap + buttons * SignInBrandButtons.Height
                + (buttons - 1) * Gap + Gap + StatusRow;
            var room = areaHeight * 0.96f / u;
            var body = Mathf.Clamp(room - fixedRows, MinBodyRow, BodyRow);
            var height = fixedRows + body;
            var width = Mathf.Min(CardMaxWidth * u, areaWidth * 0.9f);
            _card.anchorMin = new Vector2(0.5f, 0.5f);
            _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = new Vector2(width, height * u);
            _card.anchoredPosition = Vector2.zero;

            var y = Pad;
            if (_welcome)
            {
                var word = (WordRow - 2f) * u;
                UiTopChips.Style(_wordLead, UiTopChips.Brand, u * WordScale);
                UiTopChips.Style(_wordTail, UiTopChips.Brand, u * WordScale);
                _wordTail.color = MapHudPalette.Cyan;
                var lead = _wordLead.preferredWidth + 1f;
                var tail = _wordTail.preferredWidth + u * 2f;
                var start = (width - lead - tail) * 0.5f;
                Word(_wordLead, start, y * u, lead, word);
                Word(_wordTail, start + lead, y * u, tail, word);
                y += WordRow;
            }

            Row(_title.rectTransform, y, TitleRow, u, Pad, 0f);
            y += TitleRow;
            Row(_body.rectTransform, y, body, u, Pad, 0f);
            y += body + Gap;
            var buttonWidth = Mathf.Min(ButtonWidth * u, width - Pad * 2f * u);
            var side = (width - buttonWidth) * 0.5f / u;
            Row((RectTransform)_apple.transform, y, SignInBrandButtons.Height, u, side, side);
            y += SignInBrandButtons.Height + Gap;
            Row((RectTransform)_google.transform, y, SignInBrandButtons.Height, u, side, side);
            y += SignInBrandButtons.Height + Gap;
            if (_welcome)
            {
                Row((RectTransform)_guest.transform, y, SignInBrandButtons.Height, u, side, side);
                y += SignInBrandButtons.Height + Gap;
            }

            Row(_status.rectTransform, y, StatusRow, u, Pad, 0f);
            SignInBrandButtons.FitApple(_apple, _appleLabel, _appleLogo, u);
            SignInBrandButtons.FitGoogle(_google, _googleLabel, _googleLogo, u);
            _title.resizeTextMaxSize = Mathf.Max(_title.resizeTextMinSize, Mathf.RoundToInt(UiType.PanelTitle.Size * u));
            _body.resizeTextMaxSize = Mathf.Max(_body.resizeTextMinSize, Mathf.RoundToInt(UiType.Body.Size * u));
            _status.resizeTextMaxSize = Mathf.Max(_status.resizeTextMinSize, Mathf.RoundToInt(UiType.Label.Size * u));
            var close = (RectTransform)_close.transform;
            close.anchorMin = new Vector2(1f, 1f);
            close.anchorMax = new Vector2(1f, 1f);
            close.pivot = new Vector2(1f, 1f);
            close.sizeDelta = new Vector2(UiMetrics.MinTouch * u, UiMetrics.MinTouch * u);
            close.anchoredPosition = Vector2.zero;
        }

        /// <summary>A row from <paramref name="top"/> points down, inset <paramref name="left"/> / <paramref name="right"/> points (right defaults to left).</summary>
        static void Row(RectTransform rect, float top, float height, float u, float left, float right)
        {
            if (right <= 0f)
                right = left;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left * u, -(top + height) * u);
            rect.offsetMax = new Vector2(-right * u, -top * u);
        }

        static void Word(Text text, float x, float y, float width, float height)
        {
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }

        void Paint()
        {
            if (!_built)
                return;
            _painted = LocaleService.CurrentCode;
            _title.text = Text(_welcome ? ShellContent.WelcomeTitle : ShellContent.SignInTitle);
            _body.text = Text(_welcome ? ShellContent.WelcomeBody : ShellContent.SignInBody);
            _guestLabel.text = Text(ShellContent.WelcomeGuest);
            _appleLabel.text = Text(ShellContent.SignInAppleButton);
            _googleLabel.text = Text(ShellContent.SignInGoogleButton);
            _status.text = _statusKey.Length > 0 ? Text(_statusKey) : string.Empty;
            PaintButtons();
        }

        void PaintButtons()
        {
            if (!_built)
                return;
            var apple = Authenticator.IsAvailable(AccountProvider.Apple);
            var google = Authenticator.IsAvailable(AccountProvider.Google);
            if (_apple.gameObject.activeSelf != apple)
                _apple.gameObject.SetActive(apple);
            if (_google.gameObject.activeSelf != google)
                _google.gameObject.SetActive(google);
            _apple.interactable = !_busy;
            _google.interactable = !_busy;
            _guest.interactable = !_busy;
        }

        static string Text(string key) => FacilityHud.Lookup(ShellContent.Table, key);

        void BuildIfNeeded()
        {
            if (_built)
                return;
            _built = true;
            var font = ShellWidgets.Builtin();
            var card = AccountOverlay.Frame((RectTransform)transform, CardName, new Vector2(0.22f, 0.12f), new Vector2(0.78f, 0.88f));
            _card = card;
            _backdrop = GetComponent<Image>();
            UiPanelFade.Attach(gameObject);
            _wordLead = OverlayWidgets.Label(card, "WordLogisti", font, FontStyle.Bold, MapHudPalette.Ink, TextAnchor.MiddleLeft);
            _wordTail = OverlayWidgets.Label(card, "WordCore", font, FontStyle.Bold, MapHudPalette.Cyan, TextAnchor.MiddleLeft);
            // The top bar's brand mark (ShellTopBar / MapTopHud): never translated.
            _wordLead.text = "Logisti";
            _wordTail.text = "Core";

            _title = AccountOverlay.Label(card, "Title", font, FontStyle.Bold, MapHudPalette.Text, TextAnchor.MiddleLeft, 0.06f, 0.82f, 0.84f, 0.95f);
            _body = AccountOverlay.Label(card, "Body", font, FontStyle.Normal, MapHudPalette.TextMuted, TextAnchor.UpperLeft, 0.06f, 0.64f, 0.94f, 0.8f);
            _apple = SignInBrandButtons.Apple(card, AppleName, out _appleLabel, out _appleLogo);
            _apple.onClick.AddListener(() => SignIn((int)AccountProvider.Apple));
            _google = SignInBrandButtons.Google(card, GoogleName, out _googleLabel, out _googleLogo);
            _google.onClick.AddListener(() => SignIn((int)AccountProvider.Google));
            _status = AccountOverlay.Label(card, "Status", font, FontStyle.Normal, MapHudPalette.TextMuted, TextAnchor.MiddleCenter, 0.06f, 0.04f, 0.94f, 0.18f);

            _close = OverlayWidgets.Image(card, CloseName, OverlayWidgets.Clear, false, true).gameObject.AddComponent<Button>();
            _close.targetGraphic = _close.GetComponent<Image>();
            AccountOverlay.Band((RectTransform)_close.transform, 0.86f, 0.82f, 0.98f, 0.98f);
            var glyph = OverlayWidgets.Icon(_close.transform, "Glyph", UiIcons.Close, MapHudPalette.TextMuted);
            AccountOverlay.Band(glyph.rectTransform, 0.2f, 0.2f, 0.8f, 0.8f);
            _close.onClick.AddListener(() => SetOpen(false));
            _guest = AccountOverlay.Button(card, GuestName, font, UiIcons.Check, AccountOverlay.Face, 0.12f, 0.15f, 0.88f, 0.28f, out _guestLabel);
            _guest.onClick.AddListener(ContinueAsGuest);
            _guest.gameObject.SetActive(false);
            PaintButtons();
        }
    }
}
