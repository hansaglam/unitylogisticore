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
    /// the authenticator has a token source for it (none in the player today: see docs/release/giris.md), so with the
    /// flag off nothing here is reachable and both buttons stay hidden. Buttons use Material Symbols only; the
    /// official Apple/Google button artwork is an open owner decision (brand assets, licence row).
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

        IAccountAuthenticator _authenticator;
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
            if (welcome)
            {
                AccountOverlay.Band(_title.rectTransform, 0.06f, 0.84f, 0.94f, 0.96f);
                AccountOverlay.Band(_body.rectTransform, 0.06f, 0.62f, 0.94f, 0.83f);
                AccountOverlay.Band((RectTransform)_apple.transform, 0.12f, 0.46f, 0.88f, 0.59f);
                AccountOverlay.Band((RectTransform)_google.transform, 0.12f, 0.31f, 0.88f, 0.44f);
                AccountOverlay.Band((RectTransform)_guest.transform, 0.12f, 0.15f, 0.88f, 0.28f);
                AccountOverlay.Band(_status.rectTransform, 0.06f, 0.02f, 0.94f, 0.13f);
            }
            else
            {
                AccountOverlay.Band(_title.rectTransform, 0.06f, 0.82f, 0.84f, 0.95f);
                AccountOverlay.Band(_body.rectTransform, 0.06f, 0.64f, 0.94f, 0.8f);
                AccountOverlay.Band((RectTransform)_apple.transform, 0.12f, 0.42f, 0.88f, 0.58f);
                AccountOverlay.Band((RectTransform)_google.transform, 0.12f, 0.22f, 0.88f, 0.38f);
                AccountOverlay.Band(_status.rectTransform, 0.06f, 0.04f, 0.94f, 0.18f);
            }

            Paint();
        }

        /// <summary>G1: "Continue as guest": the welcome is seen and closes; the guest plays on.</summary>
        public void ContinueAsGuest()
        {
            if (_busy)
                return;
            FinishWelcome();
            SetOpen(false);
        }

        void FinishWelcome()
        {
            if (_welcome)
                AccountWelcome.MarkSeen();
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
                Paint();
        }

        void Paint()
        {
            if (!_built)
                return;
            _painted = LocaleService.CurrentCode;
            _title.text = Text(_welcome ? ShellContent.WelcomeTitle : ShellContent.SignInTitle);
            _body.text = Text(_welcome ? ShellContent.WelcomeBody : ShellContent.SignInBody);
            _guestLabel.text = Text(ShellContent.WelcomeGuest);
            _appleLabel.text = Text(ShellContent.SignInApple);
            _googleLabel.text = Text(ShellContent.SignInGoogle);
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
            UiPanelFade.Attach(gameObject);

            _title = AccountOverlay.Label(card, "Title", font, FontStyle.Bold, MapHudPalette.Text, TextAnchor.MiddleLeft, 0.06f, 0.82f, 0.84f, 0.95f);
            _body = AccountOverlay.Label(card, "Body", font, FontStyle.Normal, MapHudPalette.TextMuted, TextAnchor.UpperLeft, 0.06f, 0.64f, 0.94f, 0.8f);
            _apple = AccountOverlay.Button(card, AppleName, font, UiIcons.SignIn, AccountOverlay.Face, 0.12f, 0.42f, 0.88f, 0.58f, out _appleLabel);
            _apple.onClick.AddListener(() => SignIn((int)AccountProvider.Apple));
            _google = AccountOverlay.Button(card, GoogleName, font, UiIcons.SignIn, AccountOverlay.Face, 0.12f, 0.22f, 0.88f, 0.38f, out _googleLabel);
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
