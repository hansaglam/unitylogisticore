using System;
using System.IO;
using LogistiCore.Backend;
using LogistiCore.Facility;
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
        public const float StartOrthographicSize = 22f;
        public const float MinOrthographicSize = 9f;
        public const float MaxOrthographicSize = 32f;

        /// <summary>Where the camera looks first: between the dock face and the truck lane.</summary>
        public static readonly Vector2 StartFocus = new Vector2(-4f, -4f);

        static readonly Color Sky = new Color(0.62f, 0.76f, 0.86f, 1f);

        /// <summary>
        /// The building's plot cells (FACILITY_CONTRACT §0 v3, building {5,1,12,8}): 24 x 16 m at X −20..4, Z 4..20
        /// through <see cref="FacilityPlotLayout.Default"/>, dock face south. Build mode's plot grid, closed zones and
        /// placed structures line up with it.
        /// </summary>
        public static readonly ClientFacilityRect BuildingCells = FacilityV3Layout.Building;

        public const float WarehouseHeight = 9f;

        /// <summary>Name of the root holding the starter ramps, one child per fixed dock slot ("Ramp 1", "Ramp 2").</summary>
        public const string StarterRampsName = "StarterRamps";

        public const string TruckLaneName = "TruckLane";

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

            return new Palette
            {
                Ground = WriteMaterial("Ground", lit, new Color(0.35f, 0.37f, 0.39f)),
                GridLine = WriteMaterial("GridLine", unlit, new Color(0.55f, 0.58f, 0.61f)),
                Wall = WriteMaterial("WarehouseWall", lit, new Color(0.82f, 0.80f, 0.74f)),
                Roof = WriteMaterial("WarehouseRoof", lit, new Color(0.33f, 0.42f, 0.52f)),
                Concrete = WriteMaterial("Concrete", lit, new Color(0.66f, 0.66f, 0.64f)),
                DockDoor = WriteMaterial("DockDoor", lit, new Color(0.22f, 0.25f, 0.29f)),
                Safety = WriteMaterial("SafetyYellow", lit, new Color(0.95f, 0.75f, 0.15f)),
                Rubber = WriteMaterial("Rubber", lit, new Color(0.08f, 0.08f, 0.09f)),
                Marking = WriteMaterial("Marking", lit, new Color(0.92f, 0.92f, 0.90f)),
                Pad = WriteMaterial("WaitingPad", lit, new Color(0.45f, 0.47f, 0.50f)),
                Cab = WriteMaterial("TruckCab", lit, new Color(0.80f, 0.20f, 0.16f)),
                Trailer = WriteMaterial("TruckTrailer", lit, new Color(0.88f, 0.89f, 0.90f)),
                Livery = WriteMaterial("TruckLivery", lit, Color.white),
                Glass = WriteMaterial("TruckGlass", lit, new Color(0.12f, 0.18f, 0.24f)),
                Wood = WriteMaterial("PalletWood", lit, new Color(0.55f, 0.38f, 0.22f)),
                Cargo = WriteMaterial("Cargo", lit, new Color(0.74f, 0.58f, 0.38f)),
                BuildGhost = WriteTransparentMaterial("BuildGhost", unlit, new Color(0.25f, 0.85f, 0.35f, 0.55f)),
                BuildZone = WriteTransparentMaterial("BuildZone", unlit, new Color(0.30f, 0.62f, 0.95f, 0.28f)),
                BuildGridLine = WriteMaterial("BuildGridLine", unlit, new Color(0.93f, 0.95f, 0.97f)),
                BuildClosed = WriteTransparentMaterial("BuildClosed", unlit, new Color(0.92f, 0.22f, 0.20f, 0.30f)),
                ColdPanel = WriteMaterial("ColdPanel", lit, new Color(0.90f, 0.93f, 0.96f)),
                Machine = WriteMaterial("Machine", lit, new Color(0.40f, 0.44f, 0.48f)),
                Lane = WriteMaterial("TruckLane", lit, new Color(0.27f, 0.28f, 0.30f))
            };
        }

        /// <summary>A URP Unlit material switched to alpha-blended transparency (the ghost tints it per renderer).</summary>
        static Material WriteTransparentMaterial(string name, Shader shader, Color color)
        {
            var material = WriteMaterial(name, shader, color);
            SetIfPresent(material, "_Surface", 1f);
            SetIfPresent(material, "_Blend", 0f);
            SetIfPresent(material, "_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            SetIfPresent(material, "_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            SetIfPresent(material, "_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            SetIfPresent(material, "_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            SetIfPresent(material, "_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SetIfPresent(Material material, string property, float value)
        {
            if (material.HasProperty(property))
                material.SetFloat(property, value);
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
                CreateTruckLane(palette);
                var truck = CreateTruck(palette);
                var forklift = CreateForklift(palette);
                var camera = CreateCamera(rendererIndex, grid);
                var buildMode = CreateBuildMode(camera, palette);
                CreateTruckLoop(truck, forklift, buildMode);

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

        static Light CreateLight()
        {
            var lightObject = new GameObject("Directional Light");
            lightObject.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.90f, 1f);
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.6f;
            return light;
        }

        static void ConfigureEnvironment(Light sun)
        {
            RenderSettings.skybox = null;
            RenderSettings.sun = sun;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.74f, 0.82f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.58f, 0.60f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.33f, 0.31f, 1f);
        }

        static void CreateGround(Transform site, FacilityGrid grid, Palette palette)
        {
            var bounds = grid.WorldBounds;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(site, false);
            ground.transform.position = new Vector3(bounds.center.x, grid.Origin.y, bounds.center.z);
            // Unity's plane is 10 x 10 units; leave a margin of 8 units around the grid.
            ground.transform.localScale = new Vector3((bounds.size.x + 16f) / 10f, 1f, (bounds.size.z + 16f) / 10f);
            var groundRenderer = ground.GetComponent<MeshRenderer>();
            groundRenderer.sharedMaterial = palette.Ground;
            groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            MarkStatic(ground);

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

        static void CreateWarehouse(Palette palette)
        {
            // The fixed building of the build plot, on its cells (see BuildingCells).
            var root = new GameObject("Warehouse").transform;
            var layout = FacilityPlotLayout.Default;
            var center = layout.RectCenter(BuildingCells);
            var size = layout.RectWorldSize(BuildingCells);
            Block("Walls", PrimitiveType.Cube, root, new Vector3(center.x, WarehouseHeight * 0.5f, center.z), new Vector3(size.x, WarehouseHeight, size.z), palette.Wall);
            Block("Roof", PrimitiveType.Cube, root, new Vector3(center.x, WarehouseHeight + 0.2f, center.z), new Vector3(size.x + 0.6f, 0.4f, size.z + 0.6f), palette.Roof);
            Block("Plinth", PrimitiveType.Cube, root, new Vector3(center.x, 0.25f, center.z), new Vector3(size.x + 0.3f, 0.5f, size.z + 0.3f), palette.Concrete);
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
                FacilityStructureModels.BuildRamp(ramp, layout.CellSize, rect.W, rect.H, materials);
                foreach (var child in ramp.GetComponentsInChildren<Transform>(true))
                    MarkStatic(child.gameObject);
            }
        }

        /// <summary>The truck lane as a plain pad on its cells; build mode draws it red when placing.</summary>
        static void CreateTruckLane(Palette palette)
        {
            var root = new GameObject(TruckLaneName).transform;
            var layout = FacilityPlotLayout.Default;
            var center = layout.RectCenter(FacilityV3Layout.TruckLane);
            var size = layout.RectWorldSize(FacilityV3Layout.TruckLane);
            // Runs past both plot edges, where the trucks come in and leave.
            Block("Pad", PrimitiveType.Cube, root, new Vector3(center.x, 0.015f, center.z), new Vector3(size.x + 2f * FacilityYardRoutes.DefaultOffPlotDistance + 16f, 0.03f, size.z), palette.Lane, castShadows: false);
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
                Rubber = palette.Rubber
            };
        }

        static FacilityTruckView CreateTruck(Palette palette)
        {
            var truck = new GameObject("Truck");
            truck.transform.position = TruckStartPosition;

            var cab = new GameObject("Cab").transform;
            cab.SetParent(truck.transform, false);
            cab.localPosition = new Vector3(0f, 0f, -7.6f);
            Block("Body", PrimitiveType.Cube, cab, new Vector3(0f, 1.9f, 0f), new Vector3(2.5f, 2.6f, 2.4f), palette.Cab, isStatic: false);
            Block("Windshield", PrimitiveType.Cube, cab, new Vector3(0f, 2.6f, -1.22f), new Vector3(2.2f, 0.9f, 0.05f), palette.Glass, isStatic: false);
            Block("Chassis", PrimitiveType.Cube, cab, new Vector3(0f, 0.7f, 1.2f), new Vector3(1.6f, 0.4f, 5.2f), palette.Rubber, isStatic: false);
            Wheel("WheelFrontLeft", cab, new Vector3(-1.1f, 0.5f, -0.4f), palette.Rubber);
            Wheel("WheelFrontRight", cab, new Vector3(1.1f, 0.5f, -0.4f), palette.Rubber);
            Wheel("WheelDriveLeft", cab, new Vector3(-1.1f, 0.5f, 2.6f), palette.Rubber);
            Wheel("WheelDriveRight", cab, new Vector3(1.1f, 0.5f, 2.6f), palette.Rubber);

            var trailer = new GameObject("Trailer").transform;
            trailer.SetParent(truck.transform, false);
            Block("Body", PrimitiveType.Cube, trailer, new Vector3(0f, 2.6f, 0f), new Vector3(2.5f, 2.8f, 12f), palette.Trailer, isStatic: false);
            Wheel("WheelRearLeft", trailer, new Vector3(-1.1f, 0.5f, 3f), palette.Rubber);
            Wheel("WheelRearRight", trailer, new Vector3(1.1f, 0.5f, 3f), palette.Rubber);
            Wheel("WheelLastLeft", trailer, new Vector3(-1.1f, 0.5f, 4.4f), palette.Rubber);
            Wheel("WheelLastRight", trailer, new Vector3(1.1f, 0.5f, 4.4f), palette.Rubber);

            // Quads carry 0..1 UVs on one face, so a livery texture maps onto each trailer side once.
            var liveryLeft = Block("LiveryLeft", PrimitiveType.Quad, trailer, new Vector3(-1.26f, 2.6f, 0f), new Vector3(11.6f, 2.6f, 1f), palette.Livery, isStatic: false, castShadows: false);
            liveryLeft.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var liveryRight = Block("LiveryRight", PrimitiveType.Quad, trailer, new Vector3(1.26f, 2.6f, 0f), new Vector3(11.6f, 2.6f, 1f), palette.Livery, isStatic: false, castShadows: false);
            liveryRight.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

            var view = truck.AddComponent<FacilityTruckView>();
            var serialized = new SerializedObject(view);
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
            Block("Body", PrimitiveType.Cube, root, new Vector3(0f, 0.75f, 0.35f), new Vector3(1.2f, 0.9f, 1.6f), palette.Safety, isStatic: false);
            Block("Counterweight", PrimitiveType.Cube, root, new Vector3(0f, 0.8f, 1.2f), new Vector3(1.2f, 0.8f, 0.3f), palette.DockDoor, isStatic: false);
            Block("Seat", PrimitiveType.Cube, root, new Vector3(0f, 1.35f, 0.6f), new Vector3(0.6f, 0.3f, 0.5f), palette.Rubber, isStatic: false);
            Block("GuardRoof", PrimitiveType.Cube, root, new Vector3(0f, 2.15f, 0.35f), new Vector3(1.2f, 0.08f, 1.4f), palette.DockDoor, isStatic: false);
            Block("GuardPostLeft", PrimitiveType.Cube, root, new Vector3(-0.55f, 1.65f, 0.95f), new Vector3(0.08f, 1f, 0.08f), palette.DockDoor, isStatic: false);
            Block("GuardPostRight", PrimitiveType.Cube, root, new Vector3(0.55f, 1.65f, 0.95f), new Vector3(0.08f, 1f, 0.08f), palette.DockDoor, isStatic: false);
            Block("MastLeft", PrimitiveType.Cube, root, new Vector3(-0.4f, 1.2f, -0.55f), new Vector3(0.1f, 2.2f, 0.12f), palette.Rubber, isStatic: false);
            Block("MastRight", PrimitiveType.Cube, root, new Vector3(0.4f, 1.2f, -0.55f), new Vector3(0.1f, 2.2f, 0.12f), palette.Rubber, isStatic: false);
            SmallWheel("WheelFrontLeft", root, new Vector3(-0.6f, 0.3f, -0.2f), palette.Rubber);
            SmallWheel("WheelFrontRight", root, new Vector3(0.6f, 0.3f, -0.2f), palette.Rubber);
            SmallWheel("WheelRearLeft", root, new Vector3(-0.6f, 0.3f, 0.85f), palette.Rubber);
            SmallWheel("WheelRearRight", root, new Vector3(0.6f, 0.3f, 0.85f), palette.Rubber);

            var forks = new GameObject("Forks").transform;
            forks.SetParent(root, false);
            forks.localPosition = new Vector3(0f, FacilityForkliftView.DefaultForkLowered, -0.62f);
            Block("Backrest", PrimitiveType.Cube, forks, new Vector3(0f, 0.4f, 0f), new Vector3(1f, 0.8f, 0.06f), palette.Rubber, isStatic: false);
            Block("TineLeft", PrimitiveType.Cube, forks, new Vector3(-0.3f, 0f, -0.55f), new Vector3(0.14f, 0.05f, 1.1f), palette.Rubber, isStatic: false);
            Block("TineRight", PrimitiveType.Cube, forks, new Vector3(0.3f, 0f, -0.55f), new Vector3(0.14f, 0.05f, 1.1f), palette.Rubber, isStatic: false);

            var pallet = new GameObject("Pallet");
            pallet.transform.SetParent(forks, false);
            Block("Base", PrimitiveType.Cube, pallet.transform, new Vector3(0f, 0.09f, -0.6f), new Vector3(1.1f, 0.13f, 1.1f), palette.Wood, isStatic: false);
            Block("Load", PrimitiveType.Cube, pallet.transform, new Vector3(0f, 0.53f, -0.6f), new Vector3(1f, 0.75f, 1f), palette.Cargo, isStatic: false);
            pallet.SetActive(false);

            var view = forklift.AddComponent<FacilityForkliftView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("forks").objectReferenceValue = forks;
            serialized.FindProperty("pallet").objectReferenceValue = pallet;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        /// <summary>
        /// The component that plays the truck yard: it clones the truck and forklift into its pools in play and takes
        /// the ramp count from build mode's facility read (two starter ramps before it), on the demo contract.
        /// </summary>
        static FacilityTruckLoopDriver CreateTruckLoop(FacilityTruckView truck, FacilityForkliftView forklift, FacilityBuildMode buildMode)
        {
            var loopObject = new GameObject("TruckLoop");
            var driver = loopObject.AddComponent<FacilityTruckLoopDriver>();
            var serialized = new SerializedObject(driver);
            serialized.FindProperty("truck").objectReferenceValue = truck;
            serialized.FindProperty("forklift").objectReferenceValue = forklift;
            serialized.FindProperty("buildMode").objectReferenceValue = buildMode;
            serialized.FindProperty("plotOrigin").vector3Value = FacilityPlotLayout.DefaultOrigin;
            serialized.FindProperty("cellSize").floatValue = FacilityPlotLayout.DefaultCellSize;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return driver;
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
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return buildMode;
        }

        static Camera CreateCamera(int rendererIndex, FacilityGrid grid)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Sky;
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
            serialized.FindProperty("boundsMin").vector2Value = grid.MinXZ;
            serialized.FindProperty("boundsMax").vector2Value = grid.MaxXZ;
            serialized.FindProperty("minOrthographicSize").floatValue = MinOrthographicSize;
            serialized.FindProperty("maxOrthographicSize").floatValue = MaxOrthographicSize;
            serialized.FindProperty("startFocus").vector2Value = StartFocus;
            serialized.FindProperty("startOrthographicSize").floatValue = StartOrthographicSize;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            rig.ResetView();
            return camera;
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
