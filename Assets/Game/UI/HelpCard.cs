using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Settings → Help (27 Dec): how to reach us, with the player's number to copy, so that a lost company or a purchase
    /// can be found (docs/release/destek.md). The number is the start of the company's own document id, which the backend
    /// makes with a one-way hash: neither the sign-in's user id nor anything about the person. Nothing is sent from here:
    /// "Write an e-mail" opens the phone's own mail app with the address, and the number and version in the text.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HelpCard : MessageDialog
    {
        public const string ObjectName = "HelpCard";
        public const string CardName = "HelpPanel";
        public const string CopyName = "HelpCopy";
        public const string WriteName = "HelpWrite";
        public const string PrivacyName = "HelpPrivacy";
        public const string CloseName = "HelpClose";
        const float NumberRow = 44f;
        const float CopyWidth = 112f;

        static HelpCard _shown;

        /// <summary>What opens a web or mail address and what takes a copied text; tests replace them.</summary>
        internal static System.Action<string> OpenAddress = Application.OpenURL;
        internal static System.Action<string> CopyText = DefaultCopy;

        Text _body;
        RectTransform _plate;
        Text _playerLabel;
        Text _player;
        Button _copy;
        Button _write;
        Button _privacy;
        Button _close;
        Text _foot;
        string _companyId = string.Empty;
        string _privacyUrl = AccountFeatures.PrivacyUrl;
        bool _copied;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeSelf;
        public bool IsOpen => gameObject.activeSelf;
        public Button CopyButton => _copy;
        public Button WriteButton => _write;
        public Button PrivacyButton => _privacy;
        public Button CloseButton => _close;
        public string PlayerText => _player != null ? _player.text : string.Empty;
        public string CopyLabel => _copy != null ? Label(_copy).text : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearStatics()
        {
            _shown = null;
            OpenAddress = Application.OpenURL;
            CopyText = DefaultCopy;
        }

        static void DefaultCopy(string text) => GUIUtility.systemCopyBuffer = text;

        public static HelpCard Open(Transform anchor)
        {
            var card = AccountOverlay.FindOrCreate<HelpCard>(anchor, ObjectName);
            if (card == null)
                return null;
            _shown = card;
            card._copied = false;
            card._companyId = MapCompanyStore.HasTrusted ? MapCompanyStore.Economy.CompanyId ?? string.Empty : string.Empty;
            card.Open();
            return card;
        }

        /// <summary>Another privacy address (tests); empty hides the button.</summary>
        internal void UsePrivacyUrl(string url)
        {
            _privacyUrl = url ?? string.Empty;
            Paint();
        }

        /// <summary>"4F2A-91C0-7B3E": the first twelve digits of the company's id; empty for an id of another shape.</summary>
        internal static string PlayerNumber(string companyId)
        {
            const string prefix = "co_";
            if (companyId == null || companyId.Length < prefix.Length + 12 || !companyId.StartsWith(prefix, System.StringComparison.Ordinal))
                return string.Empty;
            for (var i = prefix.Length; i < prefix.Length + 12; i++)
            {
                if (!((companyId[i] >= '0' && companyId[i] <= '9') || (companyId[i] >= 'a' && companyId[i] <= 'f')))
                    return string.Empty;
            }

            var id = companyId.Substring(prefix.Length, 12).ToUpperInvariant();
            return id.Substring(0, 4) + "-" + id.Substring(4, 4) + "-" + id.Substring(8, 4);
        }

        /// <summary>The mail the phone opens: our address, the game's name as the subject, the number and the version under the player's words.</summary>
        internal static string MailAddress(string playerNumber)
        {
            var body = "\n\n\n" + (playerNumber.Length > 0 ? playerNumber + "\n" : string.Empty) + "LogistiCore " + Application.version + ", " + Application.platform;
            return "mailto:" + AccountFeatures.SupportEmail + "?subject=LogistiCore&body=" + System.Uri.EscapeDataString(body);
        }

        protected override string Named => CardName;
        protected override float Width => 440f;
        protected override float TitleRight => UiMetrics.IconButtonBox + Pad;

        protected override void Write()
        {
            Title.text = Text(OpsContent.HelpTitle);
            _body.text = Text(OpsContent.HelpBody);
            var number = PlayerNumber(_companyId);
            _plate.gameObject.SetActive(number.Length > 0);
            _playerLabel.gameObject.SetActive(number.Length > 0);
            _player.gameObject.SetActive(number.Length > 0);
            _copy.gameObject.SetActive(number.Length > 0);
            _playerLabel.text = Text(OpsContent.HelpPlayer);
            _player.text = number;
            Label(_copy).text = Text(_copied ? OpsContent.HelpCopied : OpsContent.HelpCopy);
            Label(_write).text = Text(OpsContent.HelpWrite);
            _privacy.gameObject.SetActive(!string.IsNullOrEmpty(_privacyUrl));
            Label(_privacy).text = Text(OpsContent.HelpPrivacy);
            // For a phone without a mail app, and the version for the player's own message.
            _foot.text = AccountFeatures.SupportEmail + "  ·  " + Application.version;
        }

        protected override float Stack(float y)
        {
            y = Words(_body, y) + 12f;
            if (_plate.gameObject.activeSelf)
            {
                Put(_plate, Left, y, Inner, NumberRow + 8f);
                Put(_playerLabel.rectTransform, Left + 12f, y + 7f, Inner - CopyWidth - 28f, 16f);
                Put(_player.rectTransform, Left + 12f, y + 24f, Inner - CopyWidth - 28f, 22f);
                Put((RectTransform)_copy.transform, Left + Inner - CopyWidth - 4f, y + 4f, CopyWidth, NumberRow);
                UiButtons.FillHeight(_copy);
                y += NumberRow + 8f + 12f;
            }

            y = Pair(_privacy, _write, y) + 10f;
            Put((RectTransform)_close.transform, Wide - Pad * 0.5f - UiMetrics.IconButtonBox, Pad * 0.5f, UiMetrics.IconButtonBox, UiMetrics.IconButtonBox);
            return Words(_foot, y);
        }

        static string Text(string key) => FacilityHud.Lookup(OpsContent.Table, key);

        protected override void BuildRows()
        {
            _body = Line("Body", UiType.Body);
            _body.color = MapHudPalette.InkSecondary;
            _plate = UiGlass.Card(Card, "Number", Unit, out _);
            _playerLabel = Line("NumberLabel", UiType.Label);
            _player = Line("PlayerNumber", UiType.CardTitleStrong);
            _player.horizontalOverflow = HorizontalWrapMode.Overflow;
            _copy = UiButtons.Secondary(Card, CopyName, Unit);
            _copy.onClick.AddListener(Copy);
            _privacy = UiButtons.Secondary(Card, PrivacyName, Unit);
            _privacy.onClick.AddListener(() => OpenAddress(_privacyUrl));
            _write = UiButtons.Primary(Card, WriteName, Unit);
            _write.onClick.AddListener(() => OpenAddress(MailAddress(PlayerNumber(_companyId))));
            _foot = Line("Foot", UiType.Label);
            _close = UiButtons.Icon(Card, CloseName, UiIcons.Close, Unit);
            _close.onClick.AddListener(() => gameObject.SetActive(false));
        }

        void Copy()
        {
            CopyText(PlayerNumber(_companyId));
            _copied = true;
            Paint();
        }
    }
}
