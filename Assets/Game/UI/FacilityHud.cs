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
    /// Facility HUD over the 3D scene, inside the facility shell's overlay canvas: the ramp status
    /// (Free / Arriving / Loading / Departing), a label above the truck with the loading percent that
    /// follows the truck through the facility camera, and the active shipment card. It only reads an
    /// <see cref="IFacilityHudSource"/>; with no source bound it shows the ramp as free and no shipment.
    /// Everything stays in the band between the top bar and the tab bar and takes no touches, so the
    /// facility gestures keep working underneath.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityHud : MonoBehaviour
    {
        public const string ObjectName = "FacilityHud";
        public const string RampName = "FacilityRampStatus";
        public const string CardName = "FacilityShipmentCard";
        public const string LabelName = "FacilityTruckLabel";

        /// <summary>World units between the top of the truck and the label anchor.</summary>
        public const float LabelLift = 0.8f;

        /// <summary>Used when the truck has no renderers to measure.</summary>
        public const float FallbackTruckHeight = 3f;

        static readonly Color Surface = new Color(0.027f, 0.055f, 0.094f, 0.92f);
        static readonly Color Bar = new Color(0.016f, 0.034f, 0.058f, 1f);

        /// <summary>The cold cargo mark: a cool blue, apart from the accent.</summary>
        static readonly Color ColdInk = new Color(0.55f, 0.82f, 1f, 1f);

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

        RectTransform _label;
        Image _labelIcon;
        Text _labelPercent;
        RectTransform _barTrack;
        RectTransform _barFill;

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
        bool _labelShown;
        Rect _labelRect;

        Transform _truck;
        Renderer[] _truckRenderers;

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
        public bool LabelVisible => _label != null && _label.gameObject.activeSelf;
        public string LabelText => LabelVisible && _labelPercent != null ? _labelPercent.text : string.Empty;
        public int LabelPercent => _shownPercent;
        public Rect LabelScreenRect => LabelVisible ? _labelRect : default;
        public Rect RampScreenRect => ScreenRect(_ramp);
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
            PlaceLabelContent();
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

            if (_copyDirty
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
            {
                _shownPercent = percent;
                PresentPercent();
            }

            PlaceTruckLabel();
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

            _label = Panel(root, LabelName);
            _labelIcon = Icon(_label, "Icon", UiIcons.Truck, ShellPalette.Accent);
            _labelPercent = Line(_label, "Percent", font, FontStyle.Bold, ShellPalette.Text);
            _labelPercent.alignment = TextAnchor.MiddleRight;
            var track = Fill(_label, "Track", Bar);
            _barTrack = track.rectTransform;
            var fill = Fill(track.rectTransform, "Fill", ShellPalette.Accent);
            _barFill = fill.rectTransform;
            _barFill.anchorMin = Vector2.zero;
            _barFill.anchorMax = new Vector2(0f, 1f);
            _barFill.pivot = new Vector2(0f, 0.5f);
            _barFill.offsetMin = Vector2.zero;
            _barFill.offsetMax = Vector2.zero;
            _label.gameObject.SetActive(false);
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
            if (this != null && isActiveAndEnabled)
                Refresh();
        }

        /// <summary>Writes every localized line. False while the tables are not loaded yet.</summary>
        bool PresentCopy()
        {
            var title = Lookup(OpsContent.Table, OpsContent.FacilityRampTitle);
            var state = Lookup(OpsContent.Table, StateKey(_shownState));
            _rampTitle.text = title;
            _rampState.text = state;
            _rampPip.color = StateColor(_shownState);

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

        void PresentPercent()
        {
            if (_labelPercent == null)
                return;

            _labelPercent.text = (_shownPercent / 100.0).ToString("P0", LocaleService.CurrentCulture);
            if (_barFill != null)
                _barFill.anchorMax = new Vector2(_shownPercent / 100f, 1f);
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
            var stateH = stateFont * 1.25f;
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

        void PlaceLabelContent()
        {
            if (!_placed || _label == null)
                return;

            var size = new Vector2(_metrics.LabelSize.x / _metrics.CanvasScale, _metrics.LabelSize.y / _metrics.CanvasScale);
            _label.anchorMin = Vector2.zero;
            _label.anchorMax = Vector2.zero;
            _label.pivot = Vector2.zero;
            _label.sizeDelta = size;
            var pad = _metrics.Canvas(8f);
            var barH = _metrics.Canvas(4f);
            var icon = Mathf.Min(_metrics.Canvas(18f), size.y * 0.5f);
            var textH = size.y - pad - barH - pad * 0.5f;
            var iconRect = (RectTransform)_labelIcon.transform;
            iconRect.anchorMin = new Vector2(0f, 1f);
            iconRect.anchorMax = new Vector2(0f, 1f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(icon, icon);
            iconRect.anchoredPosition = new Vector2(pad, -(pad * 0.5f + textH * 0.5f));
            Row(_labelPercent.rectTransform, pad + icon + pad * 0.5f, pad, pad * 0.5f, textH);
            _labelPercent.fontSize = _metrics.CanvasFont(FacilityHudLayout.PercentPoints);
            _barTrack.anchorMin = new Vector2(0f, 0f);
            _barTrack.anchorMax = new Vector2(1f, 0f);
            _barTrack.pivot = new Vector2(0.5f, 0f);
            _barTrack.sizeDelta = new Vector2(-pad * 2f, barH);
            _barTrack.anchoredPosition = new Vector2(0f, pad);
        }

        void PlaceTruckLabel()
        {
            var show = false;
            if (_placed && _label != null && _source != null && _camera != null && _shownState == FacilityHudDockState.Docked)
            {
                var truck = _source.Truck;
                if (truck != null)
                {
                    var screen = Project(_camera, LabelAnchor(truck), _screenWidth, _screenHeight);
                    if (FacilityHudLayout.TryLabelRect(_metrics, screen, out var rect))
                    {
                        show = true;
                        _labelRect = rect;
                        _label.anchoredPosition = new Vector2(rect.x / _metrics.CanvasScale, rect.y / _metrics.CanvasScale);
                    }
                }
            }

            if (show != _labelShown || (_label != null && _label.gameObject.activeSelf != show))
            {
                _labelShown = show;
                if (_label != null)
                    _label.gameObject.SetActive(show);
            }
        }

        /// <summary>
        /// The world point the label hangs from: above the top of the truck's renderers, at their
        /// centre. Renderers are looked up once per truck, not every frame.
        /// </summary>
        internal Vector3 LabelAnchor(Transform truck)
        {
            if (!ReferenceEquals(truck, _truck) || _truckRenderers == null)
            {
                _truck = truck;
                _truckRenderers = truck.GetComponentsInChildren<Renderer>(false);
            }

            var found = false;
            var bounds = default(Bounds);
            for (var i = 0; i < _truckRenderers.Length; i++)
            {
                var item = _truckRenderers[i];
                if (item == null || !item.enabled || !item.gameObject.activeInHierarchy)
                    continue;

                if (!found)
                {
                    bounds = item.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(item.bounds);
                }
            }

            if (!found)
                return truck.position + Vector3.up * (FallbackTruckHeight + LabelLift);

            return new Vector3(bounds.center.x, bounds.max.y + LabelLift, bounds.center.z);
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
            ClipLine(_rampState);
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
                text.text = MapManagementLayout.ClipLine(text.text, text.fontSize, width);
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
