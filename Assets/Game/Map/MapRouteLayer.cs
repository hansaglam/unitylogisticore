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

        /// <summary>The road truck's length in screen points, the same at every zoom and on every phone.</summary>
        public const float TruckPoints = 31f;

        /// <summary>
        /// How far to each side along the road, in metres of truck, its bends are evened out for the truck
        /// (<see cref="MapTruckTrack"/>): 18 screen points. Real roads bend every few points on this map and the truck is 31
        /// long, so one that follows every kink jerks and folds up; this keeps it within three points of the line, which is
        /// less than half its own width.
        /// </summary>
        public const float TrackMetres = 6.5f;

        /// <summary>The most a truck bends between cab and trailer, degrees on screen.</summary>
        public const float MaxBendDegrees = 50f;

        /// <summary>Seconds to each side over which a truck's speed goes from one stretch of road to the next.</summary>
        public const float SpeedBlendSeconds = 0.8f;

        /// <summary>A clock this far off, or a frame this long, puts the trucks straight where they belong; less is evened out.</summary>
        public const float ClockSnapSeconds = 2f;
        public const float LongFrameSeconds = 0.1f;

        /// <summary>How much faster or slower than real time the trucks run while they catch up with the backend's clock.</summary>
        public const float ClockCatchUp = 0.4f;

        /// <summary>How much of a truck is seen while it passes under a city's name (the name wins).</summary>
        public const float UnderNameAlpha = 0.45f;

        /// <summary>Seconds a truck takes to fade under a name and to come back.</summary>
        public const float NameFadeSeconds = 0.25f;

        // The dark edge that lifts a delivery's line off the map, pixels at 1080.
        const float CasingPixels = 2.2f;

        // How far the drawn truck's middle stands over the road, metres.
        const float TruckTall = 1.4f;

        /// <summary>A truck is looked at in this many stretches, nose to tail, when a city name may cover it.</summary>
        internal const int TruckParts = 5;

        /// <summary>Half the size of one stretch, metres.</summary>
        internal static readonly Vector2 TruckPartHalf = new Vector2(1.6f, 1.9f);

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
        static readonly int DoneId = Shader.PropertyToID("_Done");
        static readonly int FlowId = Shader.PropertyToID("_Flow");
        static readonly int CasingId = Shader.PropertyToID("_Casing");

        sealed class Slot
        {
            public GameObject Line;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public SpriteRenderer Vehicle;
            public float SpriteHeight = 1f;

            /// <summary>The road's truck: <see cref="Vehicle"/> is its cab, these its trailer and its headlamps' light.</summary>
            public SpriteRenderer Trailer;
            public SpriteRenderer Beam;
            public bool Truck;
            public bool Cold;
            public int CabHeading = -1;
            public int TrailerHeading = -1;
            public MapTruckTrack Track;
            public float Fade = 1f;
            public float Alpha = 1f;
            public float DoneApplied = -1f;

            /// <summary>Its own depth, so two trucks that meet never interleave.</summary>
            public float Depth;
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
        long _shownTicks;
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
            MapParkedTruck.Create(item, camera, markers);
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
        /// <summary>The drawn heading of a road truck's cab or trailer (<see cref="MapTruckSheet"/>), or −1.</summary>
        internal int SlotCabHeading(int index) => Valid(index) && _slots[index].Truck ? _slots[index].CabHeading : -1;
        internal int SlotTrailerHeading(int index) => Valid(index) && _slots[index].Truck ? _slots[index].TrailerHeading : -1;
        internal bool SlotTruckPicture(int index) => Valid(index) && _slots[index].Truck;
        internal Vector2 SlotDirection(int index) => Valid(index) ? _slots[index].Direction : Vector2.right;
        internal SpriteRenderer SlotTrailer(int index) => Valid(index) ? _slots[index].Trailer : null;
        internal SpriteRenderer SlotBeam(int index) => Valid(index) ? _slots[index].Beam : null;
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

        /// <summary>
        /// The delivery whose truck the city names step aside for (31 Dec): the player's first truck, while the guide shows
        /// it. Every other truck goes quiet under a name (<see cref="Slot.Yielded"/>). Empty for none.
        /// </summary>
        internal string Watched = string.Empty;

        /// <summary>
        /// The watched truck's box on screen, pixels, in whole steps of <see cref="WatchedStep"/> points, so the names are
        /// not placed again on every frame it drives.
        /// </summary>
        internal bool TryWatched(Vector2 cameraCenter, float orthographicSize, float width, float height, out Rect box)
        {
            box = default;
            for (var i = 0; Watched.Length > 0 && Valid(i); i++)
            {
                var slot = _slots[i];
                if (!slot.Used || !slot.Truck || slot.Key != Watched || slot.Vehicle == null || !slot.Vehicle.gameObject.activeInHierarchy)
                    continue;
                var scale = MapCommandLayout.PointScale(width, height);
                var metre = TruckPoints / MapTruckSheet.Length * scale;
                var screen = MapMarkerLod.ToScreen(slot.Base, cameraCenter, PixelUnits(orthographicSize, height), width, height);
                var one = screen + TruckPart(slot.Direction, metre, 0);
                var other = screen + TruckPart(slot.Direction, metre, TruckParts - 1);
                var half = TruckPartHalf * metre;
                var min = Vector2.Min(one, other) - half;
                var max = Vector2.Max(one, other) + half;
                var step = WatchedStep * scale;
                box = Rect.MinMaxRect(Mathf.Floor(min.x / step) * step, Mathf.Floor(min.y / step) * step, Mathf.Ceil(max.x / step) * step, Mathf.Ceil(max.y / step) * step);
                return true;
            }

            return false;
        }

        const float WatchedStep = 6f;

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
                                LayTrack(slot);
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
            slot.Cold = item.Cold;
            slot.TrailerHeading = -1;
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

        /// <summary>
        /// <see cref="ScheduleShare"/> as a truck drives it: at a node its speed goes over from one road's to the next's in
        /// <see cref="SpeedBlendSeconds"/> to each side instead of at once. Exact at the start and the end. Pure maths.
        /// </summary>
        internal static float BlendedShare(long nowTicks, long startTicks, long arrivalTicks, long[] nodeTicks, float[] nodeShare, int nodeCount)
        {
            var nodes = nodeTicks != null && nodeShare != null && nodeCount >= 2;
            var from = nodes ? nodeTicks[0] : startTicks;
            var to = nodes ? nodeTicks[nodeCount - 1] : arrivalTicks;
            var reach = Math.Min((long)(SpeedBlendSeconds * TimeSpan.TicksPerSecond), Math.Min(nowTicks - from, to - nowTicks));
            if (!nodes || reach <= 0L)
                return ScheduleShare(nowTicks, startTicks, arrivalTicks, nodeTicks, nodeShare, nodeCount);
            const int samples = 4;
            var sum = 0f;
            for (var i = -samples; i <= samples; i++)
                sum += ScheduleShare(nowTicks + reach * i / samples, startTicks, arrivalTicks, nodeTicks, nodeShare, nodeCount);
            return sum / (samples * 2 + 1);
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

        /// <summary>Tests: a road along any points, and the truck put anywhere on it (it stays there until the next Tick).</summary>
        internal int ShowPath(string key, Vector2[] path)
        {
            Build();
            var index = FreeSlot();
            if (index < 0)
                return -1;
            var slot = _slots[index];
            System.Array.Copy(path, slot.Points, path.Length);
            slot.Count = path.Length;
            MapRouteMesh.Measure(slot.Points, slot.Cumulative, slot.Count);
            BeginRoute(slot, key, MapTransportMode.Road);
            return index;
        }

        /// <summary>The truck's own evened-out way along the slot's road; call when the road's points change.</summary>
        static void LayTrack(Slot slot)
        {
            if (!slot.Truck)
                return;
            slot.Track = slot.Track ?? new MapTruckTrack(MapRouteMesh.MaxPoints);
            slot.Track.Lay(slot.Points, slot.Cumulative, slot.Count);
        }

        internal void SetShare(int index, float share)
        {
            var slot = _slots[index];
            slot.Share = share;
            slot.Base = MapRouteMesh.PointAt(slot.Points, slot.Cumulative, slot.Count, share, out var direction);
            slot.Direction = direction;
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
            slot.Truck = mode == MapTransportMode.Road && MapTruckSheet.Ready;
            LayTrack(slot);
            slot.Cold = false;
            slot.CabHeading = -1;
            slot.TrailerHeading = -1;
            slot.Fade = 1f;
            slot.DoneApplied = -1f;
            var sprite = slot.Truck ? null : UiIcons.Get(style.Icon);
            slot.Vehicle.sprite = sprite;
            slot.SpriteHeight = sprite != null && sprite.bounds.size.y > 0.0001f ? sprite.bounds.size.y : 1f;
            slot.Vehicle.color = slot.Truck ? Color.white : style.IconColor;
            slot.Vehicle.flipX = false;
            slot.Vehicle.transform.localRotation = Quaternion.identity;
            slot.Trailer.gameObject.SetActive(slot.Truck);
            slot.Beam.gameObject.SetActive(slot.Truck);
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
                _shownTicks = Glide(_shownTicks, (Clock ?? BackendClock)().Ticks, _moves ? dt : 0f);
                nowTicks = _shownTicks;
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
            ApplySlot(slot, dt, true, NowTicks());
        }

        /// <summary>The time the trucks are shown at; the clock itself when that is far from it.</summary>
        long NowTicks()
        {
            var now = (Clock ?? BackendClock)().Ticks;
            return Math.Abs(now - _shownTicks) <= (long)(ClockSnapSeconds * TimeSpan.TicksPerSecond) ? _shownTicks : now;
        }

        /// <summary>
        /// The trucks' time one frame after <paramref name="shown"/>: it runs with the frames and is drawn gently to
        /// <paramref name="clock"/>. Every answer of the backend sets the client's clock anew, some tenths of a second off by
        /// the way it took; a truck put straight there hops along its road. Never backwards; straight to the clock when it is
        /// far off, on a long frame and without a frame time. Pure maths.
        /// </summary>
        internal static long Glide(long shown, long clock, float seconds)
        {
            if (seconds <= 0f || seconds > LongFrameSeconds)
                return clock;
            var step = (double)seconds * TimeSpan.TicksPerSecond;
            var off = clock - (shown + step);
            if (Math.Abs(off) > ClockSnapSeconds * TimeSpan.TicksPerSecond)
                return clock;
            var most = step * ClockCatchUp;
            return (long)(shown + step + Math.Max(-most, Math.Min(most, off * seconds * 2d)));
        }

        void ApplySlot(Slot slot, float dt, bool step, long nowTicks)
        {
            if (slot.Timed && !step && slot.Share < 0f)
            {
                // A truck seen for the first time between Low steps is placed at once.
                step = true;
                nowTicks = NowTicks();
            }

            if (slot.Draw < 1f)
            {
                slot.Draw = _draws ? Mathf.Min(1f, slot.Draw + dt / DrawSeconds) : 1f;
                slot.FillApplied = false;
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
                        : BlendedShare(nowTicks, slot.StartTicks, slot.ArrivalTicks, slot.NodeTicks, slot.NodeShare, slot.NodeCount);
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
            slot.Alpha = alpha;
            slot.Fade = dt <= 0f ? slot.Fade : Mathf.MoveTowards(slot.Fade, slot.Yielded ? UnderNameAlpha : 1f, dt / NameFadeSeconds);
            // The road behind the truck is quiet, the road still ahead of it bright.
            var done = slot.Timed ? share : 0f;
            if (!slot.FillApplied || Mathf.Abs(done - slot.DoneApplied) > 0.0002f)
            {
                var drawn = slot.Draw >= 1f;
                _block.SetFloat(FillId, drawn ? FullFill : UiFeel.EaseInOutCubic(slot.Draw));
                _block.SetFloat(DoneId, done);
                _block.SetFloat(FlowId, _moves && slot.Timed && !slot.Arrived ? 1f : 0f);
                slot.Renderer.SetPropertyBlock(_block);
                slot.FillApplied = drawn;
                slot.DoneApplied = done;
            }

            var vehicle = slot.Vehicle;
            var t = vehicle.transform;
            t.localPosition = new Vector3(position.x, position.y, 0f);
            var ortho = _camera != null && _camera.orthographic ? _camera.orthographicSize : 12f;
            if (slot.Truck)
            {
                PoseTruck(slot, TruckPoints / MapTruckSheet.Length * _pointScale * PixelUnits(ortho, _screenHeight));
                return;
            }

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
        /// Puts, turns, sizes and lights a road truck on its way along the road (<see cref="MapTruckTrack"/>): the cab looks to
        /// where its front axle will be, the trailer to where its wheels still are, so it bends through a corner as a real one
        /// does. Each half is the nearest drawn heading, turned the last degrees by itself, so it comes round evenly. The half
        /// nearer to the eye covers the other. <paramref name="metre"/> is a metre of truck in map units. No allocation.
        /// </summary>
        void PoseTruck(Slot slot, float metre)
        {
            var total = slot.Count > 1 ? slot.Cumulative[slot.Count - 1] : 0f;
            var at = Mathf.Clamp01(slot.Share) * total;
            if (slot.Draw < 1f)
                at = Mathf.Min(at, UiFeel.EaseInOutCubic(slot.Draw) * total);
            var even = TrackMetres * metre;
            slot.Base = slot.Track.At(at, even);
            var front = slot.Track.At(at + MapTruckSheet.CabReach * metre, even) - slot.Base;
            var back = slot.Base - slot.Track.At(at - MapTruckSheet.TrailerReach * metre, even);
            if (back.sqrMagnitude > 1e-12f)
                slot.Direction = back.normalized;
            var bend = Vector2.SignedAngle(back, front);
            if (Mathf.Abs(bend) > MaxBendDegrees)
                front = Turned(back, Mathf.Sign(bend) * MaxBendDegrees);
            var cab = MapTruckSheet.Heading(front, slot.CabHeading);
            var trailer = MapTruckSheet.Heading(back, slot.TrailerHeading);
            if (cab != slot.CabHeading)
            {
                slot.CabHeading = cab;
                slot.Vehicle.sprite = MapTruckSheet.Cab(cab);
            }

            if (trailer != slot.TrailerHeading)
            {
                slot.TrailerHeading = trailer;
                slot.Trailer.sprite = MapTruckSheet.Trailer(trailer, slot.Cold);
            }

            slot.Vehicle.transform.localRotation = Quaternion.Euler(0f, 0f, MapTruckSheet.Rest(front, cab));
            slot.Trailer.transform.localRotation = Quaternion.Euler(0f, 0f, MapTruckSheet.Rest(back, trailer));
            slot.Beam.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(front.y, front.x) * Mathf.Rad2Deg - 90f);
            var size = new Vector3(metre, metre, 1f);
            var cabNear = front.y <= 0f;
            slot.Vehicle.transform.localScale = size;
            slot.Vehicle.transform.localPosition = new Vector3(slot.Base.x, slot.Base.y, slot.Depth + (cabNear ? -0.002f : 0f));
            slot.Trailer.transform.localScale = size;
            slot.Trailer.transform.localPosition = new Vector3(slot.Base.x, slot.Base.y, slot.Depth + (cabNear ? 0f : -0.002f));
            var ahead = front.sqrMagnitude > 1e-12f ? front.normalized : Vector2.right;
            var lamps = slot.Base + ahead * (metre * 3.1f);
            slot.Beam.transform.localScale = size;
            slot.Beam.transform.localPosition = new Vector3(lamps.x, lamps.y, slot.Depth);
            var alpha = slot.Alpha * slot.Fade;
            var tint = new Color(1f, 1f, 1f, alpha);
            slot.Vehicle.color = tint;
            slot.Trailer.color = tint;
            slot.Beam.color = slot.Arrived ? Color.clear : new Color(1f, 0.87f, 0.62f, 0.62f * alpha);
        }

        static Vector2 Turned(Vector2 direction, float degrees)
        {
            var a = degrees * Mathf.Deg2Rad;
            var c = Mathf.Cos(a);
            var s = Mathf.Sin(a);
            return new Vector2(direction.x * c - direction.y * s, direction.x * s + direction.y * c);
        }

        /// <summary>
        /// Puts the trucks on screen for this camera pose (play mode every frame after <see cref="Tick"/>; tests drive
        /// it): one size in screen points at every zoom, always on its road (owner, 25 Dec: a truck beside its road looks
        /// lost). While a truck passes under a city name in <paramref name="labels"/> it goes quiet, so the name still
        /// reads. No allocation.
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
            var metre = TruckPoints / MapTruckSheet.Length * _pointScale;
            var gap = LabelGapPoints * _pointScale;
            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (!slot.Used)
                    continue;
                if (slot.Truck)
                    PoseTruck(slot, metre * units);
                var screen = MapMarkerLod.ToScreen(slot.Base, cameraCenter, units, width, height);
                if (slot.Truck)
                {
                    slot.Yielded = TruckUnder(screen, slot.Direction, metre, labels, labelCount);
                    continue;
                }

                var scale = world / slot.SpriteHeight;
                slot.Vehicle.transform.localScale = new Vector3(scale, scale, 1f);
                slot.Yielded = Covers(screen, new Vector2(pixels * 0.5f + gap, pixels * 0.5f + gap), labels, labelCount);
            }
        }

        /// <summary>
        /// The middle of one stretch of a road truck, pixels from its place on the road (<see cref="TruckParts"/> of them, nose
        /// to tail), for a truck that lies along <paramref name="direction"/> with <paramref name="metre"/> pixels to the
        /// metre; each reaches <see cref="TruckPartHalf"/> metres round it. Pure maths.
        /// </summary>
        internal static Vector2 TruckPart(Vector2 direction, float metre, int part)
        {
            var d = direction.sqrMagnitude > 1e-8f ? direction.normalized : Vector2.right;
            var ahead = -MapTruckSheet.Coupling - TruckPartHalf.x - part * (MapTruckSheet.Length - TruckPartHalf.x * 2f) / (TruckParts - 1);
            return (d * ahead + new Vector2(0f, TruckTall)) * metre;
        }

        static bool TruckUnder(Vector2 screen, Vector2 direction, float metre, Rect[] labels, int labelCount)
        {
            for (var part = 0; part < TruckParts; part++)
            {
                if (Covers(screen + TruckPart(direction, metre, part), TruckPartHalf * metre, labels, labelCount))
                    return true;
            }

            return false;
        }

        static float PixelUnits(float orthographicSize, float height)
        {
            return MapMarkerLod.UnitsPerPixel(orthographicSize, height);
        }

        static bool Covers(Vector2 centre, Vector2 half, Rect[] labels, int labelCount)
        {
            var count = labels != null ? Mathf.Min(labelCount, labels.Length) : 0;
            for (var i = 0; i < count; i++)
            {
                var r = labels[i];
                if (centre.x + half.x > r.xMin && centre.x - half.x < r.xMax && centre.y + half.y > r.yMin && centre.y - half.y < r.yMax)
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
            slot.Trailer.gameObject.SetActive(false);
            slot.Beam.gameObject.SetActive(false);
        }

        void Build()
        {
            if (_built)
                return;

            _built = true;
            MapSceneOwned.ClearChildren(transform, "Route", "Vehicle");
            MapSceneOwned.ClearChildren(transform, "Trailer", "Beam");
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
                material.SetFloat(CasingId, CasingPixels);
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
                slot.Trailer = Part("Trailer" + i, VehicleOrder);
                slot.Beam = Part("Beam" + i, VehicleOrder - 1);
                slot.Beam.sprite = MapTruckSheet.Beam();
                slot.Depth = -0.01f * i;
                slot.Line.SetActive(false);
                vehicle.SetActive(false);
                _slots[i] = slot;
            }
        }

        SpriteRenderer Part(string name, int order)
        {
            var part = new GameObject(name, typeof(SpriteRenderer));
            part.hideFlags = HideFlags.DontSave;
            part.transform.SetParent(transform, false);
            part.SetActive(false);
            var renderer = part.GetComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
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
