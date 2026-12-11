using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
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

        IAccountAuthenticator _authenticator;
        Text _title;
        Text _body;
        Text _status;
        Text _appleLabel;
        Text _googleLabel;
        Button _apple;
        Button _google;
        Button _close;
        string _statusKey = string.Empty;
        string _painted;
        bool _busy;
        bool _built;

        public bool IsOpen => gameObject.activeSelf;
        public Button AppleButton => _apple;
        public Button GoogleButton => _google;
        public Button CloseButton => _close;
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
                panel.SetOpen(true);
            return panel;
        }

        public void SetOpen(bool open)
        {
            BuildIfNeeded();
            if (open)
            {
                transform.SetAsLastSibling();
                _statusKey = string.Empty;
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
                SignedIn?.Invoke();
                SetOpen(false);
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
            _title.text = Text(ShellContent.SignInTitle);
            _body.text = Text(ShellContent.SignInBody);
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
            PaintButtons();
        }
    }
}
