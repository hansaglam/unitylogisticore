using LogistiCore.Facility;
using LogistiCore.Backend;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Map
{
    /// <summary>
    /// Shows getMyRoadEvents' world summary on the map (İ3/İ4, Canlı Yollar): the picture of each event
    /// (<see cref="MapEventSheet"/>) stands on its road at the pass or half way along it (<see cref="MapRoadEventSpot"/>),
    /// the piece of road it covers is coloured (<see cref="MapRoadEventStretch"/>), and an event on the player's own
    /// route is a little bigger. A type without a picture shows its Material Symbols icon. Each plays its type's calm loop
    /// (<see cref="MapRoadEventFx"/>). Icons and loop parts are pooled; positions are rebuilt only when
    /// <see cref="MapRoadEventsStore"/> changes, a frame rescales icons on zoom, hides what is off the screen and
    /// moves the loops, so it allocates nothing. It also asks <see cref="MapRoadEventsRead"/> to refresh (it reads at
    /// most once a minute). A tap on an icon (within <see cref="HitRadiusPoints"/>, a full touch target) shows
    /// <see cref="MapRoadEventChip"/> with the event's place, name and extra time from the DTO.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoadEventLayer : MonoBehaviour
    {
        public const string ObjectName = "MapRoadEvents";
        /// <summary>Events drawn at most (the network has 152 corridors; a busy winter hour stays well under this).</summary>
        public const int MaxIcons = 64;

        /// <summary>Above the route lines, below city markers (18).</summary>
        public const int IconOrder = 17;

        /// <summary>An event's size over Turkey, and close to the road; points, so it is as large on every phone.</summary>
        public const float IconPoints = 26f;
        public const float ClosePoints = 36f;

        /// <summary>The camera size, as a share of the Turkey frame, from which the pictures have grown to <see cref="ClosePoints"/>.</summary>
        public const float CloseRelative = 0.4f;
        public const float OnRouteMultiplier = 1.18f;
        public const float RefreshPollSeconds = 5f;

        /// <summary>Points around a picture's middle that count as a tap on it: a circle 52 pt wide (≥ 44 pt touch).</summary>
        public const float HitRadiusPoints = 26f;

        static MapRoadEventLayer _current;

        readonly SpriteRenderer[] _icons = new SpriteRenderer[MaxIcons];
        readonly bool[] _onRoute = new bool[MaxIcons];
        readonly string[] _eventIds = new string[MaxIcons];
        readonly MapRoadEventType[] _types = new MapRoadEventType[MaxIcons];
        readonly int[] _minutes = new int[MaxIcons];
        readonly long[] _extraMs = new long[MaxIcons];
        readonly string[] _placeKeys = new string[MaxIcons];
        readonly string[] _edgeIds = new string[MaxIcons];
        readonly string[] _areas = new string[MaxIcons];
        readonly bool[] _twin = new bool[MaxIcons];
        bool[] _hidden = new bool[MaxIcons];
        readonly Vector3[] _home = new Vector3[MaxIcons];
        MapRoadEventFx _fx;
        MapRoadEventStretch _stretch;
        FacilityEffectsSettings _effects;
        bool _motion = true;
        float _qualityPoll;
        float _time;
        // A script reload keeps private fields but not readonly arrays or static events (Unity's hot-reload
        // serialization): these flags must start over with them, or Build would skip refilling the arrays.
        [System.NonSerialized] bool _built;
        Camera _camera;
        bool _dirty = true;
        int _version = -1;
        int _shown;
        float _lastOrtho = -1f;
        float _lastHeight = -1f;
        float _iconPixels = IconPoints;
        float _iconWorld = 1f;
        float _poll;

        internal int ShownCount => _shown;
        internal string EventAt(int index) => index >= 0 && index < _shown ? _eventIds[index] : "";
        internal Vector3 PositionAt(int index) => index >= 0 && index < _shown ? _home[index] : Vector3.zero;
        /// <summary>A shown event's size now, screen pixels.</summary>
        internal float PixelsAt(int index) => _iconPixels * SizeOf(index);

        /// <summary>The middle of a shown event's picture on the map: its place on the road is lower down in it.</summary>
        internal Vector2 MiddleAt(int index)
        {
            if (index < 0 || index >= _shown)
                return Vector2.zero;
            var at = (Vector2)_home[index];
            var cell = MapEventSheet.IndexOf(_types[index]);
            return cell < 0 ? at : at + (Vector2.one * 0.5f - MapEventSheet.RoadAt(cell)) * (_iconWorld * SizeOf(index));
        }

        float SizeOf(int index) => (_onRoute[index] ? OnRouteMultiplier : 1f) * MapEventSheet.ScaleOf(_types[index]);

        internal MapRoadEventStretch Stretch => _stretch;

        internal Sprite SpriteAt(int index) => index >= 0 && index < _shown ? _icons[index].sprite : null;
        internal bool OnRouteAt(int index) => index >= 0 && index < _shown && _onRoute[index];
        internal MapRoadEventType TypeAt(int index) => index >= 0 && index < _shown ? _types[index] : MapRoadEventType.Unknown;
        internal int MinutesAt(int index) => index >= 0 && index < _shown ? _minutes[index] : -1;

        /// <summary>Görev 8: the server's real-time extra of the icon's event (for new jobs); NoExtraMs when absent.</summary>
        internal long ExtraMsAt(int index) => index >= 0 && index < _shown ? _extraMs[index] : ClientRouteDelay.NoExtraMs;
        internal string PlaceKeyAt(int index) => index >= 0 && index < _shown ? _placeKeys[index] : "";
        /// <summary>The province a shown weather lies over; empty for an event of one road.</summary>
        internal string AreaAt(int index) => index >= 0 && index < _shown ? _areas[index] : "";
        /// <summary>Another road of the same weather carries the picture.</summary>
        internal bool TwinAt(int index) => index >= 0 && index < _shown && _twin[index];
        internal string EdgeAt(int index) => index >= 0 && index < _shown ? _edgeIds[index] : "";
        internal Color ColorAt(int index) => index >= 0 && index < _shown ? _icons[index].color : Color.clear;

        /// <summary>The icon is drawn: on the screen (or no camera known), not culled, not the world view.</summary>
        internal bool VisibleAt(int index) => index >= 0 && index < _shown && _icons[index].enabled;

        internal MapRoadEventFx Fx
        {
            get
            {
                Build();
                return _fx;
            }
        }

        internal Camera Camera => _camera;

        /// <summary>Tests pick the Effects quality (Low keeps the icons still).</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set
            {
                _effects = value;
                ReadQuality();
            }
        }

        /// <summary>The map scene's event layer while it is enabled.</summary>
        internal static MapRoadEventLayer Current => _current;

        /// <summary>
        /// The shown icon nearest to <paramref name="screen"/> within <see cref="HitRadiusPoints"/> (the larger
        /// on-route icon a little more), or −1; with <paramref name="onPicture"/> only a tap on the picture itself. Pure screen maths: the camera's centre, size and the screen.
        /// </summary>
        internal int HitAt(Vector2 screen, Vector2 cameraCenter, float orthographicSize, float screenWidth, float screenHeight, bool onPicture = false)
        {
            var unitsPerPixel = MapMarkerLod.UnitsPerPixel(orthographicSize, screenHeight);
            var points = MapCommandLayout.PointScale(screenWidth, screenHeight);
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < _shown; i++)
            {
                if (!_icons[i].enabled)
                    continue;
                var at = MapMarkerLod.ToScreen(MiddleAt(i), cameraCenter, unitsPerPixel, screenWidth, screenHeight);
                var radius = onPicture ? PixelsAt(i) * 0.5f : Mathf.Max(HitRadiusPoints * points, PixelsAt(i) * 0.5f + 4f * points);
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
            if (layer._effects == null)
                layer.ReadQuality();
            return layer;
        }

        /// <summary>The map world position of an event on <paramref name="edgeId"/>: its pass, or half way along it.</summary>
        public static bool TryPlace(string edgeId, out Vector2 world)
        {
            return MapRoadEventSpot.TryPlace(edgeId, out world);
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

        void OnDestroy()
        {
            if (_stretch != null)
                _stretch.Discard();
        }

        void MarkDirty()
        {
            _dirty = true;
        }

        void Update()
        {
            if (!Application.isPlaying || MapSceneOwned.Orphaned(this))
                return;
            var dt = Time.unscaledDeltaTime;
            _poll += dt;
            if (_poll >= RefreshPollSeconds)
            {
                _poll = 0f;
                MapRoadEventsRead.TryRefresh(Time.realtimeSinceStartup);
            }

            _qualityPoll += dt;
            if (_qualityPoll >= MapRouteLayer.QualityPollSeconds)
            {
                _qualityPoll = 0f;
                ReadQuality();
            }

            var ortho = _camera != null && _camera.orthographic ? _camera.orthographicSize : 12f;
            if (_camera == null)
            {
                Tick(ortho, Screen.height);
                return;
            }

            var centre = _camera.transform.position;
            Tick(ortho, Screen.width, Screen.height, new Vector2(centre.x, centre.y), Time.unscaledTime);
        }

        void ReadQuality()
        {
            _motion = UiFeel.RoadEventMotion(UiFeel.Read(ref _effects));
        }

        /// <summary>
        /// Without a camera (tests): rebuilds icons when the store changed and rescales them on zoom; every icon counts
        /// as on the screen and the loops hold their last time. No allocation.
        /// </summary>
        internal void Tick(float orthographicSize, float screenHeight)
        {
            Advance(orthographicSize, screenHeight * (16f / 9f), screenHeight, Vector2.zero, _time, false);
        }

        /// <summary>
        /// A frame with the camera's size and centre: rebuilds icons when the store changed, rescales them on zoom,
        /// hides the events off the screen and plays the loops at <paramref name="time"/> seconds. No allocation.
        /// </summary>
        internal void Tick(float orthographicSize, float screenWidth, float screenHeight, Vector2 cameraCenter, float time)
        {
            Advance(orthographicSize, screenWidth, screenHeight, cameraCenter, time, true);
        }

        void Advance(float orthographicSize, float screenWidth, float screenHeight, Vector2 cameraCenter, float time, bool cull)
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

            var height1 = screenHeight < 1f ? 1f : screenHeight;
            var aspect = screenWidth / height1;
            if (!Mathf.Approximately(orthographicSize, _lastOrtho) || !Mathf.Approximately(screenHeight, _lastHeight))
            {
                _lastOrtho = orthographicSize;
                _lastHeight = screenHeight;
                _iconPixels = PointsFor(orthographicSize / MapRoadEventFx.TurkeyFrameSize(aspect)) * MapCommandLayout.PointScale(screenWidth, height1);
                _iconWorld = MapMarkerLod.ScaleForPixels(_iconPixels, orthographicSize, height1);
                for (var i = 0; i < _shown; i++)
                {
                    var world = _iconWorld * SizeOf(i);
                    var sprite = _icons[i].sprite;
                    var height = sprite != null && sprite.bounds.size.y > 1e-5f ? sprite.bounds.size.y : 1f;
                    var scale = world / height;
                    _icons[i].transform.localScale = new Vector3(scale, scale, 1f);
                }
            }

            _time = time;
            for (var i = 0; i < _shown; i++)
                _fx.Size(i, SizeOf(i));
            _fx.Cull(_shown, cameraCenter, orthographicSize, aspect, _iconWorld, cull);
            // One picture per weather: the other roads it lies over only wear its colour.
            for (var i = 0; i < _shown; i++)
            {
                if (_twin[i])
                    _fx.Hide(i);
            }

            // Owner, 20 Dec: the world view shows no event icon; they hide where the loops stop and return closer.
            // Nor do a new player's first screens: the day's weather says nothing about a name or a city to live in.
            var level = FirstRunCurtain.Up || MapHeadquartersPanel.AnyOpen ? 0f : MapRoadEventFx.LevelFor(orthographicSize, aspect);
            var near = level > 0f;
            HideUnderStrip(orthographicSize, screenWidth, height1, cameraCenter);
            if (cull)
                HideUnderChrome(orthographicSize, screenWidth, height1, cameraCenter);
            _stretch.Show(near);
            for (var i = 0; i < _shown; i++)
            {
                var on = near && _fx.InView(i);
                if (_icons[i].enabled != on)
                    _icons[i].enabled = on;
            }

            _fx.Animate(_shown, time, _iconWorld, level, _motion, MapMarkerLod.UnitsPerPixel(orthographicSize, height1));
            for (var i = 0; i < _shown; i++)
            {
                if (!_fx.Sways(i, out var lift, out var turn))
                    continue;
                _icons[i].transform.localPosition = _home[i] + new Vector3(0f, lift * _iconWorld, 0f);
                _icons[i].transform.localRotation = Quaternion.Euler(0f, 0f, turn);
            }
        }

        /// <summary>An event's size for a camera at <paramref name="relative"/> of the Turkey frame: it grows as the map comes closer.</summary>
        internal static float PointsFor(float relative)
        {
            return Mathf.Lerp(ClosePoints, IconPoints, Mathf.InverseLerp(CloseRelative, 1f, relative));
        }

        /// <summary>A picture whose middle lies under the top chips' band or the tab bar hides, as the city names do. No allocation.</summary>
        void HideUnderChrome(float orthographicSize, float screenWidth, float screenHeight, Vector2 cameraCenter)
        {
            var safe = Application.isPlaying ? Screen.safeArea : new Rect(0f, 0f, screenWidth, screenHeight);
            MapPlayArea.Chrome(screenWidth, screenHeight, safe, MapCommandLayout.PointScale(screenWidth, screenHeight), out var top, out var tabBar);
            var units = MapMarkerLod.UnitsPerPixel(orthographicSize, screenHeight);
            for (var i = 0; i < _shown; i++)
            {
                var at = MapMarkerLod.ToScreen(MiddleAt(i), cameraCenter, units, screenWidth, screenHeight);
                if (top.Contains(at) || tabBar.Contains(at))
                    _fx.Hide(i);
            }
        }

        /// <summary>An icon the open decision strip covers or cuts hides with its loop (owner, 22 Dec). No allocation.</summary>
        void HideUnderStrip(float orthographicSize, float screenWidth, float screenHeight, Vector2 cameraCenter)
        {
            if (!MapRoadDecisionStrip.TryCovered(gameObject.scene, screenWidth, screenHeight, out var strip)
                && !MapRoadMomentStrip.TryCovered(gameObject.scene, screenWidth, screenHeight, out strip)
                && !MapArrivalStrip.TryCovered(gameObject.scene, screenWidth, screenHeight, out strip))
                return;
            var units = MapMarkerLod.UnitsPerPixel(orthographicSize, screenHeight);
            for (var i = 0; i < _shown; i++)
            {
                var at = MapMarkerLod.ToScreen(MiddleAt(i), cameraCenter, units, screenWidth, screenHeight);
                var half = PixelsAt(i) * 0.5f;
                if (strip.Overlaps(new Rect(at.x - half, at.y - half, half * 2f, half * 2f)))
                    _fx.Hide(i);
            }
        }

        void Sync(MapRoadEventsSnapshot snapshot)
        {
            _shown = 0;
            var events = snapshot.Status == MapRoadEventsStatus.Ready ? snapshot.Events : null;
            if (events != null)
            {
                if (_hidden.Length < events.Length)
                    _hidden = new bool[events.Length];
                MapRoadReport.Hide(events, _hidden);
                for (var i = 0; i < events.Length && _shown < MaxIcons; i++)
                {
                    if (!TryPlace(events[i].EdgeId, out var world))
                        continue;
                    var icon = _icons[_shown];
                    icon.sprite = MapDispatchCopy.EventPicture(events[i].Type);
                    icon.color = MapDispatchCopy.EventPictureTint(events[i].Type);
                    _home[_shown] = new Vector3(world.x, world.y, 0f);
                    icon.transform.localPosition = _home[_shown];
                    icon.transform.localRotation = Quaternion.identity;
                    icon.enabled = true;
                    icon.gameObject.SetActive(true);
                    _onRoute[_shown] = events[i].OnMyRoute;
                    _eventIds[_shown] = events[i].EventId;
                    _types[_shown] = events[i].Type;
                    _minutes[_shown] = events[i].ExtraMinutes;
                    _extraMs[_shown] = events[i].ExtraMs;
                    _placeKeys[_shown] = events[i].PlaceKey;
                    _edgeIds[_shown] = events[i].EdgeId;
                    _areas[_shown] = events[i].AreaCityId;
                    _twin[_shown] = _hidden[i];
                    _fx.Configure(_shown, events[i].Type, world, events[i].EdgeId);
                    _shown++;
                }
            }

            for (var i = _shown; i < MaxIcons; i++)
            {
                _icons[i].gameObject.SetActive(false);
                _onRoute[i] = false;
                _eventIds[i] = "";
                _minutes[i] = -1;
                _extraMs[i] = ClientRouteDelay.NoExtraMs;
                _placeKeys[i] = "";
                _edgeIds[i] = "";
                _areas[i] = "";
                _twin[i] = false;
                _fx.Clear(i);
            }

            _stretch.Rebuild(_edgeIds, _types, _onRoute, _shown);
        }

        void Build()
        {
            if (_built)
                return;
            _built = true;
            MapSceneOwned.ClearChildren(transform, "Event", MapRoadEventFx.PartName);
            MapSceneOwned.ClearChildren(transform, MapRoadEventStretch.Name);
            _fx = new MapRoadEventFx(transform, MaxIcons);
            _stretch = new MapRoadEventStretch(transform);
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
                _placeKeys[i] = "";
                _edgeIds[i] = "";
                _areas[i] = "";
            }
        }
    }
}
