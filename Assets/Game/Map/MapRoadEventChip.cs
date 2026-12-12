using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The short chip of a tapped road event icon (owner feedback on İ4): the event's icon, its localized name and
    /// the extra time from the getMyRoadEvents DTO, e.g. "Yol çalışması · +25 dk". It shows above the icon for
    /// <see cref="ShowSeconds"/>, follows it while the map moves and fades out. Display only: nothing is computed and
    /// nothing is sent. Built like <see cref="MapLockedHint"/> on the map canvas in play mode; the copy is built on
    /// the tap, a frame only fades and places the chip, so it allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoadEventChip : MonoBehaviour
    {
        public const string ObjectName = "MapRoadEventChip";
        public const float ShowSeconds = 3f;
        public const float FadeSeconds = 0.35f;

        /// <summary>Screen pixels (1080p) the chip sits above the icon's centre, clear of the icon.</summary>
        public const float LiftPixels = 34f;

        static MapRoadEventChip _current;

        Camera _camera;
        RectTransform _root;
        Canvas _canvas;
        RectTransform _chip;
        Image _icon;
        Text _text;
        CanvasGroup _group;
        float _left;
        Vector3 _world;

        internal bool Showing => _chip != null && _chip.gameObject.activeSelf;
        internal string CopyText => _text != null ? _text.text : "";
        internal Sprite IconSprite => _icon != null ? _icon.sprite : null;
        internal float Alpha => _group != null ? _group.alpha : 0f;
        internal RectTransform ChipRect => _chip;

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

        /// <summary>The map scene's event chip, created once under the map canvas (play mode).</summary>
        public static MapRoadEventChip AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;

            Camera camera = null;
            Canvas canvas = null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<MapRoadEventChip>(true);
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

        internal static MapRoadEventChip Create(GameObject item, Camera camera)
        {
            var chip = item.GetComponent<MapRoadEventChip>();
            if (chip == null)
                chip = item.AddComponent<MapRoadEventChip>();
            chip._camera = camera;
            chip.Build();
            return chip;
        }

        /// <summary>A tap on the map: shows the chip when it hit a road event icon. True when it did.</summary>
        public static bool TapAt(Vector2 screen)
        {
            if (_current == null || _current._camera == null)
                return false;
            var layer = MapRoadEventLayer.Current;
            var camera = _current._camera;
            var centre = camera.transform.position;
            return _current.Tap(layer, screen, new Vector2(centre.x, centre.y), camera.orthographicSize, Screen.width, Screen.height);
        }

        /// <summary>Hit-tests <paramref name="layer"/>'s icons and shows the chip for the one tapped (tests drive it).</summary>
        internal bool Tap(MapRoadEventLayer layer, Vector2 screen, Vector2 cameraCenter, float orthographicSize, float width, float height)
        {
            if (layer == null)
                return false;
            var index = layer.HitAt(screen, cameraCenter, orthographicSize, width, height);
            if (index < 0)
                return false;
            Show(layer.TypeAt(index), layer.MinutesAt(index), layer.PositionAt(index));
            return true;
        }

        /// <summary>The chip's copy: the event's localized name and "+" the DTO's extra time (name only without one).</summary>
        public static string Copy(MapRoadEventType type, int extraMinutes)
        {
            var name = Line(MapDispatchCopy.EventKey(type));
            var extra = MapDispatchCopy.Minutes(extraMinutes, LocaleService.CurrentCulture);
            if (extraMinutes <= 0 || extra.Length == 0)
                return name;
            return MapDispatchCopy.Format(Line(OpsContent.RoadEventChip), name, extra, LocaleService.CurrentCulture);
        }

        internal void Show(MapRoadEventType type, int extraMinutes, Vector3 world)
        {
            Build();
            _world = world;
            _text.text = Copy(type, extraMinutes);
            _icon.sprite = UiIcons.Get(MapDispatchCopy.EventIcon(type));
            _left = ShowSeconds;
            _group.alpha = 1f;
            if (!_chip.gameObject.activeSelf)
                _chip.gameObject.SetActive(true);
            Follow(Screen.width, Screen.height);
        }

        void OnEnable()
        {
            _current = this;
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || _chip == null)
                return;
            Tick(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        /// <summary>Counts the chip down, fades its last <see cref="FadeSeconds"/> and keeps it over the icon. No allocation.</summary>
        internal void Tick(float seconds, int width, int height)
        {
            if (!Showing)
                return;
            _left -= Mathf.Max(0f, seconds);
            if (_left <= 0f)
            {
                _left = 0f;
                _chip.gameObject.SetActive(false);
                return;
            }

            _group.alpha = Mathf.Clamp01(_left / FadeSeconds);
            Follow(width, height);
        }

        void Follow(int width, int height)
        {
            if (_camera == null || _root == null)
                return;
            var screen = _camera.WorldToScreenPoint(_world);
            var lift = LiftPixels * (height < 1 ? 1f : height / 1080f);
            if (_canvas == null)
                _canvas = _root.GetComponentInParent<Canvas>();
            var eventCamera = _canvas != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera ? _canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, new Vector2(screen.x, screen.y + lift), eventCamera, out var local)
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

            var chip = new GameObject("EventChip", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            chip.hideFlags = HideFlags.DontSave;
            chip.transform.SetParent(transform, false);
            _chip = (RectTransform)chip.transform;
            _chip.anchorMin = new Vector2(0.5f, 0.5f);
            _chip.anchorMax = new Vector2(0.5f, 0.5f);
            _chip.pivot = new Vector2(0.5f, 0f);
            var background = chip.GetComponent<Image>();
            background.color = MapHudPalette.Chip;
            background.raycastTarget = false;
            var outline = chip.AddComponent<Outline>();
            outline.effectColor = MapDispatchCopy.EventColor;
            outline.effectDistance = new Vector2(1f, -1f);
            _group = chip.GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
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

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            icon.hideFlags = HideFlags.DontSave;
            icon.transform.SetParent(chip.transform, false);
            _icon = icon.GetComponent<Image>();
            _icon.sprite = UiIcons.Get(UiIcons.RoadEvent);
            _icon.color = MapDispatchCopy.EventColor;
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;
            var iconSize = icon.GetComponent<LayoutElement>();
            iconSize.preferredWidth = 18f;
            iconSize.preferredHeight = 18f;

            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.hideFlags = HideFlags.DontSave;
            label.transform.SetParent(chip.transform, false);
            _text = label.GetComponent<Text>();
            _text.font = ShellWidgets.Builtin();
            _text.fontSize = 16;
            _text.fontStyle = FontStyle.Bold;
            _text.color = MapHudPalette.Text;
            _text.alignment = TextAnchor.MiddleLeft;
            _text.raycastTarget = false;
            _text.supportRichText = false;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            chip.SetActive(false);
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : MapDispatchCard.Resolve(key) ?? "";
        }
    }
}
