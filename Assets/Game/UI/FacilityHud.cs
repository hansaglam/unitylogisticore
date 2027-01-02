using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Facility HUD over the 3D scene, inside the facility shell's overlay canvas, in the same glass as the
    /// map screen: the ramp summary over all ramps at the top left ("Ramps · 2" / "1 loading · 1 free"; a
    /// source without per-ramp data keeps the single-ramp status Free / Arriving / Loading / Departing),
    /// one short label above each ramp door (a glass pill with a status dot: "R1 · 78%", muted "R2 · Free"
    /// when no truck is there; each anchored to its own door, never overlapping or clipped: a label with
    /// no room at its door hides, free ramps first, see <see cref="FacilityHudLayout.LayoutGauges"/>), the
    /// same pill above the ramp slot under construction ("Building · 42%", refreshed every
    /// <see cref="ConstructionRefreshSeconds"/>; the time left is in the build panel's chip), and the active
    /// shipment as one row at the top right ("General cargo · Ankara") that a tap opens into the full
    /// card. It only reads an <see cref="IFacilityHudSource"/> and, for the construction label, an
    /// <see cref="IFacilityBuildSource"/>; with no source bound it shows the ramp as free and no shipment.
    /// Everything stays in the band between the top bar and the tab bar and, but for the shipment row
    /// while there is a shipment to open, takes no touches, so the facility gestures keep working
    /// underneath. World labels keep clear of the rects the shell passes in <see cref="SetAvoidRects"/>
    /// (the build panel's buttons and panels), of the HUD's own panels and of each other; a label's text
    /// is rewritten only when what it says changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityHud : MonoBehaviour
    {
        public const string ObjectName = "FacilityHud";
        public const string RampName = "FacilityRampStatus";
        public const string CardName = "FacilityShipmentCard";
        public const string GaugeNamePrefix = "FacilityRampGauge";
        public const string ConstructionName = "FacilityConstructionLabel";

        /// <summary>Gauges the HUD has: v3 facilities have 2..5 ramps.</summary>
        public const int MaxRamps = 5;

        /// <summary>How often the construction label's percent and remaining time are rewritten.</summary>
        public const float ConstructionRefreshSeconds = 2f;

        /// <summary>The most outside rects (build panel surfaces) the world labels keep clear of.</summary>
        public const int MaxAvoidRects = 12;

        const int KindNone = -1;
        const int KindFree = 0;
        const int KindDocking = 1;
        const int KindWaiting = 3;
        const int KindLoading = 2;

        const float RampIconGapPoints = 8f;
        const float RampDotGapPoints = 6f;
        const float CardGapPoints = 6f;
        const float CardBadgePadPoints = 6f;
        const float CardLabelPoints = 84f;
        const float CardRowsTopPoints = 2f;
        const float LabelPadPoints = 8f;
        const float LabelGapPoints = 5f;

        /// <summary>A world-anchored label: one ramp gauge, or the construction label. A glass pill with a status dot.</summary>
        sealed class WorldLabel
        {
            public RectTransform Rect;
            public Text Line;
            public Image Dot;
            public bool Shown;
            public Rect Screen;
            public float Box;
            public int Kind = KindNone;
            public int Number = -1;
            public int Percent = -1;
            public string Text = string.Empty;
        }

        static readonly string[] RowKeys =
        {
            OpsContent.FacilityShipmentContract,
            OpsContent.FacilityShipmentCargo,
            OpsContent.FacilityShipmentDestination,
            OpsContent.FacilityShipmentAmount
        };

        IFacilityHudSource _source;
        FacilityDemoHudSource _demo;
        Camera _camera;

        RectTransform _ramp;
        Image _rampIcon;
        Text _rampTitle;
        Text _rampState;
        Image _rampPip;

        RectTransform _card;
        Image _cardFill;
        Button _cardButton;
        Image _cardIcon;
        Text _cardTitle;
        Text _cardSummary;
        Image _cardDemoPlate;
        Text _cardDemo;
        Image _cardCold;
        Image _cardChevron;
        Image _cardRule;
        Text _cardEmpty;
        readonly Text[] _rowLabel = new Text[FacilityHudLayout.CardRows];
        readonly Text[] _rowValue = new Text[FacilityHudLayout.CardRows];

        readonly WorldLabel[] _gauges = new WorldLabel[MaxRamps];
        WorldLabel _site;
        IFacilityBuildSource _build;
        string _siteId = string.Empty;
        float _siteClock;
        bool _siteDirty = true;

        readonly Rect[] _avoid = new Rect[MaxAvoidRects];
        int _avoidCount;
        readonly Rect[] _blocked = new Rect[MaxAvoidRects + MaxRamps + 3 + MaxRamps];
        readonly Vector3[] _truckCorners = new Vector3[8];
        readonly Rect[] _fixed = new Rect[MaxAvoidRects + 2];
        readonly Vector3[] _doorPoints = new Vector3[MaxRamps];
        readonly FacilityHudRamp[] _ramps = new FacilityHudRamp[MaxRamps];
        readonly bool[] _rampKnown = new bool[MaxRamps];
        readonly Rect[] _gaugeRects = new Rect[MaxRamps];
        readonly bool[] _gaugeShown = new bool[MaxRamps];
        readonly float[] _gaugeWidths = new float[MaxRamps];
        readonly int[] _gaugeOrder = new int[MaxRamps];
        readonly int[] _gaugePriority = new int[MaxRamps];

        // The ramp summary shown: ramps, loading, docking (-1 = the single-ramp status).
        int _summaryRamps = -1;
        int _summaryLoading;
        int _summaryDocking;
        int _summaryWaiting;
        readonly string[] _summaryParts = new string[4];

        FacilityHudLayout.Metrics _metrics;
        float _screenWidth;
        float _screenHeight;
        bool _built;
        bool _placed;
        bool _listening;
        bool _copyDirty = true;

        FacilityHudDockState _shownState = FacilityHudDockState.Free;
        int _shownPercent = -1;
        bool _shownShipment;
        bool _shownDemo;
        FacilityHudShipment _shipment;
        bool _cardFull;
        bool _expanded;
        float _unit = 1f;

        public IFacilityHudSource Source => _source;

        /// <summary>True while the build panel covers the frame and the shipment card is hidden.</summary>
        public bool ShipmentHidden => _card != null && !_card.gameObject.activeSelf;
        public FacilityDemoHudSource Demo => _demo;
        public Camera BoundCamera => _camera;
        public FacilityHudLayout.Metrics Metrics => _metrics;

        public FacilityHudDockState ShownState => _shownState;
        public string RampTitleText => _rampTitle != null ? _rampTitle.text : string.Empty;
        public string RampStateText => _rampState != null ? _rampState.text : string.Empty;
        public string CardTitleText => _cardTitle != null ? _cardTitle.text : string.Empty;
        public string CardEmptyText => _cardEmpty != null && _cardEmpty.gameObject.activeSelf ? _cardEmpty.text : string.Empty;
        public string DemoText => _cardDemo != null && _cardDemo.gameObject.activeSelf ? _cardDemo.text : string.Empty;
        public bool HasShipmentShown => _shownShipment;

        /// <summary>True while the shipment card shows the cold cargo icon in its header.</summary>
        public bool ColdIconVisible => _cardCold != null && _cardCold.gameObject.activeSelf;
        internal RectTransform CardRect => _card;
        internal RectTransform ColdIconRect => _cardCold != null ? (RectTransform)_cardCold.transform : null;
        internal RectTransform CardTitleRect => _cardTitle != null ? _cardTitle.rectTransform : null;
        internal RectTransform CardSummaryRect => _cardSummary != null ? _cardSummary.rectTransform : null;
        internal RectTransform CardDemoRect => _cardDemo != null ? _cardDemo.rectTransform : null;
        public int LoadPercent => _shownPercent;
        public Rect RampScreenRect => ScreenRect(_ramp);
        public bool RampHidden => _ramp != null && !_ramp.gameObject.activeSelf;

        /// <summary>The build source the construction label reads; null when none is bound.</summary>
        public IFacilityBuildSource BuildSource => _build;

        /// <summary>Ramps the summary counts; 0 while the single-ramp status shows (no per-ramp data).</summary>
        public int SummaryRamps => _summaryRamps < 0 ? 0 : _summaryRamps;
        public int SummaryLoading => _summaryRamps < 0 ? 0 : _summaryLoading;
        public int SummaryDocking => _summaryRamps < 0 ? 0 : _summaryDocking;
        public int SummaryWaiting => _summaryRamps < 0 ? 0 : _summaryWaiting;
        public int SummaryFree => _summaryRamps < 0 ? 0 : Mathf.Max(0, _summaryRamps - _summaryLoading - _summaryDocking - _summaryWaiting);

        public bool GaugeVisible(int index)
        {
            return index >= 0 && index < _gauges.Length && _gauges[index] != null && _gauges[index].Rect.gameObject.activeSelf;
        }

        public string GaugeText(int index) => GaugeVisible(index) ? _gauges[index].Line.text : string.Empty;
        public Rect GaugeScreenRect(int index) => GaugeVisible(index) ? _gauges[index].Screen : default;
        public Color GaugeColor(int index) => GaugeVisible(index) ? _gauges[index].Line.color : Color.clear;

        /// <summary>The status dot beside the gauge's text: cyan while a truck is at the ramp, muted when it is free.</summary>
        public Color GaugeDotColor(int index) => GaugeVisible(index) ? _gauges[index].Dot.color : Color.clear;

        /// <summary>The whole percent the gauge shows; -1 while it shows no percent (free or docking).</summary>
        public int GaugePercent(int index) => GaugeVisible(index) && _gauges[index].Kind == KindLoading ? _gauges[index].Percent : -1;

        public bool ConstructionVisible => _site != null && _site.Rect.gameObject.activeSelf;
        public string ConstructionText => ConstructionVisible ? _site.Line.text : string.Empty;
        public Rect ConstructionScreenRect => ConstructionVisible ? _site.Screen : default;

        /// <summary>How many times a world label's text was written; tests check text is not rewritten every frame.</summary>
        internal int LabelWrites { get; private set; }
        public Rect CardScreenRect => ScreenRect(_card);

        /// <summary>True while the shipment summary is open and shows its four detail rows.</summary>
        public bool ShipmentExpanded => _expanded && _shownShipment;

        /// <summary>The closed summary's line ("General cargo · Ankara"); empty while open or with no shipment.</summary>
        public string ShipmentSummaryText => _cardSummary != null && _cardSummary.gameObject.activeSelf ? _cardSummary.text : string.Empty;

        /// <summary>The summary row itself: the one part of the HUD that takes a tap, and only while a shipment shows.</summary>
        internal Button ShipmentButton => _cardButton;

        public string RowLabelText(int index)
        {
            return index >= 0 && index < _rowLabel.Length && _rowLabel[index] != null && _rowLabel[index].gameObject.activeSelf
                ? _rowLabel[index].text
                : string.Empty;
        }

        public string RowValueText(int index)
        {
            return index >= 0 && index < _rowValue.Length && _rowValue[index] != null && _rowValue[index].gameObject.activeSelf
                ? _rowValue[index].text
                : string.Empty;
        }

        /// <summary>Every text the HUD draws, for the minimum-size and no-key checks.</summary>
        public Text[] Texts => GetComponentsInChildren<Text>(true);

        public static FacilityHud Attach(RectTransform root, Font font)
        {
            if (root == null)
                return null;

            var existing = root.GetComponentInChildren<FacilityHud>(true);
            if (existing != null)
                return existing;

            var item = new GameObject(ObjectName, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(root, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var hud = item.AddComponent<FacilityHud>();
            hud.Build();
            return hud;
        }

        /// <summary>
        /// Points the HUD at a source and the camera that renders the truck. A later call replaces
        /// both, which is how the simulation's adapter takes over from the demo.
        /// </summary>
        public void Bind(IFacilityHudSource source, Camera camera)
        {
            _source = source;
            _demo = source as FacilityDemoHudSource;
            _camera = camera;
            _copyDirty = true;
            Refresh();
        }

        /// <summary>
        /// Hides the shipment card while the build panel's tray, placement bar or confirm covers the
        /// frame; the ramp status and the truck label stay.
        /// </summary>
        public void SetShipmentHidden(bool hidden)
        {
            if (_card != null && _card.gameObject.activeSelf == hidden)
                _card.gameObject.SetActive(!hidden);
        }

        /// <summary>
        /// Hides the ramp summary while an open panel reaches over it (the staff panel on a low, notched phone): a summary
        /// that is cut in half tells nothing. The signs over the ramps stay.
        /// </summary>
        public void SetRampHidden(bool hidden)
        {
            if (_ramp != null && _ramp.gameObject.activeSelf == hidden)
                _ramp.gameObject.SetActive(!hidden);
        }

        /// <summary>
        /// Opens the shipment summary into the full card (contract, cargo, destination, amount) or closes
        /// it back to its one row. With no shipment there is nothing to open.
        /// </summary>
        public void SetShipmentExpanded(bool expanded)
        {
            expanded = expanded && _shownShipment;
            if (_expanded == expanded)
                return;

            _expanded = expanded;
            _copyDirty = true;
            Refresh();
        }

        /// <summary>A tap on the shipment summary: open if closed, closed if open.</summary>
        public void ToggleShipment()
        {
            SetShipmentExpanded(!_expanded);
        }

        /// <summary>
        /// The build source whose active construction gets the world label above its slot; null hides
        /// it. The shell passes the source the build panel shows (the adapter, or the demo).
        /// </summary>
        public void BindBuild(IFacilityBuildSource source)
        {
            if (ReferenceEquals(source, _build))
                return;

            _build = source;
            _siteId = string.Empty;
            _siteDirty = true;
        }

        /// <summary>
        /// Screen rects (pixels) the ramp gauges and the construction label keep clear of: the build
        /// panel's buttons and panels. Copied (at most <see cref="MaxAvoidRects"/>); nothing is kept.
        /// </summary>
        public void SetAvoidRects(Rect[] rects, int count)
        {
            var n = rects == null ? 0 : Mathf.Clamp(count, 0, Mathf.Min(rects.Length, _avoid.Length));
            for (var i = 0; i < n; i++)
                _avoid[i] = rects[i];
            _avoidCount = n;
        }

        /// <summary>
        /// The ramp (0-based) whose jammed door has a moment mark in its label's place, −1 for none: the ramp card still says
        /// what the ramp does, and the label is back once the door is mended.
        /// </summary>
        internal int JammedRamp { get; set; } = -1;

        /// <summary>Where the label of a ramp stands, or would stand while the ramp is <see cref="JammedRamp"/>.</summary>
        internal bool TryLabelPlace(int ramp, out Rect screen)
        {
            var known = ramp >= 0 && ramp < _gauges.Length && _gauges[ramp] != null && _gaugeShown[ramp];
            screen = known ? _gauges[ramp].Screen : default;
            return known;
        }

        /// <summary>Adds the screen rects of what the HUD shows now (summary, shipment, gauges, construction label); returns the new count.</summary>
        internal int CollectLabels(Rect[] into, int count)
        {
            if (into == null || !_placed)
                return count;
            if (_ramp != null && _ramp.gameObject.activeSelf && count < into.Length)
                into[count++] = ScreenRect(_ramp);
            if (_card != null && _card.gameObject.activeSelf && count < into.Length)
                into[count++] = ScreenRect(_card);
            for (var i = 0; i < _gauges.Length && count < into.Length; i++)
            {
                if (GaugeVisible(i))
                    into[count++] = _gauges[i].Screen;
            }

            if (ConstructionVisible && count < into.Length)
                into[count++] = _site.Screen;
            return count;
        }

        public FacilityDemoHudSource BindDemo(Transform truck, Camera camera)
        {
            var demo = new FacilityDemoHudSource(truck);
            Bind(demo, camera);
            return demo;
        }

        void Awake()
        {
            Build();
        }

        void OnEnable()
        {
            Listen();
            _copyDirty = true;
        }

        void OnDisable()
        {
            Unlisten();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            Tick(Time.deltaTime);
        }

        /// <summary>One frame: advances the demo clock if the demo is bound, then refreshes.</summary>
        public void Tick(float deltaTime)
        {
            if (_demo != null && ReferenceEquals(_source, _demo))
                _demo.Advance(deltaTime);
            if (deltaTime > 0f && !float.IsInfinity(deltaTime))
            {
                _siteClock += deltaTime;
                if (_siteClock >= ConstructionRefreshSeconds)
                {
                    _siteClock = 0f;
                    _siteDirty = true;
                }
            }

            Refresh();
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            Build();
            _metrics = FacilityHudLayout.Evaluate(screenWidth, screenHeight, safeArea);
            _screenWidth = Mathf.Max(1f, screenWidth);
            _screenHeight = Mathf.Max(1f, screenHeight);
            _unit = Mathf.Max(0.01f, _metrics.Canvas(1f));
            _placed = true;
            Refit();
            PlaceRamp();
            PlaceCard(_cardFull);
            for (var i = 0; i < _gauges.Length; i++)
                PlaceLabelContent(_gauges[i], _metrics.GaugeSize);
            PlaceLabelContent(_site, _metrics.SiteSize);
            // Lines clipped for the old size are written again at full length, then clipped anew.
            _copyDirty = true;
            Refresh();
        }

        public void Refresh()
        {
            if (!_built)
                return;

            var state = _source != null ? _source.DockState : FacilityHudDockState.Free;
            var percent = FacilityHudLayout.Percent(_source != null ? _source.LoadProgress : 0f);
            var shipment = default(FacilityHudShipment);
            var hasShipment = _source != null && _source.TryGetShipment(out shipment) && !shipment.IsEmpty;
            var demo = _source != null && _source.IsDemo;
            var summaryChanged = ReadRamps();

            if (_copyDirty
                || summaryChanged
                || state != _shownState
                || hasShipment != _shownShipment
                || demo != _shownDemo
                || (hasShipment && !SameShipment(shipment, _shipment)))
            {
                _shownState = state;
                _shownShipment = hasShipment;
                _shownDemo = demo;
                _shipment = hasShipment ? shipment : default;
                _copyDirty = !PresentCopy();
                _shownPercent = -1;
            }

            if (percent != _shownPercent)
                _shownPercent = percent;

            PlaceWorldLabels();
        }

        void Build()
        {
            if (_built)
                return;

            _built = true;
            var root = (RectTransform)transform;

            _ramp = Glass(root, RampName, UiMetrics.RadiusChip, out _);
            _rampIcon = UiGlass.Icon(_ramp, "Icon", UiIcons.Warehouse, UiMetrics.IconRow, MapHudPalette.InkSecondary, 1f);
            _rampTitle = Line(_ramp, "Title", UiType.Label);
            _rampState = Line(_ramp, "State", UiType.Body);
            _rampPip = Dot(_ramp, "Pip", MapHudPalette.InkMuted);

            _card = Glass(root, CardName, UiMetrics.RadiusChip, out _cardFill);
            _cardButton = _card.gameObject.AddComponent<Button>();
            _cardButton.targetGraphic = _cardFill;
            _cardButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _cardButton.interactable = false;
            _cardButton.onClick.AddListener(ToggleShipment);
            _cardIcon = UiGlass.Icon(_card, "Icon", UiIcons.Contracts, UiMetrics.IconRow, MapHudPalette.InkSecondary, 1f);
            _cardTitle = Line(_card, "Title", UiType.Label);
            _cardSummary = Line(_card, "Summary", UiType.Body);
            UiGlass.Badge(_card, "DemoPlate", 1f, out _cardDemoPlate);
            _cardDemo = Line(_cardDemoPlate.transform, "Demo", UiType.Badge);
            _cardDemo.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_cardDemo.rectTransform);
            _cardDemo.gameObject.SetActive(false);
            _cardDemoPlate.gameObject.SetActive(false);
            _cardCold = UiGlass.Icon(_card, "Cold", UiIcons.ColdChain, UiMetrics.IconInline, MapHudPalette.Ice, 1f);
            _cardCold.enabled = _cardCold.sprite != null;
            _cardCold.gameObject.SetActive(false);
            _cardChevron = UiGlass.Icon(_card, "Chevron", UiIcons.ChevronDown, UiMetrics.IconRow, MapHudPalette.InkMuted, 1f);
            _cardChevron.gameObject.SetActive(false);
            _cardRule = OverlayWidgets.Image(_card, "Rule", MapHudPalette.LineQuiet, false, false);
            _cardRule.gameObject.SetActive(false);
            _cardEmpty = Line(_card, "Empty", UiType.Body);
            _cardEmpty.color = MapHudPalette.InkSecondary;
            for (var i = 0; i < FacilityHudLayout.CardRows; i++)
            {
                _rowLabel[i] = Line(_card, "Label" + i, UiType.Label);
                _rowValue[i] = Line(_card, "Value" + i, UiType.Body);
                _rowValue[i].alignment = TextAnchor.MiddleRight;
                _rowLabel[i].gameObject.SetActive(false);
                _rowValue[i].gameObject.SetActive(false);
            }

            for (var i = 0; i < _gauges.Length; i++)
                _gauges[i] = MakeWorldLabel(root, GaugeNamePrefix + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            _site = MakeWorldLabel(root, ConstructionName);
            _cardEmpty.gameObject.SetActive(false);
        }

        void Listen()
        {
            if (_listening)
                return;

            LocalizationSettings.SelectedLocaleChanged += OnLocale;
            _listening = true;
        }

        void Unlisten()
        {
            if (!_listening)
                return;

            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            _listening = false;
        }

        void OnLocale(Locale locale)
        {
            _copyDirty = true;
            ResetWorldText();
            if (this != null && isActiveAndEnabled)
                Refresh();
        }

        /// <summary>
        /// Reads every ramp once into the HUD's own arrays (no allocation) and counts the summary.
        /// True when the counts the summary shows changed, so its text is rewritten only then.
        /// </summary>
        bool ReadRamps()
        {
            var count = _source != null ? Mathf.Clamp(_source.RampCount, 0, MaxRamps) : 0;
            var loading = 0;
            var docking = 0;
            var waiting = 0;
            for (var i = 0; i < MaxRamps; i++)
            {
                _rampKnown[i] = i < count && _source.TryGetRamp(i, out _ramps[i]);
                if (!_rampKnown[i] || !_ramps[i].HasTruck)
                    continue;
                if (_ramps[i].Docking)
                    docking++;
                else if (_ramps[i].Waiting)
                    waiting++;
                else
                    loading++;
            }

            var ramps = count > 0 ? count : -1;
            if (ramps == _summaryRamps && loading == _summaryLoading && docking == _summaryDocking && waiting == _summaryWaiting)
                return false;

            _summaryRamps = ramps;
            _summaryLoading = loading;
            _summaryDocking = docking;
            _summaryWaiting = waiting;
            return true;
        }

        /// <summary>Writes every localized line. False while the tables are not loaded yet.</summary>
        /// <summary>Writes every localized line. False while the tables are not loaded yet.</summary>
        bool PresentCopy()
        {
            string title;
            string state;
            if (_summaryRamps > 0)
            {
                // Counts after or before a label, never a plural noun: "Ramps · 2", "1 loading · 1 free".
                var culture = LocaleService.CurrentCulture;
                title = Format(Lookup(OpsContent.Table, OpsContent.FacilityRampsTitle), _summaryRamps.ToString("N0", culture), string.Empty);
                state = SummaryState(culture);
                _rampPip.color = _summaryLoading > 0 || _summaryDocking > 0 || _summaryWaiting > 0 ? MapHudPalette.Cyan : MapHudPalette.InkMuted;
            }
            else
            {
                title = Lookup(OpsContent.Table, OpsContent.FacilityRampTitle);
                state = Lookup(OpsContent.Table, StateKey(_shownState));
                _rampPip.color = StateColor(_shownState);
            }

            _rampTitle.text = title;
            _rampState.text = state;
            PlaceRamp();

            if (!_shownShipment)
                _expanded = false;
            var full = _shownShipment && _expanded;
            _cardTitle.text = Lookup(OpsContent.Table, OpsContent.FacilityShipmentTitle);
            _cardDemo.text = _shownDemo ? Lookup(OpsContent.Table, OpsContent.FacilityDemo) : string.Empty;
            var demo = _shownDemo && _cardDemo.text.Length > 0;
            _cardDemo.gameObject.SetActive(demo);
            _cardDemoPlate.gameObject.SetActive(demo);
            // No load, but the player's truck stands at a ramp: "Ramps are empty" would deny what the yard shows.
            _cardEmpty.text = _shownShipment ? string.Empty
                : Lookup(OpsContent.Table, SummaryWaiting > 0 ? OpsContent.FacilityInfoWaiting : OpsContent.FacilityShipmentNone);
            _cardEmpty.gameObject.SetActive(!_shownShipment);
            _cardSummary.text = _shownShipment && !full ? SummaryLine() : string.Empty;
            _cardSummary.gameObject.SetActive(_shownShipment && !full);
            for (var i = 0; i < FacilityHudLayout.CardRows; i++)
            {
                _rowLabel[i].gameObject.SetActive(full);
                _rowValue[i].gameObject.SetActive(full);
                // Written while the row is closed too, so opening it shows the detail in the same frame.
                _rowLabel[i].text = _shownShipment ? Lookup(OpsContent.Table, RowKeys[i]) : string.Empty;
                _rowValue[i].text = _shownShipment ? RowValue(i) : string.Empty;
            }

            _cardRule.gameObject.SetActive(full);
            _cardChevron.gameObject.SetActive(_shownShipment);
            _cardChevron.sprite = UiIcons.Get(full ? UiIcons.ChevronUp : UiIcons.ChevronDown);
            _cardChevron.enabled = _cardChevron.sprite != null;
            // Only a shipment can be opened: with none the chip takes no touches, like the rest of the HUD.
            _cardFill.raycastTarget = _shownShipment;
            _cardButton.interactable = _shownShipment;
            _cardCold.gameObject.SetActive(_shownShipment && _shipment.ColdChain && _cardCold.sprite != null);
            _cardFull = full;
            PlaceCard(_cardFull);
            return title.Length > 0 && state.Length > 0;
        }

        /// <summary>The closed row's line: "General cargo · Ankara". The cold mark is the icon beside the title.</summary>
        string SummaryLine()
        {
            var cargo = Named(OpsContent.Table, _shipment.CargoKey, _shipment.CargoLabel, OpsContent.JobsCargoUnknown);
            var destination = DestinationText(_shipment);
            return cargo.Length == 0 ? destination : destination.Length == 0 ? cargo : cargo + " · " + destination;
        }

        /// <summary>"1 loading · 1 free": only the kinds there are, loading first; empty while the tables load.</summary>
        string SummaryState(System.Globalization.CultureInfo culture)
        {
            var free = Mathf.Max(0, _summaryRamps - _summaryLoading - _summaryDocking - _summaryWaiting);
            var n = 0;
            n = Part(n, _summaryLoading, OpsContent.FacilityRampsLoading, culture);
            n = Part(n, _summaryDocking, OpsContent.FacilityRampsDocking, culture);
            n = Part(n, _summaryWaiting, OpsContent.FacilityRampsWaiting, culture);
            n = Part(n, free, OpsContent.FacilityRampsFree, culture);
            // Wrapped for the widest the chip can be; the chip then hugs what came out.
            var width = _placed
                ? _metrics.Ramp.width / _metrics.CanvasScale - FacilityHudLayout.RampTextInsetPoints * _unit
                : 0f;
            return FacilityHudLayout.WrapParts(_summaryParts, n, UiType.Body.FontSize(_unit), width, FacilityHudLayout.SummaryLines);
        }

        int Part(int n, int count, string key, System.Globalization.CultureInfo culture)
        {
            if (count <= 0 || n >= _summaryParts.Length)
                return n;

            var part = Format(Lookup(OpsContent.Table, key), count.ToString("N0", culture), string.Empty);
            if (part.Length == 0)
                return n;

            _summaryParts[n] = part;
            return n + 1;
        }

        string RowValue(int index)
        {
            switch (index)
            {
                case 0:
                    return _shipment.ContractId;
                case 1:
                    return CargoText(_shipment);
                case 2:
                    return DestinationText(_shipment);
                default:
                    return AmountText(_shipment);
            }
        }

        internal static string CargoText(FacilityHudShipment shipment)
        {
            var cargo = Named(OpsContent.Table, shipment.CargoKey, shipment.CargoLabel, OpsContent.JobsCargoUnknown);
            if (!shipment.ColdChain)
                return cargo;
            // Cold cargo: "Food · Cold cargo" (the header icon marks it too).
            var coldLabel = Lookup(OpsContent.Table, OpsContent.ColdChain);
            return coldLabel.Length == 0 ? cargo : cargo.Length == 0 ? coldLabel : cargo + " · " + coldLabel;
        }

        internal static string DestinationText(FacilityHudShipment shipment)
        {
            return Named(MapContent.Table, shipment.DestinationKey, shipment.DestinationLabel, OpsContent.JobsDestinationUnknown);
        }

        internal static string AmountText(FacilityHudShipment shipment)
        {
            var culture = LocaleService.CurrentCulture;
            // FB12: a backend shipment's kg reads as a weight ("14.5 t", "14,5 t"), like the job card.
            if (shipment.AmountInKilograms)
                return MapCargoCopy.Weight(shipment.Amount, culture);
            var amount = shipment.Amount.ToString("N0", culture);
            // Number first in all three languages: "24 units", "24 birim", "24 Einheiten".
            var units = Lookup(OpsContent.Table, OpsContent.FacilityShipmentUnits);
            return units.Length > 0 ? amount + " " + units : amount;
        }

        static string Named(string table, string key, string label, string unknownKey)
        {
            var text = string.IsNullOrEmpty(key) ? string.Empty : Lookup(table, key);
            if (text.Length > 0)
                return text;
            if (!string.IsNullOrEmpty(label))
                return label;
            return Lookup(OpsContent.Table, unknownKey);
        }

        /// <summary>
        /// The ramp chip hugs its text inside the room the layout gives it (<see cref="FacilityHudLayout.Metrics.Ramp"/>),
        /// from the top left: one line of counts makes it a touch row high, two lines the full height.
        /// </summary>
        void PlaceRamp()
        {
            if (!_placed || _ramp == null)
                return;

            var u = _unit;
            var scale = _metrics.CanvasScale;
            var room = _metrics.Ramp;
            var pad = UiMetrics.PanelPad * u;
            var icon = UiMetrics.IconRow * u;
            var dot = UiMetrics.StatusDot * u;
            var left = pad + icon + RampIconGapPoints * u;
            var stateLeft = left + dot + RampDotGapPoints * u;
            _rampTitle.fontSize = UiType.Label.FontSize(u);
            _rampState.fontSize = UiType.Body.FontSize(u);
            var titleH = UiType.Label.LineHeight(u);
            var lineH = UiType.Body.LineHeight(u);
            var lines = _rampState.text.IndexOf('\n') >= 0 ? FacilityHudLayout.SummaryLines : 1;

            var maxW = room.width / scale;
            // One unit of slack: the clip measures the same line again and must not find it a hair too long.
            var want = Mathf.Ceil(Mathf.Max(left + _rampTitle.preferredWidth, stateLeft + _rampState.preferredWidth) + pad) + 1f;
            var width = Mathf.Min(maxW, Mathf.Max(want, Mathf.Min(maxW, FacilityHudLayout.RampMinWidthPoints * u)));
            var height = Mathf.Min(room.height / scale, (lines > 1 ? FacilityHudLayout.RampHeightPoints : FacilityHudLayout.RampRowPoints) * u);
            _ramp.anchoredPosition = new Vector2(room.x / scale, room.yMax / scale - height);
            _ramp.sizeDelta = new Vector2(width, height);

            var block = titleH + lineH * lines;
            var top = Mathf.Max(0f, (height - block) * 0.5f);
            Anchor((RectTransform)_rampIcon.transform, new Vector2(0f, 0.5f), new Vector2(pad, 0f), new Vector2(icon, icon));
            Row(_rampTitle.rectTransform, left, pad, top, titleH);
            Row(_rampState.rectTransform, stateLeft, pad, top + titleH, lineH * lines);
            var pip = _rampPip.rectTransform;
            pip.anchorMin = new Vector2(0f, 1f);
            pip.anchorMax = new Vector2(0f, 1f);
            pip.pivot = new Vector2(0f, 0.5f);
            pip.sizeDelta = new Vector2(dot, dot);
            pip.anchoredPosition = new Vector2(left, -(top + titleH + lineH * 0.5f));
            ClipRamp();
        }

        /// <summary>
        /// The shipment summary: one row (title over "cargo · destination") at the top right. Open, the same
        /// glass grows downward and shows the four detail rows under the title.
        /// </summary>
        void PlaceCard(bool full)
        {
            if (!_placed || _card == null)
                return;

            Place(_card, full ? _metrics.Card : _metrics.CardEmpty);
            var u = _unit;
            var pad = _metrics.Canvas(FacilityHudLayout.CardPadPoints);
            var header = Mathf.Min(_metrics.Canvas(FacilityHudLayout.CardHeaderPoints), _card.sizeDelta.y);
            var row = _metrics.Canvas(FacilityHudLayout.CardRowPoints);
            var icon = UiMetrics.IconRow * u;
            var width = _card.sizeDelta.x;
            _cardTitle.fontSize = (full ? UiType.Body : UiType.Label).FontSize(u);
            _cardTitle.color = full ? MapHudPalette.Ink : UiType.Label.Color;
            _cardSummary.fontSize = UiType.Body.FontSize(u);
            _cardEmpty.fontSize = UiType.Body.FontSize(u);
            _cardDemo.fontSize = UiType.Badge.FontSize(u);

            var iconRect = (RectTransform)_cardIcon.transform;
            iconRect.anchorMin = new Vector2(0f, 1f);
            iconRect.anchorMax = new Vector2(0f, 1f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(icon, icon);
            iconRect.anchoredPosition = new Vector2(pad, -header * 0.5f);

            // From the right edge inward: the open/close chevron, the demo badge, the cold cargo icon.
            var right = pad;
            var chevron = (RectTransform)_cardChevron.transform;
            chevron.anchorMin = new Vector2(1f, 1f);
            chevron.anchorMax = new Vector2(1f, 1f);
            chevron.pivot = new Vector2(1f, 0.5f);
            chevron.sizeDelta = new Vector2(icon, icon);
            chevron.anchoredPosition = new Vector2(-right, -header * 0.5f);
            if (_cardChevron.gameObject.activeSelf)
                right += icon + CardGapPoints * u;

            var titleH = UiType.Label.LineHeight(u);
            var lineH = UiType.Body.LineHeight(u);
            var top = full ? Mathf.Max(0f, (header - lineH) * 0.5f) : Mathf.Max(0f, (header - titleH - lineH) * 0.5f);
            var titleRow = full ? lineH : titleH;

            // The demo badge shares the title's line, closed with its lower edge on it, so the summary under it runs on to
            // the chevron.
            var summaryRight = right;
            var demo = _cardDemo.gameObject.activeSelf;
            var demoW = demo ? _cardDemo.preferredWidth + CardBadgePadPoints * 2f * u : 0f;
            var plate = _cardDemoPlate.rectTransform;
            plate.anchorMin = new Vector2(1f, 1f);
            plate.anchorMax = new Vector2(1f, 1f);
            plate.pivot = new Vector2(1f, 0.5f);
            plate.sizeDelta = new Vector2(demoW, UiMetrics.BadgeHeight * u);
            plate.anchoredPosition = new Vector2(-right, -(top + (full ? titleRow : titleRow * 2f - plate.sizeDelta.y) * 0.5f));
            if (demo)
                right += demoW + CardGapPoints * u;

            var left = pad + icon + RampIconGapPoints * u;

            // Cold cargo: an ac_unit icon on the title's line, before the demo badge.
            var cold = _cardCold.gameObject.activeSelf;
            var coldSize = UiMetrics.IconInline * u;
            var coldRect = (RectTransform)_cardCold.transform;
            coldRect.anchorMin = new Vector2(1f, 1f);
            coldRect.anchorMax = new Vector2(1f, 1f);
            coldRect.pivot = new Vector2(1f, 0.5f);
            coldRect.sizeDelta = new Vector2(coldSize, coldSize);
            coldRect.anchoredPosition = new Vector2(-right, -(top + titleRow * 0.5f));
            Row(_cardTitle.rectTransform, left, right + (cold ? coldSize + CardGapPoints * u : 0f), top, titleRow);
            Row(_cardSummary.rectTransform, left, summaryRight, top + titleH, lineH);
            Row(_cardEmpty.rectTransform, left, right, top + titleH, lineH);

            var rule = _cardRule.rectTransform;
            rule.anchorMin = new Vector2(0f, 1f);
            rule.anchorMax = new Vector2(1f, 1f);
            rule.pivot = new Vector2(0.5f, 1f);
            rule.sizeDelta = new Vector2(-pad * 2f, Mathf.Max(1f, UiMetrics.LineWidth * u));
            rule.anchoredPosition = new Vector2(0f, -header);

            // The label column is as wide as the longest label in this language (at most CardLabelPoints), so a long
            // value such as "Lebensmittel · Kühlfracht" gets the room short labels leave.
            var longest = 0f;
            for (var i = 0; i < FacilityHudLayout.CardRows; i++)
            {
                _rowLabel[i].fontSize = UiType.Label.FontSize(u);
                _rowValue[i].fontSize = UiType.Body.FontSize(u);
                if (_rowLabel[i].text.Length > 0)
                    longest = Mathf.Max(longest, _rowLabel[i].preferredWidth);
            }

            var labelW = Mathf.Min(width * 0.42f, CardLabelPoints * u);
            if (longest > 0f)
                labelW = Mathf.Min(labelW, longest + CardGapPoints * u);
            for (var i = 0; i < FacilityHudLayout.CardRows; i++)
            {
                var y = header + CardRowsTopPoints * u + row * i;
                Row(_rowLabel[i].rectTransform, pad, Mathf.Max(pad, width - pad - labelW), y, row);
                Row(_rowValue[i].rectTransform, pad + labelW, pad, y, row);
            }

            ClipCard();
        }

        void PlaceLabelContent(WorldLabel label, Vector2 screenSize)
        {
            if (!_placed || label == null)
                return;

            var size = new Vector2(screenSize.x / _metrics.CanvasScale, screenSize.y / _metrics.CanvasScale);
            label.Rect.anchorMin = Vector2.zero;
            label.Rect.anchorMax = Vector2.zero;
            label.Rect.pivot = Vector2.zero;
            label.Rect.sizeDelta = size;
            label.Box = size.x;
            label.Line.fontSize = UiType.BadgeStrong.FontSize(_unit);
            FitLabel(label);
            // Written again (and clipped) for the new size.
            label.Kind = KindNone;
            label.Percent = -1;
            label.Text = string.Empty;
            _siteDirty = true;
        }

        /// <summary>Glass corners, lines and shadows keep their points when the screen changes size.</summary>
        void Refit()
        {
            var u = _unit;
            UiGlass.Refit(_ramp, UiMetrics.RadiusChip, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, u);
            UiGlass.Refit(_card, UiMetrics.RadiusChip, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, u);
            Round(_rampPip, UiMetrics.StatusDot * 0.5f * u);
            Round(_cardDemoPlate, UiMetrics.RadiusBadge * u);
            for (var i = 0; i < _gauges.Length; i++)
                RefitLabel(_gauges[i]);
            RefitLabel(_site);
        }

        void RefitLabel(WorldLabel label)
        {
            if (label == null)
                return;

            UiGlass.Refit(label.Rect, UiMetrics.RadiusStatus, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, _unit);
            Round(label.Dot, UiMetrics.StatusDot * 0.5f * _unit);
        }

        void ResetWorldText()
        {
            for (var i = 0; i < _gauges.Length; i++)
            {
                if (_gauges[i] != null)
                    _gauges[i].Kind = KindNone;
            }

            _siteDirty = true;
        }

        /// <summary>
        /// Places the ramp gauges, each anchored above its own door (<see cref="FacilityHudLayout.LayoutGauges"/>:
        /// a gauge with no room there hides, ramps with a truck first), then the construction label, all clear
        /// of the outside rects and the HUD's own panels. Positions follow the camera every frame; texts
        /// change only when what they say changes. Allocates nothing.
        /// </summary>
        void PlaceWorldLabels()
        {
            var fixedCount = 0;
            for (var i = 0; i < _avoidCount && fixedCount < _fixed.Length; i++)
                _fixed[fixedCount++] = _avoid[i];
            if (_placed && _ramp != null && _ramp.gameObject.activeSelf && fixedCount < _fixed.Length)
                _fixed[fixedCount++] = ScreenRect(_ramp);
            if (_placed && _card != null && _card.gameObject.activeSelf && fixedCount < _fixed.Length)
                _fixed[fixedCount++] = ScreenRect(_card);

            var canPlace = _placed && _camera != null;
            var count = 0;
            if (canPlace)
            {
                for (var i = 0; i < MaxRamps; i++)
                {
                    if (!_rampKnown[i])
                        break;
                    _doorPoints[i] = Project(_camera, _ramps[i].DoorWorldPosition, _screenWidth, _screenHeight);
                    _gaugePriority[i] = _ramps[i].HasTruck ? FacilityHudLayout.GaugePriorityBusy : FacilityHudLayout.GaugePriorityFree;
                    // Written before the layout: each gauge then takes only the room of what it says.
                    PresentGauge(_gauges[i], _ramps[i]);
                    _gaugeWidths[i] = _gauges[i].Rect.sizeDelta.x * _metrics.CanvasScale;
                    count = i + 1;
                }
            }

            var shownCount = FacilityHudLayout.LayoutGauges(
                _metrics, _doorPoints, count, _metrics.GaugeSize, _fixed, fixedCount, _blocked, _gaugeOrder, _gaugeRects, _gaugeShown, _gaugePriority, _gaugeWidths);
            for (var i = 0; i < _gauges.Length; i++)
            {
                var gauge = _gauges[i];
                var show = i < count && _gaugeShown[i];
                if (show)
                {
                    gauge.Screen = _gaugeRects[i];
                    MoveLabel(gauge);
                }

                SetShown(gauge, show && i != JammedRamp);
            }

            // LayoutGauges left the fixed rects and then the gauges it placed in _blocked.
            var blocked = Mathf.Min(_blocked.Length, fixedCount + shownCount);

            var siteShown = false;
            if (canPlace && _build != null
                && _build.TryGetConstruction(out var construction)
                && !construction.IsEmpty
                && !construction.IsFinished)
            {
                // Written before it is placed: it then takes only the room of what it says.
                PresentSite(construction);
                siteShown = _build.TryGetConstructionAnchor(out var anchor) && PlaceSite(anchor, construction.StructureType, blocked);
                if (siteShown)
                    MoveLabel(_site);
            }
            else
            {
                _siteId = string.Empty;
            }

            SetShown(_site, siteShown);
        }

        /// <summary>
        /// The construction label above its site. A site near the top of the view has the point above it under the
        /// top bar; while the site's own ground is still in the frame the label then sits at the frame's top edge
        /// over the site instead of hiding. The ramps in use stand left of the site and in front of it, so a label with
        /// something in its way moves right or up, never down or left onto a truck (24 December); with no room there it
        /// hides, and the build chip still tells the time left.
        /// </summary>
        bool PlaceSite(Vector3 anchor, string structureType, int blocked)
        {
            var screen = Project(_camera, anchor, _screenWidth, _screenHeight);
            var frame = _metrics.Frame;
            if (screen.z > 0f && screen.y > frame.yMax)
            {
                var ground = anchor - Vector3.up * LogistiCore.Facility.FacilityStructureModels.LabelHeight(structureType);
                var foot = Project(_camera, ground, _screenWidth, _screenHeight);
                if (foot.z > 0f && foot.y < frame.yMax)
                    screen.y = frame.yMax;
            }

            var size = new Vector2(_site.Rect.sizeDelta.x * _metrics.CanvasScale, _metrics.SiteSize.y);
            // Pushed down by the frame's top edge the label could reach the trucks at the ramps: their part above its foot
            // is in the way like any other label.
            var foothold = Mathf.Clamp(screen.y + FacilityHudLayout.GaugeGapPoints * _metrics.Point, frame.yMin, frame.yMax - size.y);
            var ramps = _source != null ? Mathf.Min(_source.RampCount, MaxRamps) : 0;
            for (var i = 0; i < ramps && blocked < _blocked.Length; i++)
            {
                if (TryTruckAbove(i, foothold, out var truck))
                    _blocked[blocked++] = truck;
            }

            if (!FacilityHudLayout.TryAnchoredRect(_metrics, screen, size, _blocked, blocked, out var rect, true))
                return false;

            _site.Screen = rect;
            return true;
        }

        /// <summary>
        /// What a truck standing at ramp <paramref name="index"/> covers of the screen above <paramref name="bottom"/>; whether
        /// one stands there now or not, so the construction label does not jump as trucks come and go. Allocates nothing.
        /// </summary>
        bool TryTruckAbove(int index, float bottom, out Rect rect)
        {
            var layout = LogistiCore.Facility.FacilityPlotLayout.Default;
            var bay = LogistiCore.Facility.FacilityV3Layout.Bay(index + 1);
            var center = layout.RectCenter(bay);
            var half = layout.RectWorldSize(bay) * 0.5f;
            for (var i = 0; i < 8; i++)
            {
                var corner = center + new Vector3((i & 1) == 0 ? -half.x : half.x, 0f, (i & 2) == 0 ? -half.z : half.z);
                corner.y = (i & 4) == 0 ? 0f : LogistiCore.Facility.FacilityCameraFraming.TruckHeight;
                _truckCorners[i] = Project(_camera, corner, _screenWidth, _screenHeight);
            }

            var min = new Vector2(float.MaxValue, bottom);
            var max = new Vector2(float.MinValue, bottom);
            for (var i = 0; i < 8; i++)
            {
                for (var bit = 1; bit < 8; bit <<= 1)
                {
                    if ((i & bit) != 0)
                        continue;
                    Vector2 a = _truckCorners[i];
                    Vector2 b = _truckCorners[i | bit];
                    if (a.y < bottom && b.y < bottom)
                        continue;
                    if (a.y < bottom)
                        a = Vector2.Lerp(a, b, (bottom - a.y) / (b.y - a.y));
                    else if (b.y < bottom)
                        b = Vector2.Lerp(b, a, (bottom - b.y) / (a.y - b.y));
                    min.x = Mathf.Min(min.x, Mathf.Min(a.x, b.x));
                    max.x = Mathf.Max(max.x, Mathf.Max(a.x, b.x));
                    max.y = Mathf.Max(max.y, Mathf.Max(a.y, b.y));
                }
            }

            rect = min.x < max.x && max.y > bottom ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : default;
            return rect.width > 0f && rect.height > 0f;
        }

        void PresentGauge(WorldLabel gauge, FacilityHudRamp ramp)
        {
            var kind = !ramp.HasTruck ? KindFree : ramp.Docking ? KindDocking : ramp.Waiting ? KindWaiting : KindLoading;
            var percent = kind == KindLoading ? FacilityHudLayout.Percent(ramp.LoadProgress) : -1;
            if (kind == gauge.Kind && ramp.Number == gauge.Number && percent == gauge.Percent)
                return;

            var culture = LocaleService.CurrentCulture;
            var number = ramp.Number.ToString("N0", culture);
            string text;
            Color color;
            Color dot;
            switch (kind)
            {
                case KindLoading:
                    text = Format(Lookup(OpsContent.Table, OpsContent.FacilityGaugeLoading), number, LocalizedFormatting.Percent(percent / 100.0, culture, 0));
                    color = MapHudPalette.Ink;
                    dot = MapHudPalette.Cyan;
                    break;
                case KindDocking:
                    text = Format(Lookup(OpsContent.Table, OpsContent.FacilityGaugeDocking), number, string.Empty);
                    color = MapHudPalette.Ink;
                    dot = MapHudPalette.Cyan;
                    break;
                case KindWaiting:
                    text = Format(Lookup(OpsContent.Table, OpsContent.FacilityGaugeWaiting), number, string.Empty);
                    color = MapHudPalette.Ink;
                    dot = MapHudPalette.Cyan;
                    break;
                default:
                    text = Format(Lookup(OpsContent.Table, OpsContent.FacilityGaugeFree), number, string.Empty);
                    color = MapHudPalette.InkSecondary;
                    dot = MapHudPalette.InkMuted;
                    break;
            }

            // While the tables load nothing is written, and the gauge tries again next frame.
            gauge.Kind = text.Length > 0 ? kind : KindNone;
            gauge.Number = ramp.Number;
            gauge.Percent = percent;
            WriteLabel(gauge, text, color, dot);
        }

        /// <summary>
        /// The construction label says how far the work is ("Building · 41%"), from the backend's start and
        /// finish times. The time left and the cancel button are in the build panel's chip, so the same
        /// number is not on the screen twice.
        /// </summary>
        void PresentSite(FacilityBuildConstruction construction)
        {
            if (!_siteDirty && string.Equals(construction.StructureId, _siteId, System.StringComparison.Ordinal))
                return;

            var percent = FacilityHudLayout.Percent(_build.ConstructionProgress);
            var text = Format(
                Lookup(OpsContent.Table, OpsContent.FacilityConstructionProgress),
                LocalizedFormatting.Percent(percent / 100.0, LocaleService.CurrentCulture, 0),
                string.Empty);
            if (text.Length == 0)
                return;

            _siteDirty = false;
            _siteClock = 0f;
            _siteId = construction.StructureId;
            if (percent == _site.Percent && string.Equals(text, _site.Text, System.StringComparison.Ordinal))
                return;

            _site.Percent = percent;
            WriteLabel(_site, text, MapHudPalette.Ink, MapHudPalette.Cyan);
        }

        void WriteLabel(WorldLabel label, string text, Color color, Color dot)
        {
            label.Text = text;
            label.Line.text = text;
            label.Line.color = color;
            label.Dot.color = dot;
            FitLabel(label);
            LabelWrites++;
        }

        /// <summary>Centres the dot and the line in the pill as one group; a line too long for it is clipped.</summary>
        void FitLabel(WorldLabel label)
        {
            // The layout keeps a box wide enough for the longest line in any language; the glass itself is only
            // as wide as what it says, centred in that box.
            var box = label.Box;
            var pad = LabelPadPoints * _unit;
            var dot = UiMetrics.StatusDot * _unit;
            var gap = LabelGapPoints * _unit;
            var room = Mathf.Max(0f, box - pad * 2f - dot - gap);
            var text = Mathf.Min(room, Mathf.Ceil(label.Line.preferredWidth) + 1f);
            var width = Mathf.Min(box, pad * 2f + dot + gap + text);
            label.Rect.sizeDelta = new Vector2(width, label.Rect.sizeDelta.y);
            Anchor(label.Dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(pad, 0f), new Vector2(dot, dot));
            var line = label.Line.rectTransform;
            line.anchorMin = Vector2.zero;
            line.anchorMax = Vector2.one;
            line.pivot = new Vector2(0f, 0.5f);
            line.offsetMin = new Vector2(pad + dot + gap, 0f);
            line.offsetMax = new Vector2(-pad, 0f);
            ClipLine(label.Line);
        }

        /// <summary>Puts a label's glass in the middle of the rect the layout gave it.</summary>
        void MoveLabel(WorldLabel label)
        {
            var inset = Mathf.Max(0f, (label.Screen.width / _metrics.CanvasScale - label.Rect.sizeDelta.x) * 0.5f);
            MoveTo(label.Rect, new Vector2(label.Screen.x / _metrics.CanvasScale + inset, label.Screen.y / _metrics.CanvasScale));
        }

        /// <summary>Number of world-label moves written (tests: a still camera writes none).</summary>
        internal int LabelMoves { get; private set; }

        /// <summary>
        /// Moves a world label only when its position changed. The labels are placed every frame; with a
        /// still camera this keeps the canvas from re-batching them each frame.
        /// </summary>
        void MoveTo(RectTransform rect, Vector2 position)
        {
            if (rect.anchoredPosition == position)
                return;

            rect.anchoredPosition = position;
            LabelMoves++;
        }

        static void SetShown(WorldLabel label, bool show)
        {
            if (label == null)
                return;

            label.Shown = show;
            if (label.Rect.gameObject.activeSelf != show)
                label.Rect.gameObject.SetActive(show);
        }

        /// <summary>The template with {0} and {1} filled in; empty for an empty template, unchanged if malformed.</summary>
        internal static string Format(string template, string first, string second)
        {
            if (string.IsNullOrEmpty(template))
                return string.Empty;

            try
            {
                return string.Format(LocaleService.CurrentCulture, template, first ?? string.Empty, second ?? string.Empty);
            }
            catch (System.FormatException)
            {
                return template;
            }
        }

        /// <summary>
        /// A world point in screen pixels for a camera that fills a screen of the given size.
        /// Uses the viewport projection so it does not depend on the camera's current pixel rect.
        /// </summary>
        internal static Vector3 Project(Camera camera, Vector3 world, float screenWidth, float screenHeight)
        {
            var viewport = camera.WorldToViewportPoint(world);
            return new Vector3(viewport.x * screenWidth, viewport.y * screenHeight, viewport.z);
        }

        void ClipRamp()
        {
            ClipLine(_rampTitle);
            ClipLines(_rampState);
        }

        /// <summary>Clips each line of a multi-line text on its own (the summary's two lines).</summary>
        static void ClipLines(Text text)
        {
            if (text == null || string.IsNullOrEmpty(text.text) || text.text.IndexOf('\n') < 0)
            {
                ClipLine(text);
                return;
            }

            var width = text.rectTransform.rect.width;
            if (width <= 8f)
                return;

            var lines = text.text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
                lines[i] = MapManagementLayout.ClipLine(text, lines[i], width);
            text.text = string.Join("\n", lines);
        }

        void ClipCard()
        {
            ClipLine(_cardTitle);
            ClipLine(_cardSummary);
            for (var i = 0; i < FacilityHudLayout.CardRows; i++)
                ClipLine(_rowValue[i]);
            ClipLine(_cardEmpty);
        }

        static void ClipLine(Text text)
        {
            if (text == null || string.IsNullOrEmpty(text.text))
                return;

            var width = text.rectTransform.rect.width;
            if (width > 8f)
                text.text = MapManagementLayout.ClipLine(text, text.text, width);
        }

        void Place(RectTransform rect, Rect screen)
        {
            var scale = _metrics.CanvasScale;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(screen.x / scale, screen.y / scale);
            rect.sizeDelta = new Vector2(screen.width / scale, screen.height / scale);
        }

        Rect ScreenRect(RectTransform rect)
        {
            if (rect == null || !_placed)
                return default;

            var scale = _metrics.CanvasScale;
            return new Rect(
                rect.anchoredPosition.x * scale,
                rect.anchoredPosition.y * scale,
                rect.sizeDelta.x * scale,
                rect.sizeDelta.y * scale);
        }

        internal static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>A full-width row placed from the top of its parent, with left and right insets.</summary>
        internal static void Row(RectTransform rect, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(left, -(top + height));
            rect.offsetMax = new Vector2(-right, -top);
        }

        static bool SameShipment(FacilityHudShipment a, FacilityHudShipment b)
        {
            return a.Amount == b.Amount
                && a.ColdChain == b.ColdChain
                && a.AmountInKilograms == b.AmountInKilograms
                && string.Equals(a.ContractId, b.ContractId, System.StringComparison.Ordinal)
                && string.Equals(a.CargoKey, b.CargoKey, System.StringComparison.Ordinal)
                && string.Equals(a.CargoLabel, b.CargoLabel, System.StringComparison.Ordinal)
                && string.Equals(a.DestinationKey, b.DestinationKey, System.StringComparison.Ordinal)
                && string.Equals(a.DestinationLabel, b.DestinationLabel, System.StringComparison.Ordinal);
        }

        public static string StateKey(FacilityHudDockState state)
        {
            switch (state)
            {
                case FacilityHudDockState.Arriving:
                    return OpsContent.FacilityRampArriving;
                case FacilityHudDockState.Docked:
                    return OpsContent.FacilityRampLoading;
                case FacilityHudDockState.Departing:
                    return OpsContent.FacilityRampDeparting;
                default:
                    return OpsContent.FacilityRampFree;
            }
        }

        static Color StateColor(FacilityHudDockState state)
        {
            switch (state)
            {
                case FacilityHudDockState.Arriving:
                case FacilityHudDockState.Docked:
                    return MapHudPalette.Cyan;
                case FacilityHudDockState.Departing:
                    return MapHudPalette.InkSecondary;
                default:
                    return MapHudPalette.InkMuted;
            }
        }

        /// <summary>
        /// The localized line for a key in the selected locale, or empty while the tables load.
        /// A missing entry is empty too, never the raw key.
        /// </summary>
        internal static string Lookup(string tableName, string key)
        {
            if (string.IsNullOrEmpty(key) || !LocaleService.IsReady)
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
            var text = entry != null ? entry.GetLocalizedString() : string.Empty;
            if (string.IsNullOrWhiteSpace(text) || string.Equals(text, key, System.StringComparison.Ordinal))
                return string.Empty;

            return text;
        }

        /// <summary>A floating glass chip that takes no touches, placed from the frame's bottom left.</summary>
        static RectTransform Glass(Transform parent, string name, float radiusPoints, out Image fill)
        {
            var rect = UiGlass.Chip(parent, name, 1f, radiusPoints, out fill);
            fill.raycastTarget = false;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            return rect;
        }

        static WorldLabel MakeWorldLabel(Transform parent, string name)
        {
            var label = new WorldLabel();
            label.Rect = Glass(parent, name, UiMetrics.RadiusStatus, out _);
            label.Dot = Dot(label.Rect, "Dot", MapHudPalette.InkMuted);
            label.Line = Line(label.Rect, "Line", UiType.BadgeStrong);
            label.Rect.gameObject.SetActive(false);
            return label;
        }

        /// <summary>The 6 pt status dot: cyan while a truck is there, muted when free.</summary>
        static Image Dot(Transform parent, string name, Color color)
        {
            var image = OverlayWidgets.Image(parent, name, color, false, false);
            UiShapes.Round(image, UiShapes.Fill(), UiMetrics.StatusDot * 0.5f);
            return image;
        }

        static Text Line(Transform parent, string name, UiTextStyle style)
        {
            var text = UiGlass.Label(parent, name, style, 1f);
            text.resizeTextForBestFit = false;
            return text;
        }

        static void Round(Image image, float radiusUnits)
        {
            if (image != null)
                image.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, radiusUnits);
        }
    }
}
