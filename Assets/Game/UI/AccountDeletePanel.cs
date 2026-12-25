using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// İ7 delete-account dialog from Settings: what is lost, "Type SİL to confirm" (the language's word), a text
    /// field, Cancel and "Delete for good". The delete button works only while the typed word matches. One tap is
    /// one deleteMyAccount call (<see cref="AccountDeletionSession"/>): never retried on its own; after a failure the
    /// player may tap again. On success the session is signed out and the dialog shows the done line. When the owner
    /// has published the web deletion page (<see cref="AccountFeatures.DeletionWebUrl"/>) a line names it. In the
    /// game the call is behind LIVE_HOLD until the live launch.
    /// İ9 (owner, 21 Dec): the dialog opens for every player, guests (anonymous) included, whatever
    /// <see cref="AccountFeatures.SignIn"/> says. The body says the deletion cannot be undone; a warning line under it
    /// (<see cref="GuestName"/>) tells a guest that the progress on this device is lost too.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AccountDeletePanel : MonoBehaviour
    {
        public const string ObjectName = "AccountDeletePanel";
        public const string CardName = "AccountDeleteCard";
        public const string InputName = "DeleteInput";
        public const string ConfirmName = "DeleteConfirm";
        public const string CancelName = "DeleteCancel";
        public const string WebName = "DeleteWeb";
        public const string GuestName = "DeleteGuest";

        AccountDeletionSession _session;
        ClientCommandAsyncInvoker _invoker;
        System.Action _signOut;
        string _webUrl = AccountFeatures.DeletionWebUrl;
        Text _title;
        Text _body;
        Text _guest;
        Text _prompt;
        Text _web;
        Text _status;
        Text _confirmLabel;
        Text _cancelLabel;
        InputField _input;
        Button _confirm;
        Button _cancel;
        string _painted;
        bool _built;

        public bool IsOpen => gameObject.activeSelf;
        public InputField Input => _input;
        public Button ConfirmButton => _confirm;
        public Button CancelButton => _cancel;
        public string StatusText => _status != null ? _status.text : string.Empty;
        public string PromptText => _prompt != null ? _prompt.text : string.Empty;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public string GuestText => _guest != null ? _guest.text : string.Empty;
        public bool WebLineShown => _web != null && _web.gameObject.activeSelf;
        public string WebText => _web != null ? _web.text : string.Empty;
        internal AccountDeletionSession Session => _session;

        /// <summary>Uses <paramref name="invoker"/> and <paramref name="signOut"/> instead of Firebase (tests, the editor emulator tool).</summary>
        internal void Use(ClientCommandAsyncInvoker invoker, System.Action signOut)
        {
            _invoker = invoker;
            _signOut = signOut;
            Attach();
        }

        /// <summary>Overrides the web deletion address (tests).</summary>
        internal void UseWebUrl(string url)
        {
            _webUrl = url ?? string.Empty;
            Paint();
        }

        /// <summary>
        /// Opens the dialog on the root canvas above <paramref name="anchor"/>, for guests and signed-in players alike
        /// (İ9: no longer behind <see cref="AccountFeatures.SignIn"/>); null only without an anchor.
        /// </summary>
        public static AccountDeletePanel Open(Transform anchor)
        {
            var panel = AccountOverlay.FindOrCreate<AccountDeletePanel>(anchor, ObjectName);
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
                if (_session == null || _session.State != AccountDeletionState.Busy)
                    Attach();
                _input.text = string.Empty;
                Paint();
            }

            if (gameObject.activeSelf != open)
                gameObject.SetActive(open);
        }

        void Attach()
        {
            if (_session != null)
                _session.Changed -= OnChanged;
            _session = new AccountDeletionSession(_invoker ?? ClientAccountFunctionsInvoker.Invoke, _signOut ?? DefaultSignOut);
            _session.Changed += OnChanged;
            Paint();
        }

        static void DefaultSignOut()
        {
            new FirebaseAccountAuthenticator().SignOut();
        }

        /// <summary>The word the player must type in the current language (DELETE, SİL, LÖSCHEN).</summary>
        internal static string Word => FacilityHud.Lookup(ShellContent.Table, ShellContent.DeleteWord);

        /// <summary>True while the typed text matches the word and no call is running.</summary>
        public bool CanConfirm => _input != null && _session != null && _session.State != AccountDeletionState.Busy &&
            _session.State != AccountDeletionState.Deleted && AccountDeletionRequest.Matches(_input.text, Word);

        /// <summary>The delete button's tap.</summary>
        public void Confirm()
        {
            if (!CanConfirm)
                return;
            _session.TryStart(_input.text, Word);
        }

        void OnChanged(AccountDeletionState state)
        {
            if (this != null)
                Paint();
        }

        void LateUpdate()
        {
            if (_painted != LocaleService.CurrentCode || (_title != null && _title.text.Length == 0))
                Paint();
        }

        void Paint()
        {
            if (!_built || _session == null)
                return;
            _painted = LocaleService.CurrentCode;
            _title.text = Text(ShellContent.DeleteTitle);
            _body.text = Text(ShellContent.DeleteBody);
            // Gold and store purchases go with the account, and the store gives no money back for it (STORE_PURCHASE_CONTRACT §8).
            if (MapPackShopStore.Current.HasPurchases)
                _body.text += " " + FacilityHud.Lookup(OpsContent.Table, OpsContent.StoreDeleteWarning);
            _guest.text = Text(ShellContent.DeleteGuest);
            _prompt.text = OverlayWidgets.Format(Text(ShellContent.DeletePrompt), Word);
            _confirmLabel.text = Text(ShellContent.DeleteConfirm);
            _cancelLabel.text = Text(ShellContent.DeleteCancel);
            var web = !string.IsNullOrEmpty(_webUrl);
            if (_web.gameObject.activeSelf != web)
                _web.gameObject.SetActive(web);
            _web.text = web ? OverlayWidgets.Format(Text(ShellContent.DeleteWeb), _webUrl) : string.Empty;
            var state = _session.State;
            _status.text = state == AccountDeletionState.Busy ? Text(ShellContent.DeleteBusy)
                : state == AccountDeletionState.Deleted ? Text(ShellContent.DeleteDone)
                : state == AccountDeletionState.Failed ? Text(ShellContent.DeleteFailed)
                : string.Empty;
            var done = state == AccountDeletionState.Deleted;
            _input.interactable = state != AccountDeletionState.Busy && !done;
            _confirm.interactable = CanConfirm;
            if (_confirm.gameObject.activeSelf == done)
                _confirm.gameObject.SetActive(!done);
        }

        static string Text(string key) => FacilityHud.Lookup(ShellContent.Table, key);

        void BuildIfNeeded()
        {
            if (_built)
                return;
            _built = true;
            var font = ShellWidgets.Builtin();
            var card = AccountOverlay.Frame((RectTransform)transform, CardName, new Vector2(0.16f, 0.06f), new Vector2(0.84f, 0.94f));
            UiPanelFade.Attach(gameObject);

            _title = AccountOverlay.Label(card, "Title", font, FontStyle.Bold, MapHudPalette.Text, TextAnchor.MiddleLeft, 0.05f, 0.86f, 0.95f, 0.97f);
            _body = AccountOverlay.Label(card, "Body", font, FontStyle.Normal, MapHudPalette.TextMuted, TextAnchor.UpperLeft, 0.05f, 0.7f, 0.95f, 0.85f);
            // The guest line in the palette's warning colour, the one the button kit gives work that cannot be undone.
            _guest = AccountOverlay.Label(card, GuestName, font, FontStyle.Bold, MapHudPalette.Warn, TextAnchor.MiddleLeft, 0.05f, 0.62f, 0.95f, 0.7f);
            _prompt = AccountOverlay.Label(card, "Prompt", font, FontStyle.Bold, MapHudPalette.Text, TextAnchor.MiddleLeft, 0.05f, 0.53f, 0.95f, 0.61f);
            _input = BuildInput(card, font);
            _web = AccountOverlay.Label(card, WebName, font, FontStyle.Normal, MapHudPalette.TextMuted, TextAnchor.MiddleLeft, 0.05f, 0.32f, 0.95f, 0.41f);
            _status = AccountOverlay.Label(card, "Status", font, FontStyle.Normal, MapHudPalette.Accent, TextAnchor.MiddleCenter, 0.05f, 0.21f, 0.95f, 0.31f);
            _cancel = AccountOverlay.Button(card, CancelName, font, UiIcons.Close, AccountOverlay.Face, 0.05f, 0.04f, 0.47f, 0.19f, out _cancelLabel);
            _cancel.onClick.AddListener(() => SetOpen(false));
            _confirm = AccountOverlay.Button(card, ConfirmName, font, UiIcons.DeleteAccount, AccountOverlay.Danger, 0.53f, 0.04f, 0.95f, 0.19f, out _confirmLabel);
            _confirm.onClick.AddListener(Confirm);
            _input.onValueChanged.AddListener(_ => Paint());
        }

        static InputField BuildInput(RectTransform card, Font font)
        {
            var face = OverlayWidgets.Image(card, InputName, AccountOverlay.Face, true, true);
            AccountOverlay.Band(face.rectTransform, 0.05f, 0.42f, 0.6f, 0.52f);
            var text = OverlayWidgets.Label(face.transform, "Text", font, FontStyle.Bold, MapHudPalette.Text, TextAnchor.MiddleLeft);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = MapTopHud.MinReadableFont;
            text.resizeTextMaxSize = AccountOverlay.MaxFont;
            AccountOverlay.Band(text.rectTransform, 0.04f, 0.1f, 0.96f, 0.9f);
            var input = face.gameObject.AddComponent<InputField>();
            input.targetGraphic = face;
            input.textComponent = text;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 16;
            input.contentType = InputField.ContentType.Standard;
            input.keyboardType = TouchScreenKeyboardType.Default;
            return input;
        }
    }
}
