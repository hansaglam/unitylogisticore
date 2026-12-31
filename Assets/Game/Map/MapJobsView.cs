using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    [DisallowMultipleComponent]
    public sealed class MapJobsView : MonoBehaviour
    {
        public const int MaxRows = 20;
        // Serin cam (owner, 21 Dec): the picked list row, truck or driver is a tone of cyan (a list row also carries a
        // cyan line at its left). Amber is only the reward amounts and the primary button.
        static readonly Color RowSelected = Color.Lerp(MapHudPalette.CardGlass, MapHudPalette.Cyan, 0.10f);
        static readonly Color Ink = MapHudPalette.Ink;
        static readonly Color InkSecondary = MapHudPalette.InkSecondary;
        static readonly Color InkMuted = MapHudPalette.InkMuted;

        /// <summary>
        /// Beside "show origin" and "show destination" the accept button is at least this much wider than the wider of
        /// the two; when they cannot be sized by their labels it takes this share of the row (they take 1 each).
        /// </summary>
        const float AcceptShare = 1.1f;

        /// <summary>The cold cargo mark (icon and label): a cool blue, apart from the accent.</summary>
        internal static readonly Color ColdInk = new Color(0.55f, 0.82f, 1f, 1f);

        RectTransform _status;
        Text _statusText;
        Text _fixtureMark;
        RectTransform _cats;
        readonly Button[] _catButtons = new Button[3];
        readonly Text[] _catLabels = new Text[3];
        RectTransform _list;
        ScrollRect _scroll;
        RectTransform _content;
        RectTransform _detail;
        RectTransform _detailScroll;
        ScrollRect _detailScrollRect;
        RectTransform _detailContent;
        // Owner decision (fb6 1): the job card's step tabs are docked here, over the scrolled detail.
        RectTransform _detailSteps;
        // fb13 (owner decision): on a short viewport the job's name with its reward and offer countdown (one line) and
        // the step tabs sit in this head, pinned above the scrolled detail (MapJobsLayout.CompactDetail).
        RectTransform _detailHead;
        Text _detailHeadTail;
        bool _compact;
        bool _headShowsReward;
        bool _headShowsCountdown;
        // Owner, 21 Dec (Görev 8, A.4): a head line too narrow for the offer countdown hands it to the row under it,
        // the right end of the step strip's row: whole, and still on the first screen.
        Text _detailOffer;
        bool _offerOnSteps;
        float _offerWidth;
        string _headReward = "";
        string _headCountdown = "";
        string _headCountdownValue = "";
        string _rewardLabelCopy = "";
        string _rewardValueCopy = "";
        string _bodyCopy = "";
        string _bodyNoOfferCopy = "";
        string _detailLaidOutId = "";
        bool _split;

        // Owner, 21 Dec (Görev 8, layout a): the management panel's title row, in canvas units from the panel's edges
        // (SetHeaderBand). Beside the list on a short viewport the detail reaches up into it and the job's name sits in
        // the strip right of the "Jobs" chip; a bare view (tests) keeps the name under it.
        float _bandLeft = -1f;
        float _bandRight;
        float _bandTop;
        float _bandHeight;
        bool _inBand;
        float _bandNameLeft = 10f;
        float _bandNameRight = 10f;
        float _listFraction = MapJobsLayout.ListShare;
        bool _actionsOneRow;
        Text _detailName;
        Text _detailStatus;
        Text _detailCargoLabel;
        Text _detailCargoValue;
        Text _detailCold;
        Image _detailColdIcon;
        Text _detailRewardLabel;
        Text _detailRewardValue;
        Text _detailBody;
        // Akış 5: the new-city bonus, its own line at the top of the facts (first frame), and its mark on the card.
        Text _detailBonus;
        Button _origin;
        Text _originLabel;
        Button _destination;
        Text _destinationLabel;
        Button _back;
        Text _backLabel;
        Button _detailClose;
        Image _detailCloseIcon;
        Button _accept;
        Button _result;
        readonly Button[] _rowClaim = new Button[MaxRows];
        readonly Text[] _rowClaimText = new Text[MaxRows];
        readonly string[] _rowClaimId = new string[MaxRows];
        Text _resultLabel;
        Text _acceptLabel;
        Button _startHold;
        Text _startHoldLabel;
        // fb12 2: every accept result (sending, accepted, an error, the LIVE_HOLD refusal) as a notice right above
        // the accept button, gone after NoticeSeconds or at the player's next action.
        RectTransform _notice;
        Image _noticeBack;
        Text _noticeText;
        AcceptNotice _noticeKind;
        string _noticeKey = "";
        string _noticeFor = "";
        bool _noticeWatching;
        bool _noticeOwnsAccept;
        float _noticeUntil = -1f;
        internal const float NoticeSeconds = 4f;
        static readonly Color NoticeBack = new Color(0.070f, 0.155f, 0.190f, 1f);
        RectTransform _equip;
        Text _equipTitle;
        Text _equipDriverTitle;
        Text[] _equipKind = new Text[3];
        Text[] _equipMeta = new Text[3];
        // The whole row name before fitting: the backend's plate or driver name, else the kind ("Kamyon").
        string[] _equipNames = { "", "", "" };
        Button[] _equipSelect = new Button[3];
        Text[] _equipSelectLabel = new Text[3];
        MapFleetKind[] _equipKinds = new MapFleetKind[3];
        // Owner, 21 Dec (before Görev 9): each truck &amp; driver row is a glass card with the kind's icon; the chosen
        // one has the picked route card's look: a cyan edge and a tick (on its "Selected" button).
        Image[] _equipGlass = new Image[3];
        Image[] _equipEdge = new Image[3];
        Image[] _equipIcon = new Image[3];
        bool[] _equipChosen = new bool[3];
        string[] _equipIds = new string[3];
        int _equipCount;
        readonly Button[] _rows = new Button[MaxRows];
        readonly Text[] _rowTitle = new Text[MaxRows];
        readonly Text[] _rowMeta = new Text[MaxRows];
        readonly string[] _rowTitleFull = new string[MaxRows];
        readonly string[] _rowMetaFull = new string[MaxRows];
        readonly Image[] _rowCold = new Image[MaxRows];
        // Owner (21 Dec, İ1): at the right of every card the reward (amber), and under it the distance and the duration.
        readonly Text[] _rowReward = new Text[MaxRows];
        readonly Text[] _rowFacts = new Text[MaxRows];
        readonly string[] _rowRewardFull = new string[MaxRows];
        readonly Text[] _rowBonus = new Text[MaxRows];
        readonly string[] _rowBonusFull = new string[MaxRows];
        readonly string[] _rowFactsFull = new string[MaxRows];
        // Owner, 21 Dec: the cyan line at the selected row's left.
        readonly Image[] _rowMark = new Image[MaxRows];
        readonly Image[] _rowLine = new Image[MaxRows];
        // Owner, 26 Dec: where the job goes, as the city's own picture at the row's left (as Fleet's rows show the truck).
        readonly Image[] _rowWindow = new Image[MaxRows];
        readonly RawImage[] _rowPicture = new RawImage[MaxRows];
        readonly string[] _rowCity = new string[MaxRows];
        // The cold mark's dark disc: with a picture the snowflake sits on its corner and leaves the title its room.
        readonly Image[] _rowColdPlate = new Image[MaxRows];
        int _rowPicturesOpen = RowPicturesAtOnce;
        // The same city behind the compact head, melting into the card.
        Image _headWindow;
        RawImage _headPicture;
        string _headCity = "";
        UiButtonDress _originDress;
        UiButtonDress _destinationDress;
        UiButtonDress _acceptDress;
        UiButtonDress _resultDress;
        UiButtonDress _backDress;
        UiButtonDress _demoDress;
        UiButtonDress[] _equipDress = new UiButtonDress[3];
        UiTextSplitColor _headTailSplit;
        // True while the open reroute section has been brought into view (it is scrolled to once, when it opens).
        bool _rerouteFollowed;
        float _rerouteFollowedTop;
        // The action row's height in the last layout: the route cards are told the room they have above it.
        float _actionsHeight;
        readonly string[] _rowIds = new string[MaxRows];
        bool _built;
        bool _watchingLocalization;
        AsyncOperationHandle _localizationInit;
        bool _detailOpen;
        bool _detailDismissed;
        string _acceptFollow;
        bool _placed;
        bool _expanded;
        float _scale = 1f;
        float _pad;
        float _top;
        float _font;
        float _title;
        float _touch;
        MapJobsSnapshot _shown;
        MapDispatchCard _card;
        float _routeBottom = -1f;
        float _cardTop = -1f;

        /// <summary>The selected job's truck is on the road.</summary>
        bool _underWay;
        float _equipTop = -1f;
        // A place the detail scrolled to by itself (accept, a step tab): −1 none. The content stays tall enough to
        // keep it at the viewport's top, so the scroll is never clamped short of it (fb8 4: the top row was cut).
        float _scrollHold = -1f;
        bool _heldFold;
        // The detail's own height without the hold, and the selected job's state it was laid out for (fb9): a hold is
        // kept only while the job stays in the state it was set for; after accept or depart the card changes height.
        float _detailNatural;
        string _detailLaidOutState = "";
        readonly List<Graphic> _rowGraphics = new List<Graphic>(96);
        readonly Vector3[] _rowCorners = new Vector3[4];
        Button _demoToggle;
        Text _demoToggleLabel;
        float _countdownPoll;
        long _offerBucket = MapCountdownCopy.NoBucket;
        long _arrivalBucket = MapCountdownCopy.NoBucket;
        string _countdownId = "";
        System.DateTime _offerUtc;
        System.DateTime _arrivalUtc;
        bool _hasOfferUtc;
        bool _hasArrivalUtc;

        // Owner request (21 Dec): the Jobs screen in the Fleet pattern (MapFleetView). A bordered, round-cornered
        // card behind the whole screen, opaque so the map never shows through it; the panel's title row above it
        // (title left, minimise and the one close right); the tabs as Fleet's segment; the rows and the job detail
        // as cards; with no data the state in the middle of the card: an icon, the message and "Try again".
        RectTransform _frame;
        Image _frameFill;
        Image _catWell;
        readonly Image[] _catFaces = new Image[3];
        Image _detailLine;
        readonly List<KeyValuePair<Image, float>> _rounded = new List<KeyValuePair<Image, float>>(96);
        float _roundedUnit = -1f;
        RectTransform _state;
        string _stateKey = "";
        Text _stateTitle;
        Button _stateRetry;
        int _stateTitleSize;
        string _stateTitleShown = "";
        int _stateRetrySize;

        /// <summary>The contracts the panel shows: the trusted store, or the opt-in route demo's sample offers.</summary>
        static MapJobsSnapshot Jobs => MapDispatch.Jobs;

        /// <summary>The route part of the card (route options, depart, delivery events and reroute).</summary>
        internal MapDispatchCard RouteCard => _card;
        public bool DemoToggleVisible => _demoToggle != null && _demoToggle.gameObject.activeInHierarchy;
        public string DemoToggleText => DemoToggleVisible ? _demoToggleLabel.text : string.Empty;
        internal RectTransform EquipmentRect => _equip;
        internal Button OriginButton => _origin;
        internal Button DestinationButton => _destination;
        internal Button AcceptButton => _accept;
        internal Button RowButton(int index) => index >= 0 && index < _rows.Length ? _rows[index] : null;
        internal Button BackButton => _back;
        internal Button DetailCloseButton => _detailClose;
        public bool Expanded => _expanded;
        internal Button EquipmentSelectButton(int index) => index >= 0 && index < _equipSelect.Length ? _equipSelect[index] : null;
        internal RectTransform EquipmentRowRect(int index) => index >= 0 && index < _equipKind.Length && _equipKind[index] != null ? (RectTransform)_equipKind[index].transform.parent : null;
        internal Image EquipmentGlass(int index) => index >= 0 && index < _equipGlass.Length ? _equipGlass[index] : null;
        internal Image EquipmentIcon(int index) => index >= 0 && index < _equipIcon.Length ? _equipIcon[index] : null;
        internal Color EquipmentEdgeColor(int index) => index >= 0 && index < _equipEdge.Length && _equipEdge[index] != null ? _equipEdge[index].color : Color.clear;
        internal Text EquipmentMetaLabel(int index) => index >= 0 && index < _equipMeta.Length ? _equipMeta[index] : null;
        internal UiButtonDress EquipmentSelectDress(int index) => index >= 0 && index < _equipDress.Length ? _equipDress[index] : null;
        internal bool EquipmentChosen(int index) => EquipmentVisible && index >= 0 && index < _equipCount && _equipChosen[index];

        /// <summary>The job card's "Depart" in the action row (it leaves the card once the job is accepted).</summary>
        Button DockedDepart => _card != null && _card.Visible && _card.DepartDocked && _card.DepartVisible ? _card.DepartButton : null;
        internal RectTransform DemoToggleRect => _demoToggle != null ? (RectTransform)_demoToggle.transform : null;

        /// <summary>The card behind the screen (the Fleet pattern): its fill is opaque.</summary>
        internal RectTransform CardRect => _frame;
        internal Image CardFill => _frameFill;

        /// <summary>The state in the middle of the card when there is nothing to list: icon, message, "Try again".</summary>
        internal bool StateVisible => _state != null && _state.gameObject.activeInHierarchy;
        internal string StateTitleText => StateVisible && _stateTitle != null ? _stateTitle.text : string.Empty;
        internal Text StateTitleLabel => StateVisible ? _stateTitle : null;
        internal Button StateRetryButton => StateVisible && _stateRetry != null ? _stateRetry : null;
        internal RectTransform StateRect => StateVisible ? _state : null;
        internal Image CategoryFace(int index) => index >= 0 && index < _catFaces.Length ? _catFaces[index] : null;
        internal RectTransform CategoriesRect => _cats != null && _cats.gameObject.activeInHierarchy ? _cats : null;
        internal Text CategoryLabel(int index) => index >= 0 && index < _catLabels.Length ? _catLabels[index] : null;

        /// <summary>
        /// Starts or ends the route demo. It is offered only while there is no backend session (the trusted store is
        /// Unconfigured), so sample offers never sit next to real ones.
        /// </summary>
        public bool ToggleDemo()
        {
            DismissNotice();
            if (MapDispatchDemo.Active)
            {
                MapDispatchDemo.End();
                MapDispatch.Dismiss();
                _detailOpen = false;
                Refresh();
                return true;
            }

            if (!DemoOffered())
                return false;
            MapDispatchDemo.Begin();
            Refresh();
            return true;
        }

        static bool DemoOffered()
        {
            return MapDispatchDemo.Active || MapJobsStore.Current.Status == MapJobsStatus.Unconfigured;
        }

        /// <summary>The demo button is offered; the trucks' list carries it while the board is shown.</summary>
        internal bool DemoToggleOffered => DemoOffered();

        public MapJobsStatus Status => Jobs.Status;
        public MapJobCategory Category => Jobs.Category;
        public string SelectedId => Jobs.SelectedId;
        public string StatusText => _statusText != null ? _statusText.text : string.Empty;
        public string DetailName => _detailName != null && _detail.gameObject.activeInHierarchy ? _detailName.text : string.Empty;
        public string DetailBody
        {
            get
            {
                if (_detail == null || !_detail.gameObject.activeInHierarchy)
                    return string.Empty;
                return JoinDetail(
                    Field(_detailHeadTail),
                    Field(_detailBonus),
                    Field(_detailStatus),
                    Field(_detailCargoLabel),
                    Field(_detailCargoValue),
                    Field(_detailCold),
                    Field(_detailRewardLabel),
                    Field(_detailRewardValue),
                    Field(_detailBody),
                    Field(_equipTitle),
                    Field(_equipDriverTitle));
            }
        }
        public bool OriginActive => _origin != null && _origin.gameObject.activeInHierarchy && _origin.interactable;
        public bool DestinationActive => _destination != null && _destination.gameObject.activeInHierarchy && _destination.interactable;
        public bool DetailVisible => _detail != null && _detail.gameObject.activeInHierarchy;
        public bool DetailCloseVisible => _detailClose != null && _detailClose.gameObject.activeInHierarchy;
        public bool AcceptVisible => _accept != null && _accept.gameObject.activeInHierarchy;

        /// <summary>The selected contract's delivery is completed and its result can be opened.</summary>
        internal bool ResultVisible => _result != null && _result.gameObject.activeInHierarchy;

        internal Rect ResultHitPixels()
        {
            return _result == null ? default : MapManagementLayout.HitRect((RectTransform)_result.transform, Scale());
        }

        /// <summary>Opens the delivery result card for the selected completed contract.</summary>
        public bool TryShowResult()
        {
            var snapshot = Jobs;
            if (!snapshot.TryGet(snapshot.SelectedId, out var selected) || !HasResult(selected))
                return false;
            var shell = GetComponentInParent<MapCommandShell>();
            return shell != null && shell.ShowDeliveryResult(selected.DeliveryId);
        }

        static bool HasResult(MapJobsItem item)
        {
            return item.DeliveryStatus == MapJobDeliveryStatus.Completed
                && !string.IsNullOrEmpty(item.DeliveryId)
                && MapDispatch.Road.TryGetCompleted(item.DeliveryId, out _);
        }

        /// <summary>The detail's main button: collects an arrived delivery's reward, else shows a finished one's result.</summary>
        void TapResult()
        {
            var snapshot = Jobs;
            if (snapshot.TryGet(snapshot.SelectedId, out var selected) && MapDeliveryClaim.IsArrived(selected.DeliveryId))
                MapDeliveryClaim.TryClaim(selected.DeliveryId);
            else
                TryShowResult();
        }

        void ClaimRow(int index)
        {
            MapDeliveryClaim.TryClaim(_rowClaimId[index]);
        }

        internal Button RowClaimButton(int index)
        {
            return _rowClaim[index] != null && _rowClaim[index].gameObject.activeInHierarchy ? _rowClaim[index] : null;
        }

        /// <summary>
        /// An arrived delivery's card grows by one line: "Arrived" (or why the last try gave nothing) and the amber
        /// "Collect reward". Returns the height it adds.
        /// </summary>
        float LayoutRowClaim(int index, JobsType type, float top, float left, float pad, float unit)
        {
            var id = _rowClaimId[index] ?? "";
            var show = id.Length > 0;
            if (_rowClaim[index] == null)
            {
                if (!show)
                    return 0f;
                var slot = index;
                _rowClaim[index] = UiButtons.Primary(_rows[index].transform, "ManagementJobsRowClaim" + index, unit);
                _rowClaim[index].onClick.AddListener(() => ClaimRow(slot));
                _rowClaimText[index] = UiGlass.Label(_rows[index].transform, "ClaimState", UiType.Secondary, unit);
            }

            // The panel's unit can change under it (compact and expanded, another screen).
            _rowClaim[index] = UiButtons.AtUnit(_rowClaim[index], unit);
            _rowClaim[index].gameObject.SetActive(show);
            _rowClaimText[index].gameObject.SetActive(show);
            if (!show)
                return 0f;
            var face = _rowClaim[index].GetComponent<UiButtonFace>();
            MapArrivalCopy.Button(face, id, Line);
            var row = (RectTransform)_rows[index].transform;
            var height = UiMetrics.PrimaryHeight * unit;
            var width = Mathf.Min(row.rect.width * 0.6f, Mathf.Max(132f * unit, face.Label.preferredWidth + 28f * unit));
            PlaceRight((RectTransform)_rowClaim[index].transform, pad, top, width, height);
            UiButtons.FillHeight(_rowClaim[index]);
            var state = _rowClaimText[index];
            var message = Line(MapDeliveryClaim.MessageFor(id));
            state.text = message.Length > 0 ? message : Line(OpsContent.RouteArrivalReady);
            state.color = message.Length > 0 ? MapDispatchCopy.ErrorColor : MapHudPalette.Cyan;
            state.fontSize = type.Support;
            state.alignment = TextAnchor.MiddleLeft;
            state.horizontalOverflow = HorizontalWrapMode.Wrap;
            PlaceTop(state.rectTransform, left, top, height, width + pad);
            return height + pad;
        }
        public bool AcceptInteractable => _accept != null && _accept.gameObject.activeInHierarchy && _accept.interactable;
        public string AcceptText => _acceptLabel != null && AcceptVisible ? _acceptLabel.text : string.Empty;
        public bool EquipmentVisible => _equip != null && _equip.gameObject.activeInHierarchy;
        public int EquipmentRowCount => EquipmentVisible ? _equipCount : 0;
        public bool StartDeliveryHoldVisible =>
            _startHold != null && _startHold.gameObject.activeInHierarchy && _startHold.interactable;

        public string EquipmentKindText(int index)
        {
            return EquipmentVisible && index >= 0 && index < _equipCount && _equipKind[index] != null
                ? _equipKind[index].text
                : string.Empty;
        }

        internal Text EquipmentNameLabel(int index) => index >= 0 && index < _equipKind.Length ? _equipKind[index] : null;

        /// <summary>The row's whole name before fitting ("06 LX 001", "Murat K.", else "Kamyon").</summary>
        public string EquipmentNameLine(int index)
        {
            return EquipmentVisible && index >= 0 && index < _equipCount ? _equipNames[index] : string.Empty;
        }

        public string EquipmentMetaText(int index)
        {
            return EquipmentVisible && index >= 0 && index < _equipCount && _equipMeta[index] != null
                ? _equipMeta[index].text
                : string.Empty;
        }

        public bool EquipmentSelectInteractable(int index)
        {
            return EquipmentVisible && index >= 0 && index < _equipCount && _equipSelect[index] != null
                && _equipSelect[index].gameObject.activeInHierarchy
                && _equipSelect[index].interactable;
        }

        public bool TrySelectEquipment(int index)
        {
            DismissNotice();
            if (!EquipmentVisible || index < 0 || index >= _equipCount)
                return false;
            var snapshot = Jobs;
            if (!snapshot.TryGet(snapshot.SelectedId, out var item))
                return false;
            if (!MapJobsEquipmentSelection.TrySelect(item, MapDispatch.Fleet, _equipKinds[index], _equipIds[index]))
                return false;
            // The player chose: the card moves on to depart when truck, driver (and trailer) are ready.
            if (_card != null)
                _card.ReleaseAssignStep();
            Refresh();
            return true;
        }

        public bool ListVisible => _list != null && _list.gameObject.activeInHierarchy;
        public bool FixtureVisible => StatusText.IndexOf("FIXTURE", System.StringComparison.Ordinal) >= 0;
        public bool ScrollEnabled => _scroll != null && _scroll.vertical;

        /// <summary>The expanded panel is wide enough for the list and the detail side by side.</summary>
        internal bool SplitActive => _split;

        /// <summary>The list and the detail are both shown, the list on the left of the detail.</summary>
        internal bool ListBesideDetail =>
            ListVisible && DetailVisible && _list.anchorMax.x < 1f && _list.anchorMax.x <= _detail.anchorMin.x + 0.0001f;

        internal float ListFractionShown => _listFraction;
        internal bool ActionsOneRow => _actionsOneRow;
        internal bool DetailScrollEnabled => _detailScrollRect != null && _detailScrollRect.vertical;

        internal Rect DetailCloseHitPixels()
        {
            return _detailClose == null ? default : MapManagementLayout.HitRect((RectTransform)_detailClose.transform, Scale());
        }

        internal Rect AcceptHitPixels()
        {
            return _accept == null ? default : MapManagementLayout.HitRect((RectTransform)_accept.transform, Scale());
        }

        internal Rect DestinationHitPixels()
        {
            return _destination == null ? default : MapManagementLayout.HitRect((RectTransform)_destination.transform, Scale());
        }

        internal Rect EquipmentSelectHitPixels(int index)
        {
            if (index < 0 || index >= _equipSelect.Length || _equipSelect[index] == null)
                return default;
            return MapManagementLayout.HitRect((RectTransform)_equipSelect[index].transform, Scale());
        }

        /// <summary>True when two visible action buttons overlap on screen.</summary>
        internal bool ActionsOverlap()
        {
            Button[] actions = { _origin, _destination, _accept, _result };
            for (var i = 0; i < actions.Length; i++)
            {
                if (actions[i] == null || !actions[i].gameObject.activeInHierarchy)
                    continue;
                for (var j = i + 1; j < actions.Length; j++)
                {
                    if (actions[j] == null || !actions[j].gameObject.activeInHierarchy)
                        continue;
                    var a = WorldRect((RectTransform)actions[i].transform);
                    var b = WorldRect((RectTransform)actions[j].transform);
                    var x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    var y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (x > 0.5f && y > 0.5f)
                        return true;
                }
            }

            return false;
        }
        public int RouteGraphicCount => GetComponentsInChildren<LineRenderer>(true).Length;
        public int ActiveRowCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _rows.Length; i++)
                {
                    if (_rows[i] != null && _rows[i].gameObject.activeSelf)
                        count++;
                }

                return count;
            }
        }

        public string RowTitleText(int index)
        {
            return index >= 0 && index < _rowTitle.Length && _rowTitle[index] != null && _rows[index] != null
                && _rows[index].gameObject.activeSelf
                ? _rowTitle[index].text
                : string.Empty;
        }

        public string RowMetaText(int index)
        {
            return index >= 0 && index < _rowMeta.Length && _rowMeta[index] != null && _rows[index] != null
                && _rows[index].gameObject.activeSelf
                ? _rowMeta[index].text
                : string.Empty;
        }

        /// <summary>True when row <paramref name="index"/> shows the cold cargo icon.</summary>
        internal bool RowColdVisible(int index)
        {
            return index >= 0 && index < _rowCold.Length && _rowCold[index] != null && _rows[index] != null
                && _rows[index].gameObject.activeSelf && _rowCold[index].gameObject.activeSelf;
        }

        internal RectTransform RowRect(int index)
        {
            return index >= 0 && index < _rows.Length && _rows[index] != null ? (RectTransform)_rows[index].transform : null;
        }

        internal RectTransform RowColdRect(int index)
        {
            return index >= 0 && index < _rowCold.Length && _rowCold[index] != null ? _rowCold[index].rectTransform : null;
        }

        /// <summary>The city's picture at the row's left; null for a row without one.</summary>
        internal RectTransform RowPictureRect(int index)
        {
            return index >= 0 && index < MaxRows && _rowWindow[index] != null && _rowWindow[index].gameObject.activeInHierarchy ? _rowWindow[index].rectTransform : null;
        }

        internal Texture RowPictureTexture(int index) => RowPictureRect(index) != null ? _rowPicture[index].texture : null;

        internal Text RowTitleLabel(int index) => index >= 0 && index < _rowTitle.Length ? _rowTitle[index] : null;
        /// <summary>The 44 pt touch size in canvas units the view was placed with (its point scale).</summary>
        internal float CanvasTouch => _touch;

        /// <summary>The contract shown in row <paramref name="index"/>; "" for a hidden row.</summary>
        internal string RowContractId(int index) => index >= 0 && index < _rowIds.Length ? _rowIds[index] ?? "" : "";
        internal Text RowRewardLabel(int index) => index >= 0 && index < _rowReward.Length ? _rowReward[index] : null;
        internal Text RowFactsLabel(int index) => index >= 0 && index < _rowFacts.Length ? _rowFacts[index] : null;

        /// <summary>Row <paramref name="index"/>'s reward as built, before any fitting ("" when the backend gave none).</summary>
        internal string RowRewardFull(int index) => index >= 0 && index < _rowRewardFull.Length ? _rowRewardFull[index] ?? "" : "";

        /// <summary>Row <paramref name="index"/>'s "km · duration" as built, before any fitting.</summary>
        internal string RowFactsFull(int index) => index >= 0 && index < _rowFactsFull.Length ? _rowFactsFull[index] ?? "" : "";
        internal Image RowSelectedMark(int index) => index >= 0 && index < _rowMark.Length ? _rowMark[index] : null;

        /// <summary>The reward the row shows at its right ("4.125 LGC"); empty for a hidden row or a reward that cannot be shown.</summary>
        internal string RowRewardText(int index)
        {
            return index >= 0 && index < _rowReward.Length && _rowReward[index] != null && _rows[index] != null
                && _rows[index].gameObject.activeSelf && _rowReward[index].gameObject.activeSelf
                ? _rowReward[index].text
                : string.Empty;
        }

        /// <summary>True for the selected row: the cyan line at its left shows.</summary>
        internal bool RowSelectedMarkVisible(int index)
        {
            return index >= 0 && index < _rowMark.Length && _rowMark[index] != null && _rows[index] != null
                && _rows[index].gameObject.activeSelf && _rowMark[index].gameObject.activeSelf;
        }
        internal Text RowMetaLabel(int index) => index >= 0 && index < _rowMeta.Length ? _rowMeta[index] : null;
        internal Text DetailNameLabel => _detailName;

        /// <summary>fb13: the reward and offer countdown after the job's name in the compact head ("" otherwise).</summary>
        internal Text DetailHeadTailLabel => _detailHeadTail;

        /// <summary>fb13: the compact head pinned above the scrolled detail (null or inactive on a tall viewport).</summary>
        internal RectTransform DetailHeadRect => _detailHead;

        /// <summary>fb13: true while the detail shows the compact head (a short viewport, MapJobsLayout.CompactDetail).</summary>
        internal bool DetailCompact => _compact && _detail != null && _detail.gameObject.activeInHierarchy;

        /// <summary>fb13: what the compact head's line carries after the name.</summary>
        internal bool HeadShowsReward => DetailCompact && _headShowsReward;
        internal bool HeadShowsCountdown => DetailCompact && _headShowsCountdown;

        /// <summary>The offer countdown's own line (the step row's right end) while the head's line has no room for it.</summary>
        internal Text OfferCountdownLabel => _detailOffer;
        internal bool OfferOnStepsRow => DetailCompact && _offerOnSteps;

        /// <summary>fb13: the reward and the offer countdown the head may carry, as formatted for it ("" when none).</summary>
        internal string HeadRewardText => _headReward ?? "";
        internal string HeadCountdownText => _headCountdown ?? "";

        /// <summary>fb14: the offer's time left alone ("14 dk"), the value the head's countdown names.</summary>
        internal string HeadCountdownValue => _headCountdownValue ?? "";

        /// <summary>The detail's close button (tests read where it is).</summary>
        internal RectTransform DetailCloseRect => _detailClose != null ? (RectTransform)_detailClose.transform : null;
        internal Text DetailStatusLabel => _detailStatus;
        internal Text DetailBodyLabel => _detailBody;
        internal Text DetailBonusLabel => _detailBonus;

        /// <summary>The bonus mark on the card of list row <paramref name="index"/> ("" when the job has none).</summary>
        internal string RowBonusText(int index) => index >= 0 && index < MaxRows && _rowBonus[index] != null && _rowBonus[index].gameObject.activeSelf ? _rowBonus[index].text : "";
        internal Text RowBonusLabel(int index) => index >= 0 && index < MaxRows ? _rowBonus[index] : null;
        internal Text DetailRewardLabel => _detailRewardValue;
        internal Text DetailCargoTitleLabel => _detailCargoLabel;
        internal Text DetailCargoValueLabel => _detailCargoValue;
        internal Text DetailColdLabel => _detailCold;
        internal Text DetailRewardTitleLabel => _detailRewardLabel;
        internal Text OriginLabel => _originLabel;
        internal Text DestinationLabel => _destinationLabel;
        internal Text AcceptLabel => _acceptLabel;

        internal RectTransform RowTitleRect(int index)
        {
            return index >= 0 && index < _rowTitle.Length && _rowTitle[index] != null ? _rowTitle[index].rectTransform : null;
        }

        /// <summary>The detail's cold cargo line; empty when the selected contract is not cold.</summary>
        internal string DetailColdText => _detail != null && _detail.gameObject.activeInHierarchy && _detailCold != null
            && _detailCold.gameObject.activeSelf ? _detailCold.text : string.Empty;

        internal bool DetailColdIconVisible => _detailColdIcon != null && _detailColdIcon.gameObject.activeInHierarchy;

        public bool RowTitleOverlapsMeta(int index)
        {
            if (index < 0 || index >= _rows.Length || _rows[index] == null || !_rows[index].gameObject.activeSelf)
                return false;
            return VerticalOverlap(_rowTitle[index].rectTransform, _rowMeta[index].rectTransform);
        }

        public bool DetailBlocksOverlap()
        {
            if (_detail == null || !_detail.gameObject.activeInHierarchy)
                return false;
            Text[] chain =
            {
                _detailName,
                _detailHeadTail,
                _detailBonus,
                _detailStatus,
                _detailCargoLabel,
                _detailCargoValue,
                _detailRewardLabel,
                _detailRewardValue,
                _detailBody,
                _equipTitle,
                _equipDriverTitle,
                _equipKind[0],
                _equipMeta[0],
                _equipKind[1],
                _equipMeta[1],
                _equipKind[2],
                _equipMeta[2]
            };
            for (var i = 0; i < chain.Length; i++)
            {
                if (!VisibleText(chain[i]))
                    continue;
                for (var j = i + 1; j < chain.Length; j++)
                {
                    if (!VisibleText(chain[j]))
                        continue;
                    if (VerticalOverlap(chain[i].rectTransform, chain[j].rectTransform))
                        return true;
                }
            }

            return false;
        }

        public static MapJobsView Attach(RectTransform panel)
        {
            if (panel == null)
                return null;
            var existing = panel.GetComponentInChildren<MapJobsView>(true);
            if (existing != null)
                return existing;
            var item = new GameObject("ManagementJobs", typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(panel, false);
            var view = item.AddComponent<MapJobsView>();
            view.BuildIfNeeded();
            return view;
        }

        void Awake()
        {
            BuildIfNeeded();
        }

        void OnEnable()
        {
            MapJobsContractsRead.Applied -= OnJobsApplied;
            MapJobsContractsRead.Applied += OnJobsApplied;
            MapJobsAccept.Changed -= OnJobsApplied;
            MapJobsAccept.Changed += OnJobsApplied;
            MapFleetStateRead.Applied -= OnJobsApplied;
            MapFleetStateRead.Applied += OnJobsApplied;
            MapRoadDeliveriesRead.Applied -= OnJobsApplied;
            MapRoadDeliveriesRead.Applied += OnJobsApplied;
            MapDispatch.Changed -= OnJobsApplied;
            MapDispatch.Changed += OnJobsApplied;
            MapDispatchDemo.Changed -= OnJobsApplied;
            MapDispatchDemo.Changed += OnJobsApplied;
            MapDeliveryClaim.Changed -= OnJobsApplied;
            MapDeliveryClaim.Changed += OnJobsApplied;
            MapRoadEventsStore.Changed -= OnJobsApplied;
            MapRoadEventsStore.Changed += OnJobsApplied;
            // Ş11: the new-city bonus line follows the city state.
            MapCityStore.Changed -= OnJobsApplied;
            MapCityStore.Changed += OnJobsApplied;
            MapDispatch.SoundAnchor = this;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            WatchLocalization();
            MapJobsContractsRead.TryRefresh();
            Refresh();
        }

        void OnDisable()
        {
            _emptyTold = false;
            // The screen opens on the trucks again, whatever was looked up last.
            _listMode = false;
            MapJobsContractsRead.Applied -= OnJobsApplied;
            MapJobsAccept.Changed -= OnJobsApplied;
            MapCityStore.Changed -= OnJobsApplied;
            MapFleetStateRead.Applied -= OnJobsApplied;
            MapRoadDeliveriesRead.Applied -= OnJobsApplied;
            MapDispatch.Changed -= OnJobsApplied;
            MapDispatchDemo.Changed -= OnJobsApplied;
            MapDeliveryClaim.Changed -= OnJobsApplied;
            MapRoadEventsStore.Changed -= OnJobsApplied;
            if (MapDispatch.SoundAnchor == this)
                MapDispatch.SoundAnchor = null;
            if (_card != null)
                _card.Hide();
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            StopWatchingLocalization();
        }

        void OnJobsApplied()
        {
            if (this == null || !isActiveAndEnabled)
                return;
            Refresh();
        }

        // ---------------------------------------------------------------- The screen that starts from the trucks

        MapJobsBoard _board;
        Button _trucksButton;
        bool _boardOn;
        bool _listMode;

        /// <summary>Tests of the list and the detail as they are without the trucks (the history, no fleet read yet).</summary>
        internal static bool BoardOff;

        /// <summary>The trucks and their desk are on the screen (<see cref="MapJobsBoard"/>).</summary>
        internal bool BoardOpen => _boardOn;
        internal MapJobsBoard Board => _board;
        internal Button TrucksButton => _trucksButton != null && _trucksButton.gameObject.activeSelf ? _trucksButton : null;

        /// <summary>
        /// Owner, 26 Dec: the big Jobs screen starts from the trucks. The list with its tabs stays for the history, for
        /// the small panel, and until the fleet has been read.
        /// </summary>
        void SyncBoard()
        {
            _boardOn = BoardFits() && (MapJobsBoard.Possible() || MapJobsBoard.Coming());
            if (!_boardOn)
            {
                if (_board != null)
                    _board.Hide();
                return;
            }

            if (_board == null)
            {
                _board = MapJobsBoard.Attach(this);
                _board.transform.SetSiblingIndex(_frame.GetSiblingIndex() + 1);
            }

            _board.Sync();
        }

        bool BoardFits()
        {
            var parent = transform.parent as RectTransform;
            return !_listMode && !BoardOff && _placed && _expanded && parent != null
                && MapJobsLayout.Split(parent.rect.width - _pad * 2f, MapJobsLayout.CanvasPerPoint(_touch));
        }

        /// <summary>
        /// The trucks' screen does not blink while a store is read again: it stays as it is until the answer is in,
        /// which draws it anew (every read ends in <c>Applied</c>, a failed one too).
        /// </summary>
        bool BoardStays()
        {
            return _boardOn && _board != null && _board.Stays && BoardFits();
        }

        /// <summary>The list shows the past jobs beside the trucks' screen: no tabs, the trucks have the rest.</summary>
        bool PastOnly => _listMode && _expanded && _split && !BoardOff && MapJobsBoard.Possible();

        /// <summary>The past jobs, in the list and detail the screen always had.</summary>
        internal void OpenHistory()
        {
            SetCategory(MapJobCategory.History);
        }

        /// <summary>Back from the list to the trucks.</summary>
        internal void ShowTrucks()
        {
            DismissNotice();
            _listMode = false;
            Refresh();
        }

        /// <summary>The trucks, on one that shows <paramref name="category"/>: a waiting reward, or new offers.</summary>
        internal void ShowTrucks(MapJobCategory category)
        {
            _listMode = false;
            SetCategory(category);
        }

        /// <summary>The board's choice, written where the job always was; nothing is drawn yet.</summary>
        internal void SelectQuietly(string contractId)
        {
            contractId = contractId ?? "";
            var current = Jobs;
            if (contractId.Length > 0 && current.TryGet(contractId, out var item) && !item.InCategory(current.Category))
            {
                for (var category = MapJobCategory.Available; category <= MapJobCategory.History; category++)
                {
                    if (!item.InCategory(category))
                        continue;
                    StoreCategory(category);
                    break;
                }
            }

            if (MapDispatchDemo.Active)
                MapDispatchDemo.Select(contractId);
            else
                MapJobsStore.Select(contractId);
            _detailOpen = contractId.Length > 0;
            _detailDismissed = false;
        }

        static void StoreCategory(MapJobCategory category)
        {
            if (MapDispatchDemo.Active)
                MapDispatchDemo.SetCategory(category);
            else
                MapJobsStore.SetCategory(category);
        }

        /// <summary>"My trucks" where the trucks' screen has "History": the two change places with one tap.</summary>
        bool LayoutTrucksButton(float width, float unit)
        {
            var column = MapJobsBoard.LeftPoints(width / unit) * unit;
            var show = PastOnly && _bandHeight > 0f && _top > _bandTop;
            if (!show)
            {
                if (_trucksButton != null)
                    _trucksButton.gameObject.SetActive(false);
                return false;
            }

            if (_trucksButton == null)
            {
                _trucksButton = UiButtons.Secondary(transform, "JobsTrucks", unit);
                _trucksButton.onClick.AddListener(ShowTrucks);
            }

            _trucksButton = UiButtons.AtUnit(_trucksButton, unit);
            _trucksButton.gameObject.SetActive(true);
            var face = _trucksButton.GetComponent<UiButtonFace>();
            face.Label.fontSize = UiType.Secondary.FontSize(unit);
            face.Label.text = Line(OpsContent.JobsBoardTrucks);
            const float height = 32f;
            var wide = Mathf.Min(column - Mathf.Max(0f, _bandLeft - _pad), MapTextFit.Width(face.Label, face.Label.text) + 24f * unit) / unit;
            var rect = (RectTransform)_trucksButton.transform;
            MapPackWidgets.Put(rect, column / unit - wide, 0f, wide, height, unit);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, _top - _bandTop - (_bandHeight - height * unit) * 0.5f);
            MapPackWidgets.FitLine(face.Label, UiType.MinPoints, unit);
            face.FitTouch();
            return true;
        }

        public void Refresh()
        {
            BuildIfNeeded();
            if (BoardStays())
                return;
            SyncBoard();
            Present(Jobs);
            if (_placed)
            {
                Layout();
                PinSteps();
                FollowAccept();
                FollowReroute();
            }
        }

        /// <summary>
        /// Owner, 21 Dec (Görev 8, A.5): "Change route" opens its options under the delivery's rows, where the last
        /// scroll left them cut at the viewport's bottom. When the section opens the detail scrolls to its header, so
        /// the options and the "progress is lost" note under them are in view; a section taller than the viewport
        /// ends with the whole note instead. While it is open, rows that grow above it (a delay arrives) move it:
        /// the detail follows it again. The player's own scrolling is left alone.
        /// </summary>
        void FollowReroute()
        {
            var open = _card != null && _card.RerouteOpen && _cardTop >= 0f && _detailContent != null;
            if (open)
            {
                var top = _card.RerouteSectionTop;
                var bottom = _card.RerouteNoteBottom;
                if (top >= 0f && (!_rerouteFollowed || Mathf.Abs(_cardTop + top - _rerouteFollowedTop) > 0.5f))
                {
                    _rerouteFollowedTop = _cardTop + top;
                    // ScrollDetailTo leaves 8 units above its target.
                    var viewport = ((RectTransform)_detailContent.parent).rect.height;
                    var target = _cardTop + top;
                    if (bottom >= 0f && bottom - top + 12f > viewport)
                        target = _cardTop + bottom + 12f - viewport;
                    ScrollDetailTo(target);
                }
            }

            _rerouteFollowed = open;
        }

        /// <summary>
        /// Owner decision (13 Dec, "kabul → yola çık"; it replaces fb3 a): after an accept this view sent succeeds and
        /// the picker found the player's truck and driver, the card goes straight to the depart step: the chip is
        /// current and the detail scrolls to the truck &amp; driver summary above "Depart". When the picker did not
        /// find both, the card moves to the truck &amp; driver step and the detail scrolls to the picker (12 Dec).
        /// A failed accept (LIVE_HOLD, a backend error) leaves the card where it was.
        /// </summary>
        void FollowAccept()
        {
            if (string.IsNullOrEmpty(_acceptFollow))
                return;
            var snapshot = Jobs;
            if (snapshot.SelectedId != _acceptFollow || !snapshot.TryGet(_acceptFollow, out var item))
            {
                _acceptFollow = null;
                return;
            }

            if (item.ContractStatus == MapJobContractStatus.Accepted)
            {
                var depart = _card != null && _cardTop >= 0f ? _card.DepartSectionTop : -1f;
                if (depart >= 0f && _card.CrewVisible && MapDispatch.EquipmentReady(item))
                {
                    _acceptFollow = null;
                    ScrollDetailTo(_cardTop + depart);
                    return;
                }

                if (_equip == null || !_equip.gameObject.activeSelf || _equipTop < 0f)
                    return;
                _acceptFollow = null;
                ScrollDetailTo(_equipTop);
                return;
            }

            var failed = MapDispatchDemo.Active
                ? !MapDispatch.Busy
                : MapJobsAccept.Phase == MapJobsAcceptPhase.Failed;
            if (failed)
                _acceptFollow = null;
        }

        /// <summary>The contract whose accept the card is waiting on to move to its next step (tests read it).</summary>
        internal string AcceptFollow => _acceptFollow;

        public void Select(string contractId)
        {
            DismissNotice();
            // fb9: a job outside the shown tab (an offer picked while a delivery keeps the Active tab) moves the tab
            // to it, as a tap from the city panel does; the snapshot otherwise drops the selection without a word.
            if (!string.IsNullOrEmpty(contractId))
            {
                var current = Jobs;
                if (current.TryGet(contractId, out var item) && !item.InCategory(current.Category))
                {
                    for (var category = MapJobCategory.Available; category <= MapJobCategory.History; category++)
                    {
                        if (!item.InCategory(category))
                            continue;
                        SetCategory(category);
                        break;
                    }
                }
            }

            if (MapDispatchDemo.Active)
                MapDispatchDemo.Select(contractId);
            else
                MapJobsStore.Select(contractId);
            if (!string.IsNullOrEmpty(contractId))
            {
                _detailOpen = true;
                _detailDismissed = false;
                if (_board != null)
                    _board.Want();
            }
            Refresh();
        }

        /// <summary>
        /// A tap on a job row (owner feedback fb8 1): one tap opens the big job screen on that job. In the compact panel
        /// the panel first opens big (no expand button, no camera move); back then returns to the compact list.
        /// </summary>
        public bool TapRow(int index)
        {
            if (index < 0 || index >= _rowIds.Length || string.IsNullOrEmpty(_rowIds[index]))
                return false;
            var id = _rowIds[index];
            if (!_expanded)
            {
                var shell = GetComponentInParent<MapCommandShell>();
                if (shell != null)
                    shell.ExpandForJob();
            }

            Select(id);
            return true;
        }

        /// <summary>The detail's back button: where a one-tap job came from (fb8 1), else the list.</summary>
        public void BackFromDetail()
        {
            if (!ReturnFromJob())
                ShowList();
        }

        /// <summary>The detail's close button: where a one-tap job came from (fb8 1), else the detail closes.</summary>
        public void CloseFromDetail()
        {
            if (!ReturnFromJob())
                CloseDetail();
        }

        bool ReturnFromJob()
        {
            var shell = GetComponentInParent<MapCommandShell>();
            return shell != null && shell.ReturnFromJob();
        }

        public void SetCategory(MapJobCategory category)
        {
            DismissNotice();
            // The history lives in the list; on the trucks' screen another tab's jobs are asked for by their truck.
            _listMode = category == MapJobCategory.History;
            StoreCategory(category);
            _detailOpen = false;
            _detailDismissed = false;
            if (_boardOn && !_listMode)
                _board.Wish(category);
            Refresh();
        }

        public void ShowList()
        {
            DismissNotice();
            _detailOpen = false;
            Refresh();
        }

        public void CloseDetail()
        {
            DismissNotice();
            _detailOpen = false;
            // Side by side, the selected contract opens by itself; a closed one stays closed until
            // the player picks a row or another category.
            _detailDismissed = true;
            ClearDetail();
            Refresh();
        }

        public bool TryAccept()
        {
            var snapshot = Jobs;
            if (!DetailWanted() || string.IsNullOrEmpty(snapshot.SelectedId))
                return false;
            var found = snapshot.TryGet(snapshot.SelectedId, out var item);
            // fb12 2: the notice follows this accept from before it leaves: a refusal (LIVE_HOLD) and a synchronous
            // answer arrive inside the call.
            HideNotice();
            _noticeFor = snapshot.SelectedId;
            _noticeWatching = true;
            if (!MapDispatchDemo.Active)
                _noticeOwnsAccept = true;
            var invokesBefore = MapJobsAccept.InvokeCount;
            // Only the picked route's id travels with the accept (İ3); the demo answers locally.
            var sent = MapDispatchDemo.Active
                ? MapDispatch.TryAccept(snapshot.SelectedId)
                : MapJobsAccept.TryBegin(snapshot.SelectedId, found ? MapDispatch.ChosenRoute(item) : "");
            // A command refused before it left (the session's gate, or LIVE_HOLD in the command adapter, answers at
            // once) was not sent. A backend error that answered inside the call (fb15: a synchronous invoker) went out.
            if (sent && !MapDispatchDemo.Active && MapJobsAccept.Phase == MapJobsAcceptPhase.Failed
                && (MapJobsAccept.InvokeCount == invokesBefore || MapJobsAccept.DetailsCode == "LIVE_HOLD"))
                sent = false;
            _acceptFollow = sent ? snapshot.SelectedId : null;
            Refresh();
            if (MapDispatchDemo.Active)
                return sent;
            if (found)
                AppAnalytics.Events.ContractAcceptIntent(item.CargoId, item.ColdChain, item.Reward, sent);
            else
                AppAnalytics.Events.ContractAcceptIntent(string.Empty, false, string.Empty, sent);
            return sent;
        }

        public bool TryFocusOrigin()
        {
            return FocusCity(true);
        }

        public bool TryFocusDestination()
        {
            return FocusCity(false);
        }

        /// <summary>
        /// The detail is open when the player picked a row, or, side by side, for the selected
        /// contract unless the player closed it.
        /// </summary>
        string DetailState(string contractId)
        {
            if (string.IsNullOrEmpty(contractId) || !_shown.TryGet(contractId, out var item))
                return "";
            return ((int)item.ContractStatus).ToString() + "/" + ((int)item.DeliveryStatus).ToString();
        }

        bool DetailWanted()
        {
            if (_detailOpen)
                return true;
            if (_detailDismissed || !_placed || !_expanded)
                return false;
            return MapJobsLayout.Split(((RectTransform)transform).rect.width, MapJobsLayout.CanvasPerPoint(_touch));
        }

        public Rect RowHitPixels(int index)
        {
            if (index < 0 || index >= _rows.Length || _rows[index] == null)
                return default;
            return MapManagementLayout.HitRect((RectTransform)_rows[index].transform, Scale());
        }

        public Rect CategoryHitPixels(int index)
        {
            if (index < 0 || index >= _catButtons.Length || _catButtons[index] == null)
                return default;
            return MapManagementLayout.HitRect((RectTransform)_catButtons[index].transform, Scale());
        }

        public Rect OriginHitPixels()
        {
            if (_origin == null)
                return default;
            return MapManagementLayout.HitRect((RectTransform)_origin.transform, Scale());
        }

        /// <summary>
        /// The management panel's title row: <paramref name="left"/> and <paramref name="right"/> are the strip between
        /// the "Jobs" chip and the expand and close buttons, from the panel's left and right edges;
        /// <paramref name="top"/> and <paramref name="height"/> the row, from the panel's top. All in canvas units.
        /// </summary>
        internal void SetHeaderBand(float left, float right, float top, float height)
        {
            _bandLeft = left;
            _bandRight = right;
            _bandTop = top;
            _bandHeight = height;
        }

        /// <summary>True while the job's name sits in the panel's title row (a short viewport, beside the list).</summary>
        internal bool NameInHeaderBand => _inBand && _compact;

        public void Place(float pad, float top, float font, float title, float touch, float scale, bool expanded)
        {
            BuildIfNeeded();
            _pad = pad;
            _top = top;
            _font = font;
            _title = title;
            _touch = touch;
            _scale = scale < 0.0001f ? 1f : scale;
            _expanded = expanded;
            _placed = true;
            if (BoardStays())
                return;
            SyncBoard();
            Present(Jobs);
            Layout();
            PinSteps();
            FollowAccept();
        }

        public void SimulateStaleRuntimeUi()
        {
            TearDownRuntimeUi();
            _built = true;
        }

        public bool RuntimeUiIntact => UiIntact();

        public int RuntimeCategoryHostCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _catButtons.Length; i++)
                {
                    if (_catButtons[i] != null)
                        count++;
                }

                return count;
            }
        }

        void Layout()
        {
            if (!UiIntact())
                return;
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = new Vector2(_pad, _pad);
            root.offsetMax = new Vector2(-_pad, -_top);
            // Fleet's card over the management panel's whole frame (the panel's title row stays above it).
            _frame.anchorMin = Vector2.zero;
            _frame.anchorMax = Vector2.one;
            _frame.offsetMin = new Vector2(-_pad, -_pad);
            _frame.offsetMax = new Vector2(_pad, _top);
            _frame.SetAsFirstSibling();
            var unit = MapJobsLayout.CanvasPerPoint(_touch);
            FitRounded(unit);

            var type = ReadType();
            _statusText.fontSize = type.Support;
            _statusText.alignment = TextAnchor.UpperLeft;
            Weight(_statusText, FontStyle.Normal);
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statusText.verticalOverflow = VerticalWrapMode.Truncate;
            var readyRows = _shown.Status == MapJobsStatus.Ready && _shown.CountIn(_shown.Category) > 0;
            // Nothing to list: the state block in the card says it (StatusText keeps the line for readers).
            var stateShown = !readyRows && !_boardOn;
            _status.gameObject.SetActive(!stateShown && !_boardOn);
            var statusH = 0f;
            if (!stateShown && !_boardOn && !string.IsNullOrEmpty(_statusText.text))
            {
                statusH = Mathf.Max(_font * 1.35f, type.Support * 1.4f);
                if (_shown.Synthetic)
                    statusH = Mathf.Max(statusH, type.Support * 2.4f);
                if (!_expanded && readyRows && !string.IsNullOrEmpty(_shown.SelectedId))
                    statusH = Mathf.Max(statusH, type.Route * 2.2f);
                if (_shown.Status != MapJobsStatus.Ready)
                    statusH = Mathf.Max(statusH, type.Support * 2.0f);
            }
            _status.anchorMin = new Vector2(0f, 1f);
            _status.anchorMax = new Vector2(1f, 1f);
            _status.pivot = new Vector2(0.5f, 1f);
            _status.anchoredPosition = Vector2.zero;
            _status.sizeDelta = new Vector2(0f, statusH);
            _fixtureMark.fontSize = Mathf.Max(12, Mathf.RoundToInt(_font));

            var showCats = _expanded && !_boardOn && !PastOnly && _shown.Status == MapJobsStatus.Ready;
            // Decided in points, so a 932×430 phone and a 3x 2868×1320 phone get the same layout.
            var canvasPerPoint = MapJobsLayout.CanvasPerPoint(_touch);
            var split = _expanded && MapJobsLayout.Split(root.rect.width, canvasPerPoint);
            var listFraction = MapJobsLayout.ListFraction(root.rect.width, canvasPerPoint);
            if (_boardOn)
                listFraction = MapJobsBoard.LeftPoints(root.rect.width / unit) * unit / Mathf.Max(1f, root.rect.width);
            // The board's column and its desk stand a little further apart, with the pointer between them.
            var detailGap = _boardOn ? MapJobsBoard.DeskGap * unit : 10f;
            _split = split;
            _listFraction = listFraction;
            var stacked = _expanded && _detailOpen && !split;
            var ready = _shown.Status == MapJobsStatus.Ready;
            var inCategory = ready ? _shown.CountIn(_shown.Category) : 0;
            var hasSelection = ready && !string.IsNullOrEmpty(_shown.SelectedId);
            var showList = ready && !stacked && inCategory > 0 && !_boardOn;
            var detailWanted = _detailOpen || (split && !_detailDismissed);
            var showDetail = hasSelection && detailWanted && _expanded && (split || stacked) && inCategory > 0 && (!_boardOn || _board.DetailShown);
            // fb13 (owner decision): a short viewport gets the compact, pinned head. Beside the list the categories and
            // the demo button then take the list's column only, so the detail starts at the panel's top.
            _compact = showDetail && MapJobsLayout.CompactDetail(root.rect.height, canvasPerPoint);
            var sideHead = _compact && split;
            _inBand = sideHead && _bandLeft >= 0f && _bandHeight > 0f && _top > _bandTop;
            if (_inBand)
            {
                // The detail takes the panel's top beside the list, so the status line keeps to the list's column.
                _status.anchorMax = new Vector2(listFraction, 1f);
                _status.sizeDelta = new Vector2(-8f, statusH);
                var detailLeft = _pad + root.rect.width * listFraction + detailGap;
                _bandNameLeft = Mathf.Max(Side, _bandLeft - detailLeft);
                _bandNameRight = Mathf.Max(10f, _bandRight - _pad);
                // A name too long for the row on one line keeps the head under it (fb13: whole, one line, never "…").
                var bandWidth = root.rect.width * (1f - listFraction) - detailGap - _bandNameLeft - _bandNameRight;
                _detailName.fontSize = type.Route;
                Weight(_detailName, FontStyle.Bold);
                if (MapTextFit.Width(_detailName, _detailName.text ?? "") + 1f > bandWidth)
                    _inBand = false;
            }

            if (sideHead && !_inBand)
            {
                _status.anchorMax = new Vector2(1f, 1f);
                _status.sizeDelta = new Vector2(0f, statusH);
            }

            var listColumn = Mathf.Max(1f, root.rect.width * listFraction - 8f);
            var statusOnly = statusH;
            // fb9: with the categories shown the demo button ends their row instead of taking a row of its own, which
            // left the detail about 100 units on a 844x390 screen.
            var demoBesideCats = 0f;
            // The title row's end over the list: back to the trucks while the list stands in for them; else the demo button.
            if (LayoutTrucksButton(root.rect.width, unit) || _boardOn)
                _demoToggle.gameObject.SetActive(false);
            if (_demoToggle.gameObject.activeSelf)
            {
                var demoRect = (RectTransform)_demoToggle.transform;
                var demoW = Mathf.Min(root.rect.width, Mathf.Max(_touch * 3f, MapManagementLayout.ControlWidth(_demoToggleLabel.text, type.Tab, _touch, 16f)));
                if (sideHead)
                    demoW = Mathf.Min(demoW, listColumn);
                if (showCats && !sideHead && demoW * 2.5f > root.rect.width)
                    demoW = root.rect.width * 0.4f;
                // Owner, 26 Dec: it ends the panel's title row over the list, so the list keeps the row it took.
                var inTitle = DemoInTitle(root.rect.width, split ? listColumn : root.rect.width, canvasPerPoint, type.Tab, out var demoLeft, out var demoFits);
                if (inTitle)
                    demoW = demoFits;
                // fb13: beside a compact detail the list's column is too narrow to share: the button takes its own row.
                var beside = showCats && !sideHead && !inTitle;
                demoRect.anchorMin = new Vector2(beside ? 1f : 0f, 1f);
                demoRect.anchorMax = demoRect.anchorMin;
                demoRect.pivot = new Vector2(beside ? 1f : 0f, 1f);
                demoRect.sizeDelta = new Vector2(demoW, _touch);
                demoRect.anchoredPosition = inTitle ? new Vector2(demoLeft, _top - _bandTop) : new Vector2(0f, -(statusH + 4f));
                _demoToggleLabel.fontSize = type.Tab;
                Dress(_demoDress, _demoToggle, canvasPerPoint);
                if (_demoToggleLabel.rectTransform.rect.width > 8f)
                    MapManagementLayout.ClipLabel(_demoToggleLabel);
                if (beside)
                    demoBesideCats = demoW + 8f;
                else if (!inTitle)
                    statusH += _touch + 8f;
            }

            _cats.gameObject.SetActive(showCats);
            var catH = showCats ? _touch : 0f;
            if (showCats)
            {
                _cats.anchorMin = new Vector2(0f, 1f);
                _cats.anchorMax = new Vector2(sideHead ? listFraction : 1f, 1f);
                _cats.pivot = new Vector2(0f, 1f);
                _cats.anchoredPosition = new Vector2(0f, -statusH - 4f);
                _cats.sizeDelta = new Vector2(sideHead ? -8f : -demoBesideCats, catH);
                // Fleet's segment: a 32 pt well, 28 pt cells 2 pt inside it; each tab takes touches on the full row.
                var segment = Mathf.Min(catH, 32f * unit);
                var well = (RectTransform)_catWell.transform;
                well.anchorMin = new Vector2(0f, 0.5f);
                well.anchorMax = new Vector2(1f, 0.5f);
                well.pivot = new Vector2(0.5f, 0.5f);
                well.anchoredPosition = Vector2.zero;
                well.sizeDelta = new Vector2(0f, segment);
                var inner = 2f * unit;
                for (var i = 0; i < 3; i++)
                {
                    var button = (RectTransform)_catButtons[i].transform;
                    button.anchorMin = new Vector2(i / 3f, 0f);
                    button.anchorMax = new Vector2((i + 1) / 3f, 1f);
                    button.offsetMin = new Vector2(i == 0 ? inner : 0f, 0f);
                    button.offsetMax = new Vector2(i == 2 ? -inner : 0f, 0f);
                    var face = (RectTransform)_catFaces[i].transform;
                    face.anchorMin = new Vector2(0f, 0.5f);
                    face.anchorMax = new Vector2(1f, 0.5f);
                    face.pivot = new Vector2(0.5f, 0.5f);
                    face.anchoredPosition = Vector2.zero;
                    face.sizeDelta = new Vector2(0f, segment - inner * 2f);
                    _catLabels[i].fontSize = type.Tab;
                    Weight(_catLabels[i], _shown.Category == (MapJobCategory)i ? FontStyle.Bold : FontStyle.Normal);
                    if (_catLabels[i].rectTransform.rect.width > 8f)
                        MapManagementLayout.ClipLabel(_catLabels[i]);
                }
            }

            _list.gameObject.SetActive(showList);
            _detail.gameObject.SetActive(showDetail);
            // fb14 (owner test): on a short viewport the panel's own × right above is the detail's only close; a second ×
            // stacked under it is gone (the corner keeps its behaviour: a one-tap job returns where it came from).
            // Owner request (21 Dec, the Fleet pattern): one close, the panel's own in the title row; the detail has no ×
            // of its own on any screen (the panel's × keeps the one-tap job's way back, MapCommandShell.ReturnFromJob).
            if (_detailClose != null)
                _detailClose.gameObject.SetActive(false);
            _back.gameObject.SetActive(stacked && showDetail);
            var topBlock = statusH + (showCats ? catH + 8f : (statusH > 0f ? 6f : 0f));
            var noticeActions = 0f;
            if (showList)
            {
                _list.anchorMin = new Vector2(0f, 0f);
                _list.anchorMax = showDetail && split ? new Vector2(listFraction, 1f) : new Vector2(1f, 1f);
                _list.offsetMin = Vector2.zero;
                _list.offsetMax = new Vector2(showDetail && split ? -8f : 0f, -topBlock);
            }

            if (showDetail)
            {
                _detail.anchorMin = split ? new Vector2(listFraction, 0f) : new Vector2(0f, 0f);
                _detail.anchorMax = Vector2.one;
                _detail.offsetMin = new Vector2(split ? detailGap : 0f, stacked ? _touch + 8f : 0f);
                _detail.offsetMax = new Vector2(0f, _inBand ? _top - _bandTop : sideHead ? -(statusOnly > 0f ? statusOnly + 6f : 0f) : -topBlock);
                // A full touch target (it was 62% of one).
                var close = _touch;
                if (_detailClose != null)
                {
                    var closeRect = (RectTransform)_detailClose.transform;
                    closeRect.anchorMin = new Vector2(1f, 1f);
                    closeRect.anchorMax = new Vector2(1f, 1f);
                    closeRect.pivot = new Vector2(1f, 1f);
                    closeRect.sizeDelta = new Vector2(close, close);
                    closeRect.anchoredPosition = Vector2.zero;
                    if (_detailCloseIcon != null)
                    {
                        var icon = (RectTransform)_detailCloseIcon.transform;
                        icon.anchorMin = new Vector2(0.5f, 0.5f);
                        icon.anchorMax = new Vector2(0.5f, 0.5f);
                        icon.pivot = new Vector2(0.5f, 0.5f);
                        icon.anchoredPosition = Vector2.zero;
                        icon.sizeDelta = new Vector2(close * 0.46f, close * 0.46f);
                    }
                }

                // The actions sit at the bottom of the detail; the text above them scrolls when it
                // does not fit, so nothing is drawn under the buttons on a short landscape screen.
                var actions = LayoutActions(type, canvasPerPoint);
                _actionsHeight = actions;
                noticeActions = actions;
                _detailScroll.anchorMin = Vector2.zero;
                _detailScroll.anchorMax = Vector2.one;
                _detailScroll.offsetMin = new Vector2(0f, actions);
                _detailScroll.offsetMax = Vector2.zero;
                var contentHeight = LayoutDetail(type, _detailClose != null && _detailClose.gameObject.activeSelf ? close + 8f : 0f) + 8f;
                var selectedId = _shown.SelectedId ?? "";
                var selectedState = DetailState(selectedId);
                var opened = selectedId != _detailLaidOutId;
                if (opened || selectedState != _detailLaidOutState)
                {
                    _scrollHold = -1f;
                    // Owner, 26 Dec: a job that is already accepted opens on the step it is at, not on its route cards;
                    // one that just left (or arrived) starts again at the top, with its arrival.
                    if (opened && string.IsNullOrEmpty(_acceptFollow) && _card != null && _card.CurrentStep > 0)
                        _acceptFollow = selectedId;
                    if (!opened && _card != null && _card.OnTheRoad)
                        _detailContent.anchoredPosition = Vector2.zero;
                }

                _detailLaidOutState = selectedState;
                var viewportHeight = FoldDetail(ref contentHeight);
                _detailNatural = contentHeight;
                if (_scrollHold >= 0f)
                    contentHeight = Mathf.Max(contentHeight, _scrollHold + viewportHeight);
                viewportHeight = FoldHeldStep(viewportHeight, ref contentHeight);
                if (_heldFold)
                    contentHeight = Mathf.Max(contentHeight, _scrollHold + viewportHeight);
                _detailContent.anchorMin = new Vector2(0f, 1f);
                _detailContent.anchorMax = new Vector2(1f, 1f);
                _detailContent.pivot = new Vector2(0.5f, 1f);
                _detailContent.sizeDelta = new Vector2(0f, contentHeight);
                if (selectedId != _detailLaidOutId)
                {
                    _detailLaidOutId = selectedId;
                    _detailContent.anchoredPosition = Vector2.zero;
                }

                var scrolls = contentHeight > viewportHeight + 1f;
                _detailScrollRect.horizontal = false;
                _detailScrollRect.vertical = scrolls;
                if (!scrolls)
                    _detailContent.anchoredPosition = Vector2.zero;
                else if (_detailContent.anchoredPosition.y > contentHeight - viewportHeight)
                    // The card got shorter under the same job (fb9: after depart the detail showed an empty strip).
                    _detailContent.anchoredPosition = new Vector2(0f, contentHeight - viewportHeight);
            }
            else
            {
                _actionsOneRow = false;
                _detailScrollRect.vertical = false;
                _detailLaidOutId = "";
                _detailLaidOutState = "";
                _scrollHold = -1f;
            }

            if (stacked)
            {
                var back = (RectTransform)_back.transform;
                back.anchorMin = new Vector2(0f, 0f);
                back.anchorMax = new Vector2(0f, 0f);
                back.pivot = new Vector2(0f, 0f);
                back.sizeDelta = new Vector2(
                    Mathf.Min(
                        Mathf.Max(_touch * 2f, MapManagementLayout.ControlWidth(_backLabel.text, _font, _touch, 12f)),
                        Mathf.Max(_touch * 2f, root.rect.width * 0.48f)),
                    _touch);
                back.anchoredPosition = Vector2.zero;
            }

            // The action labels are sized where they are fitted (LayoutActions).
            _backLabel.fontSize = type.Tab;
            if (stacked)
                Dress(_backDress, _back, canvasPerPoint);

            var cursor = 0f;
            for (var i = 0; i < _rows.Length && !_boardOn; i++)
            {
                if (_rows[i] == null || !_rows[i].gameObject.activeSelf)
                    continue;
                // Anchored first, so the row has its width when its text is fitted.
                var row = (RectTransform)_rows[i].transform;
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.sizeDelta = new Vector2(0f, row.sizeDelta.y);
                var rowH = LayoutRow(i, type);
                row.sizeDelta = new Vector2(0f, rowH);
                row.anchoredPosition = new Vector2(0f, -cursor);
                cursor += rowH + RowGapPoints * unit;
            }

            _content.sizeDelta = new Vector2(0f, cursor);
            _scroll.vertical = showList && _content.sizeDelta.y > _list.rect.height + 1f;
            _scroll.horizontal = false;
            LayoutState(stateShown && !showDetail, topBlock, unit);
            PlaceNotice(type, showDetail ? noticeActions : -1f);
            if (_boardOn)
                PlaceBoard(root, unit);
        }

        /// <summary>The board takes the whole panel, its title row included (the title and the panel's buttons keep their places).</summary>
        void PlaceBoard(RectTransform root, float unit)
        {
            var band = _bandHeight > 0f && _top > _bandTop;
            var up = band ? _top - _bandTop : 0f;
            var rect = (RectTransform)_board.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, up);
            _board.Place(
                unit,
                root.rect.width / unit,
                (root.rect.height + up) / unit,
                (band ? _bandHeight : _touch) / unit,
                band ? Mathf.Max(0f, _bandLeft - _pad) / unit : 0f,
                band ? Mathf.Max(0f, _bandRight - _pad) / unit : 0f);
        }

        /// <summary>
        /// Where the demo button goes in the panel's title row: its right end at <paramref name="column"/> (the list's
        /// column, or the panel's), clear of the title and of the expand and close buttons. False when the view stands
        /// without that row or the whole label does not fit in it.
        /// </summary>
        bool DemoInTitle(float width, float column, float canvasPerPoint, int size, out float left, out float buttonWidth)
        {
            left = 0f;
            buttonWidth = 0f;
            if (_bandLeft < 0f || _bandHeight <= 0f || _top <= _bandTop || _demoDress == null)
                return false;
            var from = _bandLeft - _pad;
            var to = Mathf.Min(column, width - (_bandRight - _pad));
            buttonWidth = Mathf.Max(_touch, _demoDress.Need(canvasPerPoint, size));
            left = to - buttonWidth;
            return left >= from;
        }

        /// <summary>The empty list was reported for this opening of the panel.</summary>
        bool _emptyTold;

        /// <summary>
        /// Fleet's state block (MapFleetView.StateBlock) in the card when there is nothing to list: a 24 pt icon, the
        /// message, and "Try again" when a read can be asked again. Built again only when what it shows changes.
        /// </summary>
        void LayoutState(bool show, float top, float unit)
        {
            if (!show)
            {
                if (_state != null)
                    _state.gameObject.SetActive(false);
                return;
            }

            if (!_emptyTold && _shown.Category == MapJobCategory.Available && (_shown.Status == MapJobsStatus.Empty || _shown.Status == MapJobsStatus.Ready))
            {
                _emptyTold = true;
                AppAnalytics.Events.JobsEmptyView(MapDispatch.TrucksOnRoad);
            }

            StateCopy(_shown, out var icon, out var tint, out var title, out var retry);
            if (PastOnly)
            {
                title = Line(OpsContent.JobsBoardNoPast);
                retry = false;
            }

            var root = (RectTransform)transform;
            var w = root.rect.width;
            var h = Mathf.Max(0f, root.rect.height - top);
            var key = icon + "|" + title + "|" + retry + "|" + Mathf.RoundToInt(w) + "x" + Mathf.RoundToInt(h) + "|" + unit.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            if (_state != null && key == _stateKey)
            {
                _state.gameObject.SetActive(true);
                PlaceState(top);
                RestoreStateText();
                return;
            }

            ReleaseState();
            _stateKey = key;
            _state = UiGlass.Card(root, "ManagementJobsState", unit, out _);
            _state.gameObject.hideFlags = HideFlags.DontSave;
            PlaceState(top);
            var wp = w / unit;
            var hp = h / unit;
            var action = retry ? Line(OpsContent.FleetRetry) : "";
            var image = UiGlass.Icon(_state, "Icon", icon, UiMetrics.IconTitle, tint, unit);
            _stateTitle = UiGlass.Label(_state, "Title", UiType.CardTitleStrong, unit);
            _stateTitle.alignment = TextAnchor.MiddleCenter;
            // As Fleet's state (MapFleetView.StateBlock): the message is one 20 pt line, never wrapped; it steps down
            // 3 points to fit its width before it would end with "…". A height picked from a measurement taken before
            // the label had its final box held two wrapped lines in a one-line box on 1920×1080.
            _stateTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            _stateTitle.verticalOverflow = VerticalWrapMode.Truncate;
            _stateTitle.text = title;
            var titleW = Mathf.Max(8f, wp - 16f);
            const float titleH = 20f;
            if (retry)
            {
                _stateRetry = UiButtons.Secondary(_state, "Retry", unit);
                var face = _stateRetry.GetComponent<UiButtonFace>();
                face.Label.text = action;
                _stateRetry.onClick.AddListener(RetryRead);
            }

            var bw = _stateRetry != null
                ? Mathf.Min(wp - 16f, Mathf.Max(150f, _stateRetry.GetComponent<UiButtonFace>().Label.preferredWidth / unit + 32f))
                : 0f;
            var total = UiMetrics.IconTitle + 10f + titleH + (_stateRetry != null ? 12f + UiMetrics.SecondaryHeight : 0f);
            if (total + 12f <= hp)
            {
                // As Fleet: centred, the icon over the message over the button.
                var y = (hp - total) * 0.5f;
                StatePut((RectTransform)image.transform, (wp - UiMetrics.IconTitle) * 0.5f, y, UiMetrics.IconTitle, UiMetrics.IconTitle, unit);
                StatePut(_stateTitle.rectTransform, 8f, y + UiMetrics.IconTitle + 10f, titleW, titleH, unit);
                if (_stateRetry != null)
                    StatePut((RectTransform)_stateRetry.transform, (wp - bw) * 0.5f, y + UiMetrics.IconTitle + 10f + titleH + 12f, bw, UiMetrics.SecondaryHeight, unit);
            }
            else
            {
                // A short card (the compact panel): one row, the icon and the message left, the button right.
                var buttonW = _stateRetry != null ? Mathf.Min(bw, wp * 0.45f) : 0f;
                var textX = 12f + UiMetrics.IconTitle + 8f;
                var textW = Mathf.Max(8f, wp - textX - (buttonW > 0f ? buttonW + 20f : 12f));
                _stateTitle.alignment = TextAnchor.MiddleLeft;
                StatePut((RectTransform)image.transform, 12f, (hp - UiMetrics.IconTitle) * 0.5f, UiMetrics.IconTitle, UiMetrics.IconTitle, unit);
                StatePut(_stateTitle.rectTransform, textX, Mathf.Max(0f, (hp - titleH) * 0.5f), textW, Mathf.Min(titleH, hp), unit);
                if (_stateRetry != null)
                    StatePut((RectTransform)_stateRetry.transform, wp - 12f - buttonW, (hp - UiMetrics.SecondaryHeight) * 0.5f, buttonW, UiMetrics.SecondaryHeight, unit);
            }

            MapTextFit.Line(_stateTitle, title, _stateTitle.fontSize, Mathf.Max(10, _stateTitle.fontSize - 3));
            _stateTitleSize = _stateTitle.fontSize;
            _stateTitleShown = _stateTitle.text;
            _stateRetrySize = _stateRetry != null ? _stateRetry.GetComponent<UiButtonFace>().Label.fontSize : 0;
        }

        /// <summary>
        /// The shell's layout pass (MapCommandShell.Place) sets every Text under it to the map's font size before the
        /// panels are placed; the state block is kept while what it shows is the same, so its fitted sizes are put
        /// back here. Without this a 15 pt message stood at the map's 30-unit font on 1920×1080, one line 35 units
        /// tall in its 20-unit box (Fleet builds its state block anew on every layout, so it never kept a stale size).
        /// </summary>
        void RestoreStateText()
        {
            if (_stateTitle != null && _stateTitleSize > 0)
            {
                _stateTitle.resizeTextForBestFit = false;
                _stateTitle.fontSize = _stateTitleSize;
                _stateTitle.text = _stateTitleShown;
            }

            if (_stateRetry != null && _stateRetrySize > 0)
            {
                var label = _stateRetry.GetComponent<UiButtonFace>().Label;
                if (label != null)
                {
                    label.resizeTextForBestFit = false;
                    label.fontSize = _stateRetrySize;
                }
            }
        }

        void PlaceState(float top)
        {
            _state.anchorMin = Vector2.zero;
            _state.anchorMax = Vector2.one;
            _state.offsetMin = Vector2.zero;
            _state.offsetMax = new Vector2(0f, -top);
        }

        static void StatePut(RectTransform rect, float x, float y, float w, float h, float unit)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * unit, -y * unit);
            rect.sizeDelta = new Vector2(w * unit, h * unit);
        }

        /// <summary>What the state block says: loading, the read failed, or no contracts (in all or in the open tab).</summary>
        static void StateCopy(MapJobsSnapshot snapshot, out string icon, out Color tint, out string title, out bool retry)
        {
            icon = UiIcons.Contracts;
            tint = MapHudPalette.InkSecondary;
            retry = true;
            switch (snapshot.Status)
            {
                case MapJobsStatus.Loading:
                    icon = UiIcons.Duration;
                    title = Line(OpsContent.JobsLoading);
                    retry = false;
                    return;
                case MapJobsStatus.Error:
                    icon = UiIcons.Offline;
                    tint = MapHudPalette.Warn;
                    title = Line(OpsContent.ReadErrorKey(MapJobsContractsRead.RateLimited, OpsContent.JobsError));
                    return;
                case MapJobsStatus.Empty:
                case MapJobsStatus.Ready:
                    title = NoneCopy(snapshot);
                    if (snapshot.Category == MapJobCategory.Available && MapJobsContractsRead.NextOffersUtc.HasValue)
                        icon = UiIcons.Duration;
                    return;
                default:
                    title = Line(OpsContent.BodyJobs);
                    return;
            }
        }

        /// <summary>
        /// Nothing to list: on the offers tab, when the backend said when the next list comes, the wait for it ("Yeni
        /// işler 7 dk sonra"); otherwise that there are no jobs, or none in this tab.
        /// </summary>
        static string NoneCopy(MapJobsSnapshot snapshot)
        {
            if (snapshot.Category == MapJobCategory.Available && !snapshot.Synthetic && MapJobsContractsRead.NextOffersUtc.HasValue)
                return MapCountdownCopy.NextJobs(ClientServerClock.Until(MapJobsContractsRead.NextOffersUtc.Value), LocaleService.CurrentCulture, Line);
            return Line(snapshot.Status == MapJobsStatus.Empty ? OpsContent.JobsEmpty : OpsContent.JobsCategoryEmpty);
        }

        /// <summary>"Try again": asks the contracts read again (a read only; commands are never retried).</summary>
        void RetryRead()
        {
            if (Jobs.Status == MapJobsStatus.Error)
                MapJobsContractsRead.TryRefresh();
            else
                MapJobsContractsRead.RequestTrustedRefresh();
            Refresh();
        }

        void ReleaseState()
        {
            if (_stateRetry != null)
                _stateRetry.onClick.RemoveAllListeners();
            _stateRetry = null;
            _stateTitle = null;
            _stateTitleSize = 0;
            _stateTitleShown = "";
            _stateRetrySize = 0;
            _stateKey = "";
            if (_state == null)
                return;
            var item = _state.gameObject;
            _state = null;
            item.SetActive(false);
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }

        /// <summary>
        /// Places the visible actions (show origin, show destination, accept) along the bottom of the
        /// detail: in one row when they fit side by side, otherwise accept above the two route
        /// buttons. Every button is one touch target high. Returns the height they take.
        /// </summary>
        float LayoutActions(JobsType type, float canvasPerPoint)
        {
            var originOn = _origin.gameObject.activeSelf;
            var destinationOn = _destination.gameObject.activeSelf;
            // The primary slot holds accept for an offer, the job card's depart once it is accepted (owner, 21 Dec),
            // or the result of a completed delivery.
            var depart = DockedDepart;
            var primary = _accept.gameObject.activeSelf
                ? _accept
                : (_result != null && _result.gameObject.activeSelf ? _result : depart);
            if (depart != null)
                _card.DepartLabel.fontSize = type.Tab;
            var acceptOn = primary != null;
            var count = (originOn ? 1 : 0) + (destinationOn ? 1 : 0) + (acceptOn ? 1 : 0);
            _originLabel.fontSize = type.Tab;
            _destinationLabel.fontSize = type.Tab;
            _acceptLabel.fontSize = type.Tab;
            if (_resultLabel != null)
                _resultLabel.fontSize = type.Tab;
            _actionsOneRow = false;
            if (count == 0)
                return 0f;

            // Inside the detail card, as Fleet's "Show on map": a margin round the buttons. On a phone the side
            // margin and the gaps are smaller, so the two "show" labels stay whole; the bottom margin is half the gap
            // a row has anyway, so the route cards keep their height.
            _actionInset = (_compact ? CompactActionInsetPoints : ActionInsetPoints) * canvasPerPoint;
            var width = Mathf.Max(1f, _detail.rect.width - _actionInset * 2f);
            var gap = (_compact ? CompactActionGapPoints : MapJobsLayout.ActionGap) * canvasPerPoint;
            var row = _touch + ActionRowGap;
            float used;
            // On a phone every row of buttons costs the route cards their height: the three share one row as long as
            // their whole labels fit, also where the detail is narrower than three equal buttons (1920×1080).
            var fitted = false;
            var fitOrigin = 0f;
            var fitDestination = 0f;
            if (_compact && acceptOn && count > 1)
                fitted = FitShowButtons(width - gap * (count - 1), originOn, destinationOn, type, canvasPerPoint, ref fitOrigin, ref fitDestination);
            if (fitted || MapJobsLayout.ActionsInOneRow(width, canvasPerPoint, count))
            {
                _actionsOneRow = count > 1;
                // Owner, 21 Dec: beside the two glass buttons the primary one is the wide one.
                var shares = count - 1 + (acceptOn && count > 1 ? AcceptShare : 1f);
                var slot = (width - gap * (count - 1)) / shares;
                var originSlot = slot;
                var destinationSlot = slot;
                if (acceptOn && count > 1)
                    FitShowButtons(width - gap * (count - 1), originOn, destinationOn, type, canvasPerPoint, ref originSlot, ref destinationSlot);
                var x = 0f;
                if (originOn)
                {
                    PlaceAction(_origin, x, 0f, originSlot);
                    x += originSlot + gap;
                }

                if (destinationOn)
                {
                    PlaceAction(_destination, x, 0f, destinationSlot);
                    x += destinationSlot + gap;
                }

                if (acceptOn)
                    PlaceAction(primary, x, 0f, width - x);
                used = row;
            }
            else
            {
                var routeOn = originOn || destinationOn;
                if (originOn && destinationOn)
                {
                    var half = (width - gap) * 0.5f;
                    PlaceAction(_origin, 0f, 0f, half);
                    PlaceAction(_destination, half + gap, 0f, half);
                }
                else if (originOn)
                {
                    PlaceAction(_origin, 0f, 0f, width);
                }
                else if (destinationOn)
                {
                    PlaceAction(_destination, 0f, 0f, width);
                }

                if (acceptOn)
                    PlaceAction(primary, 0f, routeOn ? row : 0f, width);
                used = (routeOn ? row : 0f) + (acceptOn ? row : 0f);
            }

            DressAction(_originDress, _origin, _originLabel, type.Label, canvasPerPoint);
            DressAction(_destinationDress, _destination, _destinationLabel, type.Label, canvasPerPoint);
            DressAction(_acceptDress, _accept, _acceptLabel, type.Label, canvasPerPoint);
            DressAction(_resultDress, _result, _resultLabel, type.Label, canvasPerPoint);
            if (depart != null && primary == depart)
                DressAction(_card.DepartDress, depart, _card.DepartLabel, type.Label, canvasPerPoint);
            return used;
        }

        const float ActionInsetPoints = 8f;
        const float CompactActionInsetPoints = 5f;
        const float CompactActionGapPoints = 4f;
        float ActionRowGap => _compact ? 6f : 8f;
        float _actionInset;

        void PlaceAction(Button button, float x, float y, float width)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(Mathf.Max(_touch, width), _touch);
            rect.anchoredPosition = new Vector2(x + _actionInset, y + ActionRowGap * 0.5f);
        }

        /// <summary>
        /// The two "show" buttons as wide as their icon and whole label need, so "Accept" gets the rest of the row: the
        /// same width for both when that leaves accept the wide one, else each its own; at the tab size, else at the
        /// label size (the action labels step down to it). Leaves the given equal slots when none of that fits.
        /// </summary>
        bool FitShowButtons(float room, bool originOn, bool destinationOn, JobsType type, float canvasPerPoint, ref float originSlot, ref float destinationSlot)
        {
            if (_originDress == null || _destinationDress == null)
                return false;
            for (var pass = 0; pass < 4; pass++)
            {
                var size = pass < 2 ? type.Tab : type.Label;
                var origin = originOn ? Mathf.Max(_touch, _originDress.Need(canvasPerPoint, size)) : 0f;
                var destination = destinationOn ? Mathf.Max(_touch, _destinationDress.Need(canvasPerPoint, size)) : 0f;
                var widest = Mathf.Max(origin, destination);
                if (pass % 2 == 0)
                {
                    origin = originOn ? widest : 0f;
                    destination = destinationOn ? widest : 0f;
                }

                if (room - origin - destination < widest * AcceptShare)
                    continue;
                originSlot = origin;
                destinationSlot = destination;
                return true;
            }

            // A phone's narrow detail (16:9): one row still beats two while every label, the primary one's too, is whole.
            var primaryNeed = _acceptDress != null && _accept.gameObject.activeSelf ? _acceptDress.Need(canvasPerPoint, type.Label) : _touch * 2f;
            var least = originOn ? Mathf.Max(_touch, _originDress.Need(canvasPerPoint, type.Label)) : 0f;
            var other = destinationOn ? Mathf.Max(_touch, _destinationDress.Need(canvasPerPoint, type.Label)) : 0f;
            if (!_compact || room - least - other < Mathf.Max(primaryNeed, Mathf.Max(least, other) * 0.9f))
                return false;
            originSlot = least;
            destinationSlot = other;
            return true;
        }

        /// <summary>
        /// An action's look at this layout's unit, then its label fitted on its face (<see cref="ClipAction"/>) and the
        /// icon and label centred together.
        /// </summary>
        void DressAction(UiButtonDress dress, Button button, Text label, int min, float canvasPerPoint)
        {
            if (button == null || !button.gameObject.activeSelf)
                return;
            Dress(dress, button, canvasPerPoint);
            ClipAction(label, min);
            if (dress != null)
                dress.Arrange();
        }

        /// <summary>The button's face at <paramref name="canvasPerPoint"/> and its enabled or held look.</summary>
        static void Dress(UiButtonDress dress, Button button, float canvasPerPoint)
        {
            if (dress == null || button == null)
                return;
            dress.Fit(canvasPerPoint);
            dress.Show(button.interactable);
            dress.Arrange();
        }

        /// <summary>One line: steps down to <paramref name="min"/> (the panel's label size) before it ends with "…".</summary>
        static void ClipAction(Text label, int min)
        {
            if (label != null && label.gameObject.activeInHierarchy && label.rectTransform.rect.width > 8f)
                MapTextFit.Line(label, label.text, label.fontSize, Mathf.Min(label.fontSize, min));
        }

        internal enum AcceptNotice
        {
            None = 0,
            Busy = 1,
            Success = 2,
            Error = 3
        }

        /// <summary>The accept notice now (tests read it): its kind, its copy, its rect, the time it goes (−1: stays).</summary>
        internal AcceptNotice NoticeKind => _noticeKind;
        internal string NoticeText => NoticeVisible ? _noticeText.text : string.Empty;
        internal bool NoticeVisible => _notice != null && _notice.gameObject.activeInHierarchy;
        internal RectTransform NoticeRect => _notice;
        internal float NoticeUntil => _noticeUntil;

        /// <summary>The card's own taps (a route option, depart, change): the player's next action ends a shown notice.</summary>
        void OnCardChanged()
        {
            DismissNotice();
            Refresh();
        }

        /// <summary>
        /// fb12 2: reads the watched accept's state. While it is on its way the notice says so; its answer (the backend
        /// accepted, an error, the LIVE_HOLD refusal, an unconfirmed result) is shown for <see cref="NoticeSeconds"/>.
        /// </summary>
        void WatchAccept(MapJobsSnapshot snapshot)
        {
            if (!_noticeWatching)
                return;
            var accepted = snapshot.TryGet(_noticeFor, out var item)
                && (item.ContractStatus == MapJobContractStatus.Accepted || item.ContractStatus == MapJobContractStatus.InProgress);
            if (MapDispatchDemo.Active)
            {
                var message = MapDispatch.MessageFor(_noticeFor);
                if (accepted)
                    FinishNotice(AcceptNotice.Success, OpsContent.JobsAcceptDone);
                else if (MapDispatch.Busy && message.Length > 0)
                    ShowNotice(AcceptNotice.Busy, OpsContent.JobsAcceptBusy);
                else if ((MapDispatch.Phase == MapDispatchPhase.Failed || MapDispatch.Phase == MapDispatchPhase.Uncertain) && message.Length > 0)
                    FinishNotice(AcceptNotice.Error, message);
                return;
            }

            switch (MapJobsAccept.Phase)
            {
                case MapJobsAcceptPhase.Busy:
                    ShowNotice(AcceptNotice.Busy, OpsContent.JobsAcceptBusy);
                    break;
                case MapJobsAcceptPhase.Failed:
                    FinishNotice(AcceptNotice.Error, string.IsNullOrEmpty(MapJobsAccept.MessageKey) ? OpsContent.JobsAcceptUnavailable : MapJobsAccept.MessageKey);
                    break;
                case MapJobsAcceptPhase.Uncertain:
                    FinishNotice(AcceptNotice.Error, OpsContent.JobsAcceptUncertain);
                    break;
                default:
                    if (accepted)
                        FinishNotice(AcceptNotice.Success, OpsContent.JobsAcceptDone);
                    else
                        HideNotice();
                    break;
            }
        }

        void ShowNotice(AcceptNotice kind, string key)
        {
            _noticeKind = kind;
            _noticeKey = key ?? "";
            _noticeUntil = -1f;
            if (_noticeText == null)
                return;
            _noticeText.text = Line(_noticeKey);
            _noticeText.color = kind == AcceptNotice.Success
                ? MapHudPalette.Accent
                : kind == AcceptNotice.Error ? MapDispatchCopy.ErrorColor : Ink;
        }

        void FinishNotice(AcceptNotice kind, string key)
        {
            ShowNotice(kind, key);
            _noticeWatching = false;
            _noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        void HideNotice()
        {
            _noticeKind = AcceptNotice.None;
            _noticeKey = "";
            _noticeWatching = false;
            _noticeUntil = -1f;
            if (_notice != null && _notice.gameObject.activeSelf)
                _notice.gameObject.SetActive(false);
        }

        /// <summary>The player's next action ends a shown answer; an accept still on its way keeps its notice.</summary>
        void DismissNotice()
        {
            if (_noticeKind != AcceptNotice.None && !_noticeWatching)
                HideNotice();
        }

        /// <summary>Ends a shown answer once its time is up (<paramref name="now"/>: unscaled seconds; tests pass a time).</summary>
        internal void TickNotice(float now)
        {
            if (_noticeUntil >= 0f && now >= _noticeUntil)
                HideNotice();
        }

        /// <summary>
        /// The notice right above the detail's actions (<paramref name="actions"/>: their height), as wide as the detail,
        /// so it sits next to the accept button and never on it. Without a shown detail (the accepted job left the
        /// Available tab) it sits at the bottom of the panel. Drawn over the scrolled rows; it takes no taps.
        /// </summary>
        void PlaceNotice(JobsType type, float actions)
        {
            if (_notice == null)
                return;
            var show = _noticeKind != AcceptNotice.None && !string.IsNullOrEmpty(_noticeText.text);
            if (_notice.gameObject.activeSelf != show)
                _notice.gameObject.SetActive(show);
            if (!show)
                return;
            var onDetail = actions >= 0f && _detail.gameObject.activeSelf;
            _notice.SetAsLastSibling();
            _notice.anchorMin = new Vector2(onDetail ? _detail.anchorMin.x : 0f, 0f);
            _notice.anchorMax = new Vector2(onDetail ? _detail.anchorMax.x : 1f, 0f);
            _notice.pivot = new Vector2(0.5f, 0f);
            var left = onDetail ? _detail.offsetMin.x : 0f;
            var right = onDetail ? _detail.offsetMax.x : 0f;
            var bottom = (onDetail ? _detail.offsetMin.y + actions : 0f) + 6f;
            var pad = 12f;
            _noticeText.fontSize = type.Value;
            Weight(_noticeText, FontStyle.Bold);
            _noticeText.alignment = TextAnchor.MiddleLeft;
            _noticeText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _noticeText.verticalOverflow = VerticalWrapMode.Truncate;
            var text = _noticeText.rectTransform;
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(pad, 4f);
            text.offsetMax = new Vector2(-pad, -4f);
            // Its width first, then the measure (fb12 1).
            _notice.offsetMin = new Vector2(left, bottom);
            _notice.offsetMax = new Vector2(right, bottom + _touch);
            var lines = Mathf.Min(_noticeText.preferredHeight + 2f, type.Value * 1.25f * 3f);
            var height = Mathf.Max(_touch, lines + 8f);
            _notice.offsetMax = new Vector2(right, bottom + height);
        }

        readonly struct JobsType
        {
            public readonly int Route;
            public readonly int Tab;
            public readonly int Value;
            public readonly int Label;
            public readonly int Support;
            public readonly int Reward;

            public JobsType(int route, int tab, int value, int label, int support, int reward)
            {
                Route = route;
                Tab = tab;
                Value = value;
                Label = label;
                Support = support;
                Reward = reward;
            }
        }

        /// <summary>
        /// Type sizes in canvas units: the same tokens as the Fleet panel and the city panel (owner feedback on the
        /// 2nd İ4 test: the expanded Contracts panel was too small to read on a phone). Body and buttons use the
        /// context font (<c>CanvasFont</c>), names and the reward the context title (<c>CanvasTitle</c>), labels
        /// 92% of the body. The old canvas caps (body ≤ 19, names ≤ 24) kept the text at about half the rest of
        /// the UI on 1920×1080 and 2532×1170; on a phone canvas the point sizes still set the floor (body 15 pt,
        /// labels 13 pt).
        /// </summary>
        /// <summary>
        /// The size of the job's name (and of the list's route lines) for the panel's font, title size and touch size:
        /// the management panel sets its "Jobs" title in it, so both titles of the header row read alike.
        /// </summary>
        internal static int RouteSize(float font, float title, float touch)
        {
            var cpp = MapJobsLayout.CanvasPerPoint(touch);
            return MapJobsLayout.Font(MapJobsLayout.RoutePoints, cpp, Mathf.Max(13, Mathf.RoundToInt(Mathf.Max(title, font))));
        }

        JobsType ReadType()
        {
            var cpp = MapJobsLayout.CanvasPerPoint(_touch);
            var body = MapJobsLayout.Font(MapJobsLayout.ValuePoints, cpp, Mathf.Max(12, Mathf.RoundToInt(_font)));
            var route = RouteSize(_font, _title, _touch);
            var tab = MapJobsLayout.Font(MapJobsLayout.TabPoints, cpp, Mathf.Max(12, Mathf.RoundToInt(_font)));
            var label = MapJobsLayout.Font(MapJobsLayout.LabelPoints, cpp, Mathf.Max(11, Mathf.RoundToInt(_font * 0.92f)));
            var reward = MapJobsLayout.Font(MapJobsLayout.RewardPoints, cpp, Mathf.Max(13, Mathf.RoundToInt(Mathf.Max(_title, _font))));
            return new JobsType(route, tab, body, label, label, reward);
        }

        float LayoutRow(int index, JobsType type)
        {
            var unit = MapJobsLayout.CanvasPerPoint(_touch);
            _rowTitle[index].fontSize = type.Route;
            Weight(_rowTitle[index], FontStyle.Bold);
            _rowTitle[index].color = Ink;
            _rowTitle[index].alignment = TextAnchor.UpperLeft;
            _rowTitle[index].horizontalOverflow = HorizontalWrapMode.Wrap;
            _rowTitle[index].verticalOverflow = VerticalWrapMode.Truncate;
            _rowMeta[index].fontSize = type.Support;
            Weight(_rowMeta[index], FontStyle.Normal);
            _rowMeta[index].color = InkMuted;
            _rowMeta[index].alignment = TextAnchor.UpperLeft;
            _rowMeta[index].horizontalOverflow = HorizontalWrapMode.Wrap;
            _rowMeta[index].verticalOverflow = VerticalWrapMode.Truncate;
            UiShapes.Round(_rows[index].GetComponent<Image>(), UiShapes.Fill(), UiMetrics.RadiusCard * unit);
            // The row's text starts clear of the selected row's line and ends as far from the right edge.
            var pad = Mathf.Max(8f, 7f * unit);
            var side = pad + 3f * unit;
            var pictured = _rowPicture[index] != null && !string.IsNullOrEmpty(_rowCity[index]);
            var left = pictured ? (RowPictureInset + RowPicture + RowPictureGap) * unit : pad + 4f * unit;
            var gap = 5f;
            var titleH = Mathf.Max(type.Route * 1.22f, 18f);
            var metaH = Mathf.Max(type.Support * 1.22f, 16f);
            var cold = _rowCold[index] != null && _rowCold[index].gameObject.activeSelf;
            var coldSize = Mathf.Max(14f, titleH * 0.9f);
            var coldReserve = cold && !pictured ? coldSize + 4f : 0f;

            // Owner (21 Dec, İ1): the right column, never cut: the reward on the title's line, "km · duration" on the
            // meta line, each at its measured width (at most 60% of the card); the title and the meta take the rest
            // of their own line.
            // One line each at the panel's sizes: the title may step down 3 points, and where a long pair of cities still
            // does not fit, the reward steps down with it; only then does the title end with "…".
            var full = _rowTitleFull[index] ?? _rowTitle[index].text;
            var title = _rowTitle[index];
            var rewardSize = type.Route;
            var rightReserve = 0f;
            var factsReserve = 0f;
            for (var pass = 0; pass < 2; pass++)
            {
                LayoutRowRight(index, type, rewardSize, pad, left, side, gap, titleH, metaH, out var rewardW, out var factsW);
                rightReserve = rewardW > 0f ? rewardW + 8f : 0f;
                factsReserve = factsW > 0f ? factsW + 8f : 0f;
                var bonusReserve = LayoutRowBonus(index, type, pad, side, titleH, rightReserve + coldReserve);
                PlaceRow(title.rectTransform, left, side + rightReserve + coldReserve + bonusReserve, pad, titleH);
                MapTextFit.Line(title, full, type.Route, type.Route - 3);
                if (pass > 0 || title.text == full || rewardW <= 0f)
                    break;
                // How much the smallest title misses, against what a smaller reward gives back; too much of it and both
                // stay as they are.
                var missing = MapTextFit.Width(title, full) - title.rectTransform.rect.width;
                var step = Mathf.CeilToInt((missing + 1f) / Mathf.Max(1f, rewardW) * type.Route);
                if (step > RewardSteps)
                    break;
                rewardSize -= step;
            }

            PlaceRow(_rowMeta[index].rectTransform, left, side + factsReserve, pad + titleH + gap, metaH);
            var meta = _rowMeta[index];
            var metaFull = _rowMetaFull[index] ?? meta.text;
            MapTextFit.Line(meta, metaFull, type.Support, type.Support);
            if (meta.text != metaFull)
            {
                // Beside "km · duration" a long cargo line does not fit whole: it takes a second line (a third on the
                // narrowest list in the longest language), never "…".
                var clipped = meta.text;
                meta.horizontalOverflow = HorizontalWrapMode.Wrap;
                meta.text = metaFull;
                var wrapped = Mathf.Ceil(meta.preferredHeight) + 2f;
                // Two lines a size smaller (still readable) before a third line for one word.
                var smallest = Mathf.Min(type.Support, Mathf.CeilToInt(MapJobsLayout.MinReadablePoints * unit));
                for (var size = type.Support - 1; wrapped > metaH * 2f + 2f && size >= smallest; size--)
                {
                    meta.fontSize = size;
                    wrapped = Mathf.Ceil(meta.preferredHeight) + 2f;
                }

                if (wrapped > metaH * 2f + 2f)
                {
                    meta.fontSize = type.Support;
                    wrapped = Mathf.Ceil(meta.preferredHeight) + 2f;
                }

                if (wrapped <= metaH * 3f + 2f && MapTextFit.WordsFit(meta))
                {
                    metaH = Mathf.Max(metaH, wrapped);
                    PlaceRow(meta.rectTransform, left, side + factsReserve, pad + titleH + gap, metaH);
                }
                else
                {
                    meta.horizontalOverflow = HorizontalWrapMode.Overflow;
                    meta.text = clipped;
                }
            }

            if (_rowCold[index] != null)
            {
                var icon = _rowCold[index].rectTransform;
                icon.anchorMin = new Vector2(1f, 1f);
                icon.anchorMax = new Vector2(1f, 1f);
                icon.pivot = new Vector2(1f, 1f);
                icon.sizeDelta = new Vector2(coldSize, coldSize);
                icon.anchoredPosition = new Vector2(-(side + rightReserve), -(pad + (titleH - coldSize) * 0.5f));
            }

            if (_rowMark[index] != null)
            {
                var mark = _rowMark[index].rectTransform;
                mark.anchorMin = new Vector2(0f, 0f);
                mark.anchorMax = new Vector2(0f, 1f);
                mark.pivot = new Vector2(0f, 0.5f);
                mark.sizeDelta = new Vector2(3f * unit, -12f * unit);
                mark.anchoredPosition = Vector2.zero;
                UiShapes.Round(_rowMark[index], UiShapes.Fill(), 1.5f * unit);
            }

            var rowHeight = Mathf.Max(_touch, pad + titleH + gap + metaH + pad);
            LayoutRowPicture(index, pictured, rowHeight, unit);
            LayoutRowColdPlate(index, cold && pictured, rowHeight, unit);
            return rowHeight + LayoutRowClaim(index, type, rowHeight, pictured ? RowPictureInset * unit + pad : left, pad, unit);
        }

        // Points: the row's picture as Fleet's rows have it (a rounded picture just inside the card), narrower here
        // because the row's words are longer; and the air between two rows.
        const float RowPictureInset = 5f;
        const float RowPicture = 40f;
        const float RowPictureGap = 7f;
        const float RowColdPlate = 17f;
        // How far (canvas units) the reward may step down for a long pair of cities.
        const int RewardSteps = 4;
        const float RowColdIcon = 13f;
        const float RowGapPoints = 4f;

        /// <summary>Pictures read in the frame the list opens in; the rows below the fold get theirs one a frame.</summary>
        const int RowPicturesAtOnce = 2;

        /// <summary>The city's picture at the row's left, closed in on what the city is known by, as tall as the row's two lines.</summary>
        void LayoutRowPicture(int index, bool show, float rowHeight, float unit)
        {
            var window = _rowWindow[index];
            if (window == null)
                return;
            if (window.gameObject.activeSelf != show)
                window.gameObject.SetActive(show);
            if (!show)
                return;
            UiShapes.Round(window, UiShapes.Fill(), (UiMetrics.RadiusCard - RowPictureInset * 0.5f) * unit);
            var height = rowHeight / unit - RowPictureInset * 2f;
            MapPackWidgets.Put(window.rectTransform, RowPictureInset, RowPictureInset, RowPicture, height, unit);
            FillRowPicture(index);
        }

        /// <summary>The snowflake on the picture's lower right corner, on a dark disc so any picture leaves it readable.</summary>
        void LayoutRowColdPlate(int index, bool show, float rowHeight, float unit)
        {
            var plate = _rowColdPlate[index];
            if (plate.gameObject.activeSelf != show)
                plate.gameObject.SetActive(show);
            if (!show)
                return;
            UiShapes.Round(plate, UiShapes.Fill(), RowColdPlate * 0.5f * unit);
            var x = RowPictureInset + RowPicture - RowColdPlate - 2f;
            var y = rowHeight / unit - RowPictureInset - RowColdPlate - 2f;
            MapPackWidgets.Put(plate.rectTransform, x, y, RowColdPlate, RowColdPlate, unit);
            var inner = (RowColdPlate - RowColdIcon) * 0.5f;
            var icon = _rowCold[index].rectTransform;
            icon.anchorMin = new Vector2(0f, 1f);
            icon.anchorMax = new Vector2(0f, 1f);
            icon.pivot = new Vector2(0f, 1f);
            MapPackWidgets.Put(icon, x + inner, y + inner, RowColdIcon, RowColdIcon, unit);
        }

        void FillRowPicture(int index)
        {
            var picture = _rowPicture[index];
            var texture = index < _rowPicturesOpen || !Application.isPlaying ? MapCityBanners.Get(_rowCity[index]) : null;
            picture.texture = texture;
            picture.enabled = texture != null;
            if (texture == null)
                return;
            var box = _rowWindow[index].rectTransform.sizeDelta;
            picture.uvRect = MapPackWidgets.CityPart(_rowCity[index], texture, box.y / Mathf.Max(1f, box.x));
        }

        /// <summary>The rows below the fold get their pictures one a frame, so opening the list reads only a few files.</summary>
        void OpenNextRowPicture()
        {
            if (_rowPicturesOpen >= MaxRows)
                return;
            var index = _rowPicturesOpen++;
            if (_rowWindow[index] != null && _rowWindow[index].gameObject.activeInHierarchy)
                FillRowPicture(index);
        }

        /// <summary>
        /// Akış 5: the card's "+X bonus" mark on the title's line, left of the cold icon and the reward, at the meta's
        /// size (down to the smallest readable), at most 40% of the card. Returns the room it takes (0 without one).
        /// </summary>
        float LayoutRowBonus(int index, JobsType type, float pad, float side, float titleH, float right)
        {
            var bonus = _rowBonus[index];
            if (bonus == null)
                return 0f;
            var text = _rowBonusFull[index] ?? "";
            bonus.gameObject.SetActive(text.Length > 0);
            if (text.Length == 0)
                return 0f;
            var row = (RectTransform)_rows[index].transform;
            var inner = Mathf.Max(1f, row.rect.width - pad * 2f);
            var floor = Mathf.Max(1, Mathf.RoundToInt(MapJobsLayout.MinReadablePoints * MapJobsLayout.CanvasPerPoint(_touch)));
            var width = Mathf.Min(inner * 0.4f, FitRight(bonus, text, type.Support, Mathf.Min(type.Support, floor), inner * 0.4f));
            PlaceRight(bonus.rectTransform, side + right, pad, width, titleH);
            bonus.alignment = TextAnchor.MiddleRight;
            MapTextFit.Line(bonus, text, bonus.fontSize, bonus.fontSize);
            return width + 8f;
        }

        /// <summary>
        /// The card's right column (İ1): the reward over "km · duration", right-aligned, each one line. Each steps down
        /// to the smallest readable size before it would pass 60% of the card; only then ends with "…".
        /// Gives each line's width, 0 for a line the job has no value for.
        /// </summary>
        void LayoutRowRight(int index, JobsType type, int rewardSize, float pad, float left, float side, float gap, float titleH, float metaH, out float rewardW, out float factsW)
        {
            rewardW = 0f;
            factsW = 0f;
            var reward = _rowReward[index];
            var facts = _rowFacts[index];
            if (reward == null || facts == null)
                return;
            var rewardText = _rowRewardFull[index] ?? "";
            var factsText = _rowFactsFull[index] ?? "";
            reward.gameObject.SetActive(rewardText.Length > 0);
            facts.gameObject.SetActive(factsText.Length > 0);
            if (rewardText.Length == 0 && factsText.Length == 0)
                return;

            var row = (RectTransform)_rows[index].transform;
            var inner = Mathf.Max(1f, row.rect.width - left - side);
            var cap = inner * 0.6f;
            var floor = Mathf.Max(1, Mathf.RoundToInt(MapJobsLayout.MinReadablePoints * MapJobsLayout.CanvasPerPoint(_touch)));
            rewardW = Mathf.Min(cap, FitRight(reward, rewardText, rewardSize, Mathf.Min(rewardSize, floor), cap));
            factsW = Mathf.Min(cap, FitRight(facts, factsText, type.Support, Mathf.Min(type.Support, floor), cap));
            PlaceRight(reward.rectTransform, side, pad, rewardW, titleH);
            PlaceRight(facts.rectTransform, side, pad + titleH + gap, factsW, metaH);
            MapTextFit.Line(reward, rewardText, reward.fontSize, reward.fontSize);
            MapTextFit.Line(facts, factsText, facts.fontSize, facts.fontSize);
        }

        /// <summary>The size <paramref name="text"/> fits <paramref name="cap"/> at (down to <paramref name="min"/>); returns its width.</summary>
        static float FitRight(Text label, string text, int size, int min, float cap)
        {
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.fontSize = size;
            if (text.Length == 0)
                return 0f;
            for (var s = size; s >= min; s--)
            {
                label.fontSize = s;
                var w = MapTextFit.Width(label, text) + 1f;
                if (w <= cap)
                    return w;
            }

            return cap;
        }

        static void PlaceRight(RectTransform rect, float pad, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-pad, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        float LayoutDetail(JobsType type, float closeReserve)
        {
            DockHead(_compact);
            if (_compact)
                return LayoutCompactDetail(type, closeReserve);
            ShowDetailCopy();
            var y = StackDetail(_detailName, type.Route, FontStyle.Bold, Ink, 8f, 2.6f, closeReserve);
            y = LayoutFacts(type, y + 6f);
            // The room left for the job card on the first screen: route cards taller than it draw themselves tighter.
            if (_card != null)
                _card.FitHeight = _detailScroll.rect.height - (y + 8f);
            return LayoutJobCard(type, y);
        }

        /// <summary>
        /// fb13 (owner decision, a short viewport): the head pinned above the scrolled detail holds the job's name with
        /// its reward and offer countdown on one line, then the step tabs; the scrolled part starts with the route
        /// options (the job card, truck &amp; driver, depart) and the job's facts follow them. Returns the content height.
        /// </summary>
        float LayoutCompactDetail(JobsType type, float closeReserve)
        {
            var head = _detailHead;
            head.anchorMin = new Vector2(0f, 1f);
            head.anchorMax = new Vector2(1f, 1f);
            head.pivot = new Vector2(0.5f, 1f);
            head.anchoredPosition = Vector2.zero;
            head.sizeDelta = new Vector2(0f, _touch);
            // Görev 8 (layout a): in the panel's title row the name is centred on the row, between the chip and the
            // buttons; the tabs follow under the row.
            var lineBottom = _inBand
                ? Mathf.Max(_bandHeight, LayoutHeadLine(type, Mathf.Max(0f, (_bandHeight - type.Route * 1.2f) * 0.5f), _bandNameRight - 10f, _bandNameLeft))
                : LayoutHeadLine(type, HeadLineTop, closeReserve, Side);
            var stepsTop = lineBottom + (_inBand ? 2f : 4f);
            var stepsInset = _detailClose != null && _detailClose.gameObject.activeSelf && stepsTop < _touch + 4f ? _touch + 6f : 0f;
            FitOfferOnSteps(type, stepsInset);
            ShowDetailCopy();
            float y;
            // Görev 8 (layout a): under the title row the card starts 4 units higher, so three route columns fit 844×390.
            if (_card != null)
                _card.FitHeight = -1f;
            if (_card != null && _card.Visible)
            {
                // The room the route cards have between the head and the actions: cards taller than it draw
                // themselves tighter before the detail has to scroll.
                var cardY = _inBand ? -4f : 0f;
                var expectedHead = _card.StepsShown
                    ? lineBottom + (_inBand ? 2f : 4f) + MapDispatchCard.StepsRowHeight(_touch) + 2f
                    : lineBottom + 6f;
                if (_detailClose != null && _detailClose.gameObject.activeSelf)
                    expectedHead = Mathf.Max(expectedHead, _touch + 4f);
                _card.FitHeight = _detail.rect.height - _actionsHeight - expectedHead - (cardY + 8f);
                y = LayoutFacts(type, LayoutJobCard(type, cardY) + 8f);
            }
            else
            {
                y = LayoutJobCard(type, LayoutFacts(type, 8f));
            }

            // The tabs under the line; their height is known once the card laid out its head.
            var headHeight = lineBottom + 6f;
            if (_card != null && _card.StepsShown)
            {
                var stepsY = stepsTop;
                var inset = stepsInset;
                var unit = MapJobsLayout.CanvasPerPoint(_touch);
                _card.PlaceSteps(stepsY, false, inset + (_offerOnSteps ? _offerWidth + 8f * unit : 0f));
                headHeight = stepsY + _card.StepsHeight + 2f;
                if (_offerOnSteps)
                {
                    var offer = _detailOffer.rectTransform;
                    offer.anchorMin = new Vector2(1f, 1f);
                    offer.anchorMax = new Vector2(1f, 1f);
                    offer.pivot = new Vector2(1f, 1f);
                    offer.sizeDelta = new Vector2(_offerWidth, _card.StepsHeight);
                    offer.anchoredPosition = new Vector2(-(inset + 4f * unit), -stepsY);
                }
            }

            // Nothing scrolls under the close button.
            if (_detailClose != null && _detailClose.gameObject.activeSelf)
                headHeight = Mathf.Max(headHeight, _touch + 4f);
            head.sizeDelta = new Vector2(0f, headHeight);
            _detailScroll.offsetMax = new Vector2(0f, -headHeight);
            LayoutHeadPicture(headHeight);
            return y;
        }

        // The head's picture: the least and the most share of the detail's width it takes from the right, how far it
        // reaches under the end of the job's name and under the head (points), and how much of it shows through (less
        // where the offer's countdown stands on it, or the road's own picture follows right under it).
        const float HeadPictureLeast = 0.30f;
        const float HeadPictureMost = 0.62f;
        const float HeadPictureLap = 10f;
        const float HeadPictureUnder = 10f;
        const float HeadPictureAlpha = 0.85f;
        const float HeadPictureQuiet = 0.40f;
        static readonly Color ColdPlate = new Color(0.03f, 0.07f, 0.13f, 0.86f);

        /// <summary>
        /// Owner, 26 Dec: the city the job goes to, painted, in the head's right end. It starts where the job's name and
        /// reward end, so no words stand on it, and melts into the card on its left and under the step tabs.
        /// </summary>
        void LayoutHeadPicture(float headHeight)
        {
            var texture = MapCityBanners.Get(_headCity);
            var show = _compact && texture != null;
            if (_headWindow.gameObject.activeSelf != show)
                _headWindow.gameObject.SetActive(show);
            if (!show)
                return;
            var unit = MapJobsLayout.CanvasPerPoint(_touch);
            var full = _detail.rect.width;
            var last = _detailHeadTail.gameObject.activeSelf ? _detailHeadTail.rectTransform : _detailName.rectTransform;
            var wordsEnd = last.anchoredPosition.x + last.rect.width;
            var width = Mathf.Clamp(full - wordsEnd + HeadPictureLap * unit, full * HeadPictureLeast, full * HeadPictureMost);
            var quiet = _offerOnSteps || (_card != null && _card.OnTheRoad);
            _headPicture.color = new Color(1f, 1f, 1f, quiet ? HeadPictureQuiet : HeadPictureAlpha);
            var height = headHeight + HeadPictureUnder * unit;
            var rect = _headPicture.rectTransform;
            rect.anchorMin = Vector2.one;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
            _headPicture.texture = texture;
            _headPicture.uvRect = MapCityBanners.Crop(texture.width, texture.height, width, height);
        }

        /// <summary>
        /// Decides whether the offer countdown goes to the step row's right end: the head's line did not take it, the
        /// strip shows, and the whole strip and the whole countdown fit the row side by side.
        /// </summary>
        void FitOfferOnSteps(JobsType type, float rightInset)
        {
            _offerOnSteps = false;
            if (_detailOffer == null)
                return;
            var text = _headCountdown ?? "";
            if (_card != null && _card.StepsShown && !_headShowsCountdown && text.Length > 0)
            {
                var unit = MapJobsLayout.CanvasPerPoint(_touch);
                _detailOffer.text = text;
                Weight(_detailOffer, FontStyle.Bold);
                _detailOffer.color = InkSecondary;
                _detailOffer.alignment = TextAnchor.MiddleRight;
                _detailOffer.horizontalOverflow = HorizontalWrapMode.Overflow;
                _detailOffer.verticalOverflow = VerticalWrapMode.Overflow;
                // At the label size, stepping down to the smallest readable one, then with closer step pills, before it
                // leaves the row.
                var least = Mathf.Min(type.Label, Mathf.CeilToInt(MapJobsLayout.MinReadablePoints * unit));
                for (var close = 0; close < 2 && !_offerOnSteps; close++)
                {
                    _card.SetCloseSteps(close == 1);
                    var room = _detailHead.rect.width - rightInset - 4f * unit - _card.StepsNaturalWidth(type.Support, _touch) - 8f * unit;
                    for (var size = type.Label; size >= least && !_offerOnSteps; size--)
                    {
                        _detailOffer.fontSize = size;
                        _offerWidth = Mathf.Ceil(MapTextFit.Width(_detailOffer, text)) + 1f;
                        _offerOnSteps = _offerWidth <= room;
                    }
                }

                if (!_offerOnSteps)
                    _card.SetCloseSteps(false);
            }

            if (_detailOffer.gameObject.activeSelf != _offerOnSteps)
                _detailOffer.gameObject.SetActive(_offerOnSteps);
        }

        const float HeadLineTop = 6f;

        /// <summary>
        /// fb13: the compact head's line, "Ankara → Manisa · 602 km · 5.196 LGC · 14 dk". The name keeps priority: it is
        /// always at the name's size and never cut. The tail after it takes the compact form that fits: reward and
        /// countdown at the name's size, then at the value size, then at the label size (13 pt); then the reward alone
        /// at those sizes (the countdown goes back to its line in the facts); then nothing (the reward goes back to its
        /// rows). A name too long even alone wraps (the head grows). Returns the line's bottom.
        /// </summary>
        float LayoutHeadLine(JobsType type, float top, float closeReserve, float left = 10f)
        {
            var name = _detailName;
            var tail = _detailHeadTail;
            Weight(name, FontStyle.Bold);
            name.color = Ink;
            name.alignment = TextAnchor.UpperLeft;
            name.verticalOverflow = VerticalWrapMode.Truncate;
            name.fontSize = type.Route;
            // Owner, 21 Dec: the reward amount is amber; the separators and the offer countdown keep the secondary ink.
            Weight(tail, FontStyle.Bold);
            tail.color = MapHudPalette.Amber;
            tail.alignment = TextAnchor.UpperLeft;
            tail.horizontalOverflow = HorizontalWrapMode.Overflow;
            tail.verticalOverflow = VerticalWrapMode.Truncate;
            var title = name.text ?? "";
            name.gameObject.SetActive(title.Length > 0);
            _headShowsReward = false;
            _headShowsCountdown = false;
            tail.text = "";
            tail.gameObject.SetActive(false);
            if (title.Length == 0)
                return top;
            PlaceRow(name.rectTransform, left, 10f + closeReserve, top, type.Route * 1.2f);
            var width = name.rectTransform.rect.width;
            var nameWidth = Mathf.Ceil(MapTextFit.Width(name, title)) + 1f;
            if (nameWidth > width + 0.01f)
            {
                // Even the name alone does not fit on one line: it wraps at its own size, never "…".
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                var wrapped = Mathf.Max(type.Route * 1.2f, name.preferredHeight + 2f);
                PlaceRow(name.rectTransform, left, 10f + closeReserve, top, wrapped);
                return top + wrapped;
            }

            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            var lineHeight = Mathf.Max(type.Route * 1.2f, name.preferredHeight + 2f);
            PlaceAt(name.rectTransform, left, top, nameWidth, lineHeight);
            var reward = _headReward ?? "";
            var countdown = _headCountdown ?? "";
            for (var pass = 0; pass < 2; pass++)
            {
                var withReward = reward.Length > 0;
                var withCountdown = pass == 0 && countdown.Length > 0;
                // The second pass drops the countdown; without one it would try the same tail again.
                if (pass == 1 && (countdown.Length == 0 || reward.Length == 0))
                    break;
                var tailText = HeadTail(withReward ? reward : "", withCountdown ? countdown : "");
                if (tailText.Length == 0)
                    break;
                for (var step = 0; step < 3; step++)
                {
                    tail.fontSize = step == 0 ? type.Route : step == 1 ? type.Value : type.Label;
                    var tailWidth = Mathf.Ceil(MapTextFit.Width(tail, tailText)) + 1f;
                    if (nameWidth + tailWidth > width + 0.01f)
                        continue;
                    _headShowsReward = withReward;
                    _headShowsCountdown = withCountdown;
                    tail.text = tailText;
                    tail.gameObject.SetActive(true);
                    if (_headTailSplit != null)
                    {
                        var from = withReward ? MapTextFit.Width(tail, HeadSeparator) : 0f;
                        var to = withReward ? MapTextFit.Width(tail, HeadSeparator + reward) : 0f;
                        _headTailSplit.Set(from, to, InkSecondary);
                    }

                    // As tall as its own text and level with the name's bottom, so a smaller tail shares its baseline.
                    var tailHeight = Mathf.Min(lineHeight, Mathf.Max(tail.fontSize * 1.2f, tail.preferredHeight + 2f));
                    PlaceAt(tail.rectTransform, left + nameWidth, top + lineHeight - tailHeight, tailWidth, tailHeight);
                    return top + lineHeight;
                }
            }

            return top + lineHeight;
        }

        /// <summary>" · 5.196 LGC · 14 dk", " · 5.196 LGC", " · 14 dk" or "" (the separator the title already uses).</summary>
        static string HeadTail(string reward, string countdown)
        {
            var text = "";
            if (reward.Length > 0)
                text += HeadSeparator + reward;
            if (countdown.Length > 0)
                text += HeadSeparator + countdown;
            return text;
        }

        internal const string HeadSeparator = " · ";

        /// <summary>
        /// fb13: moves the job's name and the step tabs into the compact head, or back into the scrolled detail (the
        /// name first, the tabs over the viewport as owner decision fb6 1 pins them).
        /// </summary>
        void DockHead(bool compact)
        {
            if (_detailHead == null)
                return;
            if (_detailHead.gameObject.activeSelf != compact)
                _detailHead.gameObject.SetActive(compact);
            var nameHost = compact ? _detailHead : _detailContent;
            if (_detailName.transform.parent != nameHost)
            {
                _detailName.transform.SetParent(nameHost, false);
                if (!compact)
                    _detailName.transform.SetSiblingIndex(0);
            }

            if (_card != null)
            {
                _card.StepsInHead = compact;
                _card.DockSteps(compact ? _detailHead : _detailSteps);
            }

            if (compact)
                return;
            _headShowsReward = false;
            _headShowsCountdown = false;
            _offerOnSteps = false;
            if (_detailOffer != null)
                _detailOffer.gameObject.SetActive(false);
            SetText(_detailHeadTail, "");
            _detailHeadTail.gameObject.SetActive(false);
            _detailName.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detailScroll.offsetMax = Vector2.zero;
        }

        /// <summary>The reward rows and the facts line, without what the compact head's line already carries.</summary>
        void ShowDetailCopy()
        {
            SetText(_detailRewardLabel, _headShowsReward ? "" : _rewardLabelCopy);
            SetText(_detailRewardValue, _headShowsReward ? "" : _rewardValueCopy);
            // The step row's short countdown ("Teklif 14 dk") does not replace the facts line's own.
            SetText(_detailBody, _headShowsCountdown ? _bodyNoOfferCopy : _bodyCopy);
        }

        static void PlaceAt(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>The detail's side margin in canvas units: 8 pt in the compact detail, so nothing sits on the card's edge.</summary>
        float Side => _compact ? MapDispatchCard.CompactSidePoints * MapJobsLayout.CanvasPerPoint(_touch) : 10f;

        /// <summary>The job's facts from <paramref name="y"/>: status, cargo, cold, reward and the facts line.</summary>
        float LayoutFacts(JobsType type, float y)
        {
            // Akış 5: the new-city bonus first, right under the head, so the first frame shows it.
            var bonusEnd = StackDetail(_detailBonus, type.Label, FontStyle.Bold, MapHudPalette.Amber, y, 2.5f, 0f);
            if (bonusEnd > y)
                y = bonusEnd + 6f;
            y = StackDetail(_detailStatus, type.Value, FontStyle.Bold, Ink, y, 1.5f, 0f);
            y = LayoutCargo(type, y + 8f);
            var coldTop = y + 4f;
            y = StackDetail(_detailCold, type.Value, FontStyle.Bold, ColdInk, coldTop, 1.35f, 0f);
            if (_detailColdIcon != null)
            {
                var showIcon = _detailCold != null && _detailCold.gameObject.activeSelf && _detailColdIcon.sprite != null;
                _detailColdIcon.gameObject.SetActive(showIcon);
                if (showIcon)
                {
                    // The icon leads the line; the label moves right by the icon's width.
                    var size = Mathf.Max(14f, type.Value * 1.1f);
                    var icon = _detailColdIcon.rectTransform;
                    icon.anchorMin = new Vector2(0f, 1f);
                    icon.anchorMax = new Vector2(0f, 1f);
                    icon.pivot = new Vector2(0f, 1f);
                    icon.sizeDelta = new Vector2(size, size);
                    icon.anchoredPosition = new Vector2(Side, -(coldTop + Mathf.Max(0f, (y - coldTop - size) * 0.5f)));
                    PlaceTop(_detailCold.rectTransform, Side + size + 6f, coldTop, y - coldTop);
                }
            }
            y = StackDetail(_detailRewardLabel, type.Label, FontStyle.Normal, InkMuted, y + 8f, 1.35f, 0f);
            y = StackDetail(_detailRewardValue, type.Reward, FontStyle.Bold, MapHudPalette.Accent, y + 2f, 1.5f, 0f);
            if (_detailBody != null)
            {
                _detailBody.fontSize = type.Support;
                Weight(_detailBody, FontStyle.Normal);
                _detailBody.color = InkMuted;
                _detailBody.alignment = TextAnchor.UpperLeft;
                _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
                _detailBody.verticalOverflow = VerticalWrapMode.Truncate;
                // fb12 1: placed (its width) before it is measured, as StackDetail.
                PlaceTop(_detailBody.rectTransform, Side, y + 8f, type.Support * 1.2f);
                var extra = string.IsNullOrEmpty(_detailBody.text) ? 0f : Mathf.Min(_detailBody.preferredHeight + 4f, type.Support * 6f);
                PlaceTop(_detailBody.rectTransform, Side, y + 8f, Mathf.Max(extra, 0f));
                _detailBody.gameObject.SetActive(extra > 0f);
                if (extra > 0f)
                    y += 8f + extra;
            }

            return y;
        }

        /// <summary>
        /// "Cargo" and what it is. On a phone's delivery under way, where the arrival and the route change stand above it,
        /// the two share one line, so the row ends above the buttons; everywhere else the name stands over the value.
        /// </summary>
        float LayoutCargo(JobsType type, float y)
        {
            var top = y;
            y = StackDetail(_detailCargoLabel, type.Label, FontStyle.Normal, InkMuted, top, 1.35f, 0f);
            if (_compact && _underWay && _detailCargoLabel != null && _detailCargoLabel.gameObject.activeSelf && _detailCargoValue != null)
            {
                var left = Side + _detailCargoLabel.preferredWidth + type.Label * 0.8f;
                StackDetail(_detailCargoValue, type.Value, FontStyle.Normal, Ink, top, WholeText, 0f);
                var room = _detailContent.rect.width - left - Side;
                if (_detailCargoValue.gameObject.activeSelf && _detailCargoValue.preferredWidth + 2f <= room)
                {
                    var height = type.Value * 1.35f;
                    PlaceAt(_detailCargoLabel.rectTransform, Side, top, left - Side, height);
                    PlaceAt(_detailCargoValue.rectTransform, left, top, room, height);
                    _detailCargoLabel.alignment = TextAnchor.MiddleLeft;
                    _detailCargoValue.alignment = TextAnchor.MiddleLeft;
                    return top + height;
                }
            }

            // fb12 follow-up (owner rule fb8-4, no row is cut): the cargo line ("Frisches Obst und Gemüse · 14,5 t")
            // grows to its wrapped text instead of a 1.7-line cap that truncated its second line.
            return StackDetail(_detailCargoValue, type.Value, FontStyle.Normal, Ink, y + 2f, WholeText, 0f);
        }

        /// <summary>
        /// The job card from <paramref name="y"/> + 8 (route, truck &amp; driver, depart), or truck &amp; driver alone
        /// without a card. Returns the content y under it.
        /// </summary>
        float LayoutJobCard(JobsType type, float y)
        {
            // Owner feedback on İ4: the route section sits above truck & driver; depart and the delivery rows
            // follow them. The card is one rect; its head and tail leave the equipment block between them.
            if (_card == null || !_card.Visible)
            {
                _routeBottom = -1f;
                _equipTop = _equip != null && _equip.gameObject.activeSelf ? y + 8f : -1f;
                return LayoutEquipment(type, y + 8f);
            }

            var cardTop = y + 8f;
            _cardTop = cardTop;
            var card = (RectTransform)_card.transform;
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, -cardTop);
            card.sizeDelta = new Vector2(0f, card.sizeDelta.y);
            var width = Mathf.Max(1f, _detailContent.rect.width);
            var head = _card.LayoutHead(width, type.Route, type.Value, type.Support, type.Tab, _touch);
            _routeBottom = cardTop + head;
            _equipTop = _equip != null && _equip.gameObject.activeSelf ? _routeBottom + 8f : -1f;
            y = _equipTop >= 0f ? LayoutEquipment(type, _equipTop) : _routeBottom;
            return cardTop + _card.LayoutTail(y - cardTop, type.Value, type.Support, type.Tab, _touch);
        }

        /// <summary>
        /// A step tab of the job card (owner feedback 2). Route: scrolls to the route options. Truck &amp; driver:
        /// scrolls to the truck/driver picker when the contract is accepted, else says it opens after accepting.
        /// Depart: scrolls to the depart step (the truck &amp; driver summary and the depart button) when it is shown,
        /// else says what is missing. Nothing is sent.
        /// </summary>
        internal void OnStepTapped(int step)
        {
            DismissNotice();
            var snapshot = Jobs;
            if (!snapshot.TryGet(snapshot.SelectedId, out var item))
                return;
            var contractId = item.ContractId ?? "";
            var accepted = item.ContractStatus == MapJobContractStatus.Accepted;
            switch (step)
            {
                case 0:
                    ScrollDetailTo(_cardTop);
                    break;
                case 1:
                    if (_equip != null && _equip.gameObject.activeSelf && _equipTop >= 0f)
                        ScrollDetailTo(EquipmentScrollTop());
                    else
                        MapDispatch.ShowHint(contractId, accepted ? MapDispatch.NeedEquipmentKey(item) : OpsContent.RouteStepAssignLocked);
                    break;
                case 2:
                    if (!accepted || _card == null || !_card.DepartVisible || _cardTop < 0f)
                    {
                        MapDispatch.ShowHint(contractId, OpsContent.RouteStepDepartLocked);
                        break;
                    }

                    ScrollDetailTo(_cardTop + _card.DepartSectionTop);
                    if (!MapDispatch.EquipmentReady(item))
                        MapDispatch.ShowHint(contractId, MapDispatch.NeedEquipmentKey(item));
                    break;
            }

            Refresh();
        }

        /// <summary>
        /// Where the truck &amp; driver step scrolls to: its heading, or on a phone its first row when that is what
        /// brings the whole summary row with "Change" into view above the buttons.
        /// </summary>
        float EquipmentScrollTop()
        {
            if (!_compact || _card == null || !_card.CrewVisible || _equipKind.Length == 0 || _equipKind[0] == null)
                return _equipTop;
            var viewport = ((RectTransform)_detailContent.parent).rect.height;
            var row = (RectTransform)_equipKind[0].transform.parent;
            var rowTop = _equipTop - row.anchoredPosition.y + 6f;
            var crew = _card.CrewRect;
            var crewBottom = _cardTop - crew.anchoredPosition.y + crew.rect.height;
            return crewBottom > _equipTop - 8f + viewport && crewBottom <= rowTop - 8f + viewport ? rowTop : _equipTop;
        }

        /// <summary>
        /// On a phone a step tab can stop where the viewport's bottom edge cuts a row (the summary's "Change" under the
        /// action buttons): that row and what follows it start below the edge, as <see cref="FoldDetail"/> does at scroll
        /// 0; where a block spans the edge the viewport ends above the row until the player scrolls on
        /// (<see cref="PinSteps"/>).
        /// </summary>
        float FoldHeldStep(float viewportHeight, ref float contentHeight)
        {
            _heldFold = false;
            if (!_compact || _scrollHold <= 0f || Mathf.Abs(_detailContent.anchoredPosition.y - _scrollHold) > 1f)
                return viewportHeight;
            // FoldDetail shortened the viewport for the rows at scroll 0; the step shows other rows, so it starts again
            // from the full height down to the action buttons (owner, 23 Dec: "On the road" was cut over an empty strip).
            var viewport = (RectTransform)_detailContent.parent;
            viewport.offsetMin = Vector2.zero;
            viewportHeight = _detailScroll.rect.height;
            _heldFold = true;
            var edge = RowEdgeAtOrAbove(_scrollHold + viewportHeight) - _scrollHold;
            if (edge < viewportHeight * 0.5f || edge >= viewportHeight - 0.5f)
                return viewportHeight;
            var shift = viewportHeight - edge;
            if (TryMoveDetailBelow(_scrollHold + edge, shift))
            {
                contentHeight += shift;
                return viewportHeight;
            }

            viewport.offsetMin = new Vector2(0f, shift);
            return edge;
        }

        /// <summary>
        /// Scrolls the detail so canvas y <paramref name="top"/> (from the content's top) is at the viewport's top.
        /// Owner feedback fb8 4: the scroll used to be clamped to the content's own room, so on a tall screen the
        /// detail stopped part-way and its top edge cut a row (the reward) in half. The target is a section start,
        /// so the content now grows at the bottom until the target fits at the top; no row is cut there.
        /// </summary>
        void ScrollDetailTo(float top)
        {
            if (_detailContent == null || _detailScroll == null || top < 0f)
                return;
            if (_detailScrollRect != null)
                _detailScrollRect.StopMovement();
            // Below the step tabs' own place the tabs are pinned over the viewport's top: keep the target under them.
            // When moving up by the tabs' height would bring them back to their own place (not pinned), stop at that
            // place instead: the tabs then lead the viewport and the row above them stays whole.
            var steps = StepsContentTop();
            var target = top - 8f;
            if (steps >= 0f && target > steps + 0.5f)
            {
                var under = target - _card.StepsHeight;
                target = under > steps + 0.5f ? under : steps;
            }

            target = Mathf.Max(0f, target);
            var viewport = ((RectTransform)_detailContent.parent).rect.height;
            // fb9: when the whole detail fits, every section is already in view; growing it here only pushed the
            // title and reward out of sight (a step tab on a short offer scrolled 152 into empty space).
            if (_detailNatural <= viewport + 1f)
                target = 0f;
            if (target + viewport > _detailContent.sizeDelta.y)
                _detailContent.sizeDelta = new Vector2(_detailContent.sizeDelta.x, target + viewport);
            _scrollHold = target;
            if (_detailScrollRect != null && !_detailScrollRect.vertical && target > 0f)
                _detailScrollRect.vertical = true;
            _detailContent.anchoredPosition = new Vector2(0f, target);
            PinSteps();
        }

        /// <summary>
        /// Owner feedback fb8 4: at 844×390 the detail's bottom edge cut the Reward row in half. When the detail
        /// scrolls, no row is cut by the viewport's bottom edge at scroll 0 (the rows below are reached by
        /// scrolling). Rows are the detail's text lines and its buttons (route options, depart, change, select).
        /// fb10: the fold used to shorten the viewport to the cut row's top (220 → 191 units at 844×390), which left
        /// no room for a 147-unit route option under the 69-unit pinned step tabs (owner decision fb6 1). The
        /// viewport now keeps its full height and the cut row, with everything below it, moves down to start at the
        /// fold; the empty strip that sat above the action buttons is now the same strip inside the content. When a
        /// block (the job card, the truck &amp; driver picker) spans the fold, the viewport is shortened as before.
        /// Updates <paramref name="contentHeight"/> and returns the viewport height.
        /// </summary>
        float FoldDetail(ref float contentHeight)
        {
            var viewport = (RectTransform)_detailContent.parent;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            var full = _detailScroll.rect.height;
            if (contentHeight <= full + 1f)
                return full;
            var edge = RowEdgeAtOrAbove(full);
            // A single row taller than half the detail keeps the full height; it is read by scrolling.
            if (edge < full * 0.5f || edge >= full - 0.5f)
                return full;
            var shift = full - edge;
            if (TryMoveDetailBelow(edge, shift))
            {
                contentHeight += shift;
                return full;
            }

            viewport.offsetMin = new Vector2(0f, full - edge);
            return edge;
        }

        /// <summary>
        /// Moves every block of the detail that starts at or below content y <paramref name="edge"/> down by
        /// <paramref name="shift"/>, with the section marks the step tabs scroll to. Moves nothing and returns false
        /// when a block starts above the edge and ends below it (its rows cannot be moved apart).
        /// </summary>
        bool TryMoveDetailBelow(float edge, float shift)
        {
            var count = _detailContent.childCount;
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < count; i++)
                {
                    var child = _detailContent.GetChild(i) as RectTransform;
                    if (child == null || !child.gameObject.activeSelf)
                        continue;
                    child.GetWorldCorners(_rowCorners);
                    var upper = _detailContent.InverseTransformPoint(_rowCorners[1]).y;
                    var lower = _detailContent.InverseTransformPoint(_rowCorners[0]).y;
                    var top = -Mathf.Max(upper, lower);
                    var bottom = -Mathf.Min(upper, lower);
                    var below = top >= edge - 0.5f;
                    if (pass == 0)
                    {
                        var topAnchored = child.anchorMin.y > 0.999f && child.anchorMax.y > 0.999f;
                        if (below ? !topAnchored : bottom > edge + 0.5f)
                            return false;
                    }
                    else if (below)
                    {
                        child.anchoredPosition -= new Vector2(0f, shift);
                    }
                }
            }

            var cardMoved = _card != null && _card.Visible && _cardTop >= edge - 0.5f;
            if (cardMoved)
            {
                _cardTop += shift;
                if (_routeBottom >= 0f)
                    _routeBottom += shift;
            }

            if (_equip != null && _equip.gameObject.activeSelf && _equipTop >= edge - 0.5f)
                _equipTop += shift;
            return true;
        }

        /// <summary>The lowest content y at or above <paramref name="edge"/> that no detail row crosses.</summary>
        float RowEdgeAtOrAbove(float edge)
        {
            _detailContent.GetComponentsInChildren(false, _rowGraphics);
            var moved = true;
            while (moved)
            {
                moved = false;
                for (var i = 0; i < _rowGraphics.Count; i++)
                {
                    if (!TryRowBand(_rowGraphics[i], out var top, out var bottom))
                        continue;
                    if (top < edge - 0.5f && bottom > edge + 0.5f)
                    {
                        edge = top;
                        moved = true;
                    }
                }
            }

            _rowGraphics.Clear();
            return edge;
        }

        /// <summary>Top and bottom of a detail row from the content's top (canvas units, downward).</summary>
        bool TryRowBand(Graphic graphic, out float top, out float bottom)
        {
            top = 0f;
            bottom = 0f;
            if (graphic == null || !graphic.isActiveAndEnabled)
                return false;
            var text = graphic as Text;
            if (text != null ? string.IsNullOrEmpty(text.text) : graphic.GetComponent<Selectable>() == null)
                return false;
            graphic.rectTransform.GetWorldCorners(_rowCorners);
            var upper = _detailContent.InverseTransformPoint(_rowCorners[1]).y;
            var lower = _detailContent.InverseTransformPoint(_rowCorners[0]).y;
            top = -Mathf.Max(upper, lower);
            bottom = -Mathf.Min(upper, lower);
            return bottom - top > 0.5f;
        }

        /// <summary>Content y of the step tabs' row in the detail, or −1 when the card shows no tabs.</summary>
        float StepsContentTop()
        {
            if (_card == null || !_card.StepsShown || _cardTop < 0f || _card.StepsTop < 0f)
                return -1f;
            return _cardTop + _card.StepsTop;
        }

        /// <summary>
        /// Owner decision (fb6 1): the job card's step tabs stay at the top of the detail while it scrolls and are
        /// always tappable. The row sits at its own place in the card until the detail scrolls past it; from there it
        /// is pinned at the viewport's top with a backdrop, drawn after the scrolled content so it takes the taps.
        /// </summary>
        void PinSteps()
        {
            if (_card == null || _detailSteps == null || _detailContent == null)
                return;
            // fb13: in the compact head the tabs are placed by the layout and never move with the scroll.
            if (_compact)
            {
                if (_heldFold && Mathf.Abs(_detailContent.anchoredPosition.y - _scrollHold) > 1f)
                {
                    _heldFold = false;
                    ((RectTransform)_detailContent.parent).offsetMin = Vector2.zero;
                }

                PinTitles(0f);
                return;
            }

            var steps = StepsContentTop();
            if (steps < 0f)
            {
                PinTitles(0f);
                return;
            }

            var scrolled = _detailContent.anchoredPosition.y;
            var y = Mathf.Max(0f, steps - scrolled);
            // fb9: the detail's close button sits in the viewport's top right corner; a row in its band stops short of it.
            var inset = _detailClose != null && _detailClose.gameObject.activeSelf && y < _touch + 4f ? _touch + 6f : 0f;
            var pinned = scrolled > steps + 0.5f;
            _card.PlaceSteps(y, pinned, inset);
            PinTitles(pinned ? _card.StepsHeight : 0f);
        }

        /// <summary>
        /// Owner, 21 Dec: scrolled past the route cards' titles (two tall cards on a short screen), a copy of the titles
        /// stays at the viewport's top, <paramref name="topInset"/> under it (the pinned step row).
        /// </summary>
        void PinTitles(float topInset)
        {
            var visible = _cardTop >= 0f && _card.Visible && _detail.gameObject.activeInHierarchy;
            _card.PlacePinnedTitles(visible ? _detailContent.anchoredPosition.y + topInset - _cardTop : -1f, topInset);
        }

        void OnDetailScrolled(Vector2 _)
        {
            PinSteps();
        }

        /// <summary>The detail's scroll viewport and scroll rect (tests read them).</summary>
        internal RectTransform DetailViewport => _detailContent != null ? (RectTransform)_detailContent.parent : null;
        internal RectTransform DetailContent => _detailContent;
        internal ScrollRect DetailScrollRect => _detailScrollRect;

        /// <summary>Content y of the step tabs' own place, −1 without tabs (tests read it).</summary>
        internal float DetailStepsTop => StepsContentTop();

        /// <summary>Step row y from the detail viewport's top (tests read it).</summary>
        internal float StepsViewportY => _card != null && _card.StepsRow != null ? -_card.StepsRow.anchoredPosition.y : -1f;

        /// <summary>Content y the detail is scrolled to (tests read it).</summary>
        internal float DetailScrollY => _detailContent != null ? _detailContent.anchoredPosition.y : 0f;

        /// <summary>Top-down canvas y of the route section's bottom and of the equipment block's top (−1: not shown).</summary>
        internal float RouteSectionBottom => _card != null && _card.Visible ? _routeBottom : -1f;
        internal float EquipmentTop => _equipTop;

        /// <summary>Top-down canvas y of the depart step (truck &amp; driver summary, else depart button); −1: not shown.</summary>
        internal float DepartStepTop => _card != null && _cardTop >= 0f && _card.DepartSectionTop >= 0f ? _cardTop + _card.DepartSectionTop : -1f;

        float LayoutEquipment(JobsType type, float y)
        {
            if (_equip == null || !_equip.gameObject.activeSelf)
                return y;
            var host = _equip;
            host.anchorMin = new Vector2(0f, 1f);
            host.anchorMax = new Vector2(1f, 1f);
            host.pivot = new Vector2(0.5f, 1f);
            host.anchoredPosition = new Vector2(0f, -y);
            // As wide as the detail before it is measured: a new rect's own 100 units once made two columns of the
            // first layout and one of the next, and "Depart" was then looked for in the wrong place.
            host.sizeDelta = new Vector2(0f, host.sizeDelta.y);
            var unit = MapJobsLayout.CanvasPerPoint(_touch);
            // Canvas units: the rows' side margin, as the route cards'. Points: a row's inner margins and its icon.
            var side = Side;
            var inset = 7f * unit;
            var pad = 5f * unit;
            var icon = 17f * unit;
            var textLeft = inset + icon + 6f * unit;
            // Trucks (and trailers) on the left, drivers on the right; one list under the other where half the width
            // could not hold a name beside its button.
            var columns = host.rect.width - 10f >= EquipmentColumnPoints * 2f * unit;
            var cursor = StackDetail(_equipTitle, type.Label, FontStyle.Bold, Ink, 0f, 1.35f, 0f);
            var drivers = false;
            var truckBottom = 0f;
            for (var i = 0; i < _equipKind.Length; i++)
            {
                if (_equipKind[i] == null || !_equipKind[i].transform.parent.gameObject.activeSelf)
                    continue;
                if (!drivers && _equipKinds[i] == MapFleetKind.Driver)
                {
                    drivers = true;
                    truckBottom = cursor;
                    cursor = StackDetail(_equipDriverTitle, type.Label, FontStyle.Bold, Ink, columns ? 0f : cursor + 6f, 1.35f, 0f);
                }

                var row = (RectTransform)_equipKind[i].transform.parent;
                var nameH = type.Value * 1.2f;
                var metaH = type.Support * 1.2f;
                // A glass card at least a full touch high, with a full touch select button (it was 55% of one high).
                var rowH = Mathf.Max(_touch, pad + nameH + metaH + pad);
                PlaceRow(row, side, side, cursor + 4f, rowH);
                if (columns)
                    HalfRow(row, drivers, side, EquipmentColumnGap * unit);
                var chosen = _equipChosen[i];
                UiShapes.Round(_equipGlass[i], UiShapes.Fill(), UiMetrics.RadiusCard * unit);
                UiShapes.Round(_equipEdge[i], UiShapes.Line(UiMetrics.RadiusCard, chosen ? UiMetrics.LineSelected : UiMetrics.LineWidth), UiMetrics.RadiusCard * unit);
                var mark = _equipIcon[i].rectTransform;
                mark.anchorMin = new Vector2(0f, 0.5f);
                mark.anchorMax = new Vector2(0f, 0.5f);
                mark.pivot = new Vector2(0f, 0.5f);
                mark.sizeDelta = new Vector2(icon, icon);
                mark.anchoredPosition = new Vector2(inset, 0f);
                var able = _equipSelect[i] != null && _equipSelect[i].gameObject.activeSelf;
                _equipIcon[i].color = chosen ? MapDispatchCopy.SelectedOptionColor : able ? InkSecondary : InkMuted;

                var selectFont = Mathf.Max(type.Label, type.Tab - 2);
                var selectW = 0f;
                if (able)
                {
                    _equipSelectLabel[i].fontSize = selectFont;
                    var need = _equipDress[i] != null ? _equipDress[i].Need(unit, selectFont) : 0f;
                    selectW = Mathf.Max(need, MapManagementLayout.ControlWidth(_equipSelectLabel[i].text, selectFont, _touch * 1.6f, 12f));
                    // In a column the button keeps its whole word ("Gewählt") as long as a plate still fits beside it.
                    var most = columns ? row.rect.width - textLeft - inset - PlatePoints * unit : row.rect.width * 0.45f;
                    selectW = Mathf.Min(selectW, Mathf.Max(_touch, most));
                }

                // The name heavy, its state (Available) muted under it; one line each, only a long name may end in "…".
                var nameTop = (rowH - nameH - metaH) * 0.5f;
                PlaceRow(_equipKind[i].rectTransform, textLeft, selectW + inset, nameTop, nameH);
                Weight(_equipKind[i], FontStyle.Bold);
                _equipKind[i].color = able ? Ink : InkMuted;
                MapTextFit.Line(_equipKind[i], _equipNames[i], type.Value, type.Value);
                PlaceRow(_equipMeta[i].rectTransform, textLeft, selectW + inset, nameTop + nameH, metaH);
                Weight(_equipMeta[i], FontStyle.Normal);
                _equipMeta[i].color = InkMuted;
                _equipMeta[i].fontSize = type.Support;
                if (able)
                {
                    var select = (RectTransform)_equipSelect[i].transform;
                    select.anchorMin = new Vector2(1f, 0.5f);
                    select.anchorMax = new Vector2(1f, 0.5f);
                    select.pivot = new Vector2(1f, 0.5f);
                    select.sizeDelta = new Vector2(selectW, _touch);
                    select.anchoredPosition = new Vector2(-inset * 0.5f, 0f);
                    Dress(_equipDress[i], _equipSelect[i], unit);
                    if (_equipSelectLabel[i].rectTransform.rect.width > 8f)
                        MapManagementLayout.ClipLabel(_equipSelectLabel[i]);
                    if (_equipDress[i] != null)
                        _equipDress[i].Arrange();
                }

                cursor += rowH + 4f;
            }

            _equipDriverTitle.gameObject.SetActive(drivers);
            if (columns)
            {
                HalfRow(_equipTitle.rectTransform, false, side, EquipmentColumnGap * unit);
                HalfRow(_equipDriverTitle.rectTransform, true, side, EquipmentColumnGap * unit);
            }

            cursor = Mathf.Max(cursor, truckBottom);
            host.sizeDelta = new Vector2(0f, cursor);
            return y + cursor;
        }

        /// <summary>A picker column's narrowest width in points: icon, a plate or a name, and the "Selected" button.</summary>
        const float EquipmentColumnPoints = 200f;
        const float EquipmentColumnGap = 5f;
        const float PlatePoints = 68f;

        /// <summary>Keeps a full-width row's height and place but gives it the left or the right half.</summary>
        static void HalfRow(RectTransform rect, bool right, float side, float gap)
        {
            rect.anchorMin = new Vector2(right ? 0.5f : 0f, 1f);
            rect.anchorMax = new Vector2(right ? 1f : 0.5f, 1f);
            rect.anchoredPosition = new Vector2(right ? gap * 0.5f : side, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(-(side + gap * 0.5f), rect.sizeDelta.y);
        }

        /// <summary>A <see cref="StackDetail"/> line cap that never cuts: the row is as tall as its wrapped text.</summary>
        const float WholeText = float.PositiveInfinity;

        float StackDetail(Text label, int size, FontStyle style, Color color, float y, float lines, float rightReserve)
        {
            if (label == null)
                return y;
            var show = !string.IsNullOrEmpty(label.text);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            label.fontSize = size;
            Weight(label, style);
            label.color = color;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            // fb12 1: the row gets its width before its text is measured. preferredHeight wraps at the label's current
            // width; on the first open that was the new label's default 100 units, so the title measured 2.6 lines
            // and left a gap above "Status" until a later layout measured it again.
            PlaceTop(label.rectTransform, Side, y, size * 1.2f, rightReserve);
            var height = Mathf.Max(size * 1.2f, Mathf.Min(label.preferredHeight + 2f, size * lines));
            PlaceTop(label.rectTransform, Side, y, height, rightReserve);
            return y + height;
        }

        /// <summary>
        /// A row from the top of its parent, <paramref name="pad"/> in from the left, ending
        /// <paramref name="pad"/> plus <paramref name="rightReserve"/> before the right edge (the room
        /// for a close or select button). With no reserve it is the same centred row as before.
        /// </summary>
        /// <summary>A row across its parent with the given left and right margins.</summary>
        static void PlaceRow(RectTransform rect, float left, float right, float y, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -y);
            rect.sizeDelta = new Vector2(-(left + right), height);
        }

        static void PlaceTop(RectTransform rect, float pad, float y, float height, float rightReserve = 0f)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(pad, -y);
            rect.sizeDelta = new Vector2(-(pad * 2f + rightReserve), height);
        }

        void BuildIfNeeded()
        {
            if (_built && UiIntact())
                return;
            if (_built)
                TearDownRuntimeUi();
            _built = true;
            var font = UiFonts.Regular;
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            _rounded.Clear();
            _roundedUnit = -1f;
            // The card first: everything else is drawn on it. It reaches past the view to the panel's edges.
            _frame = UiGlass.Panel(root, "ManagementJobsCard", 1f, out _frameFill);
            _frame.gameObject.hideFlags = HideFlags.DontSave;
            _frameFill.color = Opaque(MapHudPalette.Glass);
            // The card only draws: the management panel under it (ManagementPanel) already takes the touch.
            _frameFill.raycastTarget = false;
            _frame.SetAsFirstSibling();
            _status = Host("ManagementJobsStatus", root);
            _statusText = Label(_status, "Text", font, FontStyle.Normal, InkMuted);
            Inset(_statusText.rectTransform, 0f, 0f, 0f, 0f);
            _fixtureMark = Label(root, "Fixture", font, FontStyle.Bold, MapHudPalette.Accent);
            _fixtureMark.alignment = TextAnchor.MiddleLeft;
            _fixtureMark.text = "FIXTURE";
            _fixtureMark.horizontalOverflow = HorizontalWrapMode.Overflow;
            var mark = _fixtureMark.rectTransform;
            mark.anchorMin = new Vector2(0f, 1f);
            mark.anchorMax = new Vector2(0f, 1f);
            mark.pivot = new Vector2(0f, 1f);
            mark.anchoredPosition = new Vector2(0f, 0f);
            mark.sizeDelta = new Vector2(120f, 18f);
            _cats = Host("ManagementJobsCategories", root);
            // Fleet's segment: a dark well, the open tab lit in cyan; each tab still takes touches on its full height.
            _catWell = Rounded(OverlayWidgets.Image(_cats, "Segment", MapHudPalette.Well, false, false), UiMetrics.RadiusBadge);
            for (var i = 0; i < 3; i++)
            {
                var slot = i;
                _catButtons[i] = Action(_cats, "ManagementJobsCat" + i, font, out _catLabels[i]);
                _catButtons[i].onClick.AddListener(() => SetCategory((MapJobCategory)slot));
                _catButtons[i].transition = Selectable.Transition.None;
                var plate = _catButtons[i].GetComponent<Image>();
                plate.color = OverlayWidgets.Clear;
                plate.sprite = null;
                var line = _catButtons[i].transform.Find("Line");
                if (line != null)
                    line.gameObject.SetActive(false);
                _catFaces[i] = Rounded(OverlayWidgets.Image(_catButtons[i].transform, "Face", OverlayWidgets.Clear, false, false), UiMetrics.RadiusBadge);
                _catFaces[i].transform.SetAsFirstSibling();
            }

            _list = Host("ManagementJobsList", root);
            var viewport = Host("ManagementJobsViewport", _list);
            var image = viewport.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            _content = Host("ManagementJobsContent", viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _scroll = _list.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            for (var i = 0; i < MaxRows; i++)
            {
                var slot = i;
                _rows[i] = Action(_content, "ManagementJobsRow" + i, font, out _rowTitle[i]);
                _rowMeta[i] = Label(_rows[i].transform, "Meta", font, FontStyle.Normal, InkMuted);
                _rowCold[i] = ColdIcon(_rows[i].transform, "Cold");
                _rowReward[i] = Label(_rows[i].transform, "Reward", font, FontStyle.Bold, MapHudPalette.Amber);
                _rowReward[i].alignment = TextAnchor.UpperRight;
                _rowFacts[i] = Label(_rows[i].transform, "Facts", font, FontStyle.Normal, InkSecondary);
                _rowFacts[i].alignment = TextAnchor.UpperRight;
                _rowBonus[i] = Label(_rows[i].transform, "Bonus", font, FontStyle.Bold, MapHudPalette.Amber);
                _rowBonus[i].alignment = TextAnchor.MiddleRight;
                _rowBonus[i].gameObject.SetActive(false);
                _rowMark[i] = OverlayWidgets.Image(_rows[i].transform, "Selected", MapHudPalette.Cyan, false, false);
                _rowMark[i].gameObject.hideFlags = HideFlags.DontSave;
                _rowMark[i].gameObject.SetActive(false);
                _rowTitle[i].alignment = TextAnchor.UpperLeft;
                _rowMeta[i].alignment = TextAnchor.UpperLeft;
                _rows[i].onClick.AddListener(() => TapRow(slot));
                var rowLine = _rows[i].transform.Find("Line");
                _rowLine[i] = rowLine != null ? rowLine.GetComponent<Image>() : null;
                if (_rowLine[i] != null)
                    _rowLine[i].color = MapHudPalette.LineQuiet;
                _rowPicture[i] = CityWindow(_rows[i].transform, MapPackWidgets.Base, out _rowWindow[i]);
                _rowColdPlate[i] = OverlayWidgets.Image(_rows[i].transform, "ColdPlate", ColdPlate, false, false);
                _rowColdPlate[i].gameObject.hideFlags = HideFlags.DontSave;
                _rowColdPlate[i].gameObject.SetActive(false);
                if (_rowCold[i] != null)
                    _rowCold[i].transform.SetAsLastSibling();
                _rows[i].gameObject.SetActive(false);
            }

            _detail = Host("ManagementJobsDetail", root);
            var detailImage = _detail.gameObject.AddComponent<Image>();
            detailImage.color = MapHudPalette.CardGlass;
            detailImage.raycastTarget = true;
            Rounded(detailImage, UiMetrics.RadiusCard);
            _headPicture = CityWindow(_detail, new Color(1f, 1f, 1f, 1f), out _headWindow);
            _headWindow.GetComponent<Mask>().showMaskGraphic = false;
            Rounded(_headWindow, UiMetrics.RadiusCard);
            Inset(_headWindow.rectTransform, 0f, 0f, 0f, 0f);
            _headPicture.color = new Color(1f, 1f, 1f, HeadPictureAlpha);
            _headPicture.gameObject.AddComponent<UiPictureMelt>().Set(0.5f, 0f, 0f, 0.5f);
            _detailLine = Rounded(UiGlass.Outline(_detail, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineWidth, 1f), UiMetrics.RadiusCard);
            // The detail text scrolls above the action buttons on short landscape screens.
            _detailScroll = Host("ManagementJobsDetailScroll", _detail);
            Inset(_detailScroll, 0f, 0f, 0f, 0f);
            // fb13: the compact head, after the scroll (drawn over nothing it scrolls) and before the buttons.
            _detailHead = Host("ManagementJobsDetailHead", _detail);
            _detailHeadTail = Label(_detailHead, "ManagementJobsDetailHeadTail", font, FontStyle.Bold, MapHudPalette.Accent);
            _detailHeadTail.alignment = TextAnchor.UpperLeft;
            _headTailSplit = _detailHeadTail.gameObject.AddComponent<UiTextSplitColor>();
            _detailHeadTail.gameObject.SetActive(false);
            _detailOffer = Label(_detailHead, "ManagementJobsDetailOffer", font, FontStyle.Bold, InkSecondary);
            _detailOffer.gameObject.SetActive(false);
            _detailHead.gameObject.SetActive(false);
            var detailViewport = Host("ManagementJobsDetailViewport", _detailScroll);
            var detailViewportImage = detailViewport.gameObject.AddComponent<Image>();
            detailViewportImage.color = new Color(1f, 1f, 1f, 0f);
            detailViewportImage.raycastTarget = true;
            detailViewport.gameObject.AddComponent<RectMask2D>();
            Inset(detailViewport, 0f, 0f, 0f, 0f);
            _detailContent = Host("ManagementJobsDetailContent", detailViewport);
            _detailContent.anchorMin = new Vector2(0f, 1f);
            _detailContent.anchorMax = new Vector2(1f, 1f);
            _detailContent.pivot = new Vector2(0.5f, 1f);
            _detailContent.sizeDelta = Vector2.zero;
            _detailContent.anchoredPosition = Vector2.zero;
            _detailScrollRect = _detailScroll.gameObject.AddComponent<ScrollRect>();
            _detailScrollRect.viewport = detailViewport;
            _detailScrollRect.content = _detailContent;
            _detailScrollRect.horizontal = false;
            _detailScrollRect.vertical = false;
            _detailScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _detailName = Label(_detailContent, "ManagementJobsDetailName", font, FontStyle.Bold, Ink);
            _detailStatus = Label(_detailContent, "ManagementJobsDetailStatus", font, FontStyle.Bold, Ink);
            _detailCargoLabel = Label(_detailContent, "ManagementJobsDetailCargoLabel", font, FontStyle.Normal, InkMuted);
            _detailCargoValue = Label(_detailContent, "ManagementJobsDetailCargoValue", font, FontStyle.Normal, Ink);
            _detailCold = Label(_detailContent, "ManagementJobsDetailCold", font, FontStyle.Bold, ColdInk);
            _detailColdIcon = ColdIcon(_detailContent, "ManagementJobsDetailColdIcon");
            _detailRewardLabel = Label(_detailContent, "ManagementJobsDetailRewardLabel", font, FontStyle.Normal, InkMuted);
            _detailRewardValue = Label(_detailContent, "ManagementJobsDetailRewardValue", font, FontStyle.Bold, MapHudPalette.Accent);
            _detailBody = Label(_detailContent, "ManagementJobsDetailBody", font, FontStyle.Normal, InkMuted);
            _detailBonus = Label(_detailContent, "ManagementJobsDetailBonus", font, FontStyle.Bold, MapHudPalette.Amber);
            _detailBonus.alignment = TextAnchor.UpperLeft;
            _detailName.alignment = TextAnchor.UpperLeft;
            _detailStatus.alignment = TextAnchor.UpperLeft;
            _detailCargoLabel.alignment = TextAnchor.UpperLeft;
            _detailCargoValue.alignment = TextAnchor.UpperLeft;
            _detailRewardLabel.alignment = TextAnchor.UpperLeft;
            _detailRewardValue.alignment = TextAnchor.UpperLeft;
            _detailBody.alignment = TextAnchor.UpperLeft;
            _origin = Action(_detail, "ManagementJobsOrigin", font, out _originLabel, false);
            _destination = Action(_detail, "ManagementJobsDestination", font, out _destinationLabel, false);
            _origin.onClick.AddListener(() => TryFocusOrigin());
            _destination.onClick.AddListener(() => TryFocusDestination());
            // Owner, 21 Dec: the two "show" buttons are glass with an icon; "Accept" (and the result of a finished
            // delivery, in its place) is the one amber primary button.
            _originDress = UiButtonDress.Secondary(_origin, _originLabel, UiIcons.Origin);
            _destinationDress = UiButtonDress.Secondary(_destination, _destinationLabel, UiIcons.Destination);
            _accept = Action(_detail, "ManagementJobsAccept", font, out _acceptLabel, false);
            _accept.onClick.AddListener(() => TryAccept());
            _acceptDress = UiButtonDress.Primary(_accept, _acceptLabel);
            _accept.gameObject.SetActive(false);
            _result = Action(_detail, "ManagementJobsResult", font, out _resultLabel, false);
            _result.onClick.AddListener(TapResult);
            _resultDress = UiButtonDress.Primary(_result, _resultLabel);
            _result.gameObject.SetActive(false);
            _startHold = Action(_detail, "ManagementJobsStartHold", font, out _startHoldLabel);
            _startHold.interactable = false;
            _startHold.gameObject.SetActive(false);
            _equip = Host("ManagementJobsEquipment", _detailContent);
            _equipTitle = Label(_equip, "Title", font, FontStyle.Bold, Ink);
            _equipTitle.alignment = TextAnchor.UpperLeft;
            _equipDriverTitle = Label(_equip, "DriverTitle", font, FontStyle.Bold, Ink);
            _equipDriverTitle.alignment = TextAnchor.UpperLeft;
            for (var i = 0; i < _equipKind.Length; i++)
                BuildEquipmentRow(i, font);
            _equip.gameObject.SetActive(false);
            _card = MapDispatchCard.Create(_detailContent, font, OnCardChanged, OnStepTapped);
            // Last in the viewport: drawn over the scrolled content and clipped by the viewport's mask.
            _detailSteps = Host("ManagementJobsDetailSteps", (RectTransform)_detailContent.parent);
            Inset(_detailSteps, 0f, 0f, 0f, 0f);
            _detailSteps.SetAsLastSibling();
            _card.DockSteps(_detailSteps);
            _card.DockPinnedTitles(_detailSteps);
            _card.DockDepart(_detail);
            _detailScrollRect.onValueChanged.AddListener(OnDetailScrolled);
            _demoToggle = Action(root, "ManagementJobsRouteDemo", font, out _demoToggleLabel, false);
            _demoToggle.onClick.AddListener(() => ToggleDemo());
            _demoDress = UiButtonDress.Secondary(_demoToggle, _demoToggleLabel);
            _demoToggle.gameObject.SetActive(false);
            _back = Action(root, "ManagementJobsBack", font, out _backLabel, false);
            _back.onClick.AddListener(BackFromDetail);
            _backDress = UiButtonDress.Secondary(_back, _backLabel);
            _back.gameObject.SetActive(false);
            var closeGo = new GameObject("ManagementJobsDetailClose", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            closeGo.hideFlags = HideFlags.DontSave;
            closeGo.transform.SetParent(_detail, false);
            var closeImage = closeGo.GetComponent<Image>();
            closeImage.color = new Color(0.045f, 0.086f, 0.125f, 0.55f);
            closeImage.raycastTarget = true;
            _detailClose = closeGo.GetComponent<Button>();
            _detailClose.targetGraphic = closeImage;
            _detailClose.onClick.AddListener(CloseFromDetail);
            var glyph = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            glyph.hideFlags = HideFlags.DontSave;
            glyph.transform.SetParent(closeGo.transform, false);
            _detailCloseIcon = glyph.GetComponent<Image>();
            _detailCloseIcon.sprite = MapPanelIcons.Get(MapPanelIcons.Close);
            _detailCloseIcon.color = MapHudPalette.Accent;
            _detailCloseIcon.raycastTarget = false;
            _detailCloseIcon.preserveAspect = true;
            _detailClose.gameObject.SetActive(false);
            _detail.gameObject.SetActive(false);
            _notice = Host("ManagementJobsAcceptNotice", root);
            _noticeBack = _notice.gameObject.AddComponent<Image>();
            _noticeBack.color = NoticeBack;
            _noticeBack.raycastTarget = false;
            _noticeText = Label(_notice, "Text", font, FontStyle.Bold, Ink);
            _noticeText.alignment = TextAnchor.MiddleLeft;
            _notice.gameObject.SetActive(false);
        }

        void Present(MapJobsSnapshot snapshot)
        {
            BuildIfNeeded();
            if (!UiIntact())
                return;
            _shown = snapshot;
            WatchAccept(snapshot);
            _statusText.text = PastOnly ? Line(OpsContent.JobsHistory) : StatusCopy(snapshot);
            var demoOffered = DemoOffered();
            _demoToggle.gameObject.SetActive(demoOffered);
            _demoToggleLabel.text = Line(MapDispatchDemo.Active ? OpsContent.RouteDemoClose : OpsContent.RouteDemoOpen);
            if (_fixtureMark != null)
                _fixtureMark.gameObject.SetActive(false);
            var cats = new[] { OpsContent.JobsAvailable, OpsContent.JobsActive, OpsContent.JobsHistory };
            for (var i = 0; i < 3; i++)
            {
                _catLabels[i].text = Line(cats[i]);
                var on = snapshot.Category == (MapJobCategory)i;
                if (_catFaces[i] != null)
                    _catFaces[i].color = on ? MapHudPalette.CyanFill : OverlayWidgets.Clear;
                _catLabels[i].color = on ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
            }

            var shown = 0;
            for (var i = 0; i < MaxRows; i++)
            {
                MapJobsItem item;
                if (!NextInCategory(snapshot, ref shown, out item))
                {
                    _rows[i].gameObject.SetActive(false);
                    _rowIds[i] = "";
                    continue;
                }

                _rows[i].gameObject.SetActive(true);
                _rowIds[i] = item.ContractId;
                _rowClaimId[i] = MapDeliveryClaim.IsArrived(item.DeliveryId) ? item.DeliveryId : "";
                _rowCity[i] = item.HasDestinationCity ? item.DestinationCityId : "";
                _rowTitleFull[i] = RouteCopy(item);
                _rowMetaFull[i] = RowMeta(item);
                _rowTitle[i].text = _rowTitleFull[i];
                _rowMeta[i].text = _rowMetaFull[i];
                _rowRewardFull[i] = item.HasSafeReward ? RewardCopy(item) : "";
                _rowFactsFull[i] = RowFacts(item);
                var rowBonus = BonusMoney(item);
                _rowBonusFull[i] = rowBonus.Length > 0 ? MapDispatchCopy.Format(Line(OpsContent.JobsCityBonusShort), rowBonus, LocaleService.CurrentCulture) : "";
                if (_rowBonus[i] != null)
                    _rowBonus[i].text = _rowBonusFull[i];
                _rowReward[i].text = _rowRewardFull[i];
                _rowFacts[i].text = _rowFactsFull[i];
                _rowCold[i].gameObject.SetActive(item.ColdChain && _rowCold[i].sprite != null);
                // The selected row: a tone of cyan and the line at its left. The reward is the contract's own, as the
                // detail shows it (LayoutRowRight hides an empty one).
                var picked = item.ContractId == snapshot.SelectedId;
                _rows[i].GetComponent<Image>().color = picked ? RowSelected : MapHudPalette.CardGlass;
                _rowMark[i].gameObject.SetActive(picked);
                if (_rowLine[i] != null)
                    _rowLine[i].color = picked ? MapHudPalette.CyanLine : MapHudPalette.LineQuiet;
            }

            MapJobsItem selected;
            if (!DetailWanted()
                || snapshot.Status != MapJobsStatus.Ready
                || string.IsNullOrEmpty(snapshot.SelectedId)
                || !snapshot.TryGet(snapshot.SelectedId, out selected)
                || !selected.InCategory(snapshot.Category))
            {
                ClearDetail();
                return;
            }

            _headCity = selected.HasDestinationCity ? selected.DestinationCityId : "";
            _detailName.text = MapRouteDistance.WithDistance(RouteCopy(selected), TitleDistanceKm(selected), LocaleService.CurrentCulture);
            var statusLabel = Line(OpsContent.JobsStatusField);
            var statusValue = ContractCopy(selected);
            _detailStatus.text = statusLabel.Length > 0 && statusValue.Length > 0
                ? statusLabel + ": " + statusValue
                : statusValue;
            // Beside its truck the card's own head says it ("Vardı", "Varışa 3 dk").
            if (_boardOn && selected.DeliveryStatus == MapJobDeliveryStatus.Active)
                _detailStatus.text = "";
            _underWay = selected.DeliveryStatus == MapJobDeliveryStatus.Active;
            _detailCargoLabel.text = selected.HasCargo || selected.HasQuantity ? Line(OpsContent.JobsCargo) : "";
            _detailCargoValue.text = CargoLine(selected);
            _detailCold.text = selected.ColdChain ? Line(OpsContent.ColdChain) : "";
            if (selected.HasSafeReward)
            {
                _rewardLabelCopy = Line(OpsContent.JobsReward);
                _rewardValueCopy = RewardCopy(selected);
            }
            else if (selected.HasReward)
            {
                _rewardLabelCopy = Line(OpsContent.JobsReward);
                _rewardValueCopy = Line(OpsContent.JobsRewardUnavailable);
            }
            else
            {
                _rewardLabelCopy = "";
                _rewardValueCopy = "";
            }

            // fb13: the compact head may carry the reward and the offer countdown; the layout then leaves them out of
            // the rows below (ShowDetailCopy).
            _headReward = selected.HasSafeReward ? _rewardValueCopy : "";
            _headCountdownValue = HeadCountdown(selected, false);
            _headCountdown = HeadCountdown(selected, true);
            _bodyCopy = DetailCopy(selected, true);
            _bodyNoOfferCopy = DetailCopy(selected, false);
            _detailRewardLabel.text = _rewardLabelCopy;
            _detailRewardValue.text = _rewardValueCopy;
            _detailBody.text = _bodyCopy;
            var bonusMoney = BonusMoney(selected);
            _detailBonus.text = bonusMoney.Length > 0 ? MapDispatchCopy.Format(Line(OpsContent.JobsCityBonus), bonusMoney, LocaleService.CurrentCulture) : "";
            TrackCountdown(selected);
            _origin.gameObject.SetActive(selected.HasOriginCity);
            _origin.interactable = selected.HasOriginCity;
            _destination.gameObject.SetActive(selected.HasDestinationCity);
            _destination.interactable = selected.HasDestinationCity;
            _originLabel.text = Line(OpsContent.JobsShowOrigin);
            _destinationLabel.text = Line(OpsContent.JobsShowDestination);
            _backLabel.text = Line(OpsContent.JobsBack);
            var demo = MapDispatchDemo.Active;
            var showAccept = demo
                ? selected.ContractStatus == MapJobContractStatus.Offered && !selected.Expired
                : MapJobsAccept.CanShow(selected, snapshot);
            if (_accept != null)
            {
                _accept.gameObject.SetActive(showAccept);
                // Owner feedback 2: a shown accept always takes the tap; held live commands answer with the hold line.
                _accept.interactable = showAccept && (demo ? !MapDispatch.Busy : MapJobsAccept.CanPress(selected, snapshot));
                _acceptLabel.text = Line(OpsContent.JobsAccept);
            }

            if (_result != null)
            {
                var arrived = MapDeliveryClaim.IsArrived(selected.DeliveryId);
                var showResult = arrived || (!showAccept && HasResult(selected));
                _result.gameObject.SetActive(showResult);
                _result.interactable = showResult && !(arrived && MapDeliveryClaim.Busy);
                _resultLabel.text = Line(arrived ? MapDeliveryClaim.ButtonKey(selected.DeliveryId) : OpsContent.JobsResult);
            }

            if (_startHold != null)
            {
                _startHold.gameObject.SetActive(false);
                _startHold.interactable = false;
            }

            PresentEquipment(selected, snapshot);
            if (_card != null)
                _card.Present(selected, MapDispatch.Road, demo);
        }

        /// <summary>A rounded window with a city's picture in it, hidden until a layout places it.</summary>
        static RawImage CityWindow(Transform parent, Color back, out Image window)
        {
            window = OverlayWidgets.Image(parent, "City", back, false, false);
            window.gameObject.hideFlags = HideFlags.DontSave;
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var item = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(window.transform, false);
            var picture = item.GetComponent<RawImage>();
            picture.raycastTarget = false;
            Inset(picture.rectTransform, 0f, 0f, 0f, 0f);
            window.gameObject.SetActive(false);
            return picture;
        }

        /// <summary>One truck, driver or trailer row of the picker. The rows grow with the fleet and are kept.</summary>
        void BuildEquipmentRow(int i, Font font)
        {
            var row = Host("ManagementJobsEquip" + i, _equip);
            _equipGlass[i] = OverlayWidgets.Image(row, "Glass", MapHudPalette.CardGlass, false, false);
            _equipGlass[i].gameObject.hideFlags = HideFlags.DontSave;
            Inset(_equipGlass[i].rectTransform, 0f, 0f, 0f, 0f);
            _equipEdge[i] = OverlayWidgets.Image(row, "Line", MapHudPalette.LineQuiet, false, false);
            _equipEdge[i].gameObject.hideFlags = HideFlags.DontSave;
            Inset(_equipEdge[i].rectTransform, 0f, 0f, 0f, 0f);
            _equipIcon[i] = OverlayWidgets.Image(row, "Icon", InkSecondary, false, false);
            _equipIcon[i].gameObject.hideFlags = HideFlags.DontSave;
            _equipIcon[i].preserveAspect = true;
            _equipKind[i] = Label(row, "Kind", font, FontStyle.Bold, Ink);
            _equipMeta[i] = Label(row, "Meta", font, FontStyle.Normal, InkMuted);
            _equipKind[i].alignment = TextAnchor.UpperLeft;
            _equipMeta[i].alignment = TextAnchor.UpperLeft;
            _equipSelect[i] = Action(row, "ManagementJobsEquipSelect" + i, font, out _equipSelectLabel[i], false);
            _equipSelect[i].onClick.AddListener(() => TrySelectEquipment(i));
            _equipDress[i] = UiButtonDress.Secondary(_equipSelect[i], _equipSelectLabel[i]);
            row.gameObject.SetActive(false);
        }

        void EnsureEquipmentRows(int count)
        {
            var had = _equipKind.Length;
            if (count <= had)
                return;
            System.Array.Resize(ref _equipKind, count);
            System.Array.Resize(ref _equipMeta, count);
            System.Array.Resize(ref _equipSelect, count);
            System.Array.Resize(ref _equipSelectLabel, count);
            System.Array.Resize(ref _equipKinds, count);
            System.Array.Resize(ref _equipGlass, count);
            System.Array.Resize(ref _equipEdge, count);
            System.Array.Resize(ref _equipIcon, count);
            System.Array.Resize(ref _equipChosen, count);
            System.Array.Resize(ref _equipIds, count);
            System.Array.Resize(ref _equipDress, count);
            System.Array.Resize(ref _equipNames, count);
            for (var i = had; i < count; i++)
            {
                _equipIds[i] = "";
                _equipNames[i] = "";
                BuildEquipmentRow(i, _equipTitle.font);
            }
        }

        void PresentEquipment(MapJobsItem selected, MapJobsSnapshot snapshot)
        {
            var show = MapJobsEquipmentSelection.CanShow(selected, snapshot);
            if (_equip == null)
                return;
            _equip.gameObject.SetActive(show);
            _equipCount = 0;
            if (!show)
                return;
            MapJobsEquipmentSelection.Sync(selected, snapshot, MapDispatch.Fleet);
            _equipTitle.text = Line(OpsContent.FleetKindTruck);
            _equipDriverTitle.text = Line(OpsContent.FleetKindDriver);
            if (!MapJobsCandidateJoin.TryResolve(selected, MapDispatch.Fleet, MapDispatch.Road, out var slots))
            {
                _equip.gameObject.SetActive(false);
                return;
            }

            OrderSlots(slots);
            EnsureEquipmentRows(slots.Length);
            _equipCount = slots.Length;
            for (var i = 0; i < _equipKind.Length; i++)
            {
                var row = _equipKind[i] != null ? _equipKind[i].transform.parent.gameObject : null;
                if (i >= slots.Length)
                {
                    if (row != null)
                        row.SetActive(false);
                    _equipIds[i] = "";
                    _equipNames[i] = "";
                    continue;
                }

                var slot = slots[i];
                row.SetActive(true);
                _equipKinds[i] = slot.Kind;
                _equipIds[i] = slot.AssetId;
                _equipNames[i] = SlotName(slot, MapDispatch.Fleet);
                _equipKind[i].text = _equipNames[i];
                _equipMeta[i].text = SlotMeta(slot);
                var selectedSlot = MapJobsEquipmentSelection.IsSelected(slot.Kind, slot.AssetId);
                // One that cannot go has its reason instead of a button.
                _equipSelect[i].gameObject.SetActive(slot.Selectable || !selected.EligiblePresent);
                _equipSelect[i].interactable = slot.Selectable;
                _equipSelectLabel[i].text = Line(selectedSlot ? OpsContent.JobsEquipmentSelected : OpsContent.JobsEquipmentSelect);
                _equipChosen[i] = selectedSlot;
                _equipIcon[i].sprite = UiIcons.Get(KindIcon(slot.Kind));
                _equipIcon[i].gameObject.SetActive(_equipIcon[i].sprite != null);
                _equipGlass[i].color = selectedSlot ? RowSelected : MapHudPalette.CardGlass;
                _equipEdge[i].color = selectedSlot ? MapDispatchCopy.SelectedOptionColor : MapHudPalette.LineQuiet;
                _equipDress[i].Mark(selectedSlot ? UiIcons.Picked : "", selectedSlot ? MapDispatchCopy.SelectedOptionColor : Ink);
            }
        }

        /// <summary>
        /// Owner, 23 Dec: in each kind's list the picked one leads, then the free ones, then the ones that cannot go. The
        /// order inside each group stays the backend's.
        /// </summary>
        static void OrderSlots(MapJobsCandidateSlot[] slots)
        {
            for (var i = 1; i < slots.Length; i++)
            {
                var slot = slots[i];
                var at = i;
                for (; at > 0 && SlotRank(slots[at - 1]) > SlotRank(slot); at--)
                    slots[at] = slots[at - 1];
                slots[at] = slot;
            }
        }

        static int SlotRank(MapJobsCandidateSlot slot)
        {
            var kind = slot.Kind == MapFleetKind.Truck ? 0 : slot.Kind == MapFleetKind.Trailer ? 3 : 6;
            return kind + (MapJobsEquipmentSelection.IsSelected(slot.Kind, slot.AssetId) ? 0 : slot.Selectable ? 1 : 2);
        }

        /// <summary>The row's icon: a truck, a driver, a trailer; none for a kind the client does not know.</summary>
        static string KindIcon(MapFleetKind kind)
        {
            if (kind == MapFleetKind.Truck)
                return UiIcons.Truck;
            if (kind == MapFleetKind.Driver)
                return UiIcons.Driver;
            if (kind == MapFleetKind.Trailer)
                return UiIcons.Trailer;
            return "";
        }

        string KindCopy(MapFleetKind kind)
        {
            if (kind == MapFleetKind.Truck)
                return Line(OpsContent.FleetKindTruck);
            if (kind == MapFleetKind.Driver)
                return Line(OpsContent.FleetKindDriver);
            if (kind == MapFleetKind.Trailer)
                return Line(OpsContent.FleetKindTrailer);
            return "";
        }

        /// <summary>
        /// The backend's plate of the truck or name of the driver (owner decision 13 Dec, "06 LX 001", "Murat K."),
        /// else the generic kind label. Display only: nothing is derived on the client.
        /// </summary>
        string SlotName(MapJobsCandidateSlot slot, MapFleetSnapshot fleet)
        {
            if (slot.InFleet && slot.KindMatches && fleet.TryGet(slot.AssetId, out var asset) && asset.Identity.Length > 0)
                return asset.Identity;
            return KindCopy(slot.Kind);
        }

        string SlotMeta(MapJobsCandidateSlot slot)
        {
            if (slot.MissingFromFleet)
                return Line(OpsContent.JobsEquipmentMissing);
            if (slot.InFleet && !slot.KindMatches)
                return Line(OpsContent.JobsEquipmentMismatch);
            if (slot.OnRoad)
                return Line(OpsContent.JobsEquipmentOnRoad);
            if (slot.Assigned)
                return Line(OpsContent.JobsEquipmentAssigned);
            if (slot.Unsuited)
                return Line(OpsContent.JobsEquipmentUnsuited);
            if (slot.Selectable)
                return Line(OpsContent.JobsEquipmentAvailable);
            return Line(OpsContent.JobsEquipmentUnavailable);
        }

        static bool NextInCategory(MapJobsSnapshot snapshot, ref int index, out MapJobsItem item)
        {
            var seen = 0;
            for (var i = 0; i < snapshot.Items.Length; i++)
            {
                if (!snapshot.Items[i].InCategory(snapshot.Category))
                    continue;
                if (seen == index)
                {
                    index++;
                    item = snapshot.Items[i];
                    return true;
                }

                seen++;
            }

            item = default;
            return false;
        }

        string StatusCopy(MapJobsSnapshot snapshot)
        {
            string text;
            switch (snapshot.Status)
            {
                case MapJobsStatus.Loading:
                    text = Line(OpsContent.JobsLoading);
                    break;
                case MapJobsStatus.Error:
                    text = Line(OpsContent.ReadErrorKey(MapJobsContractsRead.RateLimited, OpsContent.JobsError));
                    break;
                case MapJobsStatus.Empty:
                    text = NoneCopy(snapshot);
                    break;
                case MapJobsStatus.Ready:
                    text = snapshot.CountIn(snapshot.Category) == 0
                        ? NoneCopy(snapshot)
                        : "";
                    break;
                default:
                    text = Line(OpsContent.BodyJobs);
                    break;
            }

            if (snapshot.Status == MapJobsStatus.Ready
                && !_expanded
                && snapshot.TryGet(snapshot.SelectedId, out var selected)
                && selected.InCategory(snapshot.Category))
                text += "\n" + RouteCopy(selected);
            if (snapshot.Synthetic && !MapDispatchDemo.Active)
                text = "FIXTURE\n" + text;
            // fb12 2: an accept sent from the job card answers in its notice at the button, not in this small line.
            if (!_noticeOwnsAccept && !string.IsNullOrEmpty(MapJobsAccept.MessageKey))
            {
                var accept = Line(MapJobsAccept.MessageKey);
                if (!string.IsNullOrEmpty(accept))
                    text = string.IsNullOrEmpty(text) ? accept : text + "\n" + accept;
            }

            return text;
        }

        string RowMeta(MapJobsItem item)
        {
            // Görev 9: a road event moved this delivery's arrival: the one line says where and by how much.
            var note = item.DeliveryStatus == MapJobDeliveryStatus.Active && MapDispatch.Road.TryGet(item.DeliveryId, out var delivery)
                ? MapDelayNote.Copy(delivery.Plan.Delays, delivery.ArrivalReady, LocaleService.CurrentCulture, Line)
                : "";
            if (note.Length > 0)
                return note;
            var meta = RowMetaBody(item);
            if (!item.ColdChain)
                return meta;
            // Cold cargo leads the line so a narrow row clips the quantity, not the mark.
            var cold = Line(OpsContent.ColdChain);
            if (LooksLikeKey(cold) || string.IsNullOrEmpty(cold))
                return meta;
            return string.IsNullOrEmpty(meta) ? cold : cold + " · " + meta;
        }

        /// <summary>
        /// İ1: "433 km · 6 sa 10 dk": the backend's km of the shown route (the title's, <see cref="TitleDistanceKm"/>)
        /// and that route's backend duration as a duration, never a clock. Either part alone when the other is absent.
        /// </summary>
        static string RowFacts(MapJobsItem item)
        {
            var culture = LocaleService.CurrentCulture;
            var km = MapRouteDistance.Format(TitleDistanceKm(item), culture);
            var chosen = MapDispatch.ChosenIndex(item);
            var duration = chosen >= 0 && item.RouteOptions[chosen].HasDuration
                ? MapDispatchCopy.Duration(item.RouteOptions[chosen].DurationMs, culture)
                : "";
            return MapDispatchCopy.Join(km, duration);
        }

        string RowMetaBody(MapJobsItem item)
        {
            var cargo = item.HasCargo ? CargoCopy(item) : "";
            var qty = QuantityCopy(item);
            if (cargo.Length > 0 && qty.Length > 0)
                return cargo + " · " + qty;
            if (cargo.Length > 0)
                return cargo;
            if (qty.Length > 0)
                return qty;
            return ContractCopy(item);
        }

        /// <summary>Remembers the shown item's countdown times so <see cref="Update"/> needs no parsing.</summary>
        void TrackCountdown(MapJobsItem item)
        {
            _countdownId = item.ContractId ?? "";
            _hasOfferUtc = item.HasOfferExpiry && !item.Expired && MapCountdownCopy.TryUtc(item.ExpiresAt, out _offerUtc);
            _hasArrivalUtc = item.HasArrival && MapCountdownCopy.TryUtc(item.ExpectedArrivalAt, out _arrivalUtc);
            _offerBucket = _hasOfferUtc ? MapCountdownCopy.Bucket(ClientServerClock.Until(_offerUtc)) : MapCountdownCopy.NoBucket;
            _arrivalBucket = _hasArrivalUtc ? MapCountdownCopy.Bucket(ClientServerClock.Until(_arrivalUtc)) : MapCountdownCopy.NoBucket;
        }

        /// <summary>
        /// At most once a second: repaints the detail when a shown countdown's minute (or state) changed. Comparing
        /// two numbers allocates nothing; the text is rebuilt only on a change (about once a minute).
        /// </summary>
        void Update()
        {
            OpenNextRowPicture();
            if (_noticeUntil >= 0f)
                TickNotice(Time.unscaledTime);
            if (!_hasOfferUtc && !_hasArrivalUtc && !MapJobsContractsRead.NextOffersUtc.HasValue)
                return;
            _countdownPoll += Time.unscaledDeltaTime;
            if (_countdownPoll < 1f)
                return;
            _countdownPoll = 0f;
            var waited = NextJobsChanged();
            if (!MapJobsContractsRead.RefreshIfListEnded() && (waited || CountdownChanged()))
                Refresh();
        }

        long _nextBucket = MapCountdownCopy.NoBucket;

        /// <summary>True when the wait for the next jobs is on screen and reads differently than at the last look.</summary>
        bool NextJobsChanged()
        {
            if (!StateVisible || !MapJobsContractsRead.NextOffersUtc.HasValue)
                return false;
            var bucket = MapCountdownCopy.Bucket(ClientServerClock.Until(MapJobsContractsRead.NextOffersUtc.Value));
            if (bucket == _nextBucket)
                return false;
            _nextBucket = bucket;
            return true;
        }

        /// <summary>True when the shown countdowns would read differently now (tests drive it with a set clock).</summary>
        internal bool CountdownChanged()
        {
            if (_detail == null || !_detail.gameObject.activeInHierarchy || _countdownId.Length == 0)
                return false;
            var offer = _hasOfferUtc ? MapCountdownCopy.Bucket(ClientServerClock.Until(_offerUtc)) : MapCountdownCopy.NoBucket;
            var arrival = _hasArrivalUtc ? MapCountdownCopy.Bucket(ClientServerClock.Until(_arrivalUtc)) : MapCountdownCopy.NoBucket;
            return offer != _offerBucket || arrival != _arrivalBucket;
        }

        /// <summary>
        /// fb13: the offer countdown for the compact head; fb14 (owner test) names it as the offer's so a phone does not
        /// read it as the travel time: "Teklif 14 dk" (<paramref name="named"/>), or the bare "14 dk". Empty without an
        /// open offer or once the backend clock passed its end (the facts line then reads "Süresi doldu").
        /// </summary>
        string HeadCountdown(MapJobsItem item, bool named)
        {
            if (!item.HasOfferExpiry || item.Expired || !MapCountdownCopy.TryUtc(item.ExpiresAt, out var expires))
                return "";
            var remaining = ClientServerClock.Until(expires);
            return named
                ? MapCountdownCopy.OfferShort(remaining, LocaleService.CurrentCulture, Line)
                : MapCountdownCopy.Short(remaining, LocaleService.CurrentCulture, Line);
        }

        /// <summary>
        /// Ş11: the new-city bonus from the backend's city state, formatted, while the job can still earn it; "" when
        /// there is none. Akış 5 (owner's Play at 75076f6): the detail shows it on its own line at the top of the facts
        /// (it was the last line of the facts, below the fold at 844x390) and the list card carries "+X bonus".
        /// </summary>
        internal static string BonusMoney(MapJobsItem item)
        {
            var open = !item.Expired && (item.ContractStatus == MapJobContractStatus.Offered
                || item.ContractStatus == MapJobContractStatus.Accepted || item.ContractStatus == MapJobContractStatus.InProgress);
            var cities = MapCityStore.Current;
            if (!open || !MapCityUnlockCopy.FirstDeliveryBonus(cities, item.DestinationCityId, out _, out var bonus))
                return "";
            return MapDispatchCopy.Money(bonus, cities.Currency, cities.Scale, LocaleService.CurrentCulture);
        }

        string DetailCopy(MapJobsItem item, bool offerCountdown)
        {
            var text = "";
            if (item.Expired)
                text = AppendLine(text, Line(OpsContent.JobsExpired));
            // Owner feedback 2: a countdown by the backend clock, never the raw ISO time.
            if (offerCountdown && item.HasOfferExpiry && !item.Expired && MapCountdownCopy.TryUtc(item.ExpiresAt, out var expires))
                text = AppendLine(text, MapCountdownCopy.Offer(ClientServerClock.Until(expires), LocaleService.CurrentCulture, Line));
            if (item.HasRequirements)
            {
                var req = Line(OpsContent.JobsRequirements);
                if (!string.IsNullOrEmpty(item.RequirementTruck))
                    req += " " + item.RequirementTruck;
                if (!string.IsNullOrEmpty(item.RequirementDriver))
                    req += " " + item.RequirementDriver;
                if (!string.IsNullOrEmpty(item.RequirementTrailer))
                    req += " " + item.RequirementTrailer;
                text = AppendLine(text, req);
            }

            if (item.DeliveryStatus != MapJobDeliveryStatus.None)
                text = AppendLine(text, DeliveryCopy(item.DeliveryStatus));
            // Owner decision (fb3): the detail adds the Türkiye clock time, "Varışa 12 dk (17:42)".
            // A delivery that is done has no arrival to wait for (31 Dec: "Delivery completed" stood over "Arriving now").
            if (item.HasArrival && item.DeliveryStatus != MapJobDeliveryStatus.Completed && MapCountdownCopy.TryUtc(item.ExpectedArrivalAt, out var arrival))
                text = AppendLine(text, MapCountdownCopy.ArrivalWithClock(arrival, LocaleService.CurrentCulture, Line));
            if (item.HasVehicle)
                text = AppendLine(text, Line(OpsContent.JobsVehicle) + " " + VehicleName(item.AssignedVehicleId));
            if (!item.HasOriginCity)
                text = AppendLine(text, Line(OpsContent.JobsOriginUnknown));
            if (!item.HasDestinationCity)
                text = AppendLine(text, Line(OpsContent.JobsDestinationUnknown));
            return text;
        }

        /// <summary>
        /// fb9: the assigned truck by its plate from the fleet read, else the generic "Truck"; the backend's asset id
        /// ("demo_route_truck_1") is never shown to the player.
        /// </summary>
        string VehicleName(string vehicleId)
        {
            if (!string.IsNullOrEmpty(vehicleId) && MapDispatch.Fleet.TryGet(vehicleId, out var truck) && !string.IsNullOrEmpty(truck.Plate))
                return truck.Plate;
            return Line(OpsContent.FleetKindTruck);
        }

        string ContractCopy(MapJobsItem item)
        {
            switch (item.ContractStatus)
            {
                case MapJobContractStatus.Offered:
                    return Line(OpsContent.JobsOffered);
                case MapJobContractStatus.Accepted:
                    return Line(OpsContent.JobsAccepted);
                case MapJobContractStatus.InProgress:
                    return Line(OpsContent.JobsInProgress);
                case MapJobContractStatus.Completed:
                    return Line(OpsContent.JobsCompleted);
                case MapJobContractStatus.Failed:
                    return Line(OpsContent.JobsFailed);
                default:
                    return Line(OpsContent.JobsUnknown);
            }
        }

        string DeliveryCopy(MapJobDeliveryStatus status)
        {
            if (status == MapJobDeliveryStatus.Active)
                return Line(OpsContent.JobsDeliveryActive);
            if (status == MapJobDeliveryStatus.Completed)
                return Line(OpsContent.JobsDeliveryCompleted);
            return "";
        }

        bool FocusCity(bool origin)
        {
            DismissNotice();
            var snapshot = Jobs;
            if (!snapshot.TryGet(snapshot.SelectedId, out var item) || !item.InCategory(snapshot.Category))
                return false;
            var id = origin ? item.OriginCityId : item.DestinationCityId;
            if (!MapCities.TryGet(id, out var city))
                return false;
            var shell = GetComponentInParent<MapCommandShell>();
            var rig = shell != null ? FindRig(shell) : null;
            if (rig == null)
                return false;
            // The expanded panel covers the whole map, so the camera move was not seen (owner feedback 2).
            // Fold it first, as the Fleet tab does, then centre the city. This explicit pan ends a one-tap return (fb8 1).
            if (shell != null)
                shell.ForgetJobReturn();
            if (_expanded && shell != null)
                shell.SetManagementExpanded(false);
            if (shell != null)
                shell.ShowCity(city.Id);
            rig.FocusWorldPoint(MapProjection.Project(city.Latitude, city.Longitude));
            return true;
        }

        float Scale()
        {
            var panel = GetComponentInParent<MapManagementPanel>();
            return panel != null ? panel.PlacedCanvasScale : _scale;
        }

        /// <summary>
        /// The distance in the job title (owner fb8 4: "Ankara → Yalova · 433 km"): the backend's km of the picked
        /// route (the player's tap, the accepted route, else the preselected shortest), else the contract's own
        /// <c>distanceKm</c>. Display only; nothing is computed.
        /// </summary>
        internal static int TitleDistanceKm(MapJobsItem item)
        {
            var chosen = MapDispatch.ChosenIndex(item);
            if (chosen >= 0 && item.RouteOptions[chosen].DistanceKm >= 0)
                return item.RouteOptions[chosen].DistanceKm;
            return item.DistanceKm;
        }

        internal string RouteCopy(MapJobsItem item)
        {
            var origin = CityCopy(item.OriginCityId, OpsContent.JobsOriginUnknown);
            var dest = CityCopy(item.DestinationCityId, OpsContent.JobsDestinationUnknown);
            if (!item.HasOriginCity && !item.HasDestinationCity)
                return origin;
            return origin + " → " + dest;
        }

        string CityCopy(string cityId, string unknownKey)
        {
            if (string.IsNullOrEmpty(cityId) || !MapCities.TryGet(cityId, out _))
                return Line(unknownKey);
            return Line(MapContent.Table, MapContent.CityKey(cityId));
        }

        internal string RewardCopy(MapJobsItem item)
        {
            return MapJobsMoney.TryFormatWhole(item.Reward, item.Currency, item.Scale, LocaleService.CurrentCulture, out var text) ? text : "";
        }

        string QuantityCopy(MapJobsItem item)
        {
            if (!item.HasQuantity)
                return "";
            // FB12: the backend's kg reads as a weight ("14.5 t", "14,5 t"); any other unit keeps grouped digits.
            if (MapCargoCopy.TryWeight(item.Quantity, item.Unit, LocaleService.CurrentCulture, out var weight))
                return weight;
            var thousands = LocaleService.CurrentCode == LocaleCodes.English ? "," : ".";
            var qty = item.Quantity;
            if (MapJobsMoney.TryGroupDigits(qty, thousands, out var grouped))
                qty = grouped;
            if (string.IsNullOrEmpty(item.Unit))
                return qty;
            return qty + " " + item.Unit;
        }

        string CargoCopy(MapJobsItem item)
        {
            if (!item.HasCargo)
                return "";
            var key = MapCargoCopy.NameKey(item.CargoId);
            if (!string.IsNullOrEmpty(key))
            {
                var named = Line(key);
                if (LooksLikeKey(named) || string.IsNullOrEmpty(named))
                    named = Line(OpsContent.JobsCargoUnknown);
                if (!LooksLikeKey(named) && !string.IsNullOrEmpty(named))
                    return named;
            }

            var unknown = Line(OpsContent.JobsCargoUnknown);
            return LooksLikeKey(unknown) ? "" : unknown;
        }

        internal string CargoLine(MapJobsItem item)
        {
            var cargo = CargoCopy(item);
            var qty = QuantityCopy(item);
            if (cargo.Length > 0 && qty.Length > 0)
                return cargo + " · " + qty;
            if (cargo.Length > 0)
                return cargo;
            return qty;
        }

        void ClearDetail()
        {
            _headReward = "";
            _headCountdown = "";
            _headCountdownValue = "";
            _rewardLabelCopy = "";
            _rewardValueCopy = "";
            _bodyCopy = "";
            _bodyNoOfferCopy = "";
            SetText(_detailHeadTail, "");
            SetText(_detailName, "");
            SetText(_detailStatus, "");
            SetText(_detailCargoLabel, "");
            SetText(_detailCargoValue, "");
            SetText(_detailCold, "");
            if (_detailColdIcon != null)
                _detailColdIcon.gameObject.SetActive(false);
            SetText(_detailRewardLabel, "");
            SetText(_detailRewardValue, "");
            SetText(_detailBody, "");
            SetText(_detailBonus, "");
            if (_origin != null)
                _origin.gameObject.SetActive(false);
            if (_destination != null)
                _destination.gameObject.SetActive(false);
            if (_accept != null)
                _accept.gameObject.SetActive(false);
            if (_result != null)
                _result.gameObject.SetActive(false);
            if (_startHold != null)
                _startHold.gameObject.SetActive(false);
            if (_equip != null)
                _equip.gameObject.SetActive(false);
            _equipCount = 0;
            if (_card != null)
                _card.Hide();
        }

        void OnLocaleChanged(Locale locale)
        {
            if (this == null || !isActiveAndEnabled)
                return;
            Refresh();
        }

        void WatchLocalization()
        {
            if (LocaleService.IsReady)
                return;
            var operation = LocalizationSettings.InitializationOperation;
            if (operation.IsDone)
                return;
            if (_watchingLocalization)
                return;
            _watchingLocalization = true;
            _localizationInit = operation;
            _localizationInit.Completed += OnLocalizationInitialized;
        }

        void StopWatchingLocalization()
        {
            if (!_watchingLocalization)
                return;
            _localizationInit.Completed -= OnLocalizationInitialized;
            _watchingLocalization = false;
        }

        void OnLocalizationInitialized(AsyncOperationHandle handle)
        {
            handle.Completed -= OnLocalizationInitialized;
            _watchingLocalization = false;
            if (this != null && isActiveAndEnabled)
                Refresh();
        }

        bool UiIntact()
        {
            if (!Alive(_frame) || !Alive(_frameFill) || !Alive(_catWell) || !Alive(_status) || !Alive(_statusText) || !Alive(_cats) || !Alive(_list)
                || !Alive(_content) || !Alive(_detail) || !Alive(_detailName) || !Alive(_detailStatus)
                || !Alive(_detailCargoLabel) || !Alive(_detailCargoValue) || !Alive(_detailCold) || !Alive(_detailColdIcon)
                || !Alive(_detailRewardLabel) || !Alive(_detailRewardValue) || !Alive(_detailBody) || !Alive(_detailBonus)
                || !Alive(_origin) || !Alive(_originLabel) || !Alive(_destination) || !Alive(_destinationLabel)
                || !Alive(_back) || !Alive(_backLabel) || !Alive(_detailClose) || !Alive(_detailCloseIcon)
                || !Alive(_accept) || !Alive(_acceptLabel)
                || !Alive(_result) || !Alive(_resultLabel)
                || !Alive(_startHold) || !Alive(_startHoldLabel)
                || !Alive(_notice) || !Alive(_noticeText)
                || !Alive(_equip) || !Alive(_equipTitle) || !Alive(_equipDriverTitle) || !Alive(_card) || !Alive(_demoToggle) || !Alive(_demoToggleLabel)
                || !Alive(_detailScroll) || !Alive(_detailScrollRect) || !Alive(_detailContent) || !Alive(_detailSteps)
                || !Alive(_detailHead) || !Alive(_detailHeadTail) || !Alive(_detailOffer) || !Alive(_headPicture)
                || !Alive(_scroll))
                return false;
            for (var i = 0; i < _equipKind.Length; i++)
            {
                if (!Alive(_equipKind[i]) || !Alive(_equipMeta[i]) || !Alive(_equipSelect[i]) || !Alive(_equipSelectLabel[i]))
                    return false;
            }
            for (var i = 0; i < _catButtons.Length; i++)
            {
                if (!Alive(_catButtons[i]) || !Alive(_catLabels[i]))
                    return false;
            }

            for (var i = 0; i < _rows.Length; i++)
            {
                if (!Alive(_rows[i]) || !Alive(_rowTitle[i]) || !Alive(_rowMeta[i]) || !Alive(_rowCold[i])
                    || !Alive(_rowReward[i]) || !Alive(_rowFacts[i]) || !Alive(_rowBonus[i]) || !Alive(_rowMark[i]) || !Alive(_rowPicture[i]))
                    return false;
            }

            return true;
        }

        void TearDownRuntimeUi()
        {
            // The board and the list's way back to it are drawn again with the rest.
            Release(_board != null ? _board.gameObject : null);
            Release(_trucksButton != null ? _trucksButton.gameObject : null);
            _board = null;
            _trucksButton = null;
            _boardOn = false;
            for (var i = 0; i < _catButtons.Length; i++)
            {
                if (_catButtons[i] != null)
                    _catButtons[i].onClick.RemoveAllListeners();
                _catButtons[i] = null;
                _catLabels[i] = null;
            }

            for (var i = 0; i < _rows.Length; i++)
            {
                if (_rows[i] != null)
                    _rows[i].onClick.RemoveAllListeners();
                _rows[i] = null;
                _rowClaim[i] = null;
                _rowClaimText[i] = null;
                _rowClaimId[i] = "";
                _rowTitle[i] = null;
                _rowMeta[i] = null;
                _rowCold[i] = null;
                _rowReward[i] = null;
                _rowFacts[i] = null;
                _rowBonus[i] = null;
                _rowMark[i] = null;
                _rowIds[i] = "";
            }

            if (_origin != null)
                _origin.onClick.RemoveAllListeners();
            if (_destination != null)
                _destination.onClick.RemoveAllListeners();
            if (_back != null)
                _back.onClick.RemoveAllListeners();
            if (_detailClose != null)
                _detailClose.onClick.RemoveAllListeners();
            if (_accept != null)
                _accept.onClick.RemoveAllListeners();
            if (_result != null)
                _result.onClick.RemoveAllListeners();
            if (_startHold != null)
                _startHold.onClick.RemoveAllListeners();
            for (var i = 0; i < _equipKind.Length; i++)
            {
                if (_equipSelect[i] != null)
                    _equipSelect[i].onClick.RemoveAllListeners();
                _equipSelect[i] = null;
                _equipDress[i] = null;
                _equipGlass[i] = null;
                _equipEdge[i] = null;
                _equipIcon[i] = null;
                _equipChosen[i] = false;
                _equipSelectLabel[i] = null;
                _equipKind[i] = null;
                _equipMeta[i] = null;
                _equipIds[i] = "";
            }
            Release(_status != null ? _status.gameObject : null);
            Release(_fixtureMark != null ? _fixtureMark.gameObject : null);
            Release(_cats != null ? _cats.gameObject : null);
            Release(_list != null ? _list.gameObject : null);
            Release(_detail != null ? _detail.gameObject : null);
            if (_demoToggle != null)
                _demoToggle.onClick.RemoveAllListeners();
            Release(_back != null ? _back.gameObject : null);
            Release(_demoToggle != null ? _demoToggle.gameObject : null);
            Release(_notice != null ? _notice.gameObject : null);
            ReleaseState();
            Release(_frame != null ? _frame.gameObject : null);
            _frame = null;
            _frameFill = null;
            _catWell = null;
            _detailLine = null;
            for (var i = 0; i < _catFaces.Length; i++)
                _catFaces[i] = null;
            _rounded.Clear();
            _roundedUnit = -1f;
            _notice = null;
            _noticeBack = null;
            _noticeText = null;
            _noticeKind = AcceptNotice.None;
            _noticeWatching = false;
            _noticeUntil = -1f;
            _card = null;
            _originDress = null;
            _destinationDress = null;
            _acceptDress = null;
            _resultDress = null;
            _backDress = null;
            _demoDress = null;
            _headTailSplit = null;
            _rerouteFollowed = false;
            _demoToggle = null;
            _demoToggleLabel = null;
            _status = null;
            _statusText = null;
            _fixtureMark = null;
            _cats = null;
            _list = null;
            _scroll = null;
            _content = null;
            _detail = null;
            if (_detailScrollRect != null)
                _detailScrollRect.onValueChanged.RemoveListener(OnDetailScrolled);
            _detailScroll = null;
            _detailScrollRect = null;
            _detailContent = null;
            _detailSteps = null;
            _detailHead = null;
            _detailHeadTail = null;
            _detailOffer = null;
            _offerOnSteps = false;
            _compact = false;
            _headShowsReward = false;
            _headShowsCountdown = false;
            _detailLaidOutId = "";
            _detailName = null;
            _detailStatus = null;
            _detailCargoLabel = null;
            _detailCargoValue = null;
            _detailCold = null;
            _detailColdIcon = null;
            _detailRewardLabel = null;
            _detailRewardValue = null;
            _detailBody = null;
            _detailBonus = null;
            _origin = null;
            _originLabel = null;
            _destination = null;
            _destinationLabel = null;
            _back = null;
            _backLabel = null;
            _detailClose = null;
            _detailCloseIcon = null;
            _accept = null;
            _acceptLabel = null;
            _result = null;
            _resultLabel = null;
            _startHold = null;
            _startHoldLabel = null;
            _equip = null;
            _equipTitle = null;
            _equipDriverTitle = null;
            _equipCount = 0;
            _built = false;
        }

        static bool Alive(Object item)
        {
            return item != null;
        }

        static void Release(GameObject item)
        {
            if (item == null)
                return;
            Object.DestroyImmediate(item);
        }

        static string Line(string tableName, string key)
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
            if (string.IsNullOrWhiteSpace(text) || LooksLikeKey(text))
                return string.Empty;
            return text;
        }

        static bool LooksLikeKey(string text)
        {
            return !string.IsNullOrEmpty(text)
                && text.StartsWith("ops.", System.StringComparison.Ordinal);
        }

        static string Field(Text label)
        {
            return label != null ? label.text : "";
        }

        static void SetText(Text label, string value)
        {
            if (label != null)
                label.text = value ?? "";
        }

        static string JoinDetail(params string[] parts)
        {
            var text = "";
            for (var i = 0; i < parts.Length; i++)
                text = AppendLine(text, parts[i]);
            return text;
        }

        static string AppendLine(string text, string line)
        {
            if (string.IsNullOrEmpty(line))
                return text ?? "";
            if (string.IsNullOrEmpty(text))
                return line;
            return text + "\n" + line;
        }

        static bool VisibleText(Text label)
        {
            return label != null && label.gameObject.activeInHierarchy && !string.IsNullOrEmpty(label.text);
        }

        static bool VerticalOverlap(RectTransform a, RectTransform b)
        {
            if (a == null || b == null)
                return false;
            var ra = WorldRect(a);
            var rb = WorldRect(b);
            if (ra.height < 1f || rb.height < 1f)
                return false;
            var overlapX = Mathf.Min(ra.xMax, rb.xMax) - Mathf.Max(ra.xMin, rb.xMin);
            var overlapY = Mathf.Min(ra.yMax, rb.yMax) - Mathf.Max(ra.yMin, rb.yMin);
            return overlapX > 1f && overlapY > 1f;
        }

        static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var min = corners[0];
            var max = corners[2];
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static string Line(string key)
        {
            return Line(OpsContent.Table, key);
        }

        static MapCameraRig FindRig(MapCommandShell shell)
        {
            var roots = shell.gameObject.scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                if (rig != null)
                    return rig;
            }

            return null;
        }

        static RectTransform Host(string name, Transform parent)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        /// <summary>A button in the look of the teammate's secondary button: a card plate with its line, Ink SemiBold text.</summary>
        /// <remarks>
        /// <paramref name="plate"/> false: no plate or line of its own, <see cref="UiButtonDress"/> gives the button its
        /// look and the image only takes the tap.
        /// </remarks>
        Button Action(Transform parent, string name, Font font, out Text label, bool plate = true)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = plate ? MapHudPalette.CardGlass : OverlayWidgets.Clear;
            image.raycastTarget = true;
            if (plate)
            {
                Rounded(image, UiMetrics.RadiusCard);
                Rounded(UiGlass.Outline(item.transform, MapHudPalette.Line, UiMetrics.RadiusCard, UiMetrics.LineWidth, 1f), UiMetrics.RadiusCard);
            }

            var button = item.GetComponent<Button>();
            button.targetGraphic = image;
            label = Label(item.transform, "Label", font, FontStyle.Bold, Ink);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            Inset(label.rectTransform, 6f, 0f, 0f, 6f);
            return button;
        }

        /// <summary>The cold cargo icon (Material Symbols ac_unit), hidden until a cold contract shows it.</summary>
        static Image ColdIcon(Transform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = UiIcons.Get(UiIcons.ColdChain);
            image.color = ColdInk;
            image.preserveAspect = true;
            image.raycastTarget = false;
            item.SetActive(false);
            return image;
        }

        static Text Label(Transform parent, string name, Font font, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            Weight(text, style);
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        static Color Opaque(Color color)
        {
            return new Color(color.r, color.g, color.b, 1f);
        }

        /// <summary>A rounded plate whose corner keeps <paramref name="radiusPoints"/> when the point scale changes.</summary>
        Image Rounded(Image image, float radiusPoints)
        {
            if (image == null)
                return null;
            UiShapes.Round(image, image.sprite != null ? image.sprite : UiShapes.Fill(), radiusPoints);
            _rounded.Add(new KeyValuePair<Image, float>(image, radiusPoints));
            return image;
        }

        /// <summary>Fits the card's glass and every rounded plate to the point scale (once per change of scale).</summary>
        void FitRounded(float unit)
        {
            if (Mathf.Approximately(unit, _roundedUnit))
                return;
            _roundedUnit = unit;
            for (var i = 0; i < _rounded.Count; i++)
            {
                var image = _rounded[i].Key;
                if (image != null)
                    UiShapes.Round(image, image.sprite, _rounded[i].Value * unit);
            }

            UiGlass.Refit(_frame, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, unit);
        }

        /// <summary>
        /// The visual identity's typeface on a Jobs label (owner, 21 Dec: the Fleet pattern, the teammate's type):
        /// heavy text takes Barlow SemiBold with the Normal style, the rest Barlow Regular. Unity's Bold style would
        /// fake the weight (<see cref="UiFonts"/>).
        /// </summary>
        internal static void Weight(Text label, FontStyle style)
        {
            if (label == null)
                return;
            var heavy = style == FontStyle.Bold || style == FontStyle.BoldAndItalic;
            label.font = UiFonts.For(heavy);
            label.fontStyle = style == FontStyle.BoldAndItalic || style == FontStyle.Italic ? FontStyle.Italic : FontStyle.Normal;
        }

        static void Inset(RectTransform rect, float left, float bottom, float top, float right)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
