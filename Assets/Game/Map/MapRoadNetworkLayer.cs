using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Map
{
    /// <summary>
    /// The İ2 road corridors under the city markers (ROAD_NETWORK_CONTRACT): every edge of
    /// <see cref="MapRoadNetwork"/> as a thin, quiet line — motorways a little brighter and wider than state roads.
    /// <para>
    /// Built once: two meshes (one per road class) made of separate strips with the route shader, which keeps a
    /// constant pixel width at every zoom. A frame only compares the camera's size with the country-scale limit and
    /// turns the two renderers on or off, so it allocates nothing. The lines show at country scale and closer
    /// (where city names show), not at world framing.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoadNetworkLayer : MonoBehaviour
    {
        public const string ObjectName = "MapRoadNetwork";

        /// <summary>State roads below the Türkiye coastline (12); motorways above it, below route lines (14).</summary>
        public const int StateRoadOrder = 11;
        public const int MotorwayOrder = 13;

        // Visual identity step 6: the whole network is quiet, in the map's own cool tone, so only the player's
        // routes (active deliveries and the selected job's route) are bright.
        public static readonly Color MotorwayColor = new Color(0.56f, 0.68f, 0.78f, 0.30f);
        public static readonly Color StateRoadColor = new Color(0.50f, 0.62f, 0.72f, 0.17f);
        public const float MotorwayPixels = 2.2f;
        public const float StateRoadPixels = 1.4f;

        /// <summary>The lines show while the camera is no wider than this share of the Türkiye framing (as labels).</summary>
        public const float VisibleFrameShare = 1.35f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int WidthId = Shader.PropertyToID("_WidthPixels");
        static readonly int PeriodId = Shader.PropertyToID("_PeriodPixels");
        static readonly int PatternId = Shader.PropertyToID("_Pattern");
        static readonly int FillId = Shader.PropertyToID("_Fill");

        Camera _camera;
        MeshRenderer _motorways;
        MeshRenderer _stateRoads;
        Mesh _motorwayMesh;
        Mesh _stateMesh;
        Material _motorwayMaterial;
        Material _stateMaterial;
        bool _built;
        bool _visible = true;
        float _limit = -1f;
        int _limitWidth;
        int _limitHeight;

        internal Mesh MotorwayMesh => _motorwayMesh;
        internal Mesh StateRoadMesh => _stateMesh;
        internal bool LinesVisible => _visible;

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

        /// <summary>The map scene's road network layer, created once beside the map (play mode).</summary>
        public static MapRoadNetworkLayer AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;

            Camera camera = null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponent<MapRoadNetworkLayer>();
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
            MapSceneOwned.Bind(item, scene);
            return Create(item, camera);
        }

        /// <summary>Builds the layer on <paramref name="item"/> (a root at the world origin) for <paramref name="camera"/>.</summary>
        internal static MapRoadNetworkLayer Create(GameObject item, Camera camera)
        {
            if (item == null)
                return null;
            var layer = item.GetComponent<MapRoadNetworkLayer>();
            if (layer == null)
                layer = item.AddComponent<MapRoadNetworkLayer>();
            layer._camera = camera;
            layer.Build();
            return layer;
        }

        /// <summary>
        /// Writes every corridor of one road class into the lists (cleared first) as separate strips in map world
        /// units. Returns the number of corridors written. Used once per mesh and by the tests.
        /// </summary>
        internal static int BuildStrips(
            bool motorway,
            List<Vector3> vertices,
            List<Vector2> uv0,
            List<Vector2> uv1,
            List<Vector2> uv2,
            List<int> triangles)
        {
            vertices.Clear();
            uv0.Clear();
            uv1.Clear();
            uv2.Clear();
            triangles.Clear();
            var points = new Vector2[64];
            var cumulative = new float[64];
            var written = 0;
            var edges = MapRoadNetwork.Edges;
            for (var e = 0; e < edges.Length; e++)
            {
                var edge = edges[e];
                if (edge.Motorway != motorway || edge.Count < 2)
                    continue;
                if (points.Length < edge.Count)
                {
                    points = new Vector2[edge.Count];
                    cumulative = new float[edge.Count];
                }

                for (var p = 0; p < edge.Count; p++)
                {
                    var lonLat = MapRoadNetwork.EdgePoint(edge, p);
                    points[p] = MapProjection.Project(lonLat.y, lonLat.x);
                }

                MapRouteMesh.Measure(points, cumulative, edge.Count);
                MapRouteMesh.Append(points, cumulative, edge.Count, 0f, vertices, uv0, uv1, uv2, triangles);
                written++;
            }

            return written;
        }

        /// <summary>True when lines show for a camera of <paramref name="orthographicSize"/> (the label rule).</summary>
        public static bool ShowsAt(float orthographicSize, float turkeyFrame)
        {
            return orthographicSize <= turkeyFrame * VisibleFrameShare;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || _camera == null)
                return;
            Apply(_camera.orthographicSize, Screen.width, Screen.height, _camera.aspect);
        }

        /// <summary>Turns the lines on or off for the camera (tests drive it directly). No allocation.</summary>
        internal void Apply(float orthographicSize, int width, int height, float aspect)
        {
            if (!_built)
                return;
            if (_limit < 0f || width != _limitWidth || height != _limitHeight)
            {
                _limitWidth = width;
                _limitHeight = height;
                var fit = aspect < 0.05f ? (height < 1 ? 1f : width / (float)height) : aspect;
                MapFrames.Turkey(out var min, out var max);
                MapViewMath.Fit(min, max, fit, MapFrames.TurkeyFocusPadding, out _, out var frame);
                _limit = frame;
            }

            var visible = ShowsAt(orthographicSize, _limit);
            if (visible == _visible)
                return;
            _visible = visible;
            _motorways.enabled = visible;
            _stateRoads.enabled = visible;
        }

        void OnDestroy()
        {
            Discard(_motorwayMaterial);
            Discard(_stateMaterial);
            Discard(_motorwayMesh);
            Discard(_stateMesh);
        }

        void Build()
        {
            if (_built)
                return;
            _built = true;

            var vertices = new List<Vector3>(4096);
            var uv0 = new List<Vector2>(4096);
            var uv1 = new List<Vector2>(4096);
            var uv2 = new List<Vector2>(4096);
            var triangles = new List<int>(12288);
            var template = Resources.Load<Material>(MapRouteLayer.MaterialResource);

            BuildStrips(false, vertices, uv0, uv1, uv2, triangles);
            _stateMesh = NewMesh("StateRoads");
            MapRouteMesh.Apply(_stateMesh, 0f, vertices, uv0, uv1, uv2, triangles);
            _stateMaterial = NewMaterial(template, "MapStateRoads", StateRoadColor, StateRoadPixels);
            _stateRoads = NewRenderer("StateRoads", _stateMesh, _stateMaterial, StateRoadOrder);

            BuildStrips(true, vertices, uv0, uv1, uv2, triangles);
            _motorwayMesh = NewMesh("Motorways");
            MapRouteMesh.Apply(_motorwayMesh, 0f, vertices, uv0, uv1, uv2, triangles);
            _motorwayMaterial = NewMaterial(template, "MapMotorways", MotorwayColor, MotorwayPixels);
            _motorways = NewRenderer("Motorways", _motorwayMesh, _motorwayMaterial, MotorwayOrder);
        }

        static Mesh NewMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.hideFlags = HideFlags.DontSave;
            return mesh;
        }

        static Material NewMaterial(Material template, string name, Color color, float widthPixels)
        {
            var material = template != null ? new Material(template) : new Material(Shader.Find(MapRouteLayer.ShaderName));
            material.name = name;
            material.hideFlags = HideFlags.DontSave;
            material.SetColor(ColorId, color);
            material.SetFloat(WidthId, widthPixels);
            material.SetFloat(PeriodId, 0f);
            material.SetFloat(PatternId, (float)MapRoutePattern.Solid);
            material.SetFloat(FillId, MapRouteLayer.FullFill);
            return material;
        }

        MeshRenderer NewRenderer(string name, Mesh mesh, Material material, int order)
        {
            var line = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            line.hideFlags = HideFlags.DontSave;
            line.transform.SetParent(transform, false);
            line.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = line.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = order;
            renderer.sharedMaterial = material;
            return renderer;
        }

        static void Discard(Object target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }
    }
}
