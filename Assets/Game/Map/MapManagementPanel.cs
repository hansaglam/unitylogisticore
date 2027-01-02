using System.Collections.Generic;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// One reusable landscape management overlay. No gameplay data, no fake assets.
    /// In play each of its four screens (Fleet, Jobs, Warehouses, Deliveries) is made the first time it is shown,
    /// in the same frame, so opening the map does not pay for screens that stay closed. The reads those screens
    /// used to ask for when the map opened are still asked for then (<see cref="AskReads"/>). In Edit Mode all
    /// four are made with the panel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapManagementPanel : MonoBehaviour
    {
        /// <summary>
        /// The panel's backdrop, fully opaque (owner fb8 3): map names, roads and markers never show through the
        /// Contracts list or the job detail, compact or expanded.
        /// </summary>
        internal static readonly Color Surface = new Color(0.027f, 0.055f, 0.094f, 1f);
        static readonly Color Raised = new Color(0.055f, 0.102f, 0.138f, 1f);

        RectTransform _blocker;
        RectTransform _panel;
        Button _close;
        Button _expand;
        Button _chip;
        RectTransform _menu;
        readonly Button[] _choices = new Button[5];
        Text _title;
        Text _body;
        Text _expandLabel;
        Text _chipLabel;
        Image _expandIcon;
        Image _closeIcon;
        RectTransform _expandFace;
        RectTransform _closeFace;
        /// <summary>The module button's title ("Jobs"); tests read its place and type.</summary>
        internal Text SwitchLabel => _chipLabel;
        float _faceUnit;
        bool _built;
        bool _listening;
        bool _menuOpen;
        bool _expanded;
        bool _shownOnce;
        float _placedWidth;
        float _placedHeight;
        float _placedScale = 1f;
        MapCommandLayout.Metrics _placedMetrics;
        Rect _placedFrame;
        MapModule _module = MapModule.Fleet;
        MapFleetView _fleet;
        MapJobsView _jobs;
        MapWarehouseView _warehouses;
        MapRoadDeliveryView _road;
        readonly List<CopyBind> _binds = new List<CopyBind>(16);
        readonly string[] _titles = new string[5];
        readonly string[] _bodies = new string[5];
        string _expandCopy = string.Empty;
        float _chipWidth;
        bool _switchHidden;
        string _collapseCopy = string.Empty;

        public MapModule Module => _module;
        public bool Expanded => _expanded;
        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;
        public bool MenuOpen => _menuOpen;
        public Button CloseButton => _close;
        public Button ExpandButton => _expand;
        public Button SwitchButton => _chip;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public string ExpandText => string.Empty;
        public string ExpandAccessName => _expanded ? _collapseCopy : _expandCopy;
        public Sprite ExpandSprite => _expandIcon != null ? _expandIcon.sprite : null;
        public Sprite CloseSprite => _closeIcon != null ? _closeIcon.sprite : null;
        public float CloseIconAlpha => _closeIcon != null ? _closeIcon.color.a : 0f;
        public Button[] ModuleChoices => _choices;

        /// <summary>Rows in the module menu: every rail slot except the retired market slot.</summary>
        public static int VisibleChoiceCount => 4;
        public RectTransform PanelRect => _panel;
        public RectTransform BlockerRect => _blocker;
        /// <summary>The four screens. Reading one makes it if it has not been shown yet.</summary>
        public MapFleetView Fleet => _fleet != null ? _fleet : MakeFleet();
        public MapJobsView Jobs => _jobs != null ? _jobs : MakeJobs();
        public MapWarehouseView Warehouses => _warehouses != null ? _warehouses : MakeWarehouses();
        public MapRoadDeliveryView Road => _road != null ? _road : MakeRoad();

        /// <summary>The same screens without making them: null until first shown.</summary>
        internal MapFleetView FleetIfMade => _fleet;
        internal MapJobsView JobsIfMade => _jobs;
        internal MapWarehouseView WarehousesIfMade => _warehouses;
        internal MapRoadDeliveryView RoadIfMade => _road;

        /// <summary>True in play: a screen is made when first shown. False in Edit Mode: all four come with the panel.</summary>
        static bool MakesScreensOnDemand => Application.isPlaying;

        public static MapManagementPanel Attach(MapCommandShell shell)
        {
            if (shell == null)
                return null;

            var existing = shell.GetComponentInChildren<MapManagementPanel>(true);
            if (existing != null)
                return existing;

            var item = new GameObject("ManagementRoot", typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(shell.transform, false);
            var view = item.AddComponent<MapManagementPanel>();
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
            Hook();
            Subscribe();
        }

        void OnDisable()
        {
            Unhook();
            Unsubscribe();
        }

        void OnDestroy()
        {
            for (var i = 0; i < _binds.Count; i++)
                _binds[i].Dispose();
            _binds.Clear();
        }

        public void Show(MapModule module)
        {
            if (module == MapModule.None || MapModuleIds.IsRetired(module))
            {
                Hide();
                return;
            }

            BuildIfNeeded();
            Hook();
            _module = module;
            gameObject.SetActive(true);
            if (_panel != null)
                _panel.gameObject.SetActive(true);
            if (!_shownOnce)
            {
                _shownOnce = true;
                // The first opening used to wake all four screens, and each asked for its read.
                if (MakesScreensOnDemand)
                    AskReads();
            }

            CloseMenu();
            Present();
        }

        public void Hide()
        {
            _module = MapModule.None;
            _expanded = false;
            _menuOpen = false;
            if (_menu != null)
                _menu.gameObject.SetActive(false);
            if (_panel != null)
                _panel.gameObject.SetActive(false);
            if (_blocker != null)
                _blocker.gameObject.SetActive(false);
        }

        public void SetExpanded(bool expanded)
        {
            _expanded = expanded;
            CloseMenu();
            Present();
        }

        public void ToggleExpanded()
        {
            SetExpanded(!_expanded);
        }

        public void ToggleMenu()
        {
            if (!IsOpen)
                return;

            _menuOpen = !_menuOpen;
            if (_menu != null)
                _menu.gameObject.SetActive(_menuOpen);
            Present();
        }

        public void Choose(int index)
        {
            if (!MapModuleIds.TryFromRail(index, out var module) || MapModuleIds.IsRetired(module))
                return;

            var shell = GetComponentInParent<MapCommandShell>();
            if (shell != null)
            {
                shell.OpenManagement(module);
                return;
            }

            _module = module;
            CloseMenu();
            Present();
        }

        public void Place(MapCommandLayout.Metrics metrics, float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            var origin = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, screenWidth, screenHeight)
                : safeArea;
            var scale = MapHudLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;

            var touch = MapCommandLayout.TouchPixels(screenWidth, screenHeight);
            var open = IsOpen && _module != MapModule.None;
            _placedWidth = screenWidth;
            _placedHeight = screenHeight;
            _placedScale = scale;
            _placedMetrics = metrics;
            if (_blocker != null)
            {
                _blocker.gameObject.SetActive(open && _expanded);
                if (open && _expanded)
                    MapManagementLayout.Place(_blocker, MapManagementLayout.Blocker(metrics.Viewport), origin, scale);
            }

            if (_panel == null)
                return;

            _panel.gameObject.SetActive(open);
            if (!open)
                return;

            var frame = _expanded
                ? MapManagementLayout.Expanded(metrics.Viewport, metrics.FontPixels)
                : MapManagementLayout.Compact(metrics.Viewport, metrics.FontPixels, touch);
            _placedFrame = frame;
            MapManagementLayout.Place(_panel, frame, origin, scale);
            PlaceChrome(metrics, scale, touch, screenWidth, screenHeight);
            PlaceFleet(metrics, scale, touch);
            PlaceJobs(metrics, scale, touch);
            PlaceWarehouses(metrics, scale, touch);
            PlaceRoad(metrics, scale, touch);
            RaiseChrome();
        }

        public float PlacedCanvasScale => _placedScale;

        /// <summary>The open panel's last frame in screen pixels (the map viewport, or part of it).</summary>
        internal Rect PlacedScreenFrame => IsOpen ? _placedFrame : default;

        public Rect CloseHitPixels()
        {
            return MapManagementLayout.HitRect((RectTransform)_close.transform, _placedScale);
        }

        public Rect ExpandHitPixels()
        {
            return MapManagementLayout.HitRect((RectTransform)_expand.transform, _placedScale);
        }

        public Rect ChipHitPixels()
        {
            return MapManagementLayout.HitRect((RectTransform)_chip.transform, _placedScale);
        }

        public Rect ChoiceHitPixels(int index)
        {
            if (index < 0 || index >= _choices.Length || _choices[index] == null)
                return default;

            return MapManagementLayout.HitRect((RectTransform)_choices[index].transform, _placedScale);
        }

        public bool ContainsScreenPoint(Vector2 screen)
        {
            if (!IsOpen)
                return false;

            if (_expanded && _blocker != null && _blocker.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(_blocker, screen, null))
                return true;

            return _panel != null && _panel.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(_panel, screen, null);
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

            _blocker = Graphic("ManagementBlocker", transform, OverlayWidgets.PanelBackdrop, true);
            _panel = Graphic("ManagementPanel", transform, Surface, true);
            MapPanelCover.Mark(_panel);
            Stroke(_panel);
            _title = Label(_panel, "ManagementTitle", font, FontStyle.Bold, MapHudPalette.Text);
            _body = Label(_panel, "ManagementBody", font, FontStyle.Normal, MapHudPalette.TextMuted);
            _close = IconButton(_panel, "ManagementClose", out _closeIcon, out var closeAccess);
            closeAccess.enabled = false;
            _closeIcon.sprite = MapPanelIcons.Get(MapPanelIcons.Close);
            _closeIcon.color = MapHudPalette.Accent;
            _expand = IconButton(_panel, "ManagementExpand", out _expandIcon, out _expandLabel);
            _chip = Action(_panel, "ManagementChip", font, out _chipLabel);
            _chipLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _chipLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _menu = Graphic("ManagementMenu", _panel, Raised, true);
            _menu.gameObject.SetActive(false);
            for (var i = 0; i < _choices.Length; i++)
            {
                _choices[i] = Action(_menu, "ManagementChoice" + i, font, out _);
                var slot = i;
                _choices[i].onClick.AddListener(() => Choose(slot));
            }

            Track(OpsContent.TitleFleet, value => SetTitle(0, value));
            Track(OpsContent.TitleJobs, value => SetTitle(1, value));
            Track(OpsContent.TitleWarehouses, value => SetTitle(2, value));
            Track(OpsContent.TitleRoad, value => SetTitle(4, value));
            Track(OpsContent.BodyFleet, value => _bodies[0] = value);
            Track(OpsContent.BodyJobs, value => _bodies[1] = value);
            Track(OpsContent.BodyWarehouses, value => _bodies[2] = value);
            Track(OpsContent.BodyRoad, value => _bodies[4] = value);
            Track(OpsContent.Expand, value => _expandCopy = value);
            Track(OpsContent.Collapse, value => _collapseCopy = value);
            if (MakesScreensOnDemand)
            {
                // The screens come later; the reads they asked for as the map opened are asked for now.
                AskReads();
            }
            else
            {
                MakeFleet();
                MakeJobs();
                MakeWarehouses();
                MakeRoad();
            }

            // Opening the panel and switching between its tabs fade in (Effects quality Low: at once).
            UiPanelFade.Attach(_panel.gameObject);
            Hide();
        }

        /// <summary>
        /// What the three reading screens ask for when they wake: each read loads once and is tried again only
        /// after an error, so asking here adds no call. Asked when the map opens and when the panel first opens,
        /// the two moments every screen used to wake.
        /// </summary>
        static void AskReads()
        {
            MapFleetStateRead.TryRefresh();
            MapJobsContractsRead.TryRefresh();
            MapRoadDeliveriesRead.TryRefresh();
            // The owned facility (Merkez, the warehouse bonus city): read again when the sign-in read did not land.
            MapFacilityWarehouseRead.TryRefresh();
        }

        MapFleetView MakeFleet()
        {
            if (_fleet == null && _panel != null)
                _fleet = Made(MapFleetView.Attach(_panel), MapModule.Fleet);
            return _fleet;
        }

        MapJobsView MakeJobs()
        {
            if (_jobs == null && _panel != null)
                _jobs = Made(MapJobsView.Attach(_panel), MapModule.Jobs);
            return _jobs;
        }

        MapWarehouseView MakeWarehouses()
        {
            if (_warehouses == null && _panel != null)
                _warehouses = Made(MapWarehouseView.Attach(_panel), MapModule.Warehouses);
            return _warehouses;
        }

        MapRoadDeliveryView MakeRoad()
        {
            if (_road == null && _panel != null)
                _road = Made(MapRoadDeliveryView.Attach(_panel), MapModule.Road);
            return _road;
        }

        /// <summary>
        /// A screen just made: it fades like the others, and one made after the panel was laid out stays under
        /// the panel's own buttons and is on only if it is the screen being shown.
        /// </summary>
        T Made<T>(T view, MapModule module) where T : Component
        {
            if (view == null)
                return null;

            if (MakesScreensOnDemand)
            {
                var shown = IsOpen && _module == module;
                if (view.gameObject.activeSelf != shown)
                    view.gameObject.SetActive(shown);
            }

            UiPanelFade.Attach(view.gameObject);
            if (MakesScreensOnDemand)
                RaiseChrome();
            return view;
        }

        void MakeShown()
        {
            if (!IsOpen)
                return;

            switch (_module)
            {
                case MapModule.Fleet:
                    MakeFleet();
                    break;
                case MapModule.Jobs:
                    MakeJobs();
                    break;
                case MapModule.Warehouses:
                    MakeWarehouses();
                    break;
                case MapModule.Road:
                    MakeRoad();
                    break;
            }
        }

        void Hook()
        {
            if (_listening)
                return;

            if (_close != null)
                _close.onClick.AddListener(RequestClose);
            if (_expand != null)
                _expand.onClick.AddListener(RequestExpand);
            if (_chip != null)
                _chip.onClick.AddListener(ToggleMenu);
            _listening = true;
        }

        void Unhook()
        {
            if (!_listening)
                return;

            if (_close != null)
                _close.onClick.RemoveListener(RequestClose);
            if (_expand != null)
                _expand.onClick.RemoveListener(RequestExpand);
            if (_chip != null)
                _chip.onClick.RemoveListener(ToggleMenu);
            _listening = false;
        }

        void RequestClose()
        {
            var shell = GetComponentInParent<MapCommandShell>();
            if (shell != null)
                shell.CloseManagementPanel();
            else
                Hide();
        }

        void RequestExpand()
        {
            var shell = GetComponentInParent<MapCommandShell>();
            if (shell != null)
            {
                // The player folded or unfolded the panel themselves: back no longer returns anywhere special.
                shell.ForgetJobReturn();
                shell.SetManagementExpanded(!_expanded);
            }
            else
                SetExpanded(!_expanded);
        }

        void Subscribe()
        {
            for (var i = 0; i < _binds.Count; i++)
                _binds[i].Subscribe();

            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            LocalizationSettings.SelectedLocaleChanged += OnLocale;
        }

        void Unsubscribe()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            for (var i = 0; i < _binds.Count; i++)
                _binds[i].Unsubscribe();
        }

        /// <summary>Internal for the Edit Mode test, where no OnEnable subscribes it.</summary>
        internal void OnLocale(Locale locale)
        {
            Present();
            PlaceTitleRow();
        }

        /// <summary>
        /// The title row again, for a title whose word changed while its screen is open: what stands beside it (the Fleet
        /// counters, the Jobs job name) starts where the word ends, and only <see cref="Place"/> measured that.
        /// </summary>
        void PlaceTitleRow()
        {
            if (!IsOpen || _panel == null || _placedWidth < 1f || _placedHeight < 1f)
                return;
            var touch = MapCommandLayout.TouchPixels(_placedWidth, _placedHeight);
            PlaceChrome(_placedMetrics, _placedScale, touch, _placedWidth, _placedHeight);
            PlaceFleet(_placedMetrics, _placedScale, touch);
            PlaceJobs(_placedMetrics, _placedScale, touch);
            RaiseChrome();
        }

        static readonly string[] TitleKeys = { OpsContent.TitleFleet, OpsContent.TitleJobs, OpsContent.TitleWarehouses, null, OpsContent.TitleRoad };

        /// <summary>
        /// A module's title in the selected language: read from the loaded table at once, so the title row is never
        /// blank while the bind's first <c>StringChanged</c> is still on its way (the bind only stores the value and
        /// shows nothing until the next <see cref="Present"/>); the bind's value when the table is not loaded yet.
        /// </summary>
        string Title(int index)
        {
            var bound = index >= 0 && index < _titles.Length ? _titles[index] ?? string.Empty : string.Empty;
            var key = index >= 0 && index < TitleKeys.Length ? TitleKeys[index] : null;
            if (string.IsNullOrEmpty(key) || !LocaleService.IsReady)
                return bound;
            var database = LocalizationSettings.StringDatabase;
            var locale = LocalizationSettings.SelectedLocale;
            if (database == null || locale == null)
                return bound;
            var handle = database.GetTableAsync(OpsContent.Table, locale);
            if (!handle.IsDone)
                return bound;
            var table = handle.Result as StringTable;
            var entry = table != null ? table.GetEntry(key) : null;
            var text = entry != null ? entry.GetLocalizedString() : string.Empty;
            return string.IsNullOrWhiteSpace(text) || text.StartsWith("ops.", System.StringComparison.Ordinal) ? bound : text;
        }

        /// <summary>A module's title as it loads: the shown module's title button reads it at once.</summary>
        void SetTitle(int index, string value)
        {
            _titles[index] = value;
            if (_chipLabel == null || MapModuleIds.RailIndex(_module) != index)
                return;
            var title = Title(index);
            if (_chipLabel.text == title)
                return;
            _chipLabel.text = title;
            PlaceTitleRow();
        }

        void Track(string key, System.Action<string> extra)
        {
            _binds.Add(new CopyBind(OpsContent.Table, key, extra));
        }

        void Present()
        {
            var index = MapModuleIds.RailIndex(_module);
            if (index < 0)
                index = 0;

            if (_title != null)
            {
                _title.enabled = false;
                _title.text = string.Empty;
            }
            if (_body != null)
                _body.text = _bodies[index] ?? string.Empty;
            if (_expandLabel != null)
            {
                _expandLabel.enabled = false;
                _expandLabel.text = _expanded ? _collapseCopy : _expandCopy;
            }

            if (_expandIcon != null)
            {
                _expandIcon.sprite = MapPanelIcons.Get(_expanded ? MapPanelIcons.Collapse : MapPanelIcons.Expand);
                _expandIcon.color = MapHudPalette.Accent;
            }

            if (_closeIcon != null)
            {
                _closeIcon.sprite = MapPanelIcons.Get(MapPanelIcons.Close);
                _closeIcon.color = MapHudPalette.Accent;
            }

            if (_chipLabel != null)
                _chipLabel.text = Title(index);
            MakeShown();
            ApplyModuleChrome(_placedScale > 0.0001f ? ChromeTouch(_placedWidth, _placedHeight, _placedScale) : 44f);
            if (_fleet != null)
            {
                var fleet = _module == MapModule.Fleet && IsOpen;
                _fleet.gameObject.SetActive(fleet);
                if (fleet)
                    _fleet.Refresh();
            }

            if (_jobs != null)
            {
                var jobs = _module == MapModule.Jobs && IsOpen;
                _jobs.gameObject.SetActive(jobs);
                if (jobs)
                    _jobs.Refresh();
            }

            if (_warehouses != null)
            {
                var warehouses = _module == MapModule.Warehouses && IsOpen;
                _warehouses.gameObject.SetActive(warehouses);
                if (warehouses)
                    _warehouses.Refresh();
            }

            if (_road != null)
            {
                var road = _module == MapModule.Road && IsOpen;
                _road.gameObject.SetActive(road);
                if (road)
                    _road.Refresh();
            }

            if (_body != null)
                _body.enabled = _module != MapModule.Fleet
                    && _module != MapModule.Jobs
                    && _module != MapModule.Warehouses
                    && _module != MapModule.Road;
            if (_blocker != null)
                _blocker.gameObject.SetActive(IsOpen && _expanded);
            for (var i = 0; i < _choices.Length; i++)
            {
                var label = _choices[i] != null ? _choices[i].GetComponentInChildren<Text>(true) : null;
                if (label != null)
                    label.text = Title(i);
            }
        }

        /// <summary>
        /// The 44 pt touch size in canvas units for the panel's chrome. The Fleet screen follows the visual
        /// identity's point scale (<see cref="UiScale"/>, as the top bar and the tab bar do), so on a large
        /// screen it grows with them. The other modules, Jobs included, keep the map layout's touch size: Jobs
        /// takes Fleet's look (card, title row, glass icon buttons) but not its size, because its detail is laid
        /// out in the map's points (fb12/fb13: 1920×1080 keeps the full detail with the route row in view; a
        /// title row 2.77× as tall took about 120 px of it).
        /// </summary>
        float ChromeTouch(float screenWidth, float screenHeight, float scale)
        {
            var touch = MapManagementLayout.CanvasTouch(screenWidth, screenHeight, scale);
            if (!FleetScale)
                return touch;
            return Mathf.Max(touch, UiMetrics.MinTouch * UiScale.Unit(screenHeight, scale < 0.0001f ? 1f : scale));
        }

        /// <summary>The panel's inner margin: 8 pt on a card screen (Fleet, Jobs), the map layout's gap elsewhere.</summary>
        float ChromePad(MapCommandLayout.Metrics metrics, float scale, float canvasTouch)
        {
            var pad = Mathf.Max(8f, metrics.Gap / scale);
            return CardChrome ? Mathf.Max(pad, 8f * canvasTouch / UiMetrics.MinTouch) : pad;
        }

        /// <summary>True while the Fleet screen (or its Shop) is shown: its chrome grows with the visual identity's scale.</summary>
        bool FleetScale => _module == MapModule.Fleet && IsOpen;

        void PlaceChrome(MapCommandLayout.Metrics metrics, float scale, float touchPixels, float screenWidth, float screenHeight)
        {
            var canvasTouch = ChromeTouch(screenWidth, screenHeight, scale);
            var pad = ChromePad(metrics, scale, canvasTouch);
            var close = (RectTransform)_close.transform;
            close.anchorMin = new Vector2(1f, 1f);
            close.anchorMax = new Vector2(1f, 1f);
            close.pivot = new Vector2(1f, 1f);
            close.sizeDelta = new Vector2(canvasTouch, canvasTouch);
            close.anchoredPosition = new Vector2(-pad, -pad);

            var expand = (RectTransform)_expand.transform;
            expand.anchorMin = new Vector2(1f, 1f);
            expand.anchorMax = new Vector2(1f, 1f);
            expand.pivot = new Vector2(1f, 1f);
            expand.sizeDelta = new Vector2(canvasTouch, canvasTouch);
            expand.anchoredPosition = new Vector2(-pad - canvasTouch - pad, -pad);
            PlaceExpandIcon(canvasTouch);
            PlaceCloseIcon(canvasTouch);

            var chip = (RectTransform)_chip.transform;
            chip.anchorMin = new Vector2(0f, 1f);
            chip.anchorMax = new Vector2(0f, 1f);
            chip.pivot = new Vector2(0f, 1f);
            var chipWidth = Mathf.Max(canvasTouch, MapCommandLayout.TextWidth(OpsContent.LongestTitle, metrics.CanvasTitle) / scale + pad * 2f);
            var longestWidth = chipWidth;
            ApplyModuleChrome(canvasTouch);
            if (CardChrome && _chipLabel != null)
                chipWidth = Mathf.Max(canvasTouch, _chipLabel.preferredWidth + pad);
            var inner = _panel.sizeDelta.x - pad * 4f - canvasTouch * 2f;
            if (inner >= canvasTouch)
                chipWidth = Mathf.Min(chipWidth, inner);
            else
                chipWidth = canvasTouch;
            chip.sizeDelta = new Vector2(chipWidth, canvasTouch);
            chip.anchoredPosition = new Vector2(pad, -pad);
            _chipWidth = chipWidth;

            if (_title != null)
            {
                var title = _title.rectTransform;
                title.anchorMin = new Vector2(0f, 1f);
                title.anchorMax = new Vector2(1f, 1f);
                title.pivot = new Vector2(0f, 1f);
                title.anchoredPosition = new Vector2(pad, -pad - canvasTouch - 4f);
                title.sizeDelta = new Vector2(-pad * 2f, metrics.CanvasTitle * 1.4f);
                _title.fontSize = metrics.CanvasTitle;
            }

            if (_body != null)
            {
                var body = _body.rectTransform;
                body.anchorMin = Vector2.zero;
                body.anchorMax = Vector2.one;
                body.offsetMin = new Vector2(pad, pad);
                body.offsetMax = new Vector2(-pad, -(pad + canvasTouch + metrics.CanvasTitle * 1.6f + 8f));
                _body.fontSize = metrics.CanvasFont;
                _body.alignment = TextAnchor.UpperLeft;
            }

            if (_chipLabel != null && !CardChrome)
                _chipLabel.fontSize = Mathf.Max(12, metrics.CanvasFont);
            // The menu under the title keeps the longest module name's width (the Jobs title is sized in PlaceJobs).
            var menuWidth = _module == MapModule.Jobs && inner >= canvasTouch ? Mathf.Min(longestWidth, inner) : chipWidth;

            if (_menu != null)
            {
                var row = canvasTouch;
                _menu.anchorMin = new Vector2(0f, 1f);
                _menu.anchorMax = new Vector2(0f, 1f);
                _menu.pivot = new Vector2(0f, 1f);
                _menu.sizeDelta = new Vector2(menuWidth, row * VisibleChoiceCount);
                _menu.anchoredPosition = new Vector2(pad, -pad - canvasTouch);
                var shown = 0;
                for (var i = 0; i < _choices.Length; i++)
                {
                    var choice = (RectTransform)_choices[i].transform;
                    var retired = MapModuleIds.TryFromRail(i, out var slotModule) && MapModuleIds.IsRetired(slotModule);
                    choice.gameObject.SetActive(!retired);
                    choice.sizeDelta = new Vector2(0f, row);
                    if (retired)
                        continue;

                    choice.anchorMin = new Vector2(0f, 1f);
                    choice.anchorMax = new Vector2(1f, 1f);
                    choice.pivot = new Vector2(0.5f, 1f);
                    choice.sizeDelta = new Vector2(0f, row);
                    choice.anchoredPosition = new Vector2(0f, -row * shown);
                    shown++;
                    var label = _choices[i].GetComponentInChildren<Text>(true);
                    if (label != null)
                    {
                        var labelRect = label.rectTransform;
                        labelRect.anchorMin = Vector2.zero;
                        labelRect.anchorMax = Vector2.one;
                        labelRect.offsetMin = new Vector2(pad, 0f);
                        labelRect.offsetMax = new Vector2(-pad, 0f);
                        label.alignment = TextAnchor.MiddleLeft;
                        label.horizontalOverflow = HorizontalWrapMode.Overflow;
                        label.verticalOverflow = VerticalWrapMode.Truncate;
                        label.fontSize = Mathf.Max(12, metrics.CanvasFont);
                    }
                }
            }
        }

        void PlaceFleet(MapCommandLayout.Metrics metrics, float scale, float touchPixels)
        {
            if (_fleet == null || _panel == null || _module != MapModule.Fleet || !IsOpen)
                return;

            var canvasTouch = ChromeTouch(_placedWidth, _placedHeight, scale);
            var pad = ChromePad(metrics, scale, canvasTouch);
            var top = pad + canvasTouch + 8f * canvasTouch / UiMetrics.MinTouch;
            // The Fleet screen's counters and its Buy button share the title row, between the title and the
            // expand and close buttons.
            _fleet.SetHeaderBand(pad + _chipWidth + pad, pad * 3f + canvasTouch * 2f);
            _fleet.Place(pad, top, metrics.CanvasFont, metrics.CanvasTitle, canvasTouch, scale, _expanded);
        }

        void PlaceJobs(MapCommandLayout.Metrics metrics, float scale, float touchPixels)
        {
            if (_jobs == null || _panel == null || _module != MapModule.Jobs || !IsOpen)
                return;

            // The Fleet pattern's look (card, title row, margins in points) at the map layout's touch size (fb13, owner
            // decision): the content's points decide the compact head, so 1920×1080 keeps the full detail with the
            // route row in view and only a short viewport (a landscape phone) gets the compact head. In Fleet's scale
            // 1080 px is 390 pt, a phone. The title row is sized the same way (ChromeTouch), so the detail keeps its
            // height under it.
            var canvasTouch = ChromeTouch(_placedWidth, _placedHeight, scale);
            var pad = ChromePad(metrics, scale, canvasTouch);
            var top = pad + canvasTouch + 8f * canvasTouch / UiMetrics.MinTouch;
            // Owner, 21 Dec: "Jobs" is the header row's title, in the job name's size and weight, on its line and as wide
            // as its text (a full touch target still); no box of its own.
            if (_chipLabel != null && _chip != null)
            {
                _chipLabel.fontSize = MapJobsView.RouteSize(metrics.CanvasFont, metrics.CanvasTitle, canvasTouch);
                var chip = (RectTransform)_chip.transform;
                var width = Mathf.Max(canvasTouch, Mathf.Ceil(MapTextFit.Width(_chipLabel, _chipLabel.text)) + pad);
                var inner = _panel.sizeDelta.x - pad * 4f - canvasTouch * 2f;
                if (inner >= canvasTouch)
                    width = Mathf.Min(width, inner);
                chip.sizeDelta = new Vector2(width, chip.sizeDelta.y);
                _chipWidth = width;
            }

            // Owner, 21 Dec (Görev 8, layout a): the job's name goes in the title row, between the title and the
            // expand and close buttons.
            _jobs.SetHeaderBand(pad + _chipWidth + pad, pad * 3f + canvasTouch * 2f, pad, canvasTouch);
            _jobs.Place(pad, top, metrics.CanvasFont, metrics.CanvasTitle, canvasTouch, scale, _expanded);
        }

        void PlaceWarehouses(MapCommandLayout.Metrics metrics, float scale, float touchPixels)
        {
            if (_warehouses == null || _panel == null || _module != MapModule.Warehouses || !IsOpen)
                return;

            var canvasTouch = MapManagementLayout.CanvasTouch(_placedWidth, _placedHeight, scale);
            var pad = Mathf.Max(8f, metrics.Gap / scale);
            var top = pad + canvasTouch + 8f;
            _warehouses.Place(pad, top, metrics.CanvasFont, metrics.CanvasTitle, canvasTouch, scale, _expanded);
        }

        void PlaceRoad(MapCommandLayout.Metrics metrics, float scale, float touchPixels)
        {
            if (_road == null || _panel == null || _module != MapModule.Road || !IsOpen)
                return;

            var canvasTouch = MapManagementLayout.CanvasTouch(_placedWidth, _placedHeight, scale);
            var pad = Mathf.Max(8f, metrics.Gap / scale);
            var top = pad + canvasTouch + 8f;
            _road.Place(pad, top, metrics.CanvasFont, metrics.CanvasTitle, canvasTouch, scale, _expanded);
        }

        void CloseMenu()
        {
            _menuOpen = false;
            if (_menu != null)
                _menu.gameObject.SetActive(false);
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

        /// <summary>
        /// True while a screen in the Fleet pattern is shown (Fleet with its Shop; Jobs since the owner's request of
        /// 21 Dec): the screen draws its own card, and the panel's title row is Fleet's (title left, minimise and the
        /// one close as glass icon buttons right).
        /// </summary>
        bool CardChrome => (_module == MapModule.Fleet || _module == MapModule.Jobs) && IsOpen;

        /// <summary>
        /// The Fleet screen's Shop page puts its own way back ("‹ Fleet") where the module title sits, so the title
        /// button steps aside while the Shop is open.
        /// </summary>
        internal void SetSwitchHidden(bool hidden)
        {
            _switchHidden = hidden;
            if (_chip != null)
                _chip.gameObject.SetActive(!hidden || _module != MapModule.Fleet);
            if (hidden)
                CloseMenu();
        }

        /// <summary>
        /// Visual identity step 8 (owner decision 2, 18 Dec): the Fleet screen is a wide glass panel. Its backdrop is
        /// drawn by <see cref="MapFleetView"/>; the panel's flat surface and side stroke step back, and the module
        /// button reads as the panel title. Other modules keep the opaque surface.
        /// </summary>
        void ApplyModuleChrome(float canvasTouch)
        {
            if (_panel == null)
                return;

            var glass = CardChrome;
            _panel.GetComponent<Image>().color = glass ? new Color(Surface.r, Surface.g, Surface.b, 0f) : Surface;
            var stroke = _panel.Find("Stroke");
            if (stroke != null)
                stroke.gameObject.SetActive(!glass);
            if (_chip != null)
            {
                _chip.gameObject.SetActive(!(glass && _switchHidden));
                var face = _chip.GetComponent<Image>();
                if (face != null)
                    face.color = glass ? new Color(Raised.r, Raised.g, Raised.b, 0f) : Raised;
            }

            var unit = canvasTouch / UiMetrics.MinTouch;
            var refit = !Mathf.Approximately(_faceUnit, unit);
            _faceUnit = unit;
            GlassIconFace(_expand, _expandIcon, ref _expandFace, glass, refit, unit);
            GlassIconFace(_close, _closeIcon, ref _closeFace, glass, refit, unit);
            if (_chipLabel == null)
                return;

            var label = _chipLabel.rectTransform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = Vector2.zero;
            label.offsetMax = Vector2.zero;
            if (glass)
            {
                _chipLabel.font = UiFonts.SemiBold;
                _chipLabel.fontStyle = FontStyle.Normal;
                // The Jobs title takes the job name's size where it is placed (PlaceJobs).
                if (_module != MapModule.Jobs)
                    _chipLabel.fontSize = UiType.PanelTitle.FontSize(unit);
                _chipLabel.color = UiType.PanelTitle.Color;
                _chipLabel.alignment = TextAnchor.MiddleLeft;
                label.offsetMin = new Vector2(2f * unit, 0f);
            }
            else
            {
                _chipLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _chipLabel.fontStyle = FontStyle.Bold;
                _chipLabel.color = MapHudPalette.Text;
                _chipLabel.alignment = TextAnchor.MiddleCenter;
            }
        }

        /// <summary>
        /// On the Fleet glass the expand and close buttons are glass icon buttons (as <see cref="UiButtons.Icon"/>): a
        /// 30 pt glass box with a 20 pt icon in the text colour, centred in the same 44 pt touch square. Other modules
        /// keep the opaque square.
        /// </summary>
        void GlassIconFace(Button button, Image icon, ref RectTransform face, bool glass, bool refit, float unit)
        {
            if (button == null)
                return;

            var root = button.GetComponent<Image>();
            root.color = glass ? new Color(Raised.r, Raised.g, Raised.b, 0f) : Raised;
            if (face != null && (!glass || refit))
            {
                face.gameObject.SetActive(false);
                if (Application.isPlaying)
                    Destroy(face.gameObject);
                else
                    DestroyImmediate(face.gameObject);
                face = null;
            }

            if (glass && face == null)
            {
                var plate = UiGlass.Plate(button.transform, "GlassFace", MapHudPalette.CardGlass, UiMetrics.RadiusIconButton, unit, false);
                face = (RectTransform)plate.transform;
                face.gameObject.hideFlags = HideFlags.DontSave;
                face.anchorMin = new Vector2(0.5f, 0.5f);
                face.anchorMax = new Vector2(0.5f, 0.5f);
                face.pivot = new Vector2(0.5f, 0.5f);
                face.anchoredPosition = Vector2.zero;
                face.sizeDelta = new Vector2(UiMetrics.IconButtonBox * unit, UiMetrics.IconButtonBox * unit);
                UiGlass.Outline(face, MapHudPalette.Line, UiMetrics.RadiusIconButton, UiMetrics.LineWidth, unit);
                face.SetAsFirstSibling();
            }

            if (icon == null)
                return;

            icon.color = glass ? MapHudPalette.Ink : MapHudPalette.Accent;
            if (glass)
                ((RectTransform)icon.transform).sizeDelta = new Vector2(UiMetrics.IconNav * unit, UiMetrics.IconNav * unit);
        }

        void RaiseChrome()
        {
            if (_chip != null)
                _chip.transform.SetAsLastSibling();
            if (_expand != null)
                _expand.transform.SetAsLastSibling();
            if (_close != null)
                _close.transform.SetAsLastSibling();
            if (_menu != null)
                _menu.transform.SetAsLastSibling();
        }

        void PlaceCloseIcon(float canvasTouch)
        {
            if (_closeIcon == null)
                return;

            var icon = (RectTransform)_closeIcon.transform;
            var size = canvasTouch * 0.42f;
            icon.anchorMin = new Vector2(0.5f, 0.5f);
            icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = Vector2.zero;
            icon.sizeDelta = new Vector2(size, size);
        }

        void PlaceExpandIcon(float canvasTouch)
        {
            if (_expandIcon == null)
                return;

            var icon = (RectTransform)_expandIcon.transform;
            var size = canvasTouch * 0.42f;
            icon.anchorMin = new Vector2(0.5f, 0.5f);
            icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = Vector2.zero;
            icon.sizeDelta = new Vector2(size, size);
        }

        static Button IconButton(RectTransform parent, string name, out Image icon, out Text access)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = Raised;
            image.raycastTarget = true;
            var button = item.GetComponent<Button>();
            button.targetGraphic = image;
            var glyph = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            glyph.hideFlags = HideFlags.DontSave;
            glyph.transform.SetParent(item.transform, false);
            icon = glyph.GetComponent<Image>();
            icon.sprite = MapPanelIcons.Get(MapPanelIcons.Expand);
            icon.color = MapHudPalette.Accent;
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            access = Label(item.transform, "Access", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), FontStyle.Bold, MapHudPalette.Text);
            access.enabled = false;
            access.raycastTarget = false;
            return button;
        }

        static Button Action(RectTransform parent, string name, Font font, out Text label)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = Raised;
            image.raycastTarget = true;
            var button = item.GetComponent<Button>();
            button.targetGraphic = image;
            label = Label(item.transform, "Label", font, FontStyle.Bold, MapHudPalette.Text);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return button;
        }

        static Text Label(Transform parent, string name, Font font, FontStyle style, Color color)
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
            return text;
        }

        static void Stroke(RectTransform panel)
        {
            var item = new GameObject("Stroke", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(panel, false);
            var image = item.GetComponent<Image>();
            image.color = MapHudPalette.Rule;
            image.raycastTarget = false;
            var rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(2f, 0f);
            rect.anchoredPosition = Vector2.zero;
        }

        sealed class CopyBind
        {
            readonly LocalizedString _source;
            readonly System.Action<string> _extra;
            bool _subscribed;

            public CopyBind(string table, string key, System.Action<string> extra)
            {
                _source = new LocalizedString(table, key);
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
                _extra?.Invoke(value ?? string.Empty);
            }
        }
    }
}
