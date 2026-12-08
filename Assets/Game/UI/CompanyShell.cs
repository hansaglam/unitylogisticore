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
            _announcement = ShellWidgets.Notice(_column.Content, font, out _announcementBody);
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
            _marketButton = ShellWidgets.ActionBar(actions, "Market", font, UiIcons.Market, out _marketLabel);
            _overviewElement = overview.GetComponent<LayoutElement>();
            _marketElement = _marketButton.GetComponent<LayoutElement>();

            _topBar = ShellTopBar.Build(root, font);
            _tabBar = AppTabBar.Attach(root);
            if (_tabBar != null)
                _tabBar.SetActive(AppTab.Company);

            _statusSource = Bind(_status, ShellContent.CompanyStatus);
            _bodySource = Bind(_body, ShellContent.CompanyUnconnected);
            _marketSource = Bind(_marketLabel, ShellContent.CompanyMarket);
            if (_announcementBody != null)
                _announcementBody.text = string.Empty;
            _announcementSource = new LocalizedString(LogistiCore.Localization.OpsContent.Table, LogistiCore.Localization.OpsContent.CompanyLeaderboardNotice);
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
            if (showNotice)
            {
                ShellWidgets.SetBox(_announcementElement, metrics.AnnouncementHeight / scale);
                // Two lines at most, inside the band.
                ShellWidgets.SetLine(_announcementBody, metrics.BodySize, 2);
            }
            ShellWidgets.SetBox(_actionsElement, metrics.ButtonHeight / scale);
            ShellWidgets.SetBox(_marketElement, metrics.ButtonHeight / scale);
            ShellWidgets.SetWidth(_marketElement, metrics.MarketButton.width / scale);
            if (_topBar != null)
                _topBar.Apply(screenWidth, screenHeight, safeArea);
            if (_tabBar != null)
                _tabBar.Apply(screenWidth, screenHeight, safeArea);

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
