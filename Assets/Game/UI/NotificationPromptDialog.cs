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
    public sealed class NotificationPromptDialog : MessageDialog
    {
        public const string ObjectName = "NotificationPrompt";
        public const string CardName = "NotificationPromptCard";
        public const string YesName = "NotificationYes";
        public const string NoName = "NotificationNo";

        static NotificationPromptDialog _shown;

        Text _body;
        Button _yes;
        Button _no;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeSelf;
        public bool IsOpen => gameObject.activeSelf;
        public Button YesButton => _yes;
        public Button NoButton => _no;
        public string TitleText => Title != null ? Title.text : string.Empty;
        public string YesText => _yes != null ? Label(_yes).text : string.Empty;
        public string NoText => _no != null ? Label(_no).text : string.Empty;

        public static NotificationPromptDialog Open(Transform anchor)
        {
            var dialog = AccountOverlay.FindOrCreate<NotificationPromptDialog>(anchor, ObjectName);
            if (dialog == null)
                return null;
            _shown = dialog;
            dialog.Open();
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

        protected override string Named => CardName;
        protected override string TitleIcon => UiIcons.Notifications;
        protected override string TopPicture => FleetPictures.Road;

        protected override void Write()
        {
            Title.text = Text(ShellContent.NotifyTitle);
            _body.text = Text(ShellContent.NotifyBody);
            Label(_yes).text = Text(ShellContent.NotifyYes);
            Label(_no).text = Text(ShellContent.NotifyNo);
        }

        protected override float Stack(float y)
        {
            return Pair(_no, _yes, Words(_body, y) + Gap + 6f);
        }

        static string Text(string key) => FacilityHud.Lookup(ShellContent.Table, key);

        protected override void BuildRows()
        {
            _body = Line("Body", UiType.Body);
            _body.color = MapHudPalette.InkSecondary;
            _yes = UiButtons.Primary(Card, YesName, Unit);
            _yes.onClick.AddListener(Yes);
            _no = UiButtons.Secondary(Card, NoName, Unit);
            _no.onClick.AddListener(No);
        }
    }
}
