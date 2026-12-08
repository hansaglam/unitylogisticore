using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Landscape company overview, the Company tab. Widgets are created at play and are not written into the scene.
    /// The shared top bar carries the brand; there is no Home screen to return to (the tab bar navigates).
    /// There is no company read contract yet, so the frame stays the unconnected state.
    /// The Market action opens the existing market panel on the map until a company-side market exists.
    /// Where the weekly leaderboard will be, a small notice says it returns with a new season in January
    /// (v2.0, 10 December decision); its close button hides it for the rest of the session.
    /// Next to the notice, the Company Score tile shows the total and this week's score from
    /// getMyCompanyState (demo values without a session). The Daily rewards action opens the
    /// <see cref="DailyPanel"/> (login reward strip and daily quests) over the frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CompanyShell : MonoBehaviour
    {
        Text _status;
        Text _body;
        Text _marketLabel;
        Button _marketButton;
        Image _background;
        LayoutElement _overviewElement;
        LayoutElement _actionsElement;
        LayoutElement _marketElement;
        ShellWidgets.Column _column;
        ShellTopBar _topBar;
        AppTabBar _tabBar;
        bool _built;
        bool _subscribed;
        bool _marketListening;
        int _width = -1;
        int _height = -1;
        Rect _safe;
        bool _layoutApplied;
        LocalizedString _statusSource;
        LocalizedString _bodySource;
        LocalizedString _marketSource;
        RectTransform _announcement;
        LayoutElement _announcementElement;
        Text _announcementBody;
        Button _announcementClose;
        LocalizedString _announcementSource;
        bool _announcementListening;
        RectTransform _band;
        LayoutElement _bandElement;
        RectTransform _score;
        LayoutElement _scoreElement;
        Image _scoreIcon;
        LayoutElement _scoreIconElement;
        Text _scoreTotalLabel;
        Text _scoreTotalValue;
        Text _scoreWeeklyLabel;
        Text _scoreWeeklyValue;
        Button _dailyButton;
        Text _dailyLabel;
        LayoutElement _dailyElement;
        bool _dailyListening;
        DailyPanel _daily;
        CompanyScoreSource _scoreSource;
        ClientCompanyScore _shownScore;
        bool _scoreShown;
        string _scoreCulture = string.Empty;
        float _sessionClock;

        /// <summary>How often a demo Company screen looks for a signed-in session, in seconds.</summary>
        public const float SessionCheckSeconds = 2f;

        /// <summary>
        /// True once the player closed the leaderboard notice; it stays closed until the app restarts.
        /// </summary>
        internal static bool LeaderboardNoticeDismissed { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            LeaderboardNoticeDismissed = false;
        }

        public Button MarketButton => _marketButton;
        public string Body => _body != null ? _body.text : string.Empty;
        public ShellTopBar TopBar => _topBar;

        /// <summary>True while the weekly leaderboard notice is shown.</summary>
        public bool AnnouncementVisible => _announcement != null && _announcement.gameObject.activeSelf;
        public string AnnouncementText => AnnouncementVisible && _announcementBody != null ? _announcementBody.text : string.Empty;
        public Button AnnouncementCloseButton => _announcementClose;
        internal RectTransform AnnouncementRect => _announcement;
        public AppTabBar TabBar => _tabBar;

        public Button DailyButton => _dailyButton;
        public string DailyButtonText => _dailyLabel != null ? _dailyLabel.text : string.Empty;
        public DailyPanel Daily => _daily;
        public CompanyScoreSource ScoreSource => _scoreSource;
        public bool ScoreVisible => _score != null && _score.gameObject.activeInHierarchy;
        public string ScoreTotalLabel => _scoreTotalLabel != null ? _scoreTotalLabel.text : string.Empty;
        public string ScoreTotalText => _scoreTotalValue != null ? _scoreTotalValue.text : string.Empty;
        public string ScoreWeeklyLabel => _scoreWeeklyLabel != null ? _scoreWeeklyLabel.text : string.Empty;
        public string ScoreWeeklyText => _scoreWeeklyValue != null ? _scoreWeeklyValue.text : string.Empty;
        internal RectTransform ScoreRect => _score;
        internal RectTransform DailyRect => _dailyButton != null ? (RectTransform)_dailyButton.transform : null;

        void Awake()
        {
            BuildIfNeeded();
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            ScreenLayouts.Apply(ScreenLayoutMode.Landscape);
            Subscribe();
            if (_marketButton != null && !_marketListening)
            {
                _marketButton.onClick.AddListener(OpenMarket);
                _marketListening = true;
            }

            if (_announcementClose != null && !_announcementListening)
            {
                _announcementClose.onClick.AddListener(DismissAnnouncement);
                _announcementListening = true;
            }

            if (_dailyButton != null && !_dailyListening)
            {
                _dailyButton.onClick.AddListener(OpenDaily);
                _dailyListening = true;
            }

            ChooseScoreSource();
            ApplyCurrentScreen();
        }

        void OnDisable()
        {
            if (_marketButton != null && _marketListening)
            {
                _marketButton.onClick.RemoveListener(OpenMarket);
                _marketListening = false;
            }

            if (_announcementClose != null && _announcementListening)
            {
                _announcementClose.onClick.RemoveListener(DismissAnnouncement);
                _announcementListening = false;
            }

            if (_dailyButton != null && _dailyListening)
            {
                _dailyButton.onClick.RemoveListener(OpenDaily);
                _dailyListening = false;
            }

            Unsubscribe();
        }

        void OnDestroy()
        {
            Unsubscribe();
            if (_topBar != null)
                _topBar.Dispose();
            DisposeSource(ref _statusSource);
            DisposeSource(ref _bodySource);
            DisposeSource(ref _marketSource);
            DisposeSource(ref _announcementSource);
        }

        static void DisposeSource(ref LocalizedString source)
        {
            if (source == null)
                return;

            ((System.IDisposable)source).Dispose();
            source = null;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            ApplyCurrentScreen();
            if (_scoreSource != null && _scoreSource.IsDemo)
            {
                _sessionClock += Time.unscaledDeltaTime;
                if (_sessionClock >= SessionCheckSeconds)
                {
                    _sessionClock = 0f;
                    ChooseScoreSource();
                }
            }

            PresentScore();
        }

        /// <summary>
        /// The score's source: the signed-in session's getMyCompanyState when the approved local emulator is
        /// ready, else the demo values. A live source reads once each time the screen is shown.
        /// </summary>
        void ChooseScoreSource()
        {
            var live = ClientFacilityFunctionsInvoker.SessionReady();
            if (live)
            {
                if (_scoreSource == null || _scoreSource.IsDemo)
                    _scoreSource = CompanyScoreSource.Live();
                _scoreSource.Refresh();
            }
            else if (_scoreSource == null || !_scoreSource.IsDemo)
            {
                _scoreSource = CompanyScoreSource.Demo();
            }
        }

        /// <summary>Binds a score source by hand (tests): the screen shows it on its next present.</summary>
        internal void BindScore(CompanyScoreSource source)
        {
            _scoreSource = source;
            _scoreShown = false;
            PresentScore();
        }

        /// <summary>
        /// Writes the score labels, the Daily rewards label and the score numbers when the score or the locale
        /// changed (and again while a label waits for its table); "—" while there is no score.
        /// </summary>
        public void PresentScore()
        {
            if (_scoreTotalValue == null)
                return;

            var labelsMissing = _scoreTotalLabel.text.Length == 0
                || _scoreWeeklyLabel.text.Length == 0
                || _dailyLabel.text.Length == 0;

            var culture = LocaleService.CurrentCulture;
            var score = default(ClientCompanyScore);
            var has = _scoreSource != null && _scoreSource.TryGetScore(out score);
            if (!has)
                score = default;
            var cultureName = culture != null ? culture.Name : string.Empty;
            if (_scoreShown
                && !labelsMissing
                && has == _shownScore.Present
                && score.Total == _shownScore.Total
                && score.Weekly == _shownScore.Weekly
                && cultureName == _scoreCulture)
                return;

            _scoreShown = true;
            _shownScore = score;
            _scoreCulture = cultureName;
            _scoreTotalLabel.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.CompanyScoreTotal);
            _scoreWeeklyLabel.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.CompanyScoreWeekly);
            _dailyLabel.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.CompanyDaily);
            _scoreTotalValue.text = has && culture != null ? score.Total.ToString("N0", culture) : LocalizedFormatting.Missing;
            _scoreWeeklyValue.text = has && culture != null ? score.Weekly.ToString("N0", culture) : LocalizedFormatting.Missing;
        }

        /// <summary>
        /// Opens the Daily screen: the signed-in session's getMyDailyState on the approved local emulator,
        /// else the demo. Claims stay single intents; while live commands are off they answer LIVE_HOLD.
        /// </summary>
        public void OpenDaily()
        {
            if (_daily == null)
                return;

            var live = ClientFacilityFunctionsInvoker.SessionReady();
            if (live && (_daily.Source == null || _daily.Source.IsDemo))
                _daily.Bind(new DailyLiveSource());
            else if (!live && (_daily.Source == null || !_daily.Source.IsDemo))
                _daily.BindDemo();
            if (_width >= 0)
                _daily.Apply(_width, _height, _safe);
            _daily.Open();
        }

        /// <summary>
        /// Market belongs to the Company tab. Until it has its own screen, it opens the map's market panel.
        /// </summary>
        public void OpenMarket()
        {
            AppNavigation.ShowMapPanel(MapModule.Market);
        }

        /// <summary>Hides the leaderboard notice for the rest of the session.</summary>
        public void DismissAnnouncement()
        {
            LeaderboardNoticeDismissed = true;
            if (_announcement != null)
                _announcement.gameObject.SetActive(false);
            if (_width >= 0)
                Apply(_width, _height, _safe);
        }

        public void BuildIfNeeded()
        {
            if (_built)
                return;

            _built = true;
            EnsureEventSystem();
            var font = ShellWidgets.Builtin();
            var root = transform as RectTransform;
            if (root == null)
                return;

            ShellWidgets.UseLandscapeReference(this);
            _background = root.GetComponent<Image>();
            if (_background == null)
                _background = root.gameObject.AddComponent<Image>();
            _background.color = ShellPalette.Background;
            _background.raycastTarget = false;

            var safeObject = new GameObject("Safe", typeof(RectTransform), typeof(SafeAreaRect));
            safeObject.transform.SetParent(root, false);
            ShellWidgets.Mark(safeObject);
            ShellWidgets.Stretch((RectTransform)safeObject.transform);

            _column = ShellWidgets.ScrollColumn(safeObject.transform);
            // Demo values until a signed-in session is found (OnEnable, then every SessionCheckSeconds).
            _scoreSource = CompanyScoreSource.Demo();
            _band = ShellWidgets.HorizontalBand(_column.Content, "ScoreBand", ShellTypography.BlockGap);
            _bandElement = _band.GetComponent<LayoutElement>();
            BuildScore(_band, font);
            _announcement = ShellWidgets.Notice(_band, font, out _announcementBody);
            _announcement.name = "LeaderboardNotice";
            _announcementElement = _announcement.GetComponent<LayoutElement>();
            var noticeIcon = _announcement.Find("Pip");
            if (noticeIcon != null)
            {
                var image = noticeIcon.GetComponent<Image>();
                image.sprite = UiIcons.Get(UiIcons.Announcement);
                image.preserveAspect = true;
                image.color = ShellPalette.Accent;
                var iconElement = noticeIcon.GetComponent<LayoutElement>();
                iconElement.minWidth = iconElement.preferredWidth = 48f;
                iconElement.minHeight = iconElement.preferredHeight = 48f;
            }

            _announcementClose = NoticeClose(_announcement);
            _announcement.gameObject.SetActive(!LeaderboardNoticeDismissed);
            var overview = ShellWidgets.Overview(_column.Content, font, out _status, out _body);
            var actions = ShellWidgets.HorizontalBand(_column.Content, "Actions", ShellTypography.BlockGap);
            _actionsElement = actions.GetComponent<LayoutElement>();
            _dailyButton = ShellWidgets.ActionBar(actions, "Daily", font, UiIcons.Daily, out _dailyLabel);
            _dailyElement = _dailyButton.GetComponent<LayoutElement>();
            _marketButton = ShellWidgets.ActionBar(actions, "Market", font, UiIcons.Market, out _marketLabel);
            _overviewElement = overview.GetComponent<LayoutElement>();
            _marketElement = _marketButton.GetComponent<LayoutElement>();

            _topBar = ShellTopBar.Build(root, font);
            _tabBar = AppTabBar.Attach(root);
            if (_tabBar != null)
                _tabBar.SetActive(AppTab.Company);
            _daily = DailyPanel.Attach(root, font);

            _statusSource = Bind(_status, ShellContent.CompanyStatus);
            _bodySource = Bind(_body, ShellContent.CompanyUnconnected);
            _marketSource = Bind(_marketLabel, ShellContent.CompanyMarket);
            if (_announcementBody != null)
                _announcementBody.text = string.Empty;
            _announcementSource = new LocalizedString(LogistiCore.Localization.OpsContent.Table, LogistiCore.Localization.OpsContent.CompanyLeaderboardNotice);
            PresentScore();
        }

        /// <summary>
        /// The Company Score tile: the score icon, then "Company Score" over the total and "This week" over
        /// the weekly score, each a caption over a bold number.
        /// </summary>
        void BuildScore(Transform parent, Font font)
        {
            var item = new GameObject(
                "CompanyScore",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(HorizontalLayoutGroup),
                typeof(LayoutElement));
            item.transform.SetParent(parent, false);
            ShellWidgets.Mark(item);
            _score = (RectTransform)item.transform;
            var face = item.GetComponent<Image>();
            face.color = ShellPalette.Card;
            face.raycastTarget = false;
            var layout = item.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.spacing = ShellTypography.CardPad;
            layout.padding = new RectOffset(22, 22, 12, 12);
            _scoreElement = item.GetComponent<LayoutElement>();

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            icon.transform.SetParent(item.transform, false);
            ShellWidgets.Mark(icon);
            _scoreIcon = icon.GetComponent<Image>();
            _scoreIcon.sprite = UiIcons.Get(UiIcons.Score);
            _scoreIcon.preserveAspect = true;
            _scoreIcon.color = ShellPalette.Accent;
            _scoreIcon.raycastTarget = false;
            _scoreIconElement = icon.GetComponent<LayoutElement>();
            _scoreIconElement.minWidth = _scoreIconElement.preferredWidth = 56f;
            _scoreIconElement.minHeight = _scoreIconElement.preferredHeight = 56f;
            _scoreIconElement.flexibleWidth = 0f;

            ScoreColumn(item.transform, "Total", font, out _scoreTotalLabel, out _scoreTotalValue);
            ScoreColumn(item.transform, "Weekly", font, out _scoreWeeklyLabel, out _scoreWeeklyValue);
        }

        static void ScoreColumn(Transform parent, string name, Font font, out Text label, out Text value)
        {
            var column = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            column.transform.SetParent(parent, false);
            ShellWidgets.Mark(column);
            var layout = column.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 2f;
            column.GetComponent<LayoutElement>().flexibleWidth = 1f;
            label = ShellWidgets.Text(column.transform, "Label", font, FontStyle.Normal, ShellPalette.TextMuted, TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            value = ShellWidgets.Text(column.transform, "Value", font, FontStyle.Bold, ShellPalette.Text, TextAnchor.MiddleLeft);
            value.horizontalOverflow = HorizontalWrapMode.Overflow;
            value.text = LocalizedFormatting.Missing;
        }

        /// <summary>The notice's close button: a 104 canvas-unit (at least 44 pt) touch target with the close icon at its right end.</summary>
        static Button NoticeClose(RectTransform notice)
        {
            var item = new GameObject("Close", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            item.transform.SetParent(notice, false);
            ShellWidgets.Mark(item);
            var face = item.GetComponent<Image>();
            face.color = new Color(1f, 1f, 1f, 0f);
            face.raycastTarget = true;
            var element = item.GetComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = 104f;
            element.minHeight = element.preferredHeight = 104f;
            element.flexibleWidth = 0f;
            element.flexibleHeight = 0f;
            var button = item.GetComponent<Button>();
            button.targetGraphic = face;
            var glyph = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            glyph.transform.SetParent(item.transform, false);
            ShellWidgets.Mark(glyph);
            var icon = glyph.GetComponent<Image>();
            icon.sprite = UiIcons.Get(UiIcons.Close);
            icon.preserveAspect = true;
            icon.color = ShellPalette.TextSecondary;
            icon.raycastTarget = false;
            var rect = (RectTransform)glyph.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(48f, 48f);
            rect.anchoredPosition = Vector2.zero;
            return button;
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            var showNotice = !LeaderboardNoticeDismissed;
            if (_announcement != null && _announcement.gameObject.activeSelf != showNotice)
                _announcement.gameObject.SetActive(showNotice);
            var metrics = CompanyShellLayout.Evaluate(screenWidth, screenHeight, safeArea, showNotice);
            var scale = metrics.CanvasScale;
            ShellWidgets.FitFrame(_column, safeArea, screenWidth, screenHeight, metrics.Frame, scale);
            if (_column.Layout != null)
            {
                var padX = Mathf.RoundToInt(metrics.Padding / scale);
                var padY = Mathf.RoundToInt(metrics.PaddingY / scale);
                _column.Layout.padding = new RectOffset(padX, padX, padY, padY);
                _column.Layout.spacing = ShellTypography.BlockGap;
            }

            ShellWidgets.UseScroll(_column, metrics.Overflow);
            ShellWidgets.SetLine(_status, metrics.StatusSize, 1);
            ShellWidgets.SetLine(_body, metrics.BodySize, 2);
            ShellWidgets.SetLine(_marketLabel, metrics.ButtonLabelSize, 1);
            ShellWidgets.SetBox(_overviewElement, metrics.Notice.height / scale);
            ShellWidgets.SetBox(_bandElement, metrics.Band.height / scale);
            ShellWidgets.SetBox(_scoreElement, metrics.Score.height / scale);
            ShellWidgets.SetWidth(_scoreElement, metrics.Score.width / scale);
            ShellWidgets.SetLine(_scoreTotalLabel, ShellTypography.Caption, 1);
            ShellWidgets.SetLine(_scoreWeeklyLabel, ShellTypography.Caption, 1);
            ShellWidgets.SetLine(_scoreTotalValue, metrics.StatusSize, 1);
            ShellWidgets.SetLine(_scoreWeeklyValue, metrics.StatusSize, 1);
            if (showNotice)
            {
                ShellWidgets.SetBox(_announcementElement, metrics.AnnouncementHeight / scale);
                // Two lines at most, inside the band.
                ShellWidgets.SetLine(_announcementBody, metrics.BodySize, 2);
            }
            ShellWidgets.SetBox(_actionsElement, metrics.ButtonHeight / scale);
            ShellWidgets.SetBox(_dailyElement, metrics.ButtonHeight / scale);
            ShellWidgets.SetWidth(_dailyElement, metrics.DailyButton.width / scale);
            ShellWidgets.SetLine(_dailyLabel, metrics.ButtonLabelSize, 1);
            ShellWidgets.SetBox(_marketElement, metrics.ButtonHeight / scale);
            ShellWidgets.SetWidth(_marketElement, metrics.MarketButton.width / scale);
            if (_topBar != null)
                _topBar.Apply(screenWidth, screenHeight, safeArea);
            if (_tabBar != null)
                _tabBar.Apply(screenWidth, screenHeight, safeArea);
            if (_daily != null)
                _daily.Apply(screenWidth, screenHeight, safeArea);

            _width = screenWidth < 1f ? 0 : Mathf.RoundToInt(screenWidth);
            _height = screenHeight < 1f ? 0 : Mathf.RoundToInt(screenHeight);
            _safe = safeArea;
            _layoutApplied = true;
        }

        void ApplyCurrentScreen()
        {
            var width = Screen.width;
            var height = Screen.height;
            var safe = Screen.safeArea;
            if (_layoutApplied && width == _width && height == _height && safe == _safe)
                return;

            Apply(width, height, safe);
        }

        void EnsureEventSystem()
        {
            ShellEventSystem.Ensure(gameObject.scene, Application.isPlaying);
        }

        void Subscribe()
        {
            if (_subscribed)
                return;

            if (_statusSource != null)
                _statusSource.StringChanged += OnStatus;
            if (_bodySource != null)
                _bodySource.StringChanged += OnBody;
            if (_marketSource != null)
                _marketSource.StringChanged += OnMarket;
            if (_announcementSource != null)
                _announcementSource.StringChanged += OnAnnouncement;

            if (_topBar != null)
                _topBar.Subscribe();
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (!_subscribed)
                return;

            if (_statusSource != null)
                _statusSource.StringChanged -= OnStatus;
            if (_bodySource != null)
                _bodySource.StringChanged -= OnBody;
            if (_marketSource != null)
                _marketSource.StringChanged -= OnMarket;
            if (_announcementSource != null)
                _announcementSource.StringChanged -= OnAnnouncement;

            if (_topBar != null)
                _topBar.Unsubscribe();
            _subscribed = false;
        }

        void OnStatus(string value) { Set(_status, value); }
        void OnBody(string value) { Set(_body, value); }
        void OnMarket(string value) { Set(_marketLabel, value); }
        void OnAnnouncement(string value) { Set(_announcementBody, value); }


        static void Set(Text text, string value)
        {
            if (text != null)
                text.text = value ?? string.Empty;
        }

        static LocalizedString Bind(Text target, string key)
        {
            if (target != null)
                target.text = string.Empty;
            return new LocalizedString(ShellContent.Table, key);
        }

    }
}
