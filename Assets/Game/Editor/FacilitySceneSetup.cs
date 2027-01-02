using System;
using System.Collections.Generic;
using System.IO;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Builds the 2.5D facility scene from code with Unity primitives as placeholders.
    /// Menu: LogistiCore/Facility/Setup and Recreate Facility Scene. Safe to run again:
    /// the 3D renderer is registered once as an extra URP renderer (the 2D default renderer and its
    /// index stay as they are), materials are updated in place, and the scene file is rebuilt with
    /// its .meta GUID kept. The scene is generated; edit this file rather than the scene.
    /// </summary>
    public static class FacilitySceneSetup
    {
        public const string SceneName = "Facility";
        public const string ScenePath = "Assets/Game/Scenes/Facility.unity";
        public const string PipelineAssetPath = "Assets/Settings/UniversalRP.asset";
        public const string Renderer2DPath = "Assets/Settings/Renderer2D.asset";
        public const string RendererPath = "Assets/Settings/FacilityUniversalRenderer.asset";
        public const string GeneratedFolder = "Assets/Game/Facility/Generated";

        const string MenuPath = "LogistiCore/Facility/Setup and Recreate Facility Scene";
        const string LitShaderName = "Universal Render Pipeline/Simple Lit";
        const string UnlitShaderName = "Universal Render Pipeline/Unlit";

        public const float CameraPitch = FacilityCameraRig.DefaultPitch;
        public const float CameraYaw = FacilityCameraRig.DefaultYaw;
        public const float MinOrthographicSize = 8f;

        /// <summary>The design phone, points.</summary>
        public const float DesignWidth = 844f;
        public const float DesignHeight = 390f;

        /// <summary>
        /// Where the camera looks first and how close, as authored in the scene: the opening view
        /// (<see cref="FacilityOpeningView"/>) of the design phone with the starter ramps. In play the facility shell gives
        /// the camera the view for the real screen and ramp count. The plot is fixed by the backend; the camera does the work.
        /// </summary>
        public static readonly Vector2 StartFocus;
        public static readonly float StartOrthographicSize;

        /// <summary>The farthest zoom: the whole site with the gate and the main road (<see cref="FacilityCameraFraming.SitePoints"/>).</summary>
        public static readonly float MaxOrthographicSize;

        /// <summary>Where the whole site is centred at the farthest zoom.</summary>
        public static readonly Vector2 SiteFocus;

        static FacilitySceneSetup()
        {
            var layout = FacilityPlotLayout.Default;
            FacilityOpeningView.TryEvaluate(
                DesignWidth,
                DesignHeight,
                new Rect(0f, 0f, DesignWidth, DesignHeight),
                FacilityV3Layout.FixedRamps,
                Routes,
                CameraPitch,
                CameraYaw,
                out StartFocus,
                out StartOrthographicSize);
            FacilityCameraFraming.Fit(
                FacilityCameraFraming.SitePoints(layout),
                layout.Origin.y,
                CameraPitch,
                CameraYaw,
                FacilityCameraFraming.DesignAspect,
                FacilityCameraFraming.SiteFill,
                out SiteFocus,
                out var siteSize);
            MaxOrthographicSize = Mathf.Ceil(siteSize);
        }

        /// <summary>How far the camera may pan west of the plot: far enough to see the gate and the main road.</summary>
        public const float CameraWestMargin = 18f;

        /// <summary>
        /// The base building's plot cells (FACILITY_CONTRACT §0 v3.1, building {17,1,12,8}): 24 x 16 m at X −12..12,
        /// Z 6..22 through <see cref="FacilityPlotLayout.Default"/>, dock face south with dock slots 1 and 2. Each built
        /// extra ramp adds a wing east of it. Build mode's plot grid, closed zones and placed structures line up with it.
        /// </summary>
        public static readonly ClientFacilityRect BuildingCells = FacilityV3Layout.Building;

        public const float WarehouseHeight = FacilityStructureModels.WarehouseHeight;

        /// <summary>Name of the root holding the starter ramps, one child per fixed dock slot ("Ramp 1", "Ramp 2").</summary>
        public const string StarterRampsName = "StarterRamps";

        /// <summary>The yard root: entry and exit lanes to the gate, waiting places, bays and their markings.</summary>
        public const string YardName = "Yard";

        /// <summary>The main road outside the plot, west of the gate, with the connector to the gate.</summary>
        public const string MainRoadName = "MainRoad";

        /// <summary>The plot fence with its opening at the gate, the gate's barriers and the booth just inside it.</summary>
        public const string FenceName = "Fence";

        /// <summary>Static decor: tree clusters, the parking lot with other companies' trucks, pallet stacks, the guard.</summary>
        public const string DecorName = "Decor";

        /// <summary>The walking yard workers (<see cref="FacilityWorkers"/>).</summary>
        public const string WorkersName = "Workers";

        /// <summary>Under the yard: one child per dock slot ("Slot 1".."Slot 5") with its waiting place and bay markings.</summary>
        public const string SlotMarkingsName = "SlotMarkings";

        /// <summary>The generated tiling grass texture of the ground outside the plot.</summary>
        public const string GrassTexturePath = GeneratedFolder + "/FacilityGrass.png";

        /// <summary>Metres one grass texture tile covers.</summary>
        public const float GrassTileMeters = 16f;

        /// <summary>How far the grass reaches past the site on every side, so a zoomed-out view never shows the sky.</summary>
        public const float GroundMargin = 70f;

        /// <summary>The scene truck's root before the yard takes it: docked at ramp 1.</summary>
        public static Vector3 TruckStartPosition => new FacilityYardRoutes(FacilityPlotLayout.Default).Docked(0);

        /// <summary>The scene forklift's start: ramp 1's pickup point inside the building.</summary>
        public static Vector3 ForkliftStartPosition => new FacilityYardRoutes(FacilityPlotLayout.Default).ForkliftPickup(0);

        sealed class Palette
        {
            public Material Ground;
            public Material GridLine;
            public Material Wall;
            public Material Roof;
            public Material Concrete;
            public Material DockDoor;
            public Material Safety;
            public Material Rubber;
            public Material Marking;
            public Material Pad;
            public Material Cab;
            public Material Trailer;
            public Material Livery;

            /// <summary>The painted sheet (<see cref="FacilityPaint"/>) as it is, and under the colours a painted part can take.</summary>
            public Material Paint;
            public Material PaintedCab;
            public Material PaintedTrailer;
            public Material PaintedRollDoor;
            public Material PaintedBlue;
            public Material PaintedGreen;
            public Material PaintedGrey;
            public Material PaintedYellow;
            public Material PaintedDepotWall;
            public Material PaintedDepotRoof;

            /// <summary>The painted material in the same colour as the flat <paramref name="flat"/>, or null.</summary>
            public Material Painted(Material flat)
            {
                return flat == Cab ? PaintedCab : flat == Trailer ? PaintedTrailer : flat == RollDoor ? PaintedRollDoor
                    : flat == DecorBlue ? PaintedBlue : flat == DecorGreen ? PaintedGreen : flat == DecorGrey ? PaintedGrey
                    : flat == Safety ? PaintedYellow : flat == DepotWall ? PaintedDepotWall : flat == DepotRoof ? PaintedDepotRoof : null;
            }

            /// <summary>The marks tyres leave on the yard, a soft dark veil over the concrete.</summary>
            public Material TyreMark;
            public Material EaveLight;

            public Material Glass;
            public Material Wood;
            public Material Cargo;
            public Material BuildGhost;
            public Material BuildZone;
            public Material BuildGridLine;
            public Material BuildClosed;
            public Material ColdPanel;
            public Material Machine;
            public Material Lane;
            public Material Road;
            public Material Apron;
            public Material Fence;
            public Material FenceWire;
            public Material Barrier;
            public Material Tape;
            public Material Foliage;
            public Material FoliageDark;
            public Material Paving;
            public Material GrassVerge;

            /// <summary>The painted plants' sheet (<see cref="FacilityPlants"/>); null without it, and the low-poly models stand in.</summary>
            public Material Plants;
            public Material Flag;
            public Material FlowerPink;
            public Material FlowerLilac;
            public Material RollDoor;
            public Material DockLight;
            public Material LampLight;
            public Material StreetLight;
            public Material Headlight;
            public Material DepotWall;
            public Material DepotRoof;
            public Material DepotWindow;
            public Material Footway;
            public Material Deck;
            public Material Window;
            public Material Slab;
            public Material PlaceLine;
            public Material PlaceNumber;
            public Material Sign;
            public Material DecorBlue;
            public Material DecorGreen;
            public Material DecorGrey;
            public Material Vest;
            public Material Workwear;
            public Material Skin;
            public Material Belt;

            /// <summary>The model slots the scene is built from (written by <see cref="FacilityModelKitSetup.EnsureKit"/>).</summary>
            public FacilityModelKit Kit;
        }

        [MenuItem(MenuPath)]
        public static void SetupFromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[LogistiCore] Exit Play mode before creating the facility scene.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EnsureAll(openScene: true);
        }

        /// <summary>Registers the renderer, writes the materials, rebuilds the scene, and adds it to the build.</summary>
        public static void EnsureAll(bool openScene)
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Exit Play mode before creating the facility scene.");

            var rendererIndex = EnsureRenderer();
            EnsureShadows();
            var palette = EnsureMaterials();
            palette.Kit = FacilityModelKitSetup.EnsureKit((slot, root) => BuildDefaultModel(slot, root, palette));
            CreateScene(rendererIndex, palette);
            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();

            if (openScene)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        /// <summary>
        /// Creates <see cref="RendererPath"/> when missing and appends it to the pipeline's renderer list
        /// once. The default renderer index is never changed. Returns the facility renderer's index.
        /// </summary>
        public static int EnsureRenderer()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipeline == null)
                throw new InvalidOperationException("URP asset is missing at " + PipelineAssetPath);

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                if (File.Exists(AbsoluteAsset(RendererPath)))
                    throw new InvalidOperationException(RendererPath + " exists but is not a Universal Renderer.");

                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.name = Path.GetFileNameWithoutExtension(RendererPath);
                renderer.postProcessData = FindPostProcessData();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                AssetDatabase.ImportAsset(RendererPath, ImportAssetOptions.ForceSynchronousImport);
                renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (renderer == null)
                    throw new InvalidOperationException("The facility renderer could not be created.");
            }

            var serialized = new SerializedObject(pipeline);
            var list = serialized.FindProperty("m_RendererDataList");
            var defaultIndex = serialized.FindProperty("m_DefaultRendererIndex");
            if (list == null || !list.isArray || defaultIndex == null)
                throw new InvalidOperationException("The URP asset's renderer list could not be read.");

            for (var i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == renderer)
                    return i;
            }

            var keepDefault = defaultIndex.intValue;
            var index = list.arraySize;
            list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = renderer;
            defaultIndex.intValue = keepDefault;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            return index;
        }

        /// <summary>
        /// Shadow reach in world units. The isometric camera sits <see cref="FacilityCameraRig.DefaultDistance"/>
        /// back from its focus, and URP measures shadow distance from the camera, so the default 50 left
        /// the whole visible ground outside it. The far corner of the 60 x 44 m plot is about 40 units past the focus.
        /// </summary>
        public const float ShadowDistance = 140f;

        /// <summary>
        /// Turns on soft shadows in the pipeline (a Soft light falls back to hard ones without it) and
        /// makes the shadow distance reach the facility ground. Only raises the distance, never lowers
        /// it. The 2D map renderer does not draw URP shadows, so the map is unaffected.
        /// </summary>
        public static void EnsureShadows()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipeline == null)
                throw new InvalidOperationException("URP asset is missing at " + PipelineAssetPath);

            var serialized = new SerializedObject(pipeline);
            var changed = false;
            changed |= SetBool(serialized, "m_MainLightShadowsSupported", true);
            changed |= SetBool(serialized, "m_SoftShadowsSupported", true);
            var distance = serialized.FindProperty("m_ShadowDistance");
            if (distance == null)
                throw new InvalidOperationException("The URP asset's shadow distance could not be read.");
            if (distance.floatValue < ShadowDistance)
            {
                distance.floatValue = ShadowDistance;
                changed = true;
            }

            if (!changed)
                return;

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
        }

        static bool SetBool(SerializedObject serialized, string name, bool value)
        {
            var property = serialized.FindProperty(name);
            if (property == null)
                throw new InvalidOperationException("The URP asset has no " + name + " setting.");
            if (property.boolValue == value)
                return false;

            property.boolValue = value;
            return true;
        }

        /// <summary>Index of the facility renderer in the pipeline's renderer list, or -1.</summary>
        public static int FindRendererIndex()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (pipeline == null || renderer == null)
                return -1;

            var list = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
            if (list == null || !list.isArray)
                return -1;

            for (var i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == renderer)
                    return i;
            }

            return -1;
        }

        static PostProcessData FindPostProcessData()
        {
            var renderer2D = AssetDatabase.LoadAssetAtPath<ScriptableObject>(Renderer2DPath);
            if (renderer2D != null)
            {
                var property = new SerializedObject(renderer2D).FindProperty("m_PostProcessData");
                if (property != null && property.objectReferenceValue is PostProcessData fromRenderer2D)
                    return fromRenderer2D;
            }

            var guids = AssetDatabase.FindAssets("t:PostProcessData");
            for (var i = 0; i < guids.Length; i++)
            {
                var data = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (data != null)
                    return data;
            }

            return null;
        }

        static Palette EnsureMaterials()
        {
            EnsureFolder(GeneratedFolder);
            var lit = Shader.Find(LitShaderName);
            var unlit = Shader.Find(UnlitShaderName);
            if (lit == null || unlit == null)
                throw new InvalidOperationException("URP Simple Lit or Unlit shader is missing.");
            FacilityPaint.EnsureImport();

            return new Palette
            {
                Ground = WriteGrassMaterial(lit),
                GridLine = WriteMaterial("GridLine", unlit, new Color(0.45f, 0.50f, 0.56f)),
                Wall = WriteMaterial("WarehouseWall", lit, new Color(0.84f, 0.83f, 0.80f)),
                Roof = WriteMaterial("WarehouseRoof", lit, new Color(0.27f, 0.37f, 0.49f)),
                Concrete = WriteMaterial("Concrete", lit, new Color(0.63f, 0.66f, 0.69f)),
                DockDoor = WriteMaterial("DockDoor", lit, new Color(0.22f, 0.25f, 0.29f)),
                Safety = WriteMaterial("SafetyYellow", lit, new Color(0.95f, 0.75f, 0.15f)),
                Rubber = WriteMaterial("Rubber", lit, new Color(0.08f, 0.08f, 0.09f)),
                Marking = WriteMaterial("Marking", lit, new Color(0.92f, 0.92f, 0.90f)),
                Pad = WriteMaterial("WaitingPad", lit, new Color(0.45f, 0.47f, 0.50f)),
                Cab = WriteMaterial("TruckCab", lit, new Color(0.96f, 0.20f, 0.14f)),
                Trailer = WriteMaterial("TruckTrailer", lit, new Color(0.88f, 0.89f, 0.90f)),
                Livery = WriteLiveryMaterial(lit),
                Paint = WritePaint(FacilityPaint.Plain, lit, Color.white),
                PaintedCab = WritePaint(FacilityPaint.CabTint, lit, new Color(0.96f, 0.20f, 0.14f)),
                PaintedTrailer = WritePaint(FacilityPaint.TrailerTint, lit, Color.white),
                PaintedRollDoor = WritePaint(FacilityPaint.DoorTint, lit, new Color(0.22f, 0.46f, 0.72f)),
                PaintedBlue = WritePaint("PaintedBlue", lit, FacilityYardDecor.PaintBlue),
                PaintedGreen = WritePaint("PaintedGreen", lit, FacilityYardDecor.PaintGreen),
                PaintedGrey = WritePaint("PaintedGrey", lit, new Color(0.60f, 0.62f, 0.64f)),
                PaintedYellow = WritePaint("PaintedYellow", lit, new Color(0.95f, 0.75f, 0.15f)),
                PaintedDepotWall = WritePaint(FacilityPaint.DepotWallTint, lit, new Color(0.29f, 0.35f, 0.44f)),
                PaintedDepotRoof = WritePaint(FacilityPaint.DepotRoofTint, lit, new Color(0.53f, 0.55f, 0.61f)),
                TyreMark = WriteTyreMark(lit),
                EaveLight = WriteMaterial("EaveLight", unlit, new Color(0.33f, 0.80f, 0.90f)),
                Glass = WriteMaterial("TruckGlass", lit, new Color(0.12f, 0.18f, 0.24f)),
                Wood = WriteMaterial("PalletWood", lit, new Color(0.55f, 0.38f, 0.22f)),
                Cargo = WriteCell("Cargo", lit, FacilityPaint.Carton),
                BuildGhost = WriteTransparentMaterial("BuildGhost", unlit, new Color(0.25f, 0.85f, 0.35f, 0.55f)),
                BuildZone = WriteTransparentMaterial("BuildZone", unlit, new Color(0.30f, 0.62f, 0.95f, 0.28f)),
                BuildGridLine = WriteMaterial("BuildGridLine", unlit, new Color(0.93f, 0.95f, 0.97f)),
                BuildClosed = WriteTransparentMaterial("BuildClosed", unlit, new Color(0.92f, 0.22f, 0.20f, 0.30f)),
                ColdPanel = WriteCell("ColdPanel", lit, FacilityPaint.ColdPanel),
                Machine = WriteMaterial("Machine", lit, new Color(0.40f, 0.44f, 0.48f)),
                // The grounds tell themselves apart by brightness (24 December): the main road darkest, then the dock apron
                // and the waiting yard, the lanes inside the fence (yard ground, not a second public road), the ramps'
                // concrete, and the parking and walking areas lightest.
                Road = WriteGround("MainRoad", lit, new Color(0.17f, 0.19f, 0.22f), FacilityPaint.AsphaltPath, FacilityPaint.AsphaltMean),
                Apron = WriteGround("Apron", lit, new Color(0.34f, 0.36f, 0.39f), FacilityPaint.ConcretePath, FacilityPaint.ConcreteMean),
                Lane = WriteGround("TruckLane", lit, new Color(0.47f, 0.49f, 0.51f), FacilityPaint.ConcretePath, FacilityPaint.ConcreteMean),
                Slab = WriteGround("DockSlab", lit, new Color(0.56f, 0.56f, 0.56f), FacilityPaint.ConcretePath, FacilityPaint.ConcreteMean),
                Fence = WriteMaterial("Fence", lit, new Color(0.49f, 0.54f, 0.59f)),
                FenceWire = WriteWireMaterial(lit),
                Barrier = WriteMaterial("Barrier", lit, new Color(0.85f, 0.18f, 0.15f)),
                Tape = WriteMaterial("ConstructionTape", unlit, new Color(0.98f, 0.80f, 0.10f)),
                Foliage = WriteMaterial("Foliage", lit, new Color(0.31f, 0.50f, 0.36f)),
                FoliageDark = WriteMaterial("FoliageDark", lit, new Color(0.21f, 0.38f, 0.30f)),
                Paving = WriteGround("Paving", lit, new Color(0.67f, 0.65f, 0.62f), FacilityPaint.ConcretePath, FacilityPaint.ConcreteMean),
                GrassVerge = WriteMaterial("GrassVerge", lit, new Color(0.29f, 0.46f, 0.31f)),
                Plants = FacilityPlants.EnsureMaterial(),
                // The sign's own cyan, with its dark blue as the band: the company's flag, no country's.
                Flag = WriteMaterial("Flag", lit, new Color(0.22f, 0.70f, 0.84f)),
                FlowerPink = WriteMaterial("FlowerPink", lit, new Color(0.93f, 0.46f, 0.62f)),
                FlowerLilac = WriteMaterial("FlowerLilac", lit, new Color(0.80f, 0.74f, 0.98f)),
                RollDoor = WriteMaterial("RollDoor", lit, new Color(0.20f, 0.42f, 0.66f)),
                DockLight = WriteMaterial("DockLight", unlit, new Color(1f, 0.76f, 0.40f)),
                LampLight = FacilityEffectsSetup.EnsureLampMaterial(),
                StreetLight = FacilityEffectsSetup.EnsureStreetLightMaterial(),
                Headlight = FacilityEffectsSetup.EnsureHeadlightMaterial(),
                // The neighbours stay dark: silhouettes behind the yard's lights.
                DepotWall = WriteMaterial("DepotWall", lit, new Color(0.25f, 0.30f, 0.38f)),
                DepotRoof = WriteMaterial("DepotRoof", lit, new Color(0.17f, 0.22f, 0.30f)),
                DepotWindow = WriteMaterial("DepotWindow", unlit, new Color(0.52f, 0.47f, 0.40f)),
                Footway = WriteGround("Footway", lit, new Color(0.30f, 0.32f, 0.35f), FacilityPaint.ConcretePath, FacilityPaint.ConcreteMean),
                Deck = WriteMaterial("TrailerDeck", lit, new Color(0.36f, 0.32f, 0.29f)),
                Window = WriteMaterial("WindowLit", unlit, new Color(1f, 0.82f, 0.54f)),
                PlaceLine = WriteMaterial("PlaceLine", lit, new Color(0.69f, 0.70f, 0.71f)),
                PlaceNumber = WritePictureMaterial(WriteTransparentMaterial("PlaceNumber", unlit, new Color(0.72f, 0.78f, 0.88f, 0.9f)), NumbersTexturePath),
                Sign = WritePictureMaterial(WriteMaterial("Sign", unlit, Color.white), SignTexturePath),
                DecorBlue = WriteMaterial("DecorBlue", lit, FacilityYardDecor.PaintBlue),
                DecorGreen = WriteMaterial("DecorGreen", lit, FacilityYardDecor.PaintGreen),
                DecorGrey = WriteMaterial("DecorGrey", lit, new Color(0.60f, 0.62f, 0.64f)),
                // The staff as on their own pictures: a turquoise vest and a red cap.
                Vest = WriteCell("WorkerVest", lit, FacilityPaint.Vest),
                Workwear = WriteMaterial("WorkerWorkwear", lit, new Color(0.16f, 0.20f, 0.30f)),
                Skin = WriteMaterial("WorkerSkin", lit, new Color(0.80f, 0.62f, 0.48f)),
                Belt = WriteBeltMaterial(lit)
            };
        }

        /// <summary>Writes the palette materials (and their textures) without building the scene: <see cref="FacilityModelBuilder"/> builds its models in them.</summary>
        internal static void EnsureGeneratedMaterials()
        {
            EnsureMaterials();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The building sign's picture: a navy board in a lit cyan frame, without words. The company's name is written on it
        /// in play (<see cref="FacilityNameSign"/>).
        /// </summary>
        public const string SignTexturePath = "Assets/Game/Facility/Models/FacilitySign.png";

        /// <summary>The numbers painted on the places of ramps 3, 4 and 5: white Barlow SemiBold in the first three of four square cells.</summary>
        public const string NumbersTexturePath = "Assets/Game/Facility/Models/FacilityRampNumbers.png";
        const float NumberCells = 4f;

        /// <summary>A material that shows the painted sheet under <paramref name="tint"/>.</summary>
        static Material WritePaint(string name, Shader lit, Color tint)
        {
            return WritePictureMaterial(WriteMaterial(name, lit, tint), FacilityPaint.SheetPath);
        }

        /// <summary>The player's own trailer side: one cell of the painted sheet on a whole quad.</summary>
        static Material WriteLiveryMaterial(Shader lit) => WriteCell("TruckLivery", lit, FacilityPaint.Livery);

        /// <summary>One picture of the painted sheet on every whole face (0..1) of a box or a quad.</summary>
        static Material WriteCell(string name, Shader lit, in FacilityPaint.Cell cell)
        {
            var material = WritePaint(name, lit, Color.white);
            var uv = cell.Uv;
            material.SetTextureScale("_BaseMap", uv.size);
            material.SetTextureOffset("_BaseMap", uv.position);
            return material;
        }

        /// <summary>A ground that looks like <paramref name="color"/> from afar: its tiling picture is <paramref name="mean"/> bright on average, so the colour is raised by as much.</summary>
        static Material WriteGround(string name, Shader lit, Color color, string picture, float mean)
        {
            return WritePictureMaterial(WriteMaterial(name, lit, new Color(color.r / mean, color.g / mean, color.b / mean)), picture);
        }

        static Material WriteTyreMark(Shader lit)
        {
            var material = WritePictureMaterial(WriteTransparentMaterial("TyreMark", lit, Color.white), FacilityPaint.TyreMarkPath);
            // See WriteWireMaterial: without this Unity rewrites the blend on its own.
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            return material;
        }

        /// <summary>One tile of the yard's concrete and of the road's asphalt, metres.</summary>
        const float GroundTileMeters = 12f;

        /// <summary>
        /// Lays the ground's picture on a flat piece in world metres, so it runs on from one piece to the next: only the top
        /// face stays (the sides are thinner than a pixel).
        /// </summary>
        static GameObject Textured(GameObject piece)
        {
            var bounds = piece.GetComponent<MeshRenderer>().bounds;
            var corners = new[]
            {
                new Vector3(bounds.min.x, bounds.max.y, bounds.min.z), new Vector3(bounds.min.x, bounds.max.y, bounds.max.z),
                new Vector3(bounds.max.x, bounds.max.y, bounds.max.z), new Vector3(bounds.max.x, bounds.max.y, bounds.min.z)
            };
            var uv = new Vector2[4];
            for (var i = 0; i < 4; i++)
            {
                uv[i] = new Vector2(corners[i].x, corners[i].z) / GroundTileMeters;
                corners[i] = piece.transform.InverseTransformPoint(corners[i]);
            }

            var mesh = new Mesh { name = piece.name + "Top", vertices = corners, uv = uv, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            return piece;
        }

        static Material WritePictureMaterial(Material material, string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
                throw new InvalidOperationException("The picture " + path + " is missing.");
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Path of the generated conveyor belt texture.</summary>
        public const string BeltTexturePath = GeneratedFolder + "/FacilityConveyorBelt.png";

        /// <summary>Texture tiles along the default conveyor's belt, so one tile is <see cref="FacilityConveyor.TileMeters"/> long.</summary>
        public static float BeltTiles => (FacilityModelKit.ConveyorSize.z - 0.2f) / FacilityConveyor.TileMeters;

        /// <summary>The conveyor belt: URP Simple Lit with the generated rib texture, tiled along the belt so it can scroll.</summary>
        static Material WriteBeltMaterial(Shader lit)
        {
            var texture = EnsureTexture(BeltTexturePath, FacilityGroundTextures.BeltSize, FacilityGroundTextures.BeltPixels, FilterMode.Point);
            var material = WriteMaterial("ConveyorBelt", lit, Color.white);
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            material.SetTextureScale("_BaseMap", new Vector2(1f, BeltTiles));
            material.SetTextureOffset("_BaseMap", Vector2.zero);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The generated picture of one fence panel: a post, two rails and the wire between them.</summary>
        public const string WireTexturePath = GeneratedFolder + "/FacilityFenceWire.png";

        /// <summary>One panel of the fence, post to post, metres.</summary>
        public const float FencePanel = 4f;

        /// <summary>
        /// The fence's wire: the panel picture on a lit, see-through material that shows from both sides. Thin wires as a
        /// picture stay calm on a small screen (they fade to a light veil), where thin boxes would flicker.
        /// </summary>
        static Material WriteWireMaterial(Shader lit)
        {
            var texture = EnsureTexture(WireTexturePath, FacilityGroundTextures.WireSize, FacilityGroundTextures.WirePixels, FilterMode.Bilinear);
            var material = WriteTransparentMaterial("FenceWire", lit, new Color(0.40f, 0.45f, 0.52f, 1f));
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            material.SetFloat("_Cull", (float)CullMode.Off);
            // Plain see-through. With "preserve specular" on (URP's default) Unity rewrites the blend each time it checks the
            // material, so the file would change on its own.
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Writes a generated tiling texture once and keeps its import settings (repeat, mipmaps, not readable).</summary>
        static Texture2D EnsureTexture(string path, int size, Func<int, Color32[]> pixels, FilterMode filter)
        {
            if (!File.Exists(AbsoluteAsset(path)))
            {
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.SetPixels32(pixels(size));
                texture.Apply(false);
                File.WriteAllBytes(AbsoluteAsset(path), texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                var changed = importer.textureType != TextureImporterType.Default
                    || importer.wrapMode != TextureWrapMode.Repeat
                    || importer.filterMode != filter
                    || importer.isReadable
                    || importer.maxTextureSize != Mathf.Max(32, size);
                if (changed)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.filterMode = filter;
                    importer.mipmapEnabled = true;
                    importer.isReadable = false;
                    importer.maxTextureSize = Mathf.Max(32, size);
                    importer.SaveAndReimport();
                }
            }

            var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (asset == null)
                throw new InvalidOperationException("The texture could not be written to " + path + ".");
            return asset;
        }

        /// <summary>
        /// The primitives of a model slot's generated default prefab (<see cref="FacilityModelKitSetup"/>), built under
        /// <paramref name="root"/> in the slot anchor's space. Nothing in a default prefab is static; the scene marks the
        /// copies of standing scenery static.
        /// </summary>
        static void BuildDefaultModel(string slot, Transform root, Palette palette)
        {
            var materials = BuildMaterials(palette);
            switch (slot)
            {
                case FacilityModelKit.TruckCab:
                    CabBlocks(root, palette.Cab, palette, isStatic: false);
                    Wheel("WheelFrontLeft", root, new Vector3(-1.1f, 0.5f, -0.4f), palette.Rubber);
                    Wheel("WheelFrontRight", root, new Vector3(1.1f, 0.5f, -0.4f), palette.Rubber);
                    Wheel("WheelDriveLeft", root, new Vector3(-1.1f, 0.5f, 2.6f), palette.Rubber);
                    Wheel("WheelDriveRight", root, new Vector3(1.1f, 0.5f, 2.6f), palette.Rubber);
                    return;
                case FacilityModelKit.Trailer:
                    TrailerBlocks(root, palette.Trailer, palette, isStatic: false);
                    Wheel("WheelRearLeft", root, new Vector3(-1.1f, 0.5f, 3f), palette.Rubber);
                    Wheel("WheelRearRight", root, new Vector3(1.1f, 0.5f, 3f), palette.Rubber);
                    Wheel("WheelLastLeft", root, new Vector3(-1.1f, 0.5f, 4.4f), palette.Rubber);
                    Wheel("WheelLastRight", root, new Vector3(1.1f, 0.5f, 4.4f), palette.Rubber);
                    return;
                case FacilityModelKit.Forklift:
                    ForkliftBlocks(root, palette);
                    return;
                case FacilityModelKit.Worker:
                    WorkerBlocks(root, palette);
                    return;
                case FacilityModelKit.Pallet:
                    PalletBlocks(root, palette, FacilityModelKit.PalletSize.x);
                    return;
                case FacilityModelKit.WarehouseBase:
                    var building = FacilityModelKitSetup.DefaultFootprint(slot);
                    FacilityStructureModels.BuildWarehousePrimitives(root, building.x, building.y, materials);
                    return;
                case FacilityModelKit.Wing:
                    var wing = FacilityModelKitSetup.DefaultFootprint(slot);
                    FacilityStructureModels.BuildWingPrimitives(root, wing.x, wing.y, materials);
                    return;
                case FacilityModelKit.ColdRoom:
                    var cold = FacilityModelKitSetup.DefaultFootprint(slot);
                    FacilityStructureModels.BuildColdRoomPrimitives(root, cold.x, cold.y, materials);
                    return;
                case FacilityModelKit.RampDoor:
                    FacilityStructureModels.BuildDoorLeafPrimitives(root, materials);
                    return;
                case FacilityModelKit.Conveyor:
                    FacilityStructureModels.BuildConveyorPrimitives(root, materials);
                    return;
                case FacilityModelKit.CurtainTrailer:
                    TrailerBlocks(root, palette.Trailer, palette, isStatic: false);
                    Wheel("WheelRearLeft", root, new Vector3(-1.1f, 0.5f, 3f), palette.Rubber);
                    Wheel("WheelRearRight", root, new Vector3(1.1f, 0.5f, 3f), palette.Rubber);
                    Wheel("WheelLastLeft", root, new Vector3(-1.1f, 0.5f, 4.4f), palette.Rubber);
                    Wheel("WheelLastRight", root, new Vector3(1.1f, 0.5f, 4.4f), palette.Rubber);
                    return;
                case FacilityModelKit.Van:
                    VanBlocks(root, palette.Cab, palette, isStatic: false);
                    return;
                case FacilityModelKit.TreeRound:
                    TreeBlocks(root, FacilityTreeKind.Round, palette.Foliage, palette, isStatic: false);
                    return;
                case FacilityModelKit.TreeConifer:
                    TreeBlocks(root, FacilityTreeKind.Conifer, palette.Foliage, palette, isStatic: false);
                    return;
                case FacilityModelKit.TreePoplar:
                    TreeBlocks(root, FacilityTreeKind.Poplar, palette.Foliage, palette, isStatic: false);
                    return;
                case FacilityModelKit.Booth:
                    BoothBlocks(root, palette, isStatic: false);
                    return;
                default:
                    throw new ArgumentException("No default model for slot " + slot, nameof(slot));
            }
        }

        /// <summary>Marks a placed model and everything under it batching-static (standing scenery).</summary>
        static void MarkStaticTree(Transform root)
        {
            if (root == null)
                return;
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                MarkStatic(child.gameObject);
        }

        /// <summary>
        /// The ground outside the plot: URP Simple Lit with the generated tiling grass texture
        /// (<see cref="FacilityGroundTextures"/>), written to <see cref="GrassTexturePath"/> when it changed.
        /// </summary>
        static Material WriteGrassMaterial(Shader lit)
        {
            var texture = EnsureGrassTexture();
            var material = WriteMaterial("Ground", lit, GrassTint);
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Cools the grass texture's daylight greens to the evening light.</summary>
        internal static readonly Color GrassTint = new Color(0.88f, 0.94f, 1f);

        static Texture2D EnsureGrassTexture()
        {
            var size = FacilityGroundTextures.GrassSize;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            texture.SetPixels32(FacilityGroundTextures.GrassPixels(size));
            texture.Apply(false);
            var drawn = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            var file = AbsoluteAsset(GrassTexturePath);
            if (!File.Exists(file) || !File.ReadAllBytes(file).AsSpan().SequenceEqual(drawn))
            {
                File.WriteAllBytes(file, drawn);
                AssetDatabase.ImportAsset(GrassTexturePath, ImportAssetOptions.ForceSynchronousImport);
            }

            if (AssetImporter.GetAtPath(GrassTexturePath) is TextureImporter importer)
            {
                var changed = importer.textureType != TextureImporterType.Default
                    || importer.wrapMode != TextureWrapMode.Repeat
                    || importer.filterMode != FilterMode.Bilinear
                    || !importer.mipmapEnabled
                    || importer.maxTextureSize != FacilityGroundTextures.GrassSize
                    || importer.isReadable;
                if (changed)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.mipmapEnabled = true;
                    importer.isReadable = false;
                    importer.maxTextureSize = FacilityGroundTextures.GrassSize;
                    importer.textureCompression = TextureImporterCompression.Compressed;
                    importer.SaveAndReimport();
                }
            }

            var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(GrassTexturePath);
            if (asset == null)
                throw new InvalidOperationException("The grass texture could not be written to " + GrassTexturePath + ".");
            return asset;
        }

        /// <summary>
        /// A URP Unlit material switched to alpha-blended transparency with the same helper build mode uses at runtime
        /// (<see cref="FacilityBuildMaterials.MakeTransparent"/>); the ghost tints it per renderer.
        /// </summary>
        static Material WriteTransparentMaterial(string name, Shader shader, Color color)
        {
            var material = WriteMaterial(name, shader, color);
            FacilityBuildMaterials.MakeTransparent(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material WriteMaterial(string name, Shader shader, Color color)
        {
            var path = GeneratedFolder + "/Facility" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_BaseColor", color);
            material.enableInstancing = false;
            EditorUtility.SetDirty(material);
            return material;
        }

        static NewSceneMode PrepareSceneSlot()
        {
            var existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded)
            {
                if (SceneManager.sceneCount == 1)
                    return NewSceneMode.Single;

                EditorSceneManager.CloseScene(existing, true);
            }

            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path))
            {
                if (SceneManager.sceneCount == 1 && (!active.isDirty || Application.isBatchMode))
                    return NewSceneMode.Single;

                throw new InvalidOperationException("Save the open scene, then run " + MenuPath + ".");
            }

            return NewSceneMode.Additive;
        }

        static void CreateScene(int rendererIndex, Palette palette)
        {
            var mode = PrepareSceneSlot();
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            SceneManager.SetActiveScene(scene);
            // Opening a scene may unload the kit: a ScriptableObject held only from code does not come back by itself (the
            // materials do), and the scene would be built from the primitives without a word.
            palette.Kit = AssetDatabase.LoadAssetAtPath<FacilityModelKit>(FacilityModelKitSetup.KitPath);
            try
            {
                var light = CreateLight();
                ConfigureEnvironment(light);

                var siteObject = new GameObject("Site");
                var site = siteObject.AddComponent<FacilitySite>();
                var grid = site.CreateGrid();
                CreateGround(siteObject.transform, grid, palette);

                CreateWarehouse(palette);
                CreateStarterRamps(palette);
                var slotMarkings = CreateYard(palette, out var places, out var nearTurn, out var farTurn);
                CreateMainRoad(palette);
                var fence = CreateFence(palette, out var entryArm, out var exitArm);
                CreateDecor(palette);
                CreateGrowth(palette);
                CreateWorkers(palette);
                var truck = CreateTruck(palette);
                var forklift = CreateForklift(palette);
                var camera = CreateCamera(rendererIndex, grid);
                var buildMode = CreateBuildMode(camera, palette);
                var truckLoop = CreateTruckLoop(truck, forklift, buildMode, slotMarkings, places, nearTurn, farTurn);
                CreateGateBarriers(fence, entryArm, exitArm, truckLoop);
                CreateRoadTraffic(truckLoop, palette);
                // Effects, light and colour last, once every object they find (trucks, forklifts, dock lights) exists.
                FacilityEffectsSetup.Build(siteObject.transform);
                // Scene sound (14 December): engines, beeper, brake, forklift, pallets, doors and the warehouse ambience.
                FacilityAudioSetup.Build(siteObject.transform);
                CreateMomentTruck(palette);
                CreateMomentThings(palette);
                // Last of all, once it is settled what casts a shadow: what the camera can never see goes (24 December).
                var comesAndGoes = new List<GameObject>(slotMarkings) { nearTurn, farTurn };
                comesAndGoes.AddRange(places);
                FacilityUnseenFaces.StripStanding(scene, FacilityUnseenFaces.ToCamera, FacilityUnseenFaces.ToSuns,
                    item => comesAndGoes.Exists(shown => shown != null && item.IsChildOf(shown.transform)));
                siteObject.AddComponent<FacilityMeshRelease>();
                BakeModels(scene);
                StoreMeshes(scene);

                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new InvalidOperationException("The facility scene could not be saved.");
            }
            finally
            {
                if (mode == NewSceneMode.Additive)
                {
                    if (previous.IsValid() && previous.isLoaded)
                        SceneManager.SetActiveScene(previous);
                    if (SceneManager.sceneCount > 1 && scene.IsValid() && scene.isLoaded)
                        EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>
        /// Turns the scene's placed ProBuilder models into plain meshes: a ProBuilder part makes its mesh again whenever the
        /// scene loads. The models themselves stay ProBuilder prefabs, to be edited there and placed anew by the setup.
        /// </summary>
        static void BakeModels(Scene scene)
        {
            var replaced = new HashSet<Mesh>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var model in root.GetComponentsInChildren<UnityEngine.ProBuilder.ProBuilderMesh>(true))
                {
                    var filter = model.GetComponent<MeshFilter>();
                    var made = filter != null ? filter.sharedMesh : null;
                    if (made == null)
                        throw new InvalidOperationException("The model part " + model.name + " has no mesh.");
                    var plain = UnityEngine.Object.Instantiate(made);
                    var owner = model.gameObject;
                    model.preserveMeshAssetOnDestroy = true;
                    UnityEngine.Object.DestroyImmediate(model);
                    // ProBuilder hides the filter it looks after.
                    filter.hideFlags = HideFlags.None;
                    filter.sharedMesh = plain;
                    EditorUtility.SetDirty(owner);
                    replaced.Add(made);
                }
            }

            foreach (var made in replaced)
            {
                if (!EditorUtility.IsPersistent(made))
                    UnityEngine.Object.DestroyImmediate(made);
            }
        }

        /// <summary>The meshes made for the scene (merged scenery, stripped faces, the building's walls), one file for all of them.</summary>
        public const string SceneMeshesPath = GeneratedFolder + "/FacilitySceneMeshes.asset";

        /// <summary>
        /// Moves every mesh that would live in the scene file into <see cref="SceneMeshesPath"/> (25 December). A mesh in the
        /// scene file is made anew by every visit and stays in memory after it; an asset is loaded once and shared. A mesh keeps
        /// its place in the file from one setup to the next by its name, which is its object's path in the scene.
        /// </summary>
        static void StoreMeshes(Scene scene)
        {
            // The file's main object is an empty mesh of its own, so any of the scene's meshes may come and go.
            var file = AssetDatabase.LoadMainAssetAtPath(SceneMeshesPath) as Mesh;
            if (file == null || file.vertexCount > 0)
            {
                AssetDatabase.DeleteAsset(SceneMeshesPath);
                file = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(SceneMeshesPath) };
                AssetDatabase.CreateAsset(file, SceneMeshesPath);
            }

            var stored = new Dictionary<string, Mesh>();
            foreach (var item in AssetDatabase.LoadAllAssetsAtPath(SceneMeshesPath))
            {
                if (item is Mesh old && old != file)
                    stored[old.name] = old;
            }

            var moved = new Dictionary<Mesh, Mesh>();
            var names = new HashSet<string>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var made = filter.sharedMesh;
                    if (made == null || EditorUtility.IsPersistent(made))
                        continue;
                    if (!moved.TryGetValue(made, out var kept))
                    {
                        var path = AnimationUtility.CalculateTransformPath(filter.transform, root.transform);
                        var name = path.Length == 0 ? root.name : root.name + "/" + path;
                        for (var n = 2; !names.Add(name); n++)
                            name = root.name + "/" + path + " " + n;
                        made.name = name;
                        if (stored.TryGetValue(name, out kept))
                        {
                            EditorUtility.CopySerialized(made, kept);
                            stored.Remove(name);
                        }
                        else
                        {
                            AssetDatabase.AddObjectToAsset(made, SceneMeshesPath);
                            kept = made;
                        }

                        moved.Add(made, kept);
                    }

                    filter.sharedMesh = kept;
                }
            }

            foreach (var left in stored.Values)
                UnityEngine.Object.DestroyImmediate(left, true);
            foreach (var pair in moved)
            {
                if (pair.Key != pair.Value)
                    UnityEngine.Object.DestroyImmediate(pair.Key);
            }

            EditorUtility.SetDirty(file);
            AssetDatabase.SaveAssets();
        }

        static Light CreateLight()
        {
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            return light;
        }

        /// <summary>No sky picture; the light's values come with <see cref="FacilityEffectsSetup.Build"/> (<see cref="FacilityLight"/>).</summary>
        static void ConfigureEnvironment(Light sun)
        {
            RenderSettings.skybox = null;
            RenderSettings.sun = sun;
        }

        /// <summary>
        /// The ground: tiling grass outside the plot, reaching <see cref="GroundMargin"/> past the site and the main road on
        /// every side; inside the fence a paving slab under the yard with a few grass verges where nothing drives or walks;
        /// and the build grid lines over the plot.
        /// </summary>
        static void CreateGround(Transform site, FacilityGrid grid, Palette palette)
        {
            var bounds = grid.WorldBounds;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(site, false);
            // Taps reach the ground through a plane raycast (FacilityBuildMode.TryScreenToPlot), not physics: no collider.
            var groundCollider = ground.GetComponent<Collider>();
            if (groundCollider != null)
                UnityEngine.Object.DestroyImmediate(groundCollider);
            // Unity's plane is 10 x 10 units with 0..1 UVs, so the material's tiling sets the grass tile size.
            var west = bounds.min.x - FacilityYardRoutes.TruckLaneOffset - FacilityYardRoutes.RoadHalfWidth - GroundMargin;
            var east = bounds.max.x + GroundMargin;
            var north = bounds.max.z + FacilityYardRoutes.SpawnNorth + GroundMargin;
            var south = bounds.min.z - FacilityYardRoutes.DespawnSouth - GroundMargin;
            ground.transform.position = new Vector3((west + east) * 0.5f, grid.Origin.y, (north + south) * 0.5f);
            ground.transform.localScale = new Vector3((east - west) / 10f, 1f, (north - south) / 10f);
            ground.GetComponent<MeshFilter>().sharedMesh = FacilityUnseenFaces.Ground();
            var groundRenderer = ground.GetComponent<MeshRenderer>();
            groundRenderer.sharedMaterial = palette.Ground;
            groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            palette.Ground.SetTextureScale("_BaseMap", new Vector2((east - west) / GrassTileMeters, (north - south) / GrassTileMeters));
            palette.Ground.mainTextureScale = new Vector2((east - west) / GrassTileMeters, (north - south) / GrassTileMeters);
            EditorUtility.SetDirty(palette.Ground);
            MarkStatic(ground);

            var routes = Routes;
            var paving = Pad("PlotPaving", site, routes, 0f, 0f, routes.PlotWidth, routes.PlotHeight, 0.012f, palette.Paving);
            Textured(paving);
            MarkStatic(paving);
            var verges = new GameObject("GrassVerges").transform;
            verges.SetParent(site, false);
            for (var i = 0; i < GrassVergeCount; i++)
            {
                GrassVerge(i, out var min, out var max);
                var verge = Pad("Verge", verges, routes, min.x, min.y, max.x, max.y, 0.016f, palette.GrassVerge);
                if (palette.Plants != null)
                    GroundGrass(verge, ground.transform, palette.Ground);
                MarkStatic(verge);
            }

            MarkStatic(verges.gameObject);
            GrassEdges(site, routes, palette);

            var lines = new GameObject("GridLines", typeof(MeshFilter), typeof(MeshRenderer));
            lines.transform.SetParent(site, false);
            var linesRenderer = lines.GetComponent<MeshRenderer>();
            linesRenderer.sharedMaterial = palette.GridLine;
            linesRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var view = lines.AddComponent<FacilityGridView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("site").objectReferenceValue = site.GetComponent<FacilitySite>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            view.Rebuild();
        }

        public const int GrassVergeCount = 4;

        /// <summary>The site's child that holds the grass growing over the edges of roads, footways and yards.</summary>
        public const string GrassEdgesName = "GrassEdges";

        /// <summary>
        /// Turns a flat piece into more of the ground's own grass: its top face with the ground plane's texture coordinates, so
        /// the drifts run on under the fence.
        /// </summary>
        static void GroundGrass(GameObject piece, Transform ground, Material grass)
        {
            var bounds = piece.GetComponent<MeshRenderer>().bounds;
            var corners = new[]
            {
                new Vector3(bounds.min.x, bounds.max.y, bounds.min.z), new Vector3(bounds.min.x, bounds.max.y, bounds.max.z),
                new Vector3(bounds.max.x, bounds.max.y, bounds.max.z), new Vector3(bounds.max.x, bounds.max.y, bounds.min.z)
            };
            var uv = new Vector2[4];
            for (var i = 0; i < 4; i++)
            {
                // Unity's plane: 10 x 10 units, its texture turned half round.
                var at = ground.InverseTransformPoint(corners[i]);
                uv[i] = new Vector2(0.5f - at.x / 10f, 0.5f - at.z / 10f);
                corners[i] = piece.transform.InverseTransformPoint(corners[i]);
            }

            var mesh = new Mesh { name = "VergeGrass", vertices = corners, uv = uv, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            piece.GetComponent<MeshRenderer>().sharedMaterial = grass;
        }

        /// <summary>
        /// Grass growing over every hard edge it meets (25 December): the kerbs of the main road and the gate, the side
        /// street's footways, the neighbours' yards, the verges inside the fence and the fence's foot. One quad an edge, all
        /// merged into one renderer.
        /// </summary>
        static void GrassEdges(Transform site, FacilityYardRoutes routes, Palette palette)
        {
            if (palette.Plants == null)
                return;
            var parts = Group("Edges", null);
            var n = 0;
            void Edge(float x0, float y0, float x1, float y1, Vector2 over, float height, bool standing = false)
            {
                if (Mathf.Abs(x1 - x0) + Mathf.Abs(y1 - y0) < 0.2f)
                    return;
                FacilityPlants.GrassEdge(parts, palette.Plants, routes.ToWorld(new Vector2(x0, y0)), routes.ToWorld(new Vector2(x1, y1)),
                    new Vector3(over.x, 0f, -over.y), height, FacilityPlants.Rnd(n++, 3, 7), standing);
            }

            // In yard metres: x east, y south.
            var east = Vector2.right;
            var west = Vector2.left;
            var south = Vector2.up;
            var north = Vector2.down;
            var c = routes.Layout.CellSize;
            var roadWest = routes.RoadX - FacilityYardRoutes.RoadHalfWidth - KerbWidth;
            var roadEast = routes.RoadX + FacilityYardRoutes.RoadHalfWidth + KerbWidth;
            var farNorth = -FacilityYardRoutes.SpawnNorth - GroundMargin;
            var farSouth = routes.PlotHeight + FacilityYardRoutes.DespawnSouth + GroundMargin;
            var farEast = routes.PlotWidth + GroundMargin;
            var gateNorth = FacilityV3Layout.Gate.Y * c - 4f - KerbWidth;
            var gateSouth = FacilityV3Layout.Gate.YMax * c + 4f + KerbWidth;
            var streetNorth = FacilitySurroundings.StreetNorth - FacilitySurroundings.FootwayWidth;
            var streetSouth = FacilitySurroundings.StreetSouth + FacilitySurroundings.FootwayWidth;
            const float kerb = KerbHeight + 0.008f;
            Edge(roadWest, farNorth, roadWest, farSouth, east, kerb);
            Edge(roadEast, farNorth, roadEast, gateNorth, west, kerb);
            Edge(roadEast, gateSouth, roadEast, streetNorth, west, kerb);
            Edge(roadEast, streetSouth, roadEast, farSouth, west, kerb);
            Edge(roadEast, gateNorth, routes.GateX, gateNorth, south, kerb);
            Edge(roadEast, gateSouth, routes.GateX, gateSouth, north, kerb);
            Edge(roadEast, streetNorth, farEast, streetNorth, south, 0.042f);
            Edge(roadEast, streetSouth, farEast, streetSouth, north, 0.042f);

            for (var i = 0; i < FacilitySurroundings.YardCount; i++)
            {
                var yard = FacilitySurroundings.Yard(i);
                if (yard.y > streetSouth + 0.5f || yard.y < streetNorth)
                    Edge(yard.x, yard.y, yard.z, yard.y, south, 0.028f);
                Edge(yard.x, yard.w, yard.z, yard.w, north, 0.028f);
                Edge(yard.x, yard.y, yard.x, yard.w, east, 0.028f);
                Edge(yard.z, yard.y, yard.z, yard.w, west, 0.028f);
            }

            for (var i = 0; i < GrassVergeCount; i++)
            {
                // Out onto the paving; the other sides meet the fence.
                GrassVerge(i, out var min, out var max);
                if (i < 2)
                    Edge(min.x, max.y, max.x, max.y, south, 0.024f);
                else if (i == 2)
                    Edge(min.x, min.y, min.x, max.y, west, 0.024f);
                else
                    Edge(min.x, min.y, max.x, min.y, north, 0.024f);
            }

            // The two sides of the fence the camera sees from outside.
            for (var i = 0; i < FacilityYardScenery.Count; i++)
            {
                var name = PieceName(i);
                if (name != "FenceSouth" && name != "FenceWestNorth" && name != "FenceWestSouth")
                    continue;
                Bounds(FacilityYardScenery.Box(i, c), out var min, out var max);
                if (name == "FenceSouth")
                    Edge(min.x, max.y, max.x, max.y, north, 0.01f, standing: true);
                else
                    Edge(min.x, min.y, min.x, max.y, east, 0.01f, standing: true);
            }

            var edges = Group(GrassEdgesName, site);
            MergeStatic(parts, edges);
            UnityEngine.Object.DestroyImmediate(parts.gameObject);
            MarkStaticTree(edges);
        }

        /// <summary>
        /// Grass verge <paramref name="index"/> inside the fence, in yard metres: along the north fence west of the building
        /// and north of the wings, along the east fence beside the waiting yard, and along the south fence east of the booth.
        /// Nothing drives or walks on them.
        /// </summary>
        public static void GrassVerge(int index, out Vector2 min, out Vector2 max)
        {
            var c = FacilityPlotLayout.DefaultCellSize;
            var w = FacilityV3Layout.GridWidth * c;
            var h = FacilityV3Layout.GridHeight * c;
            switch (index)
            {
                case 0:
                    min = new Vector2(0.2f, 0.2f);
                    max = new Vector2(FacilityV3Layout.Building.X * c - 0.4f, 0.9f);
                    return;
                case 1:
                    min = new Vector2(FacilityV3Layout.Building.XMax * c + 0.4f, 0.2f);
                    max = new Vector2(82f, 2.4f);
                    return;
                case 2:
                    min = new Vector2(w - 1.5f, 22.6f);
                    max = new Vector2(w - 0.2f, 37.4f);
                    return;
                default:
                    min = new Vector2(6f, h - 1.8f);
                    max = new Vector2(w - 0.2f, h - 0.2f);
                    return;
            }
        }

        static void CreateWarehouse(Palette palette)
        {
            // The fixed building of the build plot, on its cells (see BuildingCells): the WarehouseBase slot's model.
            var root = new GameObject("Warehouse").transform;
            var layout = FacilityPlotLayout.Default;
            var center = layout.RectCenter(BuildingCells);
            var size = layout.RectWorldSize(BuildingCells);
            root.position = new Vector3(center.x, layout.Origin.y, center.z);
            FacilityStructureModels.BuildWarehouse(root, size.x, size.z, BuildMaterials(palette), palette.Kit);
            var slot = root.GetComponent<FacilityModelSlot>();
            if (slot != null)
                MarkSlotStatic(slot);
            // The lit sign on the model's board. Unity's quad faces −Z, the dock face's side.
            Block("Sign", PrimitiveType.Quad, root, FacilityModelBlueprints.SignCenter, FacilityModelBlueprints.SignSize, palette.Sign, castShadows: false);
            MarkStaticTree(root);

            // The company's name on it, drawn at play time just before the board.
            var name = new GameObject(FacilityNameSign.ObjectName).transform;
            name.SetParent(root, false);
            name.localPosition = FacilityModelBlueprints.SignCenter + Vector3.back * 0.03f;
            name.gameObject.AddComponent<FacilityNameSign>().Configure(FacilityModelBlueprints.SignSize);
        }

        /// <summary>Records on a placed slot that its model is batched scenery (the play-time swap leaves it to the setup).</summary>
        static void MarkSlotStatic(FacilityModelSlot slot)
        {
            var serialized = new SerializedObject(slot);
            serialized.FindProperty("isStatic").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// The two fixed ramps (dock slots 1 and 2) with the same model as a built extra ramp, so slots 3..5 grow
        /// the dock face the same way when build mode adds them.
        /// </summary>
        static void CreateStarterRamps(Palette palette)
        {
            var root = new GameObject(StarterRampsName).transform;
            var layout = FacilityPlotLayout.Default;
            var materials = BuildMaterials(palette);
            for (var slot = 1; slot <= FacilityV3Layout.FixedRamps; slot++)
            {
                var rect = FacilityV3Layout.Ramp(slot);
                var ramp = new GameObject("Ramp " + slot).transform;
                ramp.SetParent(root, false);
                ramp.position = layout.RectCenter(rect);
                FacilityStructureModels.BuildRamp(ramp, layout.CellSize, rect.W, rect.H, materials, palette.Kit);
                var door = ramp.Find("Door");
                var conveyor = ramp.Find(FacilityStructureModels.ConveyorName);
                foreach (var child in ramp.GetComponentsInChildren<Transform>(true))
                {
                    // The roll-up door (FacilityDockDoor) and the conveyor (FacilityConveyor) move, so they are not
                    // batched with the rest of the ramp.
                    if (!FacilityStructureModels.IsDoorPart(child.name) && !IsUnder(child, door) && !IsUnder(child, conveyor))
                        MarkStatic(child.gameObject);
                }
            }
        }

        static FacilityYardRoutes Routes => new FacilityYardRoutes(FacilityPlotLayout.Default);

        /// <summary>A flat pad over yard metres [x0, x1] × [y0, y1] (x east, y south from the plot's north-west corner).</summary>
        static GameObject Pad(string name, Transform parent, FacilityYardRoutes routes, float x0, float y0, float x1, float y1, float lift, Material material)
        {
            var a = routes.ToWorld(new Vector2(x0, y0));
            var b = routes.ToWorld(new Vector2(x1, y1));
            return Block(
                name,
                PrimitiveType.Cube,
                parent,
                new Vector3((a.x + b.x) * 0.5f, lift * 0.5f, (a.z + b.z) * 0.5f),
                new Vector3(Mathf.Abs(b.x - a.x), lift, Mathf.Abs(b.z - a.z)),
                material,
                castShadows: false);
        }

        static GameObject Pad(string name, Transform parent, FacilityYardRoutes routes, ClientFacilityRect cells, float lift, Material material)
        {
            var c = routes.Layout.CellSize;
            return Pad(name, parent, routes, cells.X * c, cells.Y * c, cells.XMax * c, cells.YMax * c, lift, material);
        }

        /// <summary>
        /// The yard on its cells: the entry and exit lanes running from the gate to the east fence with thin yellow edge
        /// lines and direction arrows (east on the entry lane, west on the exit lane), the turning area that ends them
        /// (<see cref="TurningArea"/>; two, the truck loop shows the one for the ramp count), the dock apron and the
        /// waiting yard. The ramps' places are concrete from the start, all five; one not built yet carries its painted
        /// outline and number (<see cref="RampPlaces"/>). No centre line: the lanes are yard ground, not a road. Each dock slot gets a group under <see cref="SlotMarkingsName"/>: its waiting place's yellow lines
        /// and its bay's white side lines, yellow stop line and chevrons pointing at the door. The truck loop shows a slot's
        /// group only while its ramp is active (2 before any build). Build mode draws the closed zones red over it when
        /// placing. Returns the groups, slot 1 first.
        /// </summary>
        static GameObject[] CreateYard(Palette palette, out GameObject[] places, out GameObject nearTurn, out GameObject farTurn)
        {
            var root = new GameObject(YardName).transform;
            var routes = Routes;
            var c = routes.Layout.CellSize;
            Textured(Pad("EntryLane", root, routes, FacilityV3Layout.EntryLane, 0.03f, palette.Lane));
            Textured(Pad("ExitLane", root, routes, FacilityV3Layout.ExitLane, 0.03f, palette.Lane));
            Textured(Pad("DockApron", root, routes, FacilityV3Layout.DockApron, 0.025f, palette.Apron));
            Textured(Pad("WaitingYard", root, routes, FacilityV3Layout.WaitingYard, 0.025f, palette.Apron));
            RampSlabs(root, routes, palette.Slab);

            var edges = new GameObject("LaneEdges").transform;
            edges.SetParent(root, false);
            EdgeLines(edges, routes, LaneEdgeStart, FacilityYardRoutes.NearTurnX, palette.Safety);
            MergeInto(edges, root);

            var arrows = new GameObject("LaneArrows").transform;
            arrows.SetParent(root, false);
            for (var i = 0; i < LaneArrowCount; i++)
            {
                Arrow("EntryArrow", arrows, routes, new Vector2(EntryArrowX(i), routes.EntryLaneY), 1f, palette.Marking);
                Arrow("ExitArrow", arrows, routes, new Vector2(ExitArrowX(i), routes.ExitLaneY), -1f, palette.Marking);
            }

            MergeStatic(arrows, root);
            LaneTyreMarks(root, routes, palette.TyreMark);
            nearTurn = TurningArea("TurningAreaNear", root, routes, FacilityYardRoutes.NearTurnX, FacilityYardRoutes.NearTurnX, palette);
            farTurn = TurningArea("TurningAreaFar", root, routes, FacilityYardRoutes.FarTurnX, FacilityYardRoutes.NearTurnX, palette);

            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                MarkStatic(child.gameObject);

            var groups = new GameObject(SlotMarkingsName).transform;
            groups.SetParent(root, false);
            var slots = new GameObject[FacilityV3Layout.MaxRamps];
            for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
            {
                var group = new GameObject("Slot " + slot).transform;
                group.SetParent(groups, false);
                WaitingPlaceLines(group, routes, FacilityV3Layout.Waiting(slot), palette.Safety);
                BayMarkings(group, routes, FacilityV3Layout.Bay(slot), palette);
                TyreMarks(group, routes, slot - 1, palette.TyreMark);
                foreach (var child in group.GetComponentsInChildren<Transform>(true))
                    MarkStatic(child.gameObject);
                slots[slot - 1] = group.gameObject;
                group.gameObject.SetActive(FacilityTruckLoopDriver.SlotMarkingVisible(slot - 1, FacilityTruckLoopDriver.DemoRampCount));
            }

            MarkStatic(groups.gameObject);
            places = RampPlaces(root, routes, palette.PlaceLine, palette.PlaceNumber);
            var far = FacilityTruckLoopDriver.DemoRampCount > FacilityYardRoutes.NearTurnRamps;
            nearTurn.SetActive(!far);
            farTurn.SetActive(far);
            return slots;
        }

        /// <summary>Name of the group with the painted places of the ramps still to be built.</summary>
        public const string RampPlacesName = "RampPlaces";

        /// <summary>Gap between two ramps' concrete, and how far a place's outline runs inside it.</summary>
        const float SlabJoint = 0.3f;
        const float PlaceInset = 0.55f;
        const float PlaceDash = 1.4f;
        const float PlaceGap = 1f;
        const float PlaceLineWidth = 0.22f;

        /// <summary>
        /// The ramps' concrete: under every bay (all five) and under the place each extra ramp's wing takes, with its dock
        /// strip. A built wing stands on its own piece. One merged mesh.
        /// </summary>
        static void RampSlabs(Transform root, FacilityYardRoutes routes, Material material)
        {
            var c = routes.Layout.CellSize;
            var slabs = new GameObject("RampSlabs").transform;
            slabs.SetParent(root, false);
            for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
            {
                BayEdges(slot, c, out var west, out var east, out var top, out var bottom);
                Textured(Sheet("BaySlab", slabs, routes, new Vector2((west + east) * 0.5f, (top + bottom) * 0.5f), new Vector2(east - west, bottom - top), 0f, 0.032f, material));
                if (FacilityV3Layout.TryGetWing(slot, out var wing))
                    Textured(Sheet("WingSlab", slabs, routes, new Vector2((wing.X + wing.W * 0.5f) * c, (wing.Y * c + top - SlabJoint) * 0.5f), new Vector2(wing.W * c - SlabJoint, top - SlabJoint - wing.Y * c), 0f, 0.03f, material));
            }

            MergeInto(slabs, root);
        }

        /// <summary>A bay's concrete in yard metres: one metre wider than the ramp on each side, from the dock down to the entry lane.</summary>
        static void BayEdges(int slot, float cell, out float west, out float east, out float top, out float bottom)
        {
            var bay = FacilityV3Layout.Bay(slot);
            west = (bay.X - 0.5f) * cell;
            east = (bay.XMax + 0.5f) * cell;
            top = bay.Y * cell;
            bottom = bay.YMax * cell;
        }

        /// <summary>
        /// The places of the ramps still to be built, slot 1 first (null for the starter ramps): a dashed outline round the
        /// wing's ground and round the bay, and the ramp's number painted large at the bay's lane end, where the shipment card
        /// covers it at no screen size while its ramp is the next to build. The truck loop shows the next ramp's number only,
        /// and hides a place as soon as its ramp is active and its real markings show.
        /// </summary>
        static GameObject[] RampPlaces(Transform root, FacilityYardRoutes routes, Material material, Material numbers)
        {
            var c = routes.Layout.CellSize;
            var group = new GameObject(RampPlacesName).transform;
            group.SetParent(root, false);
            var places = new GameObject[FacilityV3Layout.MaxRamps];
            for (var slot = FacilityV3Layout.FixedRamps + 1; slot <= FacilityV3Layout.MaxRamps; slot++)
            {
                var place = new GameObject("Place " + slot).transform;
                place.SetParent(group, false);
                var marks = new GameObject("Marks").transform;
                marks.SetParent(place, false);
                BayEdges(slot, c, out var west, out var east, out var top, out var bottom);
                DashedBox(marks, routes, west + PlaceInset, top + PlaceInset, east - PlaceInset, bottom - PlaceInset - 0.4f, material);
                FacilityV3Layout.TryGetWing(slot, out var wing);
                DashedBox(marks, routes, wing.X * c + PlaceInset, wing.Y * c + PlaceInset, wing.XMax * c - PlaceInset, top - SlabJoint - PlaceInset, material);
                MergeInto(marks, place);
                var number = new GameObject(FacilityTruckLoopDriver.PlaceNumberName).transform;
                number.SetParent(place, false);
                RampNumber(number, routes, slot, new Vector2((west + east) * 0.5f, bottom - 4f), numbers);
                number.gameObject.SetActive(slot == FacilityV3Layout.FixedRamps + 1);
                foreach (var child in place.GetComponentsInChildren<Transform>(true))
                    MarkStatic(child.gameObject);
                places[slot - 1] = place.gameObject;
            }

            MarkStatic(group.gameObject);
            return places;
        }

        static void DashedBox(Transform parent, FacilityYardRoutes routes, float west, float north, float east, float south, Material material)
        {
            Dashes(parent, routes, new Vector2(west, north), new Vector2(east, north), material);
            Dashes(parent, routes, new Vector2(east, north), new Vector2(east, south), material);
            Dashes(parent, routes, new Vector2(east, south), new Vector2(west, south), material);
            Dashes(parent, routes, new Vector2(west, south), new Vector2(west, north), material);
        }

        /// <summary>Dashes along a line, spread so it starts and ends with one: the corners stay closed.</summary>
        static void Dashes(Transform parent, FacilityYardRoutes routes, Vector2 from, Vector2 to, Material material)
        {
            var length = Vector2.Distance(from, to);
            var gaps = Mathf.Max(1, Mathf.RoundToInt((length - PlaceDash) / (PlaceDash + PlaceGap)));
            var step = (length - PlaceDash) / gaps;
            var along = (to - from) / length;
            var yaw = Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
            for (var i = 0; i <= gaps; i++)
                Sheet("Dash", parent, routes, from + along * (step * i + PlaceDash * 0.5f), new Vector2(PlaceDash + PlaceLineWidth, PlaceLineWidth), yaw, 0.045f, material);
        }

        /// <summary>
        /// A flat sheet lying on the ground round yard point <paramref name="center"/>, turned by <paramref name="yaw"/>. It has
        /// no sides: a pad's shaded side is thinner than a pixel and shows as a dotted line along a light edge.
        /// </summary>
        static GameObject Sheet(string name, Transform parent, FacilityYardRoutes routes, Vector2 center, Vector2 size, float yaw, float height, Material material)
        {
            var at = routes.ToWorld(center);
            var sheet = Block(name, PrimitiveType.Quad, parent, new Vector3(at.x, height, at.z), new Vector3(size.x, size.y, 1f), material, castShadows: false);
            sheet.transform.localRotation = Quaternion.Euler(90f, yaw, 0f);
            return sheet;
        }

        /// <summary>
        /// Size of a painted ramp number on the ground, metres. Longer than wide: the camera looks down at half its length.
        /// </summary>
        static readonly Vector2 NumberSize = new Vector2(2.9f, 4.6f);

        /// <summary>
        /// A ramp's number painted on the ground round <paramref name="center"/>, turned to the camera's fixed yaw so it reads
        /// upright: a quad on its cell of <see cref="NumbersTexturePath"/>.
        /// </summary>
        static void RampNumber(Transform parent, FacilityYardRoutes routes, int slot, Vector2 center, Material material)
        {
            var number = Sheet("Paint", parent, routes, center, NumberSize, CameraYaw, 0.05f, material);
            var filter = number.GetComponent<MeshFilter>();
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            mesh.name = "RampNumber" + slot;
            var uv = mesh.uv;
            for (var i = 0; i < uv.Length; i++)
                uv[i].x = (slot - FacilityV3Layout.FixedRamps - 1 + uv[i].x) / NumberCells;
            mesh.uv = uv;
            filter.sharedMesh = mesh;
        }

        /// <summary>The lanes' edge lines: how far inside the lanes they run, their width, and where they start inside the gate.</summary>
        const float LaneEdgeInset = 0.25f;
        const float LaneEdgeWidth = 0.18f;
        const float LaneEdgeStart = 0.6f;

        /// <summary>Straight pieces of a painted half circle.</summary>
        const int TurnSegments = 12;

        /// <summary>The two yellow edge lines of the lanes from yard x <paramref name="from"/> to <paramref name="to"/>.</summary>
        static void EdgeLines(Transform parent, FacilityYardRoutes routes, float from, float to, Material material)
        {
            var c = routes.Layout.CellSize;
            var north = FacilityV3Layout.EntryLane.Y * c + LaneEdgeInset;
            var south = FacilityV3Layout.ExitLane.YMax * c - LaneEdgeInset;
            Pad("EdgeNorth", parent, routes, from, north - LaneEdgeWidth * 0.5f, to, north + LaneEdgeWidth * 0.5f, 0.045f, material);
            Pad("EdgeSouth", parent, routes, from, south - LaneEdgeWidth * 0.5f, to, south + LaneEdgeWidth * 0.5f, 0.045f, material);
        }

        /// <summary>
        /// The lanes' east end as a painted turning area round yard x <paramref name="centerX"/>: the two edge lines (carried on
        /// from <paramref name="linesFrom"/>) join in a half circle, with a white arrow turning from the entry lane back onto the
        /// exit lane. Merged into one mesh per colour.
        /// </summary>
        static GameObject TurningArea(string name, Transform parent, FacilityYardRoutes routes, float centerX, float linesFrom, Palette palette)
        {
            var area = new GameObject(name).transform;
            area.SetParent(parent, false);
            var marks = new GameObject("Marks").transform;
            marks.SetParent(area, false);
            if (centerX > linesFrom)
                EdgeLines(marks, routes, linesFrom, centerX, palette.Safety);

            var center = new Vector2(centerX, (routes.EntryLaneY + routes.ExitLaneY) * 0.5f);
            HalfCircle("Edge", marks, routes, center, FacilityYardRoutes.TurnRadius - LaneEdgeInset, LaneEdgeWidth, palette.Safety);

            // The arrow: in along the entry lane, round, and out along the exit lane with its head pointing west.
            var radius = (routes.ExitLaneY - routes.EntryLaneY) * 0.5f;
            var tip = new Vector2(centerX - 2.2f, routes.ExitLaneY);
            Bar("ArrowIn", marks, routes, new Vector2(centerX - 1.4f, routes.EntryLaneY), new Vector2(centerX, routes.EntryLaneY), 0.35f, 0.05f, palette.Marking);
            HalfCircle("ArrowTurn", marks, routes, center, radius, 0.35f, palette.Marking);
            Bar("ArrowOut", marks, routes, new Vector2(centerX, routes.ExitLaneY), tip + new Vector2(0.3f, 0f), 0.35f, 0.05f, palette.Marking);
            Bar("HeadNorth", marks, routes, tip, tip + new Vector2(1.1f, -0.9f), 0.35f, 0.05f, palette.Marking);
            Bar("HeadSouth", marks, routes, tip, tip + new Vector2(1.1f, 0.9f), 0.35f, 0.05f, palette.Marking);
            MergeInto(marks, area);
            return area.gameObject;
        }

        /// <summary>A painted half circle open to the west, from north of <paramref name="center"/> round the east to south of it.</summary>
        static void HalfCircle(string name, Transform parent, FacilityYardRoutes routes, Vector2 center, float radius, float width, Material material)
        {
            for (var i = 0; i < TurnSegments; i++)
                Bar(name, parent, routes, OnTurn(center, radius, i), OnTurn(center, radius, i + 1), width, 0.05f, material);
        }

        static Vector2 OnTurn(Vector2 center, float radius, int step)
        {
            var angle = Mathf.PI * (step / (float)TurnSegments - 0.5f);
            return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        /// <summary>Merges <paramref name="group"/>'s pieces into one mesh per material under <paramref name="target"/> and removes the group.</summary>
        static void MergeInto(Transform group, Transform target)
        {
            MergeStatic(group, target);
            UnityEngine.Object.DestroyImmediate(group.gameObject);
        }

        public const int LaneArrowCount = 3;

        /// <summary>Yard x of entry-lane arrow <paramref name="index"/> (pointing east).</summary>
        public static float EntryArrowX(int index) => 10f + 24f * index;

        /// <summary>Yard x of exit-lane arrow <paramref name="index"/> (pointing west).</summary>
        public static float ExitArrowX(int index) => 16f + 24f * index;

        /// <summary>A waiting place's yellow lines: both sides and the back, open towards the entry lane.</summary>
        static void WaitingPlaceLines(Transform parent, FacilityYardRoutes routes, ClientFacilityRect place, Material material)
        {
            var c = routes.Layout.CellSize;
            var top = place.Y * c + 0.5f;
            var bottom = place.YMax * c - 1f;
            var west = (place.X - 0.5f) * c;
            var east = (place.XMax + 0.5f) * c;
            Pad("WaitLineWest", parent, routes, west - 0.08f, top, west + 0.08f, bottom, 0.045f, material);
            Pad("WaitLineEast", parent, routes, east - 0.08f, top, east + 0.08f, bottom, 0.045f, material);
            Pad("WaitLineBack", parent, routes, west - 0.08f, top - 0.16f, east + 0.08f, top, 0.045f, material);
        }

        /// <summary>The name of a ramp's tyre marks in its slot's group, and the lanes' own.</summary>
        public const string TyreMarksName = "TyreMarks";

        const float TyreMarkWidth = 2.5f;
        const float TyreMarkHeight = 0.054f;
        const float TyreMarkTile = 5f;
        const float TyreMarksEast = 12f;

        /// <summary>
        /// The marks trucks leave where they back onto a ramp and pull out of it: two strips along the very ways the trailer's
        /// wheels take (<see cref="FacilityYardRoutes"/>), from the lane to the dock. They belong to the ramp's own markings,
        /// so a ramp that is not built yet has none.
        /// </summary>
        static void TyreMarks(Transform parent, FacilityYardRoutes routes, int ramp, Material material)
        {
            var pieces = new List<CombineInstance>();
            foreach (var move in new[] { routes.GateToBay(ramp), routes.Departure(ramp) })
            {
                var way = new List<Vector2>();
                var steps = Mathf.CeilToInt(move.Duration / 0.1f);
                for (var i = 0; i <= steps; i++)
                {
                    move.Path.SampleSeconds(move.Duration * i / steps, out var root, out var heading);
                    var axle = root - heading * FacilityManoeuvre.AxleBehind;
                    // Not the drive in from the main road: every ramp shares that.
                    if (axle.x > TyreMarksEast && axle.y < routes.EntryLaneY - 0.6f && (way.Count == 0 || Vector2.Distance(way[way.Count - 1], axle) > 0.7f))
                        way.Add(axle);
                }

                if (way.Count > 1)
                    pieces.Add(new CombineInstance { mesh = TyreStrip(routes, way), transform = Matrix4x4.identity });
            }

            TyreMarkSheet(parent, pieces, material);
        }

        /// <summary>The darker tracks along the middle of both lanes, from the gate to the near turn, where every truck drives.</summary>
        static void LaneTyreMarks(Transform parent, FacilityYardRoutes routes, Material material)
        {
            var pieces = new List<CombineInstance>();
            foreach (var y in new[] { routes.EntryLaneY, routes.ExitLaneY })
                pieces.Add(new CombineInstance { mesh = TyreStrip(routes, new List<Vector2> { new Vector2(-2f, y), new Vector2(FacilityYardRoutes.NearTurnX, y) }), transform = Matrix4x4.identity });
            TyreMarkSheet(parent, pieces, material);
        }

        static void TyreMarkSheet(Transform parent, List<CombineInstance> pieces, Material material)
        {
            var marks = new GameObject(TyreMarksName, typeof(MeshFilter), typeof(MeshRenderer));
            marks.transform.SetParent(parent, false);
            var mesh = new Mesh { name = TyreMarksName };
            mesh.CombineMeshes(pieces.ToArray(), mergeSubMeshes: true, useMatrices: true);
            mesh.RecalculateBounds();
            foreach (var piece in pieces)
                UnityEngine.Object.DestroyImmediate(piece.mesh);
            marks.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = marks.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>A flat strip along yard points, the picture across it and repeated along it.</summary>
        static Mesh TyreStrip(FacilityYardRoutes routes, List<Vector2> way)
        {
            var vertices = new Vector3[way.Count * 2];
            var uv = new Vector2[vertices.Length];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[(way.Count - 1) * 6];
            var along = 0f;
            for (var i = 0; i < way.Count; i++)
            {
                if (i > 0)
                    along += Vector2.Distance(way[i - 1], way[i]);
                var ahead = (way[Mathf.Min(i + 1, way.Count - 1)] - way[Mathf.Max(i - 1, 0)]).normalized;
                var side = new Vector2(-ahead.y, ahead.x) * (TyreMarkWidth * 0.5f);
                vertices[i * 2] = routes.ToWorld(way[i] - side, TyreMarkHeight);
                vertices[i * 2 + 1] = routes.ToWorld(way[i] + side, TyreMarkHeight);
                uv[i * 2] = new Vector2(0f, along / TyreMarkTile);
                uv[i * 2 + 1] = new Vector2(1f, along / TyreMarkTile);
                normals[i * 2] = normals[i * 2 + 1] = Vector3.up;
                if (i == 0)
                    continue;
                var t = (i - 1) * 6;
                int a = i * 2 - 2, b = i * 2 - 1, c = i * 2, d = i * 2 + 1;
                var up = Vector3.Cross(vertices[c] - vertices[a], vertices[b] - vertices[a]).y > 0f;
                triangles[t] = a;
                triangles[t + 1] = up ? c : b;
                triangles[t + 2] = up ? b : c;
                triangles[t + 3] = b;
                triangles[t + 4] = up ? c : d;
                triangles[t + 5] = up ? d : c;
            }

            return new Mesh { vertices = vertices, uv = uv, normals = normals, triangles = triangles };
        }

        /// <summary>A bay's markings: white side lines, a yellow stop line where the trailer's rear stops, and three yellow chevrons pointing at the door.</summary>
        static void BayMarkings(Transform parent, FacilityYardRoutes routes, ClientFacilityRect bay, Palette palette)
        {
            var c = routes.Layout.CellSize;
            var top = bay.Y * c;
            var bottom = bay.YMax * c - 1f;
            var west = (bay.X - 0.5f) * c;
            var east = (bay.XMax + 0.5f) * c;
            var middle = (bay.X + bay.W * 0.5f) * c;
            Pad("BayLineWest", parent, routes, west - 0.08f, top + 0.5f, west + 0.08f, bottom, 0.045f, palette.Marking);
            Pad("BayLineEast", parent, routes, east - 0.08f, top + 0.5f, east + 0.08f, bottom, 0.045f, palette.Marking);
            Pad("StopLine", parent, routes, bay.X * c + 0.2f, top + FacilityYardRoutes.DockGap + 0.4f, bay.XMax * c - 0.2f, top + FacilityYardRoutes.DockGap + 0.75f, 0.05f, palette.Safety);
            for (var i = 0; i < BayChevrons; i++)
            {
                var tip = top + 3.5f + i * 3f;
                var half = bay.W * c * 0.5f - 0.5f;
                Bar("ChevronWest", parent, routes, new Vector2(middle, tip), new Vector2(middle - half, tip + 1.2f), 0.3f, 0.05f, palette.Safety);
                Bar("ChevronEast", parent, routes, new Vector2(middle, tip), new Vector2(middle + half, tip + 1.2f), 0.3f, 0.05f, palette.Safety);
            }
        }

        public const int BayChevrons = 3;

        /// <summary>A lane arrow at <paramref name="center"/> pointing east (<paramref name="direction"/> 1) or west (−1): a shaft and a two-bar head.</summary>
        static void Arrow(string name, Transform parent, FacilityYardRoutes routes, Vector2 center, float direction, Material material)
        {
            var arrow = new GameObject(name).transform;
            arrow.SetParent(parent, false);
            var tip = center + new Vector2(1.8f * direction, 0f);
            Bar("Shaft", arrow, routes, center - new Vector2(1.8f * direction, 0f), tip - new Vector2(0.3f * direction, 0f), 0.35f, 0.05f, material);
            Bar("HeadNorth", arrow, routes, tip, tip + new Vector2(-1.1f * direction, -0.9f), 0.35f, 0.05f, material);
            Bar("HeadSouth", arrow, routes, tip, tip + new Vector2(-1.1f * direction, 0.9f), 0.35f, 0.05f, material);
        }

        /// <summary>A flat painted bar on the ground from yard point <paramref name="from"/> to <paramref name="to"/>.</summary>
        static GameObject Bar(string name, Transform parent, FacilityYardRoutes routes, Vector2 from, Vector2 to, float width, float lift, Material material)
        {
            var a = routes.ToWorld(from);
            var b = routes.ToWorld(to);
            var delta = b - a;
            var length = new Vector2(delta.x, delta.z).magnitude;
            var bar = Block(name, PrimitiveType.Cube, parent, new Vector3((a.x + b.x) * 0.5f, lift * 0.5f, (a.z + b.z) * 0.5f), new Vector3(length + width, lift, width), material, castShadows: false);
            // Unity's yaw turns +X towards −Z, so a bar along world (dx, dz) needs yaw −atan2(dz, dx).
            bar.transform.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(delta.z, delta.x) * Mathf.Rad2Deg, 0f);
            return bar;
        }

        /// <summary>
        /// The main road outside the plot (low poly, off the build grid): two lanes running north–south west of the gate from
        /// one end of the grass to the other (24 December; it used to end inside it), with white lines and kerbs, and the
        /// connector in the yard's ground tone that carries the entry and exit lanes from the gate onto it, with a stop line
        /// where trucks leave. The lines and kerbs are merged into one mesh per material.
        /// </summary>
        static void CreateMainRoad(Palette palette)
        {
            var root = new GameObject(MainRoadName).transform;
            var routes = Routes;
            var c = routes.Layout.CellSize;
            var west = routes.RoadX - FacilityYardRoutes.RoadHalfWidth;
            var east = routes.RoadX + FacilityYardRoutes.RoadHalfWidth;
            var north = -FacilityYardRoutes.SpawnNorth - GroundMargin;
            var south = routes.PlotHeight + FacilityYardRoutes.DespawnSouth + GroundMargin;
            Textured(Pad("Road", root, routes, west, north, east, south, 0.03f, palette.Road));
            var gateTop = FacilityV3Layout.Gate.Y * c;
            var gateBottom = FacilityV3Layout.Gate.YMax * c;
            Textured(Pad("GateConnector", root, routes, east, gateTop - 4f, routes.GateX, gateBottom + 4f, 0.03f, palette.Lane));

            var marks = new GameObject("RoadMarks").transform;
            marks.SetParent(root, false);
            Pad("EdgeWest", marks, routes, west + 0.3f, north, west + 0.5f, south, 0.045f, palette.Marking);
            Pad("EdgeEast", marks, routes, east - 0.5f, north, east - 0.3f, gateTop - 4f, 0.045f, palette.Marking);
            // The side street joins south of the gate.
            var streetNorth = FacilitySurroundings.StreetNorth - FacilitySurroundings.FootwayWidth;
            var streetSouth = FacilitySurroundings.StreetSouth + FacilitySurroundings.FootwayWidth;
            Pad("EdgeEastGate", marks, routes, east - 0.5f, gateBottom + 4f, east - 0.3f, streetNorth, 0.045f, palette.Marking);
            Pad("EdgeEastSouth", marks, routes, east - 0.5f, streetSouth, east - 0.3f, south, 0.045f, palette.Marking);
            for (var y = north + 2f; y < south - 3f; y += 6f)
                Pad("Dash", marks, routes, routes.RoadX - 0.1f, y, routes.RoadX + 0.1f, y + 3f, 0.045f, palette.Marking);
            Pad("StopLine", marks, routes, east + 0.4f, FacilityV3Layout.ExitLane.Y * c + 0.4f, east + 0.9f, FacilityV3Layout.ExitLane.YMax * c, 0.045f, palette.Marking);
            Pad("KerbWest", marks, routes, west - KerbWidth, north, west, south, KerbHeight, palette.Concrete);
            Pad("KerbEastNorth", marks, routes, east, north, east + KerbWidth, gateTop - 4f, KerbHeight, palette.Concrete);
            Pad("KerbEastGate", marks, routes, east, gateBottom + 4f, east + KerbWidth, streetNorth, KerbHeight, palette.Concrete);
            Pad("KerbEastSouth", marks, routes, east, streetSouth, east + KerbWidth, south, KerbHeight, palette.Concrete);
            Pad("KerbGateNorth", marks, routes, east + KerbWidth, gateTop - 4f - KerbWidth, routes.GateX, gateTop - 4f, KerbHeight, palette.Concrete);
            Pad("KerbGateSouth", marks, routes, east + KerbWidth, gateBottom + 4f, routes.GateX, gateBottom + 4f + KerbWidth, KerbHeight, palette.Concrete);
            SideStreet(marks, routes, east, palette);
            MergeInto(marks, root);
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                MarkStatic(child.gameObject);
        }

        /// <summary>
        /// The side street along the south fence (<see cref="FacilitySurroundings"/>): the main road's asphalt from its east
        /// edge to the end of the grass, a dashed centre line and a footway on each side. Nothing drives on it.
        /// </summary>
        static void SideStreet(Transform parent, FacilityYardRoutes routes, float from, Palette palette)
        {
            var to = routes.PlotWidth + GroundMargin;
            var north = FacilitySurroundings.StreetNorth;
            var south = FacilitySurroundings.StreetSouth;
            var foot = FacilitySurroundings.FootwayWidth;
            GameObject Strip(string name, float x0, float y0, float x1, float y1, float height, Material material)
            {
                return Sheet(name, parent, routes, new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), new Vector2(x1 - x0, y1 - y0), 0f, height, material);
            }

            Textured(Strip("SideStreet", from, north, to, south, 0.03f, palette.Road));
            Textured(Strip("FootwayNorth", from, north - foot, to, north, 0.034f, palette.Footway));
            Textured(Strip("FootwaySouth", from, south, to, south + foot, 0.034f, palette.Footway));
            for (var x = from + 4f; x < to - 3f; x += 7f)
                Strip("StreetDash", x, (north + south) * 0.5f - 0.1f, x + 2.6f, (north + south) * 0.5f + 0.1f, 0.04f, palette.PlaceLine);
        }

        const float KerbWidth = 0.35f;
        const float KerbHeight = 0.14f;

        /// <summary>Cars that can be on the main road at once.</summary>
        public const int RoadCars = 2;

        /// <summary>The root of the cars that pass on the main road (<see cref="FacilityRoadTraffic"/>).</summary>
        public const string RoadTrafficName = "RoadTraffic";

        /// <summary>The passing cars: our own low-poly car (<see cref="FacilityModelBlueprints.RoadCar"/>) in two paints, hidden until they drive.</summary>
        static void CreateRoadTraffic(FacilityTruckLoopDriver truckLoop, Palette palette)
        {
            var root = new GameObject(RoadTrafficName).transform;
            var routes = Routes;
            var cars = new Transform[RoadCars];
            for (var i = 0; i < cars.Length; i++)
            {
                var car = BakedCar("Car " + (i + 1), (i & 1) == 0 ? palette.DecorBlue : palette.Trailer, palette);
                car.SetParent(root, false);
                // The model's front is −Z; the cars drive north (+Z), straight on: the camera only ever sees one side.
                car.SetPositionAndRotation(routes.ToWorld(new Vector2(routes.CarLaneX, FacilityPassingCars.StartY)), Quaternion.Euler(0f, 180f, 0f));
                FacilityUnseenFaces.StripAlone(car.gameObject);
                car.gameObject.SetActive(false);
                cars[i] = car;
            }

            root.gameObject.AddComponent<FacilityRoadTraffic>().Configure(truckLoop, cars);
        }

        /// <summary>One car as one renderer: the blueprint's parts merged into a submesh per material. The mesh lives in the scene file.</summary>
        static Transform BakedCar(string name, Material paint, Palette palette)
        {
            var model = FacilityModelBuilder.Instantiate(FacilityModelBlueprints.RoadCar(), new Dictionary<string, Material>
            {
                { FacilityModelBlueprints.Cab, paint },
                { FacilityModelBlueprints.Glass, palette.Glass },
                { FacilityModelBlueprints.Rubber, palette.Rubber },
                { FacilityModelBlueprints.Lamp, palette.DockLight },
                { FacilityModelBlueprints.TailLamp, palette.Barrier }
            });
            var pieces = new List<Mesh>();
            try
            {
                var parts = new Dictionary<Material, List<CombineInstance>>();
                var order = new List<Material>();
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var source = renderer.GetComponent<MeshFilter>().sharedMesh;
                    var used = renderer.sharedMaterials;
                    for (var sub = 0; sub < source.subMeshCount; sub++)
                    {
                        var material = used[Mathf.Min(sub, used.Length - 1)];
                        if (!parts.TryGetValue(material, out var list))
                        {
                            list = new List<CombineInstance>();
                            parts.Add(material, list);
                            order.Add(material);
                        }

                        list.Add(new CombineInstance { mesh = source, subMeshIndex = sub, transform = renderer.transform.localToWorldMatrix });
                    }
                }

                var whole = new CombineInstance[order.Count];
                for (var i = 0; i < order.Count; i++)
                {
                    var piece = new Mesh();
                    piece.CombineMeshes(parts[order[i]].ToArray(), mergeSubMeshes: true, useMatrices: true);
                    pieces.Add(piece);
                    whole[i] = new CombineInstance { mesh = piece, transform = Matrix4x4.identity };
                }

                var mesh = new Mesh { name = name };
                mesh.CombineMeshes(whole, mergeSubMeshes: false, useMatrices: true);
                mesh.RecalculateBounds();
                var car = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                car.GetComponent<MeshFilter>().sharedMesh = mesh;
                car.GetComponent<MeshRenderer>().sharedMaterials = order.ToArray();
                car.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                return car.transform;
            }
            finally
            {
                foreach (var piece in pieces)
                    UnityEngine.Object.DestroyImmediate(piece);
                UnityEngine.Object.DestroyImmediate(model);
            }
        }

        /// <summary>
        /// The wire fence on the plot edge (a low kerb with <see cref="FenceWire"/> on it) with its opening at the gate, the two barrier posts with their arms (down across their
        /// lanes; <see cref="FacilityGateBarriers"/> raises them for the trucks) and the security booth just inside the gate
        /// beside the exit barrier (<see cref="FacilityYardScenery"/>). The arms move, so they are not static.
        /// </summary>
        static Transform CreateFence(Palette palette, out Transform entryArm, out Transform exitArm)
        {
            entryArm = null;
            exitArm = null;
            var root = new GameObject(FenceName).transform;
            var routes = Routes;
            var c = routes.Layout.CellSize;
            var boothModel = false;
            for (var i = 0; i < FacilityYardScenery.Count; i++)
            {
                Bounds(FacilityYardScenery.Box(i, c), out var min, out var max);
                if (i == FacilityYardScenery.BoothIndex)
                {
                    // The booth from its model slot (13 December), standing on its footprint; primitives without a kit.
                    var anchor = new GameObject(PieceName(i)).transform;
                    anchor.SetParent(root, false);
                    anchor.position = routes.ToWorld(FacilityYardScenery.Box(i, c).Center);
                    boothModel = PlaceStatic(palette, FacilityModelKit.Booth, anchor, FacilityModelKit.BoothCenter, FacilityModelKit.BoothSize) != null;
                    if (boothModel)
                        continue;
                    UnityEngine.Object.DestroyImmediate(anchor.gameObject);
                }

                var post = i == FacilityYardScenery.EntryBarrierIndex || i == FacilityYardScenery.ExitBarrierIndex;
                var wire = i != FacilityYardScenery.BoothIndex && !post;
                var height = i == FacilityYardScenery.BoothIndex ? 2.6f : post ? 1.2f : FenceKerb;
                var material = i == FacilityYardScenery.BoothIndex ? palette.Wall : post ? palette.Safety : palette.Fence;
                var piece = Pad(PieceName(i), root, routes, min.x, min.y, max.x, max.y, height, material);
                if (wire)
                {
                    FenceWire(PieceName(i) + "Wire", root, routes, FacilityYardScenery.Box(i, c), palette.FenceWire);
                    continue;
                }

                piece.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                if (post)
                {
                    var entry = i == FacilityYardScenery.EntryBarrierIndex;
                    var arm = BarrierArm(entry ? EntryBarrierArmName : ExitBarrierArmName, root, routes, entry, palette);
                    if (entry)
                        entryArm = arm;
                    else
                        exitArm = arm;
                }
            }

            if (!boothModel)
            {
                // The booth without a kit: a window band facing the lanes, a door on its east side and an overhanging roof.
                Bounds(FacilityYardScenery.Box(FacilityYardScenery.BoothIndex, c), out var boothMin, out var boothMax);
                Pad("BoothWindow", root, routes, boothMin.x + 0.2f, boothMin.y - 0.03f, boothMax.x - 0.2f, boothMin.y + 0.03f, 0f, palette.Glass);
                Lift(root.Find("BoothWindow"), 1.75f, 0.8f);
                Pad("BoothDoor", root, routes, boothMax.x - 0.03f, boothMin.y + 0.4f, boothMax.x + 0.03f, boothMax.y - 0.4f, 0f, palette.DockDoor);
                Lift(root.Find("BoothDoor"), 1.05f, 2.1f);
                Pad("BoothRoof", root, routes, boothMin.x - 0.3f, boothMin.y - 0.3f, boothMax.x + 0.3f, boothMax.y + 0.3f, 0f, palette.Roof);
                Lift(root.Find("BoothRoof"), 2.75f, 0.3f);
            }
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (!IsUnder(child, entryArm) && !IsUnder(child, exitArm))
                    MarkStatic(child.gameObject);
            }

            return root;
        }

        /// <summary>The fence: a low kerb with wire on it up to <see cref="FenceTop"/>, metres.</summary>
        const float FenceKerb = 0.25f;
        public const float FenceTop = 1.9f;

        /// <summary>
        /// The wire of one side of the fence: an upright sheet along the piece's long axis with a whole number of panels on
        /// it, one metre of picture per metre of fence. Its normals point up, so the wire is equally bright on every side.
        /// </summary>
        static void FenceWire(string name, Transform parent, FacilityYardRoutes routes, FacilityYardBox box, Material material)
        {
            var half = box.HalfExtents;
            var along = half.x > half.y ? new Vector2(half.x, 0f) : new Vector2(0f, half.y);
            var from = routes.ToWorld(box.Center - along);
            var to = routes.ToWorld(box.Center + along);
            var panels = Mathf.Max(1, Mathf.RoundToInt(along.magnitude * 2f / FencePanel));
            var bottom = Vector3.up * FenceKerb;
            var top = Vector3.up * FenceTop;
            var mesh = new Mesh
            {
                name = name,
                vertices = new[] { from + bottom, from + top, to + top, to + bottom },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(panels, 1f), new Vector2(panels, 0f) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateBounds();
            var sheet = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            sheet.transform.SetParent(parent, false);
            sheet.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = sheet.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        public const string EntryBarrierArmName = "BarrierArm";
        public const string ExitBarrierArmName = "ExitBarrierArm";

        /// <summary>Red and white stripes along a barrier arm.</summary>
        public const int BarrierStripes = 5;

        /// <summary>
        /// A barrier arm: a pivot on top of its post (<see cref="FacilityGateBarriers.Pivot"/>) turned down across its lane,
        /// with the boom along the pivot's local +Z in red and white stripes and a small counterweight behind the pivot.
        /// </summary>
        static Transform BarrierArm(string name, Transform parent, FacilityYardRoutes routes, bool entry, Palette palette)
        {
            var c = routes.Layout.CellSize;
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.SetPositionAndRotation(
                routes.ToWorld(FacilityGateBarriers.Pivot(entry, c), FacilityGateBarriers.PivotHeight),
                FacilityGateBarriers.ArmRotation(entry, 0f));
            var length = FacilityGateBarriers.ArmLength(entry, c);
            var stripe = length / BarrierStripes;
            for (var i = 0; i < BarrierStripes; i++)
            {
                Block("Boom" + (i + 1), PrimitiveType.Cube, pivot, new Vector3(0f, 0f, stripe * (i + 0.5f)), new Vector3(0.12f, 0.12f, stripe), (i & 1) == 0 ? palette.Barrier : palette.Marking, isStatic: false, castShadows: true);
            }

            Block("Counterweight", PrimitiveType.Cube, pivot, new Vector3(0f, 0f, -0.35f), new Vector3(0.22f, 0.22f, 0.5f), palette.Machine, isStatic: false, castShadows: false);
            return pivot;
        }

        static bool IsUnder(Transform child, Transform ancestor)
        {
            return ancestor != null && (child == ancestor || child.IsChildOf(ancestor));
        }

        /// <summary>The gate barriers' driver on the fence root: raises the arms for the yard's trucks.</summary>
        static FacilityGateBarriers CreateGateBarriers(Transform fence, Transform entryArm, Transform exitArm, FacilityTruckLoopDriver driver)
        {
            var barriers = fence.gameObject.AddComponent<FacilityGateBarriers>();
            barriers.Configure(driver, entryArm, exitArm, FacilityPlotLayout.DefaultCellSize);
            EditorUtility.SetDirty(barriers);
            return barriers;
        }

        /// <summary>Raises a flat pad to a block of <paramref name="height"/> centred at <paramref name="centerY"/>.</summary>
        static void Lift(Transform piece, float centerY, float height)
        {
            piece.position = new Vector3(piece.position.x, centerY, piece.position.z);
            piece.localScale = new Vector3(piece.localScale.x, height, piece.localScale.z);
        }

        static void Bounds(FacilityYardBox box, out Vector2 min, out Vector2 max)
        {
            var half = box.HalfExtents;
            min = box.Center - half;
            max = box.Center + half;
        }

        static string PieceName(int index)
        {
            switch (index)
            {
                case 0:
                    return "FenceNorth";
                case 1:
                    return "FenceEast";
                case 2:
                    return "FenceSouth";
                case 3:
                    return "FenceWestNorth";
                case 4:
                    return "FenceWestSouth";
                case FacilityYardScenery.EntryBarrierIndex:
                    return "BarrierPost";
                case FacilityYardScenery.ExitBarrierIndex:
                    return "ExitBarrierPost";
                default:
                    return "Booth";
            }
        }

        /// <summary>
        /// The static decor (<see cref="FacilityYardDecor"/>), batched: tree clusters outside the fence, the white-lined
        /// parking lot in the west yard with trucks and trailers of other companies, pallet stacks, the containers and empty
        /// trailers of the east margin, the guard by the booth, and the quarter round the plot
        /// (<see cref="FacilitySurroundings"/>: neighbours' depots and street lamps). Nothing here moves or has logic.
        /// </summary>
        static void CreateDecor(Palette palette)
        {
            var root = new GameObject(DecorName).transform;
            var routes = Routes;

            var trees = new GameObject("Trees").transform;
            trees.SetParent(root, false);
            if (palette.Plants != null)
                PaintedTrees(trees, routes, palette.Plants);
            else
            {
                for (var i = 0; i < FacilityYardDecor.TreeCount; i++)
                    Tree(trees, routes, FacilityYardDecor.Tree(i), palette);
            }

            var lot = new GameObject("ParkingLot").transform;
            lot.SetParent(root, false);
            for (var i = 0; i <= FacilityYardDecor.LotPlaces; i++)
            {
                var x = FacilityYardDecor.LotLineX(i);
                Pad("LotLine", lot, routes, x - 0.08f, FacilityYardDecor.LotNorth, x + 0.08f, FacilityYardDecor.LotSouth, 0.045f, palette.Marking);
            }

            Pad("LotBackLine", lot, routes, FacilityYardDecor.LotLineX(0) - 0.08f, FacilityYardDecor.LotNorth - 0.16f, FacilityYardDecor.LotLineX(FacilityYardDecor.LotPlaces) + 0.08f, FacilityYardDecor.LotNorth, 0.045f, palette.Marking);

            var vehicles = new GameObject("ParkedVehicles").transform;
            vehicles.SetParent(root, false);
            for (var i = 0; i < FacilityYardDecor.VehicleCount; i++)
                DecorVehicle(vehicles, routes, FacilityYardDecor.Vehicle(i), palette);

            var pallets = new GameObject("PalletStacks").transform;
            pallets.SetParent(root, false);
            for (var i = 0; i < FacilityYardDecor.PalletStackCount; i++)
                PalletStack(pallets, routes, FacilityYardDecor.PalletStack(i), palette);

            var containers = Group(ContainersName, root);
            for (var i = 0; i < FacilityYardDecor.ContainerCount; i++)
            {
                var data = FacilityYardDecor.Container(i);
                Scenery("Container", containers, FacilityModelBlueprints.Container(), routes.ToWorld(data.Center, data.Level * FacilityYardDecor.ContainerHeight), Quaternion.identity, new Dictionary<string, Material>
                {
                    { FacilityModelBlueprints.Cab, ContainerPaint(data.Livery, palette) },
                    { FacilityPaint.BoxTint, palette.Painted(ContainerPaint(data.Livery, palette)) },
                    { FacilityModelBlueprints.Machine, palette.Machine },
                    { FacilityModelBlueprints.Marking, palette.DecorGrey }
                });
            }

            var trailers = Group(EmptyTrailersName, root);
            for (var i = 0; i < FacilityYardDecor.EmptyTrailerCount; i++)
            {
                Scenery("EmptyTrailer", trailers, FacilityModelBlueprints.FlatTrailer(), routes.ToWorld(FacilityYardDecor.EmptyTrailer(i)), Quaternion.identity, new Dictionary<string, Material>
                {
                    { FacilityModelBlueprints.Machine, palette.Machine },
                    { FacilityModelBlueprints.Wood, palette.Deck },
                    { FacilityModelBlueprints.Rubber, palette.Rubber },
                    { FacilityModelBlueprints.TailLamp, palette.Barrier },
                    { FacilityPaint.Plain, palette.Paint },
                    { FacilityPaint.BoxTint, palette.PaintedGrey }
                });
            }

            var quarter = Group(QuarterName, root);
            CreateQuarter(quarter, routes, palette);

            var guard = Worker("Guard", root, palette, out _, isStatic: true);
            guard.position = routes.ToWorld(FacilityYardDecor.GuardSpot(routes.Layout.CellSize));
            guard.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

            // Trees, parked vehicles and pallet stacks never move: one renderer per material and shadow mode instead of
            // one per box keeps the scene inside the renderer budget (docs/design/performans-butcesi.md). The items stay
            // as empty markers where they stand.
            var merged = new GameObject(MergedDecorName).transform;
            merged.SetParent(root, false);
            MergeStatic(trees, merged);
            MergeStatic(vehicles, merged);
            MergeStatic(pallets, merged);
            MergeStatic(containers, merged);
            MergeStatic(trailers, merged);
            MergeStatic(quarter, merged);

            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                MarkStatic(child.gameObject);
        }

        /// <summary>Decor children: the east margin's containers and empty trailers, and the quarter round the plot.</summary>
        public const string ContainersName = "Containers";
        public const string EmptyTrailersName = "EmptyTrailers";
        public const string QuarterName = "Quarter";

        static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>One of our low-poly models that is not a model slot, standing at a world position; the caller merges it.</summary>
        static void Scenery(string name, Transform parent, FacilityModelBlueprint blueprint, Vector3 position, Quaternion rotation, IReadOnlyDictionary<string, Material> materials)
        {
            var anchor = Group(name, parent);
            var model = FacilityModelBuilder.Instantiate(blueprint, materials);
            model.transform.SetParent(anchor, false);
            anchor.SetPositionAndRotation(position, rotation);
        }

        static Material ContainerPaint(int livery, Palette palette)
        {
            switch (livery % FacilityYardDecor.ContainerColors)
            {
                case 0: return palette.DecorBlue;
                case 1: return palette.DecorGreen;
                default: return palette.DepotWall;
            }
        }

        /// <summary>The neighbours' yards and depots, and the street lamps with their light on the ground (a soft surface, no light).</summary>
        static void CreateQuarter(Transform quarter, FacilityYardRoutes routes, Palette palette)
        {
            for (var i = 0; i < FacilitySurroundings.YardCount; i++)
            {
                var yard = FacilitySurroundings.Yard(i);
                var ground = Group("Yard", quarter);
                Textured(Sheet("Asphalt", ground, routes, new Vector2((yard.x + yard.z) * 0.5f, (yard.y + yard.w) * 0.5f), new Vector2(yard.z - yard.x, yard.w - yard.y), 0f, 0.02f, palette.Footway));
            }

            for (var i = 0; i < FacilitySurroundings.DepotCount; i++)
            {
                var depot = FacilitySurroundings.Depot(i);
                Scenery("Depot", quarter, FacilityModelBlueprints.Depot(depot.Size.x, depot.Size.y, depot.Eaves), routes.ToWorld(depot.Center), Quaternion.identity, new Dictionary<string, Material>
                {
                    { FacilityModelBlueprints.Wall, palette.DepotWall },
                    { FacilityModelBlueprints.Roof, palette.DepotRoof },
                    { FacilityModelBlueprints.Dark, palette.Glass },
                    { FacilityModelBlueprints.Window, palette.DepotWindow },
                    { FacilityPaint.DepotWallTint, palette.PaintedDepotWall },
                    { FacilityPaint.DepotRoofTint, palette.PaintedDepotRoof }
                });
            }

            for (var i = 0; i < FacilitySurroundings.LampCount; i++)
            {
                var lamp = FacilitySurroundings.Lamp(i);
                var toStreet = new Vector3(lamp.ToStreet.x, 0f, -lamp.ToStreet.y);
                Scenery("StreetLamp", quarter, FacilityModelBlueprints.StreetLamp(), routes.ToWorld(lamp.Foot), Quaternion.LookRotation(toStreet, Vector3.up), new Dictionary<string, Material>
                {
                    { FacilityModelBlueprints.Machine, palette.Machine },
                    { FacilityModelBlueprints.Lamp, palette.Trailer }
                });
                var light = Group("Light", quarter);
                Sheet("Light", light, routes, lamp.LightCenter, Vector2.one * FacilitySurroundings.LampLightSize, 0f, 0.06f, palette.StreetLight);
            }
        }

        /// <summary>
        /// The growth stages (24 December), all off: the Facility screen switches on what the player's deliveries opened
        /// (<see cref="FacilityGrowthView"/>). Each stage is its own object at its foot, so it can rise from there, with one
        /// renderer per material. Not batching-static: the appear effect scales them.
        /// </summary>
        static void CreateGrowth(Palette palette)
        {
            var root = new GameObject(FacilityGrowthView.ObjectName);
            var routes = Routes;
            var materials = new Dictionary<string, Material>
            {
                { FacilityModelBlueprints.Concrete, palette.Slab },
                { FacilityModelBlueprints.Marking, palette.Trailer },
                { FacilityModelBlueprints.Machine, palette.Machine },
                { FacilityModelBlueprints.Roof, palette.Roof },
                { FacilityModelBlueprints.Lamp, palette.DockLight },
                { FacilityModelBlueprints.Wood, palette.Wood },
                { FacilityModelBlueprints.Foliage, palette.Foliage },
                { FacilityModelBlueprints.Cloth, palette.Flag },
                { FacilityModelBlueprints.ClothBand, palette.DepotRoof },
                { FacilityModelBlueprints.Petals, palette.FlowerPink },
                { FacilityModelBlueprints.PetalsToo, palette.FlowerLilac },
                { FacilityModelBlueprints.Soil, palette.Deck },
                { FacilityModelBlueprints.Panel, palette.Glass }
            };
            var stages = new Transform[FacilityGrowth.StageCount];
            for (var i = 0; i < stages.Length; i++)
            {
                FacilityGrowthLayout.Place(i + 1, out var center, out _, out var foot, out _);
                var parts = Group("Parts", null);
                GrowthParts(i + 1, parts, routes, materials, palette);
                // It stands one way for good, so what the camera never sees goes at once.
                FacilityUnseenFaces.StripModel(parts.gameObject, FacilityUnseenFaces.ToCamera);
                var stage = Group("Stage " + (i + 1), root.transform);
                stage.position = routes.ToWorld(center, foot);
                MergeStatic(parts, stage);
                UnityEngine.Object.DestroyImmediate(parts.gameObject);
                stage.gameObject.SetActive(false);
                stages[i] = stage;
            }

            root.AddComponent<FacilityGrowthView>().Configure(stages);
        }

        /// <summary>
        /// The truck waiting at the gate in a facility moment, off: the moment marks copy it (<see cref="FacilityMomentView"/>).
        /// Up to three wait at once, always facing the gate, so this one has only the faces the camera and the sun reach
        /// instead of a whole truck's (24 December).
        /// </summary>
        static void CreateMomentTruck(Palette palette)
        {
            var root = new GameObject(FacilityMomentView.TruckTemplateName);
            var parts = Group("Parts", null);
            var truck = Group("Truck", parts);
            var trailer = Group("Trailer", truck);
            var cab = Group("Cab", truck);
            cab.localPosition = FacilityModelKit.CabOffset;
            if (PlaceStatic(palette, FacilityModelKit.CurtainTrailer, trailer, FacilityModelKit.TrailerCenter, FacilityModelKit.TrailerSize) == null)
                TrailerBlocks(trailer, palette.Trailer, palette, isStatic: false);
            if (PlaceStatic(palette, FacilityModelKit.TruckCab, cab, FacilityModelKit.CabCenter, FacilityModelKit.CabSize) == null)
                CabBlocks(cab, palette.Cab, palette, isStatic: false);
            MergeStatic(parts, root.transform);
            UnityEngine.Object.DestroyImmediate(parts.gameObject);
            FacilityUnseenFaces.StripAlone(root);
            root.SetActive(false);
        }

        /// <summary>
        /// The pallet and the forklift of the facility moments, off, for the marks to copy: one mesh each. The pallet is seen
        /// from every side as it is lifted; the forklift always faces the yard, so it has only the faces the camera and the sun
        /// reach, and a beacon of its own that flashes.
        /// </summary>
        static void CreateMomentThings(Palette palette)
        {
            var pallet = new GameObject(FacilityMomentView.PalletTemplateName);
            var stack = Group("Parts", null);
            if (PlaceStatic(palette, FacilityModelKit.Pallet, stack, FacilityModelKit.PalletCenter, FacilityModelKit.PalletSize) == null)
            {
                Block("Base", PrimitiveType.Cube, stack, new Vector3(0f, 0.09f, 0f), new Vector3(1.1f, 0.13f, 1.1f), palette.Wood, isStatic: false);
                Block("Load", PrimitiveType.Cube, stack, new Vector3(0f, 0.53f, 0f), new Vector3(1f, 0.75f, 1f), palette.Cargo, isStatic: false);
            }

            MergeStatic(stack, pallet.transform);
            UnityEngine.Object.DestroyImmediate(stack.gameObject);
            pallet.SetActive(false);

            var forklift = new GameObject(FacilityMomentView.ForkliftTemplateName);
            var body = Group("Parts", null);
            if (PlaceStatic(palette, FacilityModelKit.Forklift, body, FacilityModelKit.ForkliftCenter, FacilityModelKit.ForkliftSize) == null)
                ForkliftBlocks(body, palette);
            Block("Backrest", PrimitiveType.Cube, body, new Vector3(0f, 0.55f, -0.62f), new Vector3(1f, 0.8f, 0.06f), palette.Rubber, isStatic: false);
            Block("TineLeft", PrimitiveType.Cube, body, new Vector3(-0.3f, 0.15f, -1.17f), new Vector3(0.14f, 0.05f, 1.1f), palette.Rubber, isStatic: false);
            Block("TineRight", PrimitiveType.Cube, body, new Vector3(0.3f, 0.15f, -1.17f), new Vector3(0.14f, 0.05f, 1.1f), palette.Rubber, isStatic: false);
            MergeStatic(body, forklift.transform);
            UnityEngine.Object.DestroyImmediate(body.gameObject);
            FacilityUnseenFaces.StripAlone(forklift);
            Block(FacilityMomentView.BeaconName, PrimitiveType.Cube, forklift.transform, new Vector3(0f, 2.3f, 0.85f), new Vector3(0.3f, 0.26f, 0.3f), palette.DockLight, isStatic: false, castShadows: false);
            forklift.SetActive(false);
        }

        static void GrowthParts(int stage, Transform parts, FacilityYardRoutes routes, IReadOnlyDictionary<string, Material> materials, Palette palette)
        {
            switch (stage)
            {
                case FacilityGrowthLayout.Flag:
                    Scenery("Flag", parts, FacilityModelBlueprints.GrowthFlag(), routes.ToWorld(FacilityGrowthLayout.FlagFoot), Quaternion.identity, materials);
                    return;
                case FacilityGrowthLayout.Garden:
                    if (palette.Plants != null)
                    {
                        PaintedGarden(parts, routes, palette.Plants);
                        return;
                    }

                    for (var i = 0; i < FacilityGrowthLayout.Shrubs; i++)
                    {
                        Scenery("Shrub", parts, FacilityModelBlueprints.GrowthShrub(), routes.ToWorld(FacilityGrowthLayout.Shrub(i)), Quaternion.Euler(0f, 23f * i, 0f), materials);
                        if (i + 1 < FacilityGrowthLayout.Shrubs)
                            Scenery("Bed", parts, FacilityModelBlueprints.GrowthBed(), routes.ToWorld(FacilityGrowthLayout.Bed(i)), Quaternion.identity, materials);
                    }

                    return;
                case FacilityGrowthLayout.Entrance:
                    FacilityGrowthLayout.Place(stage, out var gate, out _, out _, out _);
                    Scenery("Gate", parts, FacilityModelBlueprints.GrowthGate(), routes.ToWorld(gate), Quaternion.identity, materials);
                    for (var i = 0; i < FacilityGrowthLayout.LaneLamps; i++)
                    {
                        var lamp = FacilityGrowthLayout.LaneLamp(i);
                        Scenery("LaneLamp", parts, FacilityModelBlueprints.GrowthLaneLamp(), routes.ToWorld(lamp), Quaternion.identity, materials);
                        Sheet("Light", Group("Light", parts), routes, lamp, Vector2.one * 5f, 0f, 0.07f, palette.StreetLight).isStatic = false;
                    }

                    return;
                case FacilityGrowthLayout.RestCorner:
                    FacilityGrowthLayout.Place(stage, out var rest, out _, out _, out _);
                    // Its open side to the south, towards the camera.
                    Scenery("RestCorner", parts, FacilityModelBlueprints.GrowthRestCorner(), routes.ToWorld(rest), Quaternion.Euler(0f, 270f, 0f), materials);
                    return;
                default:
                    // On the roof's south slope, turned with it, clear of the skylights near the ridge.
                    FacilityGrowthLayout.Place(stage, out var building, out var half, out _, out _);
                    var eaves = FacilityStructureModels.WarehouseHeight - 0.5f;
                    var depth = half.y + 0.3f;
                    var rise = FacilityStructureModels.WarehouseHeight + 0.4f - eaves;
                    const float fromRidge = 5.6f;
                    Scenery("Solar", parts, FacilityModelBlueprints.GrowthSolar(),
                        routes.ToWorld(building + new Vector2(0f, fromRidge), eaves + rise * (1f - fromRidge / depth) + 0.03f),
                        Quaternion.Euler(-Mathf.Atan2(rise, depth) * Mathf.Rad2Deg, 0f, 0f), materials);
                    return;
            }
        }

        /// <summary>
        /// The garden as painted pictures: at every shrub's place a small group of two or three of different heights, between
        /// them loose drifts of flowers in dug earth, none in line with the next. All of it stays inside the garden's strip.
        /// </summary>
        static void PaintedGarden(Transform parts, FacilityYardRoutes routes, Material plants)
        {
            var standing = new List<(float Near, Action Draw)>();
            void Plant(FacilityPlants.Cell cell, Vector2 at, float scale, float radius, int seed)
            {
                var foot = routes.ToWorld(at);
                TreeTone(at, (seed & 1) == 1, FacilityPlants.Rnd(seed, 5, 41), out var low, out var high);
                if (radius > 0f)
                    FacilityPlants.Shadow(parts, plants, foot, radius, 0.35f * scale, 0.8f);
                standing.Add((FacilityPlants.Nearness(foot), () => FacilityPlants.Card(parts, plants, cell, foot, scale, low, high)));
            }

            for (var i = 0; i + 1 < FacilityGrowthLayout.Shrubs; i++)
            {
                var bed = FacilityGrowthLayout.Bed(i) + new Vector2((FacilityPlants.Rnd(i, 1, 47) - 0.5f) * 0.9f, (FacilityPlants.Rnd(i, 2, 47) - 0.5f) * 0.34f);
                FacilityPlants.Earth(parts, plants, routes.ToWorld(bed), new Vector2(3.1f + 0.5f * FacilityPlants.Rnd(i, 3, 47), 1.12f));
            }

            for (var i = 0; i < FacilityGrowthLayout.Shrubs; i++)
            {
                var at = FacilityGrowthLayout.Shrub(i);
                var size = FacilityPlants.Rnd(i, 1, 53);
                var side = FacilityPlants.Rnd(i, 2, 53) > 0.5f ? 1f : -1f;
                Plant(FacilityPlants.Shrub(i % FacilityPlants.ShrubKinds), at + new Vector2(-0.12f * side, -0.18f), 0.92f + 0.24f * size, 0.66f, i * 3);
                Plant(FacilityPlants.Shrub((i + 1 + i / 4) % FacilityPlants.ShrubKinds), at + new Vector2(0.78f * side, 0.16f + 0.16f * size), 0.58f + 0.16f * size, 0.44f, i * 3 + 1);
                if (i % 3 != 1)
                    Plant(FacilityPlants.Shrub((i + 2) % FacilityPlants.ShrubKinds), at + new Vector2(-0.86f * side, 0.30f), 0.46f + 0.14f * (1f - size), 0.36f, i * 3 + 2);
                if (i + 1 == FacilityGrowthLayout.Shrubs)
                    break;
                var bed = FacilityGrowthLayout.Bed(i) + new Vector2((FacilityPlants.Rnd(i, 1, 47) - 0.5f) * 0.9f, (FacilityPlants.Rnd(i, 2, 47) - 0.5f) * 0.34f);
                Plant(FacilityPlants.Flowers((i * 3 + i / 4) % FacilityPlants.FlowerKinds), bed, 1.0f + 0.16f * FacilityPlants.Rnd(i, 4, 47), 0f, 100 + i);
            }

            standing.Sort((a, b) => a.Near.CompareTo(b.Near));
            foreach (var plant in standing)
                plant.Draw();
        }

        /// <summary>The Decor child that holds the merged static scenery.</summary>
        public const string MergedDecorName = "Merged";

        /// <summary>
        /// Bakes every mesh under <paramref name="group"/>'s items into one mesh per material and shadow mode, parented to
        /// <paramref name="target"/>, then removes the items' parts (models, slots, boxes) and keeps each item as an empty
        /// marker. The meshes go to <see cref="SceneMeshesPath"/>; they are regenerated with the scene, never hand-edited.
        /// </summary>
        static void MergeStatic(Transform group, Transform target)
        {
            var batches = new Dictionary<(Material, ShadowCastingMode), List<CombineInstance>>();
            var order = new List<(Material, ShadowCastingMode)>();
            foreach (var renderer in group.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                if (mesh == null)
                    continue;
                var materials = renderer.sharedMaterials;
                for (var sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var key = (materials[Mathf.Min(sub, materials.Length - 1)], renderer.shadowCastingMode);
                    if (!batches.TryGetValue(key, out var list))
                    {
                        list = new List<CombineInstance>();
                        batches.Add(key, list);
                        order.Add(key);
                    }

                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = renderer.transform.localToWorldMatrix });
                }
            }

            for (var i = 0; i < order.Count; i++)
            {
                var key = order[i];
                var part = new GameObject(group.name + "_" + (key.Item1 != null ? key.Item1.name : "None") + (key.Item2 == ShadowCastingMode.Off ? "_NoShadow" : ""));
                part.transform.SetParent(target, false);
                part.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var mesh = new Mesh { name = part.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(batches[key].ToArray(), mergeSubMeshes: true, useMatrices: true);
                mesh.RecalculateBounds();
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = key.Item1;
                renderer.shadowCastingMode = key.Item2;
            }

            foreach (Transform item in group)
            {
                for (var c = item.childCount - 1; c >= 0; c--)
                    UnityEngine.Object.DestroyImmediate(item.GetChild(c).gameObject);
                foreach (var component in item.GetComponents<Component>())
                {
                    if (!(component is Transform))
                        UnityEngine.Object.DestroyImmediate(component);
                }
            }
        }

        /// <summary>
        /// The yard's trees as painted pictures (<see cref="FacilityPlants"/>, 25 December), the farthest first: they are
        /// merged into one see-through mesh and must cover each other in that order. Each has its own height and tone, a navy
        /// shadow on the grass, and the street lamps' light on its side of the crown where one stands near.
        /// </summary>
        static void PaintedTrees(Transform parent, FacilityYardRoutes routes, Material plants)
        {
            var order = new List<int>();
            for (var i = 0; i < FacilityYardDecor.TreeCount; i++)
                order.Add(i);
            order.Sort((a, b) => FacilityPlants.Nearness(routes.ToWorld(FacilityYardDecor.Tree(a).Position))
                .CompareTo(FacilityPlants.Nearness(routes.ToWorld(FacilityYardDecor.Tree(b).Position))));
            foreach (var i in order)
            {
                var data = FacilityYardDecor.Tree(i);
                var foot = routes.ToWorld(data.Position);
                var tree = Group("Tree", parent);
                tree.position = foot;
                var pick = FacilityPlants.Rnd(i, 1, 23);
                var scale = data.Scale * (0.90f + 0.20f * pick);
                var radius = (data.Kind == FacilityTreeKind.Poplar ? 0.9f : 1.45f) * scale;
                FacilityPlants.Shadow(tree, plants, foot, radius, (data.Kind == FacilityTreeKind.Poplar ? 2.6f : 1.7f) * scale, 0.9f);
                TreeTone(data.Position, data.Dark, FacilityPlants.Rnd(i, 2, 29), out var low, out var high);
                FacilityPlants.Card(tree, plants, FacilityPlants.Tree(data.Kind, Mathf.FloorToInt(pick * 97f)), foot, scale, low, high);
            }
        }

        /// <summary>How far a street lamp still touches a crown, metres.</summary>
        const float LampReach = 14f;

        /// <summary>A plant's tone at its foot and at its top: one of two depths, a little warmer or cooler, brighter low down beside a street lamp.</summary>
        static void TreeTone(Vector2 at, bool dark, float pick, out Color low, out Color high)
        {
            var near = 0f;
            for (var i = 0; i < FacilitySurroundings.LampCount; i++)
                near = Mathf.Max(near, 1f - Vector2.Distance(at, FacilitySurroundings.Lamp(i).LightCenter) / LampReach);
            near = Mathf.SmoothStep(0f, 1f, near);
            var depth = dark ? 0.80f : 0.92f;
            var tone = new Color(depth * (0.94f + 0.12f * pick), depth, depth * (1.05f - 0.10f * pick));
            high = Color.Lerp(tone, new Color(1f, 1f, 1f), near * 0.6f);
            low = Color.Lerp(tone * 0.92f, Color.white, near);
            low.a = high.a = 1f;
        }

        /// <summary>
        /// A low-poly tree from its shape's model slot (round, conifer or poplar; 13 December), turned and scaled per tree,
        /// in one of two greens: our own and the generated models are repainted dark, a model from elsewhere keeps its look.
        /// </summary>
        static void Tree(Transform parent, FacilityYardRoutes routes, FacilityDecorTree data, Palette palette)
        {
            var tree = new GameObject("Tree").transform;
            tree.SetParent(parent, false);
            tree.position = routes.ToWorld(data.Position);
            tree.localScale = Vector3.one * data.Scale;
            tree.rotation = Quaternion.Euler(0f, data.Position.x * 37f % 90f, 0f);
            var slot = data.Slot;
            FacilityModelKit.TryGetBox(slot, out var center, out var size);
            var model = PlaceStatic(palette, slot, tree, center, size);
            if (model == null)
                TreeBlocks(tree, data.Kind, data.Dark ? palette.FoliageDark : palette.Foliage, palette, isStatic: true);
            else if (data.Dark)
                Repaint(model, palette.Kit.Get(slot), palette.Foliage, palette.FoliageDark, palette);
        }

        /// <summary>A tree's primitives standing on <paramref name="tree"/>: a trunk and a round crown, a two-tier conifer or a tall poplar.</summary>
        static void TreeBlocks(Transform tree, FacilityTreeKind kind, Material foliage, Palette palette, bool isStatic)
        {
            switch (kind)
            {
                case FacilityTreeKind.Conifer:
                    Block("Trunk", PrimitiveType.Cube, tree, new Vector3(0f, 1f, 0f), new Vector3(0.4f, 2f, 0.4f), palette.Wood, isStatic: isStatic, castShadows: true);
                    Block("CrownLow", PrimitiveType.Cube, tree, new Vector3(0f, 2.6f, 0f), new Vector3(2.6f, 1.8f, 2.6f), foliage, isStatic: isStatic, castShadows: true);
                    Block("CrownHigh", PrimitiveType.Cube, tree, new Vector3(0f, 4.1f, 0f), new Vector3(1.6f, 1.6f, 1.6f), foliage, isStatic: isStatic, castShadows: true);
                    return;
                case FacilityTreeKind.Poplar:
                    Block("Trunk", PrimitiveType.Cube, tree, new Vector3(0f, 0.75f, 0f), new Vector3(0.3f, 1.5f, 0.3f), palette.Wood, isStatic: isStatic, castShadows: true);
                    Block("Crown", PrimitiveType.Cube, tree, new Vector3(0f, 3.15f, 0f), new Vector3(1.6f, 3.7f, 1.6f), foliage, isStatic: isStatic, castShadows: true);
                    Block("CrownTop", PrimitiveType.Cube, tree, new Vector3(0f, 5.55f, 0f), new Vector3(1f, 1.1f, 1f), foliage, isStatic: isStatic, castShadows: true);
                    return;
                default:
                    Block("Trunk", PrimitiveType.Cube, tree, new Vector3(0f, 1f, 0f), new Vector3(0.4f, 2f, 0.4f), palette.Wood, isStatic: isStatic, castShadows: true);
                    Block("Crown", PrimitiveType.Cube, tree, new Vector3(0f, 3.1f, 0f), new Vector3(3f, 2.6f, 3f), foliage, isStatic: isStatic, castShadows: true);
                    return;
            }
        }

        /// <summary>
        /// The booth's primitives, booth-local (centred on its footprint): the walls, a window band facing the lanes (+Z),
        /// a door on its east side (+X) and an overhanging roof.
        /// </summary>
        static void BoothBlocks(Transform booth, Palette palette, bool isStatic)
        {
            var w = FacilityYardScenery.BoothWidth;
            var d = FacilityYardScenery.BoothDepth;
            var o = FacilityModelKit.BoothRoofOverhang;
            Block("Walls", PrimitiveType.Cube, booth, new Vector3(0f, 1.3f, 0f), new Vector3(w, 2.6f, d), palette.Wall, isStatic: isStatic, castShadows: true);
            Block("Window", PrimitiveType.Cube, booth, new Vector3(0f, 1.75f, d * 0.5f), new Vector3(w - 0.4f, 0.8f, 0.06f), palette.Glass, isStatic: isStatic, castShadows: false);
            Block("Door", PrimitiveType.Cube, booth, new Vector3(w * 0.5f, 1.05f, 0f), new Vector3(0.06f, 2.1f, d - 0.8f), palette.DockDoor, isStatic: isStatic, castShadows: false);
            Block("Roof", PrimitiveType.Cube, booth, new Vector3(0f, FacilityModelKit.BoothHeight - 0.15f, 0f), new Vector3(w + 2f * o, 0.3f, d + 2f * o), palette.Roof, isStatic: isStatic, castShadows: true);
        }

        /// <summary>A van's primitives, van-local (front −Z): the box body in <paramref name="paint"/>, the nose, windshield and wheels.</summary>
        static void VanBlocks(Transform van, Material paint, Palette palette, bool isStatic)
        {
            Block("Body", PrimitiveType.Cube, van, new Vector3(0f, 1.45f, 0.6f), new Vector3(2.1f, 2f, 4.4f), paint, isStatic: isStatic, castShadows: true);
            Block("Nose", PrimitiveType.Cube, van, new Vector3(0f, 0.95f, -2.2f), new Vector3(2f, 1f, 1.2f), paint, isStatic: isStatic, castShadows: true);
            Block("Windshield", PrimitiveType.Cube, van, new Vector3(0f, 1.9f, -1.63f), new Vector3(1.9f, 0.8f, 0.05f), palette.Glass, isStatic: isStatic, castShadows: false);
            Block("Wheels", PrimitiveType.Cube, van, new Vector3(0f, 0.35f, 0.1f), new Vector3(2f, 0.7f, 3.9f), palette.Rubber, isStatic: isStatic, castShadows: false);
        }

        /// <summary>
        /// A parked truck, lone trailer (box or curtain-sided) or van of another company, front south like the yard's trucks
        /// (local −Z), from the model slots and repainted in the company's colours: the root is the trailer's (or van's)
        /// centre.
        /// </summary>
        static void DecorVehicle(Transform parent, FacilityYardRoutes routes, FacilityDecorVehicle data, Palette palette)
        {
            DecorLivery(data.Livery, palette, out var cabMaterial, out var trailerMaterial);
            var vehicle = new GameObject(VehicleName(data.Kind)).transform;
            vehicle.SetParent(parent, false);
            vehicle.position = routes.ToWorld(data.Root);
            if (data.Kind == FacilityDecorVehicleKind.Van)
            {
                var van = new GameObject("Van").transform;
                van.SetParent(vehicle, false);
                var vanModel = PlaceStatic(palette, FacilityModelKit.Van, van, FacilityModelKit.VanCenter, FacilityModelKit.VanSize);
                if (vanModel == null)
                    VanBlocks(van, cabMaterial, palette, isStatic: true);
                else
                    RepaintParked(vanModel, palette.Kit.Get(FacilityModelKit.Van), cabMaterial, palette);
                return;
            }

            var trailer = new GameObject("Trailer").transform;
            trailer.SetParent(vehicle, false);
            var trailerSlot = data.Curtain ? FacilityModelKit.CurtainTrailer : FacilityModelKit.Trailer;
            var trailerModel = PlaceStatic(palette, trailerSlot, trailer, FacilityModelKit.TrailerCenter, FacilityModelKit.TrailerSize);
            if (trailerModel == null)
            {
                TrailerBlocks(trailer, trailerMaterial, palette, isStatic: true);
                Block("TrailerAxles", PrimitiveType.Cube, trailer, new Vector3(0f, 0.5f, 3.7f), new Vector3(2.4f, 1f, 2.6f), palette.Rubber, castShadows: false);
            }
            else
            {
                Repaint(trailerModel, palette.Kit.Get(trailerSlot), palette.Trailer, trailerMaterial, palette);
            }

            if (data.HasCab)
            {
                var cab = new GameObject("Cab").transform;
                cab.SetParent(vehicle, false);
                cab.localPosition = FacilityModelKit.CabOffset;
                var cabModel = PlaceStatic(palette, FacilityModelKit.TruckCab, cab, FacilityModelKit.CabCenter, FacilityModelKit.CabSize);
                if (cabModel == null)
                {
                    CabBlocks(cab, cabMaterial, palette, isStatic: true);
                    Block("CabWheels", PrimitiveType.Cube, cab, new Vector3(0f, 0.5f, 1.2f), new Vector3(2.4f, 1f, 4f), palette.Rubber, castShadows: false);
                }
                else
                {
                    RepaintParked(cabModel, palette.Kit.Get(FacilityModelKit.TruckCab), cabMaterial, palette);
                }
            }
            else
            {
                Block("LandingLegs", PrimitiveType.Cube, vehicle, new Vector3(0f, 0.6f, -4.2f), new Vector3(2f, 1.2f, 0.2f), palette.Machine, castShadows: false);
            }
        }

        static string VehicleName(FacilityDecorVehicleKind kind)
        {
            switch (kind)
            {
                case FacilityDecorVehicleKind.Truck: return "ParkedTruck";
                case FacilityDecorVehicleKind.Van: return "ParkedVan";
                default: return "ParkedTrailer";
            }
        }

        /// <summary>Places a slot's model as batched scenery (static flags on, no play-time swap), or returns null for primitives.</summary>
        static Transform PlaceStatic(Palette palette, string slot, Transform anchor, Vector3 center, Vector3 size, bool castShadows = true)
        {
            var model = FacilityModelSlot.Place(palette.Kit, slot, anchor, center, size, castShadows, isStatic: true);
            if (model != null)
                MarkStaticTree(model);
            return model;
        }

        /// <summary>A parked truck or van of another company: its own paint, and its headlights off.</summary>
        static void RepaintParked(Transform model, GameObject prefab, Material paint, Palette palette)
        {
            Repaint(model, prefab, palette.Cab, paint, palette);
            Repaint(model, prefab, palette.DockLight, palette.Glass, palette);
        }

        /// <summary>
        /// Gives a parked vehicle of another company its own colours: on a generated default model or one of our own
        /// low-poly models (<see cref="FacilityModelBuilder"/>, several materials per renderer), every material slot in the
        /// player's paint (<paramref name="from"/>) takes <paramref name="to"/>. A model from elsewhere keeps its own look.
        /// </summary>
        static void Repaint(Transform model, GameObject prefab, Material from, Material to, Palette palette)
        {
            var painted = palette.Painted(from);
            var paintedTo = palette.Painted(to) ?? to;
            if (model == null || from == to || !(FacilityModelKitSetup.IsGenerated(prefab) || FacilityModelBuilder.IsBuilt(prefab)))
                return;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    var paint = materials[i] == from ? to : materials[i] != null && materials[i] == painted ? paintedTo : null;
                    if (paint != null)
                    {
                        materials[i] = paint;
                        changed = true;
                    }
                }

                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        /// <summary>The cab and trailer colours of decor livery <paramref name="livery"/>.</summary>
        static void DecorLivery(int livery, Palette palette, out Material cab, out Material trailer)
        {
            switch (livery % FacilityYardDecor.LiveryCount)
            {
                case 0:
                    cab = palette.DecorBlue;
                    trailer = palette.Trailer;
                    return;
                case 1:
                    cab = palette.DecorGrey;
                    trailer = palette.DecorGreen;
                    return;
                case 2:
                    cab = palette.Trailer;
                    trailer = palette.DecorBlue;
                    return;
                case 3:
                    cab = palette.DecorGreen;
                    trailer = palette.DecorGrey;
                    return;
                default:
                    // A courier's yellow van (its trailer colour is unused).
                    cab = palette.Safety;
                    trailer = palette.DecorGrey;
                    return;
            }
        }

        static void PalletStack(Transform parent, FacilityYardRoutes routes, FacilityPalletStack data, Palette palette)
        {
            var stack = new GameObject("PalletStack").transform;
            stack.SetParent(parent, false);
            stack.position = routes.ToWorld(data.Center);
            var size = FacilityYardDecor.PalletHalfSize * 2f;
            for (var layer = 0; layer < data.Layers; layer++)
            {
                var anchor = new GameObject("Layer" + layer).transform;
                anchor.SetParent(stack, false);
                anchor.localPosition = new Vector3(0f, layer * FacilityYardDecor.PalletLayerHeight, 0f);
                if (PlaceStatic(palette, FacilityModelKit.Pallet, anchor, FacilityModelKit.PalletCenter, FacilityModelKit.PalletSize) == null)
                    PalletBlocks(anchor, palette, size);
            }
        }

        /// <summary>One loaded pallet of boxes standing on its anchor (pallet, load and strap), <paramref name="size"/> metres square.</summary>
        static void PalletBlocks(Transform parent, Palette palette, float size)
        {
            Block("Pallet", PrimitiveType.Cube, parent, new Vector3(0f, 0.07f, 0f), new Vector3(size, 0.14f, size), palette.Wood, isStatic: false, castShadows: false);
            Block("Load", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, 0f), new Vector3(size - 0.1f, 0.84f, size - 0.1f), palette.Cargo, isStatic: false, castShadows: true);
            Block("Strap", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, 0f), new Vector3(0.08f, 0.86f, size - 0.08f), palette.Machine, isStatic: false, castShadows: false);
        }

        /// <summary>
        /// The walking yard workers (<see cref="FacilityWorkers"/>), one per <see cref="FacilityYardDecor"/> worker, each
        /// a few boxes: legs, hi-vis vest, head and hard hat. They move, so they are not static.
        /// </summary>
        static FacilityWorkers CreateWorkers(Palette palette)
        {
            var root = new GameObject(WorkersName);
            var walkers = new Transform[FacilityYardDecor.WorkerCount];
            var bodies = new Transform[walkers.Length];
            for (var i = 0; i < walkers.Length; i++)
                walkers[i] = Worker("Worker " + (i + 1), root.transform, palette, out bodies[i], isStatic: false);

            var workers = root.AddComponent<FacilityWorkers>();
            var serialized = new SerializedObject(workers);
            var list = serialized.FindProperty("workers");
            var bodyList = serialized.FindProperty("bodies");
            list.arraySize = walkers.Length;
            bodyList.arraySize = walkers.Length;
            for (var i = 0; i < walkers.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = walkers[i];
                bodyList.GetArrayElementAtIndex(i).objectReferenceValue = bodies[i];
            }

            serialized.FindProperty("plotOrigin").vector3Value = FacilityPlotLayout.DefaultOrigin;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            workers.Place(0f, false);
            return workers;
        }

        /// <summary>A person of boxes, about 1.8 m tall, facing local +Z; <paramref name="body"/> is the part that bobs.</summary>
        static Transform Worker(string name, Transform parent, Palette palette, out Transform body, bool isStatic)
        {
            var worker = new GameObject(name).transform;
            worker.SetParent(parent, false);
            body = new GameObject("Body").transform;
            body.SetParent(worker, false);
            var model = isStatic
                ? PlaceStatic(palette, FacilityModelKit.Worker, body, FacilityModelKit.WorkerCenter, FacilityModelKit.WorkerSize, castShadows: false)
                : FacilityModelSlot.Place(palette.Kit, FacilityModelKit.Worker, body, FacilityModelKit.WorkerCenter, FacilityModelKit.WorkerSize, castShadows: false);
            if (model == null)
                WorkerBlocks(body, palette);
            return worker;
        }

        /// <summary>A person of boxes in body space, about 1.8 m tall, facing local +Z: legs, arms, hi-vis vest, head and hard hat.</summary>
        static void WorkerBlocks(Transform body, Palette palette)
        {
            Block("LegLeft", PrimitiveType.Cube, body, new Vector3(-0.09f, 0.45f, 0f), new Vector3(0.15f, 0.9f, 0.2f), palette.Workwear, isStatic: false, castShadows: false);
            Block("LegRight", PrimitiveType.Cube, body, new Vector3(0.09f, 0.45f, 0f), new Vector3(0.15f, 0.9f, 0.2f), palette.Workwear, isStatic: false, castShadows: false);
            Block("Vest", PrimitiveType.Cube, body, new Vector3(0f, 1.2f, 0f), new Vector3(0.46f, 0.62f, 0.28f), palette.Vest, isStatic: false, castShadows: true);
            Block("ArmLeft", PrimitiveType.Cube, body, new Vector3(-0.29f, 1.18f, 0f), new Vector3(0.11f, 0.56f, 0.14f), palette.Workwear, isStatic: false, castShadows: false);
            Block("ArmRight", PrimitiveType.Cube, body, new Vector3(0.29f, 1.18f, 0f), new Vector3(0.11f, 0.56f, 0.14f), palette.Workwear, isStatic: false, castShadows: false);
            Block("Head", PrimitiveType.Cube, body, new Vector3(0f, 1.63f, 0f), new Vector3(0.24f, 0.24f, 0.24f), palette.Skin, isStatic: false, castShadows: false);
            Block("HardHat", PrimitiveType.Cube, body, new Vector3(0f, 1.79f, 0f), new Vector3(0.3f, 0.1f, 0.3f), palette.Barrier, isStatic: false, castShadows: false);
            WithoutUndersides(body);
        }

        /// <summary>
        /// Gives the boxes under <paramref name="parent"/> the mesh without an underside: they lean and swing less than the
        /// camera looks down (<see cref="FacilityCameraRig.DefaultPitch"/>), so nobody sees it.
        /// </summary>
        static void WithoutUndersides(Transform parent)
        {
            var box = EnsureMesh("ShadowBox", () => FacilityUnseenFaces.Box(casts: true));
            foreach (Transform child in parent)
            {
                var filter = child.GetComponent<MeshFilter>();
                if (filter != null)
                    filter.sharedMesh = box;
            }
        }

        static FacilityBuildMaterials BuildMaterials(Palette palette)
        {
            return new FacilityBuildMaterials
            {
                Ghost = palette.BuildGhost,
                Zone = palette.BuildZone,
                PlotLine = palette.BuildGridLine,
                Scaffold = palette.Safety,
                Foundation = palette.Concrete,
                Concrete = palette.Concrete,
                Safety = palette.Safety,
                Wall = palette.Wall,
                Roof = palette.Roof,
                Marking = palette.Marking,
                Pad = palette.Pad,
                Door = palette.DockDoor,
                Closed = palette.BuildClosed,
                ColdPanel = palette.ColdPanel,
                Machine = palette.Machine,
                Rubber = palette.Rubber,
                Barrier = palette.Barrier,
                Tape = palette.Tape,
                RollDoor = palette.RollDoor,
                DockLight = palette.DockLight,
                LampLight = palette.LampLight,
                Belt = palette.Belt,
                Cargo = palette.Cargo,
                SeenBox = EnsureMesh("SeenBox", () => FacilityUnseenFaces.Box(casts: false)),
                ShadowBox = EnsureMesh("ShadowBox", () => FacilityUnseenFaces.Box(casts: true)),
                Paint = palette.Paint,
                PaintedDock = EnsureMesh("PaintedDock", () => FacilityPaint.Dock(FacilityUnseenFaces.Box(casts: true))),
                PaintedCanopy = EnsureMesh("PaintedCanopy", () => FacilityPaint.CanopyBox(FacilityUnseenFaces.Box(casts: true))),
                Roller = EnsureMesh("Roller", FacilityUnseenFaces.Roller),
                SeenRound = EnsureMesh("SeenRound", FacilityUnseenFaces.SeenRound),
                LampRing = EnsureMesh("LampRing", () => FacilityStructureModels.LampRingMesh(RampModule, FacilityUnseenFaces.ToCamera)),
                LampLeaf = EnsureMesh("LampLeaf", () => FacilityStructureModels.LampLeafMesh(RampModule))
            };
        }

        /// <summary>Width of a ramp's module, metres.</summary>
        static float RampModule => FacilityV3Layout.Ramp(1).W * FacilityPlotLayout.DefaultCellSize;

        /// <summary>The generated mesh <paramref name="name"/>, written anew into its file (which keeps its id).</summary>
        static Mesh EnsureMesh(string name, Func<Mesh> build)
        {
            var path = GeneratedFolder + "/Facility" + name + ".asset";
            var built = build();
            built.name = "Facility" + name;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                AssetDatabase.CreateAsset(built, path);
                return built;
            }

            EditorUtility.CopySerialized(built, mesh);
            UnityEngine.Object.DestroyImmediate(built);
            return mesh;
        }

        /// <summary>
        /// A cab of boxes in cab-local space (front −Z, the face at −1.2 so it stays inside the truck's footprint): the body
        /// with a roof fairing, windshield, grille, bumper, headlights, mirrors, the chassis under the trailer's nose and a
        /// fuel tank. Wheels are added by the caller.
        /// </summary>
        static void CabBlocks(Transform cab, Material paint, Palette palette, bool isStatic)
        {
            Block("Body", PrimitiveType.Cube, cab, new Vector3(0f, 1.9f, 0f), new Vector3(2.5f, 2.6f, 2.4f), paint, isStatic: isStatic);
            Block("RoofFairing", PrimitiveType.Cube, cab, new Vector3(0f, 3.4f, 0.3f), new Vector3(2.3f, 0.4f, 1.6f), paint, isStatic: isStatic);
            Block("Windshield", PrimitiveType.Cube, cab, new Vector3(0f, 2.6f, -1.22f), new Vector3(2.2f, 0.9f, 0.05f), palette.Glass, isStatic: isStatic, castShadows: false);
            Block("Grille", PrimitiveType.Cube, cab, new Vector3(0f, 1.3f, -1.18f), new Vector3(1.5f, 0.8f, 0.04f), palette.Machine, isStatic: isStatic, castShadows: false);
            Block("Bumper", PrimitiveType.Cube, cab, new Vector3(0f, 0.6f, -1.12f), new Vector3(2.5f, 0.3f, 0.16f), palette.Rubber, isStatic: isStatic, castShadows: false);
            Block("HeadlightLeft", PrimitiveType.Cube, cab, new Vector3(-0.95f, 1.0f, -1.19f), new Vector3(0.36f, 0.18f, 0.03f), palette.DockLight, isStatic: isStatic, castShadows: false);
            Block("HeadlightRight", PrimitiveType.Cube, cab, new Vector3(0.95f, 1.0f, -1.19f), new Vector3(0.36f, 0.18f, 0.03f), palette.DockLight, isStatic: isStatic, castShadows: false);
            Block("MirrorLeft", PrimitiveType.Cube, cab, new Vector3(-1.27f, 2.45f, -0.95f), new Vector3(0.06f, 0.45f, 0.14f), palette.Rubber, isStatic: isStatic, castShadows: false);
            Block("MirrorRight", PrimitiveType.Cube, cab, new Vector3(1.27f, 2.45f, -0.95f), new Vector3(0.06f, 0.45f, 0.14f), palette.Rubber, isStatic: isStatic, castShadows: false);
            Block("Chassis", PrimitiveType.Cube, cab, new Vector3(0f, 0.7f, 1.2f), new Vector3(1.6f, 0.4f, 5.2f), palette.Rubber, isStatic: isStatic, castShadows: false);
            Block("FuelTank", PrimitiveType.Cube, cab, new Vector3(-0.95f, 0.75f, 1.6f), new Vector3(0.45f, 0.5f, 1f), palette.Machine, isStatic: isStatic, castShadows: false);
        }

        /// <summary>
        /// A box trailer in trailer-local space (rear +Z at 6 m): the body, side skirts, the rear doors' seam and hinge bars
        /// and an underride bar. Wheels or landing legs are added by the caller.
        /// </summary>
        static void TrailerBlocks(Transform trailer, Material paint, Palette palette, bool isStatic)
        {
            Block("Body", PrimitiveType.Cube, trailer, new Vector3(0f, 2.6f, 0f), new Vector3(2.5f, 2.8f, 12f), paint, isStatic: isStatic);
            Block("SkirtLeft", PrimitiveType.Cube, trailer, new Vector3(-1.15f, 0.95f, -0.8f), new Vector3(0.05f, 0.5f, 6f), palette.Machine, isStatic: isStatic, castShadows: false);
            Block("SkirtRight", PrimitiveType.Cube, trailer, new Vector3(1.15f, 0.95f, -0.8f), new Vector3(0.05f, 0.5f, 6f), palette.Machine, isStatic: isStatic, castShadows: false);
            Block("DoorSeam", PrimitiveType.Cube, trailer, new Vector3(0f, 2.6f, 5.98f), new Vector3(0.06f, 2.6f, 0.04f), palette.Machine, isStatic: isStatic, castShadows: false);
            Block("DoorBarLeft", PrimitiveType.Cube, trailer, new Vector3(-0.6f, 2.6f, 5.98f), new Vector3(0.05f, 2.6f, 0.04f), palette.Machine, isStatic: isStatic, castShadows: false);
            Block("DoorBarRight", PrimitiveType.Cube, trailer, new Vector3(0.6f, 2.6f, 5.98f), new Vector3(0.05f, 2.6f, 0.04f), palette.Machine, isStatic: isStatic, castShadows: false);
            Block("UnderrideBar", PrimitiveType.Cube, trailer, new Vector3(0f, 0.6f, 5.85f), new Vector3(2.3f, 0.15f, 0.15f), palette.Rubber, isStatic: isStatic, castShadows: false);
        }

        /// <summary>The truck's child that lies on the ground before it, and its width and length, metres.</summary>
        public const string HeadlightPoolName = "HeadlightPool";
        static readonly Vector2 HeadlightPoolSize = new Vector2(5.6f, 10f);

        static FacilityTruckView CreateTruck(Palette palette)
        {
            var truck = new GameObject("Truck");
            truck.transform.position = TruckStartPosition;

            var cab = new GameObject("Cab").transform;
            cab.SetParent(truck.transform, false);
            cab.localPosition = FacilityModelKit.CabOffset;
            if (FacilityModelSlot.Place(palette.Kit, FacilityModelKit.TruckCab, cab, FacilityModelKit.CabCenter, FacilityModelKit.CabSize) == null)
            {
                CabBlocks(cab, palette.Cab, palette, isStatic: false);
                Wheel("WheelFrontLeft", cab, new Vector3(-1.1f, 0.5f, -0.4f), palette.Rubber);
                Wheel("WheelFrontRight", cab, new Vector3(1.1f, 0.5f, -0.4f), palette.Rubber);
                Wheel("WheelDriveLeft", cab, new Vector3(-1.1f, 0.5f, 2.6f), palette.Rubber);
                Wheel("WheelDriveRight", cab, new Vector3(1.1f, 0.5f, 2.6f), palette.Rubber);
            }

            var trailer = new GameObject("Trailer").transform;
            trailer.SetParent(truck.transform, false);
            if (FacilityModelSlot.Place(palette.Kit, FacilityModelKit.Trailer, trailer, FacilityModelKit.TrailerCenter, FacilityModelKit.TrailerSize) == null)
            {
                TrailerBlocks(trailer, palette.Trailer, palette, isStatic: false);
                Wheel("WheelRearLeft", trailer, new Vector3(-1.1f, 0.5f, 3f), palette.Rubber);
                Wheel("WheelRearRight", trailer, new Vector3(1.1f, 0.5f, 3f), palette.Rubber);
                Wheel("WheelLastLeft", trailer, new Vector3(-1.1f, 0.5f, 4.4f), palette.Rubber);
                Wheel("WheelLastRight", trailer, new Vector3(1.1f, 0.5f, 4.4f), palette.Rubber);
            }

            // A quad carries 0..1 UVs on one face, so the livery's cell maps onto each trailer side once. The picture starts
            // at the truck's front, so the left side's quad is mirrored.
            var liverySize = new Vector3(2f * FacilityPaint.TrailerHalfLength - 0.06f, FacilityPaint.TrailerTop - FacilityPaint.TrailerBottom, 1f);
            var liveryAt = new Vector3(1.256f, (FacilityPaint.TrailerTop + FacilityPaint.TrailerBottom) * 0.5f, -0.03f);
            var liveryLeft = Block("LiveryLeft", PrimitiveType.Quad, trailer, new Vector3(-liveryAt.x, liveryAt.y, liveryAt.z), new Vector3(-liverySize.x, liverySize.y, 1f), palette.Livery, isStatic: false, castShadows: false);
            liveryLeft.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var liveryRight = Block("LiveryRight", PrimitiveType.Quad, trailer, liveryAt, liverySize, palette.Livery, isStatic: false, castShadows: false);
            liveryRight.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

            // The headlights' light on the ground: a soft surface, no light. The view shows it while they are on.
            var pool = Block(HeadlightPoolName, PrimitiveType.Quad, truck.transform, FacilityModelKit.CabOffset + new Vector3(0f, 0.065f, -1.2f - HeadlightPoolSize.y * 0.38f), new Vector3(HeadlightPoolSize.x, HeadlightPoolSize.y, 1f), palette.Headlight, isStatic: false, castShadows: false);
            pool.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var view = truck.AddComponent<FacilityTruckView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("headlightPool").objectReferenceValue = pool.GetComponent<MeshRenderer>();
            serialized.FindProperty("cab").objectReferenceValue = cab;
            serialized.FindProperty("trailer").objectReferenceValue = trailer;
            var slots = serialized.FindProperty("liveryRenderers");
            slots.arraySize = 2;
            slots.GetArrayElementAtIndex(0).objectReferenceValue = liveryLeft.GetComponent<MeshRenderer>();
            slots.GetArrayElementAtIndex(1).objectReferenceValue = liveryRight.GetComponent<MeshRenderer>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        /// <summary>
        /// Placeholder forklift facing world -Z (forks towards the truck), parked at the pickup point. The
        /// forks carriage moves up and down; the pallet on it is shown only while one is carried.
        /// </summary>
        static FacilityForkliftView CreateForklift(Palette palette)
        {
            var forklift = new GameObject("Forklift");
            forklift.transform.position = ForkliftStartPosition;

            var root = forklift.transform;
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            if (FacilityModelSlot.Place(palette.Kit, FacilityModelKit.Forklift, body, FacilityModelKit.ForkliftCenter, FacilityModelKit.ForkliftSize) == null)
                ForkliftBlocks(body, palette);

            var forks = new GameObject("Forks").transform;
            forks.SetParent(root, false);
            forks.localPosition = new Vector3(0f, FacilityForkliftView.DefaultForkLowered, -0.62f);
            Block("Backrest", PrimitiveType.Cube, forks, new Vector3(0f, 0.4f, 0f), new Vector3(1f, 0.8f, 0.06f), palette.Rubber, isStatic: false);
            Block("TineLeft", PrimitiveType.Cube, forks, new Vector3(-0.3f, 0f, -0.55f), new Vector3(0.14f, 0.05f, 1.1f), palette.Rubber, isStatic: false);
            Block("TineRight", PrimitiveType.Cube, forks, new Vector3(0.3f, 0f, -0.55f), new Vector3(0.14f, 0.05f, 1.1f), palette.Rubber, isStatic: false);
            WithoutUndersides(forks);

            var pallet = new GameObject("Pallet");
            pallet.transform.SetParent(forks, false);
            if (FacilityModelSlot.Place(palette.Kit, FacilityModelKit.Pallet, pallet.transform, FacilityModelKit.CarriedPalletCenter, FacilityModelKit.CarriedPalletSize) == null)
            {
                Block("Base", PrimitiveType.Cube, pallet.transform, new Vector3(0f, 0.09f, -0.6f), new Vector3(1.1f, 0.13f, 1.1f), palette.Wood, isStatic: false);
                Block("Load", PrimitiveType.Cube, pallet.transform, new Vector3(0f, 0.53f, -0.6f), new Vector3(1f, 0.75f, 1f), palette.Cargo, isStatic: false);
            }

            pallet.SetActive(false);

            var view = forklift.AddComponent<FacilityForkliftView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("forks").objectReferenceValue = forks;
            serialized.FindProperty("pallet").objectReferenceValue = pallet;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        /// <summary>The forklift's body of boxes in its own space (forks towards −Z): chassis, counterweight, seat, guard, mast and wheels.</summary>
        static void ForkliftBlocks(Transform body, Palette palette)
        {
            Block("Body", PrimitiveType.Cube, body, new Vector3(0f, 0.75f, 0.35f), new Vector3(1.2f, 0.9f, 1.6f), palette.Safety, isStatic: false);
            Block("Counterweight", PrimitiveType.Cube, body, new Vector3(0f, 0.8f, 1.2f), new Vector3(1.2f, 0.8f, 0.3f), palette.DockDoor, isStatic: false);
            Block("Seat", PrimitiveType.Cube, body, new Vector3(0f, 1.35f, 0.6f), new Vector3(0.6f, 0.3f, 0.5f), palette.Rubber, isStatic: false);
            Block("SeatBack", PrimitiveType.Cube, body, new Vector3(0f, 1.6f, 0.85f), new Vector3(0.6f, 0.5f, 0.1f), palette.Rubber, isStatic: false, castShadows: false);
            Block("Steering", PrimitiveType.Cube, body, new Vector3(0f, 1.45f, 0.05f), new Vector3(0.36f, 0.06f, 0.3f), palette.Rubber, isStatic: false, castShadows: false);
            Block("GuardRoof", PrimitiveType.Cube, body, new Vector3(0f, 2.15f, 0.35f), new Vector3(1.2f, 0.08f, 1.4f), palette.DockDoor, isStatic: false);
            Block("GuardPostLeft", PrimitiveType.Cube, body, new Vector3(-0.55f, 1.65f, 0.95f), new Vector3(0.08f, 1f, 0.08f), palette.DockDoor, isStatic: false);
            Block("GuardPostRight", PrimitiveType.Cube, body, new Vector3(0.55f, 1.65f, 0.95f), new Vector3(0.08f, 1f, 0.08f), palette.DockDoor, isStatic: false);
            Block("GuardFrontLeft", PrimitiveType.Cube, body, new Vector3(-0.55f, 1.65f, -0.25f), new Vector3(0.08f, 1f, 0.08f), palette.DockDoor, isStatic: false, castShadows: false);
            Block("GuardFrontRight", PrimitiveType.Cube, body, new Vector3(0.55f, 1.65f, -0.25f), new Vector3(0.08f, 1f, 0.08f), palette.DockDoor, isStatic: false, castShadows: false);
            Block("Beacon", PrimitiveType.Cube, body, new Vector3(0f, 2.27f, 0.75f), new Vector3(0.16f, 0.16f, 0.16f), palette.DockLight, isStatic: false, castShadows: false);
            Block("MastLeft", PrimitiveType.Cube, body, new Vector3(-0.4f, 1.2f, -0.55f), new Vector3(0.1f, 2.2f, 0.12f), palette.Rubber, isStatic: false);
            Block("MastRight", PrimitiveType.Cube, body, new Vector3(0.4f, 1.2f, -0.55f), new Vector3(0.1f, 2.2f, 0.12f), palette.Rubber, isStatic: false);
            Block("MastCross", PrimitiveType.Cube, body, new Vector3(0f, 2.25f, -0.55f), new Vector3(0.9f, 0.1f, 0.12f), palette.Rubber, isStatic: false, castShadows: false);
            SmallWheel("WheelFrontLeft", body, new Vector3(-0.6f, 0.3f, -0.2f), palette.Rubber);
            SmallWheel("WheelFrontRight", body, new Vector3(0.6f, 0.3f, -0.2f), palette.Rubber);
            SmallWheel("WheelRearLeft", body, new Vector3(-0.6f, 0.3f, 0.85f), palette.Rubber);
            SmallWheel("WheelRearRight", body, new Vector3(0.6f, 0.3f, 0.85f), palette.Rubber);
        }

        /// <summary>
        /// The component that plays the truck yard: it clones the truck and forklift into its pools in play and takes
        /// the ramp count from build mode's facility read (two starter ramps before it), on the demo contract.
        /// </summary>
        static FacilityTruckLoopDriver CreateTruckLoop(FacilityTruckView truck, FacilityForkliftView forklift, FacilityBuildMode buildMode, GameObject[] slotMarkings, GameObject[] places, GameObject nearTurn, GameObject farTurn)
        {
            var loopObject = new GameObject("TruckLoop");
            var driver = loopObject.AddComponent<FacilityTruckLoopDriver>();
            var serialized = new SerializedObject(driver);
            serialized.FindProperty("truck").objectReferenceValue = truck;
            serialized.FindProperty("forklift").objectReferenceValue = forklift;
            serialized.FindProperty("buildMode").objectReferenceValue = buildMode;
            serialized.FindProperty("plotOrigin").vector3Value = FacilityPlotLayout.DefaultOrigin;
            serialized.FindProperty("cellSize").floatValue = FacilityPlotLayout.DefaultCellSize;
            Fill(serialized.FindProperty("slotMarkings"), slotMarkings);
            Fill(serialized.FindProperty("slotPlaces"), places);
            serialized.FindProperty("nearTurn").objectReferenceValue = nearTurn;
            serialized.FindProperty("farTurn").objectReferenceValue = farTurn;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return driver;

            static void Fill(SerializedProperty list, GameObject[] items)
            {
                list.arraySize = items.Length;
                for (var i = 0; i < items.Length; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        /// <summary>
        /// The build mode object: plot overlay, ghost and placed structures, driven by a UI panel through
        /// <see cref="FacilityBuildMode.Controller"/>. Its plot origin and cell size are <see cref="FacilityPlotLayout.Default"/>.
        /// </summary>
        static FacilityBuildMode CreateBuildMode(Camera camera, Palette palette)
        {
            var buildObject = new GameObject(FacilityBuildMode.ObjectName);
            var buildMode = buildObject.AddComponent<FacilityBuildMode>();
            var serialized = new SerializedObject(buildMode);
            serialized.FindProperty("gestures").objectReferenceValue = camera.GetComponent<FacilityGestures>();
            serialized.FindProperty("viewCamera").objectReferenceValue = camera;
            serialized.FindProperty("plotOrigin").vector3Value = FacilityPlotLayout.DefaultOrigin;
            serialized.FindProperty("cellSize").floatValue = FacilityPlotLayout.DefaultCellSize;
            var materials = serialized.FindProperty("materials");
            materials.FindPropertyRelative("Ghost").objectReferenceValue = palette.BuildGhost;
            materials.FindPropertyRelative("Zone").objectReferenceValue = palette.BuildZone;
            materials.FindPropertyRelative("PlotLine").objectReferenceValue = palette.BuildGridLine;
            materials.FindPropertyRelative("Scaffold").objectReferenceValue = palette.Safety;
            materials.FindPropertyRelative("Foundation").objectReferenceValue = palette.Concrete;
            materials.FindPropertyRelative("Concrete").objectReferenceValue = palette.Concrete;
            materials.FindPropertyRelative("Safety").objectReferenceValue = palette.Safety;
            materials.FindPropertyRelative("Wall").objectReferenceValue = palette.Wall;
            materials.FindPropertyRelative("Roof").objectReferenceValue = palette.Roof;
            materials.FindPropertyRelative("Marking").objectReferenceValue = palette.Marking;
            materials.FindPropertyRelative("Pad").objectReferenceValue = palette.Pad;
            materials.FindPropertyRelative("Door").objectReferenceValue = palette.DockDoor;
            materials.FindPropertyRelative("Closed").objectReferenceValue = palette.BuildClosed;
            materials.FindPropertyRelative("ColdPanel").objectReferenceValue = palette.ColdPanel;
            materials.FindPropertyRelative("Machine").objectReferenceValue = palette.Machine;
            materials.FindPropertyRelative("Rubber").objectReferenceValue = palette.Rubber;
            materials.FindPropertyRelative("Barrier").objectReferenceValue = palette.Barrier;
            materials.FindPropertyRelative("Tape").objectReferenceValue = palette.Tape;
            materials.FindPropertyRelative("RollDoor").objectReferenceValue = palette.RollDoor;
            materials.FindPropertyRelative("DockLight").objectReferenceValue = palette.DockLight;
            materials.FindPropertyRelative("LampLight").objectReferenceValue = palette.LampLight;
            materials.FindPropertyRelative("Belt").objectReferenceValue = palette.Belt;
            materials.FindPropertyRelative("Cargo").objectReferenceValue = palette.Cargo;
            var meshes = BuildMaterials(palette);
            materials.FindPropertyRelative("SeenBox").objectReferenceValue = meshes.SeenBox;
            materials.FindPropertyRelative("ShadowBox").objectReferenceValue = meshes.ShadowBox;
            materials.FindPropertyRelative("Paint").objectReferenceValue = meshes.Paint;
            materials.FindPropertyRelative("PaintedDock").objectReferenceValue = meshes.PaintedDock;
            materials.FindPropertyRelative("PaintedCanopy").objectReferenceValue = meshes.PaintedCanopy;
            materials.FindPropertyRelative("Roller").objectReferenceValue = meshes.Roller;
            materials.FindPropertyRelative("SeenRound").objectReferenceValue = meshes.SeenRound;
            materials.FindPropertyRelative("LampRing").objectReferenceValue = meshes.LampRing;
            materials.FindPropertyRelative("LampLeaf").objectReferenceValue = meshes.LampLeaf;
            serialized.FindProperty("modelKit").objectReferenceValue = palette.Kit;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return buildMode;
        }

        static Camera CreateCamera(int rendererIndex, FacilityGrid grid)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = FacilityLight.BlueHour.Sky;
            camera.orthographic = true;
            camera.orthographicSize = StartOrthographicSize;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 300f;

            var data = cameraObject.GetComponent<UniversalAdditionalCameraData>();
            if (data == null)
                data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            data.SetRenderer(rendererIndex);
            data.renderPostProcessing = false;
            data.renderShadows = true;

            cameraObject.AddComponent<AudioListener>();
            var rig = cameraObject.AddComponent<FacilityCameraRig>();
            cameraObject.AddComponent<FacilityGestures>();

            var serialized = new SerializedObject(rig);
            serialized.FindProperty("pitch").floatValue = CameraPitch;
            serialized.FindProperty("yaw").floatValue = CameraYaw;
            serialized.FindProperty("distance").floatValue = FacilityCameraRig.DefaultDistance;
            serialized.FindProperty("groundHeight").floatValue = grid.Origin.y;
            serialized.FindProperty("boundsMin").vector2Value = CameraBoundsMin(grid);
            serialized.FindProperty("boundsMax").vector2Value = grid.MaxXZ;
            serialized.FindProperty("minOrthographicSize").floatValue = MinOrthographicSize;
            serialized.FindProperty("maxOrthographicSize").floatValue = MaxOrthographicSize;
            serialized.FindProperty("startFocus").vector2Value = StartFocus;
            serialized.FindProperty("startOrthographicSize").floatValue = StartOrthographicSize;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            rig.ResetView();
            return camera;
        }

        /// <summary>The camera's pan limit: the plot, plus room west of it for the gate and the main road.</summary>
        public static Vector2 CameraBoundsMin(FacilityGrid grid)
        {
            return new Vector2(grid.MinXZ.x - CameraWestMargin, grid.MinXZ.y);
        }

        static GameObject Block(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            bool isStatic = true,
            bool castShadows = true)
        {
            var block = GameObject.CreatePrimitive(type);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = localPosition;
            block.transform.localScale = localScale;
            var collider = block.GetComponent<Collider>();
            if (collider != null)
                UnityEngine.Object.DestroyImmediate(collider);

            var renderer = block.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (isStatic)
                MarkStatic(block);

            return block;
        }

        static void Wheel(string name, Transform parent, Vector3 localPosition, Material material)
        {
            // The cylinder is 2 units tall along Y; turned onto X it becomes a 1 m wheel, 0.5 m wide.
            var wheel = Block(name, PrimitiveType.Cylinder, parent, localPosition, new Vector3(1f, 0.25f, 1f), material, isStatic: false);
            wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        static void SmallWheel(string name, Transform parent, Vector3 localPosition, Material material)
        {
            // A 0.6 m forklift wheel, 0.24 m wide.
            var wheel = Block(name, PrimitiveType.Cylinder, parent, localPosition, new Vector3(0.6f, 0.12f, 0.6f), material, isStatic: false);
            wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        static void MarkStatic(GameObject target)
        {
            GameObjectUtility.SetStaticEditorFlags(target, StaticEditorFlags.BatchingStatic);
        }

        static void AddSceneToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes;
            for (var i = 0; i < scenes.Length; i++)
            {
                if (scenes[i].path == ScenePath)
                    return;
            }

            var updated = new EditorBuildSettingsScene[scenes.Length + 1];
            for (var i = 0; i < scenes.Length; i++)
                updated[i] = scenes[i];

            updated[scenes.Length] = new EditorBuildSettingsScene(ScenePath, true);
            EditorBuildSettings.scenes = updated;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            var slash = path.LastIndexOf('/');
            var parent = path.Substring(0, slash);
            var name = path.Substring(slash + 1);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, name);
        }

        static string AbsoluteAsset(string assetPath)
        {
            var project = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(project, assetPath);
        }
    }
}
