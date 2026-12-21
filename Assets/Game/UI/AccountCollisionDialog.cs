using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// G2 (owner, 21 Dec): a guest linked Apple or Google and that account already belongs to another company. The
    /// player chooses: keep this device's (guest) company, or switch to the account's company. Switching signs in to
    /// the account's own user; the guest user is not merged and not deleted (the copy says it can no longer be
    /// opened). Nothing happens without a tap; a failed switch keeps the choice open with one line.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AccountCollisionDialog : MonoBehaviour
    {
        public const string ObjectName = "AccountCollisionDialog";
        public const string CardName = "AccountCollisionCard";
        public const string KeepName = "CollisionKeep";
        public const string SwitchName = "CollisionSwitch";

        Text _title;
        Text _body;
        Text _status;
        Text _keepLabel;
        Text _switchLabel;
        Button _keep;
        Button _switch;
        Action<Action<AccountSignInResult>> _switchAccount;
        Action<bool> _finished;
        string _statusKey = string.Empty;
        string _painted;
        bool _busy;
        bool _built;

        public bool IsOpen => gameObject.activeSelf;
        public Button KeepButton => _keep;
        public Button SwitchButton => _switch;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public string StatusText => _status != null ? _status.text : string.Empty;
        public string KeepText => _keepLabel != null ? _keepLabel.text : string.Empty;
        public string SwitchText => _switchLabel != null ? _switchLabel.text : string.Empty;
        internal bool Busy => _busy;

        /// <summary>
        /// Opens the choice for <paramref name="result"/> (a collision); null for any other outcome.
        /// <paramref name="finished"/> gets true after a switch, false when the player keeps this device's company.
        /// </summary>
        internal static AccountCollisionDialog Open(Transform anchor, AccountSignInResult result, Action<bool> finished)
        {
            if (!result.CanSwitch)
                return null;
            var dialog = AccountOverlay.FindOrCreate<AccountCollisionDialog>(anchor, ObjectName);
            if (dialog == null)
                return null;
            dialog.BuildIfNeeded();
            dialog._switchAccount = result.SwitchAccount;
            dialog._finished = finished;
            dialog._busy = false;
            dialog._statusKey = string.Empty;
            dialog.transform.SetAsLastSibling();
            if (!dialog.gameObject.activeSelf)
                dialog.gameObject.SetActive(true);
            dialog.Paint();
            return dialog;
        }

        /// <summary>Keep this device's company: nothing is sent; the guest stays a guest.</summary>
        public void Keep()
        {
            if (_busy)
                return;
            Finish(false);
        }

        /// <summary>Switch to the account's company: one sign-in, on this tap only.</summary>
        public void Switch()
        {
            if (_busy || _switchAccount == null)
                return;
            _busy = true;
            _statusKey = ShellContent.SignInBusy;
            Paint();
            _switchAccount(OnSwitched);
        }

        void OnSwitched(AccountSignInResult result)
        {
            _busy = false;
            if (this == null)
                return;
            if (result.Succeeded)
            {
                Finish(true);
                return;
            }

            _statusKey = ShellContent.SignInFailed;
            Paint();
        }

        void Finish(bool switched)
        {
            var finished = _finished;
            _finished = null;
            _switchAccount = null;
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
            finished?.Invoke(switched);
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
            _title.text = Text(ShellContent.AccountCollisionTitle);
            _body.text = Text(ShellContent.AccountCollisionBody);
            _keepLabel.text = Text(ShellContent.AccountCollisionKeep);
            _switchLabel.text = Text(ShellContent.AccountCollisionSwitch);
            _status.text = _statusKey.Length > 0 ? Text(_statusKey) : string.Empty;
            _keep.interactable = !_busy;
            _switch.interactable = !_busy;
        }

        static string Text(string key) => FacilityHud.Lookup(ShellContent.Table, key);

        void BuildIfNeeded()
        {
            if (_built)
                return;
            _built = true;
            var font = ShellWidgets.Builtin();
            var card = AccountOverlay.Frame((RectTransform)transform, CardName, new Vector2(0.2f, 0.1f), new Vector2(0.8f, 0.9f));
            UiPanelFade.Attach(gameObject);
            _title = AccountOverlay.Label(card, "Title", font, FontStyle.Bold, MapHudPalette.Text, TextAnchor.MiddleLeft, 0.06f, 0.82f, 0.94f, 0.95f);
            _body = AccountOverlay.Label(card, "Body", font, FontStyle.Normal, MapHudPalette.TextMuted, TextAnchor.UpperLeft, 0.06f, 0.5f, 0.94f, 0.8f);
            _keep = AccountOverlay.Button(card, KeepName, font, UiIcons.Check, AccountOverlay.Face, 0.08f, 0.32f, 0.92f, 0.46f, out _keepLabel);
            _keep.onClick.AddListener(Keep);
            _switch = AccountOverlay.Button(card, SwitchName, font, UiIcons.SignIn, AccountOverlay.Face, 0.08f, 0.15f, 0.92f, 0.29f, out _switchLabel);
            _switch.onClick.AddListener(Switch);
            _status = AccountOverlay.Label(card, "Status", font, FontStyle.Normal, MapHudPalette.TextMuted, TextAnchor.MiddleCenter, 0.06f, 0.02f, 0.94f, 0.13f);
        }
    }
}
