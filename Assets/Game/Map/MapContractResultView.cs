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
    /// pop up), one at a time, from the Contracts panel for a completed contract, and with the answer of a claim
    /// (<see cref="ShowClaimed"/>, the only one that can carry a new city bonus). It only shows; the claim itself is
    /// <see cref="MapDeliveryClaim"/>'s.
    /// Serin cam: a glass panel with rounded cards; amber only on what was earned and on the main button.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapContractResultView : MonoBehaviour
    {
        public const string RootName = "DeliveryResultRoot";
        public const float RewardMomentSeconds = 0.45f;
        const float RewardStartScale = 0.82f;

        static readonly Color Blocker = OverlayWidgets.PanelBackdrop;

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
        MapRoadDiaryRow _diary;
        Image _pictureWindow;
        RawImage _picture;
        System.Collections.Generic.List<MapRoadDiaryEntry> _entries = new System.Collections.Generic.List<MapRoadDiaryEntry>();
        RectTransform _earnings;
        Text _earningsLabel;
        Text _headline;
        Text _gross;
        Image _xp;
        Text _xpText;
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
        Button _newJob;
        RectTransform _city;
        Image _cityIcon;
        Text _cityBonus;
        Text _cityNote;
        float _unit = 1f;
        bool _flown;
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
        internal MapRoadDiaryRow Diary => _diary;
        internal Text NoteLabel => _note;
        internal RawImage Picture => _picture;
        internal string ContinueText => TextOf(LabelOf(_continue));
        internal string HeadlineLabelText => TextOf(_earningsLabel);
        internal string HeadlineText => TextOf(_headline);
        internal string GrossText => TextOf(_gross);
        internal bool GrossVisible => _gross != null && _gross.gameObject.activeInHierarchy;
        internal string XpText => TextOf(_xpText);
        internal RectTransform XpChip => _xp.rectTransform;
        internal RectTransform HeadlineRect => _headline.rectTransform;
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
        internal Button NewJobButton => _newJob;
        internal string CityBonusText => TextOf(_cityBonus);
        internal string CityBonusNote => TextOf(_cityNote);

        static Text LabelOf(Button button)
        {
            return button != null ? button.GetComponent<UiButtonFace>().Label : null;
        }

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
            if (!MapDispatch.Road.TryGetCompleted(deliveryId, out var result)
                && !_last.TryGetCompleted(deliveryId, out result))
                return false;

            _seen.Add(result.DeliveryId);
            _pending.Remove(result.DeliveryId);
            return Show(result);
        }

        /// <summary>
        /// The backend just paid this delivery: the card opens on its answer and the coins leave for the balance at
        /// once. The deliveries read that follows does not open it again.
        /// </summary>
        internal bool ShowClaimed(MapDeliveryResult result)
        {
            _seen.Add(result.DeliveryId);
            _pending.Remove(result.DeliveryId);
            if (!Show(result))
                return false;
            if (Application.isPlaying && _placed)
                Fly();
            return true;
        }

        void Fly()
        {
            _flown = true;
            var fly = RewardFly.For(this);
            if (fly != null)
                fly.Launch(_headline.rectTransform, true, _shown.HasXp, false, _xp.rectTransform);
        }

        public bool Show(MapDeliveryResult result)
        {
            if (!result.IsValid)
                return false;

            BuildIfNeeded();
            var reopened = _open && _shown.DeliveryId == result.DeliveryId;
            _shown = result;
            _open = true;
            _flown = false;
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
            Collect();
            var shown = _shown;
            var visit = _open && shown.HasVisit;
            Hide();
            if (visit)
                ShowVisit(shown);
            ShowNext();
        }

        /// <summary>"Find a new job": closes the card and opens the offers.</summary>
        internal void NewJob()
        {
            Collect();
            var shown = _shown;
            var visit = _open && shown.HasVisit;
            Hide();
            var shell = GetComponentInParent<MapCommandShell>();
            if (shell != null)
                shell.OpenJobs(MapJobCategory.Available);
            if (visit)
                ShowVisit(shown);
        }

        /// <summary>The first delivery into a city: after the money, the city itself (its picture, its name, the XP for knowing it).</summary>
        void ShowVisit(MapDeliveryResult shown)
        {
            var canvas = GetComponentInParent<Canvas>();
            var overlay = canvas != null ? RewardOverlay.Attach(canvas.rootCanvas.transform as RectTransform) : null;
            if (overlay != null)
                overlay.Show(RewardMoment.City(shown.VisitCityId, shown.VisitXp));
        }

        void Collect()
        {
            // B3: a real (not demo) delivery collected this session; the notifications ask may follow.
            if (_open && _shown.IsValid && !MapDispatchDemo.Active)
                CollectedThisSession++;
            if (!_flown && _open && _shown.IsValid && _headline != null && _headline.gameObject.activeInHierarchy)
                Fly();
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
            // More than one thing happened on the way: the diary's chips tell it, in the note's place.
            _entries = MapRoadDiary.Entries(_shown, culture, key => Line(OpsContent.Table, key),
                "<color=#" + ColorUtility.ToHtmlStringRGB(MapHudPalette.Amber) + ">", "</color>");
            if (_entries.Count > 0)
                _note.text = "";
            _earningsLabel.text = Line(OpsContent.Table, net ? OpsContent.ResultNet : OpsContent.ResultReward);
            _headline.text = _shown.HeadlineText(culture);
            _gross.text = net
                ? Line(OpsContent.Table, OpsContent.ResultGross) + " " + _shown.GrossText(culture)
                : "";
            _xp.gameObject.SetActive(_shown.HasXp);
            _xpText.text = _shown.HasXp ? MapDeliveryResult.BonusSign + Format(Line(OpsContent.Table, OpsContent.CompanyXp), _shown.XpGained.ToString("N0", culture)) : "";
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
            LabelOf(_continue).text = Line(OpsContent.Table, OpsContent.ResultContinue);
            LabelOf(_newJob).text = Line(OpsContent.Table, OpsContent.ClaimNewJob);

            // The new city bonus is paid beside the net reward, so it stands apart from the breakdown.
            var city = _shown.HasCityBonus;
            _city.gameObject.SetActive(city);
            _picture.texture = MapCityBanners.Get(_shown.DestinationCityId);
            if (!city)
                return;
            var copy = Format(Line(OpsContent.Table, OpsContent.JobsCityBonus), _shown.CityBonusText(culture));
            var cut = copy.IndexOf(" · ", System.StringComparison.Ordinal);
            _cityBonus.text = cut < 0 ? copy : copy.Substring(0, cut);
            _cityNote.text = cut < 0 ? "" : copy.Substring(cut + 3);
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
            Refit(m.Point / _scale);
            MapManagementLayout.Place(_blocker, _viewport, _origin, _scale);
            MapManagementLayout.Place(_card, m.Card, _origin, _scale);
            PlaceIn(_icon.rectTransform, m.Icon);
            PlaceIn(_title.rectTransform, m.Title);
            PlaceIn(_route.rectTransform, m.Route);
            PlaceIn((RectTransform)_continue.transform, m.Button);
            UiButtons.FillHeight(_continue);
            var between = MapContractResultLayout.GapPoints * m.Point;
            var second = new Rect(m.Button.xMin - between - m.Button.width, m.Button.yMin, m.Button.width, m.Button.height);
            PlaceIn((RectTransform)_newJob.transform, second);
            _newJob.GetComponent<UiButtonFace>().FitTouch();
            if (_shown.HasCityBonus)
                PlaceCity(Rect.MinMaxRect(m.Route.xMin, m.Button.yMin, second.xMin - between, m.Button.yMax));
            _title.fontSize = Font(MapContractResultLayout.TitleType);
            _route.fontSize = Font(MapContractResultLayout.RouteType);
            FitButton(_continue, MapContractResultLayout.ButtonType);
            FitButton(_newJob, MapContractResultLayout.ButtonType);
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

            LayoutDiary(m);
            LayoutPicture(m);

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
            LayoutXp(pad, pad * 0.6f + labelH, Mathf.Max(1f, earningsH - pad * 1.2f - labelH - grossH));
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

        /// <summary>The delivery's XP at the right end of the money's line: the two things the job brought stand side by side.</summary>
        void LayoutXp(float pad, float y, float height)
        {
            if (!_shown.HasXp)
                return;
            var size = Font(MapContractResultLayout.RouteType);
            _xpText.fontSize = size;
            var w = _xpText.preferredWidth + 18f * _unit;
            var h = Mathf.Min(height, 24f * _unit);
            UiShapes.Round(_xp, UiShapes.Fill(), h * 0.5f);
            var chip = _xp.rectTransform;
            chip.anchorMin = chip.anchorMax = Vector2.one;
            chip.pivot = Vector2.one;
            chip.anchoredPosition = new Vector2(-pad, -y - (height - h) * 0.5f);
            chip.sizeDelta = new Vector2(w, h);
            // The money's line ends before the chip.
            var line = _headline.rectTransform;
            line.sizeDelta = new Vector2(line.sizeDelta.x - w - 6f * _unit, line.sizeDelta.y);
        }

        void FitButton(Button button, float points)
        {
            var label = LabelOf(button);
            var size = Font(points);
            MapTextFit.Line(label, label.text, size, Mathf.Min(size, Font(MapContractResultLayout.MinReadablePoints)));
        }

        void PlaceCity(Rect screen)
        {
            PlaceIn(_city, screen);
            var u = _unit;
            var icon = UiMetrics.IconTitle * u;
            var height = screen.height / _scale;
            Cell((RectTransform)_cityIcon.transform, 0f, (height - icon) * 0.5f, icon, icon);
            var x = icon + 8f * u;
            var width = screen.width / _scale - x;
            var line = height * 0.5f;
            Cell(_cityBonus.rectTransform, x, _cityNote.text.Length > 0 ? 0f : line * 0.5f, width, line);
            Cell(_cityNote.rectTransform, x, line, width, line);
            _cityBonus.fontSize = Font(MapContractResultLayout.RouteType);
            _cityNote.fontSize = Font(MapContractResultLayout.MinReadablePoints);
            Clip(_cityBonus);
            Clip(_cityNote);
        }

        /// <summary>The glass, corners and buttons at the screen's own size (built before it is known).</summary>
        void Refit(float unit)
        {
            if (Mathf.Abs(unit - _unit) < 0.0001f)
                return;
            _unit = unit;
            UiGlass.Refit(_card, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, unit);
            UiGlass.Refit(_earnings, UiMetrics.RadiusCard, 0f, 0f, unit);
            UiGlass.Refit(_breakdown, UiMetrics.RadiusCard, 0f, 0f, unit);
            UiGlass.Refit(_duration, UiMetrics.RadiusCard, 0f, 0f, unit);
            UiGlass.Refit(_score, UiMetrics.RadiusCard, 0f, 0f, unit);
            _continue = UiButtons.AtUnit(_continue, unit);
            _newJob = UiButtons.AtUnit(_newJob, unit);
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
            var top = pad * 0.35f;
            Stack(label.rectTransform, pad, top, labelH);
            Stack(value.rectTransform, pad, top + labelH, Mathf.Max(1f, tileH - top * 2f - labelH));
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

        // The arrival picture: the least and the most share of the card's width it takes from the right, how far it reaches
        // under the end of the longest head line and under the head (points), and how much of it shows through (less where
        // the road's note or diary stands on it).
        const float PictureLeast = 0.34f;
        const float PictureMost = 0.72f;
        const float PictureLap = 24f;
        const float PictureUnder = 12f;
        const float PictureAlpha = 0.9f;
        const float PictureQuiet = 0.34f;

        /// <summary>
        /// The city the truck arrived in, painted, in the head's right end (27 Dec): the card the player sees most often was
        /// the only reward without a picture. It starts where the title and the route end, melts into the card on its left
        /// and over the tiles, and takes no room: the card's measures are the same with and without it.
        /// </summary>
        void LayoutPicture(MapContractResultLayout.Metrics m)
        {
            var texture = _picture.texture;
            var show = texture != null;
            if (_pictureWindow.gameObject.activeSelf != show)
                _pictureWindow.gameObject.SetActive(show);
            if (!show)
                return;
            UiShapes.Round(_pictureWindow, UiShapes.Fill(), UiMetrics.RadiusPanel * _unit);
            var window = _pictureWindow.rectTransform;
            window.anchorMin = Vector2.zero;
            window.anchorMax = Vector2.one;
            window.offsetMin = new Vector2(_unit, _unit);
            window.offsetMax = new Vector2(-_unit, -_unit);
            var full = m.Card.width / _scale - 2f * _unit;
            var words = Mathf.Max(
                (m.Title.xMin - m.Card.xMin) / _scale + _title.preferredWidth,
                (m.Route.xMin - m.Card.xMin) / _scale + _route.preferredWidth);
            var width = Mathf.Clamp(full - words + PictureLap * _unit, full * PictureLeast, full * PictureMost);
            var height = (m.Card.yMax - m.Earnings.yMax) / _scale + PictureUnder * _unit;
            var rect = _picture.rectTransform;
            rect.anchorMin = Vector2.one;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
            _picture.uvRect = MapCityBanners.Crop(texture.width, texture.height, width, height);
            _picture.color = new Color(1f, 1f, 1f, _note.text.Length > 0 || _entries.Count > 0 ? PictureQuiet : PictureAlpha);
        }

        void LayoutDiary(MapContractResultLayout.Metrics m)
        {
            if (_entries.Count == 0)
            {
                _diary.Root.gameObject.SetActive(false);
                return;
            }

            var used = Mathf.Min(m.Route.width * 0.5f, _route.preferredWidth * _scale + 12f * m.Point);
            var height = MapRoadDiaryRow.HeightPoints * m.Point;
            var row = new Rect(m.Route.xMin + used, m.Route.center.y - height * 0.5f, m.Route.width - used, height);
            PlaceIn(_diary.Root, row);
            _diary.Show(_entries, row.width / m.Point, m.Point / _scale);
        }

        void BuildIfNeeded()
        {
            if (_built)
                return;

            _built = true;
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            // The blocker keeps taps off the map while the result is open; the bars stay usable.
            _blocker = Graphic("DeliveryResultBlocker", transform, Blocker, true);
            _card = UiGlass.Panel(transform, "DeliveryResultCard", 1f, out var fill);
            fill.raycastTarget = true;
            _card.gameObject.SetActive(false);
            MapPanelCover.Mark(_card);

            // Before every line and tile: they are drawn over it.
            _pictureWindow = OverlayWidgets.Image(_card, "DeliveryResultPicture", Color.white, false, false);
            _pictureWindow.gameObject.hideFlags = HideFlags.DontSave;
            _pictureWindow.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _picture = MapPackWidgets.Picture(_pictureWindow.transform, "Picture", null, 0f, 0f, 0f, 0f, 0.5f, 0.5f, 1f);
            _picture.enabled = true;
            _picture.gameObject.AddComponent<UiPictureMelt>().Set(0.45f, 0f, 0f, 0.45f);
            _pictureWindow.gameObject.SetActive(false);

            var iconItem = new GameObject("DeliveryResultIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconItem.hideFlags = HideFlags.DontSave;
            iconItem.transform.SetParent(_card, false);
            _icon = iconItem.GetComponent<Image>();
            _icon.sprite = UiIcons.Get(UiIcons.Check);
            _icon.color = MapHudPalette.Cyan;
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;

            _title = Label(_card, "DeliveryResultTitle", true, MapHudPalette.Ink);
            _route = Label(_card, "DeliveryResultRoute", false, MapHudPalette.InkSecondary);

            _note = Label(_card, "DeliveryResultNote", false, MapHudPalette.Warn);
            _note.alignment = TextAnchor.MiddleRight;
            _diary = new MapRoadDiaryRow(_card);

            _earnings = Box("DeliveryResultEarnings");
            _earningsLabel = Label(_earnings, "Label", false, MapHudPalette.InkSecondary);
            _headline = Label(_earnings, "Value", true, MapHudPalette.Amber);
            _gross = Label(_earnings, "Gross", false, MapHudPalette.InkSecondary);
            _xp = OverlayWidgets.Image(_earnings, "Xp", MapHudPalette.CyanFill, false, false);
            _xpText = Label(_xp.rectTransform, "XpText", true, MapHudPalette.Cyan);
            _xpText.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_xpText.rectTransform);
            _xp.gameObject.SetActive(false);

            _breakdown = Box("DeliveryResultBreakdown");
            for (var i = 0; i < MapContractResultLayout.CostRows; i++)
            {
                _costLabels[i] = Label(_breakdown, "CostLabel" + (MapDeliveryCost)i, false, MapHudPalette.InkSecondary);
                _costValues[i] = Label(_breakdown, "CostValue" + (MapDeliveryCost)i, false, MapHudPalette.Ink);
                _costValues[i].alignment = TextAnchor.MiddleRight;
            }

            _bonusLabel = Label(_breakdown, "BonusLabel", false, MapHudPalette.InkSecondary);
            _bonusValue = Label(_breakdown, "BonusValue", true, MapHudPalette.Amber);
            _bonusValue.alignment = TextAnchor.MiddleRight;
            _premiumLabel = Label(_breakdown, "PremiumLabel", false, MapHudPalette.InkSecondary);
            _premiumValue = Label(_breakdown, "PremiumValue", true, MapHudPalette.Amber);
            _premiumValue.alignment = TextAnchor.MiddleRight;

            _duration = Box("DeliveryResultDuration");
            _durationLabel = Label(_duration, "Label", false, MapHudPalette.InkSecondary);
            _durationValue = Label(_duration, "Value", true, MapHudPalette.Ink);
            _score = Box("DeliveryResultCompanyScore");
            _scoreLabel = Label(_score, "Label", false, MapHudPalette.InkSecondary);
            _scoreValue = Label(_score, "Value", true, MapHudPalette.Ink);
            _score.gameObject.SetActive(false);

            _city = OverlayWidgets.Node(_card, "DeliveryResultCityBonus");
            _cityIcon = OverlayWidgets.Icon(_city, "Icon", UiIcons.City, MapHudPalette.Amber);
            _cityBonus = Label(_city, "Value", true, MapHudPalette.Amber);
            _cityNote = Label(_city, "Note", false, MapHudPalette.InkSecondary);
            _city.gameObject.SetActive(false);

            _newJob = UiButtons.Secondary(_card, "DeliveryResultNewJob", 1f);
            _newJob.onClick.AddListener(NewJob);
            _continue = UiButtons.Primary(_card, "DeliveryResultContinue", 1f);
            _continue.onClick.AddListener(Continue);
            SetVisible(false);
        }

        static void Clip(Text label)
        {
            if (label != null && label.rectTransform.rect.width > 8f)
            {
                MapManagementLayout.ClipLabel(label);
                // A line a little taller than its row must not vanish.
                label.verticalOverflow = VerticalWrapMode.Overflow;
            }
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

        /// <summary>A box inside the card. The card's own glass takes the touches.</summary>
        RectTransform Box(string name)
        {
            var box = UiGlass.Card(_card, name, 1f, out var fill);
            fill.raycastTarget = false;
            return box;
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

        static Text Label(Transform parent, string name, bool strong, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = UiFonts.For(strong);
            text.fontStyle = FontStyle.Normal;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            // A line a little taller than its row must not vanish.
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }
    }
}
