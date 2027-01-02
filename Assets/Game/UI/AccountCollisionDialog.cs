using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// G2 (owner, 21 Dec): a guest linked Apple or Google and that account already belongs to another player. The
    /// player chooses: switch to the account (the main button since 2 Jan 2027: a player of the first game finds the Founder
    /// reward there), or keep this device's guest company. Switching signs in to
    /// the account's own user; the guest user is not merged and not deleted (the copy says it can no longer be
    /// opened). Nothing happens without a tap; a failed switch keeps the choice open with one line.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AccountCollisionDialog : MessageDialog
    {
        public const string ObjectName = "AccountCollisionDialog";
        public const string CardName = "AccountCollisionCard";
        public const string KeepName = "CollisionKeep";
        public const string SwitchName = "CollisionSwitch";

        Text _body;
        FounderStrip _founder;
        Text _status;
        Button _keep;
        Button _switch;
        Action<Action<AccountSignInResult>> _switchAccount;
        Action<bool> _finished;
        string _statusKey = string.Empty;
        bool _busy;

        public bool IsOpen => gameObject.activeSelf;
        public Button KeepButton => _keep;
        public Button SwitchButton => _switch;
        public string TitleText => Title != null ? Title.text : string.Empty;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public string StatusText => _status != null ? _status.text : string.Empty;
        public string KeepText => _keep != null ? Label(_keep).text : string.Empty;
        public string SwitchText => _switch != null ? Label(_switch).text : string.Empty;
        internal FounderStrip Founder => _founder;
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
            dialog._switchAccount = result.SwitchAccount;
            dialog._finished = finished;
            dialog._busy = false;
            dialog._statusKey = string.Empty;
            dialog.Open();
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

        protected override string Named => CardName;
        protected override string TitleIcon => UiIcons.SignIn;

        protected override void Write()
        {
            Title.text = Text(ShellContent.AccountCollisionTitle);
            _body.text = Text(ShellContent.AccountCollisionBody);
            _founder.Write();
            Label(_keep).text = Text(ShellContent.AccountCollisionKeep);
            Label(_switch).text = Text(ShellContent.AccountCollisionSwitch);
            _status.text = _statusKey.Length > 0 ? Text(_statusKey) : string.Empty;
            Ready(_keep, !_busy);
            Ready(_switch, !_busy);
        }

        protected override float Stack(float y)
        {
            y = Words(_body, y);
            y = _founder.Place(Left, y + Gap, Inner);
            if (_status.text.Length > 0)
                y = Words(_status, y + Gap);
            // Under each other: the German names are long.
            y = Full(_switch, y + Gap + 2f);
            return Full(_keep, y + Gap);
        }

        static string Text(string key) => FacilityHud.Lookup(ShellContent.Table, key);

        protected override void BuildRows()
        {
            _body = Line("Body", UiType.Body);
            _body.color = MapHudPalette.InkSecondary;
            _status = Line("Status", UiType.Secondary);
            _status.color = MapHudPalette.Cyan;
            _founder = new FounderStrip(Card, Unit);
            _switch = UiButtons.Primary(Card, SwitchName, Unit);
            _switch.onClick.AddListener(Switch);
            _keep = UiButtons.Secondary(Card, KeepName, Unit);
            _keep.onClick.AddListener(Keep);
        }
    }
}
