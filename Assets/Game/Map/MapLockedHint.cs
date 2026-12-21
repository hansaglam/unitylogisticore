using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The lock tag on Europe (İ2, v2.0): a small chip with the Material Symbols lock and "Yakında"
    /// (<see cref="MapContent.LockedSoon"/>). It shows where the player taps a European country, for
    /// <see cref="TapSeconds"/>, and stays on the nearest European country while the view rests over Europe at
    /// country zoom or closer. No data, no command: a locked region only says it is coming.
    /// <para>
    /// Created once beside the map in play mode, so the scene file does not change. The view check runs only when
    /// the camera has moved and at most every <see cref="ViewCheckSeconds"/>; a frame allocates nothing.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapLockedHint : MonoBehaviour
    {
        public const string ObjectName = "MapLockedHint";
        public const float TapSeconds = 2.6f;
        public const float ViewCheckSeconds = 0.25f;

        /// <summary>The view tag shows while the camera is no wider than this share of the Europe framing.</summary>
        public const float ViewFrameShare = 1.05f;

        /// <summary>Screen pixels (1080p) the chip sits below a country anchor, clear of the country's name.</summary>
        public const float AnchorDropPixels = 30f;

        static MapLockedHint _current;

        Camera _camera;
        RectTransform _root;
        Canvas _canvas;
        RectTransform _chip;
        Text _text;
        CanvasGroup _group;
        LocalizedString _copy;
        LocalizedString.ChangeHandler _handler;
        float _tapLeft;
        Vector2 _tapScreen;
        int _viewCountry = -1;
        float _viewCheck;
        Vector3 _lastPosition;
        float _lastSize = -1f;

        /// <summary>The country the chip shows for (index into <see cref="MapCountryCatalog.All"/>), or −1.</summary>
        internal int ShownCountry { get; private set; } = -1;

        internal bool Showing => _chip != null && _chip.gameObject.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _current = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            var active = SceneManager.GetActiveScene();
            if (active.IsValid())
                AttachTo(active);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            AttachTo(scene);
        }

        /// <summary>The map scene's lock tag, created once under the map canvas (play mode).</summary>
        public static MapLockedHint AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;

            Camera camera = null;
            Canvas canvas = null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<MapLockedHint>(true);
                if (existing != null)
                    return existing;
                if (camera == null)
                {
                    var rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                    if (rig != null)
                        camera = rig.GetComponent<Camera>();
                }

                // The map canvas is the one that holds the city labels.
                if (canvas == null && roots[i].transform.Find("CityLabels") != null)
                    canvas = roots[i].GetComponent<Canvas>();
            }

            if (camera == null || canvas == null)
                return null;

            var item = new GameObject(ObjectName, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(canvas.transform, false);
            return Create(item, camera);
        }

        internal static MapLockedHint Create(GameObject item, Camera camera)
        {
            var hint = item.GetComponent<MapLockedHint>();
            if (hint == null)
                hint = item.AddComponent<MapLockedHint>();
            hint._camera = camera;
            hint.Build();
            return hint;
        }

        /// <summary>A tap on the map that hit no city: shows the tag there when the point is a locked country.</summary>
        public static bool TapAt(Vector2 screen)
        {
            return _current != null && _current.Tap(screen);
        }

        internal bool Tap(Vector2 screen)
        {
            if (_camera == null || !TryCountryAt(screen, out var country))
                return false;

            _tapScreen = screen;
            _tapLeft = TapSeconds;
            Show(country, screen);
            return true;
        }

        bool TryCountryAt(Vector2 screen, out int country)
        {
            country = -1;
            var world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -MapCameraRig.CameraZ));
            if (!MapProjection.TryUnproject(new Vector2(world.x, world.y), out var latitude, out var longitude))
                return false;
            return MapLockedRegions.TryLockedCountry(latitude, longitude, out country);
        }

        void OnEnable()
        {
            _current = this;
            if (_copy != null && _handler != null)
                _copy.StringChanged += _handler;
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
            if (_copy != null && _handler != null)
                _copy.StringChanged -= _handler;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || _camera == null || _chip == null)
                return;
            Tick(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        /// <summary>Advances the tap timer and the view check (tests drive it directly). No allocation.</summary>
        internal void Tick(float seconds, int width, int height)
        {
            if (_tapLeft > 0f)
            {
                _tapLeft -= seconds;
                if (_tapLeft > 0f)
                {
                    _group.alpha = Mathf.Clamp01(_tapLeft / 0.35f);
                    return;
                }

                _tapLeft = 0f;
                _lastSize = -1f;
            }

            var position = _camera.transform.position;
            var size = _camera.orthographicSize;
            _viewCheck -= seconds;
            if (_viewCheck > 0f || (position == _lastPosition && Mathf.Approximately(size, _lastSize)))
            {
                if (_viewCountry >= 0)
                    Place(Anchor(_viewCountry, width, height));
                return;
            }

            _viewCheck = ViewCheckSeconds;
            _lastPosition = position;
            _lastSize = size;
            _viewCountry = ViewCountry(size, width, height);
            if (_viewCountry < 0)
            {
                Hide();
                return;
            }

            Show(_viewCountry, Anchor(_viewCountry, width, height));
        }

        int ViewCountry(float size, int width, int height)
        {
            var aspect = _camera.aspect < 0.05f ? (height < 1 ? 1f : width / (float)height) : _camera.aspect;
            if (!MapFrames.TryProjected(MapScope.Europe, out var min, out var max))
                return -1;
            MapViewMath.Fit(min, max, aspect, MapFrames.TurkeyFocusPadding, out _, out var europe);
            if (size > europe * ViewFrameShare)
                return -1;
            var centre = new Vector2(width * 0.5f, height * 0.5f);
            return TryCountryAt(centre, out var country) ? country : -1;
        }

        Vector2 Anchor(int country, int width, int height)
        {
            var entry = MapCountryCatalog.All[country];
            var world = MapProjection.Project(entry.Latitude, entry.Longitude);
            var screen = _camera.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
            return new Vector2(screen.x, screen.y - AnchorDropPixels * (height < 1 ? 1f : height / 1080f));
        }

        void Show(int country, Vector2 screen)
        {
            ShownCountry = country;
            if (!_chip.gameObject.activeSelf)
                _chip.gameObject.SetActive(true);
            _group.alpha = 1f;
            Place(screen);
        }

        void Hide()
        {
            ShownCountry = -1;
            if (_chip.gameObject.activeSelf)
                _chip.gameObject.SetActive(false);
        }

        void Place(Vector2 screen)
        {
            if (_root == null)
                return;
            if (_canvas == null)
                _canvas = _root.GetComponentInParent<Canvas>();
            var eventCamera = _canvas != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera ? _canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, eventCamera, out var local)
                && (_chip.anchoredPosition - local).sqrMagnitude > 0.01f)
                _chip.anchoredPosition = local;
        }

        void Build()
        {
            if (_chip != null)
                return;

            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;

            _chip = BuildChip(transform, "LockChip", 16, 18f, out _text, out _group);
            var chip = _chip.gameObject;

            _copy = new LocalizedString(MapContent.Table, MapContent.LockedSoon);
            _handler = value =>
            {
                if (_text != null)
                    _text.text = value ?? string.Empty;
            };
            if (isActiveAndEnabled)
                _copy.StringChanged += _handler;
            chip.SetActive(false);
        }

        /// <summary>
        /// The lock chip: glass (<see cref="MapHudPalette.Chip"/>) with a thin rule, the Material Symbols lock and a
        /// bold line of text, sized to its content and blind to touches. Shared with the region menu's locked notice
        /// (<see cref="MapCommandShell"/>), so both read the same. Starts inactive in the caller's hands.
        /// </summary>
        internal static RectTransform BuildChip(Transform parent, string name, int fontSize, float iconSize, out Text text, out CanvasGroup group)
        {
            var chip = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            chip.hideFlags = HideFlags.DontSave;
            chip.transform.SetParent(parent, false);
            var rect = (RectTransform)chip.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            var background = chip.GetComponent<Image>();
            background.color = MapHudPalette.Chip;
            background.raycastTarget = false;
            var outline = chip.AddComponent<Outline>();
            outline.effectColor = MapHudPalette.Rule;
            outline.effectDistance = new Vector2(1f, -1f);
            group = chip.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var layout = chip.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 12, 5, 5);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = chip.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var icon = new GameObject("Lock", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            icon.hideFlags = HideFlags.DontSave;
            icon.transform.SetParent(chip.transform, false);
            var iconImage = icon.GetComponent<Image>();
            iconImage.sprite = UiIcons.Get(UiIcons.Lock);
            iconImage.color = MapHudPalette.Accent;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            var iconLayout = icon.GetComponent<LayoutElement>();
            iconLayout.preferredWidth = iconSize;
            iconLayout.preferredHeight = iconSize;

            var label = new GameObject("Soon", typeof(RectTransform), typeof(Text));
            label.hideFlags = HideFlags.DontSave;
            label.transform.SetParent(chip.transform, false);
            text = label.GetComponent<Text>();
            text.font = ShellWidgets.Builtin();
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = MapHudPalette.Text;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return rect;
        }
    }
}
