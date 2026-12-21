using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The route part of the job card (İ4, İ3 client): for an offer or an accepted contract, the step chips
    /// (route → truck &amp; driver → depart), the 2–3 route options (selected orange, the others grey) with the
    /// backend's game time, km, mountain pass, toll, net and İ6 speed premium (each option's own settlement) and its active road events (a
    /// single-route job shows its one route preselected, marked "Only route"), and the depart
    /// button; for a running delivery, the arrival time (marked when it moved later), the delays, the events ahead,
    /// the last passed node and "Change route" with the plan's reroute options. It shows DTO values only, formatted
    /// for display, and sends only ids (<see cref="MapDispatch"/>). The options also go to the map preview.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapDispatchCard : MonoBehaviour
    {
        public const int MaxOptions = MapRoutePreview.MaxOptions;
        public const float DemoPollSeconds = 0.5f;

        static readonly Color Row = new Color(0.045f, 0.086f, 0.125f, 0.22f);
        static readonly Color RowSelected = new Color(0.090f, 0.210f, 0.255f, 0.62f);
        static readonly Color ChipOn = new Color(0.090f, 0.210f, 0.255f, 0.70f);
        static readonly Color ChipOff = new Color(0.045f, 0.086f, 0.125f, 0.18f);
        static readonly Color Primary = new Color(0.82f, 0.42f, 0.12f, 0.92f);
        static readonly Color Ink = MapHudPalette.Text;
        static readonly Color InkMuted = MapHudPalette.TextMuted;

        /// <summary>Copy lookup (tests swap it to see keys).</summary>
        internal static Func<string, string> Resolve = DefaultLine;

        enum CardMode
        {
            Hidden,
            Choose,
            Delivery
        }

        readonly Image[] _stepChip = new Image[3];
        readonly Button[] _stepButton = new Button[3];
        readonly Text[] _stepLabel = new Text[3];
        // The step tabs' row. Owner decision (fb6 1): the job card docks it in a host over its scrolled detail
        // (DockSteps) so the tabs stay at the top while the detail scrolls; on its own the row stays in the card.
        RectTransform _steps;
        // fb12 1: the tabs' whole text and the row width they were last fitted at (−1: fit again).
        readonly string[] _stepFull = { "", "", "" };
        float _stepsFitWidth = -1f;
        Image _stepsBack;
        // Space above and below the step tabs inside their row.
        const float StepsPad = 4f;
        float _stepsTop = -1f;
        float _stepsHeight;
        // Owner decision (13 Dec, "kabul → yola çık"): an accepted contract with its truck and driver picked goes
        // straight to the depart step. "Change" sets this to the contract: truck & driver is current again until the
        // player picks equipment, taps the depart tab or departs.
        string _assignFocus = "";
        // The depart step's one-line summary of the picked truck and driver ("06 LX 001 · Murat K.", else "Kamyon 1 · Sürücü 1") and its
        // "Change" button, which goes back to the truck & driver picker.
        RectTransform _crew;
        Text _crewText;
        Button _crewChange;
        Text _crewChangeLabel;
        string _crewLine = "";
        readonly Button[] _option = new Button[MaxOptions];
        readonly Image[] _optionSwatch = new Image[MaxOptions];
        readonly Text[] _optionTitle = new Text[MaxOptions];
        readonly Text[] _optionFacts = new Text[MaxOptions];
        readonly Image[] _optionEventIcon = new Image[MaxOptions];
        readonly Text[] _optionEvents = new Text[MaxOptions];
        readonly Button[] _reroute = new Button[MaxOptions];
        readonly Image[] _rerouteSwatch = new Image[MaxOptions];
        readonly Text[] _rerouteTitle = new Text[MaxOptions];
        readonly Text[] _rerouteFacts = new Text[MaxOptions];
        readonly Dictionary<string, string> _firstArrival = new Dictionary<string, string>();

        Text _title;
        Text _demo;
        Button _depart;
        Text _departLabel;
        Text _message;
        Image _arrivalIcon;
        Text _arrival;
        Text _arrivalLater;
        Text _delays;
        Image _aheadIcon;
        Text _ahead;
        Text _passed;
        Button _change;
        Text _changeLabel;
        Text _used;
        Text _rerouteHeader;
        Text _rerouteNote;
        Button _rerouteCancel;
        Text _rerouteCancelLabel;
        CardMode _mode;
        string _contractId = "";
        string _deliveryId = "";
        MapRouteOption[] _options = new MapRouteOption[0];
        MapRouteOption[] _reroutes = new MapRouteOption[0];
        int _optionCount;
        int _rerouteCount;
        bool _rerouteOpen;
        bool _departShown;
        float _demoPoll;
        float _countdownPoll;
        // The shown arrival countdowns (the running delivery's and its reroute options'), so Update compares
        // numbers and the card repaints only when a shown minute changes.
        readonly DateTime[] _countdownUtc = new DateTime[MaxOptions + 1];
        readonly long[] _countdownBucket = new long[MaxOptions + 1];
        int _countdownCount;
        Action _changed;
        Action<int> _stepTapped;

        public bool Visible => _mode != CardMode.Hidden && gameObject.activeSelf;
        public int OptionCount => _mode == CardMode.Choose ? _optionCount : 0;
        public bool DepartVisible => _depart != null && _depart.gameObject.activeSelf;
        public bool DepartInteractable => DepartVisible && _depart.interactable;
        public string MessageText => Shown(_message);
        public string ArrivalText => Shown(_arrival);
        public bool ArrivalLaterVisible => _arrivalLater != null && _arrivalLater.gameObject.activeSelf;
        public string DelaysText => Shown(_delays);
        public string AheadText => Shown(_ahead);
        public string PassedText => Shown(_passed);
        public bool ChangeRouteVisible => _change != null && _change.gameObject.activeSelf;
        public bool ChangeRouteInteractable => ChangeRouteVisible && _change.interactable;
        public string UsedText => Shown(_used);
        public bool RerouteOpen => _rerouteOpen && _mode == CardMode.Delivery;
        public int RerouteOptionCount => RerouteOpen ? _rerouteCount : 0;
        public bool DemoMarkVisible => _demo != null && _demo.gameObject.activeSelf;
        public string StepText(int index) => index >= 0 && index < 3 ? Shown(_stepLabel[index]) : "";
        public bool StepCurrent(int index) => index >= 0 && index < 3 && _stepChip[index] != null && _stepChip[index].color == ChipOn;
        public string OptionTitle(int index) => index >= 0 && index < OptionCount ? Shown(_optionTitle[index]) : "";
        public string OptionFacts(int index) => index >= 0 && index < OptionCount ? Shown(_optionFacts[index]) : "";
        public string OptionEvents(int index) => index >= 0 && index < OptionCount ? Shown(_optionEvents[index]) : "";
        public Color OptionColor(int index) => index >= 0 && index < OptionCount ? _optionSwatch[index].color : Color.clear;
        public bool OptionSelected(int index) => index >= 0 && index < OptionCount && _option[index].GetComponent<Image>().color == RowSelected;
        public string RerouteTitle(int index) => index >= 0 && index < RerouteOptionCount ? Shown(_rerouteTitle[index]) : "";
        public string RerouteFacts(int index) => index >= 0 && index < RerouteOptionCount ? Shown(_rerouteFacts[index]) : "";
        internal RectTransform OptionRect(int index) => index >= 0 && index < MaxOptions && _option[index] != null ? (RectTransform)_option[index].transform : null;
        internal RectTransform DepartRect => _depart != null ? (RectTransform)_depart.transform : null;
        internal Text OptionTitleLabel(int index) => index >= 0 && index < MaxOptions ? _optionTitle[index] : null;
        internal Text OptionFactsLabel(int index) => index >= 0 && index < MaxOptions ? _optionFacts[index] : null;
        internal Button StepButton(int index) => index >= 0 && index < 3 ? _stepButton[index] : null;
        internal Text StepLabel(int index) => index >= 0 && index < 3 ? _stepLabel[index] : null;
        internal Text TitleLabel => _title;

        /// <summary>The step tabs' row (in the card, or in the host given to <see cref="DockSteps"/>).</summary>
        internal RectTransform StepsRow => _steps;

        /// <summary>True while the step tabs are shown (an offer or an accepted contract before departure).</summary>
        public bool StepsShown => Visible && _steps != null && _steps.gameObject.activeSelf;

        /// <summary>Where the step row starts, from the card's top in canvas units (−1 until laid out with tabs).</summary>
        public float StepsTop => StepsShown ? _stepsTop : -1f;

        /// <summary>The step row's height with its padding: the band it covers when pinned.</summary>
        public float StepsHeight => StepsShown ? _stepsHeight : 0f;

        /// <summary>True while the row is pinned over scrolled content (its backdrop is drawn and takes taps).</summary>
        public bool StepsPinned => _stepsBack != null && _stepsBack.enabled;

        /// <summary>
        /// fb13 (owner decision on a short viewport): the step tabs live in the job screen's pinned head, above the
        /// scrolled detail, so the card keeps no place for them and drops its "Choose a route" title (the lit "Route"
        /// tab names the section). The host sets it before <see cref="LayoutHead"/>.
        /// </summary>
        internal bool StepsInHead { get; set; }
        internal Button OptionButton(int index) => index >= 0 && index < MaxOptions ? _option[index] : null;
        internal Button DepartButton => _depart;

        /// <summary>True while the depart step shows the picked truck and driver with its "Change" button.</summary>
        public bool CrewVisible => _mode == CardMode.Choose && _crew != null && _crew.gameObject.activeSelf;

        /// <summary>The summary as shown (names may end with "…" on a narrow card).</summary>
        public string CrewText => CrewVisible ? _crewText.text : "";

        /// <summary>The whole summary before fitting ("06 LX 001 · Murat K.").</summary>
        public string CrewLine => CrewVisible ? _crewLine : "";

        internal Button CrewChangeButton => _crewChange;
        internal Text CrewLabel => _crewText;
        internal Text CrewChangeLabel => _crewChangeLabel;
        internal RectTransform CrewRect => _crew;

        /// <summary>
        /// Where the depart step starts, from the card's top in canvas units: the truck &amp; driver summary when it is
        /// shown, else the depart button; −1 when neither is shown.
        /// </summary>
        internal float DepartSectionTop
        {
            get
            {
                if (CrewVisible)
                    return -_crew.anchoredPosition.y;
                return DepartVisible ? -((RectTransform)_depart.transform).anchoredPosition.y : -1f;
            }
        }

        public static MapDispatchCard Create(Transform parent, Font font, Action changed)
        {
            return Create(parent, font, changed, null);
        }

        /// <summary>
        /// As above; <paramref name="stepTapped"/> gets the step tab the player tapped (0 route, 1 truck &amp; driver,
        /// 2 depart). The job card scrolls to that part or says why it is not open yet.
        /// </summary>
        public static MapDispatchCard Create(Transform parent, Font font, Action changed, Action<int> stepTapped)
        {
            var item = new GameObject("ManagementJobsRouteCard", typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var card = item.AddComponent<MapDispatchCard>();
            card._changed = changed;
            card._stepTapped = stepTapped;
            card.Build(font);
            item.SetActive(false);
            return card;
        }

        public bool TapOption(int index)
        {
            if (_mode != CardMode.Choose || index < 0 || index >= _optionCount)
                return false;
            var ok = MapDispatch.ChooseRoute(_contractId, _options[index].RouteId);
            _changed?.Invoke();
            return ok;
        }

        /// <summary>
        /// A tap on a step tab (owner feedback 2: they looked like tabs but were pictures). Navigation only: it
        /// never sends a command. True when a shown tab was tapped.
        /// </summary>
        public bool TapStep(int index)
        {
            if (_mode != CardMode.Choose || index < 0 || index >= 3 || _stepChip[index] == null || !_stepChip[index].gameObject.activeSelf)
                return false;
            if (index == 2)
                _assignFocus = "";
            _stepTapped?.Invoke(index);
            return true;
        }

        /// <summary>
        /// "Change" on the depart step (owner decision 13 Dec): truck &amp; driver is current again and the job card
        /// scrolls to its picker (the step tab's own move). Navigation only: nothing is sent.
        /// </summary>
        public bool TapChangeCrew()
        {
            if (!CrewVisible || !_crewChange.interactable)
                return false;
            FocusAssignStep(_contractId);
            if (_stepTapped != null)
                _stepTapped(1);
            else
                _changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Truck &amp; driver of <paramref name="contractId"/> is current (even with a truck and driver picked) until the
        /// player picks equipment, taps the depart tab or departs.
        /// </summary>
        internal void FocusAssignStep(string contractId)
        {
            _assignFocus = contractId ?? "";
        }

        /// <summary>The player picked a truck, driver or trailer: the card moves on to depart when all are ready.</summary>
        internal void ReleaseAssignStep()
        {
            _assignFocus = "";
        }

        /// <summary>
        /// Owner decision (fb6 1): the step row moves into <paramref name="host"/> (over the job card's scrolled
        /// detail, drawn after it) so the job card can keep the tabs at the top while the detail scrolls.
        /// </summary>
        internal void DockSteps(RectTransform host)
        {
            if (_steps == null || host == null || _steps.parent == host)
                return;
            _steps.SetParent(host, false);
            _steps.SetAsLastSibling();
        }

        /// <summary>
        /// Places the step row in its host: <paramref name="y"/> below the host's top, <paramref name="rightInset"/>
        /// short of its right edge (fb9: clear of the detail's close button); pinned rows get their backdrop.
        /// </summary>
        internal void PlaceSteps(float y, bool pinned, float rightInset = 0f)
        {
            if (_steps == null)
                return;
            _steps.anchorMin = new Vector2(0f, 1f);
            _steps.anchorMax = new Vector2(1f, 1f);
            _steps.pivot = new Vector2(0f, 1f);
            _steps.sizeDelta = new Vector2(-Mathf.Max(0f, rightInset), _stepsHeight);
            _steps.anchoredPosition = new Vector2(0f, -y);
            if (_stepsBack != null && _stepsBack.enabled != pinned)
                _stepsBack.enabled = pinned;
            FitSteps();
        }

        /// <summary>
        /// fb12 1: the step labels from their whole text at the row's width now; again only when the width, the text or
        /// the size changed (a scroll that moves the row does not refit). A label without room yet keeps its whole text.
        /// </summary>
        void FitSteps()
        {
            var width = _steps.rect.width;
            if (Mathf.Abs(width - _stepsFitWidth) < 0.01f)
                return;
            _stepsFitWidth = width;
            for (var i = 0; i < 3; i++)
            {
                var label = _stepLabel[i];
                if (label == null)
                    continue;
                label.text = _stepFull[i] ?? "";
                if (label.rectTransform.rect.width > 8f)
                    MapManagementLayout.ClipLabel(label);
            }
        }

        public bool TapDepart()
        {
            if (!DepartVisible)
                return false;
            _assignFocus = "";
            var sent = MapDispatch.TryStart(_contractId);
            _changed?.Invoke();
            return sent;
        }

        public bool TapChangeRoute()
        {
            if (_mode != CardMode.Delivery || !ChangeRouteVisible)
                return false;
            _rerouteOpen = !_rerouteOpen;
            if (_rerouteOpen)
                MapDispatch.Dismiss();
            _changed?.Invoke();
            return true;
        }

        public bool TapReroute(int index)
        {
            if (!RerouteOpen || index < 0 || index >= _rerouteCount)
                return false;
            var sent = MapDispatch.TryReroute(_deliveryId, _reroutes[index].RouteId);
            _changed?.Invoke();
            return sent;
        }

        public void CloseReroute()
        {
            if (!_rerouteOpen)
                return;
            _rerouteOpen = false;
            _changed?.Invoke();
        }

        void Update()
        {
            if (!Application.isPlaying || _mode != CardMode.Delivery)
                return;
            _countdownPoll += Time.unscaledDeltaTime;
            if (_countdownPoll >= 1f)
            {
                _countdownPoll = 0f;
                if (CountdownChanged())
                    _changed?.Invoke();
            }

            if (!MapDispatchDemo.Active)
                return;
            _demoPoll += Time.unscaledDeltaTime;
            if (_demoPoll < DemoPollSeconds)
                return;
            _demoPoll = 0f;
            // The demo plays the server: a delay lands or the truck arrives, then the card reads again.
            MapDispatchDemo.Advance();
        }

        /// <summary>True when a shown arrival countdown would read differently now (tests drive it with a set clock).</summary>
        internal bool CountdownChanged()
        {
            for (var i = 0; i < _countdownCount; i++)
            {
                if (MapCountdownCopy.Bucket(ClientServerClock.Until(_countdownUtc[i])) != _countdownBucket[i])
                    return true;
            }

            return false;
        }

        /// <summary>
        /// "Varışa 12 dk (17:42)" for a backend arrival time, remembered for the minute tick; empty when there is no
        /// readable time (and then nothing is tracked).
        /// </summary>
        string TrackArrival(string iso, System.Globalization.CultureInfo culture)
        {
            if (!MapCountdownCopy.TryUtc(iso, out var utc))
                return "";
            if (_countdownCount < _countdownUtc.Length)
            {
                _countdownUtc[_countdownCount] = utc;
                _countdownBucket[_countdownCount] = MapCountdownCopy.Bucket(ClientServerClock.Until(utc));
                _countdownCount++;
            }

            return MapCountdownCopy.ArrivalWithClock(utc, culture, Line);
        }

        /// <summary>Hides the card and drops its map preview.</summary>
        public void Hide()
        {
            if (_mode != CardMode.Hidden)
                MapRoutePreview.Clear();
            _mode = CardMode.Hidden;
            _assignFocus = "";
            // A docked row lives outside the card, so it is hidden with it.
            if (_steps != null && _steps.gameObject.activeSelf)
                _steps.gameObject.SetActive(false);
            HideCrew();
            _countdownCount = 0;
            _contractId = "";
            _deliveryId = "";
            _rerouteOpen = false;
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        /// <summary>Fills the card for <paramref name="item"/> (the selected contract) from the DTO-backed snapshots.</summary>
        public void Present(MapJobsItem item, MapRoadDeliverySnapshot road, bool demo)
        {
            var culture = LocaleService.CurrentCulture;
            var delivering = item.DeliveryStatus == MapJobDeliveryStatus.Active
                && road.TryGet(item.DeliveryId, out var delivery)
                && delivery.Lifecycle == MapRoadLifecycle.Active;
            var choosing = !delivering
                && item.HasRouteChoice
                && !item.Expired
                && (item.ContractStatus == MapJobContractStatus.Offered || item.ContractStatus == MapJobContractStatus.Accepted);
            if (!delivering && !choosing)
            {
                Hide();
                return;
            }

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            if (item.ContractId != _contractId)
                _rerouteOpen = false;
            if (_assignFocus.Length > 0 && item.ContractId != _assignFocus)
                _assignFocus = "";
            _contractId = item.ContractId;
            _demo.text = demo ? Line(OpsContent.RouteDemo) : "";
            if (choosing)
                PresentChoice(item, culture);
            else
            {
                road.TryGet(item.DeliveryId, out delivery);
                PresentDelivery(delivery, culture);
            }
        }

        void PresentChoice(MapJobsItem item, System.Globalization.CultureInfo culture)
        {
            _mode = CardMode.Choose;
            _countdownCount = 0;
            _deliveryId = "";
            _rerouteOpen = false;
            _options = item.RouteOptions;
            _optionCount = Mathf.Min(_options.Length, MaxOptions);
            var picked = MapDispatch.ChosenIndex(item);
            var accepted = item.ContractStatus == MapJobContractStatus.Accepted;
            // Owner decision (13 Dec): an accepted contract with its truck and driver picked (the picker chooses the
            // player's free ones) is on the depart step; after "Change" truck & driver is current until the player moves on.
            var focused = _assignFocus.Length > 0 && _assignFocus == item.ContractId;
            var step = !accepted ? 0 : (!focused && MapDispatch.EquipmentReady(item) ? 2 : 1);
            _title.text = Line(OpsContent.RouteTitle);
            SetSteps(step);
            var toll = Line(OpsContent.RouteToll);
            var net = Line(OpsContent.RouteNet);
            var mountain = Line(OpsContent.RouteMountain);
            var eventsFormat = Line(OpsContent.RouteEvents);
            var selectedMark = Line(OpsContent.RouteSelected);
            var premium = Line(OpsContent.RouteSpeedPremium);
            var single = item.HasSingleRoute;
            var events = MapRoadEventsStore.Current;
            for (var i = 0; i < MaxOptions; i++)
            {
                var show = i < _optionCount;
                _option[i].gameObject.SetActive(show);
                if (!show)
                    continue;
                var option = _options[i];
                _optionSwatch[i].color = MapDispatchCopy.RouteColor(i == picked);
                var title = Line(MapDispatchCopy.KindKey(option.Kind));
                title = MapDispatchCopy.Join(title, MapDispatchCopy.Duration(option.DurationMs, culture));
                if (single)
                    title = MapDispatchCopy.Join(title, Line(OpsContent.RouteOnly));
                else if (i == picked)
                    title = MapDispatchCopy.Join(title, selectedMark);
                _optionTitle[i].text = title;
                _optionFacts[i].text = MapDispatchCopy.OptionFacts(option, culture, toll, net, mountain, false, premium);
                var eventsText = option.HasEvents ? EventNames(option.ActiveEventIds, events) : "";
                _optionEvents[i].text = eventsText.Length > 0 ? MapDispatchCopy.Format(eventsFormat, eventsText, culture) : "";
                _optionEventIcon[i].gameObject.SetActive(eventsText.Length > 0);
                _option[i].GetComponent<Image>().color = i == picked ? RowSelected : Row;
                _option[i].interactable = !MapDispatch.Busy;
            }

            _departShown = accepted;
            _depart.gameObject.SetActive(accepted);
            _depart.interactable = accepted && !MapDispatch.Busy;
            _departLabel.text = Line(OpsContent.RouteDepart);
            PresentCrew(step == 2 ? CrewSummary(item, culture) : "");
            _message.text = Line(MapDispatch.MessageFor(_contractId));
            HideDelivery();
            MapRoutePreview.Show(_contractId, _options, picked);
        }

        void PresentDelivery(MapRoadDeliveryItem delivery, System.Globalization.CultureInfo culture)
        {
            _mode = CardMode.Delivery;
            _deliveryId = delivery.DeliveryId;
            _optionCount = 0;
            _title.text = "";
            SetSteps(-1);
            for (var i = 0; i < MaxOptions; i++)
                _option[i].gameObject.SetActive(false);
            _departShown = false;
            _depart.gameObject.SetActive(false);
            HideCrew();

            var plan = delivery.Plan;
            // Owner decision (fb3): a countdown with the Türkiye clock time, never the raw backend time.
            _countdownCount = 0;
            var arrival = TrackArrival(delivery.ExpectedArrivalAt, culture);
            _arrival.text = delivery.ArrivalReady
                ? Line(OpsContent.RouteArrivalReady)
                : arrival;
            _arrivalIcon.gameObject.SetActive(_arrival.text.Length > 0);
            if (!_firstArrival.TryGetValue(delivery.DeliveryId, out var first) && delivery.HasArrival)
                _firstArrival[delivery.DeliveryId] = delivery.ExpectedArrivalAt;
            var later = !delivery.ArrivalReady
                && ((plan.Present && plan.Delays.Length > 0) || MapDispatchCopy.IsLater(delivery.ExpectedArrivalAt, first));
            _arrivalLater.text = later ? Line(OpsContent.RouteArrivalLater) : "";
            _arrivalLater.gameObject.SetActive(later);

            var events = MapRoadEventsStore.Current;
            var delays = "";
            if (plan.Present)
            {
                var format = Line(OpsContent.RouteDelay);
                for (var i = 0; i < plan.Delays.Length; i++)
                {
                    var delay = plan.Delays[i];
                    var line = MapDispatchCopy.Format(format, Line(MapDispatchCopy.EventKey(delay.Type)), MapDispatchCopy.Minutes(delay.ExtraMinutes, culture), culture);
                    delays = delays.Length == 0 ? line : delays + "\n" + line;
                }
            }

            _delays.text = delays;
            var ahead = AheadNames(delivery, plan, events);
            _ahead.text = ahead.Length > 0 ? Line(OpsContent.RouteAhead) + ": " + ahead : "";
            _aheadIcon.gameObject.SetActive(ahead.Length > 0);
            _passed.text = PassedCopy(delivery, plan, culture);

            var canChange = MapDispatch.CanReroute(delivery);
            var showChange = plan.Present && !delivery.ArrivalReady && (plan.RerouteOptions.Length > 0 || plan.RerouteLimitReached);
            _change.gameObject.SetActive(showChange);
            _change.interactable = canChange || plan.RerouteLimitReached;
            _changeLabel.text = Line(OpsContent.RouteReroute);
            _used.text = plan.Present && plan.MaxReroutes > 0
                ? MapDispatchCopy.Format(Line(OpsContent.RouteRerouteUsed), plan.RerouteCount.ToString(culture), plan.MaxReroutes.ToString(culture), culture)
                : "";
            if (!showChange)
                _rerouteOpen = false;
            if (MapDispatch.Phase == MapDispatchPhase.Done && MapDispatch.Action == MapDispatchAction.Reroute && MapDispatch.Target == _deliveryId)
                _rerouteOpen = false;

            _reroutes = plan.Present ? plan.RerouteOptions : new MapRouteOption[0];
            _rerouteCount = _rerouteOpen ? Mathf.Min(_reroutes.Length, MaxOptions) : 0;
            _rerouteHeader.text = _rerouteOpen
                ? MapDispatchCopy.Format(Line(OpsContent.RouteRerouteTitle), NodeName(_reroutes.Length > 0 ? _reroutes[0].FromNodeId : ""), culture)
                : "";
            _rerouteNote.text = !_rerouteOpen ? "" : _rerouteCount > 0 ? Line(OpsContent.RouteRerouteLost) : Line(OpsContent.RouteRerouteNone);
            _rerouteCancel.gameObject.SetActive(_rerouteOpen);
            _rerouteCancelLabel.text = Line(OpsContent.RouteRerouteCancel);
            var toll = Line(OpsContent.RouteToll);
            var net = Line(OpsContent.RouteNet);
            var mountain = Line(OpsContent.RouteMountain);
            var premium = Line(OpsContent.RouteSpeedPremium);
            for (var i = 0; i < MaxOptions; i++)
            {
                var show = i < _rerouteCount;
                _reroute[i].gameObject.SetActive(show);
                if (!show)
                    continue;
                var option = _reroutes[i];
                _rerouteSwatch[i].color = MapDispatchCopy.RouteColor(false);
                var title = MapDispatchCopy.Join(Line(MapDispatchCopy.KindKey(option.Kind)), MapDispatchCopy.Minutes(option.DriveMinutes, culture));
                var at = TrackArrival(option.ExpectedArrivalAt, culture);
                if (at.Length > 0)
                    title = MapDispatchCopy.Join(title, at);
                _rerouteTitle[i].text = title;
                _rerouteFacts[i].text = MapDispatchCopy.OptionFacts(option, culture, toll, net, mountain, false, premium);
                _reroute[i].interactable = !MapDispatch.Busy;
            }

            // "Departed" is the start command's message, kept under the contract id the command was sent for; a
            // reroute's message is under the delivery id.
            var message = MapDispatch.MessageFor(_deliveryId);
            if (string.IsNullOrEmpty(message))
                message = MapDispatch.MessageFor(_contractId);
            _message.text = Line(message);
            if (_rerouteOpen && _rerouteCount > 0)
                MapRoutePreview.Show(_deliveryId + "/reroute", _reroutes, -1);
            else
                MapRoutePreview.Clear();
        }

        void HideDelivery()
        {
            _arrival.text = "";
            _arrivalIcon.gameObject.SetActive(false);
            _arrivalLater.text = "";
            _arrivalLater.gameObject.SetActive(false);
            _delays.text = "";
            _ahead.text = "";
            _aheadIcon.gameObject.SetActive(false);
            _passed.text = "";
            _used.text = "";
            _change.gameObject.SetActive(false);
            _rerouteHeader.text = "";
            _rerouteNote.text = "";
            _rerouteCancel.gameObject.SetActive(false);
            _rerouteCount = 0;
            for (var i = 0; i < MaxOptions; i++)
                _reroute[i].gameObject.SetActive(false);
        }

        void SetSteps(int current)
        {
            var keys = new[] { OpsContent.RouteStepRoute, OpsContent.RouteStepAssign, OpsContent.RouteStepDepart };
            var shown = current >= 0;
            if (_steps.gameObject.activeSelf != shown)
                _steps.gameObject.SetActive(shown);
            _stepsFitWidth = -1f;
            for (var i = 0; i < 3; i++)
            {
                var show = shown;
                _stepChip[i].gameObject.SetActive(show);
                _stepFull[i] = show ? Line(keys[i]) : "";
                _stepLabel[i].text = _stepFull[i];
                _stepChip[i].color = i == current ? ChipOn : ChipOff;
                _stepLabel[i].color = i <= current ? Ink : InkMuted;
            }
        }

        void PresentCrew(string line)
        {
            _crewLine = line ?? "";
            var show = _crewLine.Length > 0;
            if (_crew.gameObject.activeSelf != show)
                _crew.gameObject.SetActive(show);
            _crewText.text = _crewLine;
            _crewChangeLabel.text = show ? Line(OpsContent.RouteCrewChange) : "";
            _crewChange.interactable = show && !MapDispatch.Busy;
        }

        void HideCrew()
        {
            _crewLine = "";
            if (_crew != null && _crew.gameObject.activeSelf)
                _crew.gameObject.SetActive(false);
        }

        /// <summary>
        /// "06 LX 001 · Murat K." for the picked truck and driver (and trailer when the job needs one): the backend's
        /// plate and driver name from the fleet read (owner decision 13 Dec). A missing field falls back to the fleet
        /// panel's name ("Kamyon 1 · Sürücü 1"); nothing is made up. Empty unless the picked equipment is ready.
        /// </summary>
        static string CrewSummary(MapJobsItem item, System.Globalization.CultureInfo culture)
        {
            if (!MapDispatch.EquipmentReady(item))
                return "";
            var fleet = MapDispatch.Fleet;
            var text = AssetName(fleet, MapFleetKind.Truck, MapJobsEquipmentSelection.TruckId, culture);
            text = MapDispatchCopy.Join(text, AssetName(fleet, MapFleetKind.Driver, MapJobsEquipmentSelection.DriverId, culture));
            if (item.RequiresTrailer)
                text = MapDispatchCopy.Join(text, AssetName(fleet, MapFleetKind.Trailer, MapJobsEquipmentSelection.TrailerId, culture));
            return text;
        }

        /// <summary>
        /// The backend's plate or driver name of an asset ("06 LX 001", "Murat K."); without one, the fleet panel's name:
        /// its kind and its number among that kind ("Sürücü 2").
        /// </summary>
        internal static string AssetName(MapFleetSnapshot fleet, MapFleetKind kind, string assetId, System.Globalization.CultureInfo culture)
        {
            var key = kind == MapFleetKind.Truck
                ? OpsContent.FleetKindTruck
                : kind == MapFleetKind.Driver ? OpsContent.FleetKindDriver : OpsContent.FleetKindTrailer;
            var name = Line(key);
            if (!fleet.TryGet(assetId, out var asset) || asset.Kind != kind)
                return name;
            if (asset.Identity.Length > 0)
                return asset.Identity;
            var number = MapFleetDuties.Number(fleet, asset);
            return number > 0 ? name + " " + number.ToString("N0", culture) : name;
        }

        static string EventNames(string[] ids, MapRoadEventsSnapshot events)
        {
            var text = "";
            for (var i = 0; i < ids.Length; i++)
            {
                var name = events.TryGet(ids[i], out var roadEvent)
                    ? Line(MapDispatchCopy.EventKey(roadEvent.Type))
                    : Line(OpsContent.RouteEventUnknown);
                text = MapDispatchCopy.Join(text, name);
            }

            return text;
        }

        /// <summary>The plan's events ahead, plus the world summary's events listed on this delivery (onMyRoutes).</summary>
        static string AheadNames(MapRoadDeliveryItem delivery, MapDeliveryPlan plan, MapRoadEventsSnapshot events)
        {
            var text = plan.Present ? EventNames(plan.EventsAhead, events) : "";
            if (events.Status != MapRoadEventsStatus.Ready)
                return text;
            for (var i = 0; i < events.Events.Length; i++)
            {
                var roadEvent = events.Events[i];
                if (!roadEvent.OnMyRoute || !events.OnDelivery(roadEvent.EventId, delivery.DeliveryId))
                    continue;
                if (plan.Present && Array.IndexOf(plan.EventsAhead, roadEvent.EventId) >= 0)
                    continue;
                text = MapDispatchCopy.Join(text, Line(MapDispatchCopy.EventKey(roadEvent.Type)));
            }

            return text;
        }

        static string PassedCopy(MapRoadDeliveryItem delivery, MapDeliveryPlan plan, System.Globalization.CultureInfo culture)
        {
            var nodes = delivery.Route.NodeIds;
            if (!plan.Present || nodes == null || plan.PassedNodeIndex < 0 || plan.PassedNodeIndex >= nodes.Length)
                return "";
            var name = NodeName(nodes[plan.PassedNodeIndex]);
            return name.Length > 0 ? MapDispatchCopy.Format(Line(OpsContent.RoutePassed), name, culture) : "";
        }

        /// <summary>A route node's name: a city from the Map table, a junction from the Ops table.</summary>
        internal static string NodeName(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId))
                return "";
            if (MapCities.TryGet(nodeId, out _))
                return LineIn(MapContent.Table, MapContent.CityKey(nodeId));
            var key = MapDispatchCopy.JunctionKey(nodeId);
            return key.Length > 0 ? Line(key) : "";
        }

        /// <summary>
        /// Places the card's rows from its top and returns its height. Sizes are the job card's type sizes in canvas
        /// units; every button is at least one touch target high.
        /// </summary>
        public float Layout(float width, int titleSize, int valueSize, int supportSize, int tabSize, float touch)
        {
            if (!Visible)
                return 0f;
            var head = LayoutHead(width, titleSize, valueSize, supportSize, tabSize, touch);
            return LayoutTail(head, valueSize, supportSize, tabSize, touch);
        }

        /// <summary>
        /// The route section (demo mark, title, step chips, route options) from the card's top; returns its height.
        /// The job card puts truck &amp; driver under it and then calls <see cref="LayoutTail"/> below them, so the
        /// order reads route → truck &amp; driver → depart.
        /// </summary>
        public float LayoutHead(float width, int titleSize, int valueSize, int supportSize, int tabSize, float touch)
        {
            if (!Visible)
                return 0f;
            var y = 0f;
            y = Stack(_demo, supportSize, FontStyle.Bold, MapHudPalette.Accent, y, 2.6f, 0f);
            var inHead = StepsInHead && _steps.gameObject.activeSelf;
            if (inHead)
                _title.gameObject.SetActive(false);
            else
                y = Stack(_title, valueSize, FontStyle.Bold, Ink, y + (y > 0f ? 4f : 0f), 1.5f, 0f);
            _stepsTop = -1f;
            if (_steps.gameObject.activeSelf)
            {
                var gap = 4f;
                var chipH = Mathf.Max(supportSize * 1.6f, touch * 0.55f);
                // The row: 4 above the tabs and 4 below, so a pinned row's backdrop frames them.
                _stepsTop = inHead ? -1f : y;
                _stepsHeight = StepsPad + chipH + StepsPad;
                for (var i = 0; i < 3; i++)
                {
                    // Thirds of the row, not of the card: a row kept clear of the detail's close button narrows its
                    // tabs with it (fb9).
                    var chip = _stepChip[i].rectTransform;
                    chip.anchorMin = new Vector2(i / 3f, 1f);
                    chip.anchorMax = new Vector2((i + 1) / 3f, 1f);
                    chip.pivot = new Vector2(0.5f, 1f);
                    chip.offsetMin = new Vector2(i == 0 ? 10f : gap * 0.5f, -StepsPad - chipH);
                    chip.offsetMax = new Vector2(i == 2 ? -10f : -gap * 0.5f, -StepsPad);
                    if (_stepLabel[i].fontSize != supportSize)
                    {
                        _stepLabel[i].fontSize = supportSize;
                        _stepsFitWidth = -1f;
                    }
                }

                // fb12 1: the labels are fitted where the row gets its width (PlaceSteps). A docked row is placed by
                // its host after this layout; clipping here measured the row's old size (on the first open the new
                // row's default 100 units, about 13 per label), so every tab read "…".
                if (_steps.parent == transform)
                    PlaceSteps(y, false);
                // fb13: in the pinned head the row takes no room in the card.
                if (!inHead)
                    y += StepsPad + chipH;
            }

            for (var i = 0; i < MaxOptions; i++)
            {
                if (_option[i].gameObject.activeSelf)
                    y = LayoutOption(_option[i], _optionSwatch[i], _optionTitle[i], _optionFacts[i], _optionEvents[i], _optionEventIcon[i], y + 6f, valueSize, supportSize, touch);
            }

            return y;
        }

        /// <summary>
        /// The rest of the card (depart, arrival, delays, reroute, message) from <paramref name="top"/> in the card's
        /// own units; sets the card's height and returns it.
        /// </summary>
        public float LayoutTail(float top, int valueSize, int supportSize, int tabSize, float touch)
        {
            if (!Visible)
                return 0f;
            var y = top;
            if (CrewVisible)
                y = LayoutCrew(y + 8f, valueSize, tabSize, touch);
            if (_depart.gameObject.activeSelf)
            {
                PlaceButton(_depart, y + 8f, touch);
                _departLabel.fontSize = tabSize;
                y += 8f + touch;
            }

            var arrivalTop = y + 6f;
            y = Stack(_arrival, valueSize, FontStyle.Bold, Ink, arrivalTop, 1.5f, 0f, valueSize * 1.2f + 6f);
            PlaceIcon(_arrivalIcon, arrivalTop, valueSize);
            y = Stack(_arrivalLater, supportSize, FontStyle.Bold, MapDispatchCopy.EventColor, y + 2f, 1.4f, 0f);
            y = Stack(_delays, supportSize, FontStyle.Normal, MapDispatchCopy.EventColor, y + 2f, 4.8f, 0f);
            var aheadTop = y + 4f;
            y = Stack(_ahead, supportSize, FontStyle.Normal, Ink, aheadTop, 2.6f, 0f, supportSize * 1.2f + 6f);
            PlaceIcon(_aheadIcon, aheadTop, supportSize);
            y = Stack(_passed, supportSize, FontStyle.Normal, InkMuted, y + 2f, 1.4f, 0f);
            y = Stack(_used, supportSize, FontStyle.Normal, InkMuted, y + 2f, 1.4f, 0f);
            if (_change.gameObject.activeSelf)
            {
                PlaceButton(_change, y + 6f, touch);
                _changeLabel.fontSize = tabSize;
                y += 6f + touch;
            }

            y = Stack(_rerouteHeader, valueSize, FontStyle.Bold, Ink, y + 6f, 1.5f, 0f);
            for (var i = 0; i < MaxOptions; i++)
            {
                if (_reroute[i].gameObject.activeSelf)
                    y = LayoutOption(_reroute[i], _rerouteSwatch[i], _rerouteTitle[i], _rerouteFacts[i], null, null, y + 6f, valueSize, supportSize, touch);
            }

            y = Stack(_rerouteNote, supportSize, FontStyle.Normal, InkMuted, y + 4f, 2.6f, 0f);
            if (_rerouteCancel.gameObject.activeSelf)
            {
                PlaceButton(_rerouteCancel, y + 6f, touch);
                _rerouteCancelLabel.fontSize = tabSize;
                y += 6f + touch;
            }

            y = Stack(_message, supportSize, FontStyle.Bold, MapHudPalette.Accent, y + 6f, 3.6f, 0f);
            var rect = (RectTransform)transform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, y + 4f);
            return y + 4f;
        }

        /// <summary>
        /// The truck &amp; driver summary on one line, "Change" at its right a full touch target. The button is as wide
        /// as its word; only the names may end with "…".
        /// </summary>
        float LayoutCrew(float y, int valueSize, int tabSize, float touch)
        {
            var row = _crew;
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0f, 1f);
            row.anchoredPosition = new Vector2(10f, -y);
            row.sizeDelta = new Vector2(-20f, touch);
            var label = _crewChangeLabel;
            label.fontSize = tabSize;
            MapJobsView.Weight(label, FontStyle.Bold);
            var changeW = Mathf.Max(
                MapManagementLayout.ControlWidth(label.text, tabSize, touch * 1.6f, 12f),
                MapTextFit.Width(label, label.text) + 2f * 12f + 4f);
            var change = (RectTransform)_crewChange.transform;
            change.anchorMin = new Vector2(1f, 0.5f);
            change.anchorMax = new Vector2(1f, 0.5f);
            change.pivot = new Vector2(1f, 0.5f);
            change.sizeDelta = new Vector2(changeW, touch);
            change.anchoredPosition = Vector2.zero;
            var text = _crewText.rectTransform;
            text.anchorMin = new Vector2(0f, 0f);
            text.anchorMax = new Vector2(1f, 1f);
            text.pivot = new Vector2(0f, 0.5f);
            text.offsetMin = new Vector2(0f, 0f);
            text.offsetMax = new Vector2(-(changeW + 8f), 0f);
            MapJobsView.Weight(_crewText, FontStyle.Bold);
            _crewText.color = Ink;
            _crewText.alignment = TextAnchor.MiddleLeft;
            MapTextFit.Line(_crewText, _crewLine, valueSize, valueSize - 3);
            return y + touch;
        }

        /// <summary>Lines of a facts text (the İ6 speed premium has its own line).</summary>
        static int Lines(string text)
        {
            var lines = 1;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                    lines++;
            }

            return lines;
        }

        float LayoutOption(Button button, Image swatch, Text title, Text facts, Text events, Image eventIcon, float y, int valueSize, int supportSize, float touch)
        {
            var pad = 6f;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(10f, -y);
            rect.sizeDelta = new Vector2(-20f, rect.sizeDelta.y);

            // Owner feedback on the 2nd İ4 test: the panel's text is now the size of the rest of the UI, so the
            // option measures its text at its width. The title stays one line (may step down 3 points, then "…");
            // facts and events wrap at word boundaries and the option grows to hold every line.
            var titleH = valueSize * 1.25f;
            Text(title, valueSize, FontStyle.Bold, Ink);
            PlaceTop(title.rectTransform, 16f, pad, titleH, 8f);
            MapTextFit.Line(title, title.text, valueSize, valueSize - 3);
            var factsH = 0f;
            if (!string.IsNullOrEmpty(facts.text))
            {
                Text(facts, supportSize, FontStyle.Normal, InkMuted);
                PlaceTop(facts.rectTransform, 16f, pad + titleH, supportSize * 1.25f, 8f);
                var wrapped = MapTextFit.Words(facts, facts.text, supportSize, supportSize - 2);
                factsH = Mathf.Max(supportSize * 1.25f * Lines(facts.text), wrapped + 2f);
            }

            var eventsH = 0f;
            if (events != null && !string.IsNullOrEmpty(events.text))
            {
                Text(events, supportSize, FontStyle.Normal, MapDispatchCopy.EventColor);
                PlaceTop(events.rectTransform, 16f + supportSize * 1.1f + 4f, pad + titleH + factsH, supportSize * 1.25f, 8f);
                var wrapped = MapTextFit.Words(events, events.text, supportSize, supportSize - 2);
                eventsH = Mathf.Max(supportSize * 1.25f, wrapped + 2f);
            }

            var height = Mathf.Max(touch, pad + titleH + factsH + eventsH + pad);
            rect.sizeDelta = new Vector2(-20f, height);
            var bar = swatch.rectTransform;
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(0f, 1f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.sizeDelta = new Vector2(6f, -8f);
            bar.anchoredPosition = new Vector2(4f, 0f);
            PlaceTop(facts.rectTransform, 16f, pad + titleH, factsH, 8f);
            facts.gameObject.SetActive(factsH > 0f);
            if (events != null)
            {
                var iconSize = supportSize * 1.1f;
                PlaceTop(events.rectTransform, 16f + iconSize + 4f, pad + titleH + factsH, eventsH, 8f);
                events.gameObject.SetActive(eventsH > 0f);
                if (eventIcon != null)
                {
                    var icon = eventIcon.rectTransform;
                    icon.anchorMin = new Vector2(0f, 1f);
                    icon.anchorMax = new Vector2(0f, 1f);
                    icon.pivot = new Vector2(0f, 1f);
                    icon.sizeDelta = new Vector2(iconSize, iconSize);
                    icon.anchoredPosition = new Vector2(16f, -(pad + titleH + factsH));
                }
            }

            return y + height;
        }

        static void Text(Text label, int size, FontStyle style, Color color)
        {
            label.fontSize = size;
            MapJobsView.Weight(label, style);
            label.color = color;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        static void PlaceButton(Button button, float y, float touch)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(10f, -y);
            rect.sizeDelta = new Vector2(-20f, touch);
        }

        static void PlaceIcon(Image icon, float y, int size)
        {
            var rect = icon.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(size * 1.2f, size * 1.2f);
            rect.anchoredPosition = new Vector2(10f, -y);
        }

        static float Stack(Text label, int size, FontStyle style, Color color, float y, float lines, float rightReserve, float leftInset = 0f)
        {
            var show = !string.IsNullOrEmpty(label.text);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            Text(label, size, style, color);
            // fb12 1: the width first, then the measure (preferredHeight wraps at the label's current width).
            PlaceTop(label.rectTransform, 10f + leftInset, y, size * 1.2f, rightReserve);
            var height = Mathf.Max(size * 1.2f, Mathf.Min(label.preferredHeight + 2f, size * lines));
            PlaceTop(label.rectTransform, 10f + leftInset, y, height, rightReserve);
            return y + height;
        }

        static void PlaceTop(RectTransform rect, float pad, float y, float height, float rightReserve)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(pad, -y);
            rect.sizeDelta = new Vector2(-(pad + 10f + rightReserve), height);
        }

        void Build(Font font)
        {
            var root = (RectTransform)transform;
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            _demo = Label(root, "Demo", font);
            _title = Label(root, "Title", font);
            var steps = new GameObject("ManagementJobsRouteSteps", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            steps.hideFlags = HideFlags.DontSave;
            steps.transform.SetParent(root, false);
            _steps = (RectTransform)steps.transform;
            // Drawn only while pinned over scrolled content: it hides what passes under the tabs and takes those taps.
            _stepsBack = steps.GetComponent<Image>();
            // The panel's own opaque surface (fb8 3): nothing scrolled under the pinned tabs shows through.
            _stepsBack.color = MapManagementPanel.Surface;
            _stepsBack.raycastTarget = true;
            _stepsBack.enabled = false;
            for (var i = 0; i < 3; i++)
            {
                // Named like the card's other tappable parts (ManagementJobsRoute…), which the map shell's
                // raycast list allows; a bare "Step0" read as a stray blocker.
                var chip = new GameObject("ManagementJobsRouteStep" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                chip.hideFlags = HideFlags.DontSave;
                chip.transform.SetParent(_steps, false);
                _stepChip[i] = chip.GetComponent<Image>();
                // A tab takes taps (it was a picture with raycastTarget off and no Button).
                _stepChip[i].raycastTarget = true;
                _stepButton[i] = chip.AddComponent<Button>();
                _stepButton[i].targetGraphic = _stepChip[i];
                var step = i;
                _stepButton[i].onClick.AddListener(() => TapStep(step));
                _stepLabel[i] = Label(chip.transform, "Label", font);
                _stepLabel[i].alignment = TextAnchor.MiddleCenter;
                var label = _stepLabel[i].rectTransform;
                label.anchorMin = Vector2.zero;
                label.anchorMax = Vector2.one;
                label.offsetMin = new Vector2(4f, 0f);
                label.offsetMax = new Vector2(-4f, 0f);
            }

            for (var i = 0; i < MaxOptions; i++)
            {
                var slot = i;
                _option[i] = Option(root, "ManagementJobsRouteOption" + i, font, out _optionSwatch[i], out _optionTitle[i], out _optionFacts[i]);
                _optionEvents[i] = Label(_option[i].transform, "Events", font);
                _optionEventIcon[i] = Icon(_option[i].transform, "EventIcon", UiIcons.RoadEvent, MapDispatchCopy.EventColor);
                _option[i].onClick.AddListener(() => TapOption(slot));
                _option[i].gameObject.SetActive(false);
            }

            var crew = new GameObject("ManagementJobsRouteCrew", typeof(RectTransform));
            crew.hideFlags = HideFlags.DontSave;
            crew.transform.SetParent(root, false);
            _crew = (RectTransform)crew.transform;
            _crewText = Label(_crew, "Summary", font);
            _crewChange = Action(_crew, "ManagementJobsRouteCrewChange", font, Row, out _crewChangeLabel);
            _crewChange.onClick.AddListener(() => TapChangeCrew());
            var changeLabel = _crewChangeLabel.rectTransform;
            changeLabel.offsetMin = new Vector2(12f, 0f);
            changeLabel.offsetMax = new Vector2(-12f, 0f);
            _crewChangeLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            crew.SetActive(false);
            _depart = Action(root, "ManagementJobsRouteDepart", font, Primary, out _departLabel);
            _depart.onClick.AddListener(() => TapDepart());
            _arrivalIcon = Icon(root, "ArrivalIcon", UiIcons.Duration, Ink);
            _arrival = Label(root, "Arrival", font);
            _arrivalLater = Label(root, "ArrivalLater", font);
            _delays = Label(root, "Delays", font);
            _aheadIcon = Icon(root, "AheadIcon", UiIcons.RoadEvent, MapDispatchCopy.EventColor);
            _ahead = Label(root, "Ahead", font);
            _passed = Label(root, "Passed", font);
            _used = Label(root, "Used", font);
            _change = Action(root, "ManagementJobsRouteChange", font, Row, out _changeLabel);
            _change.onClick.AddListener(() => TapChangeRoute());
            var changeIcon = Icon(_change.transform, "Icon", UiIcons.Reroute, Ink);
            var changeIconRect = changeIcon.rectTransform;
            changeIconRect.anchorMin = new Vector2(0f, 0.5f);
            changeIconRect.anchorMax = new Vector2(0f, 0.5f);
            changeIconRect.pivot = new Vector2(0f, 0.5f);
            changeIconRect.sizeDelta = new Vector2(22f, 22f);
            changeIconRect.anchoredPosition = new Vector2(10f, 0f);
            _rerouteHeader = Label(root, "RerouteHeader", font);
            for (var i = 0; i < MaxOptions; i++)
            {
                var slot = i;
                _reroute[i] = Option(root, "ManagementJobsRouteReroute" + i, font, out _rerouteSwatch[i], out _rerouteTitle[i], out _rerouteFacts[i]);
                _reroute[i].onClick.AddListener(() => TapReroute(slot));
                _reroute[i].gameObject.SetActive(false);
            }

            _rerouteNote = Label(root, "RerouteNote", font);
            _rerouteCancel = Action(root, "ManagementJobsRouteRerouteCancel", font, Row, out _rerouteCancelLabel);
            _rerouteCancel.onClick.AddListener(CloseReroute);
            _message = Label(root, "Message", font);
            HideDelivery();
        }

        void OnDestroy()
        {
            for (var i = 0; i < MaxOptions; i++)
            {
                if (_option[i] != null)
                    _option[i].onClick.RemoveAllListeners();
                if (_reroute[i] != null)
                    _reroute[i].onClick.RemoveAllListeners();
            }

            if (_depart != null)
                _depart.onClick.RemoveAllListeners();
            if (_crewChange != null)
                _crewChange.onClick.RemoveAllListeners();
            for (var i = 0; i < 3; i++)
            {
                if (_stepButton[i] != null)
                    _stepButton[i].onClick.RemoveAllListeners();
            }

            if (_change != null)
                _change.onClick.RemoveAllListeners();
            if (_rerouteCancel != null)
                _rerouteCancel.onClick.RemoveAllListeners();
            if (_mode != CardMode.Hidden)
                MapRoutePreview.Clear();
            // A row docked in the job card's host goes with the card (in the Editor the host's owner removes it).
            if (Application.isPlaying && _steps != null && _steps.parent != transform)
                Destroy(_steps.gameObject);
        }

        static Button Option(Transform parent, string name, Font font, out Image swatch, out Text title, out Text facts)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = Row;
            image.raycastTarget = true;
            var button = item.GetComponent<Button>();
            button.targetGraphic = image;
            var bar = new GameObject("Swatch", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bar.hideFlags = HideFlags.DontSave;
            bar.transform.SetParent(item.transform, false);
            swatch = bar.GetComponent<Image>();
            swatch.raycastTarget = false;
            title = Label(item.transform, "Title", font);
            facts = Label(item.transform, "Facts", font);
            return button;
        }

        static Button Action(Transform parent, string name, Font font, Color color, out Text label)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            var button = item.GetComponent<Button>();
            button.targetGraphic = image;
            label = Label(item.transform, "Label", font);
            MapJobsView.Weight(label, FontStyle.Bold);
            label.color = Ink;
            label.alignment = TextAnchor.MiddleCenter;
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(36f, 0f);
            rect.offsetMax = new Vector2(-36f, 0f);
            return button;
        }

        static Image Icon(Transform parent, string name, string icon, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = UiIcons.Get(icon);
            image.color = color;
            image.preserveAspect = true;
            image.raycastTarget = false;
            item.SetActive(false);
            return image;
        }

        static Text Label(Transform parent, string name, Font font)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.color = Ink;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        static string Shown(Text label)
        {
            return label != null && label.gameObject.activeSelf ? label.text : "";
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : Resolve(key) ?? "";
        }

        static string LineIn(string table, string key)
        {
            if (table == OpsContent.Table)
                return Line(key);
            return Resolve == DefaultLine ? TableLine(table, key) : Resolve(key) ?? "";
        }

        static string DefaultLine(string key)
        {
            return TableLine(OpsContent.Table, key);
        }

        static string TableLine(string tableName, string key)
        {
            if (!LocaleService.IsReady)
                return string.Empty;
            var database = LocalizationSettings.StringDatabase;
            var locale = LocalizationSettings.SelectedLocale;
            if (database == null || locale == null)
                return string.Empty;
            var handle = database.GetTableAsync(tableName, locale);
            if (!handle.IsDone)
                return string.Empty;
            var table = handle.Result as StringTable;
            var entry = table != null ? table.GetEntry(key) : null;
            var text = entry != null ? entry.GetLocalizedString() : "";
            if (string.IsNullOrWhiteSpace(text) || text.StartsWith("ops.", StringComparison.Ordinal) || text.StartsWith("errors.", StringComparison.Ordinal))
                return string.Empty;
            return text;
        }
    }
}
