using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// "We cannot reach the server" (27 Dec): a signed-in player's game has no data until first setup's reads get through,
    /// and before this card it opened as an empty map with the guide over it. The card says what is wrong (no internet, or
    /// the server does not answer), that the progress is safe, and offers "Try again"; the client goes on trying by itself
    /// (<see cref="MapCompanySetup.RetrySeconds"/>) and the card closes the moment an answer comes. Nothing is sent but the
    /// reads that were due anyway.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ConnectionCard : MessageDialog
    {
        public const string ObjectName = "ConnectionCard";
        public const string CardName = "ConnectionPanel";
        public const string RetryName = "ConnectionRetry";

        static ConnectionCard _shown;

        /// <summary>Whether the phone has any network at all; tests replace it.</summary>
        internal static System.Func<bool> Online = DefaultOnline;

        Text _body;
        Button _retry;
        bool _wasOnline;
        bool _wasTrying;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeSelf;
        public bool IsOpen => gameObject.activeSelf;
        public Button RetryButton => _retry;
        public string TitleText => Title != null ? Title.text : string.Empty;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public string RetryText => _retry != null ? Label(_retry).text : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearStatics()
        {
            _shown = null;
            Online = DefaultOnline;
        }

        static bool DefaultOnline() => Application.internetReachability != NetworkReachability.NotReachable;

        public static ConnectionCard Open(Transform anchor)
        {
            var card = AccountOverlay.FindOrCreate<ConnectionCard>(anchor, ObjectName);
            if (card == null)
                return null;
            _shown = card;
            card.Open();
            return card;
        }

        /// <summary>Pure: the card stays while setup reads the backend without an answer; anything the player must do, and a finished setup, closes it.</summary>
        internal static bool Stays(CompanySetupStep step, bool needsPlayer)
        {
            return AppMoments.SetupPending(step, needsPlayer);
        }

        protected override void LateUpdate()
        {
            if (!Follow())
                return;
            base.LateUpdate();
        }

        /// <summary>Follows the setup and the network; false when the card closed (edit mode tests call it).</summary>
        internal bool Follow()
        {
            if (!Stays(MapCompanySetup.Step, MapCompanySetup.NeedsPlayer) || (!MapCompanySetup.OutOfReach && !MapCompanySetup.InFlight))
            {
                gameObject.SetActive(false);
                return false;
            }

            if (_wasOnline != Online() || _wasTrying != MapCompanySetup.InFlight)
                Paint();
            return true;
        }

        protected override string Named => CardName;
        protected override string TitleIcon => UiIcons.Offline;
        protected override Color TitleIconColor => MapHudPalette.Warn;
        protected override string TopPicture => FleetPictures.Service;
        protected override float PictureHeight => 110f;

        protected override void Write()
        {
            _wasOnline = Online();
            _wasTrying = MapCompanySetup.InFlight;
            Title.text = Text(_wasOnline ? OpsContent.ConnectionTitle : OpsContent.ConnectionOfflineTitle);
            _body.text = Text(_wasOnline ? OpsContent.ConnectionBody : OpsContent.ConnectionOfflineBody);
            var face = _retry.GetComponent<UiButtonFace>();
            face.Enable();
            face.Label.text = Text(OpsContent.SetupRetry);
            if (_wasTrying)
                face.Load(Text(OpsContent.ConnectionTrying));
        }

        protected override float Stack(float y)
        {
            return Full(_retry, Words(_body, y) + Gap + 6f);
        }

        static string Text(string key) => FacilityHud.Lookup(OpsContent.Table, key);

        protected override void BuildRows()
        {
            _body = Line("Body", UiType.Body);
            _body.color = MapHudPalette.InkSecondary;
            _retry = UiButtons.Primary(Card, RetryName, Unit);
            _retry.onClick.AddListener(Retry);
        }

        void Retry()
        {
            MapCompanySetup.RetryRead();
            Paint();
        }
    }
}
