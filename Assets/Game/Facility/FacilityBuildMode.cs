using System.Collections.Generic;
using LogistiCore.Backend;
using UnityEngine;
using UnityEngine.Rendering;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The facility scene's build mode: owns a <see cref="FacilityBuildController"/> (the API a UI panel drives),
    /// draws the 12 × 12 plot grid and the selected type's zones while building, moves the ghost under taps and
    /// drags, and shows placed structures (scaffold while under construction, the placeholder model once complete).
    /// <list type="bullet">
    /// <item>Plot cells map to the world through <see cref="FacilityPlotLayout"/> (documented there).</item>
    /// <item>A press that starts on the ghost drags it; any other press pans the camera (<see cref="FacilityGestures.DragTarget"/>).
    /// A tap on the plot moves the ghost there.</item>
    /// <item>The ghost is green when the read geometry says it fits and red otherwise; this is a preview only.</item>
    /// <item>Remaining construction time and progress come from the controller; world-space labels are the UI's,
    /// placed with <see cref="TryGetStructureLabelAnchor"/>.</item>
    /// </list>
    /// The live backend reads only the approved local emulator; commands stay on LIVE_HOLD until live commands open.
    /// Per-frame work (countdown, ghost drag, completion swap) does not allocate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityBuildMode : MonoBehaviour
    {
        public const string ObjectName = "BuildMode";
        const float GrabMarginCells = 0.5f;
        const float PlotLineWidth = 0.08f;
        const float PlotLineLift = 0.04f;
        const float ZoneLift = 0.03f;
        const float ZoneInset = 0.1f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color ValidColor = new Color(0.25f, 0.85f, 0.35f, 0.55f);
        static readonly Color InvalidColor = new Color(0.92f, 0.22f, 0.2f, 0.55f);

        [SerializeField] FacilityGestures gestures;
        [SerializeField] Camera viewCamera;
        [SerializeField] Vector3 plotOrigin = new Vector3(8f, 0f, 12f);
        [SerializeField] float cellSize = FacilityPlotLayout.DefaultCellSize;
        [SerializeField] bool readOnStart = true;
        [SerializeField] FacilityBuildMaterials materials = new FacilityBuildMaterials();

        FacilityBuildController _controller;
        FacilityPlotLayout _layout;
        bool _layoutReady;

        Transform _overlayRoot;
        GameObject _gridObject;
        Mesh _gridMesh;
        int _gridWidth;
        int _gridHeight;
        GameObject _zoneObject;
        Mesh _zoneMesh;
        string _zoneShownFor = "";
        ClientFacilityState _zoneShownState;

        Transform _ghostRoot;
        Renderer[] _ghostRenderers;
        MaterialPropertyBlock _ghostBlock;
        string _ghostSizedFor = "";
        bool _ghostColorValid;
        bool _ghostColorSet;

        Transform _structuresRoot;
        readonly Dictionary<string, StructureEntry> _structures = new Dictionary<string, StructureEntry>();
        readonly List<string> _removals = new List<string>();
        ClientFacilityState _structuresFor;

        Vector2 _grabOffset;

        sealed class StructureEntry
        {
            public GameObject Root;
            public GameObject Scaffold;
            public GameObject Model;
            public bool ShowsCompleted;
            public ClientFacilityStructure Data;
        }

        /// <summary>The build API for UI panels. Created on first use.</summary>
        public FacilityBuildController Controller
        {
            get
            {
                if (_controller == null)
                    _controller = new FacilityBuildController(new FacilityLiveBuildBackend());
                return _controller;
            }
        }

        public FacilityPlotLayout Layout
        {
            get
            {
                if (!_layoutReady)
                {
                    _layout = new FacilityPlotLayout(plotOrigin, cellSize);
                    _layoutReady = true;
                }

                return _layout;
            }
        }

        public FacilityGestures Gestures => gestures;

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            var controller = Controller;
            controller.StateChanged += OnStateChanged;
            controller.GhostChanged += OnGhostChanged;
            controller.ModeChanged += OnModeChanged;
            if (gestures != null)
            {
                gestures.DragTarget = new DragAdapter(this);
                gestures.Tapped += OnTapped;
            }

            EnsureObjects();
            OnModeChanged();
            OnStateChanged();
        }

        void OnDisable()
        {
            if (_controller != null)
            {
                _controller.StateChanged -= OnStateChanged;
                _controller.GhostChanged -= OnGhostChanged;
                _controller.ModeChanged -= OnModeChanged;
            }

            if (gestures != null)
            {
                if (gestures.DragTarget is DragAdapter adapter && adapter.Owner == this)
                    gestures.DragTarget = null;
                gestures.Tapped -= OnTapped;
            }
        }

        void Start()
        {
            if (Application.isPlaying && readOnStart)
                Controller.Refresh();
        }

        void Update()
        {
            if (_controller == null)
                return;
            _controller.Tick(Time.unscaledDeltaTime);
            SyncCompletion();
        }

        void OnDestroy()
        {
            ReleaseMesh(ref _gridMesh);
            ReleaseMesh(ref _zoneMesh);
        }

        /// <summary>The continuous plot point under a screen position (see <see cref="FacilityPlotLayout.WorldToPlot"/>).</summary>
        public bool TryScreenToPlot(Vector2 screen, out Vector2 plotPoint)
        {
            plotPoint = default;
            var cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam == null)
                return false;
            var ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            var ground = new Plane(Vector3.up, new Vector3(0f, Layout.Origin.y, 0f));
            if (!ground.Raycast(ray, out var enter))
                return false;
            plotPoint = Layout.WorldToPlot(ray.GetPoint(enter));
            return true;
        }

        /// <summary>World point above a placed structure where a progress label or claim button can sit.</summary>
        public bool TryGetStructureLabelAnchor(string structureId, out Vector3 world)
        {
            world = default;
            if (_controller == null || !_controller.State.TryGetStructure(structureId, out var structure))
                return false;
            world = Layout.RectCenter(structure.Rect) + Vector3.up * FacilityStructureModels.LabelHeight(structure.StructureType);
            return true;
        }

        /// <summary>World center of the ghost's footprint on the ground.</summary>
        public bool TryGetGhostWorldCenter(out Vector3 world)
        {
            world = default;
            if (_controller == null || !_controller.HasGhost)
                return false;
            world = Layout.RectCenter(_controller.GhostRect);
            return true;
        }

        // ----- Input -----

        bool BeginDrag(Vector2 screen)
        {
            var controller = _controller;
            if (controller == null || !controller.IsBuildMode || !controller.HasGhost || controller.IsBusy)
                return false;
            if (!TryScreenToPlot(screen, out var point) || !controller.GhostContains(point, GrabMarginCells))
                return false;
            var rect = controller.GhostRect;
            _grabOffset = new Vector2(rect.X + rect.W * 0.5f - point.x, rect.Y + rect.H * 0.5f - point.y);
            return true;
        }

        void Drag(Vector2 screen)
        {
            if (_controller == null || !TryScreenToPlot(screen, out var point))
                return;
            _controller.MoveGhostCenterTo(point + _grabOffset);
        }

        void OnTapped(Vector2 screen)
        {
            var controller = _controller;
            if (controller == null || !controller.IsBuildMode || !controller.HasGhost || controller.IsBusy)
                return;
            if (!TryScreenToPlot(screen, out var point))
                return;
            var state = controller.State;
            if (point.x < 0f || point.y < 0f || point.x >= state.GridWidth || point.y >= state.GridHeight)
                return;
            controller.MoveGhostCenterTo(point);
        }

        sealed class DragAdapter : IFacilityDragTarget
        {
            public DragAdapter(FacilityBuildMode owner)
            {
                Owner = owner;
            }

            public FacilityBuildMode Owner { get; }

            public bool BeginDrag(Vector2 screen)
            {
                return Owner != null && Owner.BeginDrag(screen);
            }

            public void Drag(Vector2 screen)
            {
                if (Owner != null)
                    Owner.Drag(screen);
            }

            public void EndDrag(Vector2 screen)
            {
            }
        }

        // ----- Views -----

        void EnsureObjects()
        {
            if (_overlayRoot != null)
                return;

            _overlayRoot = new GameObject("BuildOverlay").transform;
            _overlayRoot.SetParent(transform, false);
            // The overlay meshes are in world space.
            _overlayRoot.position = Vector3.zero;
            _overlayRoot.rotation = Quaternion.identity;
            _overlayRoot.localScale = Vector3.one;

            _gridObject = MeshObject("PlotGrid", _overlayRoot, materials.PlotLine, out _gridMesh);
            _zoneObject = MeshObject("Zones", _overlayRoot, materials.Zone, out _zoneMesh);

            _ghostRoot = new GameObject("Ghost").transform;
            _ghostRoot.SetParent(transform, false);
            _ghostRenderers = FacilityStructureModels.BuildGhost(_ghostRoot, materials.Ghost);
            _ghostBlock = new MaterialPropertyBlock();
            _ghostRoot.gameObject.SetActive(false);

            _structuresRoot = new GameObject("Structures").transform;
            _structuresRoot.SetParent(transform, false);
            _structuresRoot.position = Vector3.zero;
            _structuresRoot.rotation = Quaternion.identity;
        }

        static GameObject MeshObject(string name, Transform parent, Material material, out Mesh mesh)
        {
            var target = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            target.transform.SetParent(parent, false);
            mesh = new Mesh { name = name };
            mesh.hideFlags = HideFlags.DontSave;
            target.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.GetComponent<MeshRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            target.SetActive(false);
            return target;
        }

        void OnModeChanged()
        {
            if (_overlayRoot == null || _controller == null)
                return;
            var building = _controller.IsBuildMode;
            _gridObject.SetActive(building);
            if (building)
                RefreshGrid();
            RefreshZones();
            RefreshGhost();
        }

        void OnStateChanged()
        {
            if (_overlayRoot == null || _controller == null)
                return;
            if (_controller.IsBuildMode)
                RefreshGrid();
            RefreshZones();
            SyncStructures();
        }

        void OnGhostChanged()
        {
            if (_overlayRoot == null)
                return;
            RefreshZones();
            RefreshGhost();
        }

        void RefreshGrid()
        {
            var state = _controller.State;
            var width = state.FacilityReady ? state.GridWidth : FacilityPlotLayout.DefaultPlotSide;
            var height = state.FacilityReady ? state.GridHeight : FacilityPlotLayout.DefaultPlotSide;
            if (width == _gridWidth && height == _gridHeight)
                return;
            _gridWidth = width;
            _gridHeight = height;
            FacilityPlotMeshes.FillGridLines(_gridMesh, Layout, width, height, PlotLineWidth, PlotLineLift);
        }

        void RefreshZones()
        {
            ClientFacilityNextBuild build = default;
            if (!_controller.IsBuildMode || !_controller.TryGetSelectedBuild(out build))
            {
                _zoneObject.SetActive(false);
                _zoneShownFor = "";
                _zoneShownState = null;
                return;
            }

            var state = _controller.State;
            if (_zoneShownFor != build.Zone || !ReferenceEquals(_zoneShownState, state))
            {
                _zoneShownFor = build.Zone;
                _zoneShownState = state;
                FacilityPlotMeshes.FillRects(_zoneMesh, Layout, state.ZonesFor(build.Zone), ZoneInset, ZoneLift);
            }

            _zoneObject.SetActive(true);
        }

        void RefreshGhost()
        {
            var controller = _controller;
            if (controller == null || !controller.IsBuildMode || !controller.HasGhost
                || !controller.TryGetSelectedBuild(out var build))
            {
                _ghostRoot.gameObject.SetActive(false);
                return;
            }

            if (_ghostSizedFor != build.StructureType)
            {
                _ghostSizedFor = build.StructureType;
                FacilityStructureModels.SizeGhost(_ghostRoot, Layout.CellSize, build.W, build.H);
            }

            _ghostRoot.position = Layout.RectCenter(controller.GhostRect);
            _ghostRoot.rotation = FacilityPlotLayout.StructureRotation(controller.Rotation);

            var valid = controller.GhostValid;
            if (!_ghostColorSet || valid != _ghostColorValid)
            {
                _ghostColorSet = true;
                _ghostColorValid = valid;
                _ghostBlock.SetColor(BaseColorId, valid ? ValidColor : InvalidColor);
                for (var i = 0; i < _ghostRenderers.Length; i++)
                {
                    if (_ghostRenderers[i] != null)
                        _ghostRenderers[i].SetPropertyBlock(_ghostBlock);
                }
            }

            _ghostRoot.gameObject.SetActive(true);
        }

        void SyncStructures()
        {
            var state = _controller.State;
            if (ReferenceEquals(_structuresFor, state))
                return;
            _structuresFor = state;

            var rows = state.Structures;
            _removals.Clear();
            foreach (var pair in _structures)
            {
                var keep = false;
                for (var i = 0; i < rows.Length; i++)
                {
                    if (rows[i].StructureId == pair.Key && SameGeometry(rows[i], pair.Value.Data))
                    {
                        keep = true;
                        break;
                    }
                }

                if (!keep)
                    _removals.Add(pair.Key);
            }

            for (var i = 0; i < _removals.Count; i++)
            {
                var entry = _structures[_removals[i]];
                if (entry.Root != null)
                    Destroy(entry.Root);
                _structures.Remove(_removals[i]);
            }

            for (var i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (_structures.TryGetValue(row.StructureId, out var existing))
                {
                    existing.Data = row;
                    continue;
                }

                _structures.Add(row.StructureId, CreateEntry(row));
            }

            SyncCompletion();
        }

        static bool SameGeometry(ClientFacilityStructure a, ClientFacilityStructure b)
        {
            return a.StructureType == b.StructureType && a.X == b.X && a.Y == b.Y && a.Rotation == b.Rotation
                && a.W == b.W && a.H == b.H;
        }

        StructureEntry CreateEntry(ClientFacilityStructure row)
        {
            // The rotation-0 footprint: the server reports the rotated one.
            var swapped = ClientFacilityVocabulary.SwapsAxes(row.Rotation);
            var w = swapped ? row.H : row.W;
            var h = swapped ? row.W : row.H;

            var root = new GameObject("Structure_" + row.StructureType + "_" + row.Ordinal).transform;
            root.SetParent(_structuresRoot, false);
            root.position = Layout.RectCenter(row.Rect);
            root.rotation = FacilityPlotLayout.StructureRotation(row.Rotation);

            var scaffold = new GameObject("Scaffold").transform;
            scaffold.SetParent(root, false);
            FacilityStructureModels.BuildScaffold(scaffold, Layout.CellSize, w, h, materials);

            var model = new GameObject("Model").transform;
            model.SetParent(root, false);
            FacilityStructureModels.BuildCompleted(row.StructureType, model, Layout.CellSize, w, h, materials);

            var entry = new StructureEntry
            {
                Root = root.gameObject,
                Scaffold = scaffold.gameObject,
                Model = model.gameObject,
                Data = row
            };
            Show(entry, row.IsCompleted);
            return entry;
        }

        void SyncCompletion()
        {
            if (_controller == null)
                return;
            foreach (var pair in _structures)
            {
                var completed = _controller.IsEffectivelyCompleted(pair.Key);
                if (completed != pair.Value.ShowsCompleted)
                    Show(pair.Value, completed);
            }
        }

        static void Show(StructureEntry entry, bool completed)
        {
            entry.ShowsCompleted = completed;
            if (entry.Scaffold != null)
                entry.Scaffold.SetActive(!completed);
            if (entry.Model != null)
                entry.Model.SetActive(completed);
        }

        static void ReleaseMesh(ref Mesh mesh)
        {
            if (mesh == null)
                return;
            Destroy(mesh);
            mesh = null;
        }

        void OnValidate()
        {
            if (cellSize < 0.1f)
                cellSize = 0.1f;
            _layoutReady = false;
        }
    }
}
