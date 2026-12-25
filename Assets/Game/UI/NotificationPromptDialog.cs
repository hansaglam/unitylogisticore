using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// v2.0 plan B3: our explainer before the system's notification prompt, once, after the player's first collected
    /// delivery: "Don't miss events and announcements", one line, "Turn on notifications" and "Not now". Either answer
    /// is final for the ask (<see cref="AppNotifications.Asked"/>); Settings keeps the switch.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NotificationPromptDialog : MonoBehaviour
    {
        public const string ObjectName = "NotificationPrompt";
        public const string CardName = "NotificationPromptCard";
        public const string YesName = "NotificationYes";
        public const string NoName = "NotificationNo";

        static NotificationPromptDialog _shown;

        Text _title;
        Text _body;
        Text _yesLabel;
        Text _noLabel;
        Button _yes;
        Button _no;
        string _painted;
        bool _built;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeSelf;
        public bool IsOpen => gameObject.activeSelf;
        public Button YesButton => _yes;
        public Button NoButton => _no;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string YesText => _yesLabel != null ? _yesLabel.text : string.Empty;
        public string NoText => _noLabel != null ? _noLabel.text : string.Empty;

        public static NotificationPromptDialog Open(Transform anchor)
        {
            var dialog = AccountOverlay.FindOrCreate<NotificationPromptDialog>(anchor, ObjectName);
            if (dialog == null)
                return null;
            dialog.BuildIfNeeded();
            dialog.transform.SetAsLastSibling();
            if (!dialog.gameObject.activeSelf)
                dialog.gameObject.SetActive(true);
            _shown = dialog;
            dialog.Paint();
            return dialog;
        }

        /// <summary>"Turn on notifications": the system prompt follows; the dialog closes at once.</summary>
        public void Yes()
        {
            Close();
            AppAnalytics.Events.NotificationAnswer(true);
            AppNotifications.Accept();
        }

        /// <summary>"Not now": never asked again.</summary>
        public void No()
        {
            Close();
            AppAnalytics.Events.NotificationAnswer(false);
            AppNotifications.Decline();
        }

        void Close()
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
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
            _title.text = Text(ShellContent.NotifyTitle);
            _body.text = Text(ShellContent.NotifyBody);
            _yesLabel.text = Text(ShellContent.NotifyYes);
            _noLabel.text = Text(ShellContent.NotifyNo);
        }

        static string Text(string key) => FacilityHud.Lookup(ShellContent.Table, key);

        void BuildIfNeeded()
        {
            if (_built)
                return;
            _built = true;
            var font = ShellWidgets.Builtin();
            var card = AccountOverlay.Frame((RectTransform)transform, CardName, new Vector2(0.24f, 0.14f), new Vector2(0.76f, 0.86f));
            UiPanelFade.Attach(gameObject);
            var icon = OverlayWidgets.Icon(card, "Icon", UiIcons.Notifications, MapHudPalette.Amber);
            AccountOverlay.Band(icon.rectTransform, 0.06f, 0.82f, 0.13f, 0.95f);
            _title = AccountOverlay.Label(card, "Title", font, FontStyle.Bold, MapHudPalette.Text, TextAnchor.MiddleLeft, 0.16f, 0.8f, 0.94f, 0.96f);
            _body = AccountOverlay.Label(card, "Body", font, FontStyle.Normal, MapHudPalette.TextMuted, TextAnchor.UpperLeft, 0.06f, 0.42f, 0.94f, 0.76f);
            _yes = AccountOverlay.Button(card, YesName, font, UiIcons.Notifications, AccountOverlay.Face, 0.08f, 0.22f, 0.92f, 0.38f, out _yesLabel);
            _yes.onClick.AddListener(Yes);
            _no = AccountOverlay.Button(card, NoName, font, UiIcons.Close, AccountOverlay.Face, 0.08f, 0.04f, 0.92f, 0.2f, out _noLabel);
            _no.onClick.AddListener(No);
        }
    }
}
