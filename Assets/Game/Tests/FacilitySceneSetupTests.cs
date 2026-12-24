using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Tests
{
    public class FacilitySceneSetupTests
    {
        // These tests check the primitive defaults' parts by name: they build the scene without any dropped model (not
        // even the low-poly ones FacilityModelBuilder writes into the models folder) and set the scene up again with
        // them afterwards.
        const string NoModelsFolder = "Assets/Game/Facility/SceneSetupTestNoModels";

        [SetUp]
        public void UseThePrimitiveDefaults()
        {
            FacilityModelKitSetup.Folder = NoModelsFolder;
        }

        [TearDown]
        public void RestoreTheDroppedModels()
        {
            FacilityModelKitSetup.Folder = null;
            if (EditorApplication.isPlaying)
                return;
            foreach (var slot in FacilityModelKit.Slots)
            {
                if (FacilityModelKitSetup.HasOverride(slot))
                {
                    FacilitySceneSetup.EnsureAll(openScene: false);
                    return;
                }
            }
        }

        static void RequireEditorReady()
        {
            if (EditorApplication.isPlaying)
                Assert.Ignore("Exit Play mode to run the facility scene setup test.");

            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && active.isDirty && !Application.isBatchMode)
                Assert.Ignore("Save the open scene to run the facility scene setup test.");
        }

        static SerializedProperty RendererList(out SerializedObject pipeline, out int defaultIndex)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(FacilitySceneSetup.PipelineAssetPath);
            Assert.IsNotNull(asset, "URP asset");
            pipeline = new SerializedObject(asset);
            defaultIndex = pipeline.FindProperty("m_DefaultRendererIndex").intValue;
            return pipeline.FindProperty("m_RendererDataList");
        }

        [Test]
        public void Setup_RegistersTheThreeDRendererOnceAndKeepsTheTwoDDefault()
        {
            RequireEditorReady();

            var first = FacilitySceneSetup.EnsureRenderer();
            var list = RendererList(out _, out var defaultIndex);
            var count = list.arraySize;
            var second = FacilitySceneSetup.EnsureRenderer();
            list = RendererList(out _, out var defaultAfter);

            Assert.AreEqual(first, second);
            Assert.AreEqual(count, list.arraySize);
            Assert.AreEqual(first, FacilitySceneSetup.FindRendererIndex());
            Assert.AreNotEqual(defaultAfter, first);
            Assert.AreEqual(defaultIndex, defaultAfter);
            Assert.AreEqual(
                FacilitySceneSetup.Renderer2DPath,
                AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(defaultAfter).objectReferenceValue));
            var registered = list.GetArrayElementAtIndex(first).objectReferenceValue;
            Assert.AreEqual(FacilitySceneSetup.RendererPath, AssetDatabase.GetAssetPath(registered));
            Assert.AreEqual("UniversalRendererData", registered.GetType().Name);
        }

        [Test]
        public void Setup_TurnsOnSoftShadowsThatReachTheGround()
        {
            RequireEditorReady();

            FacilitySceneSetup.EnsureShadows();
            RendererList(out var pipeline, out _);
            Assert.IsTrue(pipeline.FindProperty("m_MainLightShadowsSupported").boolValue);
            Assert.IsTrue(pipeline.FindProperty("m_SoftShadowsSupported").boolValue);
            var distance = pipeline.FindProperty("m_ShadowDistance").floatValue;
            Assert.GreaterOrEqual(distance, FacilitySceneSetup.ShadowDistance);
            // URP measures shadow distance from the camera; the ground centre sits DefaultDistance away.
            Assert.Greater(distance, FacilityCameraRig.DefaultDistance + 24f);

            FacilitySceneSetup.EnsureShadows();
            RendererList(out pipeline, out _);
            Assert.AreEqual(distance, pipeline.FindProperty("m_ShadowDistance").floatValue, 0.001f);
        }

        [Test]
        public void Setup_BuildsTheFacilitySceneWithTheIsometricCamera()
        {
            RequireEditorReady();

            FacilitySceneSetup.EnsureAll(openScene: false);
            var rendererIndex = FacilitySceneSetup.FindRendererIndex();
            Assert.Greater(rendererIndex, 0);

            var inBuild = false;
            var scenes = EditorBuildSettings.scenes;
            for (var i = 0; i < scenes.Length; i++)
                inBuild |= scenes[i].path == FacilitySceneSetup.ScenePath && scenes[i].enabled;
            Assert.IsTrue(inBuild, "Facility scene is in the build settings.");

            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                Assert.AreEqual(FacilitySceneSetup.SceneName, scene.name);

                FacilityCameraRig rig = null;
                FacilitySite site = null;
                FacilityGridView gridView = null;
                FacilityTruckView truck = null;
                FacilityForkliftView forklift = null;
                FacilityTruckLoopDriver loop = null;
                Light sun = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (rig == null)
                        rig = root.GetComponentInChildren<FacilityCameraRig>(true);
                    if (site == null)
                        site = root.GetComponentInChildren<FacilitySite>(true);
                    if (gridView == null)
                        gridView = root.GetComponentInChildren<FacilityGridView>(true);
                    if (truck == null)
                        truck = root.GetComponentInChildren<FacilityTruckView>(true);
                    if (forklift == null)
                        forklift = root.GetComponentInChildren<FacilityForkliftView>(true);
                    if (loop == null)
                        loop = root.GetComponentInChildren<FacilityTruckLoopDriver>(true);
                    if (sun == null)
                        sun = root.GetComponentInChildren<Light>(true);
                }

                Assert.IsNotNull(rig);
                Assert.IsNotNull(rig.GetComponent<FacilityGestures>());
                var camera = rig.GetComponent<Camera>();
                Assert.IsTrue(camera.orthographic);
                Assert.AreEqual("MainCamera", camera.tag);
                Assert.AreEqual(FacilitySceneSetup.CameraPitch, rig.Pitch, 0.001f);
                Assert.AreEqual(FacilitySceneSetup.CameraYaw, rig.Yaw, 0.001f);

                var cameraData = rig.GetComponent("UniversalAdditionalCameraData");
                Assert.IsNotNull(cameraData);
                Assert.AreEqual(rendererIndex, new SerializedObject(cameraData).FindProperty("m_RendererIndex").intValue);

                Assert.IsNotNull(site);
                var grid = site.CreateGrid();
                Assert.AreEqual(FacilitySceneSetup.CameraBoundsMin(grid), rig.BoundsMin, "the camera may pan west to the gate and the main road");
                Assert.Less(rig.BoundsMin.x, grid.MinXZ.x);
                Assert.AreEqual(grid.MaxXZ, rig.BoundsMax);
                var rigSettings = new SerializedObject(rig);
                Assert.AreEqual(FacilitySceneSetup.StartFocus, rigSettings.FindProperty("startFocus").vector2Value, "opens on the ramps and the gate");
                Assert.AreEqual(FacilitySceneSetup.StartOrthographicSize, rigSettings.FindProperty("startOrthographicSize").floatValue, 0.001f);
                Assert.AreEqual(FacilitySceneSetup.MaxOrthographicSize, rigSettings.FindProperty("maxOrthographicSize").floatValue, 0.001f, "zooms out to the whole site");
                Assert.IsNotNull(gridView);
                Assert.AreSame(site, gridView.Site);

                Assert.IsNotNull(truck);
                Assert.IsNotNull(truck.Cab);
                Assert.IsNotNull(truck.Trailer);
                Assert.AreEqual(2, truck.LiverySlotCount);
                Assert.Less(Vector3.Distance(FacilitySceneSetup.TruckStartPosition, truck.transform.position), 0.001f, "docked at ramp 1");

                Assert.IsNotNull(forklift, "Forklift");
                Assert.IsNotNull(forklift.Forks);
                Assert.IsNotNull(forklift.Pallet);
                Assert.IsTrue(forklift.Pallet.transform.IsChildOf(forklift.Forks), "the pallet rides on the forks");
                Assert.IsFalse(forklift.Pallet.activeSelf, "no pallet before loading starts");
                Assert.Less(Vector3.Distance(FacilitySceneSetup.ForkliftStartPosition, forklift.transform.position), 0.001f);

                Assert.IsNotNull(loop, "TruckLoop");
                Assert.AreSame(truck, loop.Truck);
                Assert.AreSame(forklift, loop.Forklift);
                var loopSettings = new SerializedObject(loop);
                Assert.IsNotNull(loopSettings.FindProperty("buildMode").objectReferenceValue, "the ramp count follows the facility read");
                Assert.Less(Vector3.Distance(FacilityPlotLayout.DefaultOrigin, loopSettings.FindProperty("plotOrigin").vector3Value), 0.001f);
                Assert.Less(Vector3.Distance(FacilitySceneSetup.TruckStartPosition, loop.Routes.Docked(0)), 0.001f);

                Assert.IsNotNull(sun);
                Assert.AreEqual(LightType.Directional, sun.type);

                var warehouse = FindRoot(scene, "Warehouse");
                Assert.IsNotNull(warehouse, "Warehouse");
                var walls = warehouse.transform.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.WarehouseBase + "/Walls");
                Assert.IsNotNull(walls, "Warehouse walls");
                var layout = FacilityPlotLayout.Default;
                var buildingCenter = layout.RectCenter(FacilitySceneSetup.BuildingCells);
                var buildingSize = layout.RectWorldSize(FacilitySceneSetup.BuildingCells);
                Assert.AreEqual(buildingCenter.x, walls.position.x, 0.001f, "the warehouse sits on the building cells");
                Assert.AreEqual(buildingCenter.z, walls.position.z, 0.001f);
                Assert.AreEqual(24f, walls.localScale.x, 0.001f, "24 x 16 m");
                Assert.AreEqual(16f, walls.localScale.z, 0.001f);
                Assert.AreEqual(new Backend.ClientFacilityRect(17, 1, 12, 8), FacilitySceneSetup.BuildingCells, "FACILITY_CONTRACT §0 v3.1 base building");
                var pickupCell = layout.WorldToCell(FacilitySceneSetup.ForkliftStartPosition);
                Assert.IsTrue(FacilitySceneSetup.BuildingCells.ContainsCell(pickupCell.x, pickupCell.y),
                    "the forklift picks up inside the building");

                Assert.AreEqual(FacilityV3Layout.GridWidth, site.Width);
                Assert.AreEqual(FacilityV3Layout.GridHeight, site.Depth);
                Assert.AreEqual(new Vector2(-46f, -24f), grid.MinXZ, "the site grid covers the v3.1 plot");
                Assert.AreEqual(new Vector2(46f, 24f), grid.MaxXZ);

                var ramps = FindRoot(scene, FacilitySceneSetup.StarterRampsName);
                Assert.IsNotNull(ramps, "StarterRamps");
                Assert.AreEqual(FacilityV3Layout.FixedRamps, ramps.transform.childCount, "two starter ramps");
                for (var slot = 1; slot <= FacilityV3Layout.FixedRamps; slot++)
                {
                    var ramp = ramps.transform.Find("Ramp " + slot);
                    Assert.IsNotNull(ramp, "Ramp " + slot);
                    var center = layout.RectCenter(FacilityV3Layout.Ramp(slot));
                    Assert.Less(Vector3.Distance(center, ramp.position), 0.001f, "ramp " + slot + " on its dock slot");
                    Assert.IsNotNull(ramp.Find("Platform"));
                    var door = ramp.Find("Door");
                    Assert.IsNotNull(door, "ramp " + slot + " door");
                    Assert.AreEqual(layout.RectCenter(FacilityV3Layout.Ramp(slot)).x, door.position.x, 0.001f);
                    Assert.Less(Mathf.Abs(door.position.z - walls.position.z + walls.localScale.z * 0.5f), 0.1f, "the door is in the dock face");
                    Assert.AreEqual("FacilityRollDoor", door.GetComponentInChildren<Renderer>().sharedMaterial.name, "a coloured roll-up door (the RampDoor slot's default)");
                    var lamp = ramp.Find("DockLight");
                    Assert.IsNotNull(lamp, "ramp " + slot + " dock light");
                    Assert.AreEqual("Universal Render Pipeline/Unlit", lamp.GetComponent<Renderer>().sharedMaterial.shader.name, "an unlit lens, no real light");
                    var slat = door.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.RampDoor + "/Slat1");
                    Assert.IsNotNull(slat, "the default door's slats roll with it");
                    var dockDoor = ramp.GetComponent<FacilityDockDoor>();
                    Assert.IsNotNull(dockDoor, "ramp " + slot + " door rolls up for a docking truck");
                    Assert.AreSame(door, dockDoor.Door);
                    Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(door.gameObject, StaticEditorFlags.BatchingStatic), "the moving door is not batched");
                    Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(slat.gameObject, StaticEditorFlags.BatchingStatic));
                    var conveyor = ramp.Find(FacilityStructureModels.ConveyorName);
                    Assert.IsNotNull(conveyor, "ramp " + slot + " conveyor beside the door");
                    Assert.IsNotNull(conveyor.GetComponent<FacilityConveyor>());
                    Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(conveyor.GetComponentInChildren<Renderer>().gameObject, StaticEditorFlags.BatchingStatic), "the belt moves");
                    Assert.IsTrue(GameObjectUtility.AreStaticEditorFlagsSet(ramp.Find("Platform").gameObject, StaticEditorFlags.BatchingStatic), "the rest of the ramp is");
                }

                Assert.AreEqual(8f, ramps.transform.Find("Ramp 2").position.x - ramps.transform.Find("Ramp 1").position.x, 0.001f, "doors 4 cells apart");
                Assert.IsNull(FindRoot(scene, "TruckLane"), "the v3 lane that ran off the plot is gone");

                var yard = FindRoot(scene, FacilitySceneSetup.YardName);
                Assert.IsNotNull(yard, "Yard");
                var routes = new FacilityYardRoutes(layout);
                foreach (var laneName in new[] { "EntryLane", "ExitLane" })
                {
                    var lanePad = yard.transform.Find(laneName);
                    Assert.IsNotNull(lanePad, laneName);
                    var rect = laneName == "EntryLane" ? FacilityV3Layout.EntryLane : FacilityV3Layout.ExitLane;
                    layout.RectWorldBounds(rect, out var laneMin, out var laneMax);
                    var bounds = lanePad.GetComponent<Renderer>().bounds;
                    Assert.AreEqual(laneMin.x, bounds.min.x, 0.01f, laneName + " starts at the gate");
                    Assert.AreEqual(laneMax.x, bounds.max.x, 0.01f, laneName + " ends at the east fence, not in the void");
                    Assert.AreEqual((laneMin.y + laneMax.y) * 0.5f, bounds.center.z, 0.01f);
                }

                var markings = yard.transform.Find(FacilitySceneSetup.SlotMarkingsName);
                Assert.IsNotNull(markings, "per-slot markings");
                Assert.AreEqual(FacilityV3Layout.MaxRamps, markings.childCount);
                var slotMarkings = loopSettings.FindProperty("slotMarkings");
                Assert.AreEqual(FacilityV3Layout.MaxRamps, slotMarkings.arraySize, "the truck loop shows them by ramp count");
                for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
                {
                    var group = markings.Find("Slot " + slot);
                    Assert.IsNotNull(group, "Slot " + slot);
                    Assert.AreSame(group.gameObject, slotMarkings.GetArrayElementAtIndex(slot - 1).objectReferenceValue);
                    Assert.AreEqual(slot <= FacilityV3Layout.FixedRamps, group.gameObject.activeSelf, "only the active ramps' waiting places show");
                    foreach (var part in new[] { "WaitLineWest", "WaitLineEast", "WaitLineBack", "BayLineWest", "BayLineEast", "StopLine", "ChevronWest", "ChevronEast" })
                        Assert.IsNotNull(group.Find(part), "slot " + slot + " " + part);
                    Assert.AreEqual("FacilitySafetyYellow", group.Find("WaitLineWest").GetComponent<Renderer>().sharedMaterial.name, "yellow-lined waiting place");
                }

                // 24 December: the ramps still to be built have their concrete, outline and number from the start.
                Assert.IsNotNull(yard.transform.Find("RampSlabs_FacilityDockSlab_NoShadow"), "the ramps' concrete");
                var places = yard.transform.Find(FacilitySceneSetup.RampPlacesName);
                Assert.IsNotNull(places, "the places of ramps 3 to 5");
                Assert.AreEqual(FacilityV3Layout.MaxRamps - FacilityV3Layout.FixedRamps, places.childCount);
                var slotPlaces = loopSettings.FindProperty("slotPlaces");
                Assert.AreEqual(FacilityV3Layout.MaxRamps, slotPlaces.arraySize, "the truck loop hides them by ramp count");
                for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
                {
                    var place = places.Find("Place " + slot);
                    Assert.AreEqual(slot > FacilityV3Layout.FixedRamps, place != null, "place " + slot);
                    Assert.AreSame(place != null ? place.gameObject : null, slotPlaces.GetArrayElementAtIndex(slot - 1).objectReferenceValue);
                    if (place == null)
                        continue;
                    var number = place.Find(FacilityTruckLoopDriver.PlaceNumberName);
                    Assert.IsNotNull(number, "place " + slot + " number");
                    Assert.AreEqual(slot == FacilityV3Layout.FixedRamps + 1, number.gameObject.activeSelf, "only the next ramp's number shows");
                }

                var sign = warehouse.transform.Find("Sign");
                Assert.IsNotNull(sign, "the company sign on the building");
                Assert.AreEqual(FacilitySceneSetup.SignTexturePath, AssetDatabase.GetAssetPath(sign.GetComponent<Renderer>().sharedMaterial.GetTexture("_BaseMap")));

                var arrows = yard.transform.Find("LaneArrows");
                Assert.IsNotNull(arrows, "direction arrows on the lanes");
                Assert.AreEqual(FacilitySceneSetup.LaneArrowCount * 2, arrows.childCount);
                Assert.IsNull(yard.transform.Find("LaneDashes"), "no centre line: the lanes are yard ground, not a road");
                var near = yard.transform.Find("TurningAreaNear");
                var far = yard.transform.Find("TurningAreaFar");
                Assert.IsNotNull(near, "the painted turning area at the lanes' end");
                Assert.IsNotNull(far, "and the one for four and five ramps");
                Assert.IsTrue(near.gameObject.activeSelf);
                Assert.IsFalse(far.gameObject.activeSelf, "one at a time");
                Assert.AreSame(near.gameObject, loopSettings.FindProperty("nearTurn").objectReferenceValue);
                Assert.AreSame(far.gameObject, loopSettings.FindProperty("farTurn").objectReferenceValue);

                var traffic = FindRoot(scene, FacilitySceneSetup.RoadTrafficName);
                Assert.IsNotNull(traffic, "the passing cars");
                Assert.AreEqual(FacilitySceneSetup.RoadCars, traffic.GetComponent<FacilityRoadTraffic>().CarCount);
                Assert.AreEqual(FacilitySceneSetup.RoadCars, traffic.GetComponentsInChildren<Renderer>(true).Length, "one renderer per car");
                Assert.AreEqual(0, traffic.GetComponentsInChildren<Renderer>(false).Length, "hidden until they drive");

                Assert.IsNotNull(site.transform.Find("PlotPaving"), "paving inside the fence");
                var groundMaterial = site.transform.Find("Ground").GetComponent<Renderer>().sharedMaterial;
                var grass = AssetDatabase.LoadAssetAtPath<Texture2D>(FacilitySceneSetup.GrassTexturePath);
                Assert.IsNotNull(grass, "the generated grass texture");
                Assert.AreSame(grass, groundMaterial.GetTexture("_BaseMap"), "grass outside the plot");
                Assert.AreEqual(TextureWrapMode.Repeat, grass.wrapMode);
                Assert.Greater(groundMaterial.GetTextureScale("_BaseMap").x, 4f, "tiled");

                var road = FindRoot(scene, FacilitySceneSetup.MainRoadName);
                Assert.IsNotNull(road, "MainRoad");
                var roadBounds = road.transform.Find("Road").GetComponent<Renderer>().bounds;
                Assert.Less(roadBounds.max.x, grid.MinXZ.x, "the main road runs outside the plot");
                Assert.AreEqual(routes.ToWorld(new Vector2(routes.RoadX, 0f)).x, roadBounds.center.x, 0.01f);
                Assert.Greater(roadBounds.max.z, grid.MaxXZ.y, "past the north edge");
                Assert.Less(roadBounds.min.z, grid.MinXZ.y, "past the south edge");
                Assert.Less(roadBounds.min.x, routes.ToWorld(new Vector2(routes.TruckLaneX - FacilityYardRoutes.HalfWidth, 0f)).x, "the trucks' lane is on the road");
                Assert.Greater(roadBounds.center.x, routes.ToWorld(new Vector2(routes.TruckLaneX + FacilityYardRoutes.HalfWidth, 0f)).x, "on its right-hand side");
                var grassBounds = site.transform.Find("Ground").GetComponent<Renderer>().bounds;
                Assert.AreEqual(grassBounds.max.z, roadBounds.max.z, 0.01f, "the road runs to the end of the grass");
                Assert.AreEqual(grassBounds.min.z, roadBounds.min.z, 0.01f);
                var connector = road.transform.Find("GateConnector").GetComponent<Renderer>().bounds;
                Assert.AreEqual(grid.MinXZ.x, connector.max.x, 0.01f, "the connector meets the gate");
                Assert.AreEqual(roadBounds.max.x, connector.min.x, 0.01f, "and the main road");

                var fence = FindRoot(scene, FacilitySceneSetup.FenceName);
                Assert.IsNotNull(fence, "Fence");
                foreach (var side in new[] { "FenceNorth", "FenceEast", "FenceSouth", "FenceWestNorth", "FenceWestSouth" })
                {
                    var kerb = fence.transform.Find(side);
                    var wire = fence.transform.Find(side + "Wire");
                    Assert.IsNotNull(kerb, side);
                    Assert.IsNotNull(wire, side + "'s wire");
                    Assert.Less(kerb.GetComponent<Renderer>().bounds.max.y, 0.3f, side + ": the yard shows over a low kerb");
                    Assert.AreEqual(FacilitySceneSetup.FenceTop, wire.GetComponent<Renderer>().bounds.max.y, 0.01f, side);
                    Assert.IsTrue(FacilityBuildMaterials.IsTransparent(wire.GetComponent<Renderer>().sharedMaterial), side + " is see-through");
                }

                var booth = fence.transform.Find("Booth");
                Assert.IsNotNull(booth);
                // The booth comes from its model slot (13 December): its renderers sit under the anchor.
                var boothRenderers = booth.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(boothRenderers.Length, 0, "the booth model");
                var boothBounds = boothRenderers[0].bounds;
                foreach (var renderer in boothRenderers)
                    boothBounds.Encapsulate(renderer.bounds);
                Assert.Greater(boothBounds.min.x, grid.MinXZ.x, "the booth stands inside the gate");
                var boothBox = FacilityYardScenery.Box(FacilityYardScenery.BoothIndex, FacilityPlotLayout.DefaultCellSize);
                var boothCenter = routes.ToWorld(boothBox.Center);
                Assert.AreEqual(boothCenter.x, boothBounds.center.x, 0.05f, "on its footprint");
                Assert.AreEqual(boothCenter.z, boothBounds.center.z, 0.05f);
                Assert.AreEqual(FacilityModelKit.BoothSize.x, boothBounds.size.x, 0.05f, "the roof's overhang, no more");
                Assert.AreEqual(FacilityModelKit.BoothHeight, boothBounds.max.y, 0.05f);
                var exitBarrier = fence.transform.Find("ExitBarrierPost");
                Assert.IsNotNull(exitBarrier, "the exit barrier beside the booth");
                Assert.Less(Vector3.Distance(booth.position, exitBarrier.position), 3f);
                Assert.IsNotNull(fence.transform.Find("BarrierPost"));
                var barriers = fence.GetComponent<FacilityGateBarriers>();
                Assert.IsNotNull(barriers, "the gate barriers raise their arms for the trucks");
                Assert.AreSame(fence.transform.Find(FacilitySceneSetup.EntryBarrierArmName), barriers.EntryArm);
                Assert.AreSame(fence.transform.Find(FacilitySceneSetup.ExitBarrierArmName), barriers.ExitArm);
                Assert.AreSame(loop, new SerializedObject(barriers).FindProperty("driver").objectReferenceValue);
                foreach (var arm in new[] { barriers.EntryArm, barriers.ExitArm })
                {
                    Assert.IsNotNull(arm);
                    Assert.AreEqual(FacilitySceneSetup.BarrierStripes, arm.childCount - 1, "striped boom and a counterweight");
                    Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(arm.GetChild(0).gameObject, StaticEditorFlags.BatchingStatic), "the arm moves");
                    Assert.AreEqual(FacilityGateBarriers.PivotHeight, arm.position.y, 0.001f, "it turns on the post's top");
                }

                Assert.Less(Quaternion.Angle(FacilityGateBarriers.ArmRotation(true, 0f), barriers.EntryArm.rotation), 0.01f, "down across the entry lane at start");
                Assert.Less(Quaternion.Angle(FacilityGateBarriers.ArmRotation(false, 0f), barriers.ExitArm.rotation), 0.01f);

                var decor = FindRoot(scene, FacilitySceneSetup.DecorName);
                Assert.IsNotNull(decor, "Decor");
                Assert.AreEqual(FacilityYardDecor.TreeCount, decor.transform.Find("Trees").childCount, "tree clusters");
                Assert.AreEqual(FacilityYardDecor.VehicleCount, decor.transform.Find("ParkedVehicles").childCount, "other companies' trucks");
                Assert.AreEqual(FacilityYardDecor.PalletStackCount, decor.transform.Find("PalletStacks").childCount);
                Assert.AreEqual(FacilityYardDecor.ContainerCount, decor.transform.Find(FacilitySceneSetup.ContainersName).childCount);
                Assert.AreEqual(FacilityYardDecor.EmptyTrailerCount, decor.transform.Find(FacilitySceneSetup.EmptyTrailersName).childCount);
                var quarter = decor.transform.Find(FacilitySceneSetup.QuarterName);
                Assert.IsNotNull(quarter, "the neighbours' depots and the street lamps");
                Assert.AreEqual(FacilitySurroundings.YardCount + FacilitySurroundings.DepotCount + 2 * FacilitySurroundings.LampCount, quarter.childCount);
                Assert.IsNotNull(decor.transform.Find("ParkingLot"));
                Assert.IsNotNull(decor.transform.Find("Guard"));
                Assert.IsTrue(GameObjectUtility.AreStaticEditorFlagsSet(decor.transform.Find("ParkedVehicles").GetChild(0).gameObject, StaticEditorFlags.BatchingStatic), "static decor is batched");

                var workersRoot = FindRoot(scene, FacilitySceneSetup.WorkersName);
                Assert.IsNotNull(workersRoot, "Workers");
                var workers = workersRoot.GetComponent<FacilityWorkers>();
                Assert.IsNotNull(workers);
                Assert.AreEqual(FacilityYardDecor.WorkerCount, workers.WorkerCount);
                Assert.AreEqual(FacilityWorkers.MaxVisible, workers.WorkerCount, "a pool of the visible maximum; the hired count picks how many walk");
                Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(workersRoot.transform.GetChild(0).gameObject, StaticEditorFlags.BatchingStatic), "walking workers are not static");
                Assert.IsNull(FindRoot(scene, "LoadingDock"), "the v2 loading dock is gone");
                Assert.IsNull(FindRoot(scene, "WaitingArea"), "the v2 waiting area is gone");

                var buildObject = FindRoot(scene, FacilityBuildMode.ObjectName);
                Assert.IsNotNull(buildObject, "BuildMode");
                var buildMode = buildObject.GetComponent<FacilityBuildMode>();
                Assert.IsNotNull(buildMode);
                Assert.AreSame(rig.GetComponent<FacilityGestures>(), buildMode.Gestures);
                Assert.Less(Vector3.Distance(FacilityPlotLayout.DefaultOrigin, buildMode.Layout.Origin), 0.001f);
                Assert.AreEqual(FacilityPlotLayout.DefaultCellSize, buildMode.Layout.CellSize, 0.001f);
                var materials = new SerializedObject(buildMode).FindProperty("materials");
                var ghost = materials.FindPropertyRelative("Ghost").objectReferenceValue as Material;
                Assert.IsNotNull(ghost, "ghost material");
                Assert.IsTrue(FacilityBuildMaterials.IsTransparent(ghost), "the ghost material is URP Unlit transparent");
                Assert.AreEqual("Universal Render Pipeline/Unlit", ghost.shader.name);
                Assert.IsNotNull(materials.FindPropertyRelative("Barrier").objectReferenceValue, "construction barrier material");
                Assert.IsNotNull(materials.FindPropertyRelative("Tape").objectReferenceValue, "construction tape material");
                Assert.IsNotNull(materials.FindPropertyRelative("PlotLine").objectReferenceValue, "plot line material");
                Assert.IsNotNull(materials.FindPropertyRelative("Closed").objectReferenceValue, "closed zone material");
                Assert.IsNotNull(materials.FindPropertyRelative("ColdPanel").objectReferenceValue, "cold room material");
                Assert.IsNotNull(materials.FindPropertyRelative("Machine").objectReferenceValue, "refrigeration unit material");
                Assert.IsNotNull(materials.FindPropertyRelative("Rubber").objectReferenceValue, "bumper material");
                Assert.IsNotNull(materials.FindPropertyRelative("RollDoor").objectReferenceValue, "roll-up door material for built ramps");
                Assert.IsNotNull(materials.FindPropertyRelative("DockLight").objectReferenceValue, "dock light material for built ramps");
                Assert.IsNotNull(materials.FindPropertyRelative("LampLight").objectReferenceValue, "warm lamp light for built ramps");
                Assert.AreSame(buildMode, loopSettings.FindProperty("buildMode").objectReferenceValue);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static GameObject FindRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                    return root;
            }

            return null;
        }
    }
}
