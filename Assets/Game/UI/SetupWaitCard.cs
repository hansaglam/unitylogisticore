using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// "Getting your company ready" (31 Dec): the first start on the live server kept a signed-in player on an empty map
    /// for up to a minute, and nothing said that the game was working. While the first run waits for the server
    /// (<see cref="AppFirstRun.ShowsWait"/>) this card says what is being made ready, with a turning mark. It has no button:
    /// it goes by itself with the last answer, and a server that does not answer brings the <see cref="ConnectionCard"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SetupWaitCard : MessageDialog
    {
        public const string ObjectName = "SetupWaitCard";
        public const string CardName = "SetupWaitPanel";
        public const string SpinnerName = "SetupWaitSpinner";

        /// <summary>A shorter wait shows nothing: a server that answers at once never flashes the card.</summary>
        public const float ShowAfterSeconds = 1f;

        const float MarkGap = 8f;

        static SetupWaitCard _shown;

        Text _body;
        Text _step;
        Image _mark;
        CompanySetupStep _written;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeSelf;
        public bool IsOpen => gameObject.activeSelf;
        public string TitleText => Title != null ? Title.text : string.Empty;
        public string StepText => _step != null ? _step.text : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearStatics()
        {
            _shown = null;
        }

        public static SetupWaitCard Open(Transform anchor)
        {
            var card = AccountOverlay.FindOrCreate<SetupWaitCard>(anchor, ObjectName);
            if (card == null)
                return null;
            _shown = card;
            card.Open();
            return card;
        }

        public static void Close()
        {
            if (AnyOpen)
                _shown.gameObject.SetActive(false);
        }

        /// <summary>Pure: what is being made ready; after setup's last step the cities are still on their way.</summary>
        internal static string StepKey(CompanySetupStep step)
        {
            switch (step)
            {
                case CompanySetupStep.CreateCompany:
                case CompanySetupStep.InitializeEconomy:
                    return OpsContent.SetupBusy;
                case CompanySetupStep.ReadFleet:
                case CompanySetupStep.ProvisionFleet:
                    return OpsContent.SetupWaitFleet;
                case CompanySetupStep.ReadFacility:
                case CompanySetupStep.ProvisionFacility:
                    return OpsContent.SetupWaitFacility;
                case CompanySetupStep.Done:
                    return OpsContent.SetupWaitCities;
                default:
                    return OpsContent.SetupWaitConnect;
            }
        }

        protected override void LateUpdate()
        {
            if (Built && _written != MapCompanySetup.Step)
                Paint();
            base.LateUpdate();
        }

        /// <summary>What LateUpdate does when the setup went on; edit mode tests call it.</summary>
        internal void PaintForTests() => Paint();

        protected override string Named => CardName;
        protected override string TopPicture => FleetPictures.Dock;
        protected override float PictureHeight => 110f;

        /// <summary>The map stays in sight, as behind the welcome this card follows.</summary>
        protected override Color Behind => OverlayWidgets.Dim;

        protected override void Write()
        {
            _written = MapCompanySetup.Step;
            Title.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.SetupWaitTitle);
            _body.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.SetupWaitBody);
            _step.text = FacilityHud.Lookup(OpsContent.Table, StepKey(_written));
        }

        protected override float Stack(float y)
        {
            y = Words(_body, y) + Gap + 2f;
            var left = Left + UiMetrics.IconRow + MarkGap;
            var width = Inner - UiMetrics.IconRow - MarkGap;
            Put(_step.rectTransform, left, y, width, 16f);
            var height = Mathf.Max(UiMetrics.IconRow, Mathf.Ceil(_step.preferredHeight / Unit));
            Put(_step.rectTransform, left, y, width, height);
            // The mark turns round its middle, so it is placed by its middle.
            var mark = _mark.rectTransform;
            mark.pivot = new Vector2(0.5f, 0.5f);
            mark.anchoredPosition = new Vector2(Left + UiMetrics.IconRow * 0.5f, -(y + height * 0.5f)) * Unit;
            return y + height;
        }

        protected override void BuildRows()
        {
            _body = Line("Body", UiType.Body);
            _body.color = MapHudPalette.InkSecondary;
            _step = Line("Step", UiType.Label);
            _step.color = MapHudPalette.Cyan;
            _step.alignment = TextAnchor.MiddleLeft;
            _mark = UiGlass.Icon(Card, SpinnerName, UiIcons.Spinner, UiMetrics.IconRow, MapHudPalette.Cyan, Unit);
            var rect = _mark.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            _mark.gameObject.AddComponent<UiSpinner>();
        }
    }
}
