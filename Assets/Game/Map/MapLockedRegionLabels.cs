using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// v2.0 (owner, 21 Dec, item 4): quiet "Avrupa · Yakında" over the land west of Türkiye and "Asya · Yakında"
    /// over the land to the east and south-east, in the region menu's words (<see cref="MapContent.ViewEurope"/>,
    /// <see cref="MapContent.ViewAsia"/>) through <see cref="MapContent.LockedRegionSoon"/>. They show around Türkiye
    /// only, under the city names, in the map's muted ink. One that would touch a city name, lie under an open panel or
    /// be cut at its edge is hidden (owner, 22 Dec).
    /// <para>
    /// Created once beside the map in play mode, so the scene file does not change. The labels move only when the
    /// camera, the screen, the city names or the open panels changed; the copy is composed only when the language changes. A frame allocates nothing.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)]
    public sealed class MapLockedRegionLabels : MonoBehaviour
    {
        public const string ObjectName = "MapLockedRegionLabels";

        /// <summary>The labels' ink: the palette's muted ink, a little see-through.</summary>
        public static Color Ink => new Color(MapHudPalette.InkMuted.r, MapHudPalette.InkMuted.g, MapHudPalette.InkMuted.b, InkAlpha);

        public const float InkAlpha = 0.78f;

        public readonly struct Anchor
        {
            public readonly MapScope Region;
            public readonly double Latitude;
            public readonly double Longitude;

            public Anchor(MapScope region, double latitude, double longitude)
            {
                Region = region;
                Latitude = latitude;
                Longitude = longitude;
            }
        }

        /// <summary>
        /// Where the labels sit, inside the play area and well clear of Türkiye's provinces: the north Aegean off the
        /// Greek mainland (Europe; at 844×390 the label is slid in from the west edge, and this is the band where it
        /// covers no Thracian or Aegean province), the Nakhchivan–Iran border land (Asia, east) and Sinjar on the
        /// Syria–Iraq border (Asia, south-east), just under Türkiye where the tab bar leaves the map free.
        /// </summary>
        public static readonly Anchor[] Anchors =
        {
            new Anchor(MapScope.Europe, 39.1d, 24.4d),
            new Anchor(MapScope.Asia, 39.0d, 46.0d),
            new Anchor(MapScope.Asia, 36.1d, 41.2d)
        };

        /// <summary>Screen pixels a label keeps from the free map's sides when it is slid in from the edge.</summary>
        public const float EdgePixels = 6f;

        /// <summary>A label keeps this share of a city marker's touch size (<see cref="MapMarkerLod.MarkerHitPixels"/>) from every province.</summary>
        public const float MarkerClearShare = 0.25f;

        /// <summary>Design points a label keeps from a city name: nearer than this the two read as one.</summary>
        public const float NameClearPoints = 6f;

        static MapLockedRegionLabels _current;

        /// <summary>The 81 provinces' world positions, projected once.</summary>
        static Vector2[] _cityWorld;

        Camera _camera;
        MapCameraRig _rig;
        RectTransform _root;
        Canvas _canvas;
        Text[] _texts;
        LocalizedString _pattern;
        LocalizedString _europe;
        LocalizedString _asia;
        LocalizedString.ChangeHandler _onPattern;
        LocalizedString.ChangeHandler _onEurope;
        LocalizedString.ChangeHandler _onAsia;
        string _patternText = string.Empty;
        string _europeText = string.Empty;
        string _asiaText = string.Empty;
        Vector3 _lastPosition;
        float _lastSize = -1f;
        int _lastWidth;
        int _lastHeight;
        bool _dirty = true;
        MapMarkerLayer _markers;
        int _namesVersion = -1;
        readonly Rect[] _panels = new Rect[MapPanelCover.Max];
        readonly Rect[] _placedPanels = new Rect[MapPanelCover.Max];
        int _panelCount;
        int _placedPanelCount = -1;
        Rect[] _names;
        int _nameCount;

        internal int ShownCount { get; private set; }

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

        /// <summary>The map scene's region labels, created once under the map canvas, below the city names.</summary>
        public static MapLockedRegionLabels AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;

            MapCameraRig rig = null;
            Canvas canvas = null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<MapLockedRegionLabels>(true);
                if (existing != null)
                    return existing;
                if (rig == null)
                    rig = roots[i].GetComponentInChildren<MapCameraRig>(true);

                // The map canvas is the one that holds the city labels.
                if (canvas == null && roots[i].transform.Find("CityLabels") != null)
                    canvas = roots[i].GetComponent<Canvas>();
            }

            if (rig == null || canvas == null)
                return null;

            var item = new GameObject(ObjectName, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(canvas.transform, false);
            item.transform.SetAsFirstSibling();
            var labels = item.AddComponent<MapLockedRegionLabels>();
            labels._rig = rig;
            labels._camera = rig.GetComponent<Camera>();
            for (var i = 0; i < roots.Length && labels._markers == null; i++)
                labels._markers = roots[i].GetComponentInChildren<MapMarkerLayer>(true);
            labels.Build();
            return labels;
        }

        /// <summary>"{0} · Yakında" with the region's menu name; empty while either is not known yet.</summary>
        public static string Compose(string pattern, string region)
        {
            if (string.IsNullOrEmpty(pattern) || string.IsNullOrEmpty(region))
                return string.Empty;
            return pattern.Replace("{0}", region);
        }

        /// <summary>
        /// Where a label of <paramref name="textWidth"/> × <paramref name="textHeight"/> screen pixels for the anchor at
        /// <paramref name="world"/> goes: on the anchor, slid sideways to stay inside <paramref name="free"/> (the map
        /// the HUD leaves free). False when the anchor is above or below the free map, or so far beyond a side that
        /// its land is not on screen, or when the label would cover a Turkish province's marker (within
        /// <see cref="MarkerClearShare"/> of its touch size): moved to the play area's west or east edge, a label slid
        /// in from the screen's side reaches Türkiye, so it waits (owner, 21 Dec: the play area grew to 21-51°E, 33-45°N).
        /// </summary>
        public static bool TryPlace(
            Vector2 world,
            Vector2 cameraCenter,
            float orthographicSize,
            float screenWidth,
            float screenHeight,
            Rect free,
            float textWidth,
            float textHeight,
            out Vector2 screen)
        {
            var units = MapMarkerLod.UnitsPerPixel(orthographicSize, screenHeight);
            screen = MapMarkerLod.ToScreen(world, cameraCenter, units, screenWidth, screenHeight);
            var halfWidth = textWidth * 0.5f;
            var halfHeight = textHeight * 0.5f;
            if (screen.y - halfHeight < free.yMin || screen.y + halfHeight > free.yMax)
                return false;
            if (screen.x < free.xMin - halfWidth || screen.x > free.xMax + halfWidth)
                return false;

            var left = free.xMin + EdgePixels + halfWidth;
            var right = free.xMax - EdgePixels - halfWidth;
            if (left > right)
                return false;
            if (screen.x < left)
                screen.x = left;
            else if (screen.x > right)
                screen.x = right;
            return !CoversAProvince(screen, halfWidth, halfHeight, cameraCenter, units, screenWidth, screenHeight);
        }

        static bool CoversAProvince(Vector2 screen, float halfWidth, float halfHeight, Vector2 cameraCenter, float units, float screenWidth, float screenHeight)
        {
            var cities = MapCities.All;
            if (_cityWorld == null || _cityWorld.Length != cities.Length)
            {
                var world = new Vector2[cities.Length];
                for (var i = 0; i < cities.Length; i++)
                    world[i] = MapProjection.Project(cities[i].Latitude, cities[i].Longitude);
                _cityWorld = world;
            }

            var margin = MapMarkerLod.MarkerHitPixels * MarkerClearShare;
            var xMin = screen.x - halfWidth - margin;
            var xMax = screen.x + halfWidth + margin;
            var yMin = screen.y - halfHeight - margin;
            var yMax = screen.y + halfHeight + margin;
            for (var i = 0; i < _cityWorld.Length; i++)
            {
                var city = MapMarkerLod.ToScreen(_cityWorld[i], cameraCenter, units, screenWidth, screenHeight);
                if (city.x >= xMin && city.x < xMax && city.y >= yMin && city.y < yMax)
                    return true;
            }

            return false;
        }

        void OnEnable()
        {
            _current = this;
            Subscribe(true);
            _dirty = true;
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
            Subscribe(false);
        }

        void Subscribe(bool on)
        {
            if (_pattern == null)
                return;
            if (on)
            {
                _pattern.StringChanged += _onPattern;
                _europe.StringChanged += _onEurope;
                _asia.StringChanged += _onAsia;
            }
            else
            {
                _pattern.StringChanged -= _onPattern;
                _europe.StringChanged -= _onEurope;
                _asia.StringChanged -= _onAsia;
            }
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || _camera == null || _texts == null)
                return;

            var position = _camera.transform.position;
            var size = _camera.orthographicSize;
            _panelCount = MapPanelCover.Collect(gameObject.scene, Screen.width, Screen.height, _panels, 0);
            var names = _markers != null ? _markers.LabelsVersion : 0;
            if (!_dirty && names == _namesVersion && !PanelsMoved() && position == _lastPosition && Mathf.Approximately(size, _lastSize)
                && Screen.width == _lastWidth && Screen.height == _lastHeight)
                return;

            _dirty = false;
            _namesVersion = names;
            _placedPanelCount = _panelCount;
            for (var i = 0; i < _panelCount; i++)
                _placedPanels[i] = _panels[i];
            _lastPosition = position;
            _lastSize = size;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            Refresh(Screen.width, Screen.height, Screen.safeArea);
        }

        bool PanelsMoved()
        {
            if (_panelCount != _placedPanelCount)
                return true;
            for (var i = 0; i < _panelCount; i++)
            {
                if (_panels[i] != _placedPanels[i])
                    return true;
            }

            return false;
        }

        /// <summary>True when a label at <paramref name="rect"/> lies under an open panel or touches a city name.</summary>
        internal static bool Covered(Rect rect, Rect[] panels, int panelCount, Rect[] names, int nameCount)
        {
            return MapPanelCover.Touches(rect, panels, panelCount) || (names != null && MapPanelCover.Touches(rect, names, nameCount));
        }

        /// <summary>Places the labels for the camera as it is (tests call it directly). No allocation.</summary>
        internal void Refresh(int width, int height, Rect safe)
        {
            ShownCount = 0;
            var around = _rig == null || _rig.Scope == MapScope.Turkey;
            if (_canvas == null && _root != null)
                _canvas = _root.GetComponentInParent<Canvas>();
            var canvasScale = _canvas != null && _canvas.scaleFactor > 0.05f ? _canvas.scaleFactor : MapHudLayout.CanvasScale(width, height);
            var font = MapMarkerLayer.LabelFontSize(MapHudLayout.CanvasScale(width, height), false);
            var free = MapPlayArea.FreeMap(width, height, safe, UiScale.Screen(height));
            var center = new Vector2(_camera.transform.position.x, _camera.transform.position.y);
            _panelCount = MapPanelCover.Collect(gameObject.scene, width, height, _panels, 0);
            if (_names == null)
                _names = new Rect[MapCities.All.Length];
            _nameCount = _markers != null ? _markers.CopyLabelRects(width, height, _names) : 0;
            var clear = NameClearPoints * UiScale.Screen(height);
            var eventCamera = _canvas != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera ? _canvas.worldCamera : null;
            for (var i = 0; i < _texts.Length; i++)
            {
                var text = _texts[i];
                if (text == null)
                    continue;
                if (text.fontSize != font)
                    text.fontSize = font;
                var shown = around && !string.IsNullOrEmpty(text.text);
                if (shown)
                {
                    var textWidth = text.preferredWidth * canvasScale;
                    var textHeight = text.preferredHeight * canvasScale;
                    var world = MapProjection.Project(Anchors[i].Latitude, Anchors[i].Longitude);
                    var point = Vector2.zero;
                    shown = TryPlace(world, center, _camera.orthographicSize, width, height, free, textWidth, textHeight, out var screen)
                        && !Covered(new Rect(screen.x - textWidth * 0.5f - clear, screen.y - textHeight * 0.5f, textWidth + clear * 2f, textHeight), _panels, _panelCount, _names, _nameCount)
                        && RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, eventCamera, out point);
                    if (shown)
                    {
                        if ((text.rectTransform.anchoredPosition - point).sqrMagnitude > 0.01f)
                            text.rectTransform.anchoredPosition = point;
                        ShownCount++;
                    }
                }

                if (text.gameObject.activeSelf != shown)
                    text.gameObject.SetActive(shown);
            }
        }

        void Paint()
        {
            if (_texts == null)
                return;
            for (var i = 0; i < _texts.Length; i++)
            {
                var name = Anchors[i].Region == MapScope.Europe ? _europeText : _asiaText;
                var copy = Compose(_patternText, name);
                if (_texts[i] != null && _texts[i].text != copy)
                    _texts[i].text = copy;
            }

            _dirty = true;
        }

        void Build()
        {
            if (_texts != null)
                return;

            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            _canvas = _root.GetComponentInParent<Canvas>();
            _texts = new Text[Anchors.Length];
            for (var i = 0; i < Anchors.Length; i++)
            {
                var label = new GameObject(Anchors[i].Region == MapScope.Europe ? "EuropeSoon" : "AsiaSoon" + i, typeof(RectTransform), typeof(Text));
                label.hideFlags = HideFlags.DontSave;
                label.transform.SetParent(transform, false);
                var rect = (RectTransform)label.transform;
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                var text = label.GetComponent<Text>();
                text.font = ShellWidgets.Builtin();
                text.fontStyle = FontStyle.Bold;
                text.color = Ink;
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.raycastTarget = false;
                label.SetActive(false);
                _texts[i] = text;
            }

            _pattern = new LocalizedString(MapContent.Table, MapContent.LockedRegionSoon);
            _europe = new LocalizedString(MapContent.Table, MapContent.ViewEurope);
            _asia = new LocalizedString(MapContent.Table, MapContent.ViewAsia);
            _onPattern = value =>
            {
                _patternText = value ?? string.Empty;
                Paint();
            };
            _onEurope = value =>
            {
                _europeText = value ?? string.Empty;
                Paint();
            };
            _onAsia = value =>
            {
                _asiaText = value ?? string.Empty;
                Paint();
            };
            if (isActiveAndEnabled)
                Subscribe(true);
        }

        /// <summary>Test seam: the copy one language gives, painted at once.</summary>
        internal void PreviewCopy(string pattern, string europe, string asia)
        {
            _patternText = pattern ?? string.Empty;
            _europeText = europe ?? string.Empty;
            _asiaText = asia ?? string.Empty;
            Paint();
        }

        internal Text Label(int index)
        {
            return _texts != null && index >= 0 && index < _texts.Length ? _texts[index] : null;
        }
    }
}
