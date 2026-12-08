using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Landscape company overview, the Company tab. Widgets are created at play and are not written into the scene.
    /// There is no company read contract yet, so the frame stays the unconnected state.
    /// The Market action opens the existing market panel on the map until a company-side market exists.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CompanyShell : MonoBehaviour
    {
        Text _brand;
        Text _heading;
        Text _status;
        Text _body;
        Text _buttonLabel;
        Text _marketLabel;
        Button _homeButton;
        Button _marketButton;
        Image _background;
        LayoutElement _overviewElement;
        LayoutElement _actionsElement;
        LayoutElement _buttonElement;
        LayoutElement _marketElement;
        ShellWidgets.Column _column;
        ShellTopBar _topBar;
        AppTabBar _tabBar;
        bool _built;
        bool _subscribed;
        bool _listening;
        bool _marketListening;
        int _width = -1;
        int _height = -1;
        Rect _safe;
        bool _layoutApplied;
        LocalizedString _brandSource;
        LocalizedString _headingSource;
        LocalizedString _statusSource;
        LocalizedString _bodySource;
        LocalizedString _buttonSource;
        LocalizedString _marketSource;

        public Button HomeButton => _homeButton;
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
            if (_homeButton != null && !_listening)
            {
                _homeButton.onClick.AddListener(OpenHome);
                _listening = true;
            }

            if (_marketButton != null && !_marketListening)
            {
                _marketButton.onClick.AddListener(OpenMarket);
                _marketListening = true;
            }

            ApplyCurrentScreen();
        }

        void OnDisable()
        {
            if (_homeButton != null && _listening)
            {
                _homeButton.onClick.RemoveListener(OpenHome);
                _listening = false;
            }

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
            DisposeSource(ref _brandSource);
            DisposeSource(ref _headingSource);
            DisposeSource(ref _statusSource);
            DisposeSource(ref _bodySource);
            DisposeSource(ref _buttonSource);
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

        public void OpenHome()
        {
            AppNavigation.ShowHome();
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
            ShellWidgets.Header(_column.Content, font, false, out _brand, out _heading, out _);
            var overview = ShellWidgets.Overview(_column.Content, font, out _status, out _body);
            var actions = ShellWidgets.HorizontalBand(_column.Content, "Actions", ShellTypography.BlockGap);
            _actionsElement = actions.GetComponent<LayoutElement>();
            _homeButton = ShellWidgets.ActionBar(actions, "Home", font, out _buttonLabel);
            _marketButton = ShellWidgets.ActionBar(actions, "Market", font, out _marketLabel);
            _overviewElement = overview.GetComponent<LayoutElement>();
            _buttonElement = _homeButton.GetComponent<LayoutElement>();
            _marketElement = _marketButton.GetComponent<LayoutElement>();

            _topBar = ShellTopBar.Build(root, font);
            _tabBar = AppTabBar.Attach(root);
            if (_tabBar != null)
                _tabBar.SetActive(AppTab.Company);

            _brandSource = Bind(_brand, ShellContent.Brand);
            _headingSource = Bind(_heading, ShellContent.CompanyHeading);
            _statusSource = Bind(_status, ShellContent.CompanyStatus);
            _bodySource = Bind(_body, ShellContent.CompanyUnconnected);
            _buttonSource = Bind(_buttonLabel, ShellContent.Home);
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
            ShellWidgets.SetLine(_brand, metrics.BrandSize, 1);
            ShellWidgets.SetLine(_heading, metrics.HeadingSize, 1);
            ShellWidgets.SetLine(_status, metrics.StatusSize, 1);
            ShellWidgets.SetLine(_body, metrics.BodySize, 2);
            ShellWidgets.SetLine(_buttonLabel, metrics.ButtonLabelSize, 1);
            ShellWidgets.SetLine(_marketLabel, metrics.ButtonLabelSize, 1);
            ShellWidgets.SetBox(_overviewElement, metrics.Notice.height / scale);
            ShellWidgets.SetBox(_actionsElement, metrics.ButtonHeight / scale);
            ShellWidgets.SetBox(_buttonElement, metrics.ButtonHeight / scale);
            ShellWidgets.SetWidth(_buttonElement, metrics.HomeButton.width / scale);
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
            var scene = gameObject.scene;
            if (!scene.IsValid())
                return;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (roots[i].GetComponentInChildren<EventSystem>(true) != null)
                    return;
            }

            var eventObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            ShellWidgets.Mark(eventObject);
            if (eventObject.scene != scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(eventObject, scene);
        }

        void Subscribe()
        {
            if (_subscribed)
                return;

            if (_brandSource != null)
                _brandSource.StringChanged += OnBrand;
            if (_headingSource != null)
                _headingSource.StringChanged += OnHeading;
            if (_statusSource != null)
                _statusSource.StringChanged += OnStatus;
            if (_bodySource != null)
                _bodySource.StringChanged += OnBody;
            if (_buttonSource != null)
                _buttonSource.StringChanged += OnButton;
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

            if (_brandSource != null)
                _brandSource.StringChanged -= OnBrand;
            if (_headingSource != null)
                _headingSource.StringChanged -= OnHeading;
            if (_statusSource != null)
                _statusSource.StringChanged -= OnStatus;
            if (_bodySource != null)
                _bodySource.StringChanged -= OnBody;
            if (_buttonSource != null)
                _buttonSource.StringChanged -= OnButton;
            if (_marketSource != null)
                _marketSource.StringChanged -= OnMarket;
            if (_topBar != null)
                _topBar.Unsubscribe();
            _subscribed = false;
        }

        void OnBrand(string value) { Set(_brand, value); }
        void OnHeading(string value) { Set(_heading, value); }
        void OnStatus(string value) { Set(_status, value); }
        void OnBody(string value) { Set(_body, value); }
        void OnButton(string value) { Set(_buttonLabel, value); }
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
