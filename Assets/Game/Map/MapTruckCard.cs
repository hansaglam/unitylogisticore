using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The small card of a tapped truck on the map (owner feedback fb8 2): "06 LX 001 · Murat K." (the backend's
    /// plate and driver name from getMyFleetState; the generic "Truck" label when the read has none), "Ankara →
    /// Yalova" and the arrival countdown with the Türkiye clock time ("Varışa 12 dk (17:42)", the shared
    /// <see cref="MapCountdownCopy.ArrivalWithClock"/>). It shows above the truck for <see cref="ShowSeconds"/>,
    /// follows it and fades out. Display only: nothing is computed and nothing is sent. Built like
    /// <see cref="MapRoadEventChip"/> on the map canvas in play mode; the copy is built on the tap and again only when
    /// the countdown's minute changes, so a frame allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapTruckCard : MonoBehaviour
    {
        public const string ObjectName = "MapTruckCard";
        public const float ShowSeconds = 5f;
        public const float FadeSeconds = 0.35f;

        /// <summary>Screen points the card sits above the truck's centre, clear of the icon.</summary>
        public const float LiftPoints = 20f;

        static MapTruckCard _current;

        /// <summary>The map between the bars in screen pixels; the card stays inside it. Empty before the shell lays out.</summary>
        internal static Rect MapArea { get; set; }

        Camera _camera;
        RectTransform _root;
        Canvas _canvas;
        RectTransform _card;
        Image _icon;
        Text _text;
        CanvasGroup _group;
        float _left;
        float _countdownPoll;
        long _bucket = MapCountdownCopy.NoBucket;
        MapRouteLayer _layer;
        int _slot = -1;
        string _truck = "";
        string _driver = "";
        string _origin = "";
        string _destination = "";
        string _arrival = "";
        string _delivery = "";
        Button _collect;
        int _claimVersion = -1;

        /// <summary>The open card is this delivery's: it already offers the reward.</summary>
        internal static bool Shows(string deliveryId)
        {
            return _current != null && _current.Showing && !string.IsNullOrEmpty(deliveryId) && _current._delivery == deliveryId;
        }

        internal bool Showing => _card != null && _card.gameObject.activeSelf;
        internal string CopyText => _text != null ? _text.text : "";
        internal Sprite IconSprite => _icon != null ? _icon.sprite : null;
        internal float Alpha => _group != null ? _group.alpha : 0f;
        internal RectTransform CardRect => _card;
        internal Button CollectButton => _collect;
        internal bool CollectVisible => _collect != null && _collect.gameObject.activeInHierarchy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _current = null;
            MapArea = default;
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

        /// <summary>The map scene's truck card, created once under the map canvas (play mode).</summary>
        public static MapTruckCard AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;

            Camera camera = null;
            Canvas canvas = null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<MapTruckCard>(true);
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

        internal static MapTruckCard Create(GameObject item, Camera camera)
        {
            var card = item.GetComponent<MapTruckCard>();
            if (card == null)
                card = item.AddComponent<MapTruckCard>();
            card._camera = camera;
            card.Build();
            return card;
        }

        /// <summary>A tap on the map: shows the card when it hit a truck. True when it did.</summary>
        public static bool TapAt(Vector2 screen)
        {
            if (_current == null || _current._camera == null)
                return false;
            var layer = MapRouteLayer.Current;
            var camera = _current._camera;
            var centre = camera.transform.position;
            return _current.Tap(layer, screen, new Vector2(centre.x, centre.y), camera.orthographicSize, Screen.width, Screen.height);
        }

        /// <summary>Hit-tests <paramref name="layer"/>'s trucks and shows the card for the one tapped (tests drive it).</summary>
        internal bool Tap(MapRouteLayer layer, Vector2 screen, Vector2 cameraCenter, float orthographicSize, float width, float height)
        {
            if (layer == null)
                return false;
            var index = layer.HitAt(screen, cameraCenter, orthographicSize, width, height);
            if (index < 0)
                return false;
            Show(layer, index);
            return true;
        }

        internal void Show(MapRouteLayer layer, int slot)
        {
            Build();
            _layer = layer;
            _slot = slot;
            _truck = layer.SlotTruck(slot);
            _driver = layer.SlotDriver(slot);
            _origin = layer.SlotOrigin(slot);
            _destination = layer.SlotDestination(slot);
            _arrival = layer.SlotArrival(slot);
            _delivery = layer.SlotDelivery(slot);
            _bucket = Bucket();
            Fit();
            WriteCopy();
            _left = ShowSeconds;
            _countdownPoll = 0f;
            _group.alpha = 1f;
            PresentCollect();
            if (!_card.gameObject.activeSelf)
                _card.gameObject.SetActive(true);
            Follow(Screen.width, Screen.height);
        }

        /// <summary>
        /// The card's three lines: who drives (plate · driver from the fleet read, else the generic truck label), the
        /// route by city names, and the arrival countdown with the Türkiye clock (left out without an arrival time).
        /// </summary>
        public static string Copy(MapFleetSnapshot fleet, string truckId, string driverId, string originCityId, string destinationCityId, string arrivalIso)
        {
            var text = Identity(fleet, truckId, driverId);
            var route = Route(originCityId, destinationCityId);
            if (route.Length > 0)
                text += "\n" + route;
            if (MapCountdownCopy.TryUtc(arrivalIso, out var arrival))
            {
                var countdown = MapCountdownCopy.ArrivalWithClock(arrival, LocaleService.CurrentCulture, Line);
                if (countdown.Length > 0)
                    text += "\n" + countdown;
            }

            return text;
        }

        /// <summary>"06 LX 001 · Murat K."; the generic truck label stands in for a plate the read does not have.</summary>
        public static string Identity(MapFleetSnapshot fleet, string truckId, string driverId)
        {
            var plate = "";
            var driver = "";
            if (!string.IsNullOrEmpty(truckId) && fleet.TryGet(truckId, out var truck))
                plate = truck.Plate;
            if (!string.IsNullOrEmpty(driverId) && fleet.TryGet(driverId, out var person))
                driver = person.DriverName;
            if (string.IsNullOrEmpty(plate))
                plate = Line(OpsContent.FleetKindTruck);
            return string.IsNullOrEmpty(driver) ? plate : plate + " · " + driver;
        }

        /// <summary>"Ankara → Yalova" in the current language; empty when a city is unknown.</summary>
        public static string Route(string originCityId, string destinationCityId)
        {
            if (!MapCities.TryGet(originCityId, out var origin) || !MapCities.TryGet(destinationCityId, out var destination))
                return "";
            var code = LocaleService.CurrentCode;
            return MapCities.Name(origin, code) + " → " + MapCities.Name(destination, code);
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
            if (!Application.isPlaying || _card == null)
                return;
            Tick(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        /// <summary>
        /// Counts the card down, fades its last <see cref="FadeSeconds"/>, keeps it over the truck and rewrites the
        /// countdown once a second only when its minute changed. Hides when the truck's delivery left the map.
        /// </summary>
        internal void Tick(float seconds, int width, int height)
        {
            if (!Showing)
                return;
            _left -= Mathf.Max(0f, seconds);
            if (_left <= 0f || _layer == null || _layer.SlotTruck(_slot) != _truck
                || MapPanelCover.AnyOpen(gameObject.scene, MapArrivalStrip.CurrentCover))
            {
                _left = 0f;
                _card.gameObject.SetActive(false);
                return;
            }

            if (_claimVersion != MapDeliveryClaim.Version)
            {
                PresentCollect();
                WriteCopy();
            }

            if (MapDeliveryClaim.IsBusy(_delivery))
                _left = ShowSeconds;
            _countdownPoll += Mathf.Max(0f, seconds);
            if (_countdownPoll >= 1f)
            {
                _countdownPoll = 0f;
                var bucket = Bucket();
                if (bucket != _bucket)
                {
                    _bucket = bucket;
                    WriteCopy();
                }
            }

            _group.alpha = Mathf.Clamp01(_left / FadeSeconds);
            Follow(width, height);
        }

        /// <summary>
        /// "Collect reward" while this truck's reward waits: the same button and the same one command as the strip's. The
        /// card takes taps only then; otherwise the map under it stays free.
        /// </summary>
        void PresentCollect()
        {
            _claimVersion = MapDeliveryClaim.Version;
            var show = MapDeliveryClaim.IsArrived(_delivery);
            _group.blocksRaycasts = show;
            _group.interactable = show;
            if (show && _collect == null)
            {
                var unit = UiScale.Unit(Screen.height, MapHudLayout.CanvasScale(Screen.width, Screen.height));
                _collect = UiButtons.Primary(_card, "TruckCardCollect", unit);
                _collect.onClick.AddListener(Collect);
                var size = _collect.gameObject.AddComponent<LayoutElement>();
                size.preferredHeight = UiMetrics.PrimaryHeight * unit;
                size.minHeight = size.preferredHeight;
                _collectSize = size;
                _collectUnit = unit;
            }

            if (_collect == null)
                return;
            if (_collect.gameObject.activeSelf != show)
                _collect.gameObject.SetActive(show);
            if (!show)
                return;
            var face = _collect.GetComponent<UiButtonFace>();
            MapArrivalCopy.Button(face, _delivery, Line);
            _collectSize.preferredWidth = Mathf.Max(CollectWidth * _collectUnit, face.Label.preferredWidth + 28f * _collectUnit);
        }

        const float CollectWidth = 120f;
        LayoutElement _collectSize;
        float _collectUnit = 1f;
        float _unit;
        Image _background;
        HorizontalLayoutGroup _layout;
        LayoutElement _iconSize;

        internal void Collect()
        {
            // The truck leaves the map with its reward, and the card with it; a lost answer keeps the card in view.
            if (MapDeliveryClaim.TryClaim(_delivery))
                _left = ShowSeconds;
        }

        /// <summary>The card's lines; an arrived truck says so in place of the countdown.</summary>
        void WriteCopy()
        {
            var arrived = MapDeliveryClaim.IsArrived(_delivery);
            var text = Copy(MapDispatch.Fleet, _truck, _driver, _origin, _destination, arrived ? "" : _arrival);
            _text.text = arrived ? text + "\n" + Line(OpsContent.RouteArrivalReady) : text;
        }

        /// <summary>Type, icon, corner and spacing in points of this screen.</summary>
        void Fit()
        {
            var unit = UiScale.Unit(Screen.height, MapHudLayout.CanvasScale(Screen.width, Screen.height));
            if (Mathf.Abs(unit - _unit) < 0.001f)
                return;
            _unit = unit;
            _text.fontSize = Mathf.RoundToInt(UiType.Secondary.Size * unit);
            _iconSize.preferredWidth = _iconSize.preferredHeight = UiMetrics.IconTitle * unit;
            _layout.padding = new RectOffset(
                Mathf.RoundToInt(10f * unit), Mathf.RoundToInt(10f * unit), Mathf.RoundToInt(8f * unit), Mathf.RoundToInt(8f * unit));
            _layout.spacing = 8f * unit;
            UiShapes.Round(_background, UiShapes.Fill(), UiMetrics.RadiusCard * unit);
        }

        long Bucket()
        {
            return MapCountdownCopy.TryUtc(_arrival, out var arrival)
                ? MapCountdownCopy.Bucket(LogistiCore.Backend.ClientServerClock.Until(arrival))
                : MapCountdownCopy.NoBucket;
        }

        void Follow(int width, int height)
        {
            if (_camera == null || _root == null || _layer == null)
                return;
            var vehicle = _layer.SlotVehicle(_slot);
            if (vehicle == null)
                return;
            var screen = _camera.WorldToScreenPoint(vehicle.transform.position);
            var lift = (LiftPoints + MapRouteLayer.VehiclePixels * 0.5f) * MapCommandLayout.PointScale(width, height);
            if (_canvas == null)
                _canvas = _root.GetComponentInParent<Canvas>();
            var eventCamera = _canvas != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera ? _canvas.worldCamera : null;
            float x = screen.x, y = screen.y + lift;
            if (MapArea.height > 1f && _canvas != null)
            {
                // Pivot: bottom centre. A tall card near the top slides down instead of covering the top bar.
                var size = _card.rect.size * _canvas.scaleFactor;
                y = Mathf.Max(MapArea.yMin, Mathf.Min(y, MapArea.yMax - size.y));
                if (size.x < MapArea.width)
                    x = Mathf.Clamp(x, MapArea.xMin + size.x * 0.5f, MapArea.xMax - size.x * 0.5f);
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, new Vector2(x, y), eventCamera, out var local)
                && (_card.anchoredPosition - local).sqrMagnitude > 0.01f)
                _card.anchoredPosition = local;
        }

        void Build()
        {
            if (_card != null)
                return;

            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;

            var card = new GameObject("TruckCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            card.hideFlags = HideFlags.DontSave;
            card.transform.SetParent(transform, false);
            _card = (RectTransform)card.transform;
            _card.anchorMin = new Vector2(0.5f, 0.5f);
            _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0f);
            var background = card.GetComponent<Image>();
            var glass = MapHudPalette.Glass;
            glass.a = Mathf.Max(glass.a, 0.97f);
            background.color = glass;
            background.raycastTarget = false;
            _background = background;
            _group = card.GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            var layout = card.GetComponent<HorizontalLayoutGroup>();
            _layout = layout;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = card.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            icon.hideFlags = HideFlags.DontSave;
            icon.transform.SetParent(card.transform, false);
            _icon = icon.GetComponent<Image>();
            _icon.sprite = UiIcons.Get(UiIcons.Truck);
            _icon.color = MapHudPalette.Cyan;
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;
            var iconSize = icon.GetComponent<LayoutElement>();
            _iconSize = iconSize;

            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.hideFlags = HideFlags.DontSave;
            label.transform.SetParent(card.transform, false);
            _text = label.GetComponent<Text>();
            _text.font = UiFonts.SemiBold;
            _text.fontStyle = FontStyle.Normal;
            _text.color = MapHudPalette.Text;
            _text.alignment = TextAnchor.MiddleLeft;
            _text.lineSpacing = 1.05f;
            _text.raycastTarget = false;
            _text.supportRichText = false;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            card.SetActive(false);
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : MapDispatchCard.Resolve(key) ?? "";
        }
    }
}
