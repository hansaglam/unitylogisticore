using System;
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
    /// Single-scene routes between the map, Company, and Facility. Every route is landscape. The game
    /// opens on the map (the first build scene); there is no Home screen.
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
        public const LoadSceneMode NavigationMode = LoadSceneMode.Single;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _loading = false;
            BlockSceneLoad = false;
            SceneAvailableOverride = null;
            LastTab = AppTab.None;
            LastRegion = DefaultRegion;
            ClearMapRequest();
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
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
            _regionMenuRequest = regionMenu;
            LastTab = TabFor(module);
            _mapRequest = module;
            _hasMapRequest = true;
            Go(MapDestination);
            DeliverMapRequest();
        }

        public static void ShowTab(AppTab tab)
        {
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

            _loading = true;
            try
            {
                // Single-mode load enables the incoming scene before the outgoing scene
                // unloads. EventSystem.current stays the first enabled system, so the
                // outgoing one would keep input and the editor would warn until unload.
                // Deactivate it first. The incoming scene brings its own system.
                DeactivateEventSystems();
                SceneManager.LoadScene(destination.SceneName, NavigationMode);
            }
            finally
            {
                _loading = false;
            }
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

        static void DeactivateEventSystems()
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
                        if (system != null && system.gameObject.activeSelf)
                            system.gameObject.SetActive(false);
                    }
                }
            }
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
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
