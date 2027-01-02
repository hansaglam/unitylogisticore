using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// "A new name for your company" (2 Jan 2027, phone notes 1.4), opened from the Company screen: the name in its field, what the
    /// change costs in the server's own numbers and one button. It stands at the screen's top so a phone's keyboard leaves the
    /// field in view.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CompanyRenameDialog : MessageDialog
    {
        public const string ObjectName = "CompanyRenameDialog";
        public const string CardName = "CompanyRenameCard";

        static CompanyRenameDialog _shown;

        CompanyNameEntry _entry;
        Text _body;
        Text _status;
        Button _cancel;
        Button _change;
        ClientNameChange _price;
        string _name = "";
        string _typed = "";
        string _reason = "";
        string _sent = "";
        bool _focus;
        Action<CompanyRenameResult> _renamed;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeInHierarchy;
        internal InputField Field => _entry.Field;
        internal Button ChangeButton => _change;
        internal Button CancelButton => _cancel;
        internal string TitleText => Title.text;
        internal string BodyText => _body.text;
        internal string StatusText => _status.text;
        internal string ChangeText => Label(_change).text;

        /// <summary>Opens the card for <paramref name="name"/>; null when the server named no price for a change.</summary>
        internal static CompanyRenameDialog Open(Transform anchor, string name, ClientNameChange price, Action<CompanyRenameResult> renamed)
        {
            if (!price.Present)
                return null;
            var dialog = AccountOverlay.FindOrCreate<CompanyRenameDialog>(anchor, ObjectName);
            if (dialog == null)
                return null;
            _shown = dialog;
            dialog._name = dialog._typed = name ?? "";
            dialog._price = price;
            dialog._renamed = renamed;
            dialog._reason = dialog._sent = "";
            dialog._focus = true;
            dialog.Open();
            return dialog;
        }

        protected override string Named => CardName;
        protected override float Width => 400f;
        protected override string TitleIcon => UiIcons.Company;
        protected override bool AtTop => true;

        protected override void Write()
        {
            Title.text = Text(OpsContent.RenameTitle);
            _entry.Hint.text = Text(OpsContent.SetupHint);
            if (_entry.Field.text != _typed)
                _entry.Field.SetTextWithoutNotify(_typed);
            var busy = CompanyRename.Busy;
            _entry.Field.interactable = !busy;
            _body.text = _price.Free
                ? _price.LaterPrice.Length > 0 ? OverlayWidgets.Format(Text(OpsContent.RenameLater), Money(_price.LaterPrice)) : ""
                : OverlayWidgets.Format(Text(OpsContent.RenamePrice), Money(_price.Price));
            // A reason belongs to the name that was sent: it goes with the first changed letter.
            var reason = !busy && _reason.Length > 0 && _typed == _sent ? _reason : "";
            _status.text = busy ? Text(OpsContent.RenameBusy) : reason.Length > 0 ? CompanyNamePanel.ReasonText(reason, Text(reason), LocaleService.CurrentCulture) : "";
            _status.color = busy ? MapHudPalette.InkMuted : MapHudPalette.Warn;
            var typed = ClientSetupRequests.TrimName(_typed);
            Ready(_cancel, !busy);
            Ready(_change, !busy && typed.Length > 0 && typed != _name);
            // After Ready: a button that stops waiting takes back the words it had before.
            Label(_cancel).text = Text(OpsContent.RenameCancel);
            Label(_change).text = Text(_price.Free ? OpsContent.RenameFree : OpsContent.RenamePaid);
            if (busy)
                _change.GetComponent<UiButtonFace>().Load(null);
        }

        protected override float Stack(float y)
        {
            Put(_entry.Root, Left, y + 2f, Inner, CompanyNameEntry.Height);
            y += 2f + CompanyNameEntry.Height + Gap;
            y = Words(_body, y);
            if (_status.text.Length > 0)
                y = Words(_status, y + (_body.text.Length > 0 ? 6f : 0f));
            return Pair(_cancel, _change, y + Gap + 2f);
        }

        protected override void BuildRows()
        {
            _entry = CompanyNameEntry.Build(Card, "Name", Unit);
            _entry.Field.onValueChanged.AddListener(Typed);
            _body = Line("Body", UiType.Secondary);
            _status = Line("Status", UiType.Secondary);
            _cancel = UiButtons.Secondary(Card, "Cancel", Unit);
            _cancel.onClick.AddListener(Close);
            _change = UiButtons.Primary(Card, "Change", Unit);
            _change.onClick.AddListener(Change);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!_focus || !Built)
                return;
            _focus = false;
            _entry.Field.ActivateInputField();
        }

        void OnDisable()
        {
            _focus = false;
            if (_shown == this)
                _shown = null;
        }

        void Typed(string value)
        {
            _typed = value ?? "";
            Paint();
        }

        void Close()
        {
            if (!CompanyRename.Busy)
                gameObject.SetActive(false);
        }

        void Change()
        {
            if (CompanyRename.Busy || !Ready())
                return;
            _sent = _typed;
            CompanyRename.Send(_typed, (result, reason) =>
            {
                if (this == null)
                    return;
                _reason = reason;
                if (!result.HasValue)
                {
                    if (gameObject.activeSelf)
                        Paint();
                    return;
                }

                gameObject.SetActive(false);
                _renamed?.Invoke(result.Value);
            });
            if (CompanyRename.Busy)
                Paint();
        }

        bool Ready()
        {
            var typed = ClientSetupRequests.TrimName(_typed);
            return typed.Length > 0 && typed != _name;
        }

        string Money(string minor) => MapDeliveryResult.MoneyText(minor, _price.Currency, _price.Scale, LocaleService.CurrentCulture);

        static string Text(string key) => FacilityHud.Lookup(OpsContent.Table, key);
    }
}
