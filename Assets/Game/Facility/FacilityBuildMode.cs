using System.Collections.Generic;
using LogistiCore.Backend;
using UnityEngine;
using UnityEngine.Rendering;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The facility scene's build mode: owns a <see cref="FacilityBuildController"/> (the API a UI panel drives),
    /// draws, while building, a thin soft grid over the cells closed to building (the entry and exit lanes, the dock
    /// apron, the waiting yard) and a thin frame on the selected build's assigned place, shows the ghost there, and shows placed structures (a
    /// construction site until its completion is claimed, the placeholder model after that: an extra ramp's dock with its
    /// building wing, the cold room with its refrigeration unit). The base building and starter ramps are part of the
    /// generated scene.
    /// <list type="bullet">
    /// <item>Plot cells map to the world through <see cref="FacilityPlotLayout"/> (documented there).</item>
    /// <item>The ghost is a see-through model of the selected structure (ramp and wing, or cold room) pinned on the place
    /// the read assigns: the server places every structure, so the ghost neither moves nor turns. It is cyan when the
    /// build can be placed and the warning pink when not.</item>
    /// <item>The active construction's site anchor, progress and time left come from
    /// <see cref="TryGetConstructionSite"/>; world-space labels are the UI's.</item>
    /// </list>
    /// The backend is chosen once: the approved local emulator when a session is ready (commands stay on LIVE_HOLD until
    /// live commands open), else the local <see cref="FacilityDemoBuildBackend"/>.
    /// Per-frame work (countdown, ghost drag, completion swap, appear effect) does not allocate.
    /// <para>
    /// When a structure it already shows as a site becomes built (its completion was claimed, on the server or in the
    /// demo), the swap plays the client-only appear effect (<see cref="FacilityStructureAppear"/>): the scaffold drops
    /// away, the building rises with a slight overshoot, dust and a flash come from the effects
    /// (<see cref="FacilityEffects"/>). A structure that is already built when it is first read appears at once, and on
    /// Low effects quality every swap is instant.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityBuildMode : MonoBehaviour
    {
        public const string ObjectName = "BuildMode";
        const float ClosedLineWidth = 0.05f;
        const float FrameLineWidth = 0.1f;
        const float ZoneLift = 0.03f;

        /// <summary>How long a just-placed site takes to settle on its place.</summary>
        public const float SettleSeconds = 0.3f;
        internal const float SettleMaxStep = 0.05f;
        internal const float SettleLift = 0.45f;
        const float SettleGrow = 0.05f;

        /// <summary>The rising wall is posed again only when the progress moved this much.</summary>
        const float RiseStep = 0.005f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // The interface's two state colours: cyan where the build can go, the soft warning pink where it cannot.
        static readonly Color ValidColor = Tint(LogistiCore.Map.MapHudPalette.Cyan, 0.42f);
        static readonly Color InvalidColor = Tint(LogistiCore.Map.MapHudPalette.Warn, 0.42f);
        static readonly Color ValidFrameColor = Tint(LogistiCore.Map.MapHudPalette.Cyan, 0.95f);
        static readonly Color InvalidFrameColor = Tint(LogistiCore.Map.MapHudPalette.Warn, 0.95f);
        static readonly Color ClosedLineColor = Tint(LogistiCore.Map.MapHudPalette.Warn, 0.4f);

        static Color Tint(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        [SerializeField] FacilityGestures gestures;
        [SerializeField] Camera viewCamera;
        [SerializeField] Vector3 plotOrigin = FacilityPlotLayout.DefaultOrigin;
        [SerializeField] float cellSize = FacilityPlotLayout.DefaultCellSize;
        [SerializeField] bool readOnStart = true;
        [SerializeField] FacilityBuildMaterials materials = new FacilityBuildMaterials();

        [Tooltip("The model slots (wing, ramp door, conveyor, cold room); empty slots build primitives.")]
        [SerializeField] FacilityModelKit modelKit;

        [Tooltip("The facility effects: dust and flash of a finished structure's appear effect (found in the scene when empty).")]
        [SerializeField] FacilityEffects effects;

        /// <summary>The model slots the placed structures are built from (null: primitives).</summary>
        public FacilityModelKit ModelKit => modelKit;

        /// <summary>The effects the appear effect's dust and flash go to.</summary>
        public FacilityEffects Effects => effects;

        FacilityBuildController _controller;
        FacilityPlotLayout _layout;
        bool _layoutReady;

        Transform _overlayRoot;
        GameObject _zoneObject;
        Mesh _zoneMesh;
        MeshRenderer _zoneRenderer;
        MaterialPropertyBlock _zoneBlock;
        bool _zoneColorValid;
        bool _zoneColorSet;
        ClientFacilityRect _zoneShownRect;
        bool _zoneShown;
        GameObject _closedObject;
        Mesh _closedMesh;
        ClientFacilityState _closedShownState;
        readonly ClientFacilityRect[] _oneRect = new ClientFacilityRect[1];

        Transform _ghostRoot;
        Transform _ghostModel;
        Renderer[] _ghostRenderers;
        MaterialPropertyBlock _ghostBlock;
        Material _ghostMaterial;
        string _ghostType = "";
        ClientFacilityRect _ghostTarget;
        bool _ghostColorValid;
        bool _ghostColorSet;

        Transform _structuresRoot;
        readonly Dictionary<string, StructureEntry> _structures = new Dictionary<string, StructureEntry>();
        readonly List<string> _removals = new List<string>();
        readonly FacilitySessionSignal _session = new FacilitySessionSignal();
        ClientFacilityState _structuresFor;
        ClientFacilityState _completionFor;
        int _completionSyncs;
        FacilityStructureAppear _appear;
        IFacilityAppearBursts _bursts;
        bool _burstsLooked;
        bool _settleNext;
        StructureEntry _rising;
        string _risingId = "";
        Transform _settleRoot;
        Vector3 _settleBase;
        float _settleSeconds;

        sealed class StructureEntry
        {
            public GameObject Root;
            public GameObject Site;
            public GameObject Model;
            public Transform Rise;
            public float RiseShown = -1f;
            public bool ShowsCompleted;
            public ClientFacilityStructure Data;
        }

        /// <summary>The build API for UI panels. Created on first use.</summary>
        public FacilityBuildController Controller
        {
            get
            {
                if (_controller == null)
                    _controller = new FacilityBuildController(new FacilitySessionBuildBackend()) { Layout = Layout };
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
            controller.CommandFinished += OnCommandFinished;
            _session.Attach();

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
                _controller.CommandFinished -= OnCommandFinished;
            }

            _session.Detach();
            // A structure caught mid-rise is left built, not half grown; a settling site is left on its place.
            _appear?.FinishAll();
            FinishSettle();
        }

        void Start()
        {
            if (Application.isPlaying && readOnStart)
                Controller.Refresh();
        }

        void Update()
        {
            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// One frame: follows a sign-in change, steps the controller's countdown and, only when a new facility read
        /// arrived, shows each structure as built or as a site. Completion comes from the read alone, so a frame with
        /// the same read does no per-structure work. Does not allocate.
        /// </summary>
        internal void Tick(float deltaSeconds)
        {
            if (_controller == null)
                return;
            // Signed in or out while the facility is open: switch between the demo and the server's facility.
            if (_session.Consume())
            {
                // Another facility's structures are not "just placed".
                _settleNext = false;
                _controller.RebindBackend();
            }

            _controller.Tick(deltaSeconds);
            if (!ReferenceEquals(_completionFor, _controller.State))
                SyncCompletion();
            if (_rising != null)
                StepRise();
            if (_settleRoot != null)
                StepSettle(deltaSeconds);
            _appear?.Tick(deltaSeconds);
        }

        /// <summary>
        /// The active construction's wall follows the backend's progress (the controller counts it from the read's
        /// times on the server clock; nothing is timed here). Posed only when the progress moved. Does not allocate.
        /// </summary>
        void StepRise()
        {
            var entry = _rising;
            if (entry.Rise == null || entry.ShowsCompleted)
            {
                _rising = null;
                return;
            }

            var progress = _controller.ConstructionProgress(_risingId);
            if (Mathf.Abs(progress - entry.RiseShown) < RiseStep && (progress < 1f || entry.RiseShown >= 1f))
                return;
            entry.RiseShown = progress;
            FacilityStructureModels.PoseRise(entry.Rise, progress);
        }

        /// <summary>A just-placed site comes down onto its place and settles, in <see cref="SettleSeconds"/>.</summary>
        internal void BeginSettle(Transform root)
        {
            if (root == null)
                return;
            FinishSettle();
            _settleRoot = root;
            _settleBase = root.position;
            _settleSeconds = 0f;
            PoseSettle(0f);
        }

        /// <summary>True while a just-placed site is still settling.</summary>
        internal bool Settling => _settleRoot != null;

        internal void StepSettle(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f) || float.IsInfinity(deltaSeconds))
                return;
            // One long frame (the site's boxes were just made) does not swallow the whole movement.
            _settleSeconds += Mathf.Min(deltaSeconds, SettleMaxStep);
            if (_settleSeconds >= SettleSeconds)
            {
                FinishSettle();
                return;
            }

            PoseSettle(_settleSeconds / SettleSeconds);
        }

        void PoseSettle(float t)
        {
            // Ease out: fast at first, slow onto the ground.
            var left = 1f - t;
            left = left * left * left;
            _settleRoot.position = _settleBase + Vector3.up * (SettleLift * left);
            var grow = 1f + SettleGrow * left;
            _settleRoot.localScale = new Vector3(grow, grow, grow);
        }

        void FinishSettle()
        {
            if (_settleRoot != null)
            {
                _settleRoot.position = _settleBase;
                _settleRoot.localScale = Vector3.one;
            }

            _settleRoot = null;
        }

        /// <summary>The appear effect of finished structures (created on first use, with the device's effects quality).</summary>
        internal FacilityStructureAppear Appear
        {
            get
            {
                if (_appear == null)
                    _appear = new FacilityStructureAppear(new FacilityEffectsSettings());
                return _appear;
            }
        }

        /// <summary>Wires the effects (the editor setup).</summary>
        internal void ConfigureEffects(FacilityEffects facilityEffects)
        {
            effects = facilityEffects;
            _bursts = null;
            _burstsLooked = false;
        }

        /// <summary>Uses <paramref name="settings"/> for the appear effect's quality and <paramref name="bursts"/> for its particles (tests).</summary>
        internal void UseAppear(FacilityEffectsSettings settings, IFacilityAppearBursts bursts)
        {
            _appear = new FacilityStructureAppear(settings);
            _bursts = bursts;
            _burstsLooked = true;
        }

        /// <summary>
        /// Runs on <paramref name="controller"/> as in play mode, where <c>OnEnable</c> does this (tests in edit mode, where
        /// it does nothing): listens to it, makes the overlay and shows its current structures.
        /// </summary>
        internal void AttachForTests(FacilityBuildController controller)
        {
            _controller = controller;
            _controller.Layout = Layout;
            _controller.StateChanged += OnStateChanged;
            EnsureObjects();
            OnStateChanged();
        }

        /// <summary>The site and the finished model shown for a placed structure (tests).</summary>
        internal bool TryGetStructureParts(string structureId, out GameObject site, out GameObject model)
        {
            site = null;
            model = null;
            if (string.IsNullOrEmpty(structureId) || !_structures.TryGetValue(structureId, out var entry))
                return false;
            site = entry.Site;
            model = entry.Model;
            return true;
        }

        /// <summary>How many times the structures were checked for completion (tests: once per read, not per frame).</summary>
        internal int CompletionSyncCount => _completionSyncs;

        void OnDestroy()
        {
            if (_ghostMaterial != null)
                Destroy(_ghostMaterial);
            ReleaseMesh(ref _zoneMesh);
            ReleaseMesh(ref _closedMesh);
        }

        Camera _sceneCamera;

        /// <summary>
        /// This scene's own camera when none is assigned, looked up once: the Facility loads next to the map, whose
        /// camera is also tagged MainCamera, so Camera.main is not asked first.
        /// </summary>
        Camera SceneCamera()
        {
            if (_sceneCamera == null || !_sceneCamera.isActiveAndEnabled)
                _sceneCamera = LogistiCore.UI.FacilityShell.FindCamera(gameObject.scene);
            return _sceneCamera;
        }

        /// <summary>The continuous plot point under a screen position (see <see cref="FacilityPlotLayout.WorldToPlot"/>).</summary>
        public bool TryScreenToPlot(Vector2 screen, out Vector2 plotPoint)
        {
            plotPoint = default;
            var cam = viewCamera != null ? viewCamera : SceneCamera();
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
            world = Layout.RectCenter(FacilityBuildController.SiteRect(_controller.State, structure))
                + Vector3.up * FacilityStructureModels.LabelHeight(structure.StructureType);
            return true;
        }

        /// <summary>
        /// The active construction for the UI's label: the world point above its site's top centre, progress 0..1 and
        /// milliseconds left on the local countdown. False when nothing is being built. Does not allocate.
        /// </summary>
        public bool TryGetConstructionSite(out Vector3 anchor, out float progress, out long remainingMs)
        {
            anchor = default;
            progress = 0f;
            remainingMs = 0L;
            return _controller != null && _controller.TryGetConstructionSite(out _, out anchor, out progress, out remainingMs);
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

            // No grid over the whole plot: a thin frame on the place the build goes to, and a thin, soft grid only
            // over the cells that are closed to building.
            _zoneObject = MeshObject("TargetPlace", _overlayRoot, materials.Zone, out _zoneMesh);
            _zoneRenderer = _zoneObject.GetComponent<MeshRenderer>();
            _zoneBlock = new MaterialPropertyBlock();
            _closedObject = MeshObject("ClosedZones", _overlayRoot, materials.Closed, out _closedMesh);
            var closedBlock = new MaterialPropertyBlock();
            closedBlock.SetColor(BaseColorId, ClosedLineColor);
            _closedObject.GetComponent<MeshRenderer>().SetPropertyBlock(closedBlock);

            _ghostRoot = new GameObject("Ghost").transform;
            _ghostRoot.SetParent(transform, false);
            _ghostMaterial = GhostMaterial(materials.Ghost);
            _ghostBlock = new MaterialPropertyBlock();
            _ghostRoot.gameObject.SetActive(false);

            _structuresRoot = new GameObject("Structures").transform;
            _structuresRoot.SetParent(transform, false);
            _structuresRoot.position = Vector3.zero;
            _structuresRoot.rotation = Quaternion.identity;
        }

        /// <summary>A runtime copy of the ghost material, made see-through whatever the asset says.</summary>
        static Material GhostMaterial(Material source)
        {
            Material material;
            if (source != null)
            {
                material = new Material(source);
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                    return null;
                material = new Material(shader);
                material.SetColor(BaseColorId, ValidColor);
            }

            material.name = "FacilityBuildGhost (runtime)";
            FacilityBuildMaterials.MakeTransparent(material);
            return material;
        }

        internal Material GhostMaterialInstance => _ghostMaterial;

        internal Transform GhostRoot => _ghostRoot;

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
            RefreshClosedZones();
            RefreshZones();
            RefreshGhost();
        }

        void OnStateChanged()
        {
            if (_overlayRoot == null || _controller == null)
                return;
            RefreshClosedZones();
            RefreshZones();
            SyncStructures();
        }

        /// <summary>A placement went through: the structure the next read brings is the one just placed.</summary>
        void OnCommandFinished(FacilityBuildCommandResult result)
        {
            if (result.Kind == FacilityBuildCommandKind.Place && result.Ok)
                _settleNext = true;
        }

        void OnGhostChanged()
        {
            if (_overlayRoot == null)
                return;
            RefreshZones();
            RefreshGhost();
        }

        /// <summary>The zones closed to building, as a thin soft grid over their cells while in build mode: from the read, or the v3 layout before one.</summary>
        void RefreshClosedZones()
        {
            if (!_controller.IsBuildMode)
            {
                _closedObject.SetActive(false);
                return;
            }

            var state = _controller.State;
            if (!ReferenceEquals(_closedShownState, state))
            {
                _closedShownState = state;
                if (state.FacilityReady)
                    FillClosed(state.ClosedZones);
                else
                    FillClosed(FacilityV3Layout.ClosedZones());
            }

            _closedObject.SetActive(true);
        }

        void FillClosed(ClientFacilityClosedZone[] zones)
        {
            var rects = new ClientFacilityRect[zones.Length];
            for (var i = 0; i < zones.Length; i++)
                rects[i] = zones[i].Rect;
            FacilityPlotMeshes.FillRectGrids(_closedMesh, Layout, rects, ClosedLineWidth, ZoneLift);
        }

        /// <summary>
        /// The selected build's assigned place (the next dock slot's ramp, or the cold room slot), as a thin frame: cyan
        /// when the build can be placed, the warning pink when it cannot.
        /// </summary>
        void RefreshZones()
        {
            if (!_controller.IsBuildMode || !_controller.TryGetSelectedTarget(out _, out var target))
            {
                _zoneObject.SetActive(false);
                _zoneShown = false;
                return;
            }

            if (!_zoneShown || !_zoneShownRect.Equals(target))
            {
                _zoneShown = true;
                _zoneShownRect = target;
                _oneRect[0] = target;
                FacilityPlotMeshes.FillRectFrames(_zoneMesh, Layout, _oneRect, FrameLineWidth, ZoneLift * 1.5f);
            }

            var valid = !_controller.HasGhost || _controller.GhostValid;
            if (!_zoneColorSet || valid != _zoneColorValid)
            {
                _zoneColorSet = true;
                _zoneColorValid = valid;
                _zoneBlock.SetColor(BaseColorId, valid ? ValidFrameColor : InvalidFrameColor);
                _zoneRenderer.SetPropertyBlock(_zoneBlock);
            }

            _zoneObject.SetActive(true);
        }

        void RefreshGhost()
        {
            var controller = _controller;
            if (controller == null || !controller.IsBuildMode || !controller.HasGhost
                || !controller.TryGetSelectedTarget(out var build, out var target))
            {
                _ghostRoot.gameObject.SetActive(false);
                return;
            }

            if (_ghostModel == null || _ghostType != build.StructureType || !_ghostTarget.Equals(target))
                RebuildGhost(build.StructureType, target);

            // Pinned on the assigned place: the server places the structure, nothing moves or turns.
            _ghostRoot.position = Layout.RectCenter(target);
            _ghostRoot.rotation = Quaternion.identity;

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

        /// <summary>Builds the ghost model for a structure type on its place; only when the selection or place changes.</summary>
        void RebuildGhost(string structureType, ClientFacilityRect target)
        {
            if (_ghostModel != null)
                Destroy(_ghostModel.gameObject);
            _ghostType = structureType;
            _ghostTarget = target;
            _ghostColorSet = false;
            _ghostModel = new GameObject("Model").transform;
            _ghostModel.SetParent(_ghostRoot, false);

            var hasWing = false;
            var wingOffset = Vector3.zero;
            var wing = default(ClientFacilityRect);
            if (structureType == ClientFacilityVocabulary.ExtraRamp && _controller.TryGetSelectedBuild(out var build)
                && _controller.State.TryGetDockSlot(build.Slot, out var slot) && slot.HasWing)
            {
                hasWing = true;
                wing = slot.Wing;
                wingOffset = Layout.RectCenter(wing) - Layout.RectCenter(target);
            }

            _ghostRenderers = FacilityStructureModels.BuildGhost(
                structureType, _ghostModel, Layout.CellSize, target.W, target.H, hasWing, wingOffset, wing.W, wing.H, _ghostMaterial);
            for (var i = 0; i < _ghostRenderers.Length; i++)
            {
                _ghostRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                _ghostRenderers[i].receiveShadows = false;
            }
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

            // The structure that shows up after a placement was placed just now: its site settles.
            var settles = _settleNext && Application.isPlaying;
            var created = false;
            for (var i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (_structures.TryGetValue(row.StructureId, out var existing))
                {
                    existing.Data = row;
                    continue;
                }

                var entry = CreateEntry(row);
                created = true;
                _structures.Add(row.StructureId, entry);
                if (settles && !row.IsClaimed && Appear.Animates)
                    BeginSettle(entry.Root.transform);
            }

            if (created)
                _settleNext = false;
            SyncCompletion();
        }

        static bool SameGeometry(ClientFacilityStructure a, ClientFacilityStructure b)
        {
            return a.StructureType == b.StructureType && a.Rect.Equals(b.Rect);
        }

        StructureEntry CreateEntry(ClientFacilityStructure row)
        {
            var w = row.W;
            var h = row.H;
            var cell = Layout.CellSize;
            var center = Layout.RectCenter(row.Rect);

            var root = new GameObject("Structure_" + row.StructureType + "_" + row.Ordinal).transform;
            root.SetParent(_structuresRoot, false);
            root.position = center;
            root.rotation = Quaternion.identity;

            // The site covers the whole slot: an extra ramp's dock and its building wing.
            var siteRect = FacilityBuildController.SiteRect(_controller.State, row);
            var site = new GameObject("ConstructionSite").transform;
            site.SetParent(root, false);
            site.localPosition = Layout.RectCenter(siteRect) - center;
            FacilityStructureModels.BuildConstructionSite(site, cell, siteRect.W, siteRect.H, materials);

            var model = new GameObject("Model").transform;
            model.SetParent(root, false);
            FacilityStructureModels.BuildCompleted(row.StructureType, model, cell, w, h, materials, modelKit);
            if (row.StructureType == ClientFacilityVocabulary.ExtraRamp && _controller.State.TryGetDockSlot(row.Slot, out var slot) && slot.HasWing)
            {
                var wing = new GameObject("Wing").transform;
                wing.SetParent(model, false);
                wing.localPosition = Layout.RectCenter(slot.Wing) - center;
                FacilityStructureModels.BuildWing(wing, cell, slot.Wing.W, slot.Wing.H, materials, modelKit);
            }

            var entry = new StructureEntry
            {
                Root = root.gameObject,
                Site = site.gameObject,
                Model = model.gameObject,
                Rise = site.Find(FacilityStructureModels.RiseName),
                Data = row
            };
            // Built only once the completion is claimed; a finished, unclaimed structure stays a site.
            Show(entry, row.IsClaimed);
            return entry;
        }

        void SyncCompletion()
        {
            if (_controller == null)
                return;
            _completionFor = _controller.State;
            _completionSyncs++;
            _rising = null;
            _risingId = "";
            var active = _controller.State.Construction;
            foreach (var pair in _structures)
            {
                var completed = _controller.IsBuilt(pair.Key);
                if (!completed && pair.Value.Rise != null)
                {
                    // Every site shows the progress of this read; the active one keeps rising between reads.
                    var progress = _controller.ConstructionProgress(pair.Key);
                    pair.Value.RiseShown = progress;
                    FacilityStructureModels.PoseRise(pair.Value.Rise, progress);
                    if (active.Active && active.StructureId == pair.Key)
                    {
                        _rising = pair.Value;
                        _risingId = pair.Key;
                    }
                }

                if (completed == pair.Value.ShowsCompleted)
                    continue;
                if (completed)
                {
                    Reveal(pair.Value);
                }
                else
                {
                    if (pair.Value.Model != null)
                        _appear?.Finish(pair.Value.Model.transform);
                    Show(pair.Value, false);
                }
            }
        }

        /// <summary>
        /// A structure shown as a site has just become built: the appear effect replaces the site with the model, or on
        /// Low quality (or without a model) the swap is instant. Only on this transition: a structure first read as
        /// built is shown built by <see cref="CreateEntry"/>, with no effect. Does not allocate.
        /// </summary>
        void Reveal(StructureEntry entry)
        {
            var appear = Appear;
            if (appear.Bursts == null)
                appear.Bursts = FindBursts();

            var data = entry.Data;
            var siteRect = FacilityBuildController.SiteRect(_controller.State, data);
            var layout = Layout;
            var center = layout.RectCenter(siteRect);
            var size = layout.RectWorldSize(siteRect);
            var top = FacilityStructureModels.LabelHeight(data.StructureType) - 1f;
            var model = entry.Model != null ? entry.Model.transform : null;
            var site = entry.Site != null ? entry.Site.transform : null;
            entry.ShowsCompleted = true;
            if (appear.Play(model, site, center, new Vector2(size.x * 0.5f, size.z * 0.5f), top))
                return;
            Show(entry, true);
        }

        /// <summary>The appear effect's particle target: the wired effects, else the scene's (looked up once).</summary>
        IFacilityAppearBursts FindBursts()
        {
            if (_bursts != null)
                return _bursts;
            if (effects == null && !_burstsLooked)
                effects = FindAnyObjectByType<FacilityEffects>();
            _burstsLooked = true;
            _bursts = effects;
            return _bursts;
        }

        static void Show(StructureEntry entry, bool completed)
        {
            entry.ShowsCompleted = completed;
            if (entry.Site != null)
                entry.Site.SetActive(!completed);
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
