using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Runtime command shell for the world map, the screen the game opens on. One header, one
    /// city context panel, one operational status strip, and the Transport menu in the map's
    /// bottom-left corner (Road live, the other modes coming soon). The map scene keeps its
    /// geography. In play the shared bottom tab bar sits under the shell; Fleet, Jobs and Warehouses
    /// open from those tabs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapCommandShell : MonoBehaviour
    {
        static readonly Color Surface = new Color(0.016f, 0.036f, 0.062f, 1f);
        static readonly Color SurfaceRaised = new Color(0.055f, 0.102f, 0.138f, 1f);
        static readonly Color StrokeColor = new Color(0.47f, 0.76f, 0.84f, 0.38f);
        RectTransform _rect;
        RectTransform _header;
        RectTransform _rail;
        MapTransportMenu _transport;
        RectTransform _railViewport;
        RectTransform _railContent;
        ScrollRect _railScroll;
        Scrollbar _railBar;
        bool _railLaidOut;
        bool _regionLaidOut;
        float _railNormalized = 1f;
        bool _railPinned;
        bool _railDragging;
        RectTransform _context;
        RectTransform _summary;
        RectTransform _future;
        RectTransform _leftBleed;
        RectTransform _rightBleed;
        Button _close;
        Button _regionChip;
        RectTransform _regionMenu;
        CanvasGroup _menuGroup;
        RectTransform _regionContent;
        ScrollRect _regionScroll;
        Scrollbar _regionBar;
        bool _menuOpen;
        bool _menuAnimating;
        float _menuFrom;
        float _menuTime;
        Vector2 _menuRest;
        const float MenuMotionSeconds = 0.18f;
        readonly Button[] _regionRows = new Button[8];
        Text _brandLead;
        Text _brandTail;
        RectTransform _brandChip;
        float _brandEnd;
        bool _stripShown = true;
        Text _economyText;
        Text _progressText;
        MapTopHud _hud;
        float _headerLeftPad;
        float _headerRightPad;
        float _headerTopPad;
        Text _regionLabel;
        int _region = 1;
        readonly string[] _regionNames = new string[8];
        string _regionSoon = string.Empty;
        string _regionSoonShort = string.Empty;
        string _regionOpensSoon = string.Empty;
        RectTransform _regionToast;
        Text _regionToastText;
        CanvasGroup _regionToastGroup;
        float _regionToastLeft;
        Rect _menuScreen;
        /// <summary>A region row in design points: its side air, and the cyan mark of the shown region inside it.</summary>
        const float RegionRowPad = 14f;
        const float RegionMarkInset = 3f;
        const float RegionMarkWidth = 3f;
        float _rowTextPad = -12f;
        int _rowFont = 15;

        /// <summary>How long the "Opening soon" notice stays after a locked region is tapped (as the map's lock tag).</summary>
        public const float RegionToastSeconds = MapLockedHint.TapSeconds;
        readonly Button[] _moduleButtons = new Button[8];
        Text _section;
        Text _prompt;
        Text _cityName;
        string _cityNameFull = string.Empty;
        int _cityTitleSize;
        MapCityPanel _cityPanel;
        float _cityTop;
        int _cityFont;
        float _cityTouch;
        Text _summaryText;
        Text _summaryAction;
        Button _summaryButton;
        Image _summaryPip;
        MapOperationStatus _stripStatus;
        string _stripLoading = string.Empty;
        string _stripError = string.Empty;
        string _stripIdle = string.Empty;
        string _stripSingle = string.Empty;
        string _stripMultiple = string.Empty;
        string _stripJobs = string.Empty;
        string _presentedStrip = string.Empty;
        bool _presentedJobs;
        float _copyLeft;
        float _copyRight;
        float _copyBottom;
        Image _contextImage;
        RectTransform _contextGlass;
        Rect _contextFrame;
        Image _closeBox;
        Image _closeLine;
        RectTransform _closeMark;
        int _cityTitleMin;
        MapMarkerLayer _markers;
        MapCameraRig _rig;
        MapManagementPanel _management;
        MapSoonPanel _soon;
        int _soonRestoreIndex = -1;
        MapModule _soonRestoreModule;
        bool _soonRestoreExpanded;
        bool _soonRestoreOpen;
        bool _built;
        bool _listening;
        bool _applying;
        bool _suspendReframe;
        JobReturn _jobReturn;
        string _jobReturnCity;
        PanelState _state;
        int _moduleIndex = -1;
        int _width = -1;
        int _height = -1;
        Rect _safe;
        Rect _layoutSafe;
        float _rootLift;
        AppTabBar _tabBar;
        MapContractResultView _result;
        System.Func<AppTab> _tabSource;
        MapCommandLayout.Metrics _metrics;
        string _mapTitle = string.Empty;
        string _cityHeading = string.Empty;
        string _selectPrompt = string.Empty;
        string _unavailable = string.Empty;
        readonly string[] _moduleNames = new string[8];

        readonly List<Binding> _bindings = new List<Binding>(16);

        public enum PanelState
        {
            Closed = 0,
            City = 1,
            Module = 2
        }

        /// <summary>Where back or close on a big job screen opened by one tap returns to (fb8 1).</summary>
        internal enum JobReturn
        {
            None = 0,
            City = 1,
            CompactList = 2
        }

        public Button RegionButton => _regionChip;
        public bool RegionUiIntact => RegionRowsIntact();
        public int AliveRegionRowCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _regionRows.Length; i++)
                {
                    if (_regionRows[i] != null)
                        count++;
                }

                return count;
            }
        }

        public void SimulateStaleRegionRows()
        {
            TearDownRegion();
            _built = true;
        }

        public int LocalizationBindingCount => _bindings.Count;

        /// <summary>
        /// fb15 (test seam): while true, a running shell keeps the screen a test posed with <see cref="Apply"/> instead
        /// of laying out again for the Game view's own size in LateUpdate. PlayMode tests that pose 1920×1080 or a phone
        /// then measure that pose whatever size the Game view has. Tests set it and clear it in their teardown.
        /// </summary>
        internal static bool HoldPosedScreenForTests { get; set; }

        public void PresentCurrentStripForTests()
        {
            PresentStrip(MapOperationStrip.Current);
        }
        public bool RegionMenuOpen => _menuOpen;
        public int RegionIndex => _region;
        public Button CloseButton => _close;
        public PanelState State => _state;
        public Rect Viewport => _metrics.Viewport;
        public Rect HeaderRect => _metrics.Header;
        public Rect RailRect => _metrics.Rail;
        public Rect ContextRect => _metrics.Context;
        public Rect SummaryRect => _metrics.Summary;
        public bool FutureModesVisible =>
            _moduleButtons.Length > MapModuleIds.FirstTransport
            && _moduleButtons[MapModuleIds.FirstTransport] != null
            && _moduleButtons[MapModuleIds.FirstTransport].gameObject.activeSelf;
        public bool ContextOpen => _state != PanelState.Closed && _metrics.ContextOpen;
        /// <summary>Coordinates are never shown to the player (owner feedback on İ4); kept for the tests that check it.</summary>
        public bool CoordinatesVisible => false;
        public string SummaryText => _summaryText != null ? _summaryText.text : string.Empty;

        /// <summary>True while the bottom operations strip is shown (hidden in release players while unconfigured).</summary>
        internal bool SummaryVisible => _summary != null && _summary.gameObject.activeSelf;

        /// <summary>Presents the operations strip again (tests switch <see cref="DevBuild"/> and look).</summary>
        internal void PresentStripForTests(MapOperationSnapshot snapshot)
        {
            _presentedStrip = null;
            PresentStrip(snapshot);
        }
        public string CityText => _state == PanelState.City && _cityName != null && _cityName.enabled ? _cityName.text : string.Empty;
        public string PromptText => _state != PanelState.Closed && _prompt != null && _prompt.enabled ? _prompt.text : string.Empty;
        public string ModuleBody => ModuleCopy();
        public int InteractiveButtonCount => GetComponentsInChildren<Button>(true).Length;
        public MapManagementPanel Management => _management;
        public MapSoonPanel Soon => _soon;
        public bool SoonOpen => _soon != null && _soon.IsOpen;
        public ScrollRect RailScroll => _railScroll;
        public ScrollRect RegionScroll => _regionScroll;
        public bool ManagementOpen => _management != null && _management.IsOpen;

        /// <summary>
        /// Owner decision 9 (18 Dec): the Fleet panel (and its Shop) is glass, and no city, sea or country name reads
        /// through it. The name layers place their names in <paramref name="viewport"/> cut at the panel's left edge:
        /// the compact panel keeps the names to the map on its left, the expanded one covers the whole map and leaves
        /// no room for a name. Other panels and a closed panel leave the viewport as it is.
        /// </summary>
        internal Rect KeepNamesOut(Rect viewport)
        {
            var edge = NamesEdge;
            if (edge >= viewport.xMax)
                return viewport;
            var right = Mathf.Max(viewport.xMin, edge);
            return new Rect(viewport.xMin, viewport.yMin, right - viewport.xMin, viewport.height);
        }

        /// <summary>The screen x the names stop at while the Fleet panel is open; +infinity otherwise.</summary>
        internal float NamesEdge
        {
            get
            {
                if (_management == null || !_management.IsOpen || _management.Module != MapModule.Fleet)
                    return float.PositiveInfinity;
                var frame = _management.PlacedScreenFrame;
                return frame.width < 1f ? float.PositiveInfinity : frame.xMin;
            }
        }

        /// <summary>
        /// Bottom-left transport control that replaced the left rail.
        /// </summary>
        public MapTransportMenu Transport => _transport;

        /// <summary>
        /// The transport button and, while open, its list in screen pixels, as the last <see cref="Apply"/> for a
        /// <paramref name="width"/>×<paramref name="height"/> screen placed them (city names keep clear of them,
        /// owner fb8 6). The shell lays out on its own safe rect (above the tab bar), so that rect is the origin.
        /// False when the menu is hidden or the shell was laid out for another screen size. No allocation.
        /// </summary>
        internal bool TryTransportScreenRects(int width, int height, out Rect button, out Rect list)
        {
            button = default;
            list = default;
            if (_transport == null || width != _width || height != _height || _width <= 0)
                return false;
            var scale = MapHudLayout.CanvasScale(_width, _height);
            if (scale < 0.0001f)
                scale = 1f;
            var origin = _layoutSafe.width < 1f || _layoutSafe.height < 1f
                ? new Rect(0f, 0f, _width, _height)
                : _layoutSafe;
            return _transport.TryScreenRects(origin, scale, out button, out list);
        }

        /// <summary>
        /// The floating tab bar's screen rectangle as it was last laid out (map names keep off it: visual identity
        /// step 6). False without a bar or when it was laid out for another screen size. No allocation.
        /// </summary>
        internal bool TryTabBarScreenRect(int width, int height, out Rect bar)
        {
            bar = default;
            if (_tabBar == null || !_tabBar.isActiveAndEnabled || !_tabBar.TryMetrics(width, height, out var metrics))
                return false;
            bar = metrics.Bar;
            return bar.width > 0f && bar.height > 0f;
        }

        public bool ManagementExpanded => _management != null && _management.Expanded;
        public MapModule ActiveModule => _management != null && _management.IsOpen ? _management.Module : MapModule.None;
        public int ModuleIndex => _moduleIndex;
        public string ShownCity => _shownCity;
        public MapOperationStatus StripStatus => _stripStatus;

        /// <summary>
        /// The bottom tab that owns what the map shows now.
        /// </summary>
        public AppTab CurrentTab => !ManagementOpen ? AppTab.WorldMap : ShopShown ? AppTab.Shop : AppNavigation.TabFor(_management.Module);

        bool ShopShown => _management.Module == MapModule.Fleet && _management.FleetIfMade != null && _management.FleetIfMade.ShopOpen;

        internal AppTabBar TabBar => _tabBar;

        /// <summary>The delivery result card over the map viewport.</summary>
        internal MapContractResultView Result => _result;

        /// <summary>Opens the result of a completed delivery (from the Contracts panel).</summary>
        internal bool ShowDeliveryResult(string deliveryId)
        {
            EnsureResult();
            if (_result == null || !_result.ShowDelivery(deliveryId))
                return false;
            PlaceResult();
            return true;
        }

        /// <summary>
        /// Screen y where the shell starts above the tab bar. Zero without a tab bar.
        /// </summary>
        internal float TabBarTop => _tabBar != null ? _layoutSafe.yMin : 0f;
        /// <summary>
        /// Puts a map name layer under the shell on the same parent. The shell moves itself last when it lays
        /// out, but a screen opened straight into a panel attaches the name layers after that, and a sea or
        /// country name would then draw over the panel. Called once, when a layer is attached.
        /// </summary>
        internal static void KeepUnderShell(Transform layer)
        {
            var parent = layer != null ? layer.parent : null;
            if (parent == null)
                return;

            for (var i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child == layer || child.GetComponent<MapCommandShell>() == null)
                    continue;
                if (layer.GetSiblingIndex() > i)
                    layer.SetSiblingIndex(i);
                return;
            }
        }

        public bool RegionChipOverlapsBrand()
        {
            if (_brandLead == null || _brandTail == null || _regionChip == null)
                return false;
            var brand = WorldAabb(_brandLead.rectTransform);
            brand.xMax = Mathf.Max(brand.xMax, WorldAabb(_brandTail.rectTransform).xMax);
            var chip = WorldAabb((RectTransform)_regionChip.transform);
            return chip.xMin < brand.xMax - 0.5f && chip.xMax > brand.xMin && chip.yMax > brand.yMin && chip.yMin < brand.yMax;
        }

        public bool StripActionEnabled => _summaryButton != null && _summaryButton.interactable;
        public string StripActionText =>
            _summaryAction != null && _summaryAction.enabled ? _summaryAction.text : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHook()
        {
            HoldPosedScreenForTests = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            var active = SceneManager.GetActiveScene();
            if (active.IsValid())
                Attach(active);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Attach(scene);
        }

        /// <summary>
        /// Returns the shell already attached to <paramref name="scene"/>, without creating one.
        /// </summary>
        public static MapCommandShell Find(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<MapCommandShell>(true);
                if (existing != null)
                    return existing;
            }

            return null;
        }

        public static MapCommandShell Attach(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            if (scene.path != AppNavigation.MapScenePath && scene.name != AppNavigation.MapSceneName)
                return null;

            var roots = scene.GetRootGameObjects();
            Canvas canvas = null;
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<MapCommandShell>(true);
                if (existing != null)
                    return existing;

                if (canvas == null)
                    canvas = roots[i].GetComponentInChildren<Canvas>(true);
            }

            if (canvas == null)
                return null;

            var safe = canvas.GetComponentInChildren<SafeAreaRect>(true);
            var parent = safe != null ? safe.transform as RectTransform : canvas.transform as RectTransform;
            if (parent == null)
                return null;

            var item = new GameObject("CommandShell", typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.SetActive(false);
            var view = item.AddComponent<MapCommandShell>();
            if (item.scene != scene)
                SceneManager.MoveGameObjectToScene(item, scene);
            item.transform.SetParent(parent, false);
            if (Application.isPlaying)
                view.UseTabBar(AppTabBar.Attach(canvas.transform as RectTransform));
            item.SetActive(true);
            view.Apply(Screen.width, Screen.height, Screen.safeArea);
            return view;
        }

        /// <summary>
        /// Adds the shared tab bar under <paramref name="canvasRoot"/> and lays the shell out above it.
        /// Play attaches it automatically; Edit Mode tests call this explicitly.
        /// </summary>
        internal AppTabBar AttachTabBar(RectTransform canvasRoot)
        {
            UseTabBar(AppTabBar.Attach(canvasRoot));
            Relayout();
            return _tabBar;
        }

        void UseTabBar(AppTabBar bar)
        {
            _tabBar = bar;
            if (_tabBar == null)
                return;

            if (_tabSource == null)
                _tabSource = () => CurrentTab;
            _tabBar.SetActiveSource(_tabSource);
        }

        /// <summary>
        /// Takes the panel a bottom tab asked for. <see cref="MapModule.None"/> closes an open panel.
        /// </summary>
        public void TakeNavigationRequest()
        {
            if (!AppNavigation.TryTakeMapRequest(out var module))
                return;
            var shop = AppNavigation.TryTakeShopRequest();

            if (module == MapModule.None)
            {
                if (ManagementOpen)
                    CloseContext();
                // The region selector in another screen's top bar lands here with the menu open.
                if (AppNavigation.TryTakeRegionMenuRequest() && !RegionMenuOpen)
                    ToggleRegionMenu();
                return;
            }

            // Same path as a rail tap, so a coming-soon panel closes before the management panel opens.
            ShowModule(MapModuleIds.RailIndex(module));

            // The Contracts and Fleet tabs are full screens on a landscape phone: the expanded panel
            // shows the list and the selected item side by side. The other tabs keep the compact panel.
            if (ManagementOpen)
                SetManagementExpanded(module == MapModule.Jobs || module == MapModule.Fleet);

            // Fleet and the Shop share a panel: the tab says which of its two pages is shown.
            var fleet = ManagementOpen && module == MapModule.Fleet ? _management.Fleet : null;
            if (fleet == null || fleet.ShopOpen == shop)
                return;
            if (shop)
                fleet.OpenShop(MapFleetView.PacksPart);
            else
                fleet.OpenFleet();
        }

        void Awake()
        {
            BuildIfNeeded();
        }

        void OnEnable()
        {
            BuildIfNeeded();
            if (!Application.isPlaying)
                return;

            BindScene();
            Subscribe();
            HookButtons();
            // The map stays loaded behind Company and the Facility and hears no read while it is switched off:
            // coming back, the top bar shows the company as it is now, the way a newly opened screen does.
            if (_hud != null)
                _hud.ForgetCounts();
            PresentEconomy();
            Apply(Screen.width, Screen.height, Screen.safeArea);
            TakeNavigationRequest();
        }

        void OnDisable()
        {
            if (_markers != null)
                _markers.SelectionChanged -= OnSelectionChanged;

            if (_listening)
            {
                if (_close != null)
                    _close.onClick.RemoveListener(CloseCard);
                if (_summaryButton != null)
                    _summaryButton.onClick.RemoveListener(OpenJobsFromStrip);
                for (var i = 0; i < _moduleButtons.Length; i++)
                {
                    if (_moduleButtons[i] != null)
                        _moduleButtons[i].onClick.RemoveAllListeners();
                }

                _listening = false;
            }

            Unsubscribe();
        }

        void OnDestroy()
        {
            if (_railPinned)
            {
                Canvas.willRenderCanvases -= PinRailOnCanvas;
                _railPinned = false;
            }

            ReleaseBindings();
        }

        void Update()
        {
            if (Application.isPlaying)
            {
                TickRegionToast(Time.unscaledDeltaTime);
                // The top bar's economy has no other retry: a sign-in read that failed is asked again here (throttled).
                MapCompanyEconomyRead.TryRefresh();
            }

            if (!_menuAnimating || !Application.isPlaying || _regionMenu == null)
                return;

            _menuTime += Time.unscaledDeltaTime;
            ApplyMenuMotion(MenuAmount());
            if (_menuTime < MenuMotionSeconds)
                return;

            _menuAnimating = false;
            ApplyMenuMotion(_menuOpen ? 1f : 0f);
            if (!_menuOpen)
                _regionMenu.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            var width = Screen.width;
            var height = Screen.height;
            var safe = Screen.safeArea;
            if (!HoldPosedScreenForTests && (width != _width || height != _height || safe != _safe))
            {
                Apply(width, height, safe);
                return;
            }

            PresentStrip(MapOperationStrip.Current);
            if (_transport != null)
                _transport.SetVisible(!ManagementOpen && MapTransportMenu.HasChoice);
        }

        public void ShowMapContext()
        {
            HideManagement();
            _state = PanelState.Module;
            _moduleIndex = -1;
            Relayout();
        }

        public void ShowModule(int index)
        {
            if (index < 0 || index >= _moduleButtons.Length)
                return;

            if (MapModuleIds.TryFromRail(index, out var module))
            {
                HideSoon();
                _soonRestoreOpen = false;
                OpenManagement(module);
                return;
            }

            if (MapModuleIds.IsTransport(index))
                return;

            CloseSoon();
            HideManagement();
            _state = PanelState.Module;
            _moduleIndex = index;
            Relayout();
        }

        public void OpenManagement(MapModule module)
        {
            if (module == MapModule.None)
            {
                CloseContext();
                return;
            }

            // The old commodity market screen was removed (9 December); its slot opens nothing.
            if (MapModuleIds.IsRetired(module))
                return;

            ForgetJobReturn();
            EnsureManagement();
            _state = PanelState.Module;
            _moduleIndex = MapModuleIds.RailIndex(module);
            _management.Show(module);
            WithoutReframe(Relayout);
        }

        /// <summary>The city panel's "in the … pack" row: the Shop, with that pack's window open.</summary>
        public void OpenPack(string packId)
        {
            OpenManagement(MapModule.Fleet);
            SetManagementExpanded(true);
            if (_management == null || _management.Fleet == null)
                return;
            _management.Fleet.OpenShop(MapFleetView.PacksPart);
            _management.Fleet.OpenPack(packId);
        }

        /// <summary>The city panel's Gold price with too little Gold in the wallet: the Shop at its Gold.</summary>
        public void OpenGold()
        {
            OpenManagement(MapModule.Fleet);
            SetManagementExpanded(true);
            if (_management != null && _management.Fleet != null)
                _management.Fleet.OpenShop(MapFleetView.GoldPart);
        }

        public void OpenJobsFromStrip()
        {
            if (!MapOperationStrip.Current.CanOpenJobs)
                return;

            // The chip speaks of the trucks on the road: the screen opens on one of them.
            OpenJobs(MapJobCategory.Active);
        }

        public void RefreshStrip()
        {
            PresentStrip(MapOperationStrip.Current);
        }

        public bool TryFocusFleetLocation()
        {
            return _management != null && _management.FleetIfMade != null && _management.FleetIfMade.TryFocusSelected();
        }

        public bool TryFocusJobOrigin()
        {
            return _management != null && _management.JobsIfMade != null && _management.JobsIfMade.TryFocusOrigin();
        }

        public bool TryFocusJobDestination()
        {
            return _management != null && _management.JobsIfMade != null && _management.JobsIfMade.TryFocusDestination();
        }

        public bool TryFocusWarehouseCity()
        {
            return _management != null && _management.WarehousesIfMade != null && _management.WarehousesIfMade.TryFocusCity();
        }

        public bool TryFocusWarehouseGps()
        {
            return _management != null && _management.WarehousesIfMade != null && _management.WarehousesIfMade.TryFocusGps();
        }

        public bool TryFocusRoadOrigin()
        {
            return _management != null && _management.RoadIfMade != null && _management.RoadIfMade.TryFocusOrigin();
        }

        public bool TryFocusRoadDestination()
        {
            return _management != null && _management.RoadIfMade != null && _management.RoadIfMade.TryFocusDestination();
        }

        public void SetManagementExpanded(bool expanded)
        {
            if (!ManagementOpen)
                return;

            _management.SetExpanded(expanded);
            PlaceManagement();
            PaintRows();
        }

        public void CloseContext()
        {
            ForgetJobReturn();
            HideSoon();
            HideManagement();
            _state = PanelState.Closed;
            _moduleIndex = -1;
            _soonRestoreOpen = false;
            WithoutReframe(Relayout);
        }

        /// <summary>The card's own close button: a city's ring goes with its card (31 Dec: it stayed on the map).</summary>
        internal void CloseCard()
        {
            CloseContext();
            if (_markers != null && !MapHeadquartersPanel.AnyOpen)
                WithoutReframe(_markers.ClearSelection);
        }

        public void OpenSoon(int railIndex)
        {
            _ = railIndex;
        }

        public void CloseSoon()
        {
            if (!SoonOpen)
                return;

            HideSoon();
            if (_soonRestoreOpen && _soonRestoreModule != MapModule.None)
            {
                OpenManagement(_soonRestoreModule);
                SetManagementExpanded(_soonRestoreExpanded);
            }
            else
            {
                _moduleIndex = _soonRestoreIndex;
                PaintRows();
                Relayout();
            }

            _soonRestoreOpen = false;
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            if (this == null || _applying)
                return;

            _applying = true;
            try
            {
                BuildIfNeeded();
                HookButtons();
                _layoutSafe = LayoutSafe(screenWidth, screenHeight, safeArea, out _rootLift);
                _metrics = MapCommandLayout.Evaluate(screenWidth, screenHeight, _layoutSafe, WantsContextPanel());
                if (!_metrics.ContextOpen && !ManagementOpen && !SoonOpen && _state != PanelState.Closed)
                    _state = PanelState.Closed;

                _width = screenWidth < 1f ? 0 : Mathf.RoundToInt(screenWidth);
                _height = screenHeight < 1f ? 0 : Mathf.RoundToInt(screenHeight);
                _safe = safeArea;
                _contextFrame = ContextFrame(screenWidth, screenHeight, safeArea);
                ShowRailRows(true);
                Place(_metrics, screenWidth, screenHeight, _layoutSafe);
                transform.SetAsLastSibling();
                // An open Settings panel, popup or guide on the same parent stays above the shell.
                AppTabBar.RaiseOpenOverlays(transform.parent);
                Present();
                PlaceManagement();
                PlaceSoon();
                PlaceResult();
                MapTruckCard.MapArea = _metrics.Viewport;
                PlaceDecision(screenWidth, screenHeight);
                PinRailScroll();
                if (Application.isPlaying && _rig != null && !_suspendReframe)
                {
                    FollowCity(screenWidth, screenHeight);
                    _rig.ReframeForChrome();
                }
            }
            finally
            {
                _applying = false;
            }
        }

        string _shownCity;
        string _followedCity;
        Rect _followedWindow;

        /// <summary>
        /// Visual identity step 6: while a city's panel is open the camera keeps that city in the part of the map
        /// the panel leaves free. It only slides (never zooms out), and slides back when the panel closes unless
        /// the player moved the map themselves.
        /// </summary>
        void FollowCity(float screenWidth, float screenHeight)
        {
            var follow = _state == PanelState.City && _metrics.ContextOpen && !ManagementOpen
                && !string.IsNullOrEmpty(_shownCity) && MapCities.TryGet(_shownCity, out _);
            if (!follow)
            {
                if (_followedCity != null)
                {
                    _followedCity = null;
                    _rig.ReleaseCity();
                }

                return;
            }

            var window = CityWindow(_metrics.Viewport, _contextFrame, screenWidth, screenHeight, _tabBar != null && _tabBar.TryMetrics(screenWidth, screenHeight, out var bar) ? bar.Bar : default);
            if (_followedCity == _shownCity && window == _followedWindow)
                return;

            MapCities.TryGet(_shownCity, out var city);
            _followedCity = _shownCity;
            _followedWindow = window;
            _rig.KeepCityInView(MapProjection.Project(city.Latitude, city.Longitude), window);
        }

        /// <summary>
        /// Where a selected city's dot may sit, in screen pixels: the map beside the open panel, with room for
        /// its rings and its name (above it) and clear of the top chips and of the tab bar.
        /// </summary>
        internal const float CityNameRoomPoints = 30f;

        internal static Rect CityWindow(Rect viewport, Rect panel, float screenWidth, float screenHeight, Rect tabBar)
        {
            var point = UiScale.Screen(screenHeight);
            // Beside the panel the city's name needs room too (it sits above the dot, centred on it).
            var side = (CityNameRoomPoints + UiMetrics.Edge) * point;
            var top = (MapCityMarks.OuterRingPoints * 0.5f + MapMarkerLayer.SelectedName.Line + UiMetrics.Edge) * point;
            var right = panel.width > 0f ? Mathf.Min(viewport.xMax, panel.xMin) : viewport.xMax;
            var bottom = viewport.yMin;
            if (tabBar.width > 0f && tabBar.height > 0f)
                bottom = Mathf.Max(bottom, tabBar.yMax);
            var window = Rect.MinMaxRect(viewport.xMin + side, bottom + side, right - side, viewport.yMax - top);
            if (window.width < 1f || window.height < 1f)
                return viewport;
            return window;
        }

        /// <summary>
        /// The glass panel's frame in screen pixels (visual identity step 5). The layout gives it the band above the
        /// tab bar. When the tab bar has room beside the panel, the bar centres itself in the map that is left and
        /// the panel goes down to 8 pt above the screen's lower edge (or to the safe area's edge where that is
        /// higher); when it has not, the bar stays in the middle and the panel stays above it.
        /// </summary>
        Rect ContextFrame(float screenWidth, float screenHeight, Rect safeArea)
        {
            var frame = _metrics.Context;
            if (_tabBar == null)
                return frame;

            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight))
                : safeArea;
            var open = _metrics.ContextOpen && _state != PanelState.Closed;
            var inset = open ? Mathf.Max(0f, safe.xMax - frame.xMin) : 0f;
            var barWidth = AppTabBarLayout.Evaluate(screenWidth, screenHeight, safe).Bar.width;
            var beside = open && AppTabBarLayout.FitsBeside(screenHeight, safe, barWidth, inset);
            _tabBar.SetRightInset(beside ? inset : 0f);
            if (!beside)
                return frame;

            var bottom = Mathf.Max(safe.yMin, UiMetrics.Edge * UiScale.Screen(screenHeight));
            return Rect.MinMaxRect(frame.xMin, Mathf.Min(bottom, frame.yMin), frame.xMax, frame.yMax);
        }

        /// <summary>The glass panel's frame of the last layout, in screen pixels (tests read it).</summary>
        internal Rect ContextFrameForTests => _contextFrame;

        /// <summary>
        /// With a tab bar, the shell lays out on the safe rect above the bar and its root is lifted
        /// by the same amount, so every frame placed against that rect lands above the bar.
        /// Without a tab bar the given safe area is used unchanged.
        /// </summary>
        Rect LayoutSafe(float screenWidth, float screenHeight, Rect safeArea, out float lift)
        {
            lift = 0f;
            if (_tabBar == null)
                return safeArea;

            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight))
                : safeArea;
            var above = AppTabBarLayout.Above(screenWidth, screenHeight, safe);
            lift = Mathf.Max(0f, above.yMin - safe.yMin);
            return above;
        }

        void Relayout()
        {
            if (_width > 0)
                Apply(_width, _height, _safe);
            else
                Present();
        }

        internal void ShowCity(string cityId)
        {
            _shownCity = cityId;
            if (ManagementOpen)
            {
                Present();
                return;
            }

            var known = !string.IsNullOrEmpty(cityId) && MapCities.TryGet(cityId, out _);
            if (known)
            {
                _state = PanelState.City;
                _moduleIndex = -1;
            }
            else if (_state == PanelState.City)
            {
                _state = PanelState.Closed;
            }

            Relayout();
        }

        void Present()
        {
            var open = _state != PanelState.Closed && _metrics.ContextOpen;
            if (_context != null)
                _context.gameObject.SetActive(open);

            var city = open && _state == PanelState.City;
            var known = city && !string.IsNullOrEmpty(_shownCity) && MapCities.TryGet(_shownCity, out _);
            string localized = null;
            var named = known && _markers != null && _markers.TryGetLocalizedName(_shownCity, out localized) && !string.IsNullOrEmpty(localized);
            if (known && !named && MapCities.TryGet(_shownCity, out var shownCity))
            {
                // The marker's name binds in play mode and may still be loading (and never binds in Edit mode): the
                // city's own name in the current language, as the city panel's job cards write it.
                localized = MapCities.Name(shownCity, LocaleService.CurrentCode);
                named = !string.IsNullOrEmpty(localized);
            }

            if (_section != null)
            {
                // A city's header is one line, the name with its badges: no small "City" label above it.
                _section.enabled = open && !city;
                if (open)
                    _section.text = city ? _cityHeading : (_moduleIndex < 0 ? _mapTitle : ModuleName(_moduleIndex));
            }

            if (_prompt != null)
            {
                _prompt.enabled = open && !city;
                if (_prompt.enabled)
                    _prompt.text = _moduleIndex < 0 ? _selectPrompt : _unavailable;
            }

            if (_cityName != null)
            {
                _cityName.enabled = city && named;
                _cityNameFull = city && named ? localized : string.Empty;
                FitCityName();
            }

            if (_cityPanel != null)
            {
                if (known)
                {
                    // One panel-open cue when a city's panel opens; repaints stay quiet.
                    if (_cityPanel.Present(_shownCity) && Application.isPlaying)
                        UiSoundPlayer.Play(this, UiSoundCue.PanelOpen);
                    LayoutCityPanel();
                }
                else
                {
                    _cityPanel.Hide();
                }
            }

            PaintRows();
            PresentStrip(MapOperationStrip.Current);
        }

        /// <summary>The city panel under the city name (İ4).</summary>
        internal MapCityPanel CityPanel => _cityPanel;

        /// <summary>The city name label of the context panel (tests check it fits).</summary>
        internal Text CityNameLabel => _cityName;

        /// <summary>A city panel offer opens its job card in the Contracts panel.</summary>
        /// <summary>
        /// A job tapped in the city panel (owner feedback fb8 1): the big job screen opens at once on that job (route,
        /// truck &amp; driver, depart), with no compact step and no camera move; closing or going back from it returns to
        /// the city panel with the map as it was.
        /// </summary>
        internal void OpenCityOffer(string contractId)
        {
            if (string.IsNullOrEmpty(contractId))
                return;
            var city = _state == PanelState.City ? _shownCity : null;
            OpenManagement(MapModule.Jobs);
            if (_management == null || _management.Jobs == null)
                return;
            if (_management.Jobs.Category != MapJobCategory.Available)
                _management.Jobs.SetCategory(MapJobCategory.Available);
            SetManagementExpanded(true);
            _management.Jobs.Select(contractId);
            _jobReturn = string.IsNullOrEmpty(city) ? JobReturn.None : JobReturn.City;
            _jobReturnCity = city;
        }

        /// <summary>
        /// A job row tapped in the compact Contracts panel (fb8 1): the panel opens big on that job, and back or close
        /// from it returns to the compact list. Nothing moves the camera.
        /// </summary>
        internal void ExpandForJob()
        {
            if (!ManagementOpen || _management.Expanded)
                return;
            SetManagementExpanded(true);
            _jobReturn = JobReturn.CompactList;
            _jobReturnCity = null;
        }

        /// <summary>Where back or close on the big job screen goes (tests read it).</summary>
        internal JobReturn PendingJobReturn => _jobReturn;

        /// <summary>
        /// Back or close on the big job screen opened by one tap: returns to the city panel or the compact list it was
        /// opened from, without moving the camera. False (nothing done) when the screen was not opened that way, or the
        /// player has since folded it.
        /// </summary>
        internal bool ReturnFromJob()
        {
            var target = _jobReturn;
            var city = _jobReturnCity;
            ForgetJobReturn();
            if (target == JobReturn.None || !ManagementOpen || !_management.Expanded || _management.Module != MapModule.Jobs)
                return false;

            if (target == JobReturn.CompactList)
            {
                _management.Jobs.ShowList();
                SetManagementExpanded(false);
                return true;
            }

            WithoutReframe(() =>
            {
                CloseContext();
                ShowCity(city);
            });
            return true;
        }

        /// <summary>The management panel's close button: back to where a one-tap job came from, else closed.</summary>
        internal void CloseManagementPanel()
        {
            if (!ReturnFromJob())
                CloseContext();
        }

        internal void ForgetJobReturn()
        {
            _jobReturn = JobReturn.None;
            _jobReturnCity = null;
        }

        void LayoutCityPanel()
        {
            if (_cityPanel == null || _cityFont <= 0)
                return;
            // The badges start after the city name, on the header's one line.
            var unit = _cityTouch / UiMetrics.MinTouch;
            var pad = UiMetrics.PanelPad * unit;
            var name = _cityName != null && _cityName.enabled ? MapTextFit.Width(_cityName, _cityName.text) : 0f;
            _cityPanel.SetBadgeStart(pad + (name > 0f ? name + MapCityPanel.BadgeGapPoints * unit : 0f));
            _cityPanel.Layout(_cityTop, pad, pad, _cityFont, _cityFont, _cityTouch);
        }

        string ModuleName(int index)
        {
            if (index < 0 || index >= _moduleNames.Length || string.IsNullOrEmpty(_moduleNames[index]))
                return string.Empty;

            return _moduleNames[index];
        }

        readonly MapStripRouteLine _route = new MapStripRouteLine();

        void PresentStrip(MapOperationSnapshot snapshot)
        {
            if (this == null)
                return;

            _stripStatus = snapshot.Status;
            var jobs = snapshot.CanOpenJobs;
            var copy = StripCopy(snapshot);
            if (_summaryText == null)
                return;
            // Visual identity step 6 (owner, 17 December): no strip anywhere while operations are unconfigured,
            // in the editor and development builds too. The strip speaks when there is something to say: a
            // delivery on the road, a read in flight, or the plain warning when the read really failed.
            _stripShown = snapshot.Status != MapOperationStatus.Unconfigured;
            ShowStatusChip();
            var worded = _summaryAction == null || !jobs || _summaryAction.text == (_stripJobs ?? string.Empty);
            if (copy == _presentedStrip && jobs == _presentedJobs && worded)
            {
                if (_summaryButton != null)
                    _summaryButton.interactable = jobs;
                return;
            }

            _presentedStrip = copy;
            _presentedJobs = jobs;
            if (_summaryText != null)
                _summaryText.text = copy;
            if (_summaryButton != null)
                _summaryButton.interactable = jobs;
            if (_summaryAction != null)
            {
                _summaryAction.enabled = jobs;
                if (jobs)
                    _summaryAction.text = string.IsNullOrEmpty(_stripJobs) ? string.Empty : _stripJobs;
            }

            if (_summaryPip != null)
                _summaryPip.color = StripPip(snapshot.Status);

            LayoutStripCopy();
        }

        void LayoutStripCopy()
        {
            if (_width > 0 && _height > 0)
                PlaceStatus(_metrics, _layoutSafe, MapHudLayout.CanvasScale(_width, _height));
        }

        /// <summary>The screen y of the status chip's top edge as placed; the open region menu ends above it.</summary>
        float StatusTop(MapCommandLayout.Metrics metrics, Rect safe, float scale)
        {
            if (_summary == null || _summary.sizeDelta.y < 0.01f)
                return metrics.Summary.yMax;
            return safe.yMin + (_summary.anchoredPosition.y + _summary.sizeDelta.y) * scale;
        }

        Rect _statusChip;

        /// <summary>
        /// The status chip's screen rectangle while it shows (map names keep off it: visual identity step 6).
        /// False when it is hidden or the shell was laid out for another screen size. No allocation.
        /// </summary>
        internal bool TryStatusScreenRect(int width, int height, out Rect chip)
        {
            chip = _statusChip;
            return _summary != null && _summary.gameObject.activeInHierarchy && width == _width && height == _height
                && chip.width > 0f && chip.height > 0f;
        }

        /// <summary>One of the cards above the tab bar (a decision, a moment, a waiting reward) lies on the chip's place.</summary>
        bool UnderACard()
        {
            if (_statusChip.width <= 0f)
                return false;
            var scene = gameObject.scene;
            return (MapRoadDecisionStrip.TryCovered(scene, _width, _height, out var card) && card.Overlaps(_statusChip))
                || (MapRoadMomentStrip.TryCovered(scene, _width, _height, out card) && card.Overlaps(_statusChip))
                || (MapArrivalStrip.TryCovered(scene, _width, _height, out card) && card.Overlaps(_statusChip));
        }

        /// <summary>The status chip shows while there is something to say, no panel covers the map and no card lies on it.</summary>
        void ShowStatusChip()
        {
            if (_summary == null)
                return;

            var show = _stripShown && !ManagementOpen && !FirstRunCurtain.Up && !MapFirstJobGuide.AnyOpen && !RewardGuide.AnyOpen && !UnderACard();
            if (_summary.gameObject.activeSelf != show)
                _summary.gameObject.SetActive(show);
        }

        /// <summary>
        /// The operations status as a small glass chip (visual identity, 16 Dec): a status dot, the line and,
        /// when it opens the jobs, that word in cyan. It floats over the map's lower left, beside the transport
        /// control and on its baseline, as wide as its text.
        /// </summary>
        void PlaceStatus(MapCommandLayout.Metrics metrics, Rect safe, float scale)
        {
            if (_summary == null || _summaryText == null)
                return;

            ShowStatusChip();
            scale = Mathf.Max(0.0001f, scale);
            var point = UiScale.Screen(metrics.Header.yMax);
            var unit = point / scale;
            UiTopChips.Style(_summaryText, UiType.Badge, unit);
            if (_summaryAction != null)
            {
                UiTopChips.Style(_summaryAction, UiType.Badge, unit);
                _summaryAction.color = MapHudPalette.Cyan;
                _summaryAction.font = UiFonts.SemiBold;
            }

            var pad = UiMetrics.TopChipPad * unit;
            var gap = UiMetrics.TopChipGap * unit;
            var dot = UiMetrics.StatusDot * unit;
            var action = _presentedJobs && _summaryAction != null && !string.IsNullOrEmpty(_summaryAction.text)
                ? _summaryAction.preferredWidth + gap * 2f
                : 0f;
            var width = pad + dot + gap + Mathf.Max(1f, _summaryText.preferredWidth) + action + pad;

            var x = metrics.Viewport.xMin + UiMetrics.Edge * point;
            var y = metrics.Viewport.yMin + UiMetrics.TopChipGap * point;
            if (_transport != null && _transport.TryScreenRects(safe, scale, out var button, out _))
            {
                x = button.xMax + UiMetrics.TopChipGap * point;
                y = button.yMin;
            }

            var room = Mathf.Max(UiMetrics.MinTouch * point, metrics.Viewport.xMax - UiMetrics.Edge * point - x);
            var chip = new Rect(x, y, Mathf.Min(width * scale, room), UiMetrics.StatusHeight * point);
            _statusChip = chip;
            PlaceRect(_summary, chip, safe, scale);
            UiGlass.Refit(_summary.Find(UiTopChips.GlassName), UiMetrics.RadiusStatus, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, unit);
            // The chip is 26 pt; while it opens the jobs it takes touches up to 44 pt.
            var hit = _summary.GetComponent<Image>();
            if (hit != null)
                hit.raycastPadding = new Vector4(0f, 0f, 0f, -(UiMetrics.MinTouch - UiMetrics.StatusHeight) * unit);

            PlaceMark(_summary, "Pip", pad, dot, 0f);
            if (_summaryPip != null)
                _summaryPip.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, dot * 0.5f);
            _summaryText.alignment = TextAnchor.MiddleLeft;
            _summaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _summaryText.verticalOverflow = VerticalWrapMode.Truncate;
            InsetText(_summaryText, pad + dot + gap, 0f, 0f, pad + action);
            if (_summaryAction != null)
                InsetText(_summaryAction, 0f, 0f, 0f, pad);
        }

        string StripCopy(MapOperationSnapshot snapshot)
        {
            switch (snapshot.Status)
            {
                case MapOperationStatus.Loading:
                    return FirstNonEmpty(_stripLoading, OpsContent.Table, OpsContent.StripLoading);
                case MapOperationStatus.Error:
                    return FirstNonEmpty(_stripError, OpsContent.Table, OpsContent.StripError);
                case MapOperationStatus.Idle:
                    return FirstNonEmpty(_stripIdle, OpsContent.Table, OpsContent.StripIdle);
                case MapOperationStatus.SingleActive:
                    if (!string.IsNullOrEmpty(snapshot.Origin) && !string.IsNullOrEmpty(snapshot.Destination))
                        return _route.Get(snapshot.Origin, snapshot.Destination, snapshot.ExpectedArrival);

                    return FirstNonEmpty(_stripSingle, OpsContent.Table, OpsContent.StripSingle);
                case MapOperationStatus.MultipleActive:
                    // A number only from the backend's own list, never from a fixture.
                    var counted = snapshot.Verified ? StripCount(snapshot.ActiveCount, MapDeliveryClaim.Count) : string.Empty;
                    return counted.Length > 0 ? counted : FirstNonEmpty(_stripMultiple, OpsContent.Table, OpsContent.StripMultiple);
                default:
                    return string.Empty;
            }
        }

        int _countOf = -1;
        int _countWaiting = -1;
        string _countLocale = string.Empty;
        string _countText = string.Empty;

        /// <summary>
        /// How many trucks are on the road; once every one has arrived, how many rewards wait. Empty while the count or
        /// the words are not known. Asked every frame: the line is made again only when a number or the language changed.
        /// </summary>
        string StripCount(int listed, int waiting)
        {
            if (listed <= 0)
                return string.Empty;
            var locale = LocaleService.CurrentCode;
            if (listed == _countOf && waiting == _countWaiting && locale == _countLocale && _countText.Length > 0)
                return _countText;
            var moving = Mathf.Max(0, listed - waiting);
            var line = LoadedLine(OpsContent.Table, moving > 0 ? OpsContent.StripTrucks : OpsContent.ClaimWaiting);
            if (line.Length == 0)
                return string.Empty;
            var culture = LocaleService.CurrentCulture;
            _countOf = listed;
            _countWaiting = waiting;
            _countLocale = locale;
            _countText = MapDispatchCopy.Format(line, (moving > 0 ? moving : waiting).ToString(culture), culture);
            return _countText;
        }

        static string FirstNonEmpty(string preferred, string table, string key)
        {
            if (!string.IsNullOrEmpty(preferred))
                return preferred;

            return LoadedLine(table, key);
        }

        internal static string LoadedLine(string table, string key)
        {
            if (!LocaleService.IsReady)
                return string.Empty;

            var database = LocalizationSettings.StringDatabase;
            var locale = LocalizationSettings.SelectedLocale;
            if (database == null || locale == null)
                return string.Empty;

            var handle = database.GetTableAsync(table, locale);
            if (!handle.IsDone)
                return string.Empty;

            var collection = handle.Result as StringTable;
            var entry = collection != null ? collection.GetEntry(key) : null;
            if (entry == null)
                return string.Empty;

            var text = entry.GetLocalizedString();
            return string.IsNullOrWhiteSpace(text) ? string.Empty : text;
        }

        /// <summary>The status dot: cyan while deliveries are on the road, warning pink for an error or no connection, quiet otherwise.</summary>
        static Color StripPip(MapOperationStatus status)
        {
            switch (status)
            {
                case MapOperationStatus.Loading:
                case MapOperationStatus.Idle:
                    return MapHudPalette.InkMuted;
                case MapOperationStatus.SingleActive:
                case MapOperationStatus.MultipleActive:
                    return MapHudPalette.Cyan;
                default:
                    return MapHudPalette.Warn;
            }
        }

        void Place(MapCommandLayout.Metrics metrics, float screenWidth, float screenHeight, Rect safeArea)
        {
            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, screenWidth, screenHeight)
                : safeArea;
            var scale = MapHudLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;

            StretchRoot();
            if (_rect != null && _rootLift > 0f)
                _rect.offsetMin = new Vector2(0f, _rootLift / scale);
            var rightBleed = Mathf.Max(0f, screenWidth - safe.xMax);
            var bandBottom = metrics.Summary.yMax;
            var bandHeight = Mathf.Max(0f, metrics.Header.yMin - bandBottom);
            // No rail on the left any more: the map shows through the left safe-area bleed too.
            PlaceBleed(_leftBleed, new Rect(0f, bandBottom, 0f, bandHeight), safe, scale);
            // The right-hand panel floats inside the safe area now, so the map shows through the right bleed too.
            PlaceBleed(_rightBleed, new Rect(screenWidth - rightBleed, bandBottom, 0f, bandHeight), safe, scale);
            PlaceRect(_header, metrics.Header, safe, scale);
            PlaceRect(_rail, metrics.Rail, safe, scale);
            // The left rail was replaced by the transport control; the map uses the full width.
            if (_rail != null && _rail.gameObject.activeSelf)
                _rail.gameObject.SetActive(false);
            PlaceRect(_context, metrics.ContextOpen ? _contextFrame : metrics.Context, safe, scale);
            UiGlass.Refit(_contextGlass, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, HeaderUnit());
            var leftPad = Mathf.Max(0f, safe.xMin) / scale;
            var rightPad = Mathf.Max(0f, screenWidth - safe.xMax) / scale;
            PlaceClose(metrics, rightPad, scale);
            var topPad = Mathf.Max(0f, screenHeight - safe.yMax) / scale;
            var bottomPad = Mathf.Max(0f, safe.yMin) / scale;
            PlaceCopy(metrics, leftPad, rightPad, topPad, bottomPad, scale);

            SetFont(_summaryText, metrics.CanvasFont);
            // The glass panel's header is in the type scale: the small label, the city name, the prompt.
            var unit = HeaderUnit();
            SetFont(_section, UiType.Label.FontSize(unit));
            SetFont(_prompt, UiType.Secondary.FontSize(unit));
            _cityTitleSize = UiType.CityName.FontSize(unit);
            _cityTitleMin = Mathf.Max(1, Mathf.RoundToInt(16f * unit));
            SetFont(_cityName, _cityTitleSize);
            FitCityName();
            // The city panel's badges start where the fitted name ends.
            LayoutCityPanel();
            var fleet = Management != null ? Management.FleetIfMade : null;
            var texts = GetComponentsInChildren<Text>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                var text = texts[i];
                if (text == _cityName || text == _summaryText || text == _prompt || text == _section)
                    continue;
                // Settings and the dialogs it opens size their own text (AppSettingsPanel.Fit), and so do the strips and
                // small cards over the map: this runs again whenever the phone turns, and they are not built again then.
                if (OnRootOverlay(text))
                    continue;
                // The city panel sizes its own text from the type scale.
                if (_cityPanel != null && text.transform.IsChildOf(_cityPanel.transform))
                    continue;
                // So does the Fleet screen, which is not built again while nothing on it changed.
                if (fleet != null && text.transform.IsChildOf(fleet.transform))
                    continue;
                if (text == _brandLead || text == _brandTail)
                    SetFont(text, metrics.CanvasTitle);
                else if (_hud != null && _hud.Owns(text))
                    continue;
                else if (IsRailStatus(text))
                    SetFont(text, RailSoonCanvas(metrics, scale, text.rectTransform.rect.width));
                else if (IsRailLabel(text))
                    SetFont(text, RailLabelCanvas(metrics, scale));
                else if (IsRegionMenuText(text))
                    SetFont(text, MapCommandLayout.MenuCanvasSize(screenWidth, screenHeight, scale));
                else
                    SetFont(text, metrics.CanvasFont);
            }

            // The transport control and the status chip first: the region menu stops above the chip.
            PlaceTransport(metrics, screenWidth, screenHeight, safe, scale);
            PlaceStatus(metrics, safe, scale);
            var brandEnd = PlaceBrand(leftPad, topPad, metrics.CanvasTitle);
            PlaceRegion(metrics, brandEnd, topPad, scale, safe);
            PlaceHud();
        }

        void PlaceTransport(MapCommandLayout.Metrics metrics, float screenWidth, float screenHeight, Rect safe, float scale)
        {
            if (_transport == null)
                return;

            // Visual identity step 6 (owner, 17 December): no control while road is the only live mode; it comes
            // back, in glass, with the second mode.
            var shown = !ManagementOpen && MapTransportMenu.HasChoice;
            _transport.SetVisible(shown);
            if (!shown)
                return;

            // Sized in design points like the rest of the interface (and capped on a tablet), not by the old
            // pixel rule that made it a third larger on an iPad.
            var point = UiScale.Screen(screenHeight);
            var unit = point / Mathf.Max(0.0001f, scale);
            _transport.Layout(
                metrics.Viewport,
                safe,
                scale,
                UiMetrics.MinTouch * point,
                Mathf.Max(MapTopHud.MinReadableFont, UiType.CardTitleStrong.FontSize(unit)),
                UiMetrics.TopChipGap * point);
            _transport.DressGlass(unit);
        }

        void OpenRoadFromTransport()
        {
            ShowModule(MapModuleIds.RailIndex(MapModule.Road));
        }

        void BuildIfNeeded()
        {
            if (this == null)
                return;

            if (_built && ShellChromeIntact())
            {
                EnsureRegionUi();
                return;
            }

            if (_built && !ShellChromeIntact())
                _built = false;

            if (_built)
                return;

            _built = true;
            ReleaseBindings();
            _rect = (RectTransform)transform;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _leftBleed = EdgeFill("LeftBleed");
            _rightBleed = EdgeFill("RightBleed");
            // No bar behind the top chips: the header only holds them, and the map between them stays touchable.
            _header = Panel("CommandHeader", out var headerImage);
            headerImage.color = new Color(1f, 1f, 1f, 0f);
            headerImage.raycastTarget = false;
            EnsureManagement();
            _rail = Panel("ModuleRail", out var railImage);
            railImage.raycastTarget = false;
            _context = Panel("ContextPanel", out _contextImage);
            MapPanelCover.Mark(_context);
            // The status chip: its own image only takes the touch, the glass under it is what shows.
            _summary = Panel("SummaryBar", out var summaryImage);
            summaryImage.color = new Color(1f, 1f, 1f, 0f);
            var statusGlass = UiGlass.Chip(_summary, UiTopChips.GlassName, 1f, UiMetrics.RadiusStatus, out var statusFill);
            statusFill.raycastTarget = false;
            statusGlass.anchorMin = Vector2.zero;
            statusGlass.anchorMax = Vector2.one;
            statusGlass.offsetMin = Vector2.zero;
            statusGlass.offsetMax = Vector2.zero;
            var brandChip = new GameObject(UiTopChips.BrandChipName, typeof(RectTransform));
            brandChip.hideFlags = HideFlags.DontSave;
            brandChip.transform.SetParent(_header, false);
            _brandChip = (RectTransform)brandChip.transform;
            UiTopChips.Glass(_brandChip, true);
            _brandLead = Line(_header, "Brand", font, FontStyle.Bold, MapHudPalette.Text);
            _brandTail = Line(_header, "BrandCore", font, FontStyle.Bold, MapHudPalette.Accent);
            _brandLead.text = "Logisti";
            _brandTail.text = "Core";
            _brandLead.horizontalOverflow = HorizontalWrapMode.Overflow;
            _brandTail.horizontalOverflow = HorizontalWrapMode.Overflow;
            _hud = MapTopHud.Build(_header, font);
            _economyText = _hud.BalanceText;
            _progressText = _hud.ProgressText;
            PresentEconomy();
            BuildRegion(font);
            _transport = MapTransportMenu.Build(_rect, font, OpenRoadFromTransport);
            // The right-hand panel is floating glass: its own image only takes the touch, the glass under it shows.
            _contextImage.color = new Color(1f, 1f, 1f, 0f);
            _contextGlass = UiGlass.Panel(_context, UiTopChips.GlassName, 1f, out var contextFill);
            contextFill.raycastTarget = false;
            OverlayWidgets.Stretch(_contextGlass);
            Stroke(_rail);
            var section = Line(_context, "Section", UiFonts.Regular, FontStyle.Normal, UiType.Label.Color);
            section.horizontalOverflow = HorizontalWrapMode.Overflow;
            section.verticalOverflow = VerticalWrapMode.Overflow;
            _prompt = Line(_context, "Prompt", UiFonts.Regular, FontStyle.Normal, UiType.Secondary.Color);
            _cityName = Line(_context, "CityName", UiFonts.SemiBold, FontStyle.Normal, UiType.CityName.Color);
            _cityPanel = MapCityPanel.Create(_context, font, OpenCityOffer, () => OpenJobs(MapJobCategory.Available), OpenPack, OpenGold);
            _section = section;
            _close = ActionButton(_context, "Close", font, out var closeLabel);
            HideHomeLabel(closeLabel);
            // Material Symbols close icon, centred at 60% of the button.
            var closeMark = new GameObject("Mark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            closeMark.hideFlags = HideFlags.DontSave;
            closeMark.transform.SetParent(_close.transform, false);
            _closeMark = (RectTransform)closeMark.transform;
            var closeMarkImage = closeMark.GetComponent<Image>();
            closeMarkImage.sprite = UiIcons.Get(UiIcons.Close);
            closeMarkImage.color = MapHudPalette.Ink;
            closeMarkImage.preserveAspect = true;
            closeMarkImage.raycastTarget = false;
            var closeMarkRect = (RectTransform)closeMark.transform;
            closeMarkRect.anchorMin = new Vector2(0.2f, 0.2f);
            closeMarkRect.anchorMax = new Vector2(0.8f, 0.8f);
            closeMarkRect.offsetMin = Vector2.zero;
            closeMarkRect.offsetMax = Vector2.zero;
            _summaryText = Line(_summary, "Label", font, FontStyle.Normal, MapHudPalette.TextMuted);
            InsetText(_summaryText, 28f, 0f, 0f, 16f);
            _summaryAction = Line(_summary, "Action", font, FontStyle.Bold, MapHudPalette.Accent);
            _summaryAction.alignment = TextAnchor.MiddleRight;
            _summaryAction.enabled = false;
            InsetText(_summaryAction, 0f, 0f, 0f, 16f);
            Motif(_summary, "Pip", MapHudPalette.InkMuted, 6f);
            var pip = _summary.Find("Pip");
            _summaryPip = pip != null ? pip.GetComponent<Image>() : null;
            UiShapes.Round(_summaryPip, UiShapes.Fill(), 3f);
            _summaryButton = _summary.GetComponent<Button>() ?? _summary.gameObject.AddComponent<Button>();
            _summaryButton.targetGraphic = _summary.GetComponent<Image>();
            _summaryButton.interactable = false;
            var stripColors = _summaryButton.colors;
            stripColors.normalColor = Color.white;
            stripColors.highlightedColor = Color.white;
            stripColors.pressedColor = Color.white;
            stripColors.selectedColor = Color.white;
            stripColors.disabledColor = Color.white;
            stripColors.fadeDuration = 0f;
            _summaryButton.colors = stripColors;
            BuildRailScroll();
            _future = FutureRows(_railContent, font);
            TopBand(_section, 16f, 28f, 0f);
            TopBand(_prompt, 52f, 64f, 0f);
            TopBand(_cityName, 52f, 40f, 0f);
            // The close button is a 30 pt glass box in a 44 pt touch area: the button's own image only takes the touch.
            _close.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            _close.transition = Selectable.Transition.None;
            _closeBox = UiGlass.Plate(_close.transform, "Box", MapHudPalette.CardGlass, UiMetrics.RadiusIconButton, 1f, false);
            _closeLine = UiGlass.Outline(_closeBox.transform, MapHudPalette.Line, UiMetrics.RadiusIconButton, UiMetrics.LineWidth, 1f);
            _closeLine.fillCenter = false;
            _closeBox.transform.SetAsFirstSibling();
            UiPressFeel.Add(_close).Shrink(UiFeel.SoftPressScale);
            for (var i = 0; i < MapContent.RegionViews.Length; i++)
            {
                var slot = i;
                TrackQuiet(MapContent.Table, MapContent.RegionViews[i], value =>
                {
                    _regionNames[slot] = value;
                    PaintRegion();
                });
            }

            TrackQuiet(MapContent.Table, MapContent.LockedSoonShort, value =>
            {
                _regionSoonShort = value ?? string.Empty;
                PaintRegion();
            });
            TrackQuiet(MapContent.Table, MapContent.LockedOpensSoon, value =>
            {
                _regionOpensSoon = value ?? string.Empty;
                if (_regionToastText != null)
                    _regionToastText.text = _regionOpensSoon;
            });
            TrackQuiet(MapContent.Table, MapContent.ModeSoon, value =>
            {
                _regionSoon = value;
                PaintRegion();
                PaintRows();
                if (_transport != null)
                    _transport.SetSoonCopy(value);
            });
            TrackQuiet(MapContent.Table, MapContent.TransportTitle, value =>
            {
                if (_transport != null)
                    _transport.SetCaption(value);
                if (!_applying)
                    Relayout();
            });
            for (var i = 0; i < MapContent.TransportModes.Length; i++)
            {
                var slot = i;
                TrackQuiet(MapContent.Table, MapContent.TransportModes[i], value =>
                {
                    if (_transport != null)
                        _transport.SetModeCopy(slot, value);
                    if (!_applying)
                        Relayout();
                });
            }
            Subscribe();
            Track(MapContent.Table, MapContent.Title, null, value =>
            {
                _mapTitle = value;
                RefreshCopy();
            });
            Track(MapContent.Table, MapContent.InspectorCity, null, value =>
            {
                _cityHeading = value;
                RefreshCopy();
            });
            Track(MapContent.Table, MapContent.SelectCity, null, value =>
            {
                _selectPrompt = value;
                RefreshCopy();
            });
            Track(MapContent.Table, MapContent.ModuleUnavailable, null, value =>
            {
                _unavailable = value;
                RefreshCopy();
            });
            Track(MapContent.Table, MapContent.Close, closeLabel);
            TrackQuiet(OpsContent.Table, OpsContent.StripLoading, value =>
            {
                _stripLoading = value;
                PresentStrip(MapOperationStrip.Current);
            });
            TrackQuiet(OpsContent.Table, OpsContent.StripError, value =>
            {
                _stripError = value;
                PresentStrip(MapOperationStrip.Current);
            });
            TrackQuiet(OpsContent.Table, OpsContent.StripIdle, value =>
            {
                _stripIdle = value;
                PresentStrip(MapOperationStrip.Current);
            });
            TrackQuiet(OpsContent.Table, OpsContent.StripSingle, value =>
            {
                _stripSingle = value;
                PresentStrip(MapOperationStrip.Current);
            });
            TrackQuiet(OpsContent.Table, OpsContent.StripMultiple, value =>
            {
                _stripMultiple = value;
                PresentStrip(MapOperationStrip.Current);
            });
            TrackQuiet(OpsContent.Table, OpsContent.TitleJobs, value =>
            {
                _stripJobs = value;
                PresentStrip(MapOperationStrip.Current);
            });
            TrackQuiet(OpsContent.Table, OpsContent.HudLevel, _ => PresentEconomy());
            TrackQuiet(OpsContent.Table, OpsContent.HudXp, _ => PresentEconomy());
            TrackQuiet(OpsContent.Table, OpsContent.HudLevelShort, _ => PresentEconomy());
            TrackQuiet(OpsContent.Table, OpsContent.HudDemo, _ => PresentEconomy());
            TrackQuiet(OpsContent.Table, OpsContent.HudLoading, _ => PresentEconomy());
            TrackQuiet(OpsContent.Table, OpsContent.HudUnavailable, _ => PresentEconomy());
            TrackQuiet(OpsContent.Table, OpsContent.HudReputation, _ => PresentEconomy());
            TrackQuiet(OpsContent.Table, OpsContent.HudGold, _ => PresentEconomy());
            for (var i = 0; i < MapContent.FutureModes.Length; i++)
            {
                var slot = i;
                Track(MapContent.Table, MapContent.FutureModes[i], null, value =>
                {
                    _moduleNames[slot] = value;
                    RefreshCopy();
                });
                Track(MapContent.Table, MapContent.RailLabels[i + 1], FindText(_moduleButtons[i].transform, "Label"));
            }
        }

        void BindScene()
        {
            if (_markers != null)
                _markers.SelectionChanged -= OnSelectionChanged;

            _markers = null;
            _rig = null;
            var scene = gameObject.scene;
            if (!scene.IsValid())
                return;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (_markers == null)
                    _markers = roots[i].GetComponentInChildren<MapMarkerLayer>(true);
                if (_rig == null)
                    _rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
            }

            if (_markers != null)
                _markers.SelectionChanged += OnSelectionChanged;
        }

        void OnSelectionChanged()
        {
            // Ş9: while the headquarters screen is choosing, a city tap selects the city there, not the city panel.
            if (MapHeadquartersPanel.Choosing)
                return;
            ShowCity(_markers != null ? _markers.SelectedId : null);
        }

        void HookButtons()
        {
            if (_listening)
                return;

            if (_close != null)
                _close.onClick.AddListener(CloseCard);
            if (_summaryButton != null)
                _summaryButton.onClick.AddListener(OpenJobsFromStrip);
            for (var i = 0; i < _moduleButtons.Length; i++)
            {
                var slot = i;
                if (_moduleButtons[i] != null)
                    WireRailTap(_moduleButtons[i], slot);
            }

            _listening = true;
        }

        void Subscribe()
        {
            for (var i = 0; i < _bindings.Count; i++)
                _bindings[i].Subscribe();

            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            LocalizationSettings.SelectedLocaleChanged += OnLocale;
            MapCompanyEconomyRead.Applied -= PresentEconomy;
            MapCompanyEconomyRead.Applied += PresentEconomy;
            MapPackShopStore.Changed -= PresentEconomy;
            MapPackShopStore.Changed += PresentEconomy;
            MapDeliveryClaim.Completed -= OnClaimed;
            MapDeliveryClaim.Completed += OnClaimed;
            MapRoadMoments.Answered -= OnMomentAnswered;
            MapRoadMoments.Answered += OnMomentAnswered;
            MapShopPurchase.Completed -= OnBought;
            MapShopPurchase.Completed += OnBought;
        }

        void Unsubscribe()
        {
            MapShopPurchase.Completed -= OnBought;
            MapDeliveryClaim.Completed -= OnClaimed;
            MapRoadMoments.Answered -= OnMomentAnswered;
            MapPackShopStore.Changed -= PresentEconomy;
            MapCompanyEconomyRead.Applied -= PresentEconomy;
            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            for (var i = 0; i < _bindings.Count; i++)
                _bindings[i].Unsubscribe();
        }

        void PresentEconomy()
        {
            // Build subscribes too, and in edit mode DestroyImmediate runs no OnDisable for this script, so a destroyed
            // shell can still be on the static event (as OnLocale and Binding guard against): it leaves it here.
            if (this == null)
            {
                MapCompanyEconomyRead.Applied -= PresentEconomy;
                MapPackShopStore.Changed -= PresentEconomy;
                return;
            }

            if (_hud == null)
                return;

            _hud.BindCopy(
                LoadedLine(OpsContent.Table, OpsContent.HudLevel),
                LoadedLine(OpsContent.Table, OpsContent.HudXp),
                LoadedLine(OpsContent.Table, OpsContent.HudLoading),
                LoadedLine(OpsContent.Table, OpsContent.HudUnavailable),
                LoadedLine(OpsContent.Table, OpsContent.HudReputation));
            _hud.BindGoldCopy(LoadedLine(OpsContent.Table, OpsContent.HudGold));
            _hud.BindLevelShortCopy(LoadedLine(OpsContent.Table, OpsContent.HudLevelShort));
            _hud.BindDemoCopy(LoadedLine(OpsContent.Table, OpsContent.HudDemo));
            _hud.Present();
            // Copy that arrives after the first layout changes the label widths, so lay the bar out again.
            if (_width > 0 && _height > 0)
                PlaceHud();
            PresentStrip(MapOperationStrip.Current);
        }

        void PlaceHud()
        {
            if (_hud == null)
                return;

            var scale = MapHudLayout.CanvasScale(_width, _height);
            var canvas = _header != null ? _header.GetComponentInParent<Canvas>() : GetComponentInParent<Canvas>();
            _hud.Layout(
                _header,
                _regionChip != null ? (RectTransform)_regionChip.transform : null,
                _headerLeftPad,
                _headerRightPad,
                _headerTopPad,
                _metrics,
                scale,
                MapTopHud.MeasureTrailing(_header, _metrics, scale, canvas));
        }

        void OnLocale(Locale locale)
        {
            if (this == null)
                return;

            PresentEconomy();
            PlaceHud();
            ShowCity(_shownCity);
        }

        void Track(string table, string key, Text target, System.Action<string> extra = null)
        {
            var binding = new Binding(this, table, key, target, value =>
            {
                extra?.Invoke(value);
                if (target == _prompt || extra != null)
                    ShowCity(_shownCity);
            });
            _bindings.Add(binding);
        }

        void TrackQuiet(string table, string key, System.Action<string> extra)
        {
            _bindings.Add(new Binding(this, table, key, null, extra));
        }

        void ReleaseBindings()
        {
            Unsubscribe();
            for (var i = 0; i < _bindings.Count; i++)
                _bindings[i].Dispose();
            _bindings.Clear();
        }

        RectTransform Panel(string name, out Image image)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(transform, false);
            image = item.GetComponent<Image>();
            image.color = Surface;
            image.raycastTarget = true;
            return (RectTransform)item.transform;
        }

        Button ActionButton(RectTransform parent, string name, Font font, out Text label)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = SurfaceRaised;
            image.raycastTarget = true;
            var button = item.GetComponent<Button>();
            button.targetGraphic = image;
            label = Line(item.transform, "Label", font, FontStyle.Bold, MapHudPalette.Text);
            InsetText(label, 12f, 0f, 0f, 8f);
            return button;
        }

        RectTransform FutureRows(RectTransform parent, Font font)
        {
            var root = new GameObject("FutureModes", typeof(RectTransform));
            root.hideFlags = HideFlags.DontSave;
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            for (var i = 0; i < MapContent.FutureModes.Length; i++)
                _moduleButtons[i] = RailButton(rect, "Mode" + i, font, MapRailIcons.Truck + i);

            return rect;
        }

        Button RailButton(RectTransform parent, string name, Font font, int iconKind)
        {
            var row = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            row.hideFlags = HideFlags.DontSave;
            row.transform.SetParent(parent, false);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(72f, 64f);
            var image = row.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            var button = row.GetComponent<Button>();
            button.targetGraphic = image;
            Quiet(button);
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            icon.hideFlags = HideFlags.DontSave;
            icon.transform.SetParent(row.transform, false);
            var iconImage = icon.GetComponent<Image>();
            iconImage.sprite = MapRailIcons.Get(iconKind);
            iconImage.color = MapHudPalette.Accent;
            iconImage.raycastTarget = false;
            iconImage.preserveAspect = true;
            var iconRect = (RectTransform)icon.transform;
            iconRect.anchorMin = new Vector2(0.5f, 1f);
            iconRect.anchorMax = new Vector2(0.5f, 1f);
            iconRect.pivot = new Vector2(0.5f, 1f);
            iconRect.sizeDelta = new Vector2(28f, 28f);
            iconRect.anchoredPosition = new Vector2(0f, -4f);
            var label = Line(row.transform, "Label", font, FontStyle.Bold, MapHudPalette.Accent);
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            var labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.sizeDelta = new Vector2(-4f, 16f);
            labelRect.anchoredPosition = new Vector2(0f, 2f);
            var status = Line(row.transform, "Status", font, FontStyle.Normal, MapHudPalette.TextMuted);
            status.alignment = TextAnchor.MiddleCenter;
            status.horizontalOverflow = HorizontalWrapMode.Overflow;
            status.verticalOverflow = VerticalWrapMode.Overflow;
            status.gameObject.SetActive(false);
            return button;
        }

        static Text Line(Transform parent, string name, Font font, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.text = string.Empty;
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return text;
        }

        static void HideHomeLabel(Text label)
        {
            if (label == null)
                return;

            label.raycastTarget = false;
            var color = label.color;
            color.a = 0f;
            label.color = color;
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
        }

        static void InsetText(Text text, float left, float bottom, float top, float right)
        {
            if (text == null)
                return;

            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        static Text FindText(Transform root, string name)
        {
            if (root == null)
                return null;

            var child = root.Find(name);
            if (child == null)
            {
                for (var i = 0; i < root.childCount; i++)
                {
                    var found = FindText(root.GetChild(i), name);
                    if (found != null)
                        return found;
                }

                return null;
            }

            var text = child.GetComponent<Text>();
            if (text != null)
                return text;

            return child.GetComponentInChildren<Text>(true);
        }

        /// <summary>
        /// The city name on one line: long names (Afyonkarahisar, Kahramanmaraş) step down a little and end with "…"
        /// only if they still do not fit; never broken inside the word.
        /// </summary>
        void FitCityName()
        {
            if (_cityName == null)
                return;
            var size = _cityTitleSize > 0 ? _cityTitleSize : _cityName.fontSize;
            MapTextFit.Line(_cityName, _cityNameFull, size, _cityTitleMin > 0 ? Mathf.Min(size, _cityTitleMin) : Mathf.Max(12, size - 6));
            // The name's line is 24 pt for a 22 pt face: the glyphs may reach past the line box, never cut.
            _cityName.verticalOverflow = VerticalWrapMode.Overflow;
        }

        static void SetFont(Text text, int size)
        {
            if (text == null || size < 1)
                return;

            text.resizeTextForBestFit = false;
            text.fontSize = size;
        }

        static void Quiet(Button button)
        {
            if (button == null)
                return;

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = MapHudPalette.Highlighted;
            colors.pressedColor = MapHudPalette.Pressed;
            colors.selectedColor = MapHudPalette.ButtonActive;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
        }

        void StretchRoot()
        {
            if (_rect == null)
                return;

            _rect.anchorMin = Vector2.zero;
            _rect.anchorMax = Vector2.one;
            _rect.pivot = new Vector2(0.5f, 0.5f);
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }

        void RefreshCopy()
        {
            if (_applying || !_built)
                return;

            Present();
        }

        void PaintRows()
        {
            for (var i = 0; i < _moduleButtons.Length; i++)
            {
                var status = _moduleButtons[i] != null ? FindText(_moduleButtons[i].transform, "Status") : null;
                if (status != null && MapModuleIds.IsTransport(i) && !string.IsNullOrEmpty(_regionSoon))
                    status.text = _regionSoon;
                Paint(_moduleButtons[i], _state == PanelState.Module && _moduleIndex == i, i);
            }
        }

        bool WantsContextPanel()
        {
            if (ManagementOpen || SoonOpen)
                return false;

            if (_state == PanelState.City)
                return true;

            if (MapModuleIds.IsTransport(_moduleIndex))
                return false;

            return _state == PanelState.Module && !MapModuleIds.TryFromRail(_moduleIndex, out _);
        }

        void EnsureManagement()
        {
            if (_management != null)
                return;

            _management = MapManagementPanel.Attach(this);
        }

        void HideManagement()
        {
            if (_management != null)
                _management.Hide();
        }

        void EnsureSoon()
        {
        }

        void HideSoon()
        {
            if (_soon != null)
                _soon.Hide();
        }

        void PlaceSoon()
        {
            if (_soon == null)
                return;

            _soon.Place(_metrics, _width > 0 ? _width : Screen.width, _height > 0 ? _height : Screen.height, _layoutSafe);
            if (_soon.transform != null)
                _soon.transform.SetAsLastSibling();
        }

        void EnsureResult()
        {
            if (_result == null)
                _result = MapContractResultView.Attach(this);
        }

        MapRoadDecisionStrip _decision;

        /// <summary>The road decision strip (Görev 9), above the tab bar; it shows itself only on a clear map.</summary>
        internal MapRoadDecisionStrip Decision => _decision;

        void PlaceDecision(float screenWidth, float screenHeight)
        {
            if (_decision == null)
                _decision = MapRoadDecisionStrip.Attach(transform);
            _decision.Place(screenWidth, screenHeight, _layoutSafe, _rootLift);
            if (_arrival == null)
                _arrival = MapArrivalStrip.Attach(this);
            _arrival.Place(screenWidth, screenHeight, _layoutSafe, _rootLift);
            if (_goal == null)
                _goal = MapGoalCard.Attach(this);
            _goal.Place(screenWidth, screenHeight, _layoutSafe, _rootLift);
            if (_moment == null)
                _moment = MapRoadMomentStrip.Attach(transform);
            _moment.Place(screenWidth, screenHeight, _layoutSafe, _rootLift);
            if (_traffic == null)
                _traffic = MapRoadTrafficCard.Attach(this);
            _traffic.Place(screenWidth, screenHeight, _layoutSafe, _rootLift);
        }

        MapRoadMomentStrip _moment;
        MapRoadTrafficCard _traffic;

        /// <summary>The road moment strip (26 Dec): something happened to a truck; it shows itself only on a clear map.</summary>
        internal MapRoadMomentStrip RoadMoment => _moment;

        /// <summary>The road report under the top bar, at the right: a small card, and the list it opens.</summary>
        internal MapRoadTrafficCard Traffic => _traffic;

        MapGoalCard _goal;

        /// <summary>The "Next goal" card under the top bar; it shows itself only on a clear map.</summary>
        internal MapGoalCard GoalCard => _goal;

        MapArrivalStrip _arrival;

        /// <summary>The arrival strip: a truck's reward waits. It gives way to the road decision strip.</summary>
        internal MapArrivalStrip Arrival => _arrival;

        /// <summary>Opens the Contracts panel on <paramref name="category"/> (the waiting rewards, or new offers).</summary>
        internal void OpenJobs(MapJobCategory category)
        {
            OpenManagement(MapModule.Jobs);
            SetManagementExpanded(true);
            if (_management != null && _management.Jobs != null)
                _management.Jobs.ShowTrucks(category);
        }

        /// <summary>The Fleet screen's shop, open on the trucks and drivers.</summary>
        internal void OpenTruckShop()
        {
            OpenManagement(MapModule.Fleet);
            if (_management == null || _management.Fleet == null)
                return;
            SetManagementExpanded(true);
            _management.Fleet.OpenShop();
        }

        /// <summary>
        /// The backend confirmed a claim: the result card opens and the coins leave for the balance, then the bar shows
        /// what it knows (the demo's new balance; a live one comes with its own read).
        /// </summary>
        void OnClaimed(MapDeliveryResult result)
        {
            if (this == null)
            {
                MapDeliveryClaim.Completed -= OnClaimed;
                return;
            }

            PlaceResult();
            if (_result != null)
                _result.ShowClaimed(result);
            PresentEconomy();
        }

        /// <summary>A road moment was answered: the bar shows what it knows (the demo's new balance at once, a live one with its read).</summary>
        void OnMomentAnswered(MapRoadMoment moment, ClientRoadMomentAnswer answer)
        {
            if (this == null)
            {
                MapRoadMoments.Answered -= OnMomentAnswered;
                return;
            }

            if (answer.RewardMinor < 0)
                _hud?.CountNextSpend();
            PresentEconomy();
        }

        /// <summary>A purchase was confirmed: the next balance the bar gets counts down (the demo's at once, a live one with its read).</summary>
        void OnBought()
        {
            if (this == null)
            {
                MapShopPurchase.Completed -= OnBought;
                return;
            }

            _hud?.CountNextSpend();
            PresentEconomy();
        }

        /// <summary>The result card covers the map viewport, above the management panel.</summary>
        void PlaceResult()
        {
            EnsureResult();
            if (_result == null)
                return;

            _result.Place(_metrics.Viewport, _width > 0 ? _width : Screen.width, _height > 0 ? _height : Screen.height, _layoutSafe);
            // Only an open card is raised; closed, it leaves the sibling order to the other overlays.
            if (_result.IsOpen)
                _result.transform.SetAsLastSibling();
        }

        void PlaceManagement()
        {
            EnsureManagement();
            if (_management == null)
                return;

            _management.Place(_metrics, _width > 0 ? _width : Screen.width, _height > 0 ? _height : Screen.height, _layoutSafe);
            if (_management.transform != null)
                _management.transform.SetAsLastSibling();
        }

        void WithoutReframe(System.Action action)
        {
            // Nested calls keep the outer suspension (fb8 1: close, then show the city, in one camera-still step).
            var outer = _suspendReframe;
            _suspendReframe = true;
            try
            {
                action();
            }
            finally
            {
                _suspendReframe = outer;
            }
        }

        string ModuleCopy()
        {
            if (_state != PanelState.Module)
                return string.Empty;

            if (ManagementOpen)
                return _management.BodyText;

            return _moduleIndex < 0 ? _selectPrompt : _unavailable;
        }

        static void Paint(Button button, bool selected, int slot)
        {
            if (button == null)
                return;

            var soon = MapModuleIds.IsTransport(slot);
            button.interactable = !soon;
            var image = button.GetComponent<Image>();
            if (image != null)
                image.color = selected && !soon ? SurfaceRaised : new Color(1f, 1f, 1f, 0f);
            var label = FindText(button.transform, "Label");
            var status = FindText(button.transform, "Status");
            var icon = button.transform.Find("Icon");
            var iconImage = icon != null ? icon.GetComponent<Image>() : null;
            var muted = new Color(MapHudPalette.TextMuted.r, MapHudPalette.TextMuted.g, MapHudPalette.TextMuted.b, 0.96f);
            var soonInk = new Color(MapHudPalette.Text.r, MapHudPalette.Text.g, MapHudPalette.Text.b, 0.92f);
            if (iconImage != null)
                iconImage.color = soon ? muted : selected ? MapHudPalette.Accent : muted;
            if (status != null)
            {
                status.gameObject.SetActive(soon);
                status.color = soonInk;
                status.fontStyle = FontStyle.Bold;
            }

            if (label == null)
                return;

            label.color = soon ? muted : selected ? MapHudPalette.Accent : muted;
            label.fontStyle = FontStyle.Bold;
        }

        void PlaceCopy(MapCommandLayout.Metrics metrics, float leftPad, float rightPad, float topPad, float bottomPad, float scale)
        {
            _copyLeft = leftPad;
            _copyRight = rightPad;
            _copyBottom = bottomPad;
            _headerLeftPad = leftPad;
            _headerRightPad = rightPad;
            _headerTopPad = topPad;

            PlaceRail(metrics, leftPad, scale);

            // The glass panel's header, in points (visual identity step 5). A city: 6 pt, the 24 pt city name
            // with its badges beside it, 6 pt. Anything else: 8 pt, the 18 pt label line, 2 pt, the prompt. 10 pt
            // at the sides, and the close button's room at the right. The city name also leaves the plate badge
            // its room, so a long name steps down before the plate goes.
            var unit = HeaderUnit();
            var side = UiMetrics.PanelPad * unit;
            var closeRoom = MapCityPanel.CloseRoomPoints * unit;
            var promptTop = (PromptHeadTopPoints + PromptHeadLinePoints + 2f) * unit;
            HeadBand(_section, PromptHeadTopPoints * unit, PromptHeadLinePoints * unit, side, side + closeRoom);
            HeadBand(_prompt, promptTop, UiType.Secondary.LineHeight(unit) * 3f, side, side);
            HeadBand(_cityName, MapCityPanel.HeadTopPoints * unit, MapCityPanel.HeadNamePoints * unit, side,
                side + closeRoom + MapCityPanel.PlateRoomPoints * unit);
            // No coordinates (owner feedback on İ4): the city panel starts right under the city name.
            _cityTop = MapCityPanel.BodyTopPoints * unit;
            _cityFont = metrics.CanvasFont;
            _cityTouch = UiMetrics.MinTouch * unit;
        }

        /// <summary>The header of the glass panel while it shows a prompt instead of a city: the label line's top and height, in points.</summary>
        const float PromptHeadTopPoints = 8f;
        const float PromptHeadLinePoints = 18f;

        /// <summary>The brand chip at the header's left; returns the canvas x where it ends.</summary>
        float PlaceBrand(float leftPad, float topPad, int titleSize)
        {
            _brandEnd = UiTopChips.PlaceBrand(_brandChip, _brandLead, _brandTail, leftPad, HeaderUnit());
            return _brandEnd;
        }

        /// <summary>Canvas units per design point for the laid-out screen.</summary>
        float HeaderUnit()
        {
            var screenHeight = _metrics.Header.yMax > 1f ? _metrics.Header.yMax : Mathf.Max(1f, _height);
            var screenWidth = _metrics.Header.xMax > 1f ? _metrics.Header.xMax : Mathf.Max(1f, _width);
            var scale = MapHudLayout.CanvasScale(screenWidth, screenHeight);
            return UiScale.Unit(screenHeight, scale < 0.0001f ? 1f : scale);
        }

        /// <summary>
        /// The region chip after the brand chip, as wide as the region's name; a name that has no room is
        /// shortened so it never covers the chevron. Returns the face width in canvas units.
        /// </summary>
        float PlaceRegionChip()
        {
            var screenWidth = _metrics.Header.xMax;
            var scale = MapHudLayout.CanvasScale(screenWidth, _metrics.Header.yMax);
            if (scale < 0.0001f)
                scale = 1f;
            var unit = HeaderUnit();
            var x = _brandEnd + UiMetrics.TopChipGap * unit;
            var rightPad = Mathf.Max(0f, screenWidth - _layoutSafe.xMax) / scale;
            var room = _metrics.Header.width / scale - rightPad - UiMetrics.Edge * unit - x;
            var chip = (RectTransform)_regionChip.transform;
            var face = UiTopChips.RegionFaceWidth(_regionLabel, room, unit);
            UiTopChips.PlaceButton(chip, x, face, unit);
            UiTopChips.PlaceRegionParts(
                chip,
                face,
                chip.Find("Glyph") as RectTransform,
                _regionLabel,
                chip.Find("Chevron") as RectTransform,
                unit);
            var budget = UiTopChips.RegionNameRoom(face, unit);
            if (_regionLabel.preferredWidth > budget + 1f)
            {
                _regionLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
                _regionLabel.verticalOverflow = VerticalWrapMode.Truncate;
                _regionLabel.text = MapManagementLayout.ClipLine(_regionLabel, _regionLabel.text, budget);
            }

            return face;
        }

        float MeasuredBrandEndCanvas()
        {
            if (_header == null || _brandTail == null)
                return 0f;

            Canvas.ForceUpdateCanvases();
            var aabb = WorldAabb(_brandTail.rectTransform);
            return _header.InverseTransformPoint(new Vector3(aabb.xMax, aabb.center.y, 0f)).x;
        }

        static Rect WorldAabb(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var minX = corners[0].x;
            var minY = corners[0].y;
            var maxX = corners[0].x;
            var maxY = corners[0].y;
            for (var i = 1; i < 4; i++)
            {
                if (corners[i].x < minX)
                    minX = corners[i].x;
                if (corners[i].y < minY)
                    minY = corners[i].y;
                if (corners[i].x > maxX)
                    maxX = corners[i].x;
                if (corners[i].y > maxY)
                    maxY = corners[i].y;
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        /// <summary>A line of the glass panel's header: from its top, inside its sides. Canvas units.</summary>
        static void HeadBand(Text text, float fromTop, float height, float left, float right)
        {
            if (text == null)
                return;

            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(-(left + right), height);
            rect.anchoredPosition = new Vector2((left - right) * 0.5f, -fromTop);
        }

        static void TopBand(Text text, float fromTop, float height, float rightPad)
        {
            if (text == null)
                return;

            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            var right = 16f + rightPad;
            rect.sizeDelta = new Vector2(-(16f + right), Mathf.Max(18f, height));
            rect.anchoredPosition = new Vector2((16f - right) * 0.5f, -fromTop);
        }

        void PlaceClose(MapCommandLayout.Metrics metrics, float rightPad, float scale)
        {
            if (_close == null)
                return;

            // A 30 pt glass box, 9 pt from the panel's right edge, on the middle of the header's one line (3 pt
            // from the panel's top), in a 44 pt touch area that starts at the panel's top.
            var unit = HeaderUnit();
            var side = UiMetrics.MinTouch * unit;
            var rect = (RectTransform)_close.transform;
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(side, side);
            rect.anchoredPosition = new Vector2(-2f * unit, 0f);
            var lift = (UiMetrics.MinTouch * 0.5f - MapCityPanel.HeadTopPoints - MapCityPanel.HeadNamePoints * 0.5f) * unit;
            Centre(_closeBox != null ? _closeBox.rectTransform : null, UiMetrics.IconButtonBox * unit, lift);
            Centre(_closeMark, UiMetrics.IconRow * unit, lift);
            if (_closeBox != null)
                UiShapes.Round(_closeBox, UiShapes.Fill(), UiMetrics.RadiusIconButton * unit);
            if (_closeLine != null)
            {
                UiShapes.Round(_closeLine, UiShapes.Line(UiMetrics.RadiusIconButton, UiMetrics.LineWidth), UiMetrics.RadiusIconButton * unit);
                _closeLine.fillCenter = false;
            }
        }

        /// <summary>A square in the middle of its parent, <paramref name="lift"/> above the middle.</summary>
        static void Centre(RectTransform rect, float side, float lift)
        {
            if (rect == null)
                return;

            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(side, side);
            rect.anchoredPosition = new Vector2(0f, lift);
        }

        static void AnchorLeft(Text text, float x, float width, float bottomInset, float topInset)
        {
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, -(bottomInset + topInset));
            rect.anchoredPosition = new Vector2(x, (bottomInset - topInset) * 0.5f);
        }

        static void AnchorRight(Text text, float width, float topInset, float rightInset)
        {
            if (text == null)
                return;

            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(Mathf.Max(48f, width), Mathf.Max(18f, text.fontSize + 4f));
            rect.anchoredPosition = new Vector2(-Mathf.Max(8f, rightInset), -Mathf.Max(2f, topInset));
        }

        static void Stroke(RectTransform parent)
        {
            if (parent == null)
                return;

            Hair(parent, "StrokeTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f));
            Hair(parent, "StrokeBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f));
            Hair(parent, "StrokeLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(1f, 0f));
            Hair(parent, "StrokeRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(1f, 0f));
        }

        static void Hair(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
        {
            var hair = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hair.hideFlags = HideFlags.DontSave;
            hair.transform.SetParent(parent, false);
            var rect = (RectTransform)hair.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            var image = hair.GetComponent<Image>();
            image.color = StrokeColor;
            image.raycastTarget = false;
        }

        void BuildRegion(Font font)
        {
            var chip = new GameObject("RegionChip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(Outline));
            chip.hideFlags = HideFlags.DontSave;
            chip.transform.SetParent(_header, false);
            var chipImage = chip.GetComponent<Image>();
            chipImage.color = new Color(1f, 1f, 1f, 0f);
            chipImage.raycastTarget = true;
            _regionChip = chip.GetComponent<Button>();
            _regionChip.targetGraphic = chipImage;
            Quiet(_regionChip);
            FirstRunVeil.Put(chip);
            _regionChip.onClick.AddListener(ToggleRegionMenu);
            chip.GetComponent<Outline>().enabled = false;
            // The face is a glass chip like the others; the button around it keeps the 44 pt touch area.
            var face = new GameObject(UiTopChips.FaceName, typeof(RectTransform));
            face.hideFlags = HideFlags.DontSave;
            face.transform.SetParent(chip.transform, false);
            UiTopChips.Glass(face.transform, false);
            var glyph = Glyph(chip.transform, "Glyph", MapRegionGlyphs.Globe, 16f);
            glyph.GetComponent<Image>().color = MapHudPalette.InkSecondary;
            glyph.anchorMin = new Vector2(0f, 0.5f);
            glyph.anchorMax = new Vector2(0f, 0.5f);
            glyph.pivot = new Vector2(0f, 0.5f);
            glyph.anchoredPosition = new Vector2(8f, 0f);
            _regionLabel = Line(chip.transform, "Name", font, FontStyle.Bold, MapHudPalette.Text);
            _regionLabel.alignment = TextAnchor.MiddleLeft;
            _regionLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var chevron = Glyph(chip.transform, "Chevron", MapRegionGlyphs.Chevron, 12f);
            chevron.GetComponent<Image>().color = MapHudPalette.InkMuted;
            chevron.anchorMin = new Vector2(1f, 0.5f);
            chevron.anchorMax = new Vector2(1f, 0.5f);
            chevron.pivot = new Vector2(1f, 0.5f);
            chevron.anchoredPosition = new Vector2(-8f, 0f);

            var menu = new GameObject("RegionMenu", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            menu.hideFlags = HideFlags.DontSave;
            menu.transform.SetParent(transform, false);
            var menuImage = menu.GetComponent<Image>();
            menuImage.sprite = MapRegionGlyphs.Plate;
            menuImage.type = Image.Type.Sliced;
            // Solid glass tone: no map name shows through an open list.
            menuImage.color = MapHudPalette.GlassTone;
            menuImage.raycastTarget = true;
            var menuOutline = menu.GetComponent<Outline>();
            menuOutline.effectColor = MapHudPalette.Line;
            menuOutline.effectDistance = new Vector2(1f, -1f);
            menuOutline.useGraphicAlpha = true;
            _regionMenu = (RectTransform)menu.transform;
            _menuGroup = menu.AddComponent<CanvasGroup>();
            _menuGroup.alpha = 0f;
            _menuGroup.blocksRaycasts = false;
            _menuGroup.interactable = false;
            var viewport = new GameObject("RegionViewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            viewport.hideFlags = HideFlags.DontSave;
            viewport.transform.SetParent(_regionMenu, false);
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = new Vector2(4f, 4f);
            viewportRect.offsetMax = new Vector2(-4f, -4f);
            var viewportImage = viewport.GetComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f);
            viewportImage.raycastTarget = true;
            var content = new GameObject("RegionContent", typeof(RectTransform));
            content.hideFlags = HideFlags.DontSave;
            content.transform.SetParent(viewportRect, false);
            _regionContent = (RectTransform)content.transform;
            _regionContent.anchorMin = new Vector2(0f, 1f);
            _regionContent.anchorMax = new Vector2(1f, 1f);
            _regionContent.pivot = new Vector2(0.5f, 1f);
            _regionScroll = menu.AddComponent<ScrollRect>();
            _regionScroll.viewport = viewportRect;
            _regionScroll.content = _regionContent;
            _regionScroll.horizontal = false;
            _regionScroll.vertical = false;
            _regionScroll.movementType = ScrollRect.MovementType.Clamped;
            _regionScroll.inertia = false;
            _regionScroll.scrollSensitivity = 12f;
            var bar = new GameObject("RegionScroll", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Scrollbar));
            bar.hideFlags = HideFlags.DontSave;
            bar.transform.SetParent(_regionMenu, false);
            var barImage = bar.GetComponent<Image>();
            barImage.color = MapHudPalette.Well;
            barImage.raycastTarget = false;
            _regionBar = bar.GetComponent<Scrollbar>();
            var barRect = (RectTransform)bar.transform;
            barRect.anchorMin = new Vector2(1f, 0f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(1f, 0.5f);
            barRect.offsetMin = new Vector2(-8f, 6f);
            barRect.offsetMax = new Vector2(-3f, -6f);
            var thumb = new GameObject("Thumb", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            thumb.hideFlags = HideFlags.DontSave;
            thumb.transform.SetParent(bar.transform, false);
            var thumbImage = thumb.GetComponent<Image>();
            thumbImage.color = MapHudPalette.InkMuted;
            thumbImage.raycastTarget = false;
            var thumbRect = (RectTransform)thumb.transform;
            thumbRect.anchorMin = new Vector2(0f, 0f);
            thumbRect.anchorMax = new Vector2(1f, 1f);
            thumbRect.offsetMin = new Vector2(1f, 1f);
            thumbRect.offsetMax = new Vector2(-1f, -1f);
            _regionBar.handleRect = thumbRect;
            _regionBar.targetGraphic = thumbImage;
            _regionBar.direction = Scrollbar.Direction.BottomToTop;
            _regionScroll.verticalScrollbar = _regionBar;
            _regionScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            bar.SetActive(false);
            for (var i = 0; i < _regionRows.Length; i++)
            {
                var slot = i;
                var row = new GameObject("Region" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                row.hideFlags = HideFlags.DontSave;
                row.transform.SetParent(_regionContent, false);
                var rowImage = row.GetComponent<Image>();
                rowImage.color = new Color(1f, 1f, 1f, 0f);
                rowImage.raycastTarget = true;
                var button = row.GetComponent<Button>();
                button.targetGraphic = rowImage;
                Quiet(button);
                button.interactable = true;
                // Click only: a drag or the wheel over a row scrolls the list (owner, 21 Dec).
                row.AddComponent<MapRegionRowTap>().Bind(slot, ChooseRegionRow);
                var name = Line(row.transform, "Name", font, FontStyle.Normal, MapHudPalette.InkSecondary);
                name.font = UiFonts.Regular;
                name.alignment = TextAnchor.MiddleLeft;
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
                var nameRect = name.rectTransform;
                nameRect.anchorMin = Vector2.zero;
                nameRect.anchorMax = Vector2.one;
                nameRect.offsetMin = new Vector2(12f, 0f);
                nameRect.offsetMax = new Vector2(-12f, 0f);
                var soon = Line(row.transform, "Soon", font, FontStyle.Normal, MapHudPalette.TextMuted);
                soon.alignment = TextAnchor.MiddleRight;
                soon.horizontalOverflow = HorizontalWrapMode.Overflow;
                var soonRect = soon.rectTransform;
                soonRect.anchorMin = Vector2.zero;
                soonRect.anchorMax = Vector2.one;
                soonRect.offsetMin = new Vector2(12f, 0f);
                soonRect.offsetMax = new Vector2(-12f, 0f);
                soon.gameObject.SetActive(false);
                // A locked region (every one but Türkiye in v2.0): the Material Symbols lock before "Yakında".
                var lockIcon = Glyph(row.transform, "Lock", UiIcons.Get(UiIcons.Lock), 14f);
                lockIcon.GetComponent<Image>().color = MapHudPalette.InkMuted;
                lockIcon.anchorMin = new Vector2(1f, 0.5f);
                lockIcon.anchorMax = new Vector2(1f, 0.5f);
                lockIcon.pivot = new Vector2(1f, 0.5f);
                lockIcon.gameObject.SetActive(false);
                var mark = new GameObject("Active", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                mark.hideFlags = HideFlags.DontSave;
                mark.transform.SetParent(row.transform, false);
                var markRect = (RectTransform)mark.transform;
                markRect.anchorMin = new Vector2(0f, 0.18f);
                markRect.anchorMax = new Vector2(0f, 0.82f);
                markRect.pivot = new Vector2(0f, 0.5f);
                markRect.sizeDelta = new Vector2(3f, 0f);
                markRect.anchoredPosition = new Vector2(4f, 0f);
                var markImage = mark.GetComponent<Image>();
                markImage.color = MapHudPalette.Cyan;
                markImage.raycastTarget = false;
                mark.SetActive(false);
                _regionRows[i] = button;
            }

            // The "Opening soon" notice beside a tapped locked row: the map's lock chip (MapLockedHint), drawn above
            // the list as the menu's own child so it fades and moves with it.
            _regionToast = MapLockedHint.BuildChip(_regionMenu, "RegionLockedToast", 16, 18f, out _regionToastText, out _regionToastGroup);
            _regionToastText.text = _regionOpensSoon;
            _regionToast.gameObject.SetActive(false);
            menu.SetActive(false);
        }

        static RectTransform Glyph(Transform parent, string name, Sprite sprite, float size)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = sprite;
            image.color = MapHudPalette.Accent;
            image.raycastTarget = false;
            image.preserveAspect = true;
            var rect = (RectTransform)item.transform;
            rect.sizeDelta = new Vector2(size, size);
            return rect;
        }

        void PlaceRegion(MapCommandLayout.Metrics metrics, float brandEnd, float topPad, float scale, Rect safe)
        {
            EnsureRegionUi();
            if (!RegionRowsIntact())
                return;

            EnsureRig();
            SyncRegion();
            var label = _region >= 0 && _region < _regionNames.Length ? _regionNames[_region] : string.Empty;
            if (_regionLabel != null)
                _regionLabel.text = label;
            _brandEnd = brandEnd;
            var typePixels = MapCommandLayout.MenuTypePixels(safe.width > 1f ? metrics.Header.xMax : 1f, metrics.Header.yMax);
            var touch = MapCommandLayout.TouchPixels(metrics.Header.xMax, metrics.Header.yMax);
            var width = PlaceRegionChip();
            var chipX = UiTopChips.FaceRight((RectTransform)_regionChip.transform) - width;

            var row = touch;
            var menuWidth = MapCommandLayout.RegionMenuWidth(
                typePixels,
                MapCommandLayout.PointScale(metrics.Header.xMax, metrics.Header.yMax),
                _regionNames,
                _regionSoonShort);
            if (menuWidth < width * scale)
                menuWidth = width * scale;
            var menuTop = metrics.Header.y - 4f;
            var statusTop = StatusTop(metrics, safe, scale);
            var menuFloor = Mathf.Max(safe.yMin + 8f, statusTop + 8f);
            var available = Mathf.Max(row, menuTop - menuFloor);
            var maskScreen = 8f * Mathf.Max(0.01f, scale);
            var wanted = row * _regionRows.Length + maskScreen;
            if (wanted > available)
            {
                var tightFloor = Mathf.Max(safe.yMin + 2f, statusTop + 2f);
                var tight = menuTop - tightFloor;
                if (tight + 0.5f >= wanted)
                    available = Mathf.Max(available, tight);
            }

            var menuHeight = Mathf.Min(wanted, available);
            var menuX = chipX * scale;
            var maxMenu = Mathf.Max(96f * MapCommandLayout.PointScale(metrics.Header.xMax, metrics.Header.yMax), safe.width - 16f);
            if (menuWidth > maxMenu)
                menuWidth = maxMenu;
            if (menuX + menuWidth > safe.xMax - 8f)
                menuX = safe.xMax - 8f - menuWidth;
            if (menuX < safe.xMin + 8f)
                menuX = safe.xMin + 8f;
            _menuScreen = new Rect(menuX, menuTop - menuHeight, menuWidth, menuHeight);
            PlaceRect(_regionMenu, _menuScreen, safe, scale);
            var keepMenu = _regionLaidOut && _regionScroll != null ? _regionScroll.verticalNormalizedPosition : 1f;
            var contentHeight = row / Mathf.Max(0.01f, scale) * _regionRows.Length;
            _regionContent.sizeDelta = new Vector2(0f, contentHeight);
            var rowHeight = row / Mathf.Max(0.01f, scale);
            for (var i = 0; i < _regionRows.Length; i++)
            {
                if (_regionRows[i] == null)
                    continue;
                var rect = (RectTransform)_regionRows[i].transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.sizeDelta = new Vector2(0f, rowHeight);
                rect.anchoredPosition = new Vector2(0f, -rowHeight * i);
            }

            var viewportCanvas = menuHeight / Mathf.Max(0.01f, scale) - 8f;
            var sliver = 12f / Mathf.Max(0.01f, scale);
            var scrolling = contentHeight > viewportCanvas + sliver;
            _regionLaidOut = true;
            _regionScroll.vertical = scrolling;
            _regionScroll.verticalNormalizedPosition = scrolling ? Mathf.Clamp01(keepMenu) : 1f;
            var point = MapCommandLayout.PointScale(metrics.Header.xMax, metrics.Header.yMax);
            var barCanvas = Mathf.Max(6f, 4f * point) / Mathf.Max(0.01f, scale);
            if (_regionBar != null)
            {
                var barRect = (RectTransform)_regionBar.transform;
                barRect.offsetMin = new Vector2(-(4f + barCanvas), 8f);
                barRect.offsetMax = new Vector2(-4f, -8f);
                if (_regionBar.gameObject.activeSelf != scrolling)
                    _regionBar.gameObject.SetActive(scrolling);
                var track = _regionBar.GetComponent<Image>();
                track.color = MapHudPalette.Well;
            }

            // The row's air is in points, like the menu's width: canvas units shrink to a third on a phone.
            var toCanvas = point / Mathf.Max(0.01f, scale);
            var textPad = -(RegionRowPad * toCanvas + (scrolling ? barCanvas : 0f));
            _rowTextPad = textPad;
            _rowFont = MapCommandLayout.MenuCanvasSize(metrics.Header.xMax, metrics.Header.yMax, scale);
            for (var i = 0; i < _regionRows.Length; i++)
            {
                if (_regionRows[i] == null)
                    continue;
                var name = _regionRows[i].transform.Find("Name") as RectTransform;
                if (name != null)
                {
                    name.offsetMin = new Vector2(RegionRowPad * toCanvas, 0f);
                    name.offsetMax = new Vector2(textPad, 0f);
                }

                var mark = _regionRows[i].transform.Find("Active") as RectTransform;
                if (mark != null)
                {
                    mark.sizeDelta = new Vector2(RegionMarkWidth * toCanvas, 0f);
                    mark.anchoredPosition = new Vector2(RegionMarkInset * toCanvas, 0f);
                }
            }
            if (_regionToast != null && _regionToastText != null)
            {
                // The notice reads at the menu's type size, its lock as tall as the type.
                _regionToastText.fontSize = _rowFont;
                var toastIcon = _regionToast.Find("Lock");
                var toastLayout = toastIcon != null ? toastIcon.GetComponent<LayoutElement>() : null;
                if (toastLayout != null)
                {
                    toastLayout.preferredWidth = _rowFont;
                    toastLayout.preferredHeight = _rowFont;
                }
            }
            _menuRest = _regionMenu.anchoredPosition;
            PaintRegion();
            ApplyMenuMotion(MenuAmount());
        }

        bool ShellChromeIntact()
        {
            return _header != null && _rail != null && _context != null && _summary != null
                && _brandLead != null && _brandTail != null && _brandChip != null
                && _hud != null && _hud.Intact;
        }

        bool RegionRowsIntact()
        {
            if (_regionChip == null || _regionMenu == null || _regionContent == null || _regionLabel == null)
                return false;
            for (var i = 0; i < _regionRows.Length; i++)
            {
                if (_regionRows[i] == null)
                    return false;
            }

            return true;
        }

        void EnsureRegionUi()
        {
            if (RegionRowsIntact())
                return;
            if (_header == null)
                return;
            TearDownRegion();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildRegion(font);
        }

        void TearDownRegion()
        {
            if (_regionChip != null)
            {
                _regionChip.onClick.RemoveListener(ToggleRegionMenu);
                Object.DestroyImmediate(_regionChip.gameObject);
            }
            else if (_header != null)
            {
                var leftoverChip = _header.Find("RegionChip");
                if (leftoverChip != null)
                    Object.DestroyImmediate(leftoverChip.gameObject);
            }

            if (_regionMenu != null)
                Object.DestroyImmediate(_regionMenu.gameObject);
            else
            {
                var leftoverMenu = transform.Find("RegionMenu");
                if (leftoverMenu != null)
                    Object.DestroyImmediate(leftoverMenu.gameObject);
            }

            for (var i = 0; i < _regionRows.Length; i++)
                _regionRows[i] = null;
            _regionChip = null;
            _regionMenu = null;
            _regionContent = null;
            _regionScroll = null;
            _regionBar = null;
            _regionLabel = null;
            _menuGroup = null;
            _regionToast = null;
            _regionToastText = null;
            _regionToastGroup = null;
            _regionToastLeft = 0f;
            _regionLaidOut = false;
        }

        void SyncRegion()
        {
            if (_rig == null || RegionMenuOpen)
                return;

            var next = (int)_rig.Scope;
            if (next < 0 || next >= _regionRows.Length)
                next = 1;
            if (next != _region)
                _region = next;
            AppNavigation.RememberRegion(_region);
        }

        void EnsureRig()
        {
            if (_rig != null)
                return;

            var scene = gameObject.scene;
            if (!scene.IsValid())
                return;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                _rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                if (_rig != null)
                    return;
            }
        }

        public void ToggleRegionMenu()
        {
            if (_regionMenu == null)
                return;

            SetRegionMenu(!_menuOpen);
        }

        public void CloseRegionMenu()
        {
            if (_regionMenu == null || !_menuOpen)
                return;

            SetRegionMenu(false);
        }

        public void ScrollRail(float verticalNormalized)
        {
            _railNormalized = Mathf.Clamp01(verticalNormalized);
            PinRailScroll();
        }

        public void ScrollRegion(float verticalNormalized)
        {
            ApplyScroll(_regionScroll, verticalNormalized);
        }

        void SetRegionMenu(bool open)
        {
            if (!open)
                HideRegionToast();
            _menuFrom = _menuGroup != null ? _menuGroup.alpha : 0f;
            _menuOpen = open;
            _menuTime = 0f;
            _menuAnimating = Application.isPlaying;
            if (open)
                _regionMenu.gameObject.SetActive(true);

            if (open)
            {
                if (_regionScroll != null)
                    _regionScroll.verticalNormalizedPosition = 1f;
                var scale = MapHudLayout.CanvasScale(_width, _height);
                if (scale < 0.0001f)
                    scale = 1f;
                var leftPad = _layoutSafe.width > 1f ? _layoutSafe.xMin / scale : 0f;
                var topPad = _height > _layoutSafe.yMax ? (_height - _layoutSafe.yMax) / scale : 0f;
                PlaceRegion(_metrics, _brandEnd, topPad, scale, _layoutSafe);
            }
            else
            {
                ApplyMenuMotion(MenuAmount());
            }

            if (!Application.isPlaying)
            {
                _menuAnimating = false;
                ApplyMenuMotion(open ? 1f : 0f);
                if (!open && _regionMenu != null)
                    _regionMenu.gameObject.SetActive(false);
                return;
            }

            if (_menuGroup == null)
                return;

            _menuGroup.blocksRaycasts = open;
            _menuGroup.interactable = open;
        }

        float MenuAmount()
        {
            if (!Application.isPlaying || !_menuAnimating)
                return _menuOpen ? 1f : 0f;

            var duration = MenuMotionSeconds <= 0f ? 1f : MenuMotionSeconds;
            var t = Mathf.Clamp01(_menuTime / duration);
            var eased = t * t * (3f - 2f * t);
            return Mathf.Lerp(_menuFrom, _menuOpen ? 1f : 0f, eased);
        }

        void ApplyMenuMotion(float openAmount)
        {
            if (_regionMenu == null)
                return;

            openAmount = Mathf.Clamp01(openAmount);
            if (_menuGroup == null)
                _menuGroup = _regionMenu.GetComponent<CanvasGroup>();
            if (_menuGroup != null)
            {
                _menuGroup.alpha = openAmount;
                _menuGroup.blocksRaycasts = _menuOpen;
                _menuGroup.interactable = _menuOpen;
            }

            var scale = Mathf.Lerp(0.98f, 1f, openAmount);
            _regionMenu.localScale = new Vector3(scale, scale, 1f);
            _regionMenu.anchoredPosition = _menuRest + new Vector2(0f, (1f - openAmount) * 6f);
            var chevron = _regionChip != null ? _regionChip.transform.Find("Chevron") as RectTransform : null;
            if (chevron != null)
                chevron.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, 180f, openAmount));
            // The open chip is "selected and live": its line turns cyan.
            var line = _regionChip != null ? _regionChip.transform.Find("Face/Glass/Line") : null;
            var lineImage = line != null ? line.GetComponent<Image>() : null;
            if (lineImage != null)
                lineImage.color = Color.Lerp(MapHudPalette.Line, MapHudPalette.Cyan, openAmount);
        }

        /// <summary>
        /// The player's choice from the region menu. v2.0 opens Türkiye only (owner, 21 Dec): a locked region leaves
        /// the map, the chosen region and the open menu as they are and shows "Yakında açılacak" beside its row for
        /// <see cref="RegionToastSeconds"/>. Türkiye goes on to <see cref="SelectRegion"/>. True when the map changed
        /// region or was reframed.
        /// </summary>
        public bool ChooseRegion(int index)
        {
            if (index < 0 || index >= MapContent.RegionViews.Length)
                return false;
            if (MapLockedRegions.IsRegionLocked(index))
            {
                ShowRegionLocked(index);
                return false;
            }

            HideRegionToast();
            return SelectRegion(index);
        }

        void ChooseRegionRow(int index)
        {
            ChooseRegion(index);
        }

        /// <summary>True while the "Opening soon" notice shows beside a locked row.</summary>
        public bool RegionLockedNoticeShowing => _regionToast != null && _regionToast.gameObject.activeSelf;

        /// <summary>The notice's text as shown (the localized <see cref="MapContent.LockedOpensSoon"/>).</summary>
        public string RegionLockedNoticeText => _regionToastText != null ? _regionToastText.text : string.Empty;

        void ShowRegionLocked(int index)
        {
            if (_regionToast == null || _regionMenu == null)
                return;

            if (_regionToastText.text != _regionOpensSoon)
                _regionToastText.text = _regionOpensSoon;
            var scale = MapHudLayout.CanvasScale(_width, _height);
            if (scale < 0.0001f)
                scale = 1f;

            // Beside the row: to the menu's right where the notice fits inside the safe area, else to its left, else
            // over the row's own right end. Its centre follows the row as the list is scrolled now.
            LayoutRebuilder.ForceRebuildLayoutImmediate(_regionToast);
            var toastScreen = LayoutUtility.GetPreferredWidth(_regionToast) * scale;
            var gap = 6f;
            var row = _regionRows[index] != null ? (RectTransform)_regionRows[index].transform : null;
            var rowHeight = row != null ? row.rect.height : 0f;
            var scrolled = _regionContent != null ? _regionContent.anchoredPosition.y : 0f;
            var y = -(4f + rowHeight * (index + 0.5f)) + scrolled;
            var menuHeight = _regionMenu.rect.height;
            y = Mathf.Clamp(y, -menuHeight + 4f, -4f);
            var safe = _layoutSafe.width > 1f ? _layoutSafe : new Rect(0f, 0f, _width, _height);
            if (_menuScreen.xMax + gap * scale + toastScreen <= safe.xMax - 8f)
                Anchor(_regionToast, new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(gap, y));
            else if (_menuScreen.xMin - gap * scale - toastScreen >= safe.xMin + 8f)
                Anchor(_regionToast, new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(-gap, y));
            else
                Anchor(_regionToast, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-8f, y));
            _regionToast.SetAsLastSibling();
            if (!_regionToast.gameObject.activeSelf)
                _regionToast.gameObject.SetActive(true);
            _regionToastGroup.alpha = 1f;
            _regionToastLeft = RegionToastSeconds;
        }

        static void Anchor(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
        }

        void HideRegionToast()
        {
            _regionToastLeft = 0f;
            if (_regionToast != null && _regionToast.gameObject.activeSelf)
                _regionToast.gameObject.SetActive(false);
        }

        /// <summary>Counts the notice down and fades it in its last 0.35 s, as the map's lock tag does. No allocation.</summary>
        internal void TickRegionToast(float seconds)
        {
            if (_regionToastLeft <= 0f)
                return;

            _regionToastLeft -= seconds;
            if (_regionToastLeft <= 0f)
            {
                HideRegionToast();
                return;
            }

            if (_regionToastGroup != null)
                _regionToastGroup.alpha = Mathf.Clamp01(_regionToastLeft / 0.35f);
        }

        /// <summary>
        /// Focuses a region whatever its lock: the camera's own path, for tests and the editor capture tool. The
        /// player's row goes through <see cref="ChooseRegion"/>, which keeps locked regions shut.
        /// </summary>
        public bool SelectRegion(int index)
        {
            if (index < 0 || index >= MapContent.RegionViews.Length)
                return false;

            EnsureRig();
            if (_rig == null)
                return false;

            if (index != _region && _state != PanelState.Closed && !ManagementOpen)
                CloseContext();

            if (index == 0)
                _rig.FocusWorld();
            else if (index == 1)
                _rig.FocusTurkey();
            else
                _rig.FocusRegion((MapScope)index);
            _region = index;
            AppNavigation.RememberRegion(index);
            CloseRegionMenu();
            PaintRegion();
            return true;
        }

        /// <summary>
        /// Test seam: the region names, the locked rows' tag and the locked notice as one language would give them,
        /// laid out again at once (the localized copy arrives later in edit mode).
        /// </summary>
        internal void PreviewRegionCopy(string[] names, string soon, string opensSoon)
        {
            for (var i = 0; names != null && i < names.Length && i < _regionNames.Length; i++)
                _regionNames[i] = names[i] ?? string.Empty;
            _regionSoonShort = soon ?? string.Empty;
            _regionOpensSoon = opensSoon ?? string.Empty;
            if (_regionToastText != null)
                _regionToastText.text = _regionOpensSoon;
            if (_regionLaidOut && _width > 0 && _height > 0)
                PlaceRegion(_metrics, _brandEnd, 0f, MapHudLayout.CanvasScale(_width, _height), _layoutSafe);
            else
                PaintRegion();
        }

        internal void PreviewRegionLabel(string label)
        {
            if (_regionLabel != null && _regionLabel.text != label)
                _regionLabel.text = label ?? string.Empty;
            FitChip(label ?? string.Empty);
            FitMenu();
        }

        void FitChip(string label)
        {
            if (_regionChip == null || _regionLabel == null || _metrics.Header.width < 1f)
                return;

            _regionLabel.text = label;
            PlaceRegionChip();
            PlaceHud();
        }

        void PaintRegion()
        {
            var label = _region >= 0 && _region < _regionNames.Length ? _regionNames[_region] : string.Empty;
            if (_regionLabel != null && _regionLabel.text != label)
                _regionLabel.text = label;
            FitChip(label);
            FitMenu();

            for (var i = 0; i < _regionRows.Length; i++)
            {
                var button = _regionRows[i];
                if (button == null)
                    continue;

                var selected = i == _region;
                var locked = MapLockedRegions.IsRegionLocked(i);
                var image = button.GetComponent<Image>();
                if (image != null)
                    image.color = selected ? MapHudPalette.CyanFill : new Color(1f, 1f, 1f, 0f);
                var active = button.transform.Find("Active");
                if (active != null && active.gameObject.activeSelf != selected)
                    active.gameObject.SetActive(selected);
                var name = FindText(button.transform, "Name");
                if (name != null)
                {
                    var value = i < _regionNames.Length ? _regionNames[i] : string.Empty;
                    if (name.text != value)
                        name.text = value;
                    // The shown region is the selected, live one: ink and the heavier weight; the rest stay quiet.
                    // A locked region is quieter still (owner, 21 Dec): muted ink, a lock and "Yakında".
                    name.color = selected ? MapHudPalette.Ink : locked ? MapHudPalette.InkMuted : MapHudPalette.InkSecondary;
                    name.font = selected ? UiFonts.SemiBold : UiFonts.Regular;
                }

                PaintLock(button.transform, name, locked);
            }
        }

        /// <summary>
        /// A locked row's right end: "Yakında" (<see cref="MapContent.LockedSoonShort"/>) in the muted ink at 80 % of the
        /// menu's type, the Material Symbols lock before it, and the name kept clear of both. An open row shows neither.
        /// </summary>
        void PaintLock(Transform row, Text name, bool locked)
        {
            var soon = FindText(row, "Soon");
            var lockIcon = row.Find("Lock") as RectTransform;
            var showSoon = locked && !string.IsNullOrEmpty(_regionSoonShort);
            if (soon != null)
            {
                if (soon.gameObject.activeSelf != showSoon)
                    soon.gameObject.SetActive(showSoon);
                if (showSoon)
                {
                    if (soon.text != _regionSoonShort)
                        soon.text = _regionSoonShort;
                    var soonFont = Mathf.Max(10, Mathf.RoundToInt(_rowFont * MapCommandLayout.RegionSoonShare));
                    if (soon.fontSize != soonFont)
                        soon.fontSize = soonFont;
                    soon.color = MapHudPalette.InkMuted;
                    soon.font = UiFonts.Regular;
                    soon.rectTransform.offsetMax = new Vector2(_rowTextPad, 0f);
                }
            }

            if (lockIcon != null && lockIcon.gameObject.activeSelf != locked)
                lockIcon.gameObject.SetActive(locked);
            var cluster = 0f;
            if (locked)
            {
                var soonWidth = showSoon && soon != null ? soon.preferredWidth : 0f;
                var gap = _rowFont * MapCommandLayout.RegionLockGapShare;
                var icon = _rowFont * MapCommandLayout.RegionLockShare;
                if (lockIcon != null)
                {
                    lockIcon.sizeDelta = new Vector2(icon, icon);
                    lockIcon.anchoredPosition = new Vector2(_rowTextPad - (soonWidth > 0f ? soonWidth + gap : 0f), 0f);
                }

                cluster = icon + gap + (soonWidth > 0f ? soonWidth + gap : 0f);
            }

            if (name != null)
            {
                var offset = new Vector2(_rowTextPad - cluster, 0f);
                if (name.rectTransform.offsetMax != offset)
                    name.rectTransform.offsetMax = offset;
            }
        }

        static void Motif(Transform parent, string name, Color color, float size)
        {
            var mark = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            mark.hideFlags = HideFlags.DontSave;
            mark.transform.SetParent(parent, false);
            var rect = (RectTransform)mark.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(12f, 0f);
            var image = mark.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        static void PlaceMark(RectTransform parent, string name, float x, float size, float y)
        {
            if (parent == null)
                return;

            var mark = parent.Find(name) as RectTransform;
            if (mark == null)
                return;

            mark.anchorMin = new Vector2(0f, 0.5f);
            mark.anchorMax = new Vector2(0f, 0.5f);
            mark.pivot = new Vector2(0f, 0.5f);
            mark.sizeDelta = new Vector2(size, size);
            mark.anchoredPosition = new Vector2(x, y);
        }

        void BuildRailScroll()
        {
            var viewport = new GameObject("RailViewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            viewport.hideFlags = HideFlags.DontSave;
            viewport.transform.SetParent(_rail, false);
            _railViewport = (RectTransform)viewport.transform;
            var hit = viewport.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            var content = new GameObject("RailContent", typeof(RectTransform));
            content.hideFlags = HideFlags.DontSave;
            content.transform.SetParent(_railViewport, false);
            _railContent = (RectTransform)content.transform;
            _railContent.anchorMin = new Vector2(0f, 1f);
            _railContent.anchorMax = new Vector2(0f, 1f);
            _railContent.pivot = new Vector2(0f, 1f);

            _railScroll = _rail.gameObject.AddComponent<ScrollRect>();
            _railScroll.viewport = _railViewport;
            _railScroll.content = _railContent;
            _railScroll.horizontal = false;
            _railScroll.vertical = true;
            _railScroll.movementType = ScrollRect.MovementType.Clamped;
            _railScroll.inertia = true;
            _railScroll.decelerationRate = 0.12f;
            _railScroll.scrollSensitivity = 18f;
            var bar = new GameObject("RailScroll", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Scrollbar));
            bar.hideFlags = HideFlags.DontSave;
            bar.transform.SetParent(_rail, false);
            var barImage = bar.GetComponent<Image>();
            barImage.color = new Color(MapHudPalette.Accent.r, MapHudPalette.Accent.g, MapHudPalette.Accent.b, 0.16f);
            barImage.raycastTarget = false;
            _railBar = bar.GetComponent<Scrollbar>();
            var barRect = (RectTransform)bar.transform;
            barRect.anchorMin = new Vector2(1f, 0f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(1f, 0.5f);
            barRect.sizeDelta = new Vector2(4f, 0f);
            barRect.anchoredPosition = new Vector2(-2f, 0f);
            var thumb = new GameObject("Thumb", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            thumb.hideFlags = HideFlags.DontSave;
            thumb.transform.SetParent(bar.transform, false);
            var thumbImage = thumb.GetComponent<Image>();
            thumbImage.color = MapHudPalette.Accent;
            thumbImage.raycastTarget = false;
            var thumbRect = (RectTransform)thumb.transform;
            thumbRect.anchorMin = Vector2.zero;
            thumbRect.anchorMax = Vector2.one;
            thumbRect.offsetMin = new Vector2(1f, 1f);
            thumbRect.offsetMax = new Vector2(-1f, -1f);
            _railBar.handleRect = thumbRect;
            _railBar.targetGraphic = thumbImage;
            _railBar.direction = Scrollbar.Direction.BottomToTop;
            _railBar.interactable = false;
            _railScroll.verticalScrollbar = null;
            _railScroll.horizontalScrollbar = null;
            _railScroll.onValueChanged.AddListener(OnRailScrolled);
            bar.SetActive(false);
            WireRailDrag();
            if (!_railPinned)
            {
                Canvas.willRenderCanvases += PinRailOnCanvas;
                _railPinned = true;
            }
        }

        void ShowRailRows(bool futureModes)
        {
            if (_future != null)
                _future.gameObject.SetActive(true);

            for (var i = 0; i < _moduleButtons.Length; i++)
            {
                if (_moduleButtons[i] == null)
                    continue;

                var shown = !MapModuleIds.IsTabbed(i) && (i == MapModuleIds.FirstVisibleRail || futureModes);
                if (_moduleButtons[i].gameObject.activeSelf != shown)
                    _moduleButtons[i].gameObject.SetActive(shown);
            }
        }

        void PlaceRail(MapCommandLayout.Metrics metrics, float leftPad, float scale)
        {
            if (_rail == null || _railViewport == null || _railContent == null)
                return;

            var icon = MapCommandLayout.RailIconPixels(metrics.FontPixels) / scale;
            var gapPixels = MapCommandLayout.RailRowGap(metrics.FontPixels);
            var gap = gapPixels / scale;
            var rowHeight = MapCommandLayout.RailRowPixels(metrics.FontPixels, _width, _height) / scale;
            var width = Mathf.Max(44f, metrics.Rail.width / scale - leftPad);
            var viewportHeight = Mathf.Max(rowHeight, _rail.sizeDelta.y);
            var count = MapModuleIds.VisibleRailCount;
            var iconGap = MapCommandLayout.RailIconLabelGap(metrics.FontPixels) / scale;
            var labelBlock = MapCommandLayout.RailLabelBlock(metrics.FontPixels) / scale;
            var keep = _railLaidOut ? _railNormalized : 1f;
            var rowsHeight = MapCommandLayout.RailContentHeight(metrics.FontPixels, count, gapPixels, _width, _height) / scale;
            var overflow = rowsHeight > viewportHeight + 1f;
            var edgeInset = overflow
                ? 2f / Mathf.Max(0.01f, scale)
                : 8f / Mathf.Max(0.01f, scale);
            var topInset = overflow
                ? edgeInset
                : MapCommandLayout.RailContentTopInset(viewportHeight, rowsHeight, edgeInset);
            var bottomInset = overflow ? edgeInset : topInset;
            var contentHeight = rowsHeight + topInset + bottomInset;

            _railViewport.anchorMin = new Vector2(0f, 1f);
            _railViewport.anchorMax = new Vector2(0f, 1f);
            _railViewport.pivot = new Vector2(0f, 1f);
            _railViewport.sizeDelta = new Vector2(width, viewportHeight);
            _railViewport.anchoredPosition = new Vector2(leftPad, 0f);

            _railContent.sizeDelta = new Vector2(width, contentHeight);
            var scroll = contentHeight > viewportHeight + 1f;

            if (_future != null)
            {
                _future.anchorMin = new Vector2(0f, 1f);
                _future.anchorMax = new Vector2(0f, 1f);
                _future.pivot = new Vector2(0f, 1f);
                _future.sizeDelta = new Vector2(width, contentHeight);
                _future.anchoredPosition = Vector2.zero;
            }

            var ordinal = 0;
            for (var i = 0; i < MapContent.FutureModes.Length; i++)
            {
                // Tabbed rows are hidden but keep their inner frames, so they stay consistent if shown again.
                var tabbed = MapModuleIds.IsTabbed(i);
                PlaceRailRow(
                    _future.Find("Mode" + i) as RectTransform,
                    0f,
                    tabbed ? 0f : -(topInset + ordinal * (rowHeight + gap)),
                    width,
                    rowHeight,
                    icon,
                    labelBlock,
                    iconGap,
                    MapModuleIds.IsTransport(i));
                if (!tabbed)
                    ordinal++;
            }

            if (_railScroll == null)
                return;

            _railScroll.horizontal = false;
            _railScroll.vertical = scroll;
            _railLaidOut = true;
            _railNormalized = scroll ? Mathf.Clamp01(keep) : 1f;
            if (_railBar != null)
            {
                if (_railBar.gameObject.activeSelf != scroll)
                    _railBar.gameObject.SetActive(scroll);
                if (scroll)
                    _railBar.size = Mathf.Clamp01(viewportHeight / Mathf.Max(0.01f, contentHeight));
            }

            PinRailScroll();
        }

        void PinRailOnCanvas()
        {
            if (!_railDragging && (_railScroll == null || _railScroll.velocity.sqrMagnitude < 1f))
                PinRailScroll();
        }

        void PinRailScroll()
        {
            if (_railContent == null || _railViewport == null)
                return;

            var hidden = Mathf.Max(0f, _railContent.rect.height - _railViewport.rect.height);
            if (_railScroll != null && !_railScroll.vertical)
                hidden = 0f;
            var y = (1f - Mathf.Clamp01(_railNormalized)) * hidden;
            _railContent.anchoredPosition = new Vector2(0f, y);
            if (_railScroll != null)
                _railScroll.StopMovement();
            if (_railBar != null && _railBar.gameObject.activeSelf)
                _railBar.SetValueWithoutNotify(Mathf.Clamp01(_railNormalized));
        }

        void WireRailDrag()
        {
            if (_railViewport == null)
                return;

            var trigger = _railViewport.GetComponent<EventTrigger>() ?? _railViewport.gameObject.AddComponent<EventTrigger>();
            trigger.triggers.Clear();
            var begin = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
            begin.callback.AddListener(_ => _railDragging = true);
            trigger.triggers.Add(begin);
            var end = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            end.callback.AddListener(_ => _railDragging = false);
            trigger.triggers.Add(end);
        }

        void OnRailScrolled(Vector2 value)
        {
            if (!_applying)
                _railNormalized = Mathf.Clamp01(value.y);
            if (_railBar != null && _railBar.gameObject.activeSelf)
                _railBar.SetValueWithoutNotify(Mathf.Clamp01(_railNormalized));
        }

        void WireRailTap(Button button, int slot)
        {
            button.onClick.RemoveAllListeners();
            if (!MapModuleIds.IsTransport(slot))
                button.onClick.AddListener(() => ShowModule(slot));
            var trigger = button.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = button.gameObject.AddComponent<EventTrigger>();
            trigger.triggers.Clear();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(data =>
            {
                var pointer = data as PointerEventData;
                if (pointer == null || pointer.button != PointerEventData.InputButton.Left || pointer.dragging)
                    return;
                if (!MapModuleIds.IsTransport(slot))
                    ShowModule(slot);
            });
            trigger.triggers.Add(entry);
        }

        static void ApplyScroll(ScrollRect scroll, float verticalNormalized)
        {
            if (scroll == null || !scroll.vertical)
                return;

            scroll.verticalNormalizedPosition = Mathf.Clamp01(verticalNormalized);
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(verticalNormalized);
            Canvas.ForceUpdateCanvases();
        }

        static void PlaceRailRow(
            RectTransform row,
            float x,
            float y,
            float width,
            float height,
            float icon,
            float labelBlock,
            float iconGap,
            bool comingSoon)
        {
            if (row == null)
                return;

            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(0f, 1f);
            row.pivot = new Vector2(0f, 1f);
            row.sizeDelta = new Vector2(width, height);
            row.anchoredPosition = new Vector2(x, y);
            var frames = MapCommandLayout.RailFrames(width, height, icon, labelBlock, iconGap, comingSoon, 0.5f);
            PlaceRailItem(row.Find("Icon") as RectTransform, frames.Icon, width);
            var status = row.Find("Status") as RectTransform;
            if (status != null)
            {
                status.gameObject.SetActive(comingSoon);
                if (comingSoon)
                    PlaceRailItem(status, frames.Status, width);
            }

            PlaceRailItem(row.Find("Label") as RectTransform, frames.Label, width);
        }

        static void PlaceRailItem(RectTransform item, Rect frame, float rowWidth)
        {
            if (item == null)
                return;
            item.anchorMin = new Vector2(0.5f, 1f);
            item.anchorMax = new Vector2(0.5f, 1f);
            item.pivot = new Vector2(0.5f, 1f);
            item.sizeDelta = frame.size;
            item.anchoredPosition = new Vector2(frame.center.x - rowWidth * 0.5f, -frame.yMin);
            var text = item.GetComponent<Text>();
            if (text != null)
            {
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        void FitMenu()
        {
            if (_regionMenu == null || _metrics.Header.width < 1f)
                return;

            var screenWidth = _metrics.Header.xMax;
            var screenHeight = _metrics.Header.yMax;
            var scale = MapHudLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;
            var typePixels = MapCommandLayout.MenuTypePixels(screenWidth, screenHeight);
            var screen = MapCommandLayout.RegionMenuWidth(typePixels, MapCommandLayout.PointScale(screenWidth, screenHeight), _regionNames, _regionSoonShort);
            var chip = _regionChip != null ? ((RectTransform)_regionChip.transform).sizeDelta.x * scale : 0f;
            if (screen < chip)
                screen = chip;
            var canvas = screen / scale;
            var maxScreen = _layoutSafe.width > 1f ? Mathf.Max(96f, _layoutSafe.width - 16f) : screen;
            if (screen > maxScreen)
            {
                screen = maxScreen;
                canvas = screen / scale;
            }

            if (Mathf.Abs(_regionMenu.sizeDelta.x - canvas) > 0.5f)
                _regionMenu.sizeDelta = new Vector2(canvas, _regionMenu.sizeDelta.y);
            var menuRight = _menuRest.x * scale + screen;
            var limit = _layoutSafe.xMax - 8f;
            if (_layoutSafe.width > 1f && menuRight > limit)
            {
                var shift = (menuRight - limit) / scale;
                _menuRest.x -= shift;
                if (!_menuAnimating)
                    _regionMenu.anchoredPosition = new Vector2(_regionMenu.anchoredPosition.x - shift, _regionMenu.anchoredPosition.y);
            }
        }

        static bool IsRegionMenuText(Text text)
        {
            if (text == null || text.name != "Name")
                return false;

            var parent = text.transform.parent;
            if (parent == null)
                return false;

            if (parent.name == "RegionChip")
                return true;

            return parent.name.Length == 7 && parent.name.StartsWith("Region");
        }

        static bool IsRailLabel(Text text)
        {
            var parent = text != null ? text.transform.parent : null;
            if (parent == null || text.name != "Label")
                return false;

            return parent.name.Length == 5 && parent.name.StartsWith("Mode");
        }

        /// <summary>
        /// True for a text of Settings, its account dialogs or the guide: they open on the root canvas, which is this
        /// shell only where the shell is the canvas itself (Edit Mode fixtures; in the game the shell is a child of it).
        /// </summary>
        bool OnRootOverlay(Text text)
        {
            var item = text.transform;
            while (item.parent != null && item.parent != transform)
                item = item.parent;
            return item.parent == transform && (item.TryGetComponent<AppSettingsPanel>(out _) || item.TryGetComponent<AccountSignInPanel>(out _)
                || item.TryGetComponent<AccountDeletePanel>(out _) || item.TryGetComponent<AppTutorial>(out _)
                || item.TryGetComponent<MapRoadDecisionStrip>(out _) || item.TryGetComponent<MapRoadMomentStrip>(out _)
                || item.TryGetComponent<MapArrivalStrip>(out _) || item.TryGetComponent<MapGoalCard>(out _)
                || item.TryGetComponent<MapRoadTrafficCard>(out _));
        }

        static bool IsRailStatus(Text text)
        {
            var parent = text != null ? text.transform.parent : null;
            if (parent == null || text.name != "Status")
                return false;

            return parent.name.Length == 5 && parent.name.StartsWith("Mode");
        }

        static int RailLabelCanvas(MapCommandLayout.Metrics metrics, float scale)
        {
            return Mathf.Max(10, Mathf.RoundToInt(MapCommandLayout.RailLabelPixels(metrics.FontPixels) / Mathf.Max(0.01f, scale)));
        }

        static int RailSoonCanvas(MapCommandLayout.Metrics metrics, float scale, float budget)
        {
            var size = Mathf.Max(9, Mathf.RoundToInt(MapCommandLayout.RailStatusPixels(metrics.FontPixels) / Mathf.Max(0.01f, scale)));
            if (budget < 8f)
                budget = metrics.Rail.width / Mathf.Max(0.01f, scale) - 8f;
            while (size > 9 && MapCommandLayout.TextWidth(MapCommandLayout.LongestSoon, size) > budget)
                size--;
            return size;
        }

        void ShortenRail(MapCommandLayout.Metrics metrics, Rect safe, float scale)
        {
            var screenHeight = MapCommandLayout.RailRowPixels(metrics.FontPixels) + 8f;
            if (screenHeight >= metrics.Rail.height - 1f)
                return;

            var top = metrics.Rail.yMax;
            PlaceRect(
                _rail,
                new Rect(metrics.Rail.x, top - screenHeight, metrics.Rail.width, screenHeight),
                safe,
                scale);
        }

        RectTransform EdgeFill(string name)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(transform, false);
            var image = item.GetComponent<Image>();
            image.color = Surface;
            image.raycastTarget = false;
            return (RectTransform)item.transform;
        }

        static void PlaceBleed(RectTransform rect, Rect screen, Rect origin, float scale)
        {
            if (rect == null)
                return;

            rect.gameObject.SetActive(screen.width > 0.5f && screen.height > 0.5f);
            PlaceRect(rect, screen, origin, scale);
        }

        static void PlaceRect(RectTransform rect, Rect screen, Rect origin, float scale)
        {
            if (rect == null)
                return;

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2((screen.x - origin.xMin) / scale, (screen.y - origin.yMin) / scale);
            rect.sizeDelta = new Vector2(screen.width / scale, screen.height / scale);
        }

        sealed class Binding
        {
            readonly MapCommandShell _owner;
            readonly LocalizedString _source;
            readonly Text _target;
            readonly System.Action<string> _extra;
            bool _subscribed;

            public Binding(MapCommandShell owner, string table, string key, Text target, System.Action<string> extra)
            {
                _owner = owner;
                _source = new LocalizedString(table, key);
                _target = target;
                _extra = extra;
            }

            public void Subscribe()
            {
                if (_subscribed)
                    return;

                _source.StringChanged += OnChanged;
                _subscribed = true;
            }

            public void Unsubscribe()
            {
                if (!_subscribed)
                    return;

                _source.StringChanged -= OnChanged;
                _subscribed = false;
            }

            public void Dispose()
            {
                Unsubscribe();
                ((System.IDisposable)_source).Dispose();
            }

            void OnChanged(string value)
            {
                if (_owner == null)
                    return;

                var text = value ?? string.Empty;
                if (_target != null)
                    _target.text = text;
                _extra?.Invoke(text);
            }
        }
    }

    /// <summary>
    /// The operation strip's "Origin → Destination  ETA" line, built once per change. The strip is
    /// presented every frame, so the line is cached instead of concatenated (and collected) each frame.
    /// </summary>
    internal sealed class MapStripRouteLine
    {
        string _origin;
        string _destination;
        string _arrival;
        string _line;

        /// <summary>Times the line was built (tests: the same route builds once).</summary>
        internal int Builds { get; private set; }

        public string Get(string origin, string destination, string arrival)
        {
            origin = origin ?? string.Empty;
            destination = destination ?? string.Empty;
            arrival = arrival ?? string.Empty;
            if (_line != null
                && string.Equals(origin, _origin, System.StringComparison.Ordinal)
                && string.Equals(destination, _destination, System.StringComparison.Ordinal)
                && string.Equals(arrival, _arrival, System.StringComparison.Ordinal))
                return _line;

            _origin = origin;
            _destination = destination;
            _arrival = arrival;
            var route = origin + " → " + destination;
            _line = arrival.Length > 0 ? route + "  " + arrival : route;
            Builds++;
            return _line;
        }
    }
}
