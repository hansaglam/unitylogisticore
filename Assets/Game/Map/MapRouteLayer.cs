using LogistiCore.Facility;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Map
{
    /// <summary>
    /// Route lines on the world map (13 Dec): every active delivery the road store holds draws a line from its
    /// origin city to its destination, progressively over <see cref="DrawSeconds"/> the first time the map sees it
    /// (after a contract is accepted the new delivery appears on the next read), with the transport's
    /// Material Symbols vehicle riding the drawing head and then travelling along the line. Deliveries carry no
    /// transport mode yet, so v2.0 routes are all road; rail, sea and air are styled
    /// (<see cref="MapTransportStyles"/>) and show in the demo.
    /// <para>
    /// Presentation only: the layer reads the road store and never changes a delivery. The vehicle loops along the
    /// line as a "on the way" sign; it does not claim to show the truck's real position (the read has no start
    /// time), and it waits at the destination once the backend says the delivery can be collected.
    /// </para>
    /// <para>
    /// Performance: a fixed pool of <see cref="MaxRoutes"/> line meshes and vehicle sprites, four shared materials
    /// (one per mode) made once. A route's mesh is filled once when a slot takes it; drawing in only changes the
    /// shader's fill and moving only a transform, so a frame allocates nothing. The store is re-read on its own
    /// event and, for editor fixtures, every <see cref="StorePollSeconds"/>. Effects quality Low draws lines at
    /// once and parks the vehicles half way, so the layer does no per-frame work.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRouteLayer : MonoBehaviour
    {
        public const string ObjectName = "MapRoutes";
        public const string MaterialResource = "MapRouteLine";
        public const string ShaderName = "LogistiCore/Map/RouteLine";
        public const int MaxRoutes = 8;
        public const float DrawSeconds = 1.2f;
        public const float TravelSeconds = 9f;
        public const float ParkedShare = 0.5f;

        /// <summary>Above coastlines (10, 12), below city markers (18, 20).</summary>
        public const int LineOrder = 14;

        /// <summary>Vehicles sit above the markers so a vehicle leaving a city stays visible.</summary>
        public const int VehicleOrder = 22;

        /// <summary>Vehicle icon height in pixels on a 1080-pixel-high screen (the world size follows the camera zoom).</summary>
        public const float VehiclePixels = 26f;

        /// <summary>Share of the line at each end where the travelling vehicle fades in and out.</summary>
        public const float VehicleFadeShare = 0.06f;

        public const float StorePollSeconds = 2f;
        public const float QualityPollSeconds = 1f;

        /// <summary>Fill value that shows the whole line (the shader clips shares above it).</summary>
        public const float FullFill = 1.01f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int WidthId = Shader.PropertyToID("_WidthPixels");
        static readonly int PeriodId = Shader.PropertyToID("_PeriodPixels");
        static readonly int DutyId = Shader.PropertyToID("_Duty");
        static readonly int PatternId = Shader.PropertyToID("_Pattern");
        static readonly int CoreId = Shader.PropertyToID("_Core");
        static readonly int FillId = Shader.PropertyToID("_Fill");

        sealed class Slot
        {
            public GameObject Line;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public SpriteRenderer Vehicle;
            public float SpriteHeight = 1f;
            public string Key = string.Empty;
            public bool Used;
            public MapTransportMode Mode;
            public readonly Vector2[] Points = new Vector2[MapRouteMesh.MaxPoints];
            public readonly float[] Cumulative = new float[MapRouteMesh.MaxPoints];
            public int Count;
            public float Draw;
            public float Travel;
            public bool Arrived;
            public bool FillApplied;
        }

        readonly Slot[] _slots = new Slot[MaxRoutes];
        readonly Material[] _materials = new Material[MapTransportStyles.Modes.Length];
        readonly System.Collections.Generic.List<Vector3> _vertices = new System.Collections.Generic.List<Vector3>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv0 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv1 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv2 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<int> _triangles = new System.Collections.Generic.List<int>(MapRouteMesh.MaxPoints * 6);
        MaterialPropertyBlock _block;
        Camera _camera;
        bool _built;
        bool _demo;
        bool _listening;
        bool _draws = true;
        bool _moves = true;
        float _storePoll;
        float _qualityPoll;
        FacilityEffectsSettings _effects;

        public bool ShowingDemo => _demo;

        /// <summary>Tests pick the Effects quality.</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set
            {
                _effects = value;
                ReadQuality();
            }
        }

        public int RouteCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i] != null && _slots[i].Used)
                        count++;
                }

                return count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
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

        /// <summary>The map scene's route layer, created once beside the map (play mode).</summary>
        public static MapRouteLayer AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;

            Camera camera = null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponent<MapRouteLayer>();
                if (existing != null)
                    return existing;
                if (camera == null)
                {
                    var rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                    if (rig != null)
                        camera = rig.GetComponent<Camera>();
                }
            }

            if (camera == null)
                return null;

            var item = new GameObject(ObjectName);
            item.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(item, scene);
            return Create(item, camera);
        }

        /// <summary>Builds the layer on <paramref name="item"/> (a root at the world origin) for <paramref name="camera"/>.</summary>
        internal static MapRouteLayer Create(GameObject item, Camera camera)
        {
            if (item == null)
                return null;
            var layer = item.GetComponent<MapRouteLayer>();
            if (layer == null)
                layer = item.AddComponent<MapRouteLayer>();
            layer._camera = camera;
            layer.Build();
            return layer;
        }

        /// <summary>The shared material of a mode (made once from the route material asset).</summary>
        public Material MaterialFor(MapTransportMode mode)
        {
            Build();
            var index = (int)mode;
            return index >= 0 && index < _materials.Length ? _materials[index] : null;
        }

        internal Mesh SlotMesh(int index) => Valid(index) ? _slots[index].Mesh : null;
        internal string SlotKey(int index) => Valid(index) && _slots[index].Used ? _slots[index].Key : string.Empty;
        internal MapTransportMode SlotMode(int index) => Valid(index) ? _slots[index].Mode : MapTransportMode.Road;
        internal float SlotFill(int index) => Valid(index) ? _slots[index].Draw : 0f;
        internal Material SlotMaterial(int index) => Valid(index) ? _slots[index].Renderer.sharedMaterial : null;
        internal int SlotPointCount(int index) => Valid(index) ? _slots[index].Count : 0;

        internal Vector2 SlotPoint(int index, int point)
        {
            return Valid(index) && point >= 0 && point < _slots[index].Count ? _slots[index].Points[point] : Vector2.zero;
        }

        internal SpriteRenderer SlotVehicle(int index) => Valid(index) ? _slots[index].Vehicle : null;

        internal float SlotShaderFill(int index)
        {
            if (!Valid(index) || !_slots[index].Renderer.HasPropertyBlock())
                return FullFill;
            _slots[index].Renderer.GetPropertyBlock(_block);
            return _block.GetFloat(FillId);
        }

        bool Valid(int index)
        {
            return index >= 0 && index < _slots.Length && _slots[index] != null;
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;
            if (!_listening)
            {
                MapRoadDeliveriesRead.Applied += OnDeliveriesApplied;
                _listening = true;
            }

            ReadQuality();
            Sync(MapRoadDeliveryStore.Current);
        }

        void OnDisable()
        {
            if (_listening)
            {
                MapRoadDeliveriesRead.Applied -= OnDeliveriesApplied;
                _listening = false;
            }
        }

        void OnDestroy()
        {
            for (var i = 0; i < _materials.Length; i++)
            {
                if (_materials[i] != null)
                    Discard(_materials[i]);
                _materials[i] = null;
            }

            for (var i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null && _slots[i].Mesh != null)
                    Discard(_slots[i].Mesh);
            }
        }

        void OnDeliveriesApplied()
        {
            Sync(MapRoadDeliveryStore.Current);
        }

        void Update()
        {
            if (!Application.isPlaying)
                return;

            var dt = Time.unscaledDeltaTime;
            _qualityPoll += dt;
            if (_qualityPoll >= QualityPollSeconds)
            {
                _qualityPoll = 0f;
                ReadQuality();
            }

            _storePoll += dt;
            if (_storePoll >= StorePollSeconds)
            {
                // Editor fixtures override the store without an event; a slow look catches them.
                _storePoll = 0f;
                if (!_demo && MapRoadDeliveryStore.HasOverride)
                    Sync(MapRoadDeliveryStore.Current);
            }

            Tick(dt);
        }

        void ReadQuality()
        {
            var quality = UiFeel.Read(ref _effects);
            _draws = UiFeel.RouteDraw(quality);
            _moves = UiFeel.RouteVehicleMotion(quality);
        }

        /// <summary>
        /// Matches the slots to the store's active deliveries: a delivery seen before keeps its slot (no redraw),
        /// a new one takes a free slot and draws in, a finished one frees its slot. Not per frame.
        /// </summary>
        internal void Sync(MapRoadDeliverySnapshot snapshot)
        {
            if (_demo)
                return;
            Build();

            var ready = snapshot.Status == MapRoadDeliveryStatus.Ready || snapshot.Status == MapRoadDeliveryStatus.Empty;
            var items = ready ? snapshot.Items : null;
            for (var s = 0; s < _slots.Length; s++)
            {
                var slot = _slots[s];
                if (!slot.Used)
                    continue;
                var keep = false;
                for (var i = 0; items != null && i < items.Length; i++)
                {
                    if (items[i].DeliveryId == slot.Key && Drawable(items[i]))
                    {
                        keep = true;
                        slot.Arrived = items[i].ArrivalReady;
                        break;
                    }
                }

                if (!keep)
                    Release(slot);
            }

            for (var i = 0; items != null && i < items.Length; i++)
            {
                var item = items[i];
                if (!Drawable(item) || Find(item.DeliveryId) != null)
                    continue;
                MapCities.TryGet(item.OriginCityId, out var origin);
                MapCities.TryGet(item.DestinationCityId, out var destination);
                var slot = item.Route.HasEdges ? ShowNetwork(item.DeliveryId, item.Route) : -1;
                if (slot < 0)
                {
                    // Contracts made before İ2 have no routing: today's straight line.
                    slot = Show(
                        item.DeliveryId,
                        MapTransportMode.Road,
                        MapProjection.Project(origin.Latitude, origin.Longitude),
                        MapProjection.Project(destination.Latitude, destination.Longitude));
                }

                if (slot >= 0)
                    _slots[slot].Arrived = item.ArrivalReady;
            }
        }

        static bool Drawable(MapRoadDeliveryItem item)
        {
            return item.Lifecycle == MapRoadLifecycle.Active
                && !MapCities.Same(item.OriginCityId, item.DestinationCityId)
                && item.HasOriginCity
                && item.HasDestinationCity;
        }

        /// <summary>
        /// Puts a route in a free slot and starts drawing it (at once on Low). Returns the slot, or −1 when the
        /// pool is full or the route is degenerate.
        /// </summary>
        internal int Show(string key, MapTransportMode mode, Vector2 origin, Vector2 destination)
        {
            Build();
            if ((destination - origin).sqrMagnitude < 1e-6f)
                return -1;

            var index = FreeSlot();
            if (index < 0)
                return -1;

            var slot = _slots[index];
            var style = MapTransportStyles.Get(mode);
            slot.Count = MapRouteMesh.PointCount(style.Arc);
            MapRouteMesh.Path(origin, destination, style.Arc, slot.Points, slot.Cumulative, slot.Count);
            BeginRoute(slot, key, mode);
            return index;
        }

        /// <summary>
        /// Puts an İ2 network route in a free slot: the pinned corridors joined in order along the road (ROAD
        /// orange, drawn in progressively like any route). Returns the slot, or −1 when the pool is full or the
        /// corridors can't be joined (the caller then falls back to the straight line).
        /// </summary>
        internal int ShowNetwork(string key, MapRouteRef route)
        {
            Build();
            var index = FreeSlot();
            if (index < 0)
                return -1;

            var slot = _slots[index];
            var count = MapRoadNetwork.AssembleWorldRoute(route.NodeIds, route.EdgeIds, slot.Points);
            if (count < 2 || MapRouteMesh.Measure(slot.Points, slot.Cumulative, count) < 1e-3f)
                return -1;

            slot.Count = count;
            BeginRoute(slot, key, MapTransportMode.Road);
            return index;
        }

        int FreeSlot()
        {
            for (var i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Used)
                    return i;
            }

            return -1;
        }

        void BeginRoute(Slot slot, string key, MapTransportMode mode)
        {
            var style = MapTransportStyles.Get(mode);
            slot.Key = key ?? string.Empty;
            slot.Mode = mode;
            slot.Used = true;
            slot.Arrived = false;
            MapRouteMesh.Fill(slot.Mesh, slot.Points, slot.Cumulative, slot.Count, 0f, _vertices, _uv0, _uv1, _uv2, _triangles);
            slot.Renderer.sharedMaterial = MaterialFor(mode);
            var sprite = UiIcons.Get(style.Icon);
            slot.Vehicle.sprite = sprite;
            slot.SpriteHeight = sprite != null && sprite.bounds.size.y > 0.0001f ? sprite.bounds.size.y : 1f;
            slot.Vehicle.color = style.IconColor;
            slot.Draw = _draws ? 0f : 1f;
            slot.Travel = 0f;
            slot.FillApplied = false;
            slot.Line.SetActive(true);
            slot.Vehicle.gameObject.SetActive(true);
            ApplySlot(slot, 0f);
        }

        /// <summary>Shows one route of every mode between real cities (Play Mode demo; no delivery behind it).</summary>
        public void ShowDemo()
        {
            Build();
            ReleaseAll();
            _demo = true;
            Demo("demo-road", MapTransportMode.Road, "ankara", "istanbul");
            Demo("demo-rail", MapTransportMode.Rail, "ankara", "izmir");
            Demo("demo-sea", MapTransportMode.Sea, "antalya", "izmir");
            Demo("demo-air", MapTransportMode.Air, "istanbul", "diyarbakir");
        }

        /// <summary>Ends the demo and shows the store's deliveries again.</summary>
        public void ClearDemo()
        {
            if (!_demo)
                return;
            _demo = false;
            ReleaseAll();
            Sync(MapRoadDeliveryStore.Current);
        }

        void Demo(string key, MapTransportMode mode, string from, string to)
        {
            if (!MapCities.TryGet(from, out var origin) || !MapCities.TryGet(to, out var destination))
                return;
            Show(
                key,
                mode,
                MapProjection.Project(origin.Latitude, origin.Longitude),
                MapProjection.Project(destination.Latitude, destination.Longitude));
        }

        /// <summary>Advances drawing and travel by <paramref name="seconds"/> (tests drive it directly). No allocation.</summary>
        internal void Tick(float seconds)
        {
            if (!_built)
                return;
            var dt = Mathf.Max(0f, seconds);
            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot.Used)
                    ApplySlot(slot, dt);
            }
        }

        void ApplySlot(Slot slot, float dt)
        {
            if (slot.Draw < 1f)
            {
                slot.Draw = _draws ? Mathf.Min(1f, slot.Draw + dt / DrawSeconds) : 1f;
                slot.FillApplied = false;
            }

            if (!slot.FillApplied)
            {
                var drawn = slot.Draw >= 1f;
                _block.SetFloat(FillId, drawn ? FullFill : UiFeel.EaseInOutCubic(slot.Draw));
                slot.Renderer.SetPropertyBlock(_block);
                slot.FillApplied = drawn;
            }

            float share;
            var alpha = 1f;
            if (slot.Draw < 1f)
            {
                // The vehicle rides the drawing head.
                share = UiFeel.EaseInOutCubic(slot.Draw);
            }
            else if (slot.Arrived)
            {
                share = 1f;
            }
            else if (!_moves)
            {
                share = ParkedShare;
            }
            else
            {
                slot.Travel += dt / TravelSeconds;
                if (slot.Travel >= 1f)
                    slot.Travel -= Mathf.Floor(slot.Travel);
                share = slot.Travel;
                alpha = Mathf.Clamp01(Mathf.Min(share, 1f - share) / VehicleFadeShare);
            }

            var position = MapRouteMesh.PointAt(slot.Points, slot.Cumulative, slot.Count, share, out var direction);
            var vehicle = slot.Vehicle;
            var t = vehicle.transform;
            t.localPosition = new Vector3(position.x, position.y, 0f);
            var ortho = _camera != null && _camera.orthographic ? _camera.orthographicSize : 12f;
            var world = VehiclePixels * 2f * ortho / 1080f;
            var scale = world / slot.SpriteHeight;
            t.localScale = new Vector3(scale, scale, 1f);
            var style = MapTransportStyles.Get(slot.Mode);
            if (style.IconTurns)
            {
                vehicle.flipX = false;
                t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            }
            else
            {
                vehicle.flipX = direction.x < 0f;
                t.localRotation = Quaternion.identity;
            }

            var color = style.IconColor;
            color.a = alpha;
            vehicle.color = color;
        }

        Slot Find(string key)
        {
            for (var i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Used && _slots[i].Key == key)
                    return _slots[i];
            }

            return null;
        }

        void ReleaseAll()
        {
            for (var i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null && _slots[i].Used)
                    Release(_slots[i]);
            }
        }

        static void Release(Slot slot)
        {
            slot.Used = false;
            slot.Key = string.Empty;
            slot.Line.SetActive(false);
            slot.Vehicle.gameObject.SetActive(false);
        }

        void Build()
        {
            if (_built)
                return;

            _built = true;
            _block = new MaterialPropertyBlock();
            var template = Resources.Load<Material>(MaterialResource);
            for (var m = 0; m < _materials.Length; m++)
            {
                var style = MapTransportStyles.Get((MapTransportMode)m);
                var material = template != null ? new Material(template) : new Material(Shader.Find(ShaderName));
                material.name = "MapRoute" + style.Mode;
                material.hideFlags = HideFlags.DontSave;
                material.SetColor(ColorId, style.Color);
                material.SetFloat(WidthId, style.WidthPixels);
                material.SetFloat(PeriodId, style.PeriodPixels);
                material.SetFloat(DutyId, style.Duty);
                material.SetFloat(PatternId, (float)style.Pattern);
                material.SetFloat(CoreId, MapTransportStyles.RailCoreShare);
                material.SetFloat(FillId, FullFill);
                _materials[m] = material;
            }

            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = new Slot();
                slot.Line = new GameObject("Route" + i, typeof(MeshFilter), typeof(MeshRenderer));
                slot.Line.hideFlags = HideFlags.DontSave;
                slot.Line.transform.SetParent(transform, false);
                slot.Mesh = new Mesh { name = "Route" + i };
                slot.Mesh.hideFlags = HideFlags.DontSave;
                slot.Mesh.MarkDynamic();
                slot.Line.GetComponent<MeshFilter>().sharedMesh = slot.Mesh;
                slot.Renderer = slot.Line.GetComponent<MeshRenderer>();
                slot.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                slot.Renderer.receiveShadows = false;
                slot.Renderer.sortingOrder = LineOrder;
                slot.Renderer.sharedMaterial = _materials[0];

                var vehicle = new GameObject("Vehicle" + i, typeof(SpriteRenderer));
                vehicle.hideFlags = HideFlags.DontSave;
                vehicle.transform.SetParent(transform, false);
                slot.Vehicle = vehicle.GetComponent<SpriteRenderer>();
                slot.Vehicle.sortingOrder = VehicleOrder;
                slot.Line.SetActive(false);
                vehicle.SetActive(false);
                _slots[i] = slot;
            }
        }

        static void Discard(Object target)
        {
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }
    }
}
