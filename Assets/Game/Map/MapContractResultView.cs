using System.Collections.Generic;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The delivery result card over the map viewport. Every value comes from the backend's
    /// getMyDeliveries row (<see cref="MapDeliveryResult"/>):
    /// - a v2 delivery shows its net earnings as the headline, the gross reward as a small line and
    ///   the fuel, driver, maintenance and toll costs beside it;
    /// - a v1 delivery (no settlement) shows the gross reward labelled as reward, without breakdown;
    /// - the planned trip time;
    /// - the Company Score tile shows the backend's contribution (companyScoreDelta) and stays hidden without it.
    /// A value the backend sends in a form that cannot be shown appears as "—".
    ///
    /// It opens by itself when a delivery appears as completed in <see cref="MapRoadDeliveryStore"/>
    /// during the session (the first snapshot after sign-in is only a baseline, so history does not
    /// pop up), one at a time, and from the Contracts panel for a completed contract. It reads only;
    /// it never claims, retries or changes a delivery.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapContractResultView : MonoBehaviour
    {
        public const string RootName = "DeliveryResultRoot";
        public const float RewardMomentSeconds = 0.45f;
        const float RewardStartScale = 0.82f;

        static readonly Color Blocker = OverlayWidgets.PanelBackdrop;
        static readonly Color Surface = new Color(0.027f, 0.055f, 0.094f, 0.97f);

        static readonly string[] CostKeys =
        {
            OpsContent.ResultFuel,
            OpsContent.ResultDriver,
            OpsContent.ResultMaintenance,
            OpsContent.ResultToll
        };

        RectTransform _blocker;
        RectTransform _card;
        Image _icon;
        Text _title;
        Text _route;
        Text _note;
        RectTransform _earnings;
        Text _earningsLabel;
        Text _headline;
        Text _gross;
        RectTransform _breakdown;
        readonly Text[] _costLabels = new Text[MapContractResultLayout.CostRows];
        readonly Text[] _costValues = new Text[MapContractResultLayout.CostRows];
        Text _bonusLabel;
        Text _bonusValue;
        Text _premiumLabel;
        Text _premiumValue;
        RectTransform _duration;
        Text _durationLabel;
        Text _durationValue;
        RectTransform _score;
        Text _scoreLabel;
        Text _scoreValue;
        Button _continue;
        Text _continueLabel;
        bool _built;
        bool _open;
        bool _placed;
        Rect _viewport;
        Rect _origin;
        float _width;
        float _height;
        float _scale = 1f;
        MapContractResultLayout.Metrics _metrics;
        MapDeliveryResult _shown;
        float _moment = RewardMomentSeconds;

        readonly HashSet<string> _seen = new HashSet<string>();
        readonly List<string> _pending = new List<string>();
        bool _baseline;
        int _mapReturns;
        MapRoadDeliverySnapshot _last;

        public bool IsOpen => _open;
        public MapDeliveryResult Shown => _shown;
        public int PendingCount => _pending.Count;

        internal string TitleText => TextOf(_title);
        internal string RouteText => TextOf(_route);
        internal string NoteText => TextOf(_note);
        internal Text NoteLabel => _note;
        internal string ContinueText => TextOf(_continueLabel);
        internal string HeadlineLabelText => TextOf(_earningsLabel);
        internal string HeadlineText => TextOf(_headline);
        internal string GrossText => TextOf(_gross);
        internal bool GrossVisible => _gross != null && _gross.gameObject.activeInHierarchy;
        internal bool BreakdownVisible => _breakdown != null && _breakdown.gameObject.activeInHierarchy;
        internal string DurationLabelText => TextOf(_durationLabel);
        internal string DurationText => TextOf(_durationValue);
        internal bool ScoreVisible => _score != null && _score.gameObject.activeInHierarchy;
        internal string ScoreText => ScoreVisible ? _scoreValue.text : string.Empty;
        internal string ScoreLabelText => ScoreVisible ? _scoreLabel.text : string.Empty;
        internal MapContractResultLayout.Metrics PlacedMetrics => _metrics;
        internal Rect BlockerScreenRect => _open ? _viewport : default;
        internal bool RewardMomentRunning => _moment < RewardMomentSeconds;
        internal float RewardScale => _headline != null ? _headline.rectTransform.localScale.x : 1f;
        internal float RewardAlpha => _headline != null ? _headline.color.a : 1f;
        internal Text[] Texts => GetComponentsInChildren<Text>(false);
        internal Button ContinueButton => _continue;

        /// <summary>True while the breakdown shows the warehouse bonus row.</summary>
        internal bool BonusVisible => _bonusValue != null && _bonusValue.gameObject.activeInHierarchy;
        internal string BonusLabelText => BonusVisible ? TextOf(_bonusLabel) : "";
        internal string BonusText => BonusVisible ? TextOf(_bonusValue) : "";

        /// <summary>True while the breakdown shows the İ6 speed premium row.</summary>
        internal bool PremiumVisible => _premiumValue != null && _premiumValue.gameObject.activeInHierarchy;
        internal string PremiumLabelText => PremiumVisible ? TextOf(_premiumLabel) : "";
        internal string PremiumText => PremiumVisible ? TextOf(_premiumValue) : "";

        internal string CostLabelText(int index)
        {
            return index >= 0 && index < _costLabels.Length ? TextOf(_costLabels[index]) : "";
        }

        internal string CostText(int index)
        {
            return index >= 0 && index < _costValues.Length ? TextOf(_costValues[index]) : "";
        }

        public static MapContractResultView Attach(MapCommandShell shell)
        {
            if (shell == null)
                return null;

            var existing = shell.GetComponentInChildren<MapContractResultView>(true);
            if (existing != null)
                return existing;

            var item = new GameObject(RootName, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(shell.transform, false);
            var view = item.AddComponent<MapContractResultView>();
            view.BuildIfNeeded();
            return view;
        }

        void Awake()
        {
            BuildIfNeeded();
        }

        void OnEnable()
        {
            BuildIfNeeded();
            // The map came back from behind another screen: as when it was loaded anew, what completed meanwhile is
            // the baseline, not a result to open now.
            if (_mapReturns != LogistiCore.UI.AppNavigation.MapReturns)
            {
                _mapReturns = LogistiCore.UI.AppNavigation.MapReturns;
                if (!_open)
                    ResetWatch();
            }

            MapRoadDeliveriesRead.Applied -= OnDeliveriesApplied;
            MapRoadDeliveriesRead.Applied += OnDeliveriesApplied;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            Observe(MapRoadDeliveryStore.Current);
        }

        void OnDisable()
        {
            MapRoadDeliveriesRead.Applied -= OnDeliveriesApplied;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        void OnDeliveriesApplied()
        {
            Observe(MapRoadDeliveryStore.Current);
        }

        void OnLocaleChanged(UnityEngine.Localization.Locale locale)
        {
            if (!_open)
                return;
            Present();
            Layout();
        }

        void Update()
        {
            if (_open && RewardMomentRunning && Application.isPlaying)
                Tick(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Watches completed deliveries. The first ready snapshot is the baseline; a delivery that
        /// turns up completed after it opens the card, or waits behind the one already open.
        /// </summary>
        internal void Observe(MapRoadDeliverySnapshot snapshot)
        {
            switch (snapshot.Status)
            {
                case MapRoadDeliveryStatus.Unconfigured:
                    ResetWatch();
                    return;
                case MapRoadDeliveryStatus.Ready:
                case MapRoadDeliveryStatus.Empty:
                    break;
                default:
                    return;
            }

            _last = snapshot;
            var completed = snapshot.Completed;
            if (!_baseline)
            {
                _baseline = true;
                if (completed != null)
                {
                    for (var i = 0; i < completed.Length; i++)
                        _seen.Add(completed[i].DeliveryId);
                }

                return;
            }

            if (completed != null)
            {
                for (var i = 0; i < completed.Length; i++)
                {
                    if (_seen.Add(completed[i].DeliveryId))
                        _pending.Add(completed[i].DeliveryId);
                }
            }

            if (!_open)
                ShowNext();
        }

        /// <summary>Opens the result of a completed delivery the road store knows.</summary>
        /// <summary>Real deliveries whose result the player collected in this session (B3 asks after the first).</summary>
        public static int CollectedThisSession { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCollected()
        {
            CollectedThisSession = 0;
        }

        public bool ShowDelivery(string deliveryId)
        {
            if (!MapRoadDeliveryStore.Current.TryGetCompleted(deliveryId, out var result)
                && !_last.TryGetCompleted(deliveryId, out result))
                return false;

            _seen.Add(result.DeliveryId);
            _pending.Remove(result.DeliveryId);
            return Show(result);
        }

        public bool Show(MapDeliveryResult result)
        {
            if (!result.IsValid)
                return false;

            BuildIfNeeded();
            var reopened = _open && _shown.DeliveryId == result.DeliveryId;
            _shown = result;
            _open = true;
            _moment = 0f;
            Present();
            Layout();
            ApplyMoment();
            if (!Application.isPlaying)
                FinishRewardMoment();
            if (!reopened)
                AppAnalytics.Events.DeliveryResultView(
                    result.CargoId,
                    result.ColdChain,
                    result.Reward,
                    result.HasSettlement ? result.Settlement.NetReward : string.Empty,
                    result.CompanyScoreDelta);
            return true;
        }

        /// <summary>
        /// Closes the card and opens the next completed delivery, if one is waiting. Collecting the result sends
        /// its coins from the earnings line to the top bar's LGC slot (<see cref="RewardFly"/>, display only).
        /// </summary>
        public void Continue()
        {
            // B3: a real (not demo) delivery collected this session; the notifications ask may follow.
            if (_open && _shown.IsValid && !MapDispatchDemo.Active)
                CollectedThisSession++;
            if (_open && _shown.IsValid && _headline != null && _headline.gameObject.activeInHierarchy)
            {
                var fly = RewardFly.For(this);
                if (fly != null)
                    fly.Launch(_headline.rectTransform, true, false);
            }

            Hide();
            ShowNext();
        }

        public void Hide()
        {
            _open = false;
            _shown = default;
            _moment = RewardMomentSeconds;
            SetVisible(false);
        }

        internal void RestartRewardMoment()
        {
            _moment = 0f;
            ApplyMoment();
        }

        internal void FinishRewardMoment()
        {
            _moment = RewardMomentSeconds;
            ApplyMoment();
        }

        internal void Tick(float deltaTime)
        {
            if (!RewardMomentRunning)
                return;
            if (deltaTime > 0f && !float.IsInfinity(deltaTime))
                _moment = Mathf.Min(RewardMomentSeconds, _moment + deltaTime);
            ApplyMoment();
        }

        public void Place(Rect viewport, float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            _viewport = viewport;
            _width = screenWidth;
            _height = screenHeight;
            _origin = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, screenWidth, screenHeight)
                : safeArea;
            _scale = MapHudLayout.CanvasScale(screenWidth, screenHeight);
            if (_scale < 0.0001f)
                _scale = 1f;
            _placed = screenWidth >= 1f && screenHeight >= 1f && viewport.width >= 1f && viewport.height >= 1f;
            Layout();
        }

        void ShowNext()
        {
            while (_pending.Count > 0)
            {
                var id = _pending[0];
                _pending.RemoveAt(0);
                if (_last.TryGetCompleted(id, out var result) && Show(result))
                    return;
            }
        }

        void ResetWatch()
        {
            _baseline = false;
            _seen.Clear();
            _pending.Clear();
            _last = default;
            if (_open)
                Hide();
        }

        void Present()
        {
            if (!_open)
                return;

            var culture = LocaleService.CurrentCulture;
            var net = _shown.HasSettlement;
            _title.text = Line(OpsContent.Table, OpsContent.ResultTitle);
            _route.text = City(_shown.OriginCityId, OpsContent.JobsOriginUnknown)
                + " → "
                + City(_shown.DestinationCityId, OpsContent.JobsDestinationUnknown);
            _note.text = MapDelayNote.Copy(_shown.Delays, true, culture, key => Line(OpsContent.Table, key));
            _note.color = MapDelayNote.Earlier(_shown.Delays) ? MapHudPalette.Cyan : MapHudPalette.Warn;
            _earningsLabel.text = Line(OpsContent.Table, net ? OpsContent.ResultNet : OpsContent.ResultReward);
            _headline.text = _shown.HeadlineText(culture);
            _gross.text = net
                ? Line(OpsContent.Table, OpsContent.ResultGross) + " " + _shown.GrossText(culture)
                : "";
            for (var i = 0; i < MapContractResultLayout.CostRows; i++)
            {
                _costLabels[i].text = Line(OpsContent.Table, CostKeys[i]);
                _costValues[i].text = net ? _shown.CostText((MapDeliveryCost)i, culture) : "";
            }

            // The warehouse bonus is the backend's and already inside the net headline: shown, not added.
            var bonus = _shown.HasWarehouseBonus;
            var share = bonus ? _shown.WarehouseBonusShareText(culture) : "";
            _bonusLabel.text = !bonus
                ? ""
                : share.Length > 0
                    ? Format(Line(OpsContent.Table, OpsContent.ResultWarehouseBonusShare), share)
                    : Line(OpsContent.Table, OpsContent.ResultWarehouseBonus);
            _bonusValue.text = bonus ? _shown.WarehouseBonusText(culture) : "";

            // The İ6 speed premium is the backend's too and already inside the net headline: shown, not added.
            var premium = _shown.HasSpeedPremium;
            var premiumShare = premium ? _shown.SpeedPremiumShareText(culture) : "";
            _premiumLabel.text = !premium
                ? ""
                : premiumShare.Length > 0
                    ? Format(Line(OpsContent.Table, OpsContent.ResultSpeedPremiumShare), premiumShare)
                    : Line(OpsContent.Table, OpsContent.ResultSpeedPremium);
            _premiumValue.text = premium ? _shown.SpeedPremiumText(culture) : "";

            _durationLabel.text = Line(OpsContent.Table, OpsContent.ResultDuration);
            _durationValue.text = _shown.TripTimeText(culture);
            _scoreLabel.text = Line(OpsContent.Table, OpsContent.ResultCompanyScore);
            _scoreValue.text = _shown.HasCompanyScore ? _shown.CompanyScoreText(culture) : "";
            _continueLabel.text = Line(OpsContent.Table, OpsContent.ResultContinue);
        }

        void Layout()
        {
            SetVisible(_open && _placed);
            if (!_open || !_placed)
                return;

            transform.SetAsLastSibling();
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            var net = _shown.HasSettlement;
            var score = _shown.HasCompanyScore;
            var bonus = net && _shown.HasWarehouseBonus;
            var premium = net && _shown.HasSpeedPremium;
            _metrics = MapContractResultLayout.Evaluate(_viewport, _width, _height, net, score, bonus, premium);
            var m = _metrics;
            MapManagementLayout.Place(_blocker, _viewport, _origin, _scale);
            MapManagementLayout.Place(_card, m.Card, _origin, _scale);
            PlaceIn(_icon.rectTransform, m.Icon);
            PlaceIn(_title.rectTransform, m.Title);
            PlaceIn(_route.rectTransform, m.Route);
            PlaceIn((RectTransform)_continue.transform, m.Button);
            _title.fontSize = Font(MapContractResultLayout.TitleType);
            _route.fontSize = Font(MapContractResultLayout.RouteType);
            _continueLabel.fontSize = Font(MapContractResultLayout.ButtonType);
            Clip(_title);
            Clip(_route);
            // The delay note shares the route's line, at its right end: the card keeps its height.
            _note.gameObject.SetActive(_note.text.Length > 0);
            if (_note.text.Length > 0)
            {
                _note.fontSize = Font(MapContractResultLayout.LabelType);
                var used = Mathf.Min(m.Route.width * 0.5f, _route.preferredWidth * _scale + 12f * m.Point);
                PlaceIn(_note.rectTransform, new Rect(m.Route.xMin + used, m.Route.yMin, m.Route.width - used, m.Route.height));
                Clip(_note);
            }

            Clip(_continueLabel);

            var pad = 10f * m.Point / _scale;
            var labelH = Font(MapContractResultLayout.LabelType) * 1.35f;

            // Earnings: label at the top, the headline in the middle, the gross line at the bottom.
            PlaceIn(_earnings, m.Earnings);
            var earningsH = m.Earnings.height / _scale;
            var grossH = net ? Font(MapContractResultLayout.LabelType) * 1.35f : 0f;
            Stack(_earningsLabel.rectTransform, pad, pad * 0.6f, labelH);
            Stack(_headline.rectTransform, pad, pad * 0.6f + labelH, Mathf.Max(1f, earningsH - pad * 1.2f - labelH - grossH));
            _gross.gameObject.SetActive(net);
            if (net)
                Stack(_gross.rectTransform, pad, earningsH - pad * 0.6f - grossH, grossH);
            _earningsLabel.fontSize = Font(MapContractResultLayout.LabelType);
            _headline.fontSize = Font(MapContractResultLayout.HeadlineType);
            _gross.fontSize = Font(MapContractResultLayout.LabelType);
            Clip(_earningsLabel);
            Clip(_headline);
            if (net)
                Clip(_gross);

            // Breakdown: one row per cost, label on the left, amount on the right.
            _breakdown.gameObject.SetActive(net);
            if (net)
            {
                PlaceIn(_breakdown, m.Breakdown);
                for (var i = 0; i < MapContractResultLayout.CostRows; i++)
                {
                    var row = m.CostRow(i);
                    var rowY = (m.Breakdown.yMax - row.yMax) / _scale;
                    var rowH = row.height / _scale;
                    var rowW = m.Breakdown.width / _scale;
                    var labelW = rowW * 0.42f;
                    Cell(_costLabels[i].rectTransform, pad, rowY, labelW - pad, rowH);
                    Cell(_costValues[i].rectTransform, labelW, rowY, rowW - labelW - pad, rowH);
                    _costLabels[i].fontSize = Font(MapContractResultLayout.RowType);
                    _costValues[i].fontSize = Font(MapContractResultLayout.RowType);
                    Clip(_costLabels[i]);
                    Clip(_costValues[i]);
                }
            }

            PlaceShareRow(_bonusLabel, _bonusValue, m.HasBonus, m.BonusRow, m.Breakdown, pad);
            PlaceShareRow(_premiumLabel, _premiumValue, m.HasPremium, m.PremiumRow, m.Breakdown, pad);

            PlaceTile(_duration, _durationLabel, _durationValue, m.Duration, pad, labelH);
            _score.gameObject.SetActive(score);
            if (score)
                PlaceTile(_score, _scoreLabel, _scoreValue, m.Score, pad, labelH);
        }

        /// <summary>A breakdown row whose label carries a share ("Warehouse bonus +15%", "Speed premium +9.8%").</summary>
        void PlaceShareRow(Text label, Text value, bool show, Rect row, Rect breakdown, float pad)
        {
            label.gameObject.SetActive(show);
            value.gameObject.SetActive(show);
            if (!show)
                return;
            var rowY = (breakdown.yMax - row.yMax) / _scale;
            var rowH = row.height / _scale;
            var rowW = breakdown.width / _scale;
            // The amount takes the width it needs (at most 45%), the label the rest.
            label.fontSize = Font(MapContractResultLayout.RowType);
            value.fontSize = Font(MapContractResultLayout.RowType);
            var valueW = Mathf.Min(value.preferredWidth + pad, rowW * 0.45f);
            var labelW = rowW - pad - valueW;
            Cell(label.rectTransform, pad, rowY, labelW - pad, rowH);
            Cell(value.rectTransform, labelW, rowY, valueW, rowH);
            // On the smallest phones the share would lose its last digit: the label may shrink up to 15% first.
            var minFont = Mathf.Max(1, Mathf.RoundToInt(label.fontSize * 0.85f));
            while (label.fontSize > minFont && label.preferredWidth > labelW - pad)
                label.fontSize--;
            Clip(label);
            Clip(value);
        }

        void PlaceTile(RectTransform tile, Text label, Text value, Rect screen, float pad, float labelH)
        {
            PlaceIn(tile, screen);
            var tileH = screen.height / _scale;
            Stack(label.rectTransform, pad, pad * 0.6f, labelH);
            Stack(value.rectTransform, pad, pad * 0.6f + labelH, Mathf.Max(1f, tileH - pad * 1.2f - labelH));
            label.fontSize = Font(MapContractResultLayout.LabelType);
            value.fontSize = Font(MapContractResultLayout.ValueType);
            Clip(label);
            Clip(value);
        }

        void ApplyMoment()
        {
            if (_headline == null)
                return;

            var t = Mathf.Clamp01(_moment / RewardMomentSeconds);
            var eased = 1f - (1f - t) * (1f - t) * (1f - t);
            var scale = Mathf.Lerp(RewardStartScale, 1f, eased);
            _headline.rectTransform.localScale = new Vector3(scale, scale, 1f);
            var color = _headline.color;
            color.a = eased;
            _headline.color = color;
        }

        int Font(float points)
        {
            return MapContractResultLayout.CanvasFont(points, _metrics.Point, _scale);
        }

        /// <summary>Places a card child at a screen-pixel rect, relative to the card's bottom-left.</summary>
        void PlaceIn(RectTransform rect, Rect screen)
        {
            var card = _metrics.Card;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2((screen.xMin - card.xMin) / _scale, (screen.yMin - card.yMin) / _scale);
            rect.sizeDelta = new Vector2(screen.width / _scale, screen.height / _scale);
        }

        /// <summary>A full-width line inside its parent, <paramref name="y"/> canvas units from the top.</summary>
        static void Stack(RectTransform rect, float pad, float y, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(pad, -y);
            rect.sizeDelta = new Vector2(-pad * 2f, height);
        }

        /// <summary>A cell inside its parent at <paramref name="x"/>, <paramref name="y"/> canvas units from the top-left.</summary>
        static void Cell(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width), height);
        }

        void SetVisible(bool visible)
        {
            if (_blocker != null && _blocker.gameObject.activeSelf != visible)
                _blocker.gameObject.SetActive(visible);
            if (_card != null && _card.gameObject.activeSelf != visible)
                _card.gameObject.SetActive(visible);
        }

        void BuildIfNeeded()
        {
            if (_built)
                return;

            _built = true;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            // The blocker keeps taps off the map while the result is open; the bars stay usable.
            _blocker = Graphic("DeliveryResultBlocker", transform, Blocker, true);
            _card = Graphic("DeliveryResultCard", transform, Surface, true);
            MapPanelCover.Mark(_card);
            var stroke = Graphic("Stroke", _card, MapHudPalette.Rule, false);
            stroke.anchorMin = new Vector2(0f, 1f);
            stroke.anchorMax = new Vector2(1f, 1f);
            stroke.pivot = new Vector2(0.5f, 1f);
            stroke.sizeDelta = new Vector2(0f, 2f);
            stroke.anchoredPosition = Vector2.zero;

            var iconItem = new GameObject("DeliveryResultIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconItem.hideFlags = HideFlags.DontSave;
            iconItem.transform.SetParent(_card, false);
            _icon = iconItem.GetComponent<Image>();
            _icon.sprite = UiIcons.Get(UiIcons.Check);
            _icon.color = MapHudPalette.Accent;
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;

            _title = Label(_card, "DeliveryResultTitle", font, FontStyle.Bold, MapHudPalette.Text);
            _route = Label(_card, "DeliveryResultRoute", font, FontStyle.Normal, MapHudPalette.TextMuted);

            _note = Label(_card, "DeliveryResultNote", font, FontStyle.Normal, MapHudPalette.Warn);
            _note.alignment = TextAnchor.MiddleRight;

            _earnings = Graphic("DeliveryResultEarnings", _card, MapHudPalette.Card, false);
            _earningsLabel = Label(_earnings, "Label", font, FontStyle.Normal, MapHudPalette.TextMuted);
            _headline = Label(_earnings, "Value", font, FontStyle.Bold, MapHudPalette.Accent);
            _gross = Label(_earnings, "Gross", font, FontStyle.Normal, MapHudPalette.TextMuted);

            _breakdown = Graphic("DeliveryResultBreakdown", _card, MapHudPalette.Card, false);
            for (var i = 0; i < MapContractResultLayout.CostRows; i++)
            {
                _costLabels[i] = Label(_breakdown, "CostLabel" + (MapDeliveryCost)i, font, FontStyle.Normal, MapHudPalette.TextMuted);
                _costValues[i] = Label(_breakdown, "CostValue" + (MapDeliveryCost)i, font, FontStyle.Normal, MapHudPalette.Text);
                _costValues[i].alignment = TextAnchor.MiddleRight;
            }

            _bonusLabel = Label(_breakdown, "BonusLabel", font, FontStyle.Normal, MapHudPalette.TextMuted);
            _bonusValue = Label(_breakdown, "BonusValue", font, FontStyle.Bold, ShellPalette.Positive);
            _bonusValue.alignment = TextAnchor.MiddleRight;
            _premiumLabel = Label(_breakdown, "PremiumLabel", font, FontStyle.Normal, MapHudPalette.TextMuted);
            _premiumValue = Label(_breakdown, "PremiumValue", font, FontStyle.Bold, ShellPalette.Positive);
            _premiumValue.alignment = TextAnchor.MiddleRight;

            _duration = Graphic("DeliveryResultDuration", _card, MapHudPalette.Card, false);
            _durationLabel = Label(_duration, "Label", font, FontStyle.Normal, MapHudPalette.TextMuted);
            _durationValue = Label(_duration, "Value", font, FontStyle.Bold, MapHudPalette.Text);
            _score = Graphic("DeliveryResultCompanyScore", _card, MapHudPalette.Card, false);
            _scoreLabel = Label(_score, "Label", font, FontStyle.Normal, MapHudPalette.TextMuted);
            _scoreValue = Label(_score, "Value", font, FontStyle.Bold, MapHudPalette.Text);
            _score.gameObject.SetActive(false);

            var continueItem = new GameObject(
                "DeliveryResultContinue",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            continueItem.hideFlags = HideFlags.DontSave;
            continueItem.transform.SetParent(_card, false);
            var continueImage = continueItem.GetComponent<Image>();
            continueImage.color = MapHudPalette.ButtonActive;
            continueImage.raycastTarget = true;
            _continue = continueItem.GetComponent<Button>();
            _continue.targetGraphic = continueImage;
            _continue.onClick.AddListener(Continue);
            _continueLabel = Label(continueItem.transform, "Label", font, FontStyle.Bold, MapHudPalette.Text);
            _continueLabel.alignment = TextAnchor.MiddleCenter;
            var labelRect = _continueLabel.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 0f);
            labelRect.offsetMax = new Vector2(-8f, 0f);
            SetVisible(false);
        }

        static void Clip(Text label)
        {
            if (label != null && label.rectTransform.rect.width > 8f)
                MapManagementLayout.ClipLabel(label);
        }

        static string TextOf(Text label)
        {
            return label != null && label.gameObject.activeInHierarchy ? label.text ?? "" : "";
        }

        static string City(string cityId, string unknownKey)
        {
            if (!string.IsNullOrEmpty(cityId) && MapCities.TryGet(cityId, out _))
                return Line(MapContent.Table, MapContent.CityKey(cityId));
            return Line(OpsContent.Table, unknownKey);
        }

        /// <summary>The template with its one {0} filled in; the template unchanged if it is malformed.</summary>
        static string Format(string template, string value)
        {
            if (string.IsNullOrEmpty(template))
                return "";
            try
            {
                return string.Format(LocaleService.CurrentCulture, template, value ?? "");
            }
            catch (System.FormatException)
            {
                return template;
            }
        }

        static string Line(string tableName, string key)
        {
            var database = LocalizationSettings.StringDatabase;
            var locale = LocalizationSettings.SelectedLocale;
            if (database == null || locale == null)
                return key;

            var table = database.GetTable(tableName, locale) as UnityEngine.Localization.Tables.StringTable;
            var entry = table != null ? table.GetEntry(key) : null;
            var text = entry != null ? entry.GetLocalizedString() : "";
            return string.IsNullOrWhiteSpace(text) ? key : text;
        }

        static RectTransform Graphic(string name, Transform parent, Color color, bool raycast)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return (RectTransform)item.transform;
        }

        static Text Label(Transform parent, string name, Font font, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = style;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }
    }
}
