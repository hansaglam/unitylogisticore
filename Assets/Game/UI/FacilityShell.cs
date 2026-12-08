using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen chrome over the 3D facility scene: the shared top bar and the bottom tab bar with
    /// Facility selected. It is an overlay canvas made at play by <see cref="Ensure"/> (the facility
    /// scene is generated, so nothing here is written into it). The facility gestures ignore touches
    /// that start over this UI.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityShell : MonoBehaviour
    {
        public const string ObjectName = "FacilityShell";
        public const int SortingOrder = 10;

        ShellTopBar _topBar;
        AppTabBar _tabBar;
        bool _built;
        bool _subscribed;
        int _width = -1;
        int _height = -1;
        Rect _safe;
        bool _layoutApplied;

        public ShellTopBar TopBar => _topBar;
        public AppTabBar TabBar => _tabBar;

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
            ApplyCurrentScreen();
        }

        void OnDisable()
        {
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

            ApplyCurrentScreen();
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
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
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
