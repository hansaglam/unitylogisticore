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

        // Serin cam (owner, 21 Dec): an option is a glass card, the picked one with a breath of cyan; the current
        // step is a cyan pill. Amber stays with rewards and the primary button.
        static readonly Color Row = MapHudPalette.CardGlass;
        static readonly Color RowSelected = Color.Lerp(MapHudPalette.CardGlass, MapHudPalette.Cyan, 0.10f);
        static readonly Color ChipOn = MapHudPalette.CyanFill;
        static readonly Color ChipOff = new Color(0f, 0f, 0f, 0f);
        static readonly Color Ink = MapHudPalette.Ink;
        static readonly Color InkSecondary = MapHudPalette.InkSecondary;
        static readonly Color InkMuted = MapHudPalette.InkMuted;

        /// <summary>An option's small facts, in their order: km, mountain pass, toll, speed premium.</summary>
        const int MaxFacts = 4;
        const int FactPremium = 3;
        static readonly string[] FactIcons = { UiIcons.Distance, UiIcons.MountainPass, UiIcons.Toll, UiIcons.SpeedPremium };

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
        // Owner, 21 Dec: a numbered strip, "1 Rota › 2 Araç ve şoför › 3 Yola çık". The badge holds the step's number,
        // or a tick once the step is passed; the hit area is a full touch target around the pill.
        readonly Image[] _stepBadge = new Image[3];
        readonly Text[] _stepNumber = new Text[3];
        readonly Image[] _stepTick = new Image[3];
        readonly Image[] _stepHit = new Image[3];
        readonly Image[] _stepChevron = new Image[2];
        readonly MapStepMark[] _stepMark = new MapStepMark[3];
        readonly float[] _stepWidth = new float[3];
        // The step tabs' row. Owner decision (fb6 1): the job card docks it in a host over its scrolled detail
        // (DockSteps) so the tabs stay at the top while the detail scrolls; on its own the row stays in the card.
        RectTransform _steps;
        // fb12 1: the tabs' whole text and the row width they were last fitted at (−1: fit again).
        readonly string[] _stepFull = { "", "", "" };
        float _stepsFitWidth = -1f;
        Image _stepsBack;
        // Points: the pill's height and the space above and below it inside the row.
        const float StepChip = 24f;
        const float StepsPad = 2f;

        /// <summary>The step row's height (canvas units) at a touch size, known before the card is laid out.</summary>
        internal static float StepsRowHeight(float touch) => (StepsPad + StepChip + StepsPad) * MapJobsLayout.CanvasPerPoint(touch);

        /// <summary>
        /// The width (canvas units) the whole step strip takes at a label size and touch size: its pills with their
        /// whole labels and the marks between them. The job screen reads it to know what fits beside the strip.
        /// </summary>
        internal float StepsNaturalWidth(int size, float touch)
        {
            var u = MapJobsLayout.CanvasPerPoint(touch);
            var total = (StepsSide * 2f + StepsBetween * 2f + 3f * (StepLeft + StepBadge + StepGap + StepRight - (_closeSteps ? CloseStep : 0f))) * u;
            for (var i = 0; i < 3; i++)
            {
                var label = _stepLabel[i];
                if (label == null)
                    continue;
                var keep = label.fontSize;
                label.fontSize = size;
                total += Mathf.Ceil(MapTextFit.Width(label, _stepFull[i] ?? "")) + 1f;
                label.fontSize = keep;
            }

            return total;
        }

        // Points: the strip's side margin, a pill's inner margins, its badge, and the space between two pills.
        const float StepsSide = 8f;
        const float StepLeft = 3f;
        const float StepBadge = 18f;
        const float StepGap = 5f;
        const float StepRight = 9f;
        const float CloseStep = 4f;
        bool _closeSteps;

        /// <summary>Closer pills, for a row the offer countdown shares (German on a 16:9 phone).</summary>
        internal void SetCloseSteps(bool close)
        {
            if (_closeSteps == close)
                return;
            _closeSteps = close;
            _stepsFitWidth = -1f;
        }

        const float StepsBetween = 14f;

        /// <summary>
        /// The room (canvas units from the card's top) the route cards have before they would need a scroll; −1 none.
        /// Cards taller than it are drawn tighter (closer lines, smaller margins); nothing is left out.
        /// </summary>
        internal float FitHeight = -1f;
        bool _tight;
        // One step tighter, when the tight cards still miss the room by a few points (a 16:9 phone, long German facts).
        bool _tighter;

        /// <summary>True when the last layout drew the route cards tighter to fit <see cref="FitHeight"/>.</summary>
        internal bool ColumnsTight => _tight;
        float _stepsTop = -1f;
        float _stepsHeight;
        int _stepSize = 14;
        // Canvas units per point and the touch size of the last layout.
        float _unit = 1f;
        float _touch = 44f;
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
        // Owner, 26 Dec: the summary is a card with the parked truck's picture, and under it the picked route on one
        // line (its kind, km and duration, then its net), so "Depart" says everything it is about to do.
        Image _crewGlass;
        Image _crewEdge;
        RectTransform _crewWindow;
        RawImage _crewPicture;
        Text _crewCaption;
        Image _picked;
        Image _pickedKind;
        Text _pickedRoute;
        Image _pickedWallet;
        Text _pickedNet;
        // A delivery on the road: its arrival large on the picture of the driving truck, how far along it is as a line
        // at the card's foot, and an event picture before each delay.
        RectTransform _road;
        RawImage _roadPicture;
        RectTransform _roadTrack;
        RectTransform _roadDone;
        DateTime _roadStart;
        DateTime _roadEnd;
        bool _hasRoad;
        bool _roadArrived;
        float _roadPoll;
        const int MaxDelayIcons = 4;
        readonly Image[] _delayIcon = new Image[MaxDelayIcons];
        int _delayCount;
        int _bigSize = 17;
        int _step = -1;
        readonly Button[] _option = new Button[MaxOptions];
        // The kind's icon in the card's title: cyan on the picked card, grey on the others (OptionColor).
        readonly Image[] _optionSwatch = new Image[MaxOptions];
        readonly Image[] _optionEdge = new Image[MaxOptions];
        readonly Image[] _optionPicked = new Image[MaxOptions];
        readonly Text[] _optionTitle = new Text[MaxOptions];
        readonly Text[] _optionDuration = new Text[MaxOptions];
        readonly Text[] _optionNet = new Text[MaxOptions];
        // A clock before the duration, a wallet before the net and a hairline over the small facts.
        readonly Image[] _optionClock = new Image[MaxOptions];
        readonly Image[] _optionWallet = new Image[MaxOptions];
        readonly Image[] _optionRule = new Image[MaxOptions];
        bool _bigIcons;
        /// <summary>Air given back to tight cards between their parts when the room is not used up.</summary>
        float _air;
        readonly Text[] _optionFacts = new Text[MaxOptions];
        // The small facts before they are grouped into lines at the card's width, the fact that leads each line (its
        // icon) and the icons.
        readonly string[,] _optionFactItem = new string[MaxOptions, MaxFacts];
        readonly int[,] _optionFactLead = new int[MaxOptions, MaxFacts];
        readonly Image[,] _optionFactIcon = new Image[MaxOptions, MaxFacts];
        readonly int[] _optionFactLines = new int[MaxOptions];
        // Görev 8 / Jobs panel: one badge an event at the card's bottom, the warnings (pink) before a clear road (cyan).
        readonly List<EventBadge>[] _optionBadges = new List<EventBadge>[MaxOptions];
        readonly int[] _optionBadgeCount = new int[MaxOptions];
        readonly bool[] _optionIsPicked = new bool[MaxOptions];
        readonly float[] _optionOwnHeight = new float[MaxOptions];
        // Owner, 21 Dec: scrolled past the cards' titles, a copy of them stays at the viewport's top (DockPinnedTitles).
        RectTransform _pin;
        readonly Image[] _pinIcon = new Image[MaxOptions];
        readonly Text[] _pinTitle = new Text[MaxOptions];
        readonly Image[] _pinPicked = new Image[MaxOptions];
        float _columnsTop = -1f;
        float _columnsHeight;
        float _titleRowBottom;
        float _pinHeight;

        sealed class EventBadge
        {
            public RectTransform Root;
            public Image Well;
            public Image Edge;
            public Image Icon;
            public Text Label;
            public bool Good;
        }
        readonly Button[] _reroute = new Button[MaxOptions];
        readonly Image[] _rerouteEdge = new Image[MaxOptions];
        readonly Image[] _rerouteSwatch = new Image[MaxOptions];
        readonly Text[] _rerouteTitle = new Text[MaxOptions];
        readonly Text[] _rerouteFacts = new Text[MaxOptions];
        readonly Dictionary<string, string> _firstArrival = new Dictionary<string, string>();

        Text _title;
        Text _demo;
        Button _depart;
        UiButtonDress _departDress;
        UiButtonDress _crewChangeDress;
        UiButtonDress _changeDress;
        UiButtonDress _rerouteCancelDress;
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
        internal MapStepMark StepMarkOf(int index) => index >= 0 && index < 3 ? _stepMark[index] : MapStepMark.Next;
        internal string StepNumberText(int index) => index >= 0 && index < 3 ? Shown(_stepNumber[index]) : "";
        internal bool StepTickVisible(int index) => index >= 0 && index < 3 && _stepTick[index] != null && _stepTick[index].gameObject.activeInHierarchy;
        internal RectTransform StepHitRect(int index) => index >= 0 && index < 3 && _stepHit[index] != null ? _stepHit[index].rectTransform : null;

        internal int StepChevronCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _stepChevron.Length; i++)
                {
                    if (_stepChevron[i] != null && _stepChevron[i].gameObject.activeInHierarchy)
                        count++;
                }

                return count;
            }
        }

        public string OptionTitle(int index) => index >= 0 && index < OptionCount ? Shown(_optionTitle[index]) : "";

        /// <summary>Everything the option says about itself: the duration, the net, then the small facts, a line each.</summary>
        public string OptionFacts(int index)
        {
            if (index < 0 || index >= OptionCount)
                return "";
            var text = _optionDuration[index].text ?? "";
            text = AddLine(text, _optionNet[index].text);
            return AddLine(text, _optionFacts[index].text);
        }

        /// <summary>The option's warnings, as their badges read, joined by ", "; empty without one.</summary>
        public string OptionEvents(int index) => BadgeTexts(index, false);
        public Color OptionEventsColor(int index) => FirstBadge(index, false)?.Label.color ?? Color.clear;
        public bool OptionEventIconVisible(int index) => FirstBadge(index, false) != null;
        internal Sprite OptionEventIconSprite(int index) => FirstBadge(index, false)?.Icon.sprite;
        internal Color OptionEventIconColor(int index) => FirstBadge(index, false)?.Icon.color ?? Color.clear;

        /// <summary>The option's good surprises (a clear road), as their badges read.</summary>
        public string OptionSurprise(int index) => BadgeTexts(index, true);
        public Color OptionSurpriseColor(int index) => FirstBadge(index, true)?.Label.color ?? Color.clear;
        public bool OptionSurpriseIconVisible(int index) => FirstBadge(index, true) != null;
        internal Sprite OptionSurpriseIconSprite(int index) => FirstBadge(index, true)?.Icon.sprite;
        internal Color OptionSurpriseIconColor(int index) => FirstBadge(index, true)?.Icon.color ?? Color.clear;
        internal Text OptionEventsLabel(int index) => FirstBadge(index, false)?.Label;
        internal Text OptionSurpriseLabel(int index) => FirstBadge(index, true)?.Label;
        internal int OptionBadgeCount(int index) => index >= 0 && index < OptionCount ? _optionBadgeCount[index] : 0;
        internal Text OptionBadgeLabel(int index, int badge) => BadgeAt(index, badge)?.Label;
        internal RectTransform OptionBadgeRect(int index, int badge) => BadgeAt(index, badge)?.Root;
        internal Sprite OptionBadgeIconSprite(int index, int badge) => BadgeAt(index, badge)?.Icon.sprite;
        internal bool OptionBadgeGood(int index, int badge) => BadgeAt(index, badge)?.Good ?? false;

        /// <summary>The kind icon's colour: cyan on the picked option, grey on the others.</summary>
        public Color OptionColor(int index) => index >= 0 && index < OptionCount ? _optionSwatch[index].color : Color.clear;
        internal Color OptionEdgeColor(int index) => index >= 0 && index < OptionCount ? _optionEdge[index].color : Color.clear;
        internal RectTransform OptionEdgeRect(int index) => index >= 0 && index < MaxOptions && _optionEdge[index] != null ? _optionEdge[index].rectTransform : null;
        internal bool OptionPickedMarkVisible(int index) => index >= 0 && index < OptionCount && _optionPicked[index].gameObject.activeInHierarchy;
        internal Sprite OptionKindIconSprite(int index) => index >= 0 && index < OptionCount ? _optionSwatch[index].sprite : null;
        internal Text OptionDurationLabel(int index) => index >= 0 && index < MaxOptions ? _optionDuration[index] : null;
        internal Text OptionNetLabel(int index) => index >= 0 && index < MaxOptions ? _optionNet[index] : null;
        internal int OptionFactIconCount(int index) => index >= 0 && index < OptionCount ? _optionFactLines[index] : 0;

        internal Sprite OptionFactIconSprite(int index, int line)
        {
            return index >= 0 && index < OptionCount && line >= 0 && line < _optionFactLines[index] && _optionFactIcon[index, line].gameObject.activeSelf
                ? _optionFactIcon[index, line].sprite
                : null;
        }

        public bool OptionSelected(int index) => index >= 0 && index < OptionCount && _option[index].GetComponent<Image>().color == RowSelected;
        public string RerouteTitle(int index) => index >= 0 && index < RerouteOptionCount ? Shown(_rerouteTitle[index]) : "";
        public string RerouteFacts(int index) => index >= 0 && index < RerouteOptionCount ? Shown(_rerouteFacts[index]) : "";
        internal RectTransform OptionSwatchRect(int index) => index >= 0 && index < MaxOptions && _optionSwatch[index] != null ? _optionSwatch[index].rectTransform : null;
        internal RectTransform OptionRect(int index) => index >= 0 && index < MaxOptions && _option[index] != null ? (RectTransform)_option[index].transform : null;
        internal RectTransform RerouteRect(int index) => index >= 0 && index < MaxOptions && _reroute[index] != null ? (RectTransform)_reroute[index].transform : null;
        internal Text RerouteHeaderLabel => _rerouteHeader;
        internal Text RerouteNoteLabel => _rerouteNote;

        /// <summary>Where the reroute section starts (its header) and where its note ends, from the card's top; −1 while closed.</summary>
        internal float RerouteSectionTop => RerouteOpen && _rerouteHeader.gameObject.activeSelf ? -_rerouteHeader.rectTransform.anchoredPosition.y : -1f;

        internal float RerouteNoteBottom => RerouteOpen && _rerouteNote.gameObject.activeSelf
            ? -_rerouteNote.rectTransform.anchoredPosition.y + _rerouteNote.rectTransform.rect.height
            : -1f;

        /// <summary>True while the copy of the cards' titles is shown at the viewport's top.</summary>
        internal bool PinnedTitlesVisible => _pin != null && _pin.gameObject.activeInHierarchy;
        internal RectTransform PinnedTitlesRect => _pin;
        internal string PinnedTitleText(int index) => PinnedTitlesVisible && index >= 0 && index < MaxOptions ? Shown(_pinTitle[index]) : "";
        internal RectTransform DepartRect => _depart != null ? (RectTransform)_depart.transform : null;
        internal Text OptionTitleLabel(int index) => index >= 0 && index < MaxOptions ? _optionTitle[index] : null;
        internal Text OptionFactsLabel(int index) => index >= 0 && index < MaxOptions ? _optionFacts[index] : null;
        internal Button StepButton(int index) => index >= 0 && index < 3 ? _stepButton[index] : null;
        internal Text StepLabel(int index) => index >= 0 && index < 3 ? _stepLabel[index] : null;
        internal Text TitleLabel => _title;

        EventBadge BadgeAt(int index, int badge)
        {
            return index >= 0 && index < OptionCount && badge >= 0 && badge < _optionBadgeCount[index] ? _optionBadges[index][badge] : null;
        }

        EventBadge FirstBadge(int index, bool good)
        {
            for (var i = 0; index >= 0 && index < OptionCount && i < _optionBadgeCount[index]; i++)
            {
                if (_optionBadges[index][i].Good == good)
                    return _optionBadges[index][i];
            }

            return null;
        }

        string BadgeTexts(int index, bool good)
        {
            var text = "";
            for (var i = 0; index >= 0 && index < OptionCount && i < _optionBadgeCount[index]; i++)
            {
                var badge = _optionBadges[index][i];
                if (badge.Good == good)
                    text = text.Length == 0 ? badge.Label.text : text + ", " + badge.Label.text;
            }

            return text;
        }

        static string AddLine(string text, string line)
        {
            if (string.IsNullOrEmpty(line))
                return text ?? "";
            return string.IsNullOrEmpty(text) ? line : text + "\n" + line;
        }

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

        /// <summary>The step the job is at (0 route, 1 truck &amp; driver, 2 depart); −1 without steps.</summary>
        internal int CurrentStep => _mode == CardMode.Choose ? _step : -1;

        /// <summary>True for a delivery that has left.</summary>
        internal bool OnTheRoad => _mode == CardMode.Delivery;
        internal RectTransform RoadCardRect => OnTheRoad && _road != null && _road.gameObject.activeSelf ? _road : null;
        internal Text ArrivalLabel => _arrival;
        /// <summary>The share of the way the line at the arrival card's foot shows (0–1).</summary>
        internal float RoadShare => _roadDone.anchorMax.x;
        internal RectTransform PickedRect => _picked.gameObject.activeSelf ? _picked.rectTransform : null;
        internal Text PickedRouteLabel => _pickedRoute;
        internal Text PickedNetLabel => _pickedNet;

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
                return DepartVisible && !DepartDocked ? -((RectTransform)_depart.transform).anchoredPosition.y : -1f;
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
            card.Build();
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
        /// Owner, 21 Dec (before Görev 9): "Depart" leaves the card for the job screen's action row, where "Accept" was
        /// (the host places it beside "show origin" and "show destination"). Its tap and its states stay the card's.
        /// </summary>
        internal void DockDepart(RectTransform host)
        {
            if (_depart == null || host == null || _depart.transform.parent == host)
                return;
            _depart.transform.SetParent(host, false);
            _depart.transform.SetAsLastSibling();
        }

        /// <summary>True while "Depart" sits in a host's action row instead of the card.</summary>
        internal bool DepartDocked => _depart != null && _depart.transform.parent != transform;

        internal UiButtonDress DepartDress => _departDress;
        internal Text DepartLabel => _departLabel;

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
        /// The strip from the row's left: each step a pill as wide as its badge and whole label, a "›" between two.
        /// fb12 1: fitted at the row's width now; again only when the width, the text or the size changed (a scroll
        /// that moves the row does not refit). Only a row too narrow for the whole strip shortens the labels ("…").
        /// </summary>
        void FitSteps()
        {
            var width = _steps.rect.width;
            if (Mathf.Abs(width - _stepsFitWidth) < 0.01f)
                return;
            _stepsFitWidth = width;
            var u = _unit;
            var side = StepsSide * u;
            var left = StepLeft * u;
            var badge = StepBadge * u;
            var gap = StepGap * u;
            var right = (StepRight - (_closeSteps ? CloseStep : 0f)) * u;
            var between = StepsBetween * u;
            var chevron = 12f * u;
            var chip = StepChip * u;
            var total = side * 2f + between * 2f;
            var labels = 0f;
            for (var i = 0; i < 3; i++)
            {
                var label = _stepLabel[i];
                label.fontSize = _stepSize;
                label.text = _stepFull[i] ?? "";
                _stepWidth[i] = Mathf.Ceil(MapTextFit.Width(label, label.text)) + 1f;
                labels += _stepWidth[i];
                total += left + badge + gap + _stepWidth[i] + right;
            }

            var over = total - width;
            var shorten = over > 0.01f && width > 8f && labels > 1f;
            // A touch target: the pill's hit area reaches half the way to its neighbours and a full touch high. Under
            // the pill it stays inside the row (the route cards start right under it); the rest reaches up, over the
            // head's line (owner, 21 Dec: clear of the head's buttons and of the cards).
            var extra = Mathf.Max(0f, _touch - chip);
            var reachDown = Mathf.Min(extra * 0.5f, StepsPad * u);
            var reachUp = extra - reachDown;
            var x = side;
            for (var i = 0; i < 3; i++)
            {
                var labelWidth = shorten ? Mathf.Max(0f, _stepWidth[i] - over * _stepWidth[i] / labels) : _stepWidth[i];
                var pill = _stepChip[i].rectTransform;
                var pillWidth = left + badge + gap + labelWidth + right;
                pill.anchorMin = new Vector2(0f, 1f);
                pill.anchorMax = new Vector2(0f, 1f);
                pill.pivot = new Vector2(0f, 1f);
                pill.anchoredPosition = new Vector2(x, -StepsPad * u);
                pill.sizeDelta = new Vector2(pillWidth, chip);
                UiShapes.Round(_stepChip[i], UiShapes.Fill(), chip * 0.5f);

                var hit = _stepHit[i].rectTransform;
                hit.anchorMin = Vector2.zero;
                hit.anchorMax = Vector2.one;
                hit.offsetMin = new Vector2(i == 0 ? -side : -between * 0.5f, -reachDown);
                hit.offsetMax = new Vector2(i == 2 ? side : between * 0.5f, reachUp);

                var mark = _stepBadge[i].rectTransform;
                mark.anchorMin = new Vector2(0f, 0.5f);
                mark.anchorMax = new Vector2(0f, 0.5f);
                mark.pivot = new Vector2(0f, 0.5f);
                mark.sizeDelta = new Vector2(badge, badge);
                mark.anchoredPosition = new Vector2(left, 0f);
                UiShapes.Round(_stepBadge[i], UiShapes.Fill(), badge * 0.5f);
                _stepNumber[i].fontSize = Mathf.Max(1, _stepSize - 1);
                var tick = _stepTick[i].rectTransform;
                tick.anchorMin = new Vector2(0.5f, 0.5f);
                tick.anchorMax = new Vector2(0.5f, 0.5f);
                tick.pivot = new Vector2(0.5f, 0.5f);
                tick.sizeDelta = new Vector2(badge * 0.78f, badge * 0.78f);
                tick.anchoredPosition = Vector2.zero;

                var text = _stepLabel[i].rectTransform;
                text.anchorMin = new Vector2(0f, 0f);
                text.anchorMax = new Vector2(0f, 1f);
                text.pivot = new Vector2(0f, 0.5f);
                text.sizeDelta = new Vector2(labelWidth, 0f);
                text.anchoredPosition = new Vector2(left + badge + gap, 0f);
                if (shorten)
                    MapManagementLayout.ClipLabel(_stepLabel[i]);
                x += pillWidth;
                if (i == 2)
                    break;
                var arrow = _stepChevron[i].rectTransform;
                arrow.anchorMin = new Vector2(0f, 1f);
                arrow.anchorMax = new Vector2(0f, 1f);
                arrow.pivot = new Vector2(0.5f, 0.5f);
                arrow.sizeDelta = new Vector2(chevron, chevron);
                arrow.anchoredPosition = new Vector2(x + between * 0.5f, -(StepsPad * u + chip * 0.5f));
                x += between;
            }
        }

        public bool TapDepart()
        {
            if (!DepartVisible)
                return false;
            _assignFocus = "";
            var road = MapDispatch.Jobs.TryGet(_contractId, out var job) && job.TryRouteOption(MapDispatch.ChosenRoute(job), out var option) ? option.Kind.ToString() : "";
            var sent = MapDispatch.TryStart(_contractId);
            AppAnalytics.Events.DeliveryStartIntent(road, sent);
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
            _roadPoll += Time.unscaledDeltaTime;
            if (_roadPoll >= 0.2f)
            {
                _roadPoll = 0f;
                ShowRoad();
            }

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
            // A docked row (and a docked "Depart") lives outside the card, so it is hidden with it.
            if (_steps != null && _steps.gameObject.activeSelf)
                _steps.gameObject.SetActive(false);
            _departShown = false;
            if (_depart != null && _depart.gameObject.activeSelf)
                _depart.gameObject.SetActive(false);
            HideCrew();
            if (_pin != null && _pin.gameObject.activeSelf)
                _pin.gameObject.SetActive(false);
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
            var toll = Line(OpsContent.RouteTollShort);
            var net = Line(OpsContent.RouteNet);
            var mountain = Line(OpsContent.RouteMountain);
            var premium = Line(OpsContent.RouteSpeedPremium);
            var single = item.HasSingleRoute;
            var events = MapRoadEventsStore.Current;
            for (var i = 0; i < MaxOptions; i++)
            {
                var show = i < _optionCount;
                _option[i].gameObject.SetActive(show);
                if (!show)
                {
                    _optionBadgeCount[i] = 0;
                    continue;
                }

                var option = _options[i];
                var isPicked = i == picked;
                _optionIsPicked[i] = isPicked;
                // Owner, 21 Dec (Jobs panel): the title is the kind after its icon (a lone route says so); the duration
                // and the net lead, a line each; km, mountain pass, toll and speed premium follow small. Every value is
                // the option's own from the backend, formatted only.
                _optionSwatch[i].sprite = UiIcons.Get(MapDispatchCopy.KindIcon(option.Kind));
                _optionSwatch[i].color = MapDispatchCopy.OptionColor(isPicked);
                var title = Line(MapDispatchCopy.KindKey(option.Kind));
                if (single)
                    title = MapDispatchCopy.Join(title, Line(OpsContent.RouteOnly));
                _optionTitle[i].text = title;
                _optionDuration[i].text = MapDispatchCopy.Duration(option.DurationMs, culture);
                var settlement = option.Settlement;
                var netValue = settlement.Present ? MapDispatchCopy.Money(settlement.NetReward, settlement.Currency, settlement.Scale, culture) : "";
                _optionNet[i].text = netValue.Length > 0 ? MapDispatchCopy.Format(net, netValue, culture) : "";
                var tollValue = settlement.Present ? MapDispatchCopy.Money(settlement.TollCost, settlement.Currency, settlement.Scale, culture) : "";
                _optionFactItem[i, 0] = MapDispatchCopy.Km(option.DistanceKm, culture);
                _optionFactItem[i, 1] = option.MountainPass ? mountain : "";
                _optionFactItem[i, 2] = tollValue.Length > 0 ? MapDispatchCopy.Format(toll, tollValue, culture) : "";
                // İ6: the backend's speed premium, already inside the net above; shown only when it is above zero.
                _optionFactItem[i, FactPremium] = settlement.Present && settlement.HasSpeedPremium
                    ? MapDispatchCopy.Format(premium, settlement.SpeedPremiumText(culture), culture)
                    : "";
                ComposeFacts(i, float.PositiveInfinity);
                PresentBadges(i, option, events);
                _optionEdge[i].color = isPicked ? MapDispatchCopy.SelectedOptionColor : MapHudPalette.LineQuiet;
                _optionPicked[i].gameObject.SetActive(isPicked);
                _option[i].GetComponent<Image>().color = isPicked ? RowSelected : Row;
                _option[i].interactable = !MapDispatch.Busy;
            }

            _departShown = accepted;
            _depart.gameObject.SetActive(accepted);
            _depart.interactable = accepted && !MapDispatch.Busy;
            _departLabel.text = Line(OpsContent.RouteDepart);
            PresentCrew(step == 2 ? CrewSummary(item, culture) : "");
            PresentPicked(picked, culture);
            _message.text = Line(MapDispatch.MessageFor(_contractId));
            HideDelivery();
            MapRoutePreview.Show(_contractId, _options, picked);
        }

        /// <summary>
        /// A delay on the delivery's route. Owner (21 Dec): real time, the server's <c>extraMs</c>, through the route
        /// duration's formatter ("Kar: +54sn"), never the event's drive minutes; a clear road says what it saved
        /// ("Yol bomboş: −12sn"); without the server's ms the name alone.
        /// </summary>
        internal static string DelayLine(MapRouteDelay delay, System.Globalization.CultureInfo culture)
        {
            var name = Line(MapDispatchCopy.EventKey(delay.Type));
            if (delay.ExtraMs == ClientRouteDelay.NoExtraMs || delay.ExtraMs == 0L)
                return name;
            var earlier = delay.ExtraMs < 0L;
            var time = MapDispatchCopy.Duration(earlier ? -delay.ExtraMs : delay.ExtraMs, culture);
            if (time.Length == 0)
                return name;
            return MapDispatchCopy.Format(Line(earlier ? OpsContent.RouteDelayEarlier : OpsContent.RouteDelay), name, time, culture);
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
            _roadArrived = delivery.ArrivalReady;
            _hasRoad = MapCountdownCopy.TryUtc(delivery.StartedAt, out _roadStart)
                && MapCountdownCopy.TryUtc(delivery.ExpectedArrivalAt, out _roadEnd)
                && _roadStart < _roadEnd;
            if (!_firstArrival.TryGetValue(delivery.DeliveryId, out var first) && delivery.HasArrival)
                _firstArrival[delivery.DeliveryId] = delivery.ExpectedArrivalAt;
            var later = !delivery.ArrivalReady
                && ((plan.Present && plan.Delays.Length > 0) || MapDispatchCopy.IsLater(delivery.ExpectedArrivalAt, first));
            _arrivalLater.text = later ? Line(OpsContent.RouteArrivalLater) : "";
            _arrivalLater.gameObject.SetActive(later);

            var events = MapRoadEventsStore.Current;
            var delays = "";
            _delayCount = plan.Present ? plan.Delays.Length : 0;
            for (var i = 0; i < MaxDelayIcons; i++)
            {
                var pictured = i < _delayCount;
                _delayIcon[i].gameObject.SetActive(pictured);
                if (!pictured)
                    continue;
                _delayIcon[i].sprite = MapDispatchCopy.EventPicture(plan.Delays[i].Type);
                _delayIcon[i].color = MapDispatchCopy.EventPictureTint(plan.Delays[i].Type);
            }

            if (plan.Present)
            {
                for (var i = 0; i < plan.Delays.Length; i++)
                {
                    var line = DelayLine(plan.Delays[i], culture);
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
                _rerouteSwatch[i].sprite = UiIcons.Get(MapDispatchCopy.KindIcon(option.Kind));
                _rerouteSwatch[i].color = MapDispatchCopy.RouteColor(false);
                // Owner, 21 Dec (Görev 8): "Varışa X" by the server clock from expectedArrivalAt, never drive minutes.
                var title = Line(MapDispatchCopy.KindKey(option.Kind));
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
            _road.gameObject.SetActive(false);
            _hasRoad = false;
            _delayCount = 0;
            for (var i = 0; i < MaxDelayIcons; i++)
                _delayIcon[i].gameObject.SetActive(false);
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
            var culture = LocaleService.CurrentCulture;
            var shown = current >= 0;
            _step = current;
            if (_steps.gameObject.activeSelf != shown)
                _steps.gameObject.SetActive(shown);
            _stepsFitWidth = -1f;
            for (var i = 0; i < 3; i++)
            {
                // The current step is the cyan pill, a passed one is ticked, the ones ahead are muted.
                var mark = !shown || i > current ? MapStepMark.Next : i == current ? MapStepMark.Current : MapStepMark.Done;
                _stepMark[i] = mark;
                _stepChip[i].gameObject.SetActive(shown);
                _stepFull[i] = shown ? Line(keys[i]) : "";
                _stepLabel[i].text = _stepFull[i];
                _stepLabel[i].font = UiFonts.For(mark == MapStepMark.Current);
                _stepChip[i].color = mark == MapStepMark.Current ? ChipOn : ChipOff;
                _stepLabel[i].color = mark == MapStepMark.Current ? MapHudPalette.Cyan : mark == MapStepMark.Done ? InkSecondary : InkMuted;
                _stepBadge[i].color = mark == MapStepMark.Current ? MapHudPalette.Cyan : mark == MapStepMark.Done ? MapHudPalette.CyanFill : MapHudPalette.Well;
                _stepNumber[i].text = mark == MapStepMark.Done ? "" : (i + 1).ToString(culture);
                _stepNumber[i].color = mark == MapStepMark.Current ? MapHudPalette.Ground : InkMuted;
                _stepTick[i].gameObject.SetActive(mark == MapStepMark.Done);
                if (i < _stepChevron.Length)
                    _stepChevron[i].gameObject.SetActive(shown);
            }
        }

        void PresentCrew(string line)
        {
            _crewLine = line ?? "";
            var show = _crewLine.Length > 0;
            if (_crew.gameObject.activeSelf != show)
                _crew.gameObject.SetActive(show);
            _crewText.text = _crewLine;
            _crewCaption.text = show ? Line(OpsContent.RouteStepAssign) : "";
            _crewChangeLabel.text = show ? Line(OpsContent.RouteCrewChange) : "";
            _crewChange.interactable = show && !MapDispatch.Busy;
        }

        /// <summary>The picked route on the depart step: the same values as on its card.</summary>
        void PresentPicked(int picked, System.Globalization.CultureInfo culture)
        {
            var show = CrewVisible && picked >= 0 && picked < _optionCount;
            if (_picked.gameObject.activeSelf != show)
                _picked.gameObject.SetActive(show);
            if (!show)
                return;
            var option = _options[picked];
            _pickedKind.sprite = UiIcons.Get(MapDispatchCopy.KindIcon(option.Kind));
            var route = MapDispatchCopy.Join(Line(MapDispatchCopy.KindKey(option.Kind)), MapDispatchCopy.Km(option.DistanceKm, culture));
            _pickedRoute.text = MapDispatchCopy.Join(route, _optionDuration[picked].text);
            _pickedNet.text = _optionNet[picked].text;
            _pickedWallet.gameObject.SetActive(_pickedNet.text.Length > 0);
        }

        void HideCrew()
        {
            _crewLine = "";
            if (_picked != null && _picked.gameObject.activeSelf)
                _picked.gameObject.SetActive(false);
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

        /// <summary>A Map table line (a road place name, İ10); empty when the table has none.</summary>
        internal static string MapLine(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : LineIn(MapContent.Table, key);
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
        /// The route section (demo mark, title, step strip, route cards) from the card's top; returns its height.
        /// The job card puts truck &amp; driver under it and then calls <see cref="LayoutTail"/> below them, so the
        /// order reads route → truck &amp; driver → depart.
        /// </summary>
        public float LayoutHead(float width, int titleSize, int valueSize, int supportSize, int tabSize, float touch)
        {
            if (!Visible)
                return 0f;
            _touch = touch;
            _unit = MapJobsLayout.CanvasPerPoint(touch);
            _bigSize = titleSize;
            var u = _unit;
            var y = 0f;
            // Owner, 21 Dec: on a short screen the card's demo line is gone; the top bar's Demo badge and "End demo"
            // already say it, and the route cards get its room.
            if (StepsInHead)
                _demo.gameObject.SetActive(false);
            else
                y = Stack(_demo, supportSize, FontStyle.Bold, MapHudPalette.Accent, y, 2.6f, 0f);
            var inHead = StepsInHead && _steps.gameObject.activeSelf;
            if (inHead)
                _title.gameObject.SetActive(false);
            else
                y = Stack(_title, valueSize, FontStyle.Bold, Ink, y + (y > 0f ? 4f : 0f), 1.5f, 0f);
            _stepsTop = -1f;
            if (_steps.gameObject.activeSelf)
            {
                // The row: the pill with the same space above and below it, so a pinned row's backdrop frames it.
                _stepsTop = inHead ? -1f : y;
                _stepsHeight = (StepsPad + StepChip + StepsPad) * u;
                if (_stepSize != supportSize)
                {
                    _stepSize = supportSize;
                    _stepsFitWidth = -1f;
                }

                // fb12 1: the strip is fitted where the row gets its width (PlaceSteps). A docked row is placed by its
                // host after this layout.
                if (_steps.parent == transform)
                    PlaceSteps(y, false);
                // fb13: in the pinned head the row takes no room in the card.
                if (!inHead)
                    y += (StepsPad + StepChip) * u;
            }

            return LayoutColumns(y, width, titleSize, valueSize, supportSize, touch);
        }

        // Canvas units: the cards' side margin. Points: the gap between two cards and a card's inner margins.
        const float ColumnSide = 10f;
        /// <summary>The compact detail's side margin in points: the cards and the lines keep clear of its edge.</summary>
        internal const float CompactSidePoints = 8f;
        float Side => StepsInHead ? CompactSidePoints * _unit : ColumnSide;
        const float ColumnGap = 6f;
        const float ColumnInset = 7f;
        // Where the large lines have no room for their icons: narrower margins, so the words keep the width they had.
        const float NarrowGap = 5f;
        const float NarrowInset = 5f;
        const float NarrowBadgeInset = 2f;
        // A badge whose text would wrap by a hair: a smaller picture and margins before a second line.
        const float SlimBadgePad = 2f;
        const float SlimBadgeIcon = 16f;
        const float SlimBadgeIconLeast = 12f;
        const float SlimBadgeGap = 2f;
        const float ColumnPad = 6f;
        const float KindIcon = 14f;
        const float FactIcon = 11f;
        const float FactGap = 3f;
        const float BadgeHeight = 20f;
        const float BadgeInset = 3f;
        const float BadgePad = 4f;

        /// <summary>
        /// Owner, 21 Dec (Görev 8, layout a): the route options side by side, as many equal glass cards as there are
        /// options across the card (one option is one card), all one height and each wholly a touch target. Returns the
        /// y under them; <paramref name="top"/> itself when there is none.
        /// </summary>
        float LayoutColumns(float top, float width, int bigSize, int titleSize, int smallSize, float touch)
        {
            var count = 0;
            for (var i = 0; i < MaxOptions; i++)
            {
                if (_option[i].gameObject.activeSelf)
                    count++;
            }

            _columnsTop = -1f;
            _titleRowBottom = 0f;
            if (count == 0)
            {
                PlacePinnedTitles(-1f, 0f);
                return top;
            }

            top += 4f;
            // The icons before the large lines cost the small print some width; where that would press the cards to their
            // tightest, the cards go without them.
            var gap = ColumnGap * _unit;
            var columnWidth = Mathf.Max(1f, (width - Side * 2f - gap * (count - 1)) / count);
            _bigIcons = BigIconsFit(columnWidth, bigSize);
            var height = _bigIcons ? FitColumns(top, columnWidth, gap, bigSize, titleSize, smallSize, touch) : 0f;
            if (!_bigIcons || _tighter)
            {
                _bigIcons = false;
                gap = NarrowGap * _unit;
                columnWidth = Mathf.Max(1f, (width - Side * 2f - gap * (count - 1)) / count);
                height = FitColumns(top, columnWidth, gap, bigSize, titleSize, smallSize, touch);
            }

            for (var i = 0; i < MaxOptions; i++)
            {
                if (!_option[i].gameObject.activeSelf)
                    continue;
                ((RectTransform)_option[i].transform).sizeDelta = new Vector2(columnWidth, height);
                // The badges sit at the card's bottom: a card grown to its neighbour's height keeps them there.
                var drop = height - _optionOwnHeight[i];
                for (var b = 0; drop > 0.01f && b < _optionBadgeCount[i]; b++)
                {
                    var badge = _optionBadges[i][b].Root;
                    badge.anchoredPosition = new Vector2(badge.anchoredPosition.x, badge.anchoredPosition.y - drop);
                }
            }

            _columnsTop = top;
            _columnsHeight = height;
            LayoutPinnedTitles();
            return top + height;
        }

        /// <summary>
        /// The cards' height at the loosest spacing that fits <see cref="FitHeight"/>: normal, tight (what is left over
        /// goes back between a card's parts) or tightest.
        /// </summary>
        float FitColumns(float top, float columnWidth, float gap, int bigSize, int titleSize, int smallSize, float touch)
        {
            _tight = false;
            _tighter = false;
            _air = 0f;
            var height = Mathf.Max(touch, MeasureColumns(top, columnWidth, gap, bigSize, titleSize, smallSize));
            if (FitHeight <= 0f || top + height <= FitHeight + 0.5f)
                return height;
            _tight = true;
            height = Mathf.Max(touch, MeasureColumns(top, columnWidth, gap, bigSize, titleSize, smallSize));
            if (top + height > FitHeight + 0.5f)
            {
                _tighter = true;
                return Mathf.Max(touch, MeasureColumns(top, columnWidth, gap, bigSize, titleSize, smallSize));
            }

            _air = Mathf.Min(3f * _unit, (FitHeight - top - height - 2f) / 3f);
            return _air >= 1f ? Mathf.Max(touch, MeasureColumns(top, columnWidth, gap, bigSize, titleSize, smallSize)) : height;
        }

        /// <summary>True when every shown card has room for the icon before its whole duration and net; all cards or none.</summary>
        bool BigIconsFit(float columnWidth, int size)
        {
            var room = columnWidth - (ColumnInset * 2f + KindIcon + 4f) * _unit;
            for (var i = 0; i < MaxOptions; i++)
            {
                if (!_option[i].gameObject.activeSelf)
                    continue;
                Text(_optionDuration[i], size, FontStyle.Bold, Ink);
                Text(_optionNet[i], size, FontStyle.Bold, Ink);
                if (MapTextFit.Width(_optionDuration[i], _optionDuration[i].text) + 1f > room || MapTextFit.Width(_optionNet[i], _optionNet[i].text) + 1f > room)
                    return false;
            }

            return true;
        }

        /// <summary>Lays out every shown card's content at the current tightness; returns the tallest card's height.</summary>
        float MeasureColumns(float top, float columnWidth, float gap, int bigSize, int titleSize, int smallSize)
        {
            _titleRowBottom = 0f;
            var height = 0f;
            var shown = 0;
            for (var i = 0; i < MaxOptions; i++)
            {
                if (!_option[i].gameObject.activeSelf)
                    continue;
                _optionOwnHeight[i] = LayoutColumn(i, Side + shown * (columnWidth + gap), top, columnWidth, bigSize, titleSize, smallSize);
                height = Mathf.Max(height, _optionOwnHeight[i]);
                shown++;
            }

            return height;
        }

        /// <summary>
        /// One card: the kind's icon and name (it wraps at words rather than end in "…"), the picked card's tick in
        /// the corner, the duration and the net large, then the small facts after their icons and a badge an event.
        /// Returns the height its content needs.
        /// </summary>
        float LayoutColumn(int index, float x, float top, float width, int bigSize, int titleSize, int smallSize)
        {
            var u = _unit;
            var rect = (RectTransform)_option[index].transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -top);
            rect.sizeDelta = new Vector2(width, Mathf.Max(1f, rect.sizeDelta.y));
            var picked = _optionIsPicked[index];
            UiShapes.Round(_option[index].GetComponent<Image>(), UiShapes.Fill(), UiMetrics.RadiusCard * u);
            UiShapes.Round(_optionEdge[index], UiShapes.Line(UiMetrics.RadiusCard, picked ? UiMetrics.LineSelected : UiMetrics.LineWidth), UiMetrics.RadiusCard * u);

            var inset = (_bigIcons ? ColumnInset : NarrowInset) * u;
            var badgeInset = (_bigIcons ? BadgeInset : NarrowBadgeInset) * u;
            var icon = KindIcon * u;
            // Tight (the cards would not fit the room): smaller margins and a smaller title; lines sit closer.
            var pad = (_tighter ? 2.5f : _tight ? 4f : ColumnPad) * u;
            var y = pad;
            var title = _optionTitle[index];
            var titleFont = _tight ? titleSize - 3 : titleSize;
            Text(title, titleFont, FontStyle.Bold, InkSecondary);
            var titleLeft = inset + icon + 4f * u;
            var titleRight = inset + icon + 2f * u;
            PlaceRow(title.rectTransform, titleLeft, titleRight, y, titleFont * 1.15f);
            var titleH = Mathf.Max(titleFont * 1.15f, MapTextFit.Words(title, title.text, titleFont, titleSize - 3) + 2f);
            PlaceRow(title.rectTransform, titleLeft, titleRight, y, titleH);
            PlaceSquare(_optionSwatch[index].rectTransform, inset, y + (titleFont * 1.15f - icon) * 0.5f, icon, false);
            PlaceSquare(_optionPicked[index].rectTransform, inset, y + (titleFont * 1.15f - icon) * 0.5f, icon, true);
            // One line of a tight title gives back the air under its letters; the next line starts in it.
            y += _tight && titleH <= titleFont * 1.3f + 2f ? titleFont * 1.15f : titleH;
            _titleRowBottom = Mathf.Max(_titleRowBottom, y);
            y += _tight ? _air : 2f * u;
            y = PlaceBig(_optionDuration[index], _optionClock[index], inset, y, bigSize);
            y = PlaceBig(_optionNet[index], _optionWallet[index], inset, y, bigSize);
            if (!_tighter)
                y += _tight ? 1f * u + _air : 4f * u;
            // The hairline parts what decides (time and money) from the small print; tight cards go without it.
            var rule = _optionRule[index];
            rule.gameObject.SetActive(!_tight && !string.IsNullOrEmpty(_optionFacts[index].text));
            if (rule.gameObject.activeSelf)
            {
                PlaceRow(rule.rectTransform, inset, inset, y, Mathf.Max(1f, u));
                y += 4f * u;
            }

            // The small facts: as few lines as the card's width allows, each after the icon of the fact that leads it.
            var facts = _optionFacts[index];
            var factIcon = FactIcon * u;
            var factsLeft = _bigIcons ? titleLeft : inset + factIcon + FactGap * u;
            var floor = Mathf.Min(smallSize, Mathf.Max(smallSize - 2, Mathf.CeilToInt(MapJobsLayout.MinReadablePoints * u)));
            Text(facts, smallSize, FontStyle.Normal, InkMuted);
            facts.lineSpacing = _tight ? 0.9f : 1f;
            PlaceRow(facts.rectTransform, factsLeft, inset, y, smallSize * 1.25f);
            // The size that needs the fewest lines; of two that need the same, the larger.
            var room = facts.rectTransform.rect.width;
            var bestSize = floor;
            var bestLines = int.MaxValue;
            for (var size = smallSize; size >= floor; size--)
            {
                facts.fontSize = size;
                if (ComposeFacts(index, room) && _optionFactLines[index] < bestLines)
                {
                    bestLines = _optionFactLines[index];
                    bestSize = size;
                }
            }

            facts.fontSize = bestSize;
            ComposeFacts(index, room);

            var factsH = 0f;
            if (!string.IsNullOrEmpty(facts.text))
                factsH = Mathf.Max(facts.fontSize * 1.15f, MapTextFit.Words(facts, facts.text, facts.fontSize, floor) + 2f);
            PlaceRow(facts.rectTransform, factsLeft, inset, y, factsH);
            facts.gameObject.SetActive(factsH > 0f);
            PlaceFactIcons(index, _bigIcons ? inset + (icon - factIcon) * 0.5f : inset, y, factIcon);
            y += factsH;

            // A badge is one line: on a narrow card its text may step down to the smallest readable size first.
            var badgeFloor = Mathf.Min(floor, Mathf.CeilToInt(MapJobsLayout.MinReadablePoints * u));
            if (_tight && _optionBadgeCount[index] > 0)
                y += _air;
            for (var b = 0; b < _optionBadgeCount[index]; b++)
                y = PlaceBadge(_optionBadges[index][b], badgeInset, y + (_tighter ? 1f : _tight ? 2f : 3f) * u, width - badgeInset * 2f, smallSize, badgeFloor);
            return y + pad;
        }

        /// <summary>A large heavy line (the duration, the net): whole, wrapped at words only when it must.</summary>
        float PlaceBig(Text label, Image mark, float inset, float y, int size)
        {
            var show = !string.IsNullOrEmpty(label.text);
            label.gameObject.SetActive(show);
            mark.gameObject.SetActive(show && _bigIcons);
            if (!show)
                return y;
            var icon = KindIcon * _unit;
            var left = _bigIcons ? inset + icon + 4f * _unit : inset;
            Text(label, size, FontStyle.Bold, Ink);
            PlaceRow(label.rectTransform, left, inset, y, size * 1.15f);
            var height = Mathf.Max(size * 1.12f, MapTextFit.Words(label, label.text, size, size - 3) + 1f);
            PlaceRow(label.rectTransform, left, inset, y, height);
            PlaceSquare(mark.rectTransform, inset, y + (size * 1.2f - icon) * 0.5f, icon, false);
            // Tight: one line advances by its letters' height (digits and capitals reach no lower).
            return y + (_tight && height <= size * 1.3f + 1f ? size * 1.08f : height);
        }

        // The ways km (0), the mountain pass (1) and the toll (2) share lines, the tidiest first: the line of each.
        static readonly int[][] FactGroups =
        {
            new[] { 0, 0, 0 },
            new[] { 0, 1, 0 },
            new[] { 0, 0, 1 },
            new[] { 0, 1, 1 },
            new[] { 0, 1, 2 }
        };

        static readonly string[] FactLine = new string[MaxFacts];
        static readonly int[] FactLead = new int[MaxFacts];

        /// <summary>
        /// Groups the option's small facts into as few lines as fit <paramref name="room"/> at the label's size: km and
        /// toll share a line when they can ("384 km · Otoyol 458 LGC", the mountain pass with them or under them), else
        /// km and the pass; the speed premium keeps its own line. False when a fact alone is wider than the room.
        /// </summary>
        bool ComposeFacts(int index, float room)
        {
            var best = FactGroups.Length - 1;
            var bestLines = int.MaxValue;
            for (var g = 0; g < FactGroups.Length; g++)
            {
                var lines = GroupFacts(index, FactGroups[g], room, out var fits);
                if (fits && lines < bestLines)
                {
                    bestLines = lines;
                    best = g;
                }
            }

            var count = GroupFacts(index, FactGroups[best], room, out var whole);
            var text = "";
            for (var i = 0; i < count; i++)
            {
                text = AddLine(text, FactLine[i]);
                _optionFactLead[index, i] = FactLead[i];
            }

            _optionFacts[index].text = text;
            _optionFactLines[index] = count;
            return whole;
        }

        /// <summary>Builds the lines of one grouping into <see cref="FactLine"/>; returns how many there are.</summary>
        int GroupFacts(int index, int[] group, float room, out bool fits)
        {
            for (var i = 0; i < MaxFacts; i++)
            {
                FactLine[i] = "";
                FactLead[i] = -1;
            }

            for (var k = 0; k < MaxFacts; k++)
            {
                var item = _optionFactItem[index, k] ?? "";
                if (item.Length == 0)
                    continue;
                var line = k == FactPremium ? MaxFacts - 1 : group[k];
                FactLine[line] = FactLine[line].Length == 0 ? item : MapDispatchCopy.Join(FactLine[line], item);
                if (FactLead[line] < 0)
                    FactLead[line] = k;
            }

            var label = _optionFacts[index];
            var count = 0;
            fits = true;
            for (var i = 0; i < MaxFacts; i++)
            {
                if (FactLine[i].Length == 0)
                    continue;
                if (MapTextFit.Width(label, FactLine[i]) > room)
                    fits = false;
                FactLine[count] = FactLine[i];
                FactLead[count] = FactLead[i];
                count++;
            }

            return count;
        }

        static readonly List<UILineInfo> DrawnLines = new List<UILineInfo>();

        /// <summary>
        /// The icons of the small facts, each level with the first drawn line of its fact line (a fact too long for
        /// the card wraps; the icon stays with its start).
        /// </summary>
        void PlaceFactIcons(int index, float inset, float top, float size)
        {
            var label = _optionFacts[index];
            var lines = _optionFactLines[index];
            DrawnLines.Clear();
            if (lines > 0 && label.gameObject.activeSelf)
            {
                var settings = label.GetGenerationSettings(new Vector2(label.rectTransform.rect.width, 0f));
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                settings.generateOutOfBounds = true;
                var generator = label.cachedTextGeneratorForLayout;
                generator.Populate(label.text, settings);
                generator.GetLines(DrawnLines);
            }

            var perUnit = Mathf.Max(0.0001f, label.pixelsPerUnit);
            var start = 0;
            for (var k = 0; k < MaxFacts; k++)
            {
                var icon = _optionFactIcon[index, k];
                var show = k < lines && label.gameObject.activeSelf;
                icon.gameObject.SetActive(show);
                if (!show)
                    continue;
                icon.sprite = UiIcons.Get(FactIcons[_optionFactLead[index, k]]);
                var lineTop = k * label.fontSize * 1.15f;
                var lineHeight = label.fontSize * 1.15f;
                for (var d = 0; d < DrawnLines.Count; d++)
                {
                    if (DrawnLines[d].startCharIdx > start)
                        break;
                    lineTop = (DrawnLines[0].topY - DrawnLines[d].topY) / perUnit;
                    lineHeight = DrawnLines[d].height / perUnit;
                }

                PlaceSquare(icon.rectTransform, inset, top + lineTop + (lineHeight - size) * 0.5f, size, false);
                var next = label.text.IndexOf('\n', start);
                start = next < 0 ? label.text.Length : next + 1;
            }
        }

        /// <summary>
        /// One event badge: the event's icon and "place · +time" on a dark well, as wide as its text (never wider than
        /// the card). One line; a card too narrow for it steps the text down, then wraps it at words. Returns its bottom.
        /// </summary>
        float PlaceBadge(EventBadge badge, float inset, float y, float room, int size, int floor)
        {
            var u = _unit;
            var pad = BadgePad * u;
            // The event's picture, as tall as its badge allows.
            var icon = (BadgeHeight - 1f) * u;
            var gap = FactGap * u;
            var label = badge.Label;
            var color = badge.Good ? MapHudPalette.Cyan : MapDispatchCopy.EventColor;
            Text(label, size, FontStyle.Normal, color);
            var textRoom = Mathf.Max(1f, room - pad * 2f - icon - gap);
            var textWidth = MapTextFit.Width(label, label.text);
            while (textWidth > textRoom && label.fontSize > floor)
            {
                label.fontSize--;
                textWidth = MapTextFit.Width(label, label.text);
            }

            if (textWidth > textRoom)
            {
                pad = SlimBadgePad * u;
                gap = SlimBadgeGap * u;
                icon = Mathf.Clamp(room - pad * 2f - gap - textWidth - 1f, SlimBadgeIconLeast * u, SlimBadgeIcon * u);
                textRoom = Mathf.Max(1f, room - pad * 2f - icon - gap);
            }

            var oneLine = textWidth <= textRoom;
            var width = oneLine ? pad + icon + gap + Mathf.Ceil(textWidth) + 1f + pad : room;
            var root = badge.Root;
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0f, 1f);
            root.anchoredPosition = new Vector2(inset, -y);
            var badgeHeight = (_tight ? BadgeHeight - 1f : BadgeHeight) * u;
            root.sizeDelta = new Vector2(width, badgeHeight);
            var text = label.rectTransform;
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.pivot = new Vector2(0.5f, 0.5f);
            text.offsetMin = new Vector2(pad + icon + gap, 0f);
            text.offsetMax = new Vector2(-pad, 0f);
            label.alignment = TextAnchor.MiddleLeft;
            var height = badgeHeight;
            if (oneLine)
            {
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
            }
            else
            {
                height = Mathf.Max(height, MapTextFit.Words(label, label.text, label.fontSize, floor) + 6f * u);
                root.sizeDelta = new Vector2(width, height);
            }

            UiShapes.Round(badge.Well, UiShapes.Fill(), UiMetrics.RadiusBadge * u);
            UiShapes.Round(badge.Edge, UiShapes.Line(UiMetrics.RadiusBadge, UiMetrics.LineWidth), UiMetrics.RadiusBadge * u);
            var mark = badge.Icon.rectTransform;
            mark.anchorMin = new Vector2(0f, 0.5f);
            mark.anchorMax = new Vector2(0f, 0.5f);
            mark.pivot = new Vector2(0f, 0.5f);
            mark.sizeDelta = new Vector2(icon, icon);
            mark.anchoredPosition = new Vector2(pad, 0f);
            return y + height;
        }

        /// <summary>A square at its parent's top left (or top right) corner, <paramref name="y"/> below its top.</summary>
        static void PlaceSquare(RectTransform rect, float inset, float y, float size, bool right)
        {
            rect.anchorMin = new Vector2(right ? 1f : 0f, 1f);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = new Vector2(right ? 1f : 0f, 1f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(right ? -inset : inset, -y);
        }

        /// <summary>
        /// Owner, 21 Dec: the host over the job detail's viewport where the copy of the cards' titles stays while the
        /// cards scroll under it (two tall cards on a short screen). Without a host there is no copy.
        /// </summary>
        internal void DockPinnedTitles(RectTransform host)
        {
            if (_pin == null || host == null || _pin.parent == host)
                return;
            _pin.SetParent(host, false);
            _pin.SetAsFirstSibling();
        }

        /// <summary>
        /// Shows the titles' copy at the viewport's top (<paramref name="topInset"/> under it: the pinned step row)
        /// while the viewport's top is past the cards' own titles and still on the cards. <paramref name="offset"/> is
        /// that top's distance below the card's top; negative hides the copy.
        /// </summary>
        internal void PlacePinnedTitles(float offset, float topInset)
        {
            if (_pin == null)
                return;
            var show = _mode == CardMode.Choose
                && _pin.parent != transform
                && _columnsTop >= 0f
                && offset >= _columnsTop + _titleRowBottom - 0.01f
                && offset < _columnsTop + _columnsHeight - _pinHeight;
            if (_pin.gameObject.activeSelf != show)
                _pin.gameObject.SetActive(show);
            if (!show)
                return;
            _pin.anchorMin = new Vector2(0f, 1f);
            _pin.anchorMax = new Vector2(1f, 1f);
            _pin.pivot = new Vector2(0.5f, 1f);
            _pin.sizeDelta = new Vector2(0f, _pinHeight);
            _pin.anchoredPosition = new Vector2(0f, -topInset);
        }

        /// <summary>The copy's icons and titles, each over its own card's title.</summary>
        void LayoutPinnedTitles()
        {
            if (_pin == null)
                return;
            _pinHeight = _titleRowBottom + 3f * _unit;
            for (var i = 0; i < MaxOptions; i++)
            {
                var show = _option[i].gameObject.activeSelf;
                _pinIcon[i].gameObject.SetActive(show);
                _pinTitle[i].gameObject.SetActive(show);
                _pinPicked[i].gameObject.SetActive(show && _optionIsPicked[i]);
                if (!show)
                    continue;
                var option = (RectTransform)_option[i].transform;
                var x = option.anchoredPosition.x;
                var title = _optionTitle[i];
                _pinTitle[i].text = title.text;
                Text(_pinTitle[i], title.fontSize, FontStyle.Bold, InkSecondary);
                PlaceAt(_pinTitle[i].rectTransform, x + title.rectTransform.anchoredPosition.x, -title.rectTransform.anchoredPosition.y, title.rectTransform.rect.width, title.rectTransform.rect.height);
                _pinIcon[i].sprite = _optionSwatch[i].sprite;
                _pinIcon[i].color = _optionSwatch[i].color;
                var icon = _optionSwatch[i].rectTransform;
                PlaceAt(_pinIcon[i].rectTransform, x + icon.anchoredPosition.x, -icon.anchoredPosition.y, icon.sizeDelta.x, icon.sizeDelta.y);
                var tick = _optionPicked[i].rectTransform;
                PlaceAt(_pinPicked[i].rectTransform, x + option.sizeDelta.x + tick.anchoredPosition.x - tick.sizeDelta.x, -tick.anchoredPosition.y, tick.sizeDelta.x, tick.sizeDelta.y);
            }
        }

        static void PlaceAt(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>A row across its parent with the given left and right margins.</summary>
        static void PlaceRow(RectTransform rect, float left, float right, float y, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -y);
            rect.sizeDelta = new Vector2(-(left + right), height);
        }

        /// <summary>
        /// The rest of the card (depart, arrival, delays, reroute, message) from <paramref name="top"/> in the card's
        /// own units; sets the card's height and returns it.
        /// </summary>
        public float LayoutTail(float top, int valueSize, int supportSize, int tabSize, float touch)
        {
            if (!Visible)
                return 0f;
            _touch = touch;
            _unit = MapJobsLayout.CanvasPerPoint(touch);
            var y = top;
            if (CrewVisible)
                y = LayoutPicked(LayoutCrew(y + 8f, valueSize, supportSize, tabSize, touch), valueSize);
            if (_depart.gameObject.activeSelf && !DepartDocked)
            {
                PlaceButton(_depart, y + 8f, touch);
                Dress(_departDress, _depart, _departLabel, tabSize);
                y += 8f + touch;
            }

            if (_mode == CardMode.Delivery)
                y = LayoutDelivery(y, valueSize, supportSize, tabSize, touch);

            y = Stack(_rerouteHeader, valueSize, FontStyle.Bold, Ink, y + 6f, 1.5f, 0f);
            for (var i = 0; i < MaxOptions; i++)
            {
                if (_reroute[i].gameObject.activeSelf)
                    y = LayoutRerouteRow(i, y + 6f, valueSize, supportSize, touch);
            }

            y = Stack(_rerouteNote, supportSize, FontStyle.Normal, InkMuted, y + 4f, 2.6f, 0f);
            if (_rerouteCancel.gameObject.activeSelf)
            {
                PlaceButton(_rerouteCancel, y + 6f, touch);
                Dress(_rerouteCancelDress, _rerouteCancel, _rerouteCancelLabel, tabSize);
                y += 6f + touch;
            }

            y = Stack(_message, supportSize, FontStyle.Bold, MapHudPalette.Accent, y + 6f, 3.6f, 0f);
            var rect = (RectTransform)transform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, y + 4f);
            return y + 4f;
        }

        // Points: the arrival card's least height, its words' margin, the line at its foot; an event's picture.
        const float RoadHeight = 72f;
        const float RoadPad = 11f;
        const float RoadLine = 4f;
        const float RoadPictureShare = 0.66f;
        const float DelayPicture = 20f;

        /// <summary>
        /// A delivery on the road from <paramref name="top"/>: the arrival card, each delay after its event's picture, what
        /// is ahead, then the used route changes with "Change route" at their right. Returns its bottom.
        /// </summary>
        float LayoutDelivery(float top, int valueSize, int supportSize, int tabSize, float touch)
        {
            var u = _unit;
            var y = LayoutRoad(top + 4f, supportSize) + 7f * u;
            if (_delayCount > 0)
            {
                var from = y;
                _delays.lineSpacing = 1.3f;
                y = Stack(_delays, supportSize, FontStyle.Normal, MapDispatchCopy.EventColor, from, 7.2f, 0f, (DelayPicture + 6f) * u);
                y = Mathf.Max(y, from + DelayPicture * u);
                PlaceDelayPictures(from);
                y += 2f * u;
            }
            else
            {
                _delays.gameObject.SetActive(false);
            }

            var aheadTop = y + 2f * u;
            var ahead = Stack(_ahead, supportSize, FontStyle.Normal, Ink, aheadTop, 2.6f, 0f, (DelayPicture + 6f) * u);
            PlaceIcon(_aheadIcon, aheadTop, supportSize, (DelayPicture * u - supportSize * 1.2f) * 0.5f);
            y = _ahead.gameObject.activeSelf ? ahead + 2f * u : y;

            if (!_change.gameObject.activeSelf)
                return Stack(_used, supportSize, FontStyle.Normal, InkMuted, y + 2f, 1.4f, 0f);

            // The count and the button share a row; a card too narrow for both keeps them one under the other.
            var width = ((RectTransform)transform).rect.width - Side * 2f;
            _changeLabel.fontSize = tabSize;
            var button = Mathf.Max(touch * 2f, _changeDress != null ? _changeDress.Need(u, tabSize) : 0f);
            Text(_used, supportSize, FontStyle.Normal, InkMuted);
            var used = MapTextFit.Width(_used, _used.text) + 2f;
            if (used + 10f * u + button <= width)
            {
                y += 2f * u;
                _used.gameObject.SetActive(_used.text.Length > 0);
                PlaceRow(_used.rectTransform, Side, Side + button + 8f * u, y, touch);
                _used.alignment = TextAnchor.MiddleLeft;
                PlaceButton(_change, y, touch);
                var rect = (RectTransform)_change.transform;
                rect.anchorMin = Vector2.one;
                rect.pivot = Vector2.one;
                rect.anchoredPosition = new Vector2(-Side, -y);
                rect.sizeDelta = new Vector2(button, touch);
            }
            else
            {
                y = Stack(_used, supportSize, FontStyle.Normal, InkMuted, y + 2f, 1.4f, 0f) + 6f;
                PlaceButton(_change, y, touch);
            }

            Dress(_changeDress, _change, _changeLabel, tabSize);
            return y + touch;
        }

        /// <summary>
        /// The arrival card: "Varışa 12 dk (17:42)" large on the driving truck's picture, that it moved later and the last
        /// place passed under it, and the share of the way done as a line at its foot (the backend's start and arrival).
        /// </summary>
        float LayoutRoad(float top, int supportSize)
        {
            var u = _unit;
            var show = _arrival.text.Length > 0;
            _road.gameObject.SetActive(show);
            if (!show)
            {
                _arrival.gameObject.SetActive(false);
                return Stack(_passed, supportSize, FontStyle.Normal, InkMuted, top, 1.4f, 0f);
            }

            var width = ((RectTransform)transform).rect.width - Side * 2f;
            var pad = RoadPad * u;
            var mark = _bigSize * 1.2f;
            var inset = pad + mark + 6f * u;
            // The words may run a little onto the picture's melted side, never over the truck.
            var reserve = width * 0.26f;
            var y = top + pad;
            PlaceIcon(_arrivalIcon, y, _bigSize, pad);
            y = Stack(_arrival, _bigSize, FontStyle.Bold, Ink, y, 2.6f, reserve, inset);
            y = Stack(_arrivalLater, supportSize, FontStyle.Bold, MapDispatchCopy.EventColor, y + 1f * u, 2.6f, reserve, inset);
            y = Stack(_passed, supportSize, FontStyle.Normal, InkSecondary, y + 1f * u, 2.6f, reserve, inset);
            var height = Mathf.Max(RoadHeight * u, y - top + pad);
            PlaceRow(_road, Side, Side, top, height);
            UiShapes.Round(_road.GetComponent<Image>(), UiShapes.Fill(), UiMetrics.RadiusCard * u);
            var picture = _roadPicture.rectTransform;
            picture.anchorMin = new Vector2(1f - RoadPictureShare, 0f);
            picture.anchorMax = Vector2.one;
            picture.offsetMin = Vector2.zero;
            picture.offsetMax = Vector2.zero;
            var name = _roadArrived ? FleetPictures.Dock : FleetPictures.Road;
            if (_roadPicture.texture == null || _roadPicture.texture.name != name)
                _roadPicture.texture = FleetPictures.Get(name);
            _roadPicture.enabled = _roadPicture.texture != null;
            var tall = Mathf.Min(1f, 2f * height / Mathf.Max(1f, width * RoadPictureShare));
            _roadPicture.uvRect = new Rect(0f, Mathf.Clamp(0.42f - tall * 0.5f, 0f, 1f - tall), 1f, tall);
            _roadTrack.gameObject.SetActive(_hasRoad || _roadArrived);
            _roadTrack.sizeDelta = new Vector2(0f, RoadLine * u);
            ShowRoad();
            return top + height;
        }

        void ShowRoad()
        {
            if (_roadDone == null || !_roadTrack.gameObject.activeSelf)
                return;
            var share = _roadArrived ? 1f : MapRouteLayer.ScheduleShare(ClientServerClock.UtcNow.Ticks, _roadStart.Ticks, _roadEnd.Ticks, null, null, 0);
            _roadDone.anchorMax = new Vector2(share, 1f);
        }

        /// <summary>A picture before each delay's line; delays that wrapped keep the first one only.</summary>
        void PlaceDelayPictures(float top)
        {
            var size = DelayPicture * _unit;
            var height = _delays.rectTransform.rect.height;
            var line = height / _delayCount;
            var whole = line <= _delays.fontSize * 2.1f;
            for (var i = 0; i < MaxDelayIcons; i++)
            {
                var show = i < _delayCount && (whole || i == 0);
                _delayIcon[i].gameObject.SetActive(show);
                if (show)
                    PlaceSquare(_delayIcon[i].rectTransform, Side, top + line * i + (Mathf.Min(line, _delays.fontSize * 1.2f) - size) * 0.5f, size, false);
            }
        }

        // Points: the summary card's height, its picture and the picked route's line under it.
        const float CrewHeight = 60f;
        const float CrewInset = 5f;
        const float CrewPicture = 88f;
        const float CrewPictureFrom = 300f;
        const float PickedHeight = 34f;

        /// <summary>The picked route under the summary: its kind, km and duration left, its net right. Returns its bottom.</summary>
        float LayoutPicked(float y, int valueSize)
        {
            if (!_picked.gameObject.activeSelf)
                return y;
            var u = _unit;
            y += 6f * u;
            var height = PickedHeight * u;
            PlaceRow(_picked.rectTransform, Side, Side, y, height);
            UiShapes.Round(_picked, UiShapes.Fill(), UiMetrics.RadiusCard * u);
            var icon = KindIcon * u;
            var pad = 11f * u;
            PlaceSquare(_pickedKind.rectTransform, pad, (height - icon) * 0.5f, icon, false);
            var width = ((RectTransform)transform).rect.width - Side * 2f;
            Text(_pickedNet, valueSize, FontStyle.Bold, Ink);
            _pickedNet.alignment = TextAnchor.MiddleRight;
            var net = Mathf.Min(width * 0.45f, Mathf.Ceil(MapTextFit.Width(_pickedNet, _pickedNet.text)) + 1f);
            _pickedNet.horizontalOverflow = HorizontalWrapMode.Overflow;
            _pickedNet.verticalOverflow = VerticalWrapMode.Overflow;
            PlaceRow(_pickedNet.rectTransform, width - pad - net, pad, 0f, height);
            PlaceSquare(_pickedWallet.rectTransform, width - pad - net - 5f * u - icon, (height - icon) * 0.5f, icon, false);
            var right = net > 1f ? pad + net + icon + 13f * u : pad;
            Text(_pickedRoute, valueSize, FontStyle.Normal, InkSecondary);
            PlaceRow(_pickedRoute.rectTransform, pad + icon + 6f * u, right, 0f, height);
            _pickedRoute.alignment = TextAnchor.MiddleLeft;
            MapTextFit.Line(_pickedRoute, _pickedRoute.text, valueSize, valueSize - 3);
            return y + height;
        }

        /// <summary>
        /// The truck &amp; driver summary as a card: the parked truck, the step's name over the plate and the driver, and
        /// "Change" at its right a full touch target. The button is as wide as its word; only the names may end with "…".
        /// </summary>
        float LayoutCrew(float y, int valueSize, int supportSize, int tabSize, float touch)
        {
            var row = _crew;
            var u = _unit;
            var height = Mathf.Max(touch, CrewHeight * u);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0f, 1f);
            row.anchoredPosition = new Vector2(Side, -y);
            row.sizeDelta = new Vector2(-Side * 2f, height);
            UiShapes.Round(_crewGlass, UiShapes.Fill(), UiMetrics.RadiusCard * u);
            UiShapes.Round(_crewEdge, UiShapes.Line(UiMetrics.RadiusCard, UiMetrics.LineWidth), UiMetrics.RadiusCard * u);
            var pictured = row.rect.width >= CrewPictureFrom * u;
            _crewWindow.gameObject.SetActive(pictured);
            var left = 11f * u;
            if (pictured)
            {
                var pictureH = height / u - CrewInset * 2f;
                MapPackWidgets.Put(_crewWindow, CrewInset, CrewInset, CrewPicture, pictureH, u);
                UiShapes.Round(_crewWindow.GetComponent<Image>(), UiShapes.Fill(), (UiMetrics.RadiusCard - CrewInset * 0.5f) * u);
                if (_crewPicture.texture == null)
                    _crewPicture.texture = FleetPictures.Get(FleetPictures.Parked);
                _crewPicture.enabled = _crewPicture.texture != null;
                _crewPicture.uvRect = FleetPictures.Close(FleetPictures.Parked, CrewPicture / pictureH);
                left = (CrewInset + CrewPicture + 11f) * u;
            }

            var label = _crewChangeLabel;
            label.fontSize = tabSize;
            MapJobsView.Weight(label, FontStyle.Bold);
            var changeW = Mathf.Max(
                MapManagementLayout.ControlWidth(label.text, tabSize, touch * 1.6f, 12f),
                _crewChangeDress != null ? _crewChangeDress.Need(_unit, tabSize) : MapTextFit.Width(label, label.text) + 2f * 12f + 4f);
            var change = (RectTransform)_crewChange.transform;
            change.anchorMin = new Vector2(1f, 0.5f);
            change.anchorMax = new Vector2(1f, 0.5f);
            change.pivot = new Vector2(1f, 0.5f);
            change.sizeDelta = new Vector2(changeW, touch);
            var changeRight = CrewInset * u;
            change.anchoredPosition = new Vector2(-changeRight, 0f);
            // Two lines round the card's middle: what the row is, then the plate and the driver.
            var captionH = supportSize * 1.25f;
            var nameH = _bigSize * 1.25f;
            var first = (height - captionH - nameH) * 0.5f;
            var reserve = changeRight + changeW + 8f;
            Text(_crewCaption, supportSize, FontStyle.Normal, InkMuted);
            _crewCaption.horizontalOverflow = HorizontalWrapMode.Overflow;
            PlaceRow(_crewCaption.rectTransform, left, reserve, first, captionH);
            PlaceRow(_crewText.rectTransform, left, reserve, first + captionH, nameH);
            MapJobsView.Weight(_crewText, FontStyle.Bold);
            _crewText.color = Ink;
            _crewText.alignment = TextAnchor.MiddleLeft;
            MapTextFit.Line(_crewText, _crewLine, _bigSize, valueSize - 3);
            Dress(_crewChangeDress, _crewChange, label, tabSize);
            return y + height;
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

        /// <summary>
        /// One reroute option: a glass row across the card, the kind's icon, then the title (the kind and the arrival
        /// countdown) and the facts under it. Returns its bottom.
        /// </summary>
        float LayoutRerouteRow(int index, float y, int valueSize, int supportSize, float touch)
        {
            var u = _unit;
            var pad = 6f * u;
            var inset = ColumnInset * u;
            var icon = KindIcon * u;
            var left = inset + icon + 4f * u;
            var rect = (RectTransform)_reroute[index].transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(Side, -y);
            rect.sizeDelta = new Vector2(-Side * 2f, rect.sizeDelta.y);
            UiShapes.Round(_reroute[index].GetComponent<Image>(), UiShapes.Fill(), UiMetrics.RadiusCard * u);
            UiShapes.Round(_rerouteEdge[index], UiShapes.Line(UiMetrics.RadiusCard, UiMetrics.LineWidth), UiMetrics.RadiusCard * u);

            // Owner feedback on the 2nd İ4 test: the title stays one line (may step down 3 points, then "…"); the
            // facts wrap at word boundaries and the row grows to hold every line.
            var title = _rerouteTitle[index];
            var facts = _rerouteFacts[index];
            var titleH = valueSize * 1.25f;
            Text(title, valueSize, FontStyle.Bold, Ink);
            PlaceRow(title.rectTransform, left, inset, pad, titleH);
            MapTextFit.Line(title, title.text, valueSize, valueSize - 3);
            var factsH = 0f;
            if (!string.IsNullOrEmpty(facts.text))
            {
                Text(facts, supportSize, FontStyle.Normal, InkMuted);
                facts.lineSpacing = 1f;
                PlaceRow(facts.rectTransform, left, inset, pad + titleH, supportSize * 1.25f);
                var wrapped = MapTextFit.Words(facts, facts.text, supportSize, supportSize - 2);
                factsH = Mathf.Max(supportSize * 1.25f * Lines(facts.text), wrapped + 2f);
            }

            PlaceRow(facts.rectTransform, left, inset, pad + titleH, factsH);
            facts.gameObject.SetActive(factsH > 0f);
            var height = Mathf.Max(touch, pad + titleH + factsH + pad);
            rect.sizeDelta = new Vector2(-Side * 2f, height);
            PlaceSquare(_rerouteSwatch[index].rectTransform, inset, pad + (titleH - icon) * 0.5f, icon, false);
            return y + height;
        }

        /// <summary>
        /// Görev 8 (design §6.2a) and the Jobs panel (owner, 21 Dec): an option's active events
        /// (<c>activeEventIds</c>), a badge each: the event's icon, where it is and the option's own real-time extra
        /// ("Aksaray – Nevşehir · +27sn"); the icon names the event. The warnings come first, then a clear road, the
        /// good surprise ("Ankara – Aksaray · −12sn"). Every place is the event's DTO's; every time is the option's
        /// own <c>activeEvents[].extraMs</c>. An event without it shows no time; an event the client has not read is
        /// "a road event", once, with no time.
        /// </summary>
        void PresentBadges(int index, MapRouteOption option, MapRoadEventsSnapshot events)
        {
            var ids = option.ActiveEventIds;
            var count = 0;
            var unknownShown = false;
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; ids != null && i < ids.Length; i++)
                {
                    var known = events.TryGet(ids[i], out var roadEvent);
                    var good = known && roadEvent.Type == MapRoadEventType.ClearRoad;
                    if (good != (pass == 1))
                        continue;
                    var type = MapRoadEventType.Unknown;
                    string copy;
                    if (known)
                    {
                        option.TryExtraMs(ids[i], out var extraMs);
                        copy = MapRoadEventChip.PlaceCopy(roadEvent.Type, extraMs, roadEvent.PlaceKey, roadEvent.EdgeId);
                        type = roadEvent.Type;
                    }
                    else
                    {
                        if (unknownShown)
                            continue;
                        unknownShown = true;
                        copy = Line(OpsContent.RouteEventUnknown);
                    }

                    if (string.IsNullOrEmpty(copy))
                        continue;
                    var badge = Badge(index, count++);
                    var color = good ? MapHudPalette.Cyan : MapDispatchCopy.EventColor;
                    badge.Good = good;
                    badge.Label.text = copy;
                    badge.Label.color = color;
                    badge.Icon.sprite = MapDispatchCopy.EventPicture(type);
                    badge.Icon.color = MapDispatchCopy.EventPictureTint(type);
                    badge.Edge.color = good ? MapHudPalette.CyanLine : MapHudPalette.WarnLine;
                    badge.Root.gameObject.SetActive(true);
                }
            }

            var all = _optionBadges[index];
            for (var i = count; all != null && i < all.Count; i++)
                all[i].Root.gameObject.SetActive(false);
            _optionBadgeCount[index] = count;
        }

        EventBadge Badge(int index, int slot)
        {
            var list = _optionBadges[index];
            if (list == null)
            {
                list = new List<EventBadge>();
                _optionBadges[index] = list;
            }

            while (list.Count <= slot)
            {
                var badge = new EventBadge();
                badge.Well = Plate(_option[index].transform, "Badge" + list.Count, MapHudPalette.Well);
                badge.Root = badge.Well.rectTransform;
                badge.Edge = Plate(badge.Root, "Line", MapHudPalette.WarnLine);
                Stretch(badge.Edge.rectTransform);
                badge.Icon = Icon(badge.Root, "Icon", UiIcons.RoadEvent, MapDispatchCopy.EventColor);
                badge.Icon.gameObject.SetActive(true);
                badge.Label = Label(badge.Root, "Label");
                list.Add(badge);
            }

            return list[slot];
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

        /// <summary>The button's look at this layout's unit: its face, its label's size and its enabled or held look.</summary>
        void Dress(UiButtonDress dress, Button button, Text label, int size)
        {
            if (dress == null)
                return;
            label.fontSize = size;
            dress.Fit(_unit);
            dress.Show(button.interactable);
            dress.Arrange();
        }

        void PlaceButton(Button button, float y, float touch)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(Side, -y);
            rect.sizeDelta = new Vector2(-Side * 2f, touch);
        }

        void PlaceIcon(Image icon, float y, int size, float inset = 0f)
        {
            var rect = icon.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(size * 1.2f, size * 1.2f);
            rect.anchoredPosition = new Vector2(Side + inset, -y);
        }

        float Stack(Text label, int size, FontStyle style, Color color, float y, float lines, float rightReserve, float leftInset = 0f)
        {
            var show = !string.IsNullOrEmpty(label.text);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            Text(label, size, style, color);
            // fb12 1: the width first, then the measure (preferredHeight wraps at the label's current width).
            PlaceTop(label.rectTransform, Side + leftInset, y, size * 1.2f, rightReserve);
            var height = Mathf.Max(size * 1.2f, Mathf.Min(label.preferredHeight + 2f, size * lines));
            PlaceTop(label.rectTransform, Side + leftInset, y, height, rightReserve);
            return y + height;
        }

        void PlaceTop(RectTransform rect, float pad, float y, float height, float rightReserve)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(pad, -y);
            rect.sizeDelta = new Vector2(-(pad + Side + rightReserve), height);
        }

        void Build()
        {
            var root = (RectTransform)transform;
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            _demo = Label(root, "Demo");
            _title = Label(root, "Title");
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
                _stepChip[i] = Plate(_steps, "ManagementJobsRouteStep" + i, ChipOff);
                // A tab takes taps (it was a picture with raycastTarget off and no Button).
                _stepChip[i].raycastTarget = true;
                _stepButton[i] = _stepChip[i].gameObject.AddComponent<Button>();
                _stepButton[i].targetGraphic = _stepChip[i];
                _stepButton[i].transition = Selectable.Transition.None;
                var step = i;
                _stepButton[i].onClick.AddListener(() => TapStep(step));
                // The touch area around the pill: invisible, it hands its taps to the pill's button.
                _stepHit[i] = Plate(_stepChip[i].transform, "ManagementJobsRouteStepHit" + i, ChipOff);
                _stepHit[i].raycastTarget = true;
                _stepBadge[i] = Plate(_stepChip[i].transform, "Badge", MapHudPalette.Well);
                _stepNumber[i] = Label(_stepBadge[i].transform, "Number");
                _stepNumber[i].font = UiFonts.SemiBold;
                _stepNumber[i].alignment = TextAnchor.MiddleCenter;
                _stepNumber[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                _stepNumber[i].verticalOverflow = VerticalWrapMode.Overflow;
                Stretch(_stepNumber[i].rectTransform);
                _stepTick[i] = Icon(_stepBadge[i].transform, "Tick", UiIcons.Check, MapHudPalette.Cyan);
                _stepLabel[i] = Label(_stepChip[i].transform, "Label");
                _stepLabel[i].alignment = TextAnchor.MiddleLeft;
                _stepLabel[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                _stepLabel[i].verticalOverflow = VerticalWrapMode.Overflow;
            }

            for (var i = 0; i < _stepChevron.Length; i++)
                _stepChevron[i] = Icon(_steps, "Chevron" + i, UiIcons.StepNext, InkMuted);

            for (var i = 0; i < MaxOptions; i++)
            {
                var slot = i;
                _option[i] = Option(root, "ManagementJobsRouteOption" + i, out _optionEdge[i], out _optionSwatch[i], out _optionTitle[i], out _optionFacts[i]);
                _optionDuration[i] = Label(_option[i].transform, "Duration");
                _optionNet[i] = Label(_option[i].transform, "Net");
                _optionClock[i] = Icon(_option[i].transform, "DurationIcon", UiIcons.Duration, InkSecondary);
                _optionWallet[i] = Icon(_option[i].transform, "NetIcon", UiIcons.Wallet, InkSecondary);
                _optionRule[i] = Plate(_option[i].transform, "Rule", MapHudPalette.LineQuiet);
                _optionPicked[i] = Icon(_option[i].transform, "Picked", UiIcons.Picked, MapDispatchCopy.SelectedOptionColor);
                for (var k = 0; k < MaxFacts; k++)
                    _optionFactIcon[i, k] = Icon(_option[i].transform, "FactIcon" + k, FactIcons[k], InkMuted);
                _option[i].onClick.AddListener(() => TapOption(slot));
                _option[i].gameObject.SetActive(false);
            }

            var crew = new GameObject("ManagementJobsRouteCrew", typeof(RectTransform));
            crew.hideFlags = HideFlags.DontSave;
            crew.transform.SetParent(root, false);
            _crew = (RectTransform)crew.transform;
            _crewGlass = Plate(_crew, "Glass", Row);
            Stretch(_crewGlass.rectTransform);
            _crewPicture = Pictured(_crew, "Truck", MapPackWidgets.Base, out _crewWindow);
            _crewEdge = Plate(_crew, "Line", MapHudPalette.LineQuiet);
            Stretch(_crewEdge.rectTransform);
            _crewCaption = Label(_crew, "Caption");
            _crewText = Label(_crew, "Summary");
            _crewChange = Action(_crew, "ManagementJobsRouteCrewChange", out _crewChangeLabel);
            _crewChange.onClick.AddListener(() => TapChangeCrew());
            _crewChangeLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _crewChangeDress = UiButtonDress.Secondary(_crewChange, _crewChangeLabel);
            crew.SetActive(false);
            _picked = Plate(root, "ManagementJobsRoutePicked", Row);
            _pickedKind = Icon(_picked.transform, "Kind", UiIcons.RouteKind, MapDispatchCopy.SelectedOptionColor);
            _pickedKind.gameObject.SetActive(true);
            _pickedRoute = Label(_picked.transform, "Route");
            _pickedWallet = Icon(_picked.transform, "NetIcon", UiIcons.Wallet, InkSecondary);
            _pickedNet = Label(_picked.transform, "Net");
            _picked.gameObject.SetActive(false);
            // The card's one primary button: amber, as "Accept" is on the offer.
            _depart = Action(root, "ManagementJobsRouteDepart", out _departLabel);
            _depart.onClick.AddListener(() => TapDepart());
            _departDress = UiButtonDress.Primary(_depart, _departLabel);
            // Behind the arrival's words: the truck on the road, melting into the card where the words stand.
            _roadPicture = Pictured(root, "ManagementJobsRoad", MapPackWidgets.Base, out _road);
            _roadPicture.gameObject.AddComponent<UiPictureMelt>().Set(0.60f, 0f, 0f, 0f);
            _roadTrack = Plate(_road, "Track", MapHudPalette.Well).rectTransform;
            _roadTrack.anchorMin = Vector2.zero;
            _roadTrack.anchorMax = new Vector2(1f, 0f);
            _roadTrack.pivot = Vector2.zero;
            _roadTrack.anchoredPosition = Vector2.zero;
            _roadDone = Plate(_roadTrack, "Done", MapHudPalette.Cyan).rectTransform;
            _roadDone.anchorMin = Vector2.zero;
            _roadDone.anchorMax = new Vector2(0f, 1f);
            _roadDone.offsetMin = Vector2.zero;
            _roadDone.offsetMax = Vector2.zero;
            _road.gameObject.SetActive(false);
            for (var i = 0; i < MaxDelayIcons; i++)
                _delayIcon[i] = Icon(root, "DelayIcon" + i, UiIcons.RoadEvent, MapDispatchCopy.EventColor);
            _arrivalIcon = Icon(root, "ArrivalIcon", UiIcons.Duration, MapHudPalette.Cyan);
            _arrival = Label(root, "Arrival");
            _arrivalLater = Label(root, "ArrivalLater");
            _delays = Label(root, "Delays");
            _aheadIcon = Icon(root, "AheadIcon", UiIcons.RoadEvent, MapDispatchCopy.EventColor);
            _ahead = Label(root, "Ahead");
            _passed = Label(root, "Passed");
            _used = Label(root, "Used");
            _change = Action(root, "ManagementJobsRouteChange", out _changeLabel);
            _change.onClick.AddListener(() => TapChangeRoute());
            _changeDress = UiButtonDress.Secondary(_change, _changeLabel, UiIcons.Reroute);
            _rerouteHeader = Label(root, "RerouteHeader");
            for (var i = 0; i < MaxOptions; i++)
            {
                var slot = i;
                _reroute[i] = Option(root, "ManagementJobsRouteReroute" + i, out _rerouteEdge[i], out _rerouteSwatch[i], out _rerouteTitle[i], out _rerouteFacts[i]);
                _reroute[i].onClick.AddListener(() => TapReroute(slot));
                _reroute[i].gameObject.SetActive(false);
            }

            _rerouteNote = Label(root, "RerouteNote");
            _rerouteCancel = Action(root, "ManagementJobsRouteRerouteCancel", out _rerouteCancelLabel);
            _rerouteCancel.onClick.AddListener(CloseReroute);
            _rerouteCancelDress = UiButtonDress.Secondary(_rerouteCancel, _rerouteCancelLabel);
            _message = Label(root, "Message");

            // The copy of the cards' titles: its backdrop is the panel's surface, so nothing shows through it.
            var pin = Plate(root, "ManagementJobsRouteTitles", MapManagementPanel.Surface);
            _pin = pin.rectTransform;
            var rule = Plate(_pin, "Rule", MapHudPalette.LineQuiet);
            rule.rectTransform.anchorMin = new Vector2(0f, 0f);
            rule.rectTransform.anchorMax = new Vector2(1f, 0f);
            rule.rectTransform.pivot = new Vector2(0.5f, 0f);
            rule.rectTransform.sizeDelta = new Vector2(0f, 1f);
            rule.rectTransform.anchoredPosition = Vector2.zero;
            for (var i = 0; i < MaxOptions; i++)
            {
                _pinIcon[i] = Icon(_pin, "Icon" + i, UiIcons.RouteKind, InkMuted);
                _pinTitle[i] = Label(_pin, "Title" + i);
                _pinPicked[i] = Icon(_pin, "Picked" + i, UiIcons.Picked, MapDispatchCopy.SelectedOptionColor);
            }

            _pin.gameObject.SetActive(false);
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
            if (Application.isPlaying && _pin != null && _pin.parent != transform)
                Destroy(_pin.gameObject);
            // A row docked in the job card's host goes with the card (in the Editor the host's owner removes it).
            if (Application.isPlaying && _steps != null && _steps.parent != transform)
                Destroy(_steps.gameObject);
            if (Application.isPlaying && DepartDocked)
                Destroy(_depart.gameObject);
        }

        /// <summary>
        /// A route option's card: a rounded glass plate that takes the tap, its edge (a line), the kind's icon and the
        /// title and facts labels.
        /// </summary>
        static Button Option(Transform parent, string name, out Image edge, out Image swatch, out Text title, out Text facts)
        {
            var image = Plate(parent, name, Row);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            edge = Plate(image.transform, "Line", MapHudPalette.LineQuiet);
            Stretch(edge.rectTransform);
            swatch = Icon(image.transform, "Swatch", UiIcons.RouteKind, MapDispatchCopy.OtherRouteColor);
            swatch.gameObject.SetActive(true);
            title = Label(image.transform, "Title");
            facts = Label(image.transform, "Facts");
            return button;
        }

        /// <summary>A button of the card: its image takes the tap; <see cref="UiButtonDress"/> gives it its look.</summary>
        static Button Action(Transform parent, string name, out Text label)
        {
            var image = Plate(parent, name, Row);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            label = Label(image.transform, "Label");
            MapJobsView.Weight(label, FontStyle.Bold);
            label.color = Ink;
            label.alignment = TextAnchor.MiddleCenter;
            Stretch(label.rectTransform);
            return button;
        }

        static Image Plate(Transform parent, string name, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A rounded window (its corners cut by a mask) with a picture filling it.</summary>
        static RawImage Pictured(Transform parent, string name, Color back, out RectTransform window)
        {
            var plate = Plate(parent, name, back);
            plate.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            window = plate.rectTransform;
            var item = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(plate.transform, false);
            var picture = item.GetComponent<RawImage>();
            picture.raycastTarget = false;
            Stretch(picture.rectTransform);
            return picture;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static Image Icon(Transform parent, string name, string icon, Color color)
        {
            var image = Plate(parent, name, color);
            image.sprite = UiIcons.Get(icon);
            image.preserveAspect = true;
            image.gameObject.SetActive(false);
            return image;
        }

        /// <summary>A label in the game's typeface (Barlow Regular; heavy text switches to the SemiBold file).</summary>
        static Text Label(Transform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = UiFonts.Regular;
            text.fontStyle = FontStyle.Normal;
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

    /// <summary>Where a step of the job card's strip stands: ahead, the current one, or passed.</summary>
    public enum MapStepMark
    {
        Next = 0,
        Current = 1,
        Done = 2
    }
}
