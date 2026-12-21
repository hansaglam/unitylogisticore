using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Map
{
    /// <summary>
    /// Shows getMyRoadEvents' world summary on the map (İ3/İ4): a small Material Symbols icon of the event type in
    /// the middle of each affected corridor (edge), in the warning tone; an event on the player's own route is drawn
    /// a little bigger. Icons are pooled; positions are rebuilt only when <see cref="MapRoadEventsStore"/> changes and
    /// a frame only rescales them when the camera zoom changes, so it allocates nothing. It also asks
    /// <see cref="MapRoadEventsRead"/> to refresh (it reads at most once a minute). A tap on an icon (within
    /// <see cref="HitRadiusPixels"/>, a full touch target) shows <see cref="MapRoadEventChip"/> with the event's name
    /// and extra time from the DTO.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoadEventLayer : MonoBehaviour
    {
        public const string ObjectName = "MapRoadEvents";
        public const int MaxIcons = 24;

        /// <summary>Above the route lines, below city markers (18).</summary>
        public const int IconOrder = 17;
        public const float IconPixels = 26f;
        public const float OnRouteMultiplier = 1.3f;
        public const float RefreshPollSeconds = 5f;

        /// <summary>Screen pixels around an icon's centre that count as a tap on it: a 52 px circle (≥ 44 px touch).</summary>
        public const float HitRadiusPixels = 26f;

        static MapRoadEventLayer _current;

        readonly SpriteRenderer[] _icons = new SpriteRenderer[MaxIcons];
        readonly bool[] _onRoute = new bool[MaxIcons];
        readonly string[] _eventIds = new string[MaxIcons];
        readonly MapRoadEventType[] _types = new MapRoadEventType[MaxIcons];
        readonly int[] _minutes = new int[MaxIcons];
        // A script reload keeps private fields but not readonly arrays or static events (Unity's hot-reload
        // serialization): these flags must start over with them, or Build would skip refilling the arrays.
        [System.NonSerialized] bool _built;
        Camera _camera;
        bool _dirty = true;
        int _version = -1;
        int _shown;
        float _lastOrtho = -1f;
        float _lastHeight = -1f;
        float _poll;

        internal int ShownCount => _shown;
        internal string EventAt(int index) => index >= 0 && index < _shown ? _eventIds[index] : "";
        internal Vector3 PositionAt(int index) => index >= 0 && index < _shown ? _icons[index].transform.localPosition : Vector3.zero;
        internal Sprite SpriteAt(int index) => index >= 0 && index < _shown ? _icons[index].sprite : null;
        internal bool OnRouteAt(int index) => index >= 0 && index < _shown && _onRoute[index];
        internal MapRoadEventType TypeAt(int index) => index >= 0 && index < _shown ? _types[index] : MapRoadEventType.Unknown;
        internal int MinutesAt(int index) => index >= 0 && index < _shown ? _minutes[index] : -1;
        internal Camera Camera => _camera;

        /// <summary>The map scene's event layer while it is enabled.</summary>
        internal static MapRoadEventLayer Current => _current;

        /// <summary>
        /// The shown icon nearest to <paramref name="screen"/> within <see cref="HitRadiusPixels"/> (the larger
        /// on-route icon a little more), or −1. Pure screen maths: the camera's centre, size and the screen.
        /// </summary>
        internal int HitAt(Vector2 screen, Vector2 cameraCenter, float orthographicSize, float screenWidth, float screenHeight)
        {
            var unitsPerPixel = MapMarkerLod.UnitsPerPixel(orthographicSize, screenHeight);
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < _shown; i++)
            {
                var position = _icons[i].transform.localPosition;
                var at = MapMarkerLod.ToScreen(new Vector2(position.x, position.y), cameraCenter, unitsPerPixel, screenWidth, screenHeight);
                var radius = Mathf.Max(HitRadiusPixels, IconPixels * (_onRoute[i] ? OnRouteMultiplier : 1f) * 0.5f + 8f);
                var distance = (at - screen).sqrMagnitude;
                if (distance <= radius * radius && distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            return best;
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

        public static MapRoadEventLayer AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;
            Camera camera = null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponent<MapRoadEventLayer>();
                if (existing != null)
                    return existing;
                if (camera == null)
                {
                    var rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                    if (rig != null)
                        camera = rig.GetComponent<Camera>();
                }
            }

            var item = new GameObject(ObjectName);
            item.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(item, scene);
            MapSceneOwned.Bind(item, scene);
            return Create(item, camera);
        }

        internal static MapRoadEventLayer Create(GameObject item, Camera camera)
        {
            if (item == null)
                return null;
            var layer = item.GetComponent<MapRoadEventLayer>();
            if (layer == null)
                layer = item.AddComponent<MapRoadEventLayer>();
            layer._camera = camera;
            layer.Build();
            return layer;
        }

        /// <summary>The map world position of an event on <paramref name="edgeId"/>: the corridor's middle point.</summary>
        public static bool TryPlace(string edgeId, out Vector2 world)
        {
            world = Vector2.zero;
            if (!MapRoadNetwork.TryGetEdge(edgeId, out var edge) || edge.Count < 1)
                return false;
            var lonLat = MapRoadNetwork.EdgePoint(edge, edge.Count / 2);
            world = MapProjection.Project(lonLat.y, lonLat.x);
            return true;
        }

        void OnEnable()
        {
            _current = this;
            MapRoadEventsStore.Changed += MarkDirty;
            _dirty = true;
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
            MapRoadEventsStore.Changed -= MarkDirty;
        }

        void MarkDirty()
        {
            _dirty = true;
        }

        void Update()
        {
            if (!Application.isPlaying || MapSceneOwned.Orphaned(this))
                return;
            _poll += Time.unscaledDeltaTime;
            if (_poll >= RefreshPollSeconds)
            {
                _poll = 0f;
                MapRoadEventsRead.TryRefresh(Time.realtimeSinceStartup);
            }

            var ortho = _camera != null && _camera.orthographic ? _camera.orthographicSize : 12f;
            Tick(ortho, Screen.height);
        }

        /// <summary>Rebuilds icons when the store changed and rescales them on zoom (tests drive it). No allocation.</summary>
        internal void Tick(float orthographicSize, float screenHeight)
        {
            Build();
            // The Changed event is heard from OnEnable, which Unity skips in Edit mode: the store's version catches
            // a change either way.
            if (_dirty || _version != MapRoadEventsStore.Version)
            {
                _dirty = false;
                _version = MapRoadEventsStore.Version;
                Sync(MapRoadEventsStore.Current);
                _lastOrtho = -1f;
            }

            if (Mathf.Approximately(orthographicSize, _lastOrtho) && Mathf.Approximately(screenHeight, _lastHeight))
                return;
            _lastOrtho = orthographicSize;
            _lastHeight = screenHeight;
            for (var i = 0; i < _shown; i++)
            {
                var pixels = IconPixels * (_onRoute[i] ? OnRouteMultiplier : 1f);
                var world = MapMarkerLod.ScaleForPixels(pixels, orthographicSize, screenHeight);
                var sprite = _icons[i].sprite;
                var height = sprite != null && sprite.bounds.size.y > 1e-5f ? sprite.bounds.size.y : 1f;
                var scale = world / height;
                _icons[i].transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        void Sync(MapRoadEventsSnapshot snapshot)
        {
            _shown = 0;
            var events = snapshot.Status == MapRoadEventsStatus.Ready ? snapshot.Events : null;
            if (events != null)
            {
                for (var i = 0; i < events.Length && _shown < MaxIcons; i++)
                {
                    if (!TryPlace(events[i].EdgeId, out var world))
                        continue;
                    var icon = _icons[_shown];
                    icon.sprite = UiIcons.Get(MapDispatchCopy.EventIcon(events[i].Type));
                    icon.color = MapDispatchCopy.EventColor;
                    icon.transform.localPosition = new Vector3(world.x, world.y, 0f);
                    icon.gameObject.SetActive(true);
                    _onRoute[_shown] = events[i].OnMyRoute;
                    _eventIds[_shown] = events[i].EventId;
                    _types[_shown] = events[i].Type;
                    _minutes[_shown] = events[i].ExtraMinutes;
                    _shown++;
                }
            }

            for (var i = _shown; i < MaxIcons; i++)
            {
                _icons[i].gameObject.SetActive(false);
                _onRoute[i] = false;
                _eventIds[i] = "";
                _minutes[i] = -1;
            }
        }

        void Build()
        {
            if (_built)
                return;
            _built = true;
            MapSceneOwned.ClearChildren(transform, "Event");
            for (var i = 0; i < MaxIcons; i++)
            {
                var item = new GameObject("Event" + i, typeof(SpriteRenderer));
                item.hideFlags = HideFlags.DontSave;
                item.transform.SetParent(transform, false);
                var renderer = item.GetComponent<SpriteRenderer>();
                renderer.sortingOrder = IconOrder;
                item.SetActive(false);
                _icons[i] = renderer;
                _eventIds[i] = "";
            }
        }
    }
}
