using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using BuildModeComponent = LogistiCore.Facility.FacilityBuildMode;
using BuildPanelAdapter = LogistiCore.Facility.FacilityBuildPanelAdapter;
using CameraRig = LogistiCore.Facility.FacilityCameraRig;
using HudAdapter = LogistiCore.Facility.FacilityHudAdapter;
using TruckLoopDriver = LogistiCore.Facility.FacilityTruckLoopDriver;
using WorkersComponent = LogistiCore.Facility.FacilityWorkers;

namespace LogistiCore.UI
{
    /// <summary>What the Facility opens when a tap on another screen led there.</summary>
    internal enum FacilityArrivalPanel
    {
        None = 0,
        Staff,
        Build
    }

    /// <summary>
    /// Screen chrome over the 3D facility scene: the shared top bar, the bottom tab bar with
    /// Facility selected, the facility HUD (<see cref="FacilityHud"/>), the build panel
    /// (<see cref="FacilityBuildPanel"/>) and the staff screen (<see cref="FacilityStaffPanel"/>) in the
    /// band between them.
    /// It is an overlay canvas made at play by <see cref="Ensure"/> (the facility scene is generated,
    /// so nothing here is written into it). The facility gestures ignore touches that start over the
    /// bars or the build panel's surfaces; the HUD takes no touches.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityShell : MonoBehaviour
    {
        public const string ObjectName = "FacilityShell";
        public const int SortingOrder = 10;

        /// <summary>
        /// The root object FacilitySceneSetup names the truck. Used only to give the demo HUD source
        /// a truck to label when the scene has no truck loop to read.
        /// </summary>
        public const string DemoTruckObjectName = "Truck";

        ShellTopBar _topBar;
        AppTabBar _tabBar;
        FacilityHud _hud;
        FacilityBuildPanel _buildPanel;
        FacilityStaffPanel _staffPanel;
        FacilityEarningsButton _earnings;
        FacilityInfoCard _info;
        FacilityGrowthNote _growthNote;
        FacilityGrowthView _growth;
        int _growthVersion = -1;
        int _growthFrom = -1;
        int _staffGeneration = -1;
        LogistiCore.Facility.FacilityMomentView _moments;
        readonly LogistiCore.Facility.FacilitySessionSignal _session = new LogistiCore.Facility.FacilitySessionSignal();
        readonly Rect[] _surfaces = new Rect[LogistiCore.Facility.FacilityMomentView.MaxAvoid];
        bool _built;
        bool _subscribed;
        int _width = -1;
        int _height = -1;
        Rect _safe;
        bool _layoutApplied;
        TruckLoopDriver _loop;
        CameraRig _rig;
        int _openingRamps = -1;
        readonly Rect[] _avoid = new Rect[FacilityHud.MaxAvoidRects];

        public ShellTopBar TopBar => _topBar;
        public AppTabBar TabBar => _tabBar;
        public FacilityHud Hud => _hud;
        public FacilityBuildPanel BuildPanel => _buildPanel;
        public FacilityStaffPanel StaffPanel => _staffPanel;
        internal LogistiCore.Facility.FacilityMomentView Moments => _moments;
        internal FacilityEarningsButton EarningsButton => _earnings;
        internal FacilityInfoCard InfoCard => _info;
        internal FacilityGrowthNote GrowthNote => _growthNote;
        internal FacilityGrowthView Growth => _growth;

        /// <summary>
        /// The scene's facility shell, made once as a root overlay canvas in <paramref name="scene"/>.
        /// Null when the scene is not loaded: call it from Start or later, not from Awake during a load.
        /// </summary>
        public static FacilityShell Ensure(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<FacilityShell>(true);
                if (existing != null)
                    return existing;
            }

            // Not DontSave: a DontSave root would survive the next scene load.
            var item = new GameObject(ObjectName, typeof(RectTransform));
            item.SetActive(false);
            SceneManager.MoveGameObjectToScene(item, scene);
            var canvas = item.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            item.AddComponent<CanvasScaler>();
            item.AddComponent<GraphicRaycaster>();
            var shell = item.AddComponent<FacilityShell>();
            item.SetActive(true);
            return shell;
        }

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
            BindSourceIfUnbound();
            // Tesis Anları: read once now that the screen opened; a sign-in later swaps the demo for the session.
            _session.Attach();
            BindMoments();
            BindStaff();
            OfflineEarnings.Refresh();
            FacilityGrowth.EnsureFresh();
            ApplyCurrentScreen();
        }

        void OnDisable()
        {
            _session.Detach();
            Unsubscribe();
        }

        void OnDestroy()
        {
            Unsubscribe();
            if (_topBar != null)
                _topBar.Dispose();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            if (_session.Consume())
            {
                BindMoments();
                BindStaff();
            }

            ApplyCurrentScreen();
            SyncOpening();
            SyncGrowth(Time.unscaledDeltaTime);
            SyncInfo();
            SyncHud();
            SyncMoments();
            OpenArrivalPanel();
            if (_earnings != null)
                _earnings.Sync((_staffPanel != null && _staffPanel.IsOpen) || (_buildPanel != null && _buildPanel.CoversHud));
        }

        /// <summary>
        /// The growth stages (<see cref="FacilityGrowth"/>): what the player knows stands there; what opened since rises, with
        /// one message for all of it, as soon as no panel covers the yard. It counts as shown the moment the Facility is open
        /// (the tab's dot goes), so it never comes twice. One compare per frame otherwise. Allocates only with a message.
        /// </summary>
        internal void SyncGrowth(float deltaSeconds)
        {
            if (_growth == null)
                return;
            if (_growthVersion != FacilityGrowth.Version)
            {
                _growthVersion = FacilityGrowth.Version;
                if (!FacilityGrowth.Known)
                {
                    _growthFrom = -1;
                    _growth.Show(0);
                    if (_growthNote != null)
                        _growthNote.Hide();
                }
                else if (FacilityGrowth.Unseen)
                {
                    if (_growthFrom < 0)
                        _growthFrom = FacilityGrowth.Seen;
                    _growth.Show(_growthFrom);
                    FacilityGrowth.MarkSeen();
                    _growthVersion = FacilityGrowth.Version;
                }
                else if (_growthFrom < 0)
                {
                    _growth.Show(FacilityGrowth.Stages);
                }
            }

            if (_growthFrom >= 0 && !PanelOpen)
            {
                var message = FacilityGrowthNote.TextFor(_growthFrom, FacilityGrowth.Stages);
                if (message != null)
                {
                    _growthFrom = -1;
                    _growth.Appear(FacilityGrowth.Stages);
                    if (_growthNote != null)
                        _growthNote.Show(message);
                    if (Application.isPlaying)
                        UiSoundPlayer.Play(this, UiSoundCue.RewardPopup);
                }
            }

            if (_growthNote == null || !_growthNote.Visible)
                return;
            if (PanelOpen)
                _growthNote.Hide();
            else
                _growthNote.Sync(_hud != null ? _hud.RampScreenRect : default, _hud != null ? _hud.CardScreenRect : default, deltaSeconds);
        }

        /// <summary>
        /// Tells the camera where the facility opens on this screen with this many ramps (<see cref="FacilityOpeningView"/>):
        /// at the start, when the screen changes and when a ramp is added. The rig goes there only while the player has not
        /// moved the camera. One comparison per frame otherwise.
        /// </summary>
        void SyncOpening()
        {
            if (_rig == null || _loop == null || !_layoutApplied)
                return;
            var ramps = _loop.RampCount;
            if (ramps == _openingRamps)
                return;

            _openingRamps = ramps;
            if (FacilityOpeningView.TryEvaluate(_width, _height, _safe, ramps, _loop.Routes, _rig.Pitch, _rig.Yaw, out var focus, out var size))
                _rig.SetOpening(focus, size);
        }

        /// <summary>The panel the next arrival on this screen opens (a goal's tap on the map); taken once.</summary>
        internal static FacilityArrivalPanel OpenOnArrival { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetArrival()
        {
            OpenOnArrival = FacilityArrivalPanel.None;
        }

        void OpenArrivalPanel()
        {
            if (OpenOnArrival == FacilityArrivalPanel.None)
                return;
            var panel = OpenOnArrival;
            OpenOnArrival = FacilityArrivalPanel.None;
            if (panel == FacilityArrivalPanel.Staff && _staffPanel != null)
                _staffPanel.Open();
            else if (panel == FacilityArrivalPanel.Build && _buildPanel != null)
                _buildPanel.OpenList();
        }

        /// <summary>
        /// The staff's source: the session's when a read could go out now (and while Firebase is still starting, so the demo
        /// never shows to a player about to be signed in), else the marked demo. Another player gets a new source.
        /// </summary>
        void BindStaff()
        {
            if (_staffPanel == null)
                return;
            var ready = ClientFacilityFunctionsInvoker.SessionReady();
            var live = ready || (FirebaseClient.Current.Phase == ClientBackendPhase.Starting
                && ClientJobsRuntime.Settings != null);
            var source = _staffPanel.Source;
            if (source == null || source.IsDemo == live || (live && _staffGeneration != OfflineEarnings.Generation))
            {
                _staffGeneration = OfflineEarnings.Generation;
                _staffPanel.Bind(live ? new LogistiCore.Facility.FacilityStaffSessionSource() : (IFacilityStaffSource)new FacilityDemoStaffSource());
            }
            else if (!live || source.TryGetRoster(out _))
            {
                return;
            }

            if (ready)
                _staffPanel.Source.Refresh();
            else if (!live)
                OfflineEarnings.BeginDemo(false);
        }

        /// <summary>
        /// The moments' source: the session's when a read could go out now, else the marked demo. Reads only when the
        /// source changes (the screen opened, the player signed in or out); never periodically.
        /// </summary>
        void BindMoments()
        {
            if (_moments == null)
                return;
            var live = ClientFacilityFunctionsInvoker.SessionReady();
            if (_moments.Source != null && _moments.Source.IsDemo == !live)
                return;
            _moments.Bind(live
                ? new LogistiCore.Facility.FacilityMomentsSource()
                : (LogistiCore.Facility.IFacilityMomentsSource)LogistiCore.Facility.FacilityMomentsDemo.AllKinds(ClientServerClock.UtcNow));
            _moments.Source.Refresh();
        }

        /// <summary>Tells the moment marks what to keep clear of, and that a panel has the screen. Does not allocate.</summary>
        internal void SyncMoments()
        {
            if (_moments == null)
                return;
            var covered = (_buildPanel != null && _buildPanel.CoversHud) || (_staffPanel != null && _staffPanel.IsOpen);
            var count = _buildPanel != null ? _buildPanel.CollectSurfaces(_surfaces) : 0;
            if (_staffPanel != null)
                count = _staffPanel.CollectSurfaces(_surfaces, count);
            if (_earnings != null)
                count = _earnings.Collect(_surfaces, count);
            if (_growthNote != null)
                count = _growthNote.Collect(_surfaces, count);
            if (_hud != null)
            {
                // A jammed door's mark takes the place of its ramp's label.
                _hud.JammedRamp = covered ? -1 : _moments.JammedRamp;
                _moments.LabelPlace = _hud.TryLabelPlace(_hud.JammedRamp, out var place) ? place : default;
                count = _hud.CollectLabels(_surfaces, count);
            }

            _moments.SetSurroundings(_surfaces, count, covered, _info != null ? _info.ScreenRect : default);
        }

        bool PanelOpen => (_buildPanel != null && _buildPanel.CoversHud) || (_staffPanel != null && _staffPanel.IsOpen);

        /// <summary>
        /// A tap on the scene that met no moment: the info card opens on the ramp, the ramp place or the building under it,
        /// and closes on the same thing again or on anything else.
        /// </summary>
        internal void OnSceneTap(Vector2 screen)
        {
            if (_info == null || PanelOpen)
                return;

            var pick = PickAt(screen);
            if (pick.Kind == FacilityPickKind.None || (_info.IsOpen && _info.Shown.Equals(pick)))
            {
                _info.Close();
                return;
            }

            if (_hud != null)
                _hud.SetShipmentExpanded(false);
            _info.Show(pick, screen);
            SyncInfo();
            if (Application.isPlaying)
                UiSoundPlayer.Play(this, UiSoundCue.Select);
        }

        internal FacilityPick PickAt(Vector2 screen)
        {
            var source = _hud != null ? _hud.Source : null;
            if (source == null)
                return default;

            var ramps = source.RampCount;
            var trucks = 0;
            for (var i = 0; i < ramps; i++)
            {
                // A ramp's label belongs to its ramp, whatever is behind it.
                if (_hud.GaugeVisible(i) && _hud.GaugeScreenRect(i).Contains(screen))
                    return new FacilityPick(FacilityPickKind.Ramp, i + 1);
                if (source.TryGetRamp(i, out var ramp) && ramp.HasTruck)
                    trucks |= 1 << i;
            }

            var build = _buildPanel != null ? _buildPanel.Shown : null;
            var scene = new FacilityPickScene
            {
                Layout = FacilityPlotLayout.Default,
                Ramps = ramps,
                Trucks = trucks,
                SiteSlot = FacilityInfoCard.SiteSlot(build, ramps),
                ColdRoom = ColdRoomBuilt(build)
            };
            return FacilityPicker.At(_hud.BoundCamera, screen, _width, _height, _hud.Metrics.Point, scene);
        }

        static bool ColdRoomBuilt(IFacilityBuildSource build)
        {
            for (var i = 0; build != null && i < build.OptionCount; i++)
            {
                var option = build.GetOption(i);
                if (option.StructureType == FacilityBuildTypes.ColdRoom)
                    return option.LimitReached && !(build.TryGetConstruction(out var site) && site.StructureType == FacilityBuildTypes.ColdRoom);
            }

            return false;
        }

        /// <summary>The info card's frame: it steps aside for the panels and the open shipment card, and follows its sources.</summary>
        internal void SyncInfo()
        {
            if (_info == null || !_info.IsOpen)
                return;
            if (PanelOpen || (_hud != null && _hud.ShipmentExpanded))
            {
                _info.Close();
                return;
            }

            var count = _buildPanel != null ? _buildPanel.CollectSurfaces(_avoid) : 0;
            if (_staffPanel != null)
                count = _staffPanel.CollectSurfaces(_avoid, count);
            if (_earnings != null)
                count = _earnings.Collect(_avoid, count);
            _info.Sync(
                _hud != null ? _hud.Source : null,
                _buildPanel != null ? _buildPanel.Shown : null,
                _staffPanel != null ? _staffPanel.Source : null,
                _avoid,
                count);
        }

        /// <summary>
        /// Hands the HUD what it reads from the build panel: whether the shipment card must hide, the
        /// panel's visible surfaces for the world labels to keep clear of, and the build source whose
        /// construction gets the label above its slot. Called every frame; allocates nothing.
        /// </summary>
        internal void SyncHud()
        {
            if (_hud == null)
                return;

            var staffOpen = _staffPanel != null && _staffPanel.IsOpen;
            var buildCovers = _buildPanel != null && _buildPanel.CoversHud;
            _hud.SetRampHidden(staffOpen && _staffPanel.Metrics.Panel.Overlaps(_hud.RampScreenRect));
            // The Staff button steps aside while the build tray, bar or confirm is up.
            if (_staffPanel != null)
                _staffPanel.SetEntryHidden(buildCovers);
            if (_buildPanel == null)
            {
                _hud.SetShipmentHidden(staffOpen);
                _hud.SetAvoidRects(_avoid, _staffPanel != null ? _staffPanel.CollectSurfaces(_avoid, 0) : 0);
                _hud.BindBuild(null);
                return;
            }

            // The Build button steps aside while the staff panel is open over its corner.
            _buildPanel.SetEntryHidden(staffOpen);
            _hud.SetShipmentHidden(buildCovers || staffOpen);
            var count = _buildPanel.CollectSurfaces(_avoid);
            if (_staffPanel != null)
                count = _staffPanel.CollectSurfaces(_avoid, count);
            if (_earnings != null)
                count = _earnings.Collect(_avoid, count);
            if (_info != null)
                count = _info.Collect(_avoid, count);
            if (_growthNote != null)
                count = _growthNote.Collect(_avoid, count);
            _hud.SetAvoidRects(_avoid, count);
            _hud.BindBuild(_buildPanel.Shown);
        }

        public void BuildIfNeeded()
        {
            if (_built)
                return;

            _built = true;
            ShellEventSystem.Ensure(gameObject.scene, Application.isPlaying);
            var root = transform as RectTransform;
            if (root == null)
                return;

            ShellWidgets.UseLandscapeReference(this);
            var font = ShellWidgets.Builtin();
            _topBar = ShellTopBar.Build(root, font);
            _tabBar = AppTabBar.Attach(root);
            if (_tabBar != null)
                _tabBar.SetActive(AppTab.Facility);
            _hud = FacilityHud.Attach(root, font);
            // Drawn first, so the bars stay on top if a label ever reaches their edge.
            if (_hud != null)
                _hud.transform.SetAsFirstSibling();
            // The moment marks are the HUD's last child: over its labels, under every panel.
            _moments = LogistiCore.Facility.FacilityMomentView.Attach(_hud != null ? (RectTransform)_hud.transform : root);
            if (_moments != null)
                _moments.TapMissed += OnSceneTap;
            // Over the marks, under every panel.
            _info = FacilityInfoCard.Attach(_hud != null ? (RectTransform)_hud.transform : root);
            if (_info != null)
                _info.BuildAsked += () =>
                {
                    if (_buildPanel != null)
                        _buildPanel.OpenList();
                };
            _growthNote = FacilityGrowthNote.Attach(_hud != null ? (RectTransform)_hud.transform : root);
            // Over the HUD, under the bars.
            _buildPanel = FacilityBuildPanel.Attach(root, font);
            if (_buildPanel != null)
                _buildPanel.transform.SetSiblingIndex(_hud != null ? 1 : 0);
            // Over the build panel (it covers the frame while open), still under the bars.
            _staffPanel = FacilityStaffPanel.Attach(root, font);
            if (_staffPanel != null)
                _staffPanel.transform.SetSiblingIndex((_hud != null ? 1 : 0) + (_buildPanel != null ? 1 : 0));
            // Two halves of one panel: a tab opens its half and closes the other, so the panel stays open for the player.
            if (_buildPanel != null && _staffPanel != null)
            {
                _buildPanel.StaffAsked += () =>
                {
                    if (_buildPanel.CloseList(true))
                        _staffPanel.Open(true);
                    SyncHud();
                };
                _staffPanel.BuildAsked += () =>
                {
                    if (_buildPanel.OpenList(true))
                        _staffPanel.Close(true);
                    SyncHud();
                };
            }

            _earnings = FacilityEarningsButton.Attach(root, _staffPanel);
            _earnings.transform.SetSiblingIndex(_staffPanel != null ? _staffPanel.transform.GetSiblingIndex() : 0);
            if (_staffPanel != null)
                _staffPanel.RosterChanged += () =>
                {
                    if (_moments != null && _moments.Source != null)
                        _moments.Source.Refresh();
                };
        }

        /// <summary>
        /// Gives the build panel and the HUD their data when nothing is bound yet. Whenever an enabled
        /// <see cref="LogistiCore.Facility.FacilityBuildMode"/> is in the scene the panel drives its build controller
        /// through <see cref="LogistiCore.Facility.FacilityBuildPanelAdapter"/> (with no emulator the facility code's
        /// local demo backend stands behind the adapter, so ghost, construction site and completion are the
        /// scene's own); without one it runs on the UI's local demo source. The HUD: when nothing is bound yet (play calls it from OnEnable; a source bound
        /// earlier is kept). With an active truck loop in the scene the HUD reads the real loop through
        /// <see cref="LogistiCore.Facility.FacilityHudAdapter"/>; only without one does it fall back to the local demo source with the
        /// scene's truck. Either way it uses the scene camera.
        /// </summary>
        internal void BindSourceIfUnbound()
        {
            var scene = gameObject.scene;
            if (_buildPanel != null && _buildPanel.Source == null)
            {
                var buildMode = FindBuildMode(scene);
                if (buildMode != null)
                    _buildPanel.Bind(new BuildPanelAdapter(buildMode.Controller));
                else
                    _buildPanel.BindDemo();
            }

            // Staff: play picks the session's or the demo's right after this (BindStaff); a scene without play has the demo.
            if (!Application.isPlaying && _staffPanel != null && _staffPanel.Source == null)
                _staffPanel.BindDemo();
            BindWorkers(scene);
            if (_growth == null)
                _growth = FindGrowth(scene);
            if (_moments != null)
            {
                var site = FindBuildMode(scene);
                _moments.BindScene(FindCamera(scene), site != null ? site.Gestures : null, FindWorkers(scene), site != null ? site.ModelKit : null,
                    new LogistiCore.Facility.FacilityMomentView.Props
                    {
                        Truck = FindRoot(scene, LogistiCore.Facility.FacilityMomentView.TruckTemplateName)?.gameObject,
                        Pallet = FindRoot(scene, LogistiCore.Facility.FacilityMomentView.PalletTemplateName)?.gameObject,
                        Forklift = FindRoot(scene, LogistiCore.Facility.FacilityMomentView.ForkliftTemplateName)?.gameObject,
                        Effects = site != null ? site.Effects : null,
                        Sign = FindSign(scene)
                    });
            }

            if (_hud == null || _hud.Source != null)
                return;

            var camera = FindCamera(scene);
            var driver = FindTruckLoop(scene);
            _loop = driver;
            _rig = camera != null ? camera.GetComponent<CameraRig>() : null;
            if (driver != null)
            {
                _hud.Bind(new HudAdapter(driver), camera);
            }
            else
            {
                _hud.BindDemo(FindRoot(scene, DemoTruckObjectName), camera);
            }

            SyncHud();
        }

        /// <summary>
        /// The yard's walking workers follow the hired staff count of whatever source the staff screen reads (the demo
        /// roster without a session), at most <see cref="WorkersComponent.MaxVisible"/>. Bound once; the count is read
        /// again by the workers every half second, so a later source or a hire shows without rebinding.
        /// </summary>
        void BindWorkers(Scene scene)
        {
            if (_staffPanel == null)
                return;
            var workers = FindWorkers(scene);
            if (workers == null || workers.IsBound)
                return;
            var panel = _staffPanel;
            workers.BindHiredCount(() => HiredCount(panel.Source));
        }

        /// <summary>Total hired staff of a staff source's last roster; 0 without a source or a roster. Does not allocate.</summary>
        internal static int HiredCount(IFacilityStaffSource source)
        {
            return source != null && source.TryGetRoster(out var roster) && roster != null ? roster.TotalHired : 0;
        }

        /// <summary>The scene's growth stages, or null.</summary>
        internal static FacilityGrowthView FindGrowth(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (roots[i].TryGetComponent<FacilityGrowthView>(out var growth))
                    return growth;
            }

            return null;
        }

        /// <summary>The scene's walking workers, or null.</summary>
        internal static WorkersComponent FindWorkers(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var workers = roots[i].GetComponentInChildren<WorkersComponent>(true);
                if (workers != null)
                    return workers;
            }

            return null;
        }

        /// <summary>
        /// The scene's enabled build mode on an active object, or null. Checked with enabled/activeInHierarchy
        /// rather than isActiveAndEnabled so edit-mode tests see it too.
        /// </summary>
        internal static BuildModeComponent FindBuildMode(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var buildMode = roots[i].GetComponentInChildren<BuildModeComponent>(false);
                if (buildMode != null && buildMode.enabled && buildMode.gameObject.activeInHierarchy)
                    return buildMode;
            }

            return null;
        }

        /// <summary>The scene's active and enabled truck loop driver, or null.</summary>
        internal static TruckLoopDriver FindTruckLoop(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var driver = roots[i].GetComponentInChildren<TruckLoopDriver>(false);
                if (driver != null && driver.isActiveAndEnabled)
                    return driver;
            }

            return null;
        }

        /// <summary>The company's name on the building; null in a scene without it.</summary>
        static LogistiCore.Facility.FacilityNameSign FindSign(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var sign = roots[i].GetComponentInChildren<LogistiCore.Facility.FacilityNameSign>(true);
                if (sign != null)
                    return sign;
            }

            return null;
        }

        static Transform FindRoot(Scene scene, string name)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name)
                    return roots[i].transform;
            }

            return null;
        }

        /// <summary>
        /// The camera of <paramref name="scene"/>: its MainCamera, else any camera it has, else the global main
        /// camera. The Facility loads next to the map, whose camera is also tagged MainCamera and is still on
        /// while the Facility wakes up, so the Facility never asks Camera.main first.
        /// </summary>
        internal static Camera FindCamera(Scene scene)
        {
            Camera any = null;
            if (scene.IsValid() && scene.isLoaded)
            {
                var roots = scene.GetRootGameObjects();
                for (var i = 0; i < roots.Length; i++)
                {
                    var camera = roots[i].GetComponentInChildren<Camera>(false);
                    if (camera == null)
                        continue;
                    if (camera.CompareTag("MainCamera"))
                        return camera;
                    if (any == null)
                        any = camera;
                }
            }

            return any != null ? any : Camera.main;
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            if (_topBar != null)
                _topBar.Apply(screenWidth, screenHeight, safeArea);
            if (_tabBar != null)
                _tabBar.Apply(screenWidth, screenHeight, safeArea);
            if (_hud != null)
                _hud.Apply(screenWidth, screenHeight, safeArea);
            if (_buildPanel != null)
                _buildPanel.Apply(screenWidth, screenHeight, safeArea);
            if (_staffPanel != null)
                _staffPanel.Apply(screenWidth, screenHeight, safeArea);
            if (_earnings != null && _staffPanel != null)
                _earnings.Apply(_staffPanel.Metrics);
            if (_moments != null)
                _moments.Apply(screenWidth, screenHeight, safeArea);
            if (_info != null && _hud != null)
                _info.Apply(_hud.Metrics);
            if (_growthNote != null && _hud != null)
                _growthNote.Apply(_hud.Metrics);
            SyncHud();

            _width = screenWidth < 1f ? 0 : Mathf.RoundToInt(screenWidth);
            _height = screenHeight < 1f ? 0 : Mathf.RoundToInt(screenHeight);
            _safe = safeArea;
            _layoutApplied = true;
            _openingRamps = -1;
        }

        void ApplyCurrentScreen()
        {
            var width = Screen.width;
            var height = Screen.height;
            var safe = Screen.safeArea;
            // The chips are as wide as their measured text, and text measures differently before the canvas
            // scaler has set its scale: lay out once more when that scale has changed since.
            var settled = _topBar == null || !_topBar.MeasuredAtAnotherScale;
            if (_layoutApplied && settled && width == _width && height == _height && safe == _safe)
                return;

            Apply(width, height, safe);
        }

        void Subscribe()
        {
            if (_subscribed)
                return;

            if (_topBar != null)
                _topBar.Subscribe();
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (!_subscribed)
                return;

            if (_topBar != null)
                _topBar.Unsubscribe();
            _subscribed = false;
        }
    }
}
