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
    /// a sign-in or a collision choice marks it seen (PlayerPrefs, this device). Seen counts only while somebody is signed
    /// in: after a deleted account or a sign-out it is the only way back into the game (<see cref="Owed"/>).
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

        /// <summary>The welcome is still to be shown: unseen, or nobody is signed in on this device any more.</summary>
        public static bool Owed => StillOwed(Seen, ClientJobsRuntime.SignedOut, AwaitingSession);

        /// <summary>
        /// Pure (owner, 1 Jan: after "Delete account" nothing opened any more). A session on its way
        /// (<paramref name="awaitingSession"/>) is not "nobody".
        /// </summary>
        internal static bool StillOwed(bool seen, bool signedOut, bool awaitingSession)
        {
            return !seen || (signedOut && !awaitingSession);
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
    /// The sign-in card: "Sign in with Apple" and "Sign in with Google" beside a painted picture (27 Dec), the welcome
    /// with the game's name on top and "Continue as guest". A provider button shows only when
    /// <see cref="AccountFeatures.SignIn"/> is on and the authenticator has a token source for it; the card is as tall as
    /// the buttons it shows, so a phone without either offers the guest alone. Akış 9 (owner): the provider buttons
    /// follow Apple's and Google's own rules (<see cref="SignInBrandButtons"/>, docs/release/giris-dugmeleri.md), Apple
    /// first and both the same size; the welcome shows the dimmed map behind it. Every button is 44 pt tall.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AccountSignInPanel : MessageDialog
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

        /// <summary>True while it is open as a new player's welcome.</summary>
        public static bool WelcomeOpen => AnyOpen && _shown._welcome;

        const float ButtonGap = 8f;
        const float WordRow = 32f;

        /// <summary>The welcome's wordmark: the top bar's brand style, this much larger.</summary>
        public const float WordScale = 1.5f;

        IAccountAuthenticator _authenticator;
        Text _wordLead;
        Text _wordTail;
        Image _appleLogo;
        Image _googleLogo;
        Text _body;
        FounderStrip _founder;
        Text _status;
        Text _appleLabel;
        Text _googleLabel;
        Button _apple;
        Button _google;
        Button _close;
        Button _guest;
        bool _guestAlone;
        bool _welcome;
        bool _reminder;
        string _statusKey = string.Empty;
        bool _busy;

        public bool IsOpen => gameObject.activeSelf;
        public Button AppleButton => _apple;
        public Button GoogleButton => _google;
        public Button CloseButton => _close;
        public Button GuestButton => _guest;
        public bool Welcome => _welcome;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public string TitleText => Title != null ? Title.text : string.Empty;
        public string StatusText => _status != null ? _status.text : string.Empty;
        internal string StatusKey => _statusKey;
        internal FounderStrip Founder => _founder;
        internal Text WordLead => _wordLead;
        internal Text WordTail => _wordTail;
        internal Text AppleLabel => _appleLabel;
        internal Text GoogleLabel => _googleLabel;
        internal Image AppleLogo => _appleLogo;
        internal Image GoogleLogo => _googleLogo;
        internal bool Busy => _busy;

        /// <summary>Raised after a successful sign-in or link (Settings repaints its account rows).</summary>
        internal event System.Action SignedIn;

        internal IAccountAuthenticator Authenticator => _authenticator ??= new FirebaseAccountAuthenticator();

        /// <summary>Uses <paramref name="authenticator"/> instead of Firebase (tests, Settings).</summary>
        internal void UseAuthenticator(IAccountAuthenticator authenticator)
        {
            _authenticator = authenticator;
            Paint();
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

        /// <summary>The same card as a guest's one reminder (<see cref="AccountNudge"/>), with the reason in its body.</summary>
        internal static AccountSignInPanel OpenReminder(Transform anchor)
        {
            var panel = Open(anchor);
            if (panel == null)
                return null;
            panel._reminder = true;
            panel.Paint();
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
            _welcome = welcome;
            _reminder = false;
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
            if (open)
            {
                _statusKey = string.Empty;
                _shown = this;
                Open();
                return;
            }

            if (!Built)
                Fit(Screen.width, Screen.height, Screen.safeArea);
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        /// <summary>Lays the card out for a screen without a notch (tests).</summary>
        public void Fit(float screenWidth, float screenHeight)
        {
            Fit(screenWidth, screenHeight, new Rect(0f, 0f, screenWidth, screenHeight));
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
            Apply(AppFirstRun.AfterWelcomeSignIn(false, result.Outcome));
        }

        protected override string Named => CardName;
        protected override float Width => 608f;
        protected override string SidePicture => FleetPictures.ShopTruck;
        protected override float SideFocus => 0.37f;
        protected override float TitleRight => _welcome ? Pad : UiMetrics.IconButtonBox + Pad;
        // Akış 9: the welcome and the guest's reminder let the map show through, dimmed; the Settings sign-in keeps the panel backdrop.
        protected override Color Behind => _welcome || _reminder ? OverlayWidgets.Dim : OverlayWidgets.PanelBackdrop;

        protected override void Write()
        {
            Backdrop.color = Behind;
            Title.text = Text(_welcome ? ShellContent.WelcomeTitle : ShellContent.SignInTitle);
            _body.text = _reminder ? FacilityHud.Lookup(OpsContent.Table, OpsContent.KeepCompanyBody)
                : Text(_welcome ? ShellContent.WelcomeBody : ShellContent.SignInBody);
            _appleLabel.text = Text(ShellContent.SignInAppleButton);
            _googleLabel.text = Text(ShellContent.SignInGoogleButton);
            _status.text = _statusKey.Length > 0 ? Text(_statusKey) : string.Empty;
            _status.color = _statusKey == ShellContent.SignInFailed ? MapHudPalette.Warn : MapHudPalette.InkSecondary;
            _close.gameObject.SetActive(!_welcome);
            _wordLead.gameObject.SetActive(_welcome);
            _wordTail.gameObject.SetActive(_welcome);
            var apple = Authenticator.IsAvailable(AccountProvider.Apple);
            var google = Authenticator.IsAvailable(AccountProvider.Google);
            _apple.gameObject.SetActive(apple);
            _google.gameObject.SetActive(google);
            // Only where signing in is possible: without a provider the line would lead nowhere.
            _founder.Write();
            _founder.Root.gameObject.SetActive(apple || google);
            _apple.interactable = !_busy;
            _google.interactable = !_busy;
            // The only way in is the card's one amber button; beside Apple and Google it is a quiet one.
            if (_guest == null || _guestAlone != (!apple && !google))
                BuildGuest(!apple && !google);
            _guest.gameObject.SetActive(_welcome);
            Label(_guest).text = Text(ShellContent.WelcomeGuest);
            Ready(_guest, !_busy);
        }

        protected override float Above(float y)
        {
            if (!_welcome)
                return y;
            var u = Unit;
            UiTopChips.Style(_wordLead, UiTopChips.Brand, u * WordScale);
            UiTopChips.Style(_wordTail, UiTopChips.Brand, u * WordScale);
            _wordTail.color = MapHudPalette.Cyan;
            var lead = (_wordLead.preferredWidth + 1f) / u;
            Word(_wordLead, Left, y, lead);
            Word(_wordTail, Left + lead, y, _wordTail.preferredWidth / u + 2f);
            return y + WordRow;
        }

        void Word(Text text, float x, float y, float width)
        {
            Put(text.rectTransform, x, y - 4f, width, WordRow);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }

        protected override float Stack(float y)
        {
            // With the founder's strip a phone has no row left under the buttons: "connecting" and what went wrong are then said
            // in the greeting's place, and the card keeps its height.
            var founder = _founder.Root.gameObject.activeSelf;
            var instead = founder && _status.text.Length > 0;
            _body.gameObject.SetActive(!instead);
            y = Words(instead ? _status : _body, y) + Gap;
            if (founder)
                y = _founder.Place(Left, y, Inner) + ButtonGap;
            if (_apple.gameObject.activeSelf)
            {
                Put((RectTransform)_apple.transform, Left, y, Inner, SignInBrandButtons.Height);
                SignInBrandButtons.FitApple(_apple, _appleLabel, _appleLogo, Unit);
                y += SignInBrandButtons.Height + ButtonGap;
            }

            if (_google.gameObject.activeSelf)
            {
                Put((RectTransform)_google.transform, Left, y, Inner, SignInBrandButtons.Height);
                SignInBrandButtons.FitGoogle(_google, _googleLabel, _googleLogo, Unit);
                y += SignInBrandButtons.Height + ButtonGap;
            }

            if (_guest.gameObject.activeSelf)
                y = Full(_guest, y) + ButtonGap;
            y -= ButtonGap;
            if (_status.text.Length > 0 && !instead)
                y = Words(_status, y + 6f);
            Put((RectTransform)_close.transform, Wide - Pad * 0.5f - UiMetrics.IconButtonBox, Pad * 0.5f, UiMetrics.IconButtonBox, UiMetrics.IconButtonBox);
            return y;
        }

        static string Text(string key) => FacilityHud.Lookup(ShellContent.Table, key);

        protected override void BuildRows()
        {
            _wordLead = UiGlass.Label(Card, "WordLogisti", UiTopChips.Brand, Unit);
            _wordTail = UiGlass.Label(Card, "WordCore", UiTopChips.Brand, Unit);
            // The top bar's brand mark (ShellTopBar / MapTopHud): never translated.
            _wordLead.text = "Logisti";
            _wordTail.text = "Core";
            _body = Line("Body", UiType.Body);
            _body.color = MapHudPalette.InkSecondary;
            _founder = new FounderStrip(Card, Unit);
            _apple = SignInBrandButtons.Apple(Card, AppleName, out _appleLabel, out _appleLogo);
            _apple.onClick.AddListener(() => SignIn((int)AccountProvider.Apple));
            _google = SignInBrandButtons.Google(Card, GoogleName, out _googleLabel, out _googleLogo);
            _google.onClick.AddListener(() => SignIn((int)AccountProvider.Google));
            _status = Line("Status", UiType.Secondary);
            _close = UiButtons.Icon(Card, CloseName, UiIcons.Close, Unit);
            _close.onClick.AddListener(() => SetOpen(false));
            _guest = null;
        }

        void BuildGuest(bool alone)
        {
            if (_guest != null)
            {
                _guest.gameObject.SetActive(false);
                if (Application.isPlaying)
                    Destroy(_guest.gameObject);
                else
                    DestroyImmediate(_guest.gameObject);
            }

            _guestAlone = alone;
            _guest = alone ? UiButtons.Primary(Card, GuestName, Unit) : UiButtons.Secondary(Card, GuestName, Unit);
            _guest.onClick.AddListener(ContinueAsGuest);
        }
    }
}
