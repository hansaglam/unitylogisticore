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

        public Button MarketButton => _marketButton;
        public string Body => _body != null ? _body.text : string.Empty;
        public ShellTopBar TopBar => _topBar;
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

            ApplyCurrentScreen();
        }

        void OnDisable()
        {
            if (_marketButton != null && _marketListening)
            {
                _marketButton.onClick.RemoveListener(OpenMarket);
                _marketListening = false;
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
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            var metrics = CompanyShellLayout.Evaluate(screenWidth, screenHeight, safeArea);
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
            if (_topBar != null)
                _topBar.Unsubscribe();
            _subscribed = false;
        }

        void OnStatus(string value) { Set(_status, value); }
        void OnBody(string value) { Set(_body, value); }
        void OnMarket(string value) { Set(_marketLabel, value); }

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
