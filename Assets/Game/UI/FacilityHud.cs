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
    /// Facility HUD over the 3D scene, inside the facility shell's overlay canvas: the ramp summary over
    /// all ramps at the top left ("Ramps · 2" / "1 loading · 1 free"; a source without per-ramp data
    /// keeps the single-ramp status Free / Arriving / Loading / Departing), one short gauge above each
    /// ramp door ("R1 · 78%", muted "R2 · Free" when no truck is there; each anchored to its own door,
    /// never overlapping or clipped: a gauge with no room at its door hides, free ramps first, see
    /// <see cref="FacilityHudLayout.LayoutGauges"/>), the label above the ramp slot under construction
    /// ("%42 · 1:45", refreshed every <see cref="ConstructionRefreshSeconds"/>), and the active shipment
    /// card. It only reads an <see cref="IFacilityHudSource"/> and, for the construction label, an
    /// <see cref="IFacilityBuildSource"/>; with no source bound it shows the ramp as free and no shipment.
    /// Everything stays in the band between the top bar and the tab bar and takes no touches, so the
    /// facility gestures keep working underneath. World labels keep clear of the rects the shell passes
    /// in <see cref="SetAvoidRects"/> (the build panel's buttons and panels), of the HUD's own panels
    /// and of each other; a gauge's text is rewritten only when its whole percent changes.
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
        const int KindLoading = 2;

        static readonly Color Surface = new Color(0.027f, 0.055f, 0.094f, 0.92f);
        static readonly Color Bar = new Color(0.016f, 0.034f, 0.058f, 1f);

        /// <summary>The cold cargo mark: a cool blue, apart from the accent.</summary>
        static readonly Color ColdInk = new Color(0.55f, 0.82f, 1f, 1f);

        /// <summary>A world-anchored label: one ramp gauge, or the construction label.</summary>
        sealed class WorldLabel
        {
            public RectTransform Rect;
            public Text Line;
            public RectTransform Track;
            public RectTransform Fill;
            public bool Shown;
            public Rect Screen;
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
        Image _cardIcon;
        Text _cardTitle;
        Text _cardDemo;
        Image _cardCold;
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
        readonly Rect[] _blocked = new Rect[MaxAvoidRects + MaxRamps + 3];
        readonly Rect[] _fixed = new Rect[MaxAvoidRects + 2];
        readonly Vector3[] _doorPoints = new Vector3[MaxRamps];
        readonly FacilityHudRamp[] _ramps = new FacilityHudRamp[MaxRamps];
        readonly bool[] _rampKnown = new bool[MaxRamps];
        readonly Rect[] _gaugeRects = new Rect[MaxRamps];
        readonly bool[] _gaugeShown = new bool[MaxRamps];
        readonly int[] _gaugeOrder = new int[MaxRamps];
        readonly int[] _gaugePriority = new int[MaxRamps];

        // The ramp summary shown: ramps, loading, docking (-1 = the single-ramp status).
        int _summaryRamps = -1;
        int _summaryLoading;
        int _summaryDocking;
        readonly string[] _summaryParts = new string[3];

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
        bool _cardFull = true;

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
        internal RectTransform CardDemoRect => _cardDemo != null ? _cardDemo.rectTransform : null;
        public int LoadPercent => _shownPercent;
        public Rect RampScreenRect => ScreenRect(_ramp);

        /// <summary>The build source the construction label reads; null when none is bound.</summary>
        public IFacilityBuildSource BuildSource => _build;

        /// <summary>Ramps the summary counts; 0 while the single-ramp status shows (no per-ramp data).</summary>
        public int SummaryRamps => _summaryRamps < 0 ? 0 : _summaryRamps;
        public int SummaryLoading => _summaryRamps < 0 ? 0 : _summaryLoading;
        public int SummaryDocking => _summaryRamps < 0 ? 0 : _summaryDocking;
        public int SummaryFree => _summaryRamps < 0 ? 0 : Mathf.Max(0, _summaryRamps - _summaryLoading - _summaryDocking);

        public bool GaugeVisible(int index)
        {
            return index >= 0 && index < _gauges.Length && _gauges[index] != null && _gauges[index].Rect.gameObject.activeSelf;
        }

        public string GaugeText(int index) => GaugeVisible(index) ? _gauges[index].Line.text : string.Empty;
        public Rect GaugeScreenRect(int index) => GaugeVisible(index) ? _gauges[index].Screen : default;
        public Color GaugeColor(int index) => GaugeVisible(index) ? _gauges[index].Line.color : Color.clear;

        /// <summary>The whole percent the gauge shows; -1 while it shows no percent (free or docking).</summary>
        public int GaugePercent(int index) => GaugeVisible(index) && _gauges[index].Kind == KindLoading ? _gauges[index].Percent : -1;

        public bool ConstructionVisible => _site != null && _site.Rect.gameObject.activeSelf;
        public string ConstructionText => ConstructionVisible ? _site.Line.text : string.Empty;
        public Rect ConstructionScreenRect => ConstructionVisible ? _site.Screen : default;

        /// <summary>How many times a world label's text was written; tests check text is not rewritten every frame.</summary>
        internal int LabelWrites { get; private set; }
        public Rect CardScreenRect => ScreenRect(_card);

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
            hud.Build(font);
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

        public FacilityDemoHudSource BindDemo(Transform truck, Camera camera)
        {
            var demo = new FacilityDemoHudSource(truck);
            Bind(demo, camera);
            return demo;
        }

        void Awake()
        {
            Build(ShellWidgets.Builtin());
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
            Build(ShellWidgets.Builtin());
            _metrics = FacilityHudLayout.Evaluate(screenWidth, screenHeight, safeArea);
            _screenWidth = Mathf.Max(1f, screenWidth);
            _screenHeight = Mathf.Max(1f, screenHeight);
            _placed = true;
            PlaceRamp();
            PlaceCard(_cardFull);
            for (var i = 0; i < _gauges.Length; i++)
                PlaceLabelContent(_gauges[i], _metrics.GaugeSize, FacilityHudLayout.GaugePoints);
            PlaceLabelContent(_site, _metrics.SiteSize, FacilityHudLayout.BodyPoints);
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

        void Build(Font font)
        {
            if (_built)
                return;

            _built = true;
            var root = (RectTransform)transform;
            if (font == null)
                font = ShellWidgets.Builtin();

            _ramp = Panel(root, RampName);
            _rampIcon = Icon(_ramp, "Icon", UiIcons.Warehouse, ShellPalette.Accent);
            _rampTitle = Line(_ramp, "Title", font, FontStyle.Normal, ShellPalette.TextMuted);
            _rampState = Line(_ramp, "State", font, FontStyle.Bold, ShellPalette.Text);
            _rampPip = Fill(_ramp, "Pip", ShellPalette.TextMuted);

            _card = Panel(root, CardName);
            _cardIcon = Icon(_card, "Icon", UiIcons.Contracts, ShellPalette.Accent);
            _cardTitle = Line(_card, "Title", font, FontStyle.Bold, ShellPalette.Text);
            _cardDemo = Line(_card, "Demo", font, FontStyle.Bold, ShellPalette.AccentQuiet);
            _cardDemo.alignment = TextAnchor.MiddleRight;
            _cardCold = Icon(_card, "Cold", UiIcons.ColdChain, ColdInk);
            _cardCold.gameObject.SetActive(false);
            var rule = Fill(_card, "Rule", ShellPalette.Rule);
            rule.rectTransform.anchorMin = new Vector2(0f, 1f);
            rule.rectTransform.anchorMax = new Vector2(1f, 1f);
            rule.rectTransform.pivot = new Vector2(0.5f, 1f);
            _cardEmpty = Line(_card, "Empty", font, FontStyle.Normal, ShellPalette.TextMuted);
            for (var i = 0; i < FacilityHudLayout.CardRows; i++)
            {
                _rowLabel[i] = Line(_card, "Label" + i, font, FontStyle.Normal, ShellPalette.TextMuted);
                _rowValue[i] = Line(_card, "Value" + i, font, FontStyle.Bold, ShellPalette.Text);
                _rowValue[i].alignment = TextAnchor.MiddleRight;
            }

            for (var i = 0; i < _gauges.Length; i++)
                _gauges[i] = MakeWorldLabel(root, GaugeNamePrefix + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), font);
            _site = MakeWorldLabel(root, ConstructionName, font);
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
            for (var i = 0; i < MaxRamps; i++)
            {
                _rampKnown[i] = i < count && _source.TryGetRamp(i, out _ramps[i]);
                if (!_rampKnown[i] || !_ramps[i].HasTruck)
                    continue;
                if (_ramps[i].Docking)
                    docking++;
                else
                    loading++;
            }

            var ramps = count > 0 ? count : -1;
            if (ramps == _summaryRamps && loading == _summaryLoading && docking == _summaryDocking)
                return false;

            _summaryRamps = ramps;
            _summaryLoading = loading;
            _summaryDocking = docking;
            return true;
        }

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
                _rampPip.color = _summaryLoading > 0 ? ShellPalette.Accent : _summaryDocking > 0 ? ShellPalette.AccentQuiet : ShellPalette.TextMuted;
            }
            else
            {
                title = Lookup(OpsContent.Table, OpsContent.FacilityRampTitle);
                state = Lookup(OpsContent.Table, StateKey(_shownState));
                _rampPip.color = StateColor(_shownState);
            }

            _rampTitle.text = title;
            _rampState.text = state;
            ClipRamp();

            _cardTitle.text = Lookup(OpsContent.Table, OpsContent.FacilityShipmentTitle);
            _cardDemo.text = _shownDemo ? Lookup(OpsContent.Table, OpsContent.FacilityDemo) : string.Empty;
            _cardDemo.gameObject.SetActive(_shownDemo && _cardDemo.text.Length > 0);
            _cardEmpty.text = _shownShipment ? string.Empty : Lookup(OpsContent.Table, OpsContent.FacilityShipmentNone);
            _cardEmpty.gameObject.SetActive(!_shownShipment);
            for (var i = 0; i < FacilityHudLayout.CardRows; i++)
            {
                _rowLabel[i].gameObject.SetActive(_shownShipment);
                _rowValue[i].gameObject.SetActive(_shownShipment);
                _rowLabel[i].text = _shownShipment ? Lookup(OpsContent.Table, RowKeys[i]) : string.Empty;
                _rowValue[i].text = _shownShipment ? RowValue(i) : string.Empty;
            }

            var cold = _shownShipment && _shipment.ColdChain && _cardCold.sprite != null;
            var coldChanged = cold != _cardCold.gameObject.activeSelf;
            _cardCold.gameObject.SetActive(cold);
            if (_cardFull != _shownShipment || coldChanged)
            {
                _cardFull = _shownShipment;
                PlaceCard(_cardFull);
            }

            ClipCard();
            return title.Length > 0 && state.Length > 0;
        }

        /// <summary>"1 loading · 1 free": only the kinds there are, loading first; empty while the tables load.</summary>
        string SummaryState(System.Globalization.CultureInfo culture)
        {
            var free = Mathf.Max(0, _summaryRamps - _summaryLoading - _summaryDocking);
            var n = 0;
            n = Part(n, _summaryLoading, OpsContent.FacilityRampsLoading, culture);
            n = Part(n, _summaryDocking, OpsContent.FacilityRampsDocking, culture);
            n = Part(n, free, OpsContent.FacilityRampsFree, culture);
            var width = _rampState != null ? _rampState.rectTransform.rect.width : 0f;
            var font = _rampState != null ? _rampState.fontSize : 0;
            return FacilityHudLayout.WrapParts(_summaryParts, n, font, width, FacilityHudLayout.SummaryLines);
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
                    var cargo = Named(OpsContent.Table, _shipment.CargoKey, _shipment.CargoLabel, OpsContent.JobsCargoUnknown);
                    if (!_shipment.ColdChain)
                        return cargo;
                    // Cold cargo: "Food · Cold cargo" (the header icon marks it too).
                    var coldLabel = Lookup(OpsContent.Table, OpsContent.ColdChain);
                    return coldLabel.Length == 0 ? cargo : cargo.Length == 0 ? coldLabel : cargo + " · " + coldLabel;
                case 2:
                    return Named(MapContent.Table, _shipment.DestinationKey, _shipment.DestinationLabel, OpsContent.JobsDestinationUnknown);
                default:
                    var culture = LocaleService.CurrentCulture;
                    // FB12: a backend shipment's kg reads as a weight ("14.5 t", "14,5 t"), like the job card.
                    if (_shipment.AmountInKilograms)
                        return MapCargoCopy.Weight(_shipment.Amount, culture);
                    var amount = _shipment.Amount.ToString("N0", culture);
                    // Number first in all three languages: "24 units", "24 birim", "24 Einheiten".
                    var units = Lookup(OpsContent.Table, OpsContent.FacilityShipmentUnits);
                    return units.Length > 0 ? amount + " " + units : amount;
            }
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

        void PlaceRamp()
        {
            if (!_placed || _ramp == null)
                return;

            Place(_ramp, _metrics.Ramp);
            var size = _ramp.sizeDelta;
            var pad = _metrics.Canvas(10f);
            var icon = Mathf.Min(_metrics.Canvas(22f), size.y * 0.6f);
            var pip = _metrics.Canvas(10f);
            var titleFont = _metrics.CanvasFont(FacilityHudLayout.CaptionPoints);
            var stateFont = _metrics.CanvasFont(FacilityHudLayout.StatePoints);

            Anchor((RectTransform)_rampIcon.transform, new Vector2(0f, 0.5f), new Vector2(pad, 0f), new Vector2(icon, icon));
            Anchor(_rampPip.rectTransform, new Vector2(1f, 0.5f), new Vector2(-pad, 0f), new Vector2(pip, pip));
            var left = pad + icon + pad;
            var right = pad + pip + pad;
            var titleH = titleFont * 1.25f;
            // Up to two lines of counts; one line stays centred in the same block.
            var stateH = stateFont * 1.25f * FacilityHudLayout.SummaryLines;
            var block = titleH + stateH;
            var top = Mathf.Max(0f, (size.y - block) * 0.5f);
            Row(_rampTitle.rectTransform, left, right, top, titleH);
            Row(_rampState.rectTransform, left, right, top + titleH, stateH);
            _rampTitle.fontSize = titleFont;
            _rampState.fontSize = stateFont;
            ClipRamp();
        }

        void PlaceCard(bool full)
        {
            if (!_placed || _card == null)
                return;

            Place(_card, full ? _metrics.Card : _metrics.CardEmpty);
            var pad = _metrics.Canvas(FacilityHudLayout.CardPadPoints);
            var header = _metrics.Canvas(FacilityHudLayout.CardHeaderPoints);
            var row = _metrics.Canvas(FacilityHudLayout.CardRowPoints);
            var icon = Mathf.Min(_metrics.Canvas(20f), header * 0.8f);
            var titleFont = _metrics.CanvasFont(FacilityHudLayout.TitlePoints);
            var bodyFont = _metrics.CanvasFont(FacilityHudLayout.BodyPoints);
            var captionFont = _metrics.CanvasFont(FacilityHudLayout.CaptionPoints);
            var width = _card.sizeDelta.x;

            var iconRect = (RectTransform)_cardIcon.transform;
            iconRect.anchorMin = new Vector2(0f, 1f);
            iconRect.anchorMax = new Vector2(0f, 1f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(icon, icon);
            iconRect.anchoredPosition = new Vector2(pad, -(pad + header * 0.5f));

            var demoW = Mathf.Min(width * 0.25f, _metrics.Canvas(56f));
            // Cold cargo: an ac_unit icon between the title and the demo mark.
            var cold = _cardCold != null && _cardCold.gameObject.activeSelf;
            var coldW = cold ? icon + pad * 0.5f : 0f;
            Row(_cardTitle.rectTransform, pad + icon + pad * 0.6f, pad + demoW + coldW, pad, header);
            _cardTitle.fontSize = titleFont;
            if (_cardCold != null)
            {
                var coldRect = (RectTransform)_cardCold.transform;
                coldRect.anchorMin = new Vector2(1f, 1f);
                coldRect.anchorMax = new Vector2(1f, 1f);
                coldRect.pivot = new Vector2(1f, 0.5f);
                coldRect.sizeDelta = new Vector2(icon, icon);
                coldRect.anchoredPosition = new Vector2(-(pad + demoW + pad * 0.5f), -(pad + header * 0.5f));
            }
            Row(_cardDemo.rectTransform, Mathf.Max(pad, width - pad - demoW), pad, pad, header);
            _cardDemo.fontSize = captionFont;

            var rule = _card.Find("Rule") as RectTransform;
            if (rule != null)
            {
                rule.sizeDelta = new Vector2(-pad * 2f, Mathf.Max(1f, _metrics.Canvas(1f)));
                rule.anchoredPosition = new Vector2(0f, -(pad + header));
            }

            Row(_cardEmpty.rectTransform, pad, pad, pad + header, row);
            _cardEmpty.fontSize = bodyFont;
            var labelW = Mathf.Min(width * 0.42f, _metrics.Canvas(100f));
            for (var i = 0; i < FacilityHudLayout.CardRows; i++)
            {
                var y = pad + header + row * i;
                Row(_rowLabel[i].rectTransform, pad, Mathf.Max(pad, width - pad - labelW), y, row);
                Row(_rowValue[i].rectTransform, pad + labelW, pad, y, row);
                _rowLabel[i].fontSize = bodyFont;
                _rowValue[i].fontSize = bodyFont;
            }

            ClipCard();
        }

        void PlaceLabelContent(WorldLabel label, Vector2 screenSize, float fontPoints)
        {
            if (!_placed || label == null)
                return;

            var size = new Vector2(screenSize.x / _metrics.CanvasScale, screenSize.y / _metrics.CanvasScale);
            label.Rect.anchorMin = Vector2.zero;
            label.Rect.anchorMax = Vector2.zero;
            label.Rect.pivot = Vector2.zero;
            label.Rect.sizeDelta = size;
            var pad = _metrics.Canvas(6f);
            var barH = _metrics.Canvas(3f);
            var textH = Mathf.Max(0f, size.y - pad * 0.25f - barH - pad * 0.75f);
            Row(label.Line.rectTransform, pad, pad, pad * 0.25f, textH);
            label.Line.fontSize = _metrics.CanvasFont(fontPoints);
            label.Track.anchorMin = new Vector2(0f, 0f);
            label.Track.anchorMax = new Vector2(1f, 0f);
            label.Track.pivot = new Vector2(0.5f, 0f);
            label.Track.sizeDelta = new Vector2(-pad * 2f, barH);
            label.Track.anchoredPosition = new Vector2(0f, pad * 0.75f);
            // Written again (and clipped) for the new size.
            label.Kind = KindNone;
            label.Text = string.Empty;
            _siteDirty = true;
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
                    count = i + 1;
                }
            }

            var shownCount = FacilityHudLayout.LayoutGauges(
                _metrics, _doorPoints, count, _metrics.GaugeSize, _fixed, fixedCount, _blocked, _gaugeOrder, _gaugeRects, _gaugeShown, _gaugePriority);
            for (var i = 0; i < _gauges.Length; i++)
            {
                var gauge = _gauges[i];
                var show = i < count && _gaugeShown[i];
                if (show)
                {
                    gauge.Screen = _gaugeRects[i];
                    MoveTo(gauge.Rect, new Vector2(_gaugeRects[i].x / _metrics.CanvasScale, _gaugeRects[i].y / _metrics.CanvasScale));
                    PresentGauge(gauge, _ramps[i]);
                }

                SetShown(gauge, show);
            }

            // LayoutGauges left the fixed rects and then the gauges it placed in _blocked.
            var blocked = Mathf.Min(_blocked.Length, fixedCount + shownCount);

            var siteShown = false;
            if (canPlace && _build != null
                && _build.TryGetConstruction(out var construction)
                && !construction.IsEmpty
                && !construction.IsFinished
                && _build.TryGetConstructionAnchor(out var anchor)
                && PlaceAt(_site, anchor, _metrics.SiteSize, blocked))
            {
                siteShown = true;
                PresentSite(construction);
            }

            SetShown(_site, siteShown);
            if (!siteShown)
                _siteId = string.Empty;
        }

        bool PlaceAt(WorldLabel label, Vector3 world, Vector2 size, int blocked)
        {
            var screen = Project(_camera, world, _screenWidth, _screenHeight);
            if (!FacilityHudLayout.TryAnchoredRect(_metrics, screen, size, _blocked, blocked, out var rect))
                return false;

            label.Screen = rect;
            MoveTo(label.Rect, new Vector2(rect.x / _metrics.CanvasScale, rect.y / _metrics.CanvasScale));
            return true;
        }

        void PresentGauge(WorldLabel gauge, FacilityHudRamp ramp)
        {
            var kind = !ramp.HasTruck ? KindFree : ramp.Docking ? KindDocking : KindLoading;
            var percent = kind == KindLoading ? FacilityHudLayout.Percent(ramp.LoadProgress) : -1;
            if (kind == gauge.Kind && ramp.Number == gauge.Number && percent == gauge.Percent)
                return;

            var culture = LocaleService.CurrentCulture;
            var number = ramp.Number.ToString("N0", culture);
            string text;
            Color color;
            switch (kind)
            {
                case KindLoading:
                    text = Format(Lookup(OpsContent.Table, OpsContent.FacilityGaugeLoading), number, LocalizedFormatting.Percent(percent / 100.0, culture, 0));
                    color = ShellPalette.Text;
                    break;
                case KindDocking:
                    text = Format(Lookup(OpsContent.Table, OpsContent.FacilityGaugeDocking), number, string.Empty);
                    color = ShellPalette.AccentQuiet;
                    break;
                default:
                    text = Format(Lookup(OpsContent.Table, OpsContent.FacilityGaugeFree), number, string.Empty);
                    color = ShellPalette.TextMuted;
                    break;
            }

            // While the tables load nothing is written, and the gauge tries again next frame.
            gauge.Kind = text.Length > 0 ? kind : KindNone;
            gauge.Number = ramp.Number;
            gauge.Percent = percent;
            WriteLabel(gauge, text, color, kind == KindLoading ? percent / 100f : 0f);
        }

        void PresentSite(FacilityBuildConstruction construction)
        {
            if (!_siteDirty && string.Equals(construction.StructureId, _siteId, System.StringComparison.Ordinal))
                return;

            var progress = _build.ConstructionProgress;
            var percent = FacilityHudLayout.Percent(progress);
            var seconds = construction.RemainingMs <= 0 ? 0 : (construction.RemainingMs + 999) / 1000;
            var text = Format(
                Lookup(OpsContent.Table, OpsContent.FacilityConstructionLabel),
                LocalizedFormatting.Percent(percent / 100.0, LocaleService.CurrentCulture, 0),
                FacilityHudLayout.Clock(seconds));
            if (text.Length == 0)
                return;

            _siteDirty = false;
            _siteClock = 0f;
            _siteId = construction.StructureId;
            _site.Percent = percent;
            WriteLabel(_site, text, ShellPalette.Text, percent / 100f);
        }

        void WriteLabel(WorldLabel label, string text, Color color, float fill)
        {
            label.Text = text;
            label.Line.text = text;
            label.Line.color = color;
            ClipLine(label.Line);
            label.Fill.anchorMax = new Vector2(Mathf.Clamp01(fill), 1f);
            LabelWrites++;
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

        static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>A full-width row placed from the top of its parent, with left and right insets.</summary>
        static void Row(RectTransform rect, float left, float right, float top, float height)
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
                    return ShellPalette.AccentQuiet;
                case FacilityHudDockState.Docked:
                    return ShellPalette.Accent;
                case FacilityHudDockState.Departing:
                    return ShellPalette.TextSecondary;
                default:
                    return ShellPalette.TextMuted;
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

        static RectTransform Panel(Transform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = Surface;
            image.raycastTarget = false;
            var outline = item.GetComponent<Outline>();
            outline.effectColor = ShellPalette.Border;
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;
            var rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            return rect;
        }

        static WorldLabel MakeWorldLabel(Transform parent, string name, Font font)
        {
            var label = new WorldLabel();
            label.Rect = Panel(parent, name);
            label.Line = Line(label.Rect, "Line", font, FontStyle.Bold, ShellPalette.Text);
            label.Line.alignment = TextAnchor.MiddleCenter;
            var track = Fill(label.Rect, "Track", Bar);
            label.Track = track.rectTransform;
            var fill = Fill(track.rectTransform, "Fill", ShellPalette.Accent);
            label.Fill = fill.rectTransform;
            label.Fill.anchorMin = Vector2.zero;
            label.Fill.anchorMax = new Vector2(0f, 1f);
            label.Fill.pivot = new Vector2(0f, 0.5f);
            label.Fill.offsetMin = Vector2.zero;
            label.Fill.offsetMax = Vector2.zero;
            label.Rect.gameObject.SetActive(false);
            return label;
        }

        static Image Icon(Transform parent, string name, string icon, Color color)
        {
            var image = Fill(parent, name, color);
            image.sprite = UiIcons.Get(icon);
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
            return image;
        }

        static Image Fill(Transform parent, string name, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Text Line(Transform parent, string name, Font font, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.resizeTextForBestFit = false;
            text.raycastTarget = false;
            text.text = string.Empty;
            return text;
        }
    }
}
