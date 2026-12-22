using System;
using LogistiCore.Backend;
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
    /// Presentation only: the layer reads the deliveries (<see cref="MapDispatch.Road"/>: the road store, or the
    /// route demo while it plays) and never changes one. Owner feedback fb8 2: each truck sits where the backend's
    /// times put it — the plan's per-node times (<c>nodeTimes</c>) when present, else <c>startedAt</c> and
    /// <c>expectedArrivalAt</c> — against the backend clock (<see cref="ClientServerClock"/>; the demo's own clock while
    /// it plays), interpolated along the route geometry; it waits at the destination once the backend says the
    /// delivery can be collected. A route with no times (an old delivery, the mode demo) keeps the looping "on the
    /// way" sign. The truck keeps one on-screen size at every zoom (<see cref="VehiclePixels"/> points), steps aside
    /// from city name plates or hides while it would cover one (city labels win), and a tap on it
    /// (<see cref="HitAt"/>, a full touch target) opens <see cref="MapTruckCard"/>.
    /// </para>
    /// <para>
    /// Performance: a fixed pool of <see cref="MaxRoutes"/> line meshes and vehicle sprites, four shared materials
    /// (one per mode) made once. A route's mesh is filled once when a slot takes it; drawing in only changes the
    /// shader's fill and moving only a transform, so a frame allocates nothing. ISO times are parsed when the
    /// deliveries are read, never per frame. The deliveries are re-read on their events and, for editor fixtures and
    /// the demo, every <see cref="StorePollSeconds"/>. Effects quality Low draws lines at once and moves the trucks in
    /// steps of <see cref="LowStepSeconds"/> instead of smoothly.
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

        /// <summary>
        /// Vehicle icon height in screen points (fb8 2: one readable size at every zoom and on every phone; the world
        /// size follows the camera zoom). Pixels are points × <see cref="MapCommandLayout.PointScale"/>.
        /// </summary>
        public const float VehiclePixels = 26f;

        /// <summary>Screen points around a truck's centre that count as a tap on it: a 52-point circle (≥ 44 touch).</summary>
        public const float HitRadiusPoints = 26f;

        /// <summary>Points kept between a truck and a city name plate when it steps aside.</summary>
        public const float LabelGapPoints = 3f;

        // The farthest a truck steps off its road for a city plate, in half icon steps (3 = one and a half icons).
        const int MaxSideSteps = 3;

        /// <summary>Effects Low: the timed trucks move in steps this far apart instead of every frame.</summary>
        public const float LowStepSeconds = 5f;

        /// <summary>Route nodes a schedule holds (the backend's combined route is at most 128 nodes).</summary>
        public const int MaxNodes = 129;

        /// <summary>City name plates the trucks keep clear of.</summary>
        public const int MaxLabelRects = 128;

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

            // fb8 2: the backend's schedule (UTC ticks), parsed when the deliveries are read.
            public bool Timed;
            public long StartTicks;
            public long ArrivalTicks;
            public readonly long[] NodeTicks = new long[MaxNodes];
            public readonly float[] NodeShare = new float[MaxNodes];
            public readonly int[] NodeAt = new int[MaxNodes];
            public int NodeCount;
            public int NodeMarks;
            public float Share = -1f;
            public Vector2 Base;
            public Vector2 Direction = Vector2.right;
            public bool Yielded;
            public string RouteId = string.Empty;
            public string TruckId = string.Empty;
            public string DriverId = string.Empty;
            public string OriginCityId = string.Empty;
            public string DestinationCityId = string.Empty;
            public string ArrivalIso = string.Empty;
        }

        readonly Slot[] _slots = new Slot[MaxRoutes];
        readonly Material[] _materials = new Material[MapTransportStyles.Modes.Length];
        readonly System.Collections.Generic.List<Vector3> _vertices = new System.Collections.Generic.List<Vector3>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv0 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv1 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv2 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<int> _triangles = new System.Collections.Generic.List<int>(MapRouteMesh.MaxPoints * 6);
        MaterialPropertyBlock _block;
        // A script reload keeps private fields but not readonly arrays or static events (Unity's hot-reload
        // serialization): these flags must start over with them, or Build would skip refilling the slots and the events would stay unheard.
        [System.NonSerialized] bool _built;
        [System.NonSerialized] bool _listening;
        Camera _camera;
        bool _demo;
        bool _draws = true;
        bool _moves = true;
        float _storePoll;
        float _qualityPoll;
        float _lowStep;
        bool _stepDue = true;
        float _screenHeight = 1080f;
        float _pointScale = 1f;
        FacilityEffectsSettings _effects;
        MapMarkerLayer _markers;
        readonly Rect[] _labels = new Rect[MaxLabelRects];
        readonly Vector2[] _rerouteScratch = new Vector2[MapRouteMesh.MaxPoints];
        readonly float[] _rerouteCumulative = new float[MapRouteMesh.MaxPoints];
        readonly int[] _rerouteMarks = new int[MaxNodes];
        static MapRouteLayer _current;
        static readonly Func<DateTime> BackendClock = BackendNow;

        public bool ShowingDemo => _demo;

        /// <summary>The map scene's route layer while it is enabled (the truck card's taps read it).</summary>
        internal static MapRouteLayer Current => _current;

        /// <summary>The clock the trucks' times are read against; tests replace it.</summary>
        internal Func<DateTime> Clock { get; set; } = BackendClock;

        /// <summary>The city name plates the trucks keep clear of (play mode finds the map's marker layer).</summary>
        internal MapMarkerLayer Markers
        {
            get => _markers;
            set => _markers = value;
        }

        static DateTime BackendNow()
        {
            return MapDispatchDemo.Active ? MapDispatchDemo.UtcNow : ClientServerClock.UtcNow;
        }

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

        /// <summary>The map scene's route layer, created once beside the map (play mode).</summary>
        public static MapRouteLayer AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;

            Camera camera = null;
            MapMarkerLayer markers = null;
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

                if (markers == null)
                    markers = roots[i].GetComponentInChildren<MapMarkerLayer>(true);
            }

            if (camera == null)
                return null;

            var item = new GameObject(ObjectName);
            item.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(item, scene);
            MapSceneOwned.Bind(item, scene);
            var layer = Create(item, camera);
            if (layer != null)
                layer._markers = markers;
            return layer;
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

        /// <summary>The share of the route the truck stands at (−1 before the first placement).</summary>
        internal float SlotShare(int index) => Valid(index) ? _slots[index].Share : -1f;

        /// <summary>True when the truck follows the backend's times (fb8 2).</summary>
        internal bool SlotTimed(int index) => Valid(index) && _slots[index].Timed;

        /// <summary>True while the truck hides because no place beside its road keeps clear of a city name.</summary>
        internal bool SlotYielded(int index) => Valid(index) && _slots[index].Used && _slots[index].Yielded;

        /// <summary>The truck's place on its route, before any step aside from a city name (world units).</summary>
        internal Vector2 SlotBase(int index) => Valid(index) ? _slots[index].Base : Vector2.zero;

        /// <summary>Where <paramref name="deliveryId"/>'s truck stands on the map now.</summary>
        internal bool TryVehicle(string deliveryId, out Vector2 world)
        {
            for (var i = 0; Valid(i); i++)
            {
                if (_slots[i].Used && _slots[i].Key == deliveryId && _slots[i].Vehicle != null && _slots[i].Vehicle.gameObject.activeInHierarchy)
                {
                    world = _slots[i].Vehicle.transform.position;
                    return true;
                }
            }

            world = default;
            return false;
        }

        internal string SlotDelivery(int index) => Valid(index) && _slots[index].Used ? _slots[index].Key : string.Empty;
        internal string SlotTruck(int index) => Valid(index) && _slots[index].Used ? _slots[index].TruckId : string.Empty;
        internal string SlotDriver(int index) => Valid(index) && _slots[index].Used ? _slots[index].DriverId : string.Empty;
        internal string SlotOrigin(int index) => Valid(index) && _slots[index].Used ? _slots[index].OriginCityId : string.Empty;
        internal string SlotDestination(int index) => Valid(index) && _slots[index].Used ? _slots[index].DestinationCityId : string.Empty;
        internal string SlotArrival(int index) => Valid(index) && _slots[index].Used ? _slots[index].ArrivalIso : string.Empty;
        internal bool SlotArrived(int index) => Valid(index) && _slots[index].Used && _slots[index].Arrived;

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
            _current = this;
            if (!Application.isPlaying)
                return;
            if (!_listening)
            {
                MapRoadDeliveriesRead.Applied += OnDeliveriesApplied;
                MapDispatchDemo.Changed += OnDeliveriesApplied;
                _listening = true;
            }

            ReadQuality();
            Sync(MapDispatch.Road);
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
            if (_listening)
            {
                MapRoadDeliveriesRead.Applied -= OnDeliveriesApplied;
                MapDispatchDemo.Changed -= OnDeliveriesApplied;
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
            // A leftover of an earlier Play session (no loaded scene) stops listening instead of drawing.
            if (MapSceneOwned.Orphaned(this))
            {
                OnDisable();
                return;
            }

            Sync(MapDispatch.Road);
        }

        void Update()
        {
            if (!Application.isPlaying || MapSceneOwned.Orphaned(this))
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
                // Editor fixtures override the store without an event, and the route demo's arrivals come with its
                // clock: a slow look catches them.
                _storePoll = 0f;
                if (!_demo && (MapRoadDeliveryStore.HasOverride || MapDispatchDemo.Active))
                    Sync(MapDispatch.Road);
            }

            Tick(dt);
            if (_camera != null)
            {
                var width = Screen.width;
                var height = Screen.height;
                var labels = _markers != null ? _markers.CopyLabelRects(width, height, _labels) : 0;
                var centre = _camera.transform.position;
                Place(new Vector2(centre.x, centre.y), _camera.orthographicSize, width, height, _labels, labels);
            }
        }

        void ReadQuality()
        {
            var quality = UiFeel.Read(ref _effects);
            _draws = UiFeel.RouteDraw(quality);
            var moves = UiFeel.RouteVehicleMotion(quality);
            if (moves != _moves)
                _stepDue = true;
            _moves = moves;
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
                        if (items[i].RouteId != slot.RouteId && items[i].Route.HasEdges)
                        {
                            // A reroute: the new road replaces the old one where it stands (no second draw-in).
                            // Assembled aside first: a road that can't be joined leaves the drawn one untouched.
                            var count = MapRoadNetwork.AssembleWorldRoute(items[i].Route.NodeIds, items[i].Route.EdgeIds, _rerouteScratch, _rerouteMarks);
                            if (count >= 2 && MapRouteMesh.Measure(_rerouteScratch, _rerouteCumulative, count) >= 1e-3f)
                            {
                                System.Array.Copy(_rerouteScratch, slot.Points, count);
                                System.Array.Copy(_rerouteCumulative, slot.Cumulative, count);
                                System.Array.Copy(_rerouteMarks, slot.NodeAt, _rerouteMarks.Length);
                                slot.Count = count;
                                slot.NodeMarks = items[i].Route.EdgeIds.Length + 1;
                                MapRouteMesh.Fill(slot.Mesh, slot.Points, slot.Cumulative, slot.Count, 0f, _vertices, _uv0, _uv1, _uv2, _triangles);
                            }
                        }

                        Describe(slot, items[i]);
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
                    Describe(_slots[slot], item);
            }

            _stepDue = true;
        }

        /// <summary>
        /// Copies a delivery's ids, cities and the backend's times into its slot (on a read, not per frame): the
        /// plan's per-node times when they match the drawn nodes, else the start and expected arrival.
        /// </summary>
        void Describe(Slot slot, MapRoadDeliveryItem item)
        {
            slot.Arrived = item.ArrivalReady;
            slot.RouteId = item.RouteId;
            slot.TruckId = item.TruckId;
            slot.DriverId = item.DriverId;
            slot.OriginCityId = item.OriginCityId;
            slot.DestinationCityId = item.DestinationCityId;
            slot.ArrivalIso = item.ExpectedArrivalAt;
            slot.NodeCount = 0;
            var started = MapCountdownCopy.TryUtc(item.StartedAt, out var start);
            var arrives = MapCountdownCopy.TryUtc(item.ExpectedArrivalAt, out var arrival);
            slot.StartTicks = started ? start.Ticks : 0L;
            slot.ArrivalTicks = arrives ? arrival.Ticks : 0L;

            var times = item.Plan.Present ? item.Plan.NodeTimes : null;
            var nodes = times != null ? times.Length : 0;
            if (nodes >= 2 && nodes == slot.NodeMarks && nodes <= MaxNodes && slot.Count >= 2)
            {
                var total = slot.Cumulative[slot.Count - 1];
                var ok = total > 0f;
                for (var k = 0; ok && k < nodes; k++)
                {
                    ok = MapCountdownCopy.TryUtc(times[k], out var at) && (k == 0 || at.Ticks >= slot.NodeTicks[k - 1]);
                    if (!ok)
                        break;
                    slot.NodeTicks[k] = at.Ticks;
                    var point = Mathf.Clamp(slot.NodeAt[k], 0, slot.Count - 1);
                    slot.NodeShare[k] = slot.Cumulative[point] / total;
                }

                if (ok)
                {
                    slot.NodeCount = nodes;
                    if (!started)
                        slot.StartTicks = slot.NodeTicks[0];
                    if (!arrives)
                        slot.ArrivalTicks = slot.NodeTicks[nodes - 1];
                }
            }

            slot.Timed = slot.NodeCount >= 2 || (slot.StartTicks > 0L && slot.ArrivalTicks > slot.StartTicks);
        }

        /// <summary>
        /// The share of the route reached at <paramref name="nowTicks"/>: between the two nodes whose backend times
        /// bracket it when there are node times, else between start and arrival; 0 before, 1 after. Pure maths.
        /// </summary>
        internal static float ScheduleShare(long nowTicks, long startTicks, long arrivalTicks, long[] nodeTicks, float[] nodeShare, int nodeCount)
        {
            if (nodeTicks != null && nodeShare != null && nodeCount >= 2)
            {
                if (nowTicks <= nodeTicks[0])
                    return nodeShare[0];
                if (nowTicks >= nodeTicks[nodeCount - 1])
                    return 1f;
                for (var k = 1; k < nodeCount; k++)
                {
                    if (nowTicks > nodeTicks[k])
                        continue;
                    var span = nodeTicks[k] - nodeTicks[k - 1];
                    var local = span > 0L ? (float)((double)(nowTicks - nodeTicks[k - 1]) / span) : 1f;
                    return Mathf.Lerp(nodeShare[k - 1], nodeShare[k], Mathf.Clamp01(local));
                }

                return 1f;
            }

            if (arrivalTicks <= startTicks)
                return nowTicks >= arrivalTicks ? 1f : 0f;
            return Mathf.Clamp01((float)((double)(nowTicks - startTicks) / (arrivalTicks - startTicks)));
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
            // A straight line has two nodes: its ends (start and arrival times still apply).
            slot.NodeAt[0] = 0;
            slot.NodeAt[1] = slot.Count - 1;
            slot.NodeMarks = 2;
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
            var count = MapRoadNetwork.AssembleWorldRoute(route.NodeIds, route.EdgeIds, slot.Points, slot.NodeAt);
            if (count < 2 || MapRouteMesh.Measure(slot.Points, slot.Cumulative, count) < 1e-3f)
                return -1;

            slot.Count = count;
            BeginRoute(slot, key, MapTransportMode.Road);
            slot.NodeMarks = route.EdgeIds.Length + 1;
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
            slot.Timed = false;
            slot.NodeCount = 0;
            slot.NodeMarks = 0;
            slot.Share = -1f;
            slot.Yielded = false;
            slot.Vehicle.enabled = true;
            slot.RouteId = string.Empty;
            slot.TruckId = string.Empty;
            slot.DriverId = string.Empty;
            slot.OriginCityId = string.Empty;
            slot.DestinationCityId = string.Empty;
            slot.ArrivalIso = string.Empty;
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
            Sync(MapDispatch.Road);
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
            // Effects Low: timed trucks move in steps (every LowStepSeconds), not every frame.
            if (!_moves)
            {
                _lowStep += dt;
                if (_lowStep >= LowStepSeconds)
                {
                    _lowStep = 0f;
                    _stepDue = true;
                }
            }

            var step = _moves || _stepDue;
            var nowTicks = 0L;
            if (step)
            {
                var clock = Clock ?? BackendClock;
                nowTicks = clock().Ticks;
            }

            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot.Used)
                    ApplySlot(slot, dt, step, nowTicks);
            }

            _stepDue = false;
        }

        void ApplySlot(Slot slot, float dt)
        {
            ApplySlot(slot, dt, true, (Clock ?? BackendClock)().Ticks);
        }

        void ApplySlot(Slot slot, float dt, bool step, long nowTicks)
        {
            if (slot.Timed && !step && slot.Share < 0f)
            {
                // A truck seen for the first time between Low steps is placed at once.
                step = true;
                nowTicks = (Clock ?? BackendClock)().Ticks;
            }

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
            if (slot.Timed)
            {
                // fb8 2: where the backend's times put the truck (a step on Effects Low); it never runs ahead of the
                // line drawing in.
                if (step || slot.Share < 0f)
                    slot.Share = slot.Arrived
                        ? 1f
                        : ScheduleShare(nowTicks, slot.StartTicks, slot.ArrivalTicks, slot.NodeTicks, slot.NodeShare, slot.NodeCount);
                share = slot.Draw < 1f ? Mathf.Min(slot.Share, UiFeel.EaseInOutCubic(slot.Draw)) : slot.Share;
            }
            else if (slot.Draw < 1f)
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

            if (!slot.Timed)
                slot.Share = share;
            var position = MapRouteMesh.PointAt(slot.Points, slot.Cumulative, slot.Count, share, out var direction);
            slot.Base = position;
            slot.Direction = direction;
            var vehicle = slot.Vehicle;
            var t = vehicle.transform;
            t.localPosition = new Vector3(position.x, position.y, 0f);
            var ortho = _camera != null && _camera.orthographic ? _camera.orthographicSize : 12f;
            var world = MapMarkerLod.ScaleForPixels(VehiclePixels * _pointScale, ortho, _screenHeight);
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

        /// <summary>
        /// Puts the trucks on screen for this camera pose (play mode every frame after <see cref="Tick"/>; tests drive
        /// it): one size in screen points at every zoom, and a truck that would cover a city name plate in
        /// <paramref name="labels"/> steps to the side of its road, or hides while no side is clear (city labels win).
        /// No allocation.
        /// </summary>
        internal void Place(Vector2 cameraCenter, float orthographicSize, float width, float height, Rect[] labels, int labelCount)
        {
            if (!_built)
                return;
            _screenHeight = height < 1f ? 1f : height;
            _pointScale = MapCommandLayout.PointScale(width, height);
            var units = PixelUnits(orthographicSize, _screenHeight);
            var pixels = VehiclePixels * _pointScale;
            var world = MapMarkerLod.ScaleForPixels(pixels, orthographicSize, _screenHeight);
            var gap = LabelGapPoints * _pointScale;
            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (!slot.Used)
                    continue;
                var scale = world / slot.SpriteHeight;
                var t = slot.Vehicle.transform;
                t.localScale = new Vector3(scale, scale, 1f);
                var screen = MapMarkerLod.ToScreen(slot.Base, cameraCenter, units, width, height);
                var clear = ClearSpot(screen, slot.Direction, pixels * 0.5f, gap, labels, labelCount, out var shift);
                slot.Yielded = !clear;
                if (slot.Vehicle.enabled != clear)
                    slot.Vehicle.enabled = clear;
                var at = slot.Base + shift * units;
                t.localPosition = new Vector3(at.x, at.y, 0f);
            }
        }

        static float PixelUnits(float orthographicSize, float height)
        {
            return MapMarkerLod.UnitsPerPixel(orthographicSize, height);
        }

        /// <summary>
        /// A screen offset (pixels) that keeps an icon of half size <paramref name="half"/> at <paramref name="screen"/>
        /// clear of every rectangle in <paramref name="labels"/>: none, then to either side of the road
        /// (<paramref name="direction"/>), then along it; one icon away first, then one and a half (fb9: a city plate
        /// is taller than one icon step, so one step never cleared it). False when every place touches a
        /// label (the icon yields).
        /// </summary>
        internal static bool ClearSpot(Vector2 screen, Vector2 direction, float half, float gap, Rect[] labels, int labelCount, out Vector2 shift)
        {
            shift = Vector2.zero;
            if (labels == null || labelCount <= 0 || !Covers(screen, half + gap, labels, labelCount))
                return true;
            var along = direction.sqrMagnitude > 1e-8f ? direction.normalized : Vector2.right;
            var side = new Vector2(-along.y, along.x);
            var reach = half * 2f + gap;
            for (var step = 2; step <= MaxSideSteps; step++)
            {
                var distance = reach * step * 0.5f;
                for (var c = 0; c < 4; c++)
                {
                    Vector2 candidate;
                    switch (c)
                    {
                        case 0:
                            candidate = side * distance;
                            break;
                        case 1:
                            candidate = -side * distance;
                            break;
                        case 2:
                            candidate = along * distance;
                            break;
                        default:
                            candidate = -along * distance;
                            break;
                    }

                    if (!Covers(screen + candidate, half + gap, labels, labelCount))
                    {
                        shift = candidate;
                        return true;
                    }
                }
            }

            return false;
        }

        static bool Covers(Vector2 centre, float half, Rect[] labels, int labelCount)
        {
            var count = Mathf.Min(labelCount, labels.Length);
            for (var i = 0; i < count; i++)
            {
                var r = labels[i];
                if (centre.x + half > r.xMin && centre.x - half < r.xMax && centre.y + half > r.yMin && centre.y - half < r.yMax)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// The shown truck nearest to <paramref name="screen"/> within <see cref="HitRadiusPoints"/> (a full touch
        /// target), or −1. A truck hidden behind a city name takes no tap. Pure screen maths.
        /// </summary>
        internal int HitAt(Vector2 screen, Vector2 cameraCenter, float orthographicSize, float width, float height)
        {
            var units = MapMarkerLod.UnitsPerPixel(orthographicSize, height);
            var radius = Mathf.Max(HitRadiusPoints, VehiclePixels * 0.5f + 8f) * MapCommandLayout.PointScale(width, height);
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot == null || !slot.Used || slot.Yielded || !slot.Vehicle.gameObject.activeSelf)
                    continue;
                var position = slot.Vehicle.transform.localPosition;
                var at = MapMarkerLod.ToScreen(new Vector2(position.x, position.y), cameraCenter, units, width, height);
                var distance = (at - screen).sqrMagnitude;
                if (distance <= radius * radius && distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            return best;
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
            slot.Timed = false;
            slot.Yielded = false;
            slot.Line.SetActive(false);
            slot.Vehicle.gameObject.SetActive(false);
        }

        void Build()
        {
            if (_built)
                return;

            _built = true;
            MapSceneOwned.ClearChildren(transform, "Route", "Vehicle");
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

        static void Discard(UnityEngine.Object target)
        {
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }
    }
}
