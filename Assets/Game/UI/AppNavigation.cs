using System;
using System.Collections.Generic;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace LogistiCore.UI
{
    /// <summary>
    /// The five bottom tabs, in bar order.
    /// </summary>
    public enum AppTab
    {
        None = -1,
        WorldMap = 0,
        Facility = 1,
        Contracts = 2,
        Fleet = 3,
        Company = 4
    }

    /// <summary>
    /// Routes between the map, Company, and Facility. Every route is landscape. The game opens on the map (the
    /// first build scene); there is no Home screen.
    /// <para>
    /// The map stays loaded. Company and Facility load next to it (<see cref="NavigationMode"/>, asynchronously)
    /// and become the active scene, so their light and render settings apply; in the frame a screen arrives the
    /// map is hidden: its root objects are switched off, which stops its camera, audio listener, canvases, input
    /// and every per-frame job. Going back switches the screen off, the map on again, and unloads the screen
    /// behind it. No route collects garbage or scans for unused assets. What an unloaded screen leaves behind
    /// (the meshes saved inside the Facility scene, which the engine keeps after the scene is gone) is freed by
    /// one scan a frame or more after the map is back on screen (<see cref="CleanUpBehindMap"/>), never in the
    /// frame of a tap and never while a screen loads, and by the same scan when the device reports low memory
    /// (<see cref="HandleLowMemory"/>). While a screen loads no other route starts.
    /// When the map is not loaded (a test or an editor session that starts on another scene) the old route is
    /// used: one synchronous Single load.
    /// </para>
    /// Tabs that live inside the map (Contracts, Fleet, and Facility while its scene is missing)
    /// leave one pending map panel request that the map command shell takes when it is enabled.
    /// There is no persistent navigation object.
    /// </summary>
    public static class AppNavigation
    {
        public const string MapSceneName = "WorldMapVerticalSlice";
        public const string CompanySceneName = "Company";
        public const string FacilitySceneName = "Facility";
        public const string MapScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        public const string CompanyScenePath = "Assets/Game/Scenes/Company.unity";
        public const string FacilityScenePath = "Assets/Game/Scenes/Facility.unity";
        /// <summary>How Company and Facility load: next to the map, which is never unloaded by a route.</summary>
        public const LoadSceneMode NavigationMode = LoadSceneMode.Additive;
        public const int TabCount = 5;

        public static readonly AppTab[] Tabs =
        {
            AppTab.WorldMap,
            AppTab.Facility,
            AppTab.Contracts,
            AppTab.Fleet,
            AppTab.Company
        };

        public readonly struct Destination
        {
            public readonly string SceneName;
            public readonly ScreenLayoutMode Layout;

            public Destination(string sceneName, ScreenLayoutMode layout)
            {
                SceneName = sceneName;
                Layout = layout;
            }
        }

        public static Destination MapDestination =>
            new Destination(MapSceneName, ScreenLayoutMode.Landscape);

        public static Destination CompanyDestination =>
            new Destination(CompanySceneName, ScreenLayoutMode.Landscape);

        public static Destination FacilityDestination =>
            new Destination(FacilitySceneName, ScreenLayoutMode.Landscape);

        public static Destination LastDestination { get; private set; }

        /// <summary>
        /// The tab the player picked last. The map highlights from its own open panel instead.
        /// </summary>
        public static AppTab LastTab { get; private set; } = AppTab.None;

        /// <summary>
        /// Edit Mode tests set this so a route can be checked without replacing the open scene.
        /// </summary>
        internal static bool BlockSceneLoad { get; set; }

        /// <summary>
        /// Tests replace the scene check. Null means Application.CanStreamedLevelBeLoaded.
        /// </summary>
        internal static Func<string, bool> SceneAvailableOverride { get; set; }

        /// <summary>
        /// Index into <see cref="MapContent.RegionViews"/> the map opens on (Turkey).
        /// </summary>
        public const int DefaultRegion = 1;

        /// <summary>
        /// The map region shown last, so the top bar off the map names the same region the map shows.
        /// </summary>
        public static int LastRegion { get; private set; } = DefaultRegion;

        static bool _loading;
        static bool _hasMapRequest;
        static MapModule _mapRequest;
        static bool _regionMenuRequest;
        // What hiding the map switched off, so showing it switches exactly those on again.
        static readonly List<GameObject> _mapOff = new List<GameObject>(8);
        // The screen loaded next to the map, the one a new screen replaces, and the one being unloaded.
        static Scene _screen;
        static Scene _leftScreen;
        static AsyncOperation _unload;
        // A screen was unloaded and the scan that frees what it left behind has not run since.
        static bool _cleanupOwed;
        // The frame the hidden map was shown again; the scan runs in a later one.
        static int _mapShownFrame;
        static AsyncOperation _cleanup;

        /// <summary>True from the moment a screen is asked for until it is there. No other route starts meanwhile.</summary>
        public static bool Loading => _loading;

        /// <summary>Edit Mode tests stand in for a screen that is on its way (nothing loads outside Play).</summary>
        internal static void SetLoadingForTests(bool loading)
        {
            _loading = loading;
        }

        /// <summary>True while the screen that was left is still being unloaded behind the one now showing.</summary>
        public static bool Unloading => _unload != null && !_unload.isDone;

        /// <summary>True while the map is loaded but switched off behind Company or Facility.</summary>
        public static bool MapHidden => _mapOff.Count > 0;

        /// <summary>How many times the hidden map was shown again; a screen moment compares it to greet a return.</summary>
        public static int MapReturns { get; private set; }

        /// <summary>How many times low memory asked for the unused-asset scan (tests read it).</summary>
        internal static int LowMemoryCleanups { get; private set; }

        /// <summary>How many times the scan ran behind a map that was back on screen (tests read it).</summary>
        internal static int ReturnCleanups { get; private set; }

        /// <summary>True from the unloading of a screen until the scan that frees what it left has been asked for.</summary>
        internal static bool CleanupOwed => _cleanupOwed;

        /// <summary>True while the scan asked for behind the map has not finished.</summary>
        internal static bool Cleaning => _cleanup != null && !_cleanup.isDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _loading = false;
            BlockSceneLoad = false;
            SceneAvailableOverride = null;
            LastTab = AppTab.None;
            LastRegion = DefaultRegion;
            ClearMapRequest();
            ForgetScreens();
            MapReturns = 0;
            LowMemoryCleanups = 0;
            ReturnCleanups = 0;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.lowMemory -= HandleLowMemory;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.lowMemory -= HandleLowMemory;
            Application.lowMemory += HandleLowMemory;
        }

        /// <summary>
        /// The device is short of memory: the one moment the unused-asset scan runs. Routes never run it, so what a
        /// screen loaded stays for its next visit until the system asks for the memory back.
        /// </summary>
        internal static void HandleLowMemory()
        {
            LowMemoryCleanups++;
            Resources.UnloadUnusedAssets();
        }

        /// <summary>
        /// The tab bar asks this every frame it has no tap to act on. It does something once per visit to a screen:
        /// when that screen has been unloaded, the map is back on screen since an earlier frame and no screen is on
        /// its way, the unused-asset scan runs, so a screen's leftovers do not pile up visit after visit. A route
        /// never waits for it: a screen asked for before the scan was started simply leaves it owed until the map
        /// is back the next time.
        /// </summary>
        internal static bool CleanUpBehindMap(int frame)
        {
            if (!_cleanupOwed || _loading || frame <= _mapShownFrame || MapHidden || _screen.IsValid() || Unloading)
                return false;

            _cleanupOwed = false;
            ReturnCleanups++;
            _cleanup = Resources.UnloadUnusedAssets();
            return true;
        }

        /// <summary>Edit Mode tests stand in for a screen that was unloaded in <paramref name="frame"/> (nothing loads outside Play).</summary>
        internal static void OweCleanupForTests(int frame)
        {
            _cleanupOwed = true;
            _mapShownFrame = frame;
        }

        public static void ShowMap()
        {
            ShowMapPanel(MapModule.None);
        }

        /// <summary>
        /// The region selector off the map: opens the map with its region menu open.
        /// </summary>
        public static void ShowMapRegions()
        {
            RequestMap(MapModule.None, true);
        }

        /// <summary>
        /// The map shell records the region it shows.
        /// </summary>
        public static void RememberRegion(int index)
        {
            if (index >= 0 && index < MapContent.RegionViews.Length)
                LastRegion = index;
        }

        public static void ShowCompany()
        {
            if (_loading)
                return;

            LastTab = AppTab.Company;
            ClearMapRequest();
            Go(CompanyDestination);
        }

        /// <summary>
        /// Opens the map with one management panel, or with every panel closed for <see cref="MapModule.None"/>.
        /// </summary>
        public static void ShowMapPanel(MapModule module)
        {
            RequestMap(module, false);
        }

        /// <summary>
        /// Every map request replaces the previous one, so a region-menu request never outlives the
        /// navigation that made it.
        /// </summary>
        static void RequestMap(MapModule module, bool regionMenu)
        {
            if (_loading)
                return;

            _regionMenuRequest = regionMenu;
            LastTab = TabFor(module);
            _mapRequest = module;
            _hasMapRequest = true;
            Go(MapDestination);
            DeliverMapRequest();
        }

        public static void ShowTab(AppTab tab)
        {
            // A screen is on its way: nothing else is asked for until it is there.
            if (_loading)
                return;

            AppAnalytics.Events.ScreenView(tab);
            switch (tab)
            {
                case AppTab.WorldMap:
                case AppTab.Contracts:
                case AppTab.Fleet:
                    ShowMapPanel(MapModuleFor(tab));
                    break;

                case AppTab.Facility:
                    if (FacilityAvailable)
                    {
                        LastTab = AppTab.Facility;
                        ClearMapRequest();
                        Go(FacilityDestination);
                    }
                    else
                    {
                        // The Facility scene is built on another branch. Until it is in the build,
                        // the existing warehouse panel stands in for it instead of a failed load.
                        ShowMapPanel(MapModule.Warehouses);
                    }

                    break;

                case AppTab.Company:
                    ShowCompany();
                    break;
            }
        }

        /// <summary>
        /// The scene a tab opens today, including the Facility fallback.
        /// </summary>
        public static Destination TabDestination(AppTab tab)
        {
            switch (tab)
            {
                case AppTab.Facility:
                    return FacilityAvailable ? FacilityDestination : MapDestination;
                case AppTab.Company:
                    return CompanyDestination;
                default:
                    return MapDestination;
            }
        }

        /// <summary>
        /// The map panel a tab opens. Facility uses the warehouse panel only while its scene is missing.
        /// </summary>
        public static MapModule MapModuleFor(AppTab tab)
        {
            switch (tab)
            {
                case AppTab.Contracts:
                    return MapModule.Jobs;
                case AppTab.Fleet:
                    return MapModule.Fleet;
                case AppTab.Facility:
                    return FacilityAvailable ? MapModule.None : MapModule.Warehouses;
                default:
                    return MapModule.None;
            }
        }

        /// <summary>
        /// The tab that owns a map panel. Market belongs to Company; Road stays on the world map.
        /// </summary>
        public static AppTab TabFor(MapModule module)
        {
            switch (module)
            {
                case MapModule.Jobs:
                    return AppTab.Contracts;
                case MapModule.Fleet:
                    return AppTab.Fleet;
                case MapModule.Warehouses:
                    return AppTab.Facility;
                case MapModule.Market:
                    return AppTab.Company;
                default:
                    return AppTab.WorldMap;
            }
        }

        public static bool FacilityAvailable => SceneAvailable(FacilitySceneName);

        static bool SceneAvailable(string sceneName)
        {
            if (SceneAvailableOverride != null)
                return SceneAvailableOverride(sceneName);

            return Application.CanStreamedLevelBeLoaded(sceneName);
        }

        /// <summary>
        /// The map shell calls this once it is enabled. A request is taken at most once.
        /// </summary>
        public static bool TryTakeMapRequest(out MapModule module)
        {
            module = _mapRequest;
            if (!_hasMapRequest)
                return false;

            // The region-menu flag stays for TryTakeRegionMenuRequest, which the shell asks next.
            _hasMapRequest = false;
            _mapRequest = MapModule.None;
            return true;
        }

        /// <summary>
        /// The map shell calls this with its panel request. True at most once per <see cref="ShowMapRegions"/>.
        /// </summary>
        public static bool TryTakeRegionMenuRequest()
        {
            if (!_regionMenuRequest)
                return false;

            _regionMenuRequest = false;
            return true;
        }

        internal static bool HasMapRequest => _hasMapRequest;

        internal static void ClearMapRequest()
        {
            _hasMapRequest = false;
            _mapRequest = MapModule.None;
            _regionMenuRequest = false;
        }

        public static void Go(Destination destination)
        {
            LastDestination = destination;
            ScreenLayouts.Apply(destination.Layout);

            var active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.name == destination.SceneName)
                return;

            if (BlockSceneLoad || _loading)
                return;

            var map = SceneManager.GetSceneByName(MapSceneName);
            if (Application.isPlaying && map.IsValid() && map.isLoaded)
            {
                if (destination.SceneName == MapSceneName)
                    ReturnToMap(map);
                else
                    LoadBesideMap(map, active, destination.SceneName);
                return;
            }

            _loading = true;
            try
            {
                // Single-mode load enables the incoming scene before the outgoing scene
                // unloads. EventSystem.current stays the first enabled system, so the
                // outgoing one would keep input and the editor would warn until unload.
                // Deactivate it first. The incoming scene brings its own system.
                DeactivateEventSystems(default);
                SceneManager.LoadScene(destination.SceneName, LoadSceneMode.Single);
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>
        /// Company or Facility next to the living map. Input goes quiet now (the incoming screen brings its own
        /// event system, and two must never be enabled together); the rest happens when the screen is there
        /// (<see cref="OnSceneLoaded"/>). Until then the screen being left stays up under the tab bar's veil.
        /// </summary>
        static void LoadBesideMap(Scene map, Scene active, string sceneName)
        {
            _loading = true;
            _leftScreen = active != map && active.IsValid() ? active : default;
            DeactivateEventSystems(map);
            var load = SceneManager.LoadSceneAsync(sceneName, NavigationMode);
            if (load != null)
                return;

            // Not in the build: nothing is coming, so the screen that is up takes its input back.
            _loading = false;
            _leftScreen = default;
            if (!_screen.IsValid())
            {
                ShowMapObjects();
                return;
            }

            var roots = _screen.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var systems = roots[i].GetComponentsInChildren<EventSystem>(true);
                for (var n = 0; n < systems.Length; n++)
                    systems[n].gameObject.SetActive(true);
            }
        }

        /// <summary>
        /// Back to the map in this very call: the screen goes dark, the map comes back as it was left and is the
        /// active scene again, and the screen unloads behind it.
        /// </summary>
        static void ReturnToMap(Scene map)
        {
            var screen = _screen;
            _screen = default;
            // The map is the active scene and the return is counted before its objects wake up, so what they do
            // on waking (greeting the screen, taking the pending panel request) already sees the map as current.
            SceneManager.SetActiveScene(map);
            MapReturns++;
            if (screen.IsValid() && screen.isLoaded)
                SetRootsActive(screen, false);
            ShowMapObjects();
            _mapShownFrame = Time.frameCount;
            if (screen.IsValid() && screen.isLoaded)
            {
                _unload = SceneManager.UnloadSceneAsync(screen);
                _cleanupOwed = true;
            }
        }

        /// <summary>Switches off the map's root objects that are on, and remembers them.</summary>
        static void HideMapObjects(Scene map)
        {
            var roots = map.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (!roots[i].activeSelf)
                    continue;
                roots[i].SetActive(false);
                _mapOff.Add(roots[i]);
            }
        }

        /// <summary>Switches on again what hiding the map (and quieting its input) switched off.</summary>
        static void ShowMapObjects()
        {
            for (var i = 0; i < _mapOff.Count; i++)
            {
                if (_mapOff[i] != null)
                    _mapOff[i].SetActive(true);
            }

            _mapOff.Clear();
        }

        static void SetRootsActive(Scene scene, bool active)
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (roots[i].activeSelf != active)
                    roots[i].SetActive(active);
            }
        }

        static void ForgetScreens()
        {
            _mapOff.Clear();
            _screen = default;
            _leftScreen = default;
            _unload = null;
            _cleanupOwed = false;
            _cleanup = null;
        }

        /// <summary>
        /// When the map is already the active scene, no load happens, so the open shell takes the request now.
        /// After a load, the new shell takes it from its own OnEnable.
        /// </summary>
        static void DeliverMapRequest()
        {
            if (!_hasMapRequest)
                return;

            var active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isLoaded || active.name != MapSceneName)
                return;

            var shell = MapCommandShell.Find(active);
            if (shell != null)
                shell.TakeNavigationRequest();
        }

        /// <summary>
        /// The screen asked for is loaded (its objects are awake, nothing of it was drawn yet): it becomes the
        /// active scene, the map is hidden, and a screen it replaces goes dark and unloads. All in this call, so
        /// no frame shows two screens, two cameras or two audio listeners.
        /// </summary>
        static void ScreenArrived(Scene scene)
        {
            SceneManager.SetActiveScene(scene);
            var map = SceneManager.GetSceneByName(MapSceneName);
            if (map.IsValid() && map.isLoaded)
                HideMapObjects(map);

            var left = _leftScreen;
            _leftScreen = default;
            _screen = scene;
            if (left.IsValid() && left.isLoaded && left != scene)
            {
                SetRootsActive(left, false);
                _unload = SceneManager.UnloadSceneAsync(left);
                // Freed when the map is back; with a screen up nothing is scanned.
                _cleanupOwed = true;
            }
        }

        /// <summary>
        /// Switches every enabled event system off. Those of <paramref name="map"/> (the scene that stays) are
        /// remembered, so showing the map switches them on again.
        /// </summary>
        static void DeactivateEventSystems(Scene map)
        {
            var count = SceneManager.sceneCount;
            for (var s = 0; s < count; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                var roots = scene.GetRootGameObjects();
                for (var i = 0; i < roots.Length; i++)
                {
                    var systems = roots[i].GetComponentsInChildren<EventSystem>(true);
                    for (var n = 0; n < systems.Length; n++)
                    {
                        var system = systems[n];
                        if (system == null || !system.gameObject.activeSelf)
                            continue;
                        system.gameObject.SetActive(false);
                        if (scene == map)
                            _mapOff.Add(system.gameObject);
                    }
                }
            }
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                // Everything before this scene is gone, a hidden map included.
                ForgetScreens();
            }
            else if (_loading && scene.name != MapSceneName)
            {
                ScreenArrived(scene);
            }

            _loading = false;
            if (scene.name == CompanySceneName
                || scene.name == MapSceneName
                || scene.name == FacilitySceneName)
            {
                ScreenLayouts.Apply(ScreenLayoutMode.Landscape);
            }
        }
    }
}
