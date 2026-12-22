using LogistiCore.Facility;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Map
{
    /// <summary>
    /// What the job card asks the map to preview: up to <see cref="MapRoutePreview.MaxOptions"/> route options of
    /// the selected job (or a running delivery's route and its reroute options) and which one is picked. The card
    /// writes it on change; the layer reads it when <see cref="Version"/> moves. Presentation only.
    /// </summary>
    public static class MapRoutePreview
    {
        public const int MaxOptions = 3;

        static readonly MapRouteRef[] Routes = new MapRouteRef[MaxOptions];
        static readonly Color[] Colors = new Color[MaxOptions];
        static string _key = "";
        static int _count;
        static int _picked = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Clear();
            Version = 0;
        }

        /// <summary>Moves on every change; the layer rebuilds its meshes only then.</summary>
        public static int Version { get; private set; }

        public static string Key => _key;
        public static int Count => _count;
        public static int Picked => _picked;

        public static MapRouteRef Route(int index) => index >= 0 && index < _count ? Routes[index] : default;
        public static Color ColorOf(int index) => index >= 0 && index < _count ? Colors[index] : Color.clear;

        /// <summary>
        /// Shows <paramref name="options"/> (first <see cref="MaxOptions"/>) for <paramref name="key"/> with
        /// <paramref name="picked"/> highlighted (−1: none yet). Same key, same options and same pick change nothing.
        /// </summary>
        public static void Show(string key, MapRouteOption[] options, int picked)
        {
            key = key ?? "";
            var count = options == null ? 0 : Mathf.Min(options.Length, MaxOptions);
            if (key == _key && count == _count && picked == _picked && Same(options, count))
                return;
            _key = key;
            _count = count;
            _picked = picked >= 0 && picked < count ? picked : -1;
            for (var i = 0; i < MaxOptions; i++)
            {
                Routes[i] = i < count ? options[i].Route : default;
                Colors[i] = i < count ? MapDispatchCopy.RouteColor(i == _picked) : Color.clear;
            }

            Version++;
        }

        public static void Clear()
        {
            if (_count == 0 && _key.Length == 0)
                return;
            _key = "";
            _count = 0;
            _picked = -1;
            for (var i = 0; i < MaxOptions; i++)
                Routes[i] = default;
            Version++;
        }

        static bool Same(MapRouteOption[] options, int count)
        {
            for (var i = 0; i < count; i++)
            {
                if (!ReferenceEquals(Routes[i].EdgeIds, options[i].Route.EdgeIds))
                    return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Draws the card's route options on the map (İ4): the picked option orange with the day-13 progressive line
    /// (thicker, drawn in over <see cref="MapRouteLayer.DrawSeconds"/>; at once on Effects Low), the others grey, thin
    /// and dimmer. Meshes are filled only when <see cref="MapRoutePreview.Version"/> moves; a frame only
    /// advances one shader fill, so it allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoutePreviewLayer : MonoBehaviour
    {
        public const string ObjectName = "MapRoutePreview";

        /// <summary>Above the delivery lines (14), below city markers (18).</summary>
        public const int OtherOrder = 15;
        public const int PickedOrder = 16;
        public const float PickedWidthPixels = 6f;
        public const float OtherWidthPixels = 3f;
        public const float OtherAlpha = 0.55f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int WidthId = Shader.PropertyToID("_WidthPixels");
        static readonly int PatternId = Shader.PropertyToID("_Pattern");
        static readonly int FillId = Shader.PropertyToID("_Fill");

        readonly GameObject[] _lines = new GameObject[MapRoutePreview.MaxOptions];
        readonly Mesh[] _meshes = new Mesh[MapRoutePreview.MaxOptions];
        readonly MeshRenderer[] _renderers = new MeshRenderer[MapRoutePreview.MaxOptions];
        readonly Material[] _materials = new Material[MapRoutePreview.MaxOptions];
        readonly Vector2[] _points = new Vector2[MapRouteMesh.MaxPoints];
        readonly float[] _cumulative = new float[MapRouteMesh.MaxPoints];
        readonly System.Collections.Generic.List<Vector3> _vertices = new System.Collections.Generic.List<Vector3>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv0 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv1 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<Vector2> _uv2 = new System.Collections.Generic.List<Vector2>(MapRouteMesh.MaxPoints * 2);
        readonly System.Collections.Generic.List<int> _triangles = new System.Collections.Generic.List<int>(MapRouteMesh.MaxPoints * 6);
        readonly bool[] _shown = new bool[MapRoutePreview.MaxOptions];
        // A script reload keeps private fields but not readonly arrays or static events (Unity's hot-reload
        // serialization): these flags must start over with them, or Build would skip refilling the arrays.
        [System.NonSerialized] bool _built;
        int _version = -1;
        float _draw = 1f;
        bool _draws = true;
        float _qualityPoll;
        FacilityEffectsSettings _effects;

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

        internal int ShownCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _shown.Length; i++)
                {
                    if (_shown[i])
                        count++;
                }

                return count;
            }
        }

        internal bool Shown(int index) => index >= 0 && index < _shown.Length && _shown[index];
        internal Material SlotMaterial(int index) => index >= 0 && index < _materials.Length ? _materials[index] : null;
        internal int SlotOrder(int index) => index >= 0 && index < _renderers.Length && _renderers[index] != null ? _renderers[index].sortingOrder : 0;
        internal float PickedFill => _draw;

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

        public static MapRoutePreviewLayer AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponent<MapRoutePreviewLayer>();
                if (existing != null)
                    return existing;
            }

            var item = new GameObject(ObjectName);
            item.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(item, scene);
            MapSceneOwned.Bind(item, scene);
            return Create(item);
        }

        internal static MapRoutePreviewLayer Create(GameObject item)
        {
            if (item == null)
                return null;
            var layer = item.GetComponent<MapRoutePreviewLayer>();
            if (layer == null)
                layer = item.AddComponent<MapRoutePreviewLayer>();
            layer.Build();
            return layer;
        }

        void OnDestroy()
        {
            for (var i = 0; i < _materials.Length; i++)
            {
                if (_materials[i] != null)
                    Discard(_materials[i]);
                if (_meshes[i] != null)
                    Discard(_meshes[i]);
            }
        }

        void Update()
        {
            if (!Application.isPlaying || MapSceneOwned.Orphaned(this))
                return;
            var dt = Time.unscaledDeltaTime;
            _qualityPoll += dt;
            if (_qualityPoll >= MapRouteLayer.QualityPollSeconds)
            {
                _qualityPoll = 0f;
                ReadQuality();
            }

            Tick(dt);
        }

        void ReadQuality()
        {
            _draws = UiFeel.RouteDraw(UiFeel.Read(ref _effects));
        }

        /// <summary>Syncs with the preview request and advances the picked line's draw-in (tests drive it). No allocation.</summary>
        internal void Tick(float seconds)
        {
            Build();
            if (_version != MapRoutePreview.Version)
                Sync();
            var picked = MapRoutePreview.Picked;
            if (picked < 0 || !_shown[picked] || _draw >= 1f)
                return;
            _draw = _draws ? Mathf.Min(1f, _draw + Mathf.Max(0f, seconds) / MapRouteLayer.DrawSeconds) : 1f;
            _materials[picked].SetFloat(FillId, _draw >= 1f ? MapRouteLayer.FullFill : UiFeel.EaseInOutCubic(_draw));
        }

        void Sync()
        {
            _version = MapRoutePreview.Version;
            var picked = MapRoutePreview.Picked;
            for (var i = 0; i < MapRoutePreview.MaxOptions; i++)
            {
                var show = false;
                if (i < MapRoutePreview.Count)
                {
                    var route = MapRoutePreview.Route(i);
                    var count = route.HasEdges ? MapRoadNetwork.AssembleWorldRoute(route.NodeIds, route.EdgeIds, _points) : 0;
                    if (count >= 2 && MapRouteMesh.Measure(_points, _cumulative, count) > 1e-3f)
                    {
                        MapRouteMesh.Fill(_meshes[i], _points, _cumulative, count, 0f, _vertices, _uv0, _uv1, _uv2, _triangles);
                        var isPicked = i == picked;
                        var color = MapRoutePreview.ColorOf(i);
                        if (!isPicked)
                            color.a *= OtherAlpha;
                        _materials[i].SetColor(ColorId, color);
                        _materials[i].SetFloat(WidthId, isPicked ? PickedWidthPixels : OtherWidthPixels);
                        _materials[i].SetFloat(FillId, isPicked && _draws ? 0f : MapRouteLayer.FullFill);
                        _renderers[i].sortingOrder = isPicked ? PickedOrder : OtherOrder;
                        show = true;
                    }
                }

                _shown[i] = show;
                _lines[i].SetActive(show);
            }

            _draw = picked >= 0 && _shown[picked] && _draws ? 0f : 1f;
        }

        void Build()
        {
            if (_built)
                return;
            _built = true;
            MapSceneOwned.ClearChildren(transform, "Option");
            var template = Resources.Load<Material>(MapRouteLayer.MaterialResource);
            var road = MapTransportStyles.Get(MapTransportMode.Road);
            for (var i = 0; i < MapRoutePreview.MaxOptions; i++)
            {
                Material material;
                if (template != null)
                    material = new Material(template);
                else
                {
                    var shader = Shader.Find(MapRouteLayer.ShaderName);
                    material = shader != null ? new Material(shader) : null;
                }

                if (material != null)
                {
                    material.name = "MapRoutePreview" + i;
                    material.hideFlags = HideFlags.DontSave;
                    material.SetFloat(PatternId, (float)road.Pattern);
                    material.SetFloat(FillId, MapRouteLayer.FullFill);
                }

                _materials[i] = material;
                var line = new GameObject("Option" + i, typeof(MeshFilter), typeof(MeshRenderer));
                line.hideFlags = HideFlags.DontSave;
                line.transform.SetParent(transform, false);
                _meshes[i] = new Mesh { name = "Option" + i, hideFlags = HideFlags.DontSave };
                _meshes[i].MarkDynamic();
                line.GetComponent<MeshFilter>().sharedMesh = _meshes[i];
                _renderers[i] = line.GetComponent<MeshRenderer>();
                _renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _renderers[i].receiveShadows = false;
                _renderers[i].sortingOrder = OtherOrder;
                _renderers[i].sharedMaterial = material;
                line.SetActive(false);
                _lines[i] = line;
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
