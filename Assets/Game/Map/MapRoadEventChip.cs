using LogistiCore.Localization;
using LogistiCore.Backend;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The short chip of a tapped road event icon (owner feedback on İ4, İ10 place names): where it is, the event's
    /// localized name and the extra time from the getMyRoadEvents DTO, e.g. "Bolu Dağı · Kar · +1 sa 30 dk". The place
    /// is the DTO's <c>placeKey</c> named from the Map table, or, without one, the corridor's end cities ("Düzce –
    /// Bolu"); a clear road shows the time it saves ("… · Yol bomboş · −12 dk") in cyan. It shows above the icon for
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

        /// <summary>Points between the top of the event's picture and the chip.</summary>
        public const float GapPoints = 5f;
        public const float TextPoints = 14f;

        /// <summary>Between the two end cities of an unnamed corridor: "Düzce – Bolu".</summary>
        public const string EndsSeparator = " – ";

        static MapRoadEventChip _current;

        Camera _camera;
        RectTransform _root;
        Canvas _canvas;
        RectTransform _chip;
        Image _icon;
        LayoutElement _iconSize;
        Image _background;
        HorizontalLayoutGroup _layout;
        int _fontSize;
        Text _text;
        CanvasGroup _group;
        float _left;
        Vector3 _world;
        float _tall;

        internal bool Showing => _chip != null && _chip.gameObject.activeSelf;
        internal string CopyText => _text != null ? _text.text : "";
        internal Sprite IconSprite => _icon != null ? _icon.sprite : null;
        internal float Alpha => _group != null ? _group.alpha : 0f;
        internal RectTransform ChipRect => _chip;

        /// <summary>The map scene's chip (set on create, so Edit mode tests have it too).</summary>
        internal static MapRoadEventChip Current => _current;

        /// <summary>
        /// The screen rectangle the open chip of <paramref name="scene"/> covers, for the map's city, sea and country
        /// names to keep out of (owner, 20 Dec: no readable map text under a chip); false when no chip shows.
        /// </summary>
        internal static bool TryCovered(Scene scene, Vector2 cameraCenter, float orthographicSize, float width, float height, out Rect rect)
        {
            rect = default;
            var chip = _current;
            return chip != null && chip.gameObject.scene == scene && chip.TryScreenRect(cameraCenter, orthographicSize, width, height, out rect);
        }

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
            _current = chip;
            return chip;
        }

        /// <summary>
        /// A tap on the map: shows the chip when it hit a road event, or only when it hit the picture itself with
        /// <paramref name="onPicture"/> (a city beside the event keeps the taps round it). True when it did.
        /// </summary>
        public static bool TapAt(Vector2 screen, bool onPicture = false)
        {
            if (_current == null || _current._camera == null)
                return false;
            var layer = MapRoadEventLayer.Current;
            var camera = _current._camera;
            var centre = camera.transform.position;
            return _current.Tap(layer, screen, new Vector2(centre.x, centre.y), camera.orthographicSize, Screen.width, Screen.height, onPicture);
        }

        /// <summary>Hit-tests <paramref name="layer"/>'s icons and shows the chip for the one tapped (tests drive it).</summary>
        internal bool Tap(MapRoadEventLayer layer, Vector2 screen, Vector2 cameraCenter, float orthographicSize, float width, float height, bool onPicture = false)
        {
            if (layer == null)
                return false;
            var index = layer.HitAt(screen, cameraCenter, orthographicSize, width, height, onPicture);
            if (index < 0)
                return false;
            Show(layer.TypeAt(index), layer.ExtraMsAt(index), layer.PlaceKeyAt(index), layer.EdgeAt(index), layer.PositionAt(index), layer.OnRouteAt(index), width, height,
                layer.OnRouteAt(index) ? "" : layer.AreaAt(index));
            return true;
        }

        /// <summary>The chip's copy without a place: the event's localized name and the server's real-time extra.</summary>
        public static string Copy(MapRoadEventType type, long extraMs)
        {
            return Copy(type, extraMs, "", "");
        }

        /// <summary>
        /// The chip's copy: the place (<see cref="Place"/>), the event's localized name and "+" the server's real-time
        /// extra (<paramref name="extraMs"/>, through the route duration's formatter), or "−" the time a clear road saves
        /// (negative ms). Owner, 21 Dec (Görev 8): never drive minutes; without the server's ms (or 0), place and name only.
        /// </summary>
        public static string Copy(MapRoadEventType type, long extraMs, string placeKey, string edgeId)
        {
            var culture = LocaleService.CurrentCulture;
            var name = MapDispatchCopy.Join(Place(placeKey, edgeId), Line(MapDispatchCopy.EventKey(type)));
            if (extraMs == 0 || extraMs == ClientRouteDelay.NoExtraMs)
                return name;
            var earlier = extraMs < 0;
            var extra = MapDispatchCopy.Duration(earlier ? -extraMs : extraMs, culture);
            if (extra.Length == 0)
                return name;
            return MapDispatchCopy.Format(Line(earlier ? OpsContent.RoadEventChipEarlier : OpsContent.RoadEventChip), name, extra, culture);
        }

        /// <summary>
        /// The job card's event badge (owner, 21 Dec): where the event is and the real-time extra, "Aksaray – Nevşehir ·
        /// +27sn", or what a clear road saves, "Ankara – Aksaray · −12sn". The badge's icon names the event, so its
        /// name is written only for an event without a place. The time is the server's <paramref name="extraMs"/>
        /// through the route duration's formatter; without it (or 0) the place alone.
        /// </summary>
        public static string PlaceCopy(MapRoadEventType type, long extraMs, string placeKey, string edgeId)
        {
            var culture = LocaleService.CurrentCulture;
            var where = Place(placeKey, edgeId);
            if (where.Length == 0)
                where = Line(MapDispatchCopy.EventKey(type));
            if (extraMs == 0 || extraMs == ClientRouteDelay.NoExtraMs)
                return where;
            var earlier = extraMs < 0;
            var extra = MapDispatchCopy.Duration(earlier ? -extraMs : extraMs, culture);
            if (extra.Length == 0)
                return where;
            return MapDispatchCopy.Format(Line(earlier ? OpsContent.RoadEventChipEarlier : OpsContent.RoadEventChip), where, extra, culture);
        }

        /// <summary>
        /// Where an event is: the place name of <paramref name="placeKey"/> from the Map table, else the end cities of
        /// <paramref name="edgeId"/> ("Düzce – Bolu"; a junction end from the Ops table); empty for an unknown edge.
        /// </summary>
        public static string Place(string placeKey, string edgeId)
        {
            var place = MapDispatchCard.MapLine(placeKey);
            if (place.Length > 0)
                return place;
            if (string.IsNullOrEmpty(edgeId) || !MapRoadNetwork.TryGetEdge(edgeId, out var edge))
                return "";
            var a = MapDispatchCard.NodeName(edge.A);
            var b = MapDispatchCard.NodeName(edge.B);
            if (a.Length == 0)
                return b;
            return b.Length == 0 ? a : a + EndsSeparator + b;
        }

        /// <summary>"Bolu çevresi": the province a weather lies over; empty for an unknown one.</summary>
        public static string Area(string cityId)
        {
            return MapCities.TryGet(cityId, out var city)
                ? MapDispatchCopy.Format(Line(OpsContent.TrafficArea), MapCities.Name(city, LocaleService.CurrentCode), LocaleService.CurrentCulture)
                : "";
        }

        internal void Show(MapRoadEventType type, long extraMs, Vector3 world)
        {
            Show(type, extraMs, "", "", world);
        }

        internal void Show(MapRoadEventType type, long extraMs, string placeKey, string edgeId, Vector3 world, bool onRoute = false, float width = 0f, float height = 0f,
            string areaCityId = "")
        {
            Build();
            _world = world;
            var cell = MapEventSheet.IndexOf(type);
            _tall = (cell < 0 ? 0.5f : (1f - MapEventSheet.RoadAt(cell).y) * MapEventSheet.ScaleOf(type)) * (onRoute ? MapRoadEventLayer.OnRouteMultiplier : 1f);
            // A weather that is not on the player's way is named by its province: each of its roads has its own extra.
            _text.text = string.IsNullOrEmpty(areaCityId)
                ? Copy(type, extraMs, placeKey, edgeId)
                : MapDispatchCopy.Join(Area(areaCityId), Line(MapDispatchCopy.EventKey(type)));
            _icon.sprite = MapDispatchCopy.EventPicture(type);
            _icon.color = MapDispatchCopy.EventPictureTint(type);
            Fit(width > 0f ? width : Screen.width, height > 0f ? height : Screen.height);
            _left = ShowSeconds;
            _group.alpha = 1f;
            if (!_chip.gameObject.activeSelf)
                _chip.gameObject.SetActive(true);
            // Its size now, not at the next layout pass: the names keep out of it from this frame (on a tap only).
            LayoutRebuilder.ForceRebuildLayoutImmediate(_chip);
            Follow(Screen.width, Screen.height);
        }

        /// <summary>From the event's place on the road to the chip's lower edge, screen pixels: over the picture's top.</summary>
        float Lift(float orthographicSize, float width, float height)
        {
            var points = MapCommandLayout.PointScale(width, height);
            var aspect = height < 1f ? 1f : width / height;
            var size = MapRoadEventLayer.PointsFor(orthographicSize / MapRoadEventFx.TurkeyFrameSize(aspect));
            return (_tall * size + GapPoints) * points;
        }

        /// <summary>
        /// The chip's screen rectangle (pixels, the map names' screen maths) while it shows, for the camera at
        /// <paramref name="cameraCenter"/> and <paramref name="orthographicSize"/>; false when it is hidden. No allocation.
        /// </summary>
        internal bool TryScreenRect(Vector2 cameraCenter, float orthographicSize, float width, float height, out Rect rect)
        {
            rect = default;
            if (!Showing || width < 1f || height < 1f)
                return false;
            var units = MapMarkerLod.UnitsPerPixel(orthographicSize, height);
            var at = MapMarkerLod.ToScreen(new Vector2(_world.x, _world.y), cameraCenter, units, width, height);
            var scale = _canvas != null ? _canvas.scaleFactor : 1f;
            var size = _chip.rect.size * scale;
            if (size.x <= 0f || size.y <= 0f)
                return false;
            var pivot = _chip.pivot;
            var lift = Lift(orthographicSize, width, height);
            rect = new Rect(at.x - size.x * pivot.x, at.y + lift - size.y * pivot.y, size.x, size.y);
            return true;
        }

        /// <summary>
        /// The chip's text is as large as the map's city names on every screen (<see cref="TextPoints"/>); the picture and
        /// the padding follow it. Set on a tap, never per frame.
        /// </summary>
        void Fit(float width, float height)
        {
            if (_canvas == null && _root != null)
                _canvas = _root.GetComponentInParent<Canvas>();
            var scale = _canvas != null ? _canvas.scaleFactor : 1f;
            var size = Mathf.RoundToInt(TextPoints * MapCommandLayout.PointScale(width, height) / Mathf.Max(0.05f, scale));
            if (size == _fontSize)
                return;
            _fontSize = size;
            _text.fontSize = size;
            _iconSize.preferredWidth = size * 1.7f;
            _iconSize.preferredHeight = size * 1.7f;
            _layout.padding = new RectOffset(Mathf.RoundToInt(size * 0.4f), Mathf.RoundToInt(size * 0.75f), Mathf.RoundToInt(size * 0.15f), Mathf.RoundToInt(size * 0.15f));
            _layout.spacing = size * 0.4f;
            UiShapes.Round(_background, UiShapes.Fill(), size * 0.5f);
        }

        internal int FontSize => _text != null ? _text.fontSize : 0;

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
            var lift = Lift(_camera.orthographicSize, width, height);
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

            var chip = new GameObject("EventChip", typeof(RectTransform), typeof(CanvasGroup), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            chip.hideFlags = HideFlags.DontSave;
            chip.transform.SetParent(transform, false);
            _chip = (RectTransform)chip.transform;
            _chip.anchorMin = new Vector2(0.5f, 0.5f);
            _chip.anchorMax = new Vector2(0.5f, 0.5f);
            _chip.pivot = new Vector2(0.5f, 0f);
            // The glass lies under the chip on its own: in the layout its sprite's least size would stretch the chip.
            var glass = new GameObject("Glass", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            glass.hideFlags = HideFlags.DontSave;
            glass.transform.SetParent(chip.transform, false);
            glass.GetComponent<LayoutElement>().ignoreLayout = true;
            var glassRect = (RectTransform)glass.transform;
            glassRect.anchorMin = Vector2.zero;
            glassRect.anchorMax = Vector2.one;
            glassRect.offsetMin = Vector2.zero;
            glassRect.offsetMax = Vector2.zero;
            var background = glass.GetComponent<Image>();
            // Serin cam: the dark glass of the map's chips; the event's tone is on its icon only.
            background.color = MapHudPalette.Glass;
            _background = background;
            background.raycastTarget = false;
            _group = chip.GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            var layout = chip.GetComponent<HorizontalLayoutGroup>();
            _layout = layout;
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
            _icon.color = MapHudPalette.Warn;
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;
            var iconSize = icon.GetComponent<LayoutElement>();
            _iconSize = iconSize;
            iconSize.preferredWidth = 18f;
            iconSize.preferredHeight = 18f;

            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.hideFlags = HideFlags.DontSave;
            label.transform.SetParent(chip.transform, false);
            _text = label.GetComponent<Text>();
            _text.font = UiFonts.SemiBold;
            _text.fontSize = 16;
            _text.fontStyle = FontStyle.Normal;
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
