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
    public sealed class AccountDeletePanel : MessageDialog
    {
        public const string ObjectName = "AccountDeletePanel";
        public const string CardName = "AccountDeleteCard";
        public const string InputName = "DeleteInput";
        public const string ConfirmName = "DeleteConfirm";
        public const string CancelName = "DeleteCancel";
        public const string WebName = "DeleteWeb";
        public const string GuestName = "DeleteGuest";

        static AccountDeletePanel _shown;

        /// <summary>True while the dialog is open, its "deleted" line included: the welcome waits until it is read.</summary>
        public static bool AnyOpen => _shown != null && _shown.gameObject.activeSelf;

        AccountDeletionSession _session;
        ClientCommandAsyncInvoker _invoker;
        System.Action _signOut;
        IProviderRevoker _unlink;
        string _webUrl = AccountFeatures.DeletionWebUrl;
        Text _body;
        Text _guest;
        Text _prompt;
        Text _web;
        Text _status;
        InputField _input;
        Button _confirm;
        Button _cancel;
        string _typed = string.Empty;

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
        internal void Use(ClientCommandAsyncInvoker invoker, System.Action signOut, IProviderRevoker unlink = null)
        {
            _invoker = invoker;
            _signOut = signOut;
            _unlink = unlink;
            // A deletion on its way keeps its dialog: a new session would send it once more.
            if (_session == null || _session.State != AccountDeletionState.Busy)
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
            if (open)
            {
                if (_session == null || _session.State != AccountDeletionState.Busy)
                    Attach();
                _typed = string.Empty;
                if (_input != null)
                    _input.SetTextWithoutNotify(_typed);
                Open();
                _shown = this;
            }
            else
            {
                // While Apple's part runs nothing has been sent yet: closing the dialog ends it there.
                _session?.Cancel();
                if (gameObject.activeSelf)
                    gameObject.SetActive(false);
            }
        }

        void Attach()
        {
            if (_session != null)
                _session.Changed -= OnChanged;
            _session = new AccountDeletionSession(_invoker ?? ClientAccountFunctionsInvoker.Invoke, _signOut ?? DefaultSignOut,
                _invoker != null ? _unlink : DefaultUnlink());
            _session.Changed += OnChanged;
            Paint();
        }

        /// <summary>Apple, for a player signed in with it on a device that can ask; nobody else is asked again.</summary>
        static IProviderRevoker DefaultUnlink()
        {
            return new FirebaseAccountAuthenticator().Link == AccountLink.Apple
                ? AccountProviders.Get(AccountProvider.Apple) as IProviderRevoker
                : null;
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

        protected override string Named => CardName;
        protected override float Width => 480f;
        protected override string TitleIcon => UiIcons.DeleteAccount;
        protected override Color TitleIconColor => MapHudPalette.Warn;

        protected override void Write()
        {
            if (_session == null)
                return;
            Title.text = Text(ShellContent.DeleteTitle);
            _body.text = Text(ShellContent.DeleteBody);
            // Gold and store purchases go with the account, and the store gives no money back for it (STORE_PURCHASE_CONTRACT §8).
            if (MapPackShopStore.Current.HasPurchases)
                _body.text += " " + FacilityHud.Lookup(OpsContent.Table, OpsContent.StoreDeleteWarning);
            if (_session.AsksProvider)
                _body.text += " " + FacilityHud.Lookup(OpsContent.Table, OpsContent.DeleteAppleNote);
            _guest.text = Text(ShellContent.DeleteGuest);
            _prompt.text = OverlayWidgets.Format(Text(ShellContent.DeletePrompt), Word);
            Label(_confirm).text = Text(ShellContent.DeleteConfirm);
            var state = _session.State;
            var done = state == AccountDeletionState.Deleted;
            // Nothing is left to cancel: the button leads on to the welcome.
            Label(_cancel).text = done ? FacilityHud.Lookup(OpsContent.Table, OpsContent.SetupContinue) : Text(ShellContent.DeleteCancel);
            var web = !string.IsNullOrEmpty(_webUrl);
            if (_web.gameObject.activeSelf != web)
                _web.gameObject.SetActive(web);
            _web.text = web ? OverlayWidgets.Format(Text(ShellContent.DeleteWeb), _webUrl) : string.Empty;
            _status.text = state == AccountDeletionState.Busy ? Text(ShellContent.DeleteBusy)
                : state == AccountDeletionState.Deleted ? Text(ShellContent.DeleteDone)
                : state == AccountDeletionState.Failed ? Text(ShellContent.DeleteFailed)
                : string.Empty;
            _status.color = state == AccountDeletionState.Failed ? MapHudPalette.Warn : MapHudPalette.Cyan;
            _input.interactable = state != AccountDeletionState.Busy && !done;
            Ready(_confirm, CanConfirm);
            Ready(_cancel, !_session.Sent);
            if (_confirm.gameObject.activeSelf == done)
                _confirm.gameObject.SetActive(!done);
        }

        protected override float Stack(float y)
        {
            y = Words(_body, y);
            y = Words(_guest, y + 6f);
            y = Words(_prompt, y + 12f) + 6f;
            Put((RectTransform)_input.transform, Left, y, Inner, UiMetrics.SecondaryHeight);
            y += UiMetrics.SecondaryHeight;
            if (_web.gameObject.activeSelf)
                y = Words(_web, y + 6f);
            if (_status.text.Length > 0)
                y = Words(_status, y + 6f);
            return Pair(_cancel, _confirm, y + 14f);
        }

        static string Text(string key) => FacilityHud.Lookup(ShellContent.Table, key);

        protected override void BuildRows()
        {
            _body = Line("Body", UiType.Secondary);
            // The guest line in the palette's warning colour, the one the button kit gives work that cannot be undone.
            _guest = Line(GuestName, UiType.Secondary);
            _guest.color = MapHudPalette.Warn;
            _prompt = Line("Prompt", UiType.CardTitleStrong);
            _input = BuildInput();
            _web = Line(WebName, UiType.Label);
            _status = Line("Status", UiType.Secondary);
            _cancel = UiButtons.Secondary(Card, CancelName, Unit);
            _cancel.onClick.AddListener(() => SetOpen(false));
            _confirm = UiButtons.Secondary(Card, ConfirmName, Unit, true);
            _confirm.onClick.AddListener(Confirm);
            _input.onValueChanged.AddListener(Typed);
        }

        void Typed(string value)
        {
            _typed = value;
            Paint();
        }

        InputField BuildInput()
        {
            var face = UiGlass.Card(Card, InputName, Unit, out var fill);
            fill.raycastTarget = true;
            var text = UiGlass.Label(face, "Text", UiType.Body, Unit);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(12f * Unit, 0f);
            rect.offsetMax = new Vector2(-12f * Unit, 0f);
            var input = face.gameObject.AddComponent<InputField>();
            input.targetGraphic = fill;
            input.textComponent = text;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 16;
            input.contentType = InputField.ContentType.Standard;
            input.keyboardType = TouchScreenKeyboardType.Default;
            input.SetTextWithoutNotify(_typed);
            return input;
        }
    }
}
