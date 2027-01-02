using System;
using LogistiCore.Backend;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Materials (and the few block meshes) for the structures built from primitives. Any missing one falls back to the
    /// primitive's default material or its whole mesh.
    /// </summary>
    [Serializable]
    public sealed class FacilityBuildMaterials
    {
        public Material Ghost;
        public Material Zone;
        public Material PlotLine;
        public Material Scaffold;
        public Material Foundation;
        public Material Concrete;
        public Material Safety;
        public Material Wall;
        public Material Roof;
        public Material Marking;
        public Material Pad;
        public Material Door;
        /// <summary>Red overlay for zones closed to building (the lanes, the dock apron, the waiting yard).</summary>
        public Material Closed;
        public Material ColdPanel;
        public Material Machine;
        public Material Rubber;
        /// <summary>Red-and-white construction barriers; Safety stands in when missing.</summary>
        public Material Barrier;
        /// <summary>Construction tape between the site's posts; Safety stands in when missing.</summary>
        public Material Tape;
        /// <summary>The coloured roll-up dock door; Door stands in when missing.</summary>
        public Material RollDoor;
        /// <summary>The dock light's lens, an unlit "emissive" colour (no real light); Safety stands in when missing.</summary>
        public Material DockLight;
        /// <summary>The warm light a ramp's lamp throws, a soft dot (no real light); no light is drawn when missing.</summary>
        public Material LampLight;
        /// <summary>The conveyor's belt (a striped texture that scrolls); Rubber stands in when missing.</summary>
        public Material Belt;
        /// <summary>The cartons riding the conveyor; Concrete stands in when missing.</summary>
        public Material Cargo;

        /// <summary>
        /// Unity's cube with only the faces the fixed camera sees (west, south, top), and for a shadow caster with all but
        /// the bottom one; Unity's cylinder without its ends. Structures are never turned, so nothing is missing in the
        /// picture (written by the scene setup, 24 December).
        /// </summary>
        public Mesh SeenBox;
        public Mesh ShadowBox;
        public Mesh Roller;
        public Mesh SeenRound;

        /// <summary>The painted sheet, and the dock's block with its faces on it: the yard side with the loading bridge, the floor with its tyre marks. The flat concrete stands in when missing.</summary>
        public Material Paint;
        public Mesh PaintedDock;

        /// <summary>A flat roof's block with the roof's sheet on it: the ramps' canopies, the cold room's roof.</summary>
        public Mesh PaintedCanopy;

        /// <summary>The ramp lamp's light on the wall round the door with the doorway left out, and the part that falls on the leaf (<see cref="FacilityStructureModels.LampRingMesh"/>).</summary>
        public Mesh LampRing;
        public Mesh LampLeaf;

        static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        static readonly int BlendId = Shader.PropertyToID("_Blend");
        static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
        static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
        static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        /// <summary>
        /// Switches a URP Unlit (or Lit) material to alpha-blended transparency: surface type, blend factors, no depth
        /// write, the transparent keyword, render type tag and queue. The editor's scene setup writes the ghost asset with
        /// it, and build mode applies it again to its runtime copy, so the ghost stays see-through even if the asset was
        /// saved opaque.
        /// </summary>
        public static void MakeTransparent(Material material)
        {
            if (material == null)
                return;
            SetIfPresent(material, SurfaceId, 1f);
            SetIfPresent(material, BlendId, 0f);
            SetIfPresent(material, SrcBlendId, (float)BlendMode.SrcAlpha);
            SetIfPresent(material, DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            SetIfPresent(material, SrcBlendAlphaId, (float)BlendMode.One);
            SetIfPresent(material, DstBlendAlphaId, (float)BlendMode.OneMinusSrcAlpha);
            SetIfPresent(material, ZWriteId, 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>True when the material is set up as <see cref="MakeTransparent"/> leaves it.</summary>
        public static bool IsTransparent(Material material)
        {
            return material != null
                && material.renderQueue >= (int)RenderQueue.Transparent
                && material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")
                && material.GetTag("RenderType", false) == "Transparent"
                && (!material.HasProperty(ZWriteId) || material.GetFloat(ZWriteId) == 0f);
        }

        static void SetIfPresent(Material material, int id, float value)
        {
            if (material.HasProperty(id))
                material.SetFloat(id, value);
        }
    }

    /// <summary>
    /// Low-poly placeholder models for the buildable structures, made of Unity primitives at runtime. A model is built in
    /// local space with its footprint width (backend x) along local +X and height (backend y) along local −Z, centered on
    /// the footprint; local −Z is its south side, the building's dock face (see <see cref="FacilityPlotLayout"/>).
    /// Built when the scene is generated or the facility state changes, never per frame.
    /// </summary>
    public static class FacilityStructureModels
    {
        public const float ScaffoldHeight = 3f;
        public const float GhostHeight = 0.6f;

        /// <summary>Height of the loading dock floor: the forklift drives on it and the trailer floor meets it.</summary>
        public const float DockHeight = 1.2f;

        /// <summary>
        /// Height of a building wing an extra ramp adds: the base warehouse's eaves (<see cref="WarehouseHeight"/>), so a
        /// ramp gauge above a wing's door has the same wall behind it as the starter ramps and never sits on a roof.
        /// </summary>
        public const float WingHeight = WarehouseHeight;

        /// <summary>Top of a dock door in the dock face; the ramp gauge sits above it.</summary>
        public const float DoorHeight = 4.4f;

        public const float ColdRoomHeight = 6.5f;

        /// <summary>Wall height of the base warehouse (the generated scene's building).</summary>
        public const float WarehouseHeight = 9f;

        /// <summary>Height above the ground where world-space UI (construction progress) can sit for a structure type.</summary>
        public static float LabelHeight(string structureType)
        {
            switch (structureType)
            {
                case ClientFacilityVocabulary.ColdRoom:
                    return ColdRoomHeight + 2.5f;
                case ClientFacilityVocabulary.ExtraRamp:
                    return WingHeight + 1f;
                default:
                    return ScaffoldHeight + 0.5f;
            }
        }

        public static void BuildCompleted(string structureType, Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials, FacilityModelKit kit = null)
        {
            switch (structureType)
            {
                case ClientFacilityVocabulary.ExtraRamp:
                    BuildRamp(parent, cellSize, w, h, materials, kit);
                    break;
                case ClientFacilityVocabulary.ColdRoom:
                    BuildColdRoom(parent, cellSize, w, h, materials, kit);
                    break;
                default:
                    var m = materials ?? new FacilityBuildMaterials();
                    Block(m, "Body", parent, new Vector3(0f, 0.5f, 0f), new Vector3(w * cellSize - 0.2f, 1f, h * cellSize - 0.2f), m.Concrete, true);
                    break;
            }
        }

        /// <summary>
        /// A loading dock on the building's south face (FACILITY_CONTRACT §0.3 ramp cells, 4 × 4 m): the dock floor out to
        /// the bay with a leveler and bumpers at its south edge, and in the face behind it (local +Z edge) a coloured
        /// roll-up door in a dark frame with its drum above (with the kit's buildings the frame is open and the hall behind it
        /// shows while the door is up), a yellow header, a shallow canopy and a dock light beside the
        /// door (an unlit lens, no real light). The ramp gauge hangs above the door's top centre
        /// (<see cref="GaugeAnchorHeight"/>, <see cref="GaugeAnchorOut"/>). The starter ramps and the built extra ramps use the same model; an extra
        /// ramp's building wing is <see cref="BuildWing"/>. About twenty boxes.
        /// <para>
        /// With a <paramref name="kit"/>, the door leaf is the <see cref="FacilityModelKit.RampDoor"/> slot (an anchor named
        /// "Door", stretched to the opening, that the door animator shrinks) and the conveyor beside the door the
        /// <see cref="FacilityModelKit.Conveyor"/> slot; an empty slot builds those primitives.
        /// </para>
        /// </summary>
        public static void BuildRamp(Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials, FacilityModelKit kit = null)
        {
            var m = materials ?? new FacilityBuildMaterials();
            var rollDoor = m.RollDoor != null ? m.RollDoor : m.Door;
            var lens = m.DockLight != null ? m.DockLight : m.Safety;
            var frame = m.Rubber != null ? m.Rubber : m.Door;
            var lx = w * cellSize;
            var lz = h * cellSize;
            var south = -lz * 0.5f;
            var north = lz * 0.5f;
            var painted = m.Paint != null && m.PaintedDock != null;
            var platform = Block(m, "Platform", parent, new Vector3(0f, DockHeight * 0.5f, 0f), new Vector3(lx - 0.1f, DockHeight, lz), painted ? m.Paint : m.Concrete, true);
            if (painted)
                platform.GetComponent<MeshFilter>().sharedMesh = m.PaintedDock;
            Block(m, "Leveler", parent, new Vector3(0f, DockHeight + 0.02f, south + 0.35f), new Vector3(lx * 0.65f, 0.05f, 0.7f), m.Safety, false);
            Block(m, "EdgeStripe", parent, new Vector3(0f, DockHeight - 0.12f, south - 0.01f), new Vector3(lx - 0.1f, 0.24f, 0.04f), m.Safety, false);
            Block(m, "BumperLeft", parent, new Vector3(-lx * 0.38f, DockHeight * 0.65f, south - 0.05f), new Vector3(0.35f, 0.5f, 0.1f), m.Rubber, true);
            Block(m, "BumperRight", parent, new Vector3(lx * 0.38f, DockHeight * 0.65f, south - 0.05f), new Vector3(0.35f, 0.5f, 0.1f), m.Rubber, true);

            var doorWidth = DoorWidth(lx);
            var doorHeight = DoorHeight - DockHeight;
            var doorZ = north - DoorInset;
            // The kit's buildings have a real opening here; the primitive walls are whole, so a dark board stands for it.
            var openWall = FacilityModelKit.Resolve(kit, FacilityModelKit.WarehouseBase) != null && FacilityModelKit.Resolve(kit, FacilityModelKit.Wing) != null;
            if (openWall)
            {
                for (var side = -1; side <= 1; side += 2)
                    Block(m, side < 0 ? "DoorFrame" : "DoorFrameEast", parent, new Vector3(side * (doorWidth + 0.25f) * 0.5f, DockHeight + doorHeight * 0.5f + 0.1f, north - 0.03f), new Vector3(0.25f, doorHeight + 0.2f, 0.06f), frame, false);
            }
            else
                Block(m, "DoorFrame", parent, new Vector3(0f, DockHeight + doorHeight * 0.5f + 0.1f, north - 0.03f), new Vector3(doorWidth + 0.5f, doorHeight + 0.2f, 0.06f), frame, false);
            GameObject door;
            Transform[] slats;
            var doorCenter = new Vector3(0f, DockHeight + doorHeight * 0.5f, doorZ);
            var doorScale = new Vector3(doorWidth, doorHeight, DoorThickness);
            if (FacilityModelKit.Resolve(kit, FacilityModelKit.RampDoor) != null)
            {
                // The slot model fills a unit box; the anchor is stretched to the opening after placing.
                door = new GameObject("Door");
                door.transform.SetParent(parent, false);
                door.transform.localPosition = doorCenter;
                FacilityModelSlot.Place(kit, FacilityModelKit.RampDoor, door.transform, FacilityModelKit.RampDoorCenter, FacilityModelKit.RampDoorSize, castShadows: false);
                door.transform.localScale = doorScale;
                slats = Array.Empty<Transform>();
            }
            else
            {
                door = Block(m, "Door", parent, doorCenter, doorScale, rollDoor, false);
                slats = new Transform[DoorSlats];
                for (var i = 1; i <= DoorSlats; i++)
                {
                    var y = DockHeight + doorHeight * i / (DoorSlats + 1f);
                    slats[i - 1] = Block(m, "Slat" + i, parent, new Vector3(0f, y, doorZ - 0.05f), new Vector3(doorWidth - 0.1f, 0.06f, 0.02f), m.Door, false).transform;
                }
            }

            // The door rolls up while a truck docks (FacilityDockDoor); its block and slats are never batched static.
            var dockDoor = parent.GetComponent<FacilityDockDoor>();
            if (dockDoor == null)
                dockDoor = parent.gameObject.AddComponent<FacilityDockDoor>();
            dockDoor.Configure(door.transform, slats);

            Block(m, "DoorHeader", parent, new Vector3(0f, DoorHeight + 0.15f, north - 0.1f), new Vector3(doorWidth + 0.5f, 0.3f, 0.14f), m.Safety, false);
            Block(m, "Drum", parent, new Vector3(0f, DoorHeight + 0.55f, north - 0.25f), new Vector3(doorWidth + 0.2f, 0.4f, 0.4f), m.Machine != null ? m.Machine : m.Door, false);
            PaintedRoof(m, Block(m, "Canopy", parent, new Vector3(0f, CanopyHeight, north - CanopyDepth * 0.5f), new Vector3(lx - 0.2f, 0.12f, CanopyDepth), m.Roof, true));

            // The dock light: a dark housing on an arm east of the door, its lens facing the bay.
            var lightX = doorWidth * 0.5f + 0.35f;
            Block(m, "DockLightArm", parent, new Vector3(lightX, DockLightHeight, north - 0.25f), new Vector3(0.08f, 0.08f, 0.5f), frame, false);
            Block(m, "DockLightHousing", parent, new Vector3(lightX, DockLightHeight, north - 0.55f), new Vector3(0.32f, 0.32f, 0.3f), frame, false);
            Block(m, "DockLight", parent, new Vector3(lightX, DockLightHeight, north - 0.72f), new Vector3(0.24f, 0.24f, 0.06f), lens, false);

            // What the lamp lights: the wall round the door, the dock floor and the ground in front of the dock.
            if (m.LampLight != null)
            {
                var wall = LampLight("LampWall", parent, new Vector3(0f, LampWallHeight, north - LampWallOut), new Vector2(lx + LampWallSpread, LampWallTall), false, m.LampLight);
                if (openWall && m.LampRing != null && m.LampLeaf != null)
                {
                    // Nothing of it hangs in the open doorway: the leaf carries its own part up with it, and the hall is lit from within.
                    wall.GetComponent<MeshFilter>().sharedMesh = m.LampRing;
                    var leaf = LampLight("LampLeaf", door.transform, new Vector3(-0.013f, 0.009f, -LampLeafOut), Vector2.one, false, m.LampLight);
                    leaf.GetComponent<MeshFilter>().sharedMesh = m.LampLeaf;
                    LampLight("LampHall", parent, new Vector3(1.2f, DockHeight + 0.03f, north + 1.7f), new Vector2(6.4f, 5.2f), true, m.LampLight);
                }

                LampLight("LampFloor", parent, new Vector3(0f, DockHeight + 0.06f, 0f), new Vector2(lx, lz), true, m.LampLight);
                LampLight("LampGround", parent, new Vector3(0f, 0.08f, south - 2.2f), new Vector2(lx + 4f, 9f), true, m.LampLight);
            }

            // The conveyor on the dock floor west of the door (the forklift drives through the door's middle, the dock
            // light is east): it runs into the building while the door is up.
            var conveyor = new GameObject(ConveyorName).transform;
            conveyor.SetParent(parent, false);
            conveyor.localPosition = ConveyorPosition(lx, lz);
            if (FacilityModelSlot.Place(kit, FacilityModelKit.Conveyor, conveyor, FacilityModelKit.ConveyorCenter, FacilityModelKit.ConveyorSize) == null)
                BuildConveyorPrimitives(conveyor, m);
            var belt = conveyor.gameObject.AddComponent<FacilityConveyor>();
            belt.Configure(dockDoor);
        }

        static void PaintedRoof(FacilityBuildMaterials m, GameObject roof)
        {
            if (m.Paint == null || m.PaintedCanopy == null)
                return;
            roof.GetComponent<MeshFilter>().sharedMesh = m.PaintedCanopy;
            roof.GetComponent<MeshRenderer>().sharedMaterial = m.Paint;
        }

        /// <summary>One soft patch of lamp light, standing before a wall (facing the yard, −Z) or lying on the ground.</summary>
        static GameObject LampLight(string name, Transform parent, Vector3 localPosition, Vector2 size, bool flat, Material material)
        {
            var patch = GameObject.CreatePrimitive(PrimitiveType.Quad);
            patch.name = name;
            patch.transform.SetParent(parent, false);
            patch.transform.localPosition = localPosition;
            patch.transform.localRotation = flat ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            patch.transform.localScale = new Vector3(size.x, size.y, 1f);
            RemoveCollider(patch);
            var renderer = patch.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return patch;
        }

        // The lamp's light on the wall: how high its middle is, how far out it hangs, how much wider than the ramp and how tall.
        const float LampWallHeight = DockHeight + 1.9f;
        const float LampWallOut = 0.32f;
        const float LampWallSpread = 5f;

        /// <summary>How far before the leaf's middle its light lies, in leaf thicknesses: just clear of its ribs.</summary>
        const float LampLeafOut = 0.95f;
        const float LampWallTall = 8f;

        /// <summary>
        /// The lamp's light on the wall as a unit sheet (like Unity's quad) with the doorway of a ramp <paramref name="moduleWidth"/>
        /// wide left out, as the camera sees it through a sheet that hangs a little in front of the wall.
        /// </summary>
        public static Mesh LampRingMesh(float moduleWidth, Vector3 toCamera)
        {
            // Where a look at the leaf's front crosses the sheet.
            var perOut = (LampWallOut - DoorInset - DoorThickness * 0.5f) / -toCamera.z;
            var shift = new Vector2(toCamera.x * perOut, toCamera.y * perOut);
            var hole = Doorway(moduleWidth, shift);
            float[] xs = { -0.5f, hole.xMin, hole.xMax, 0.5f };
            float[] ys = { -0.5f, hole.yMin, hole.yMax, 0.5f };
            var vertices = new Vector3[16];
            var uv = new Vector2[16];
            for (var i = 0; i < 16; i++)
            {
                vertices[i] = new Vector3(xs[i % 4], ys[i / 4], 0f);
                uv[i] = new Vector2(vertices[i].x + 0.5f, vertices[i].y + 0.5f);
            }

            var triangles = new int[8 * 6];
            var at = 0;
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    if (row == 1 && column == 1)
                        continue;
                    var corner = row * 4 + column;
                    triangles[at++] = corner;
                    triangles[at++] = corner + 4;
                    triangles[at++] = corner + 1;
                    triangles[at++] = corner + 1;
                    triangles[at++] = corner + 4;
                    triangles[at++] = corner + 5;
                }
            }

            return Sheet("LampRing", vertices, uv, triangles);
        }

        /// <summary>The lamp's light on the shut door leaf: a unit sheet that shows the middle of the same soft picture.</summary>
        public static Mesh LampLeafMesh(float moduleWidth)
        {
            var part = Doorway(moduleWidth, Vector2.zero);
            return Sheet(
                "LampLeaf",
                new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) },
                new[]
                {
                    new Vector2(part.xMin + 0.5f, part.yMin + 0.5f), new Vector2(part.xMin + 0.5f, part.yMax + 0.5f),
                    new Vector2(part.xMax + 0.5f, part.yMax + 0.5f), new Vector2(part.xMax + 0.5f, part.yMin + 0.5f)
                },
                new[] { 0, 1, 2, 0, 2, 3 });
        }

        /// <summary>The doorway in the lamp sheet's own unit space, moved by <paramref name="shift"/> metres.</summary>
        static Rect Doorway(float moduleWidth, Vector2 shift)
        {
            var width = moduleWidth + LampWallSpread;
            var half = DoorWidth(moduleWidth) * 0.5f;
            return Rect.MinMaxRect(
                (shift.x - half) / width,
                (shift.y + DockHeight - LampWallHeight) / LampWallTall,
                (shift.x + half) / width,
                (shift.y + DoorHeight - LampWallHeight) / LampWallTall);
        }

        static Mesh Sheet(string name, Vector3[] vertices, Vector2[] uv, int[] triangles)
        {
            var normals = new Vector3[vertices.Length];
            for (var i = 0; i < normals.Length; i++)
                normals[i] = Vector3.back;
            var mesh = new Mesh { name = name, vertices = vertices, uv = uv, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Name of the conveyor's anchor on a ramp.</summary>
        public const string ConveyorName = "Conveyor";

        /// <summary>Thickness of the door leaf.</summary>
        public const float DoorThickness = 0.08f;

        /// <summary>
        /// Where the conveyor's anchor stands on a ramp module <paramref name="moduleWidth"/> × <paramref name="moduleDepth"/>
        /// metres (ramp-local): on the dock floor, in the strip west of the forklift's path, its north end at the dock face.
        /// </summary>
        public static Vector3 ConveyorPosition(float moduleWidth, float moduleDepth)
        {
            var size = FacilityModelKit.ConveyorSize;
            return new Vector3(-moduleWidth * 0.5f + 0.4f + size.x * 0.5f, DockHeight, moduleDepth * 0.5f - 0.12f - size.z * 0.5f);
        }

        /// <summary>
        /// The primitive belt conveyor in its slot box (conveyor-local, running along +Z): legs, side rails, a dark bed, the
        /// striped belt (a quad, so its texture scrolls along the belt; named "Belt"), a roller at each end ("Roller0",
        /// "Roller1") and two cartons riding it ("Carton0", "Carton1"). About a dozen boxes.
        /// </summary>
        public static void BuildConveyorPrimitives(Transform parent, FacilityBuildMaterials materials)
        {
            var m = materials ?? new FacilityBuildMaterials();
            var frame = m.Machine != null ? m.Machine : m.Concrete;
            var belt = m.Belt != null ? m.Belt : m.Rubber;
            var cargo = m.Cargo != null ? m.Cargo : m.Concrete;
            var size = FacilityModelKit.ConveyorSize;
            var halfX = size.x * 0.5f;
            var halfZ = size.z * 0.5f;
            var top = BeltTop;
            for (var i = 0; i < 4; i++)
            {
                var x = (i & 1) == 0 ? -halfX + 0.06f : halfX - 0.06f;
                var z = (i & 2) == 0 ? -halfZ + 0.2f : halfZ - 0.2f;
                ShadowBlock(m, "Leg" + i, parent, new Vector3(x, (top - 0.1f) * 0.5f, z), new Vector3(0.06f, top - 0.1f, 0.06f), frame, false);
            }

            ShadowBlock(m, "RailLeft", parent, new Vector3(-halfX + 0.03f, top - 0.02f, 0f), new Vector3(0.06f, 0.16f, size.z), frame, true);
            ShadowBlock(m, "RailRight", parent, new Vector3(halfX - 0.03f, top - 0.02f, 0f), new Vector3(0.06f, 0.16f, size.z), frame, true);
            ShadowBlock(m, "Bed", parent, new Vector3(0f, top - 0.06f, 0f), new Vector3(size.x - 0.12f, 0.1f, size.z - 0.1f), m.Rubber, false);

            var beltQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            beltQuad.name = "Belt";
            beltQuad.transform.SetParent(parent, false);
            beltQuad.transform.localPosition = new Vector3(0f, top + 0.005f, 0f);
            beltQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            beltQuad.transform.localScale = new Vector3(size.x - 0.14f, size.z - 0.2f, 1f);
            RemoveCollider(beltQuad);
            var beltRenderer = beltQuad.GetComponent<MeshRenderer>();
            if (belt != null)
                beltRenderer.sharedMaterial = belt;
            beltRenderer.shadowCastingMode = ShadowCastingMode.Off;

            Roller(m, "Roller0", parent, new Vector3(0f, top - 0.04f, -halfZ + 0.08f), size.x - 0.12f, frame);
            Roller(m, "Roller1", parent, new Vector3(0f, top - 0.04f, halfZ - 0.08f), size.x - 0.12f, frame);
            ShadowBlock(m, "Carton0", parent, new Vector3(0f, top + 0.16f, -0.5f), new Vector3(0.38f, 0.3f, 0.42f), cargo, false);
            ShadowBlock(m, "Carton1", parent, new Vector3(0f, top + 0.13f, 0.7f), new Vector3(0.32f, 0.24f, 0.34f), cargo, false);
        }

        /// <summary>Height of the conveyor's belt surface over its floor.</summary>
        public const float BeltTop = 0.6f;

        /// <summary>The door leaf of the default <see cref="FacilityModelKit.RampDoor"/> prefab, in its unit box: the leaf and its slats.</summary>
        public static void BuildDoorLeafPrimitives(Transform parent, FacilityBuildMaterials materials)
        {
            var m = materials ?? new FacilityBuildMaterials();
            var rollDoor = m.RollDoor != null ? m.RollDoor : m.Door;
            Block(m, "Leaf", parent, Vector3.zero, Vector3.one, rollDoor, false);
            for (var i = 1; i <= DoorSlats; i++)
            {
                var y = i / (DoorSlats + 1f) - 0.5f;
                Block(m, "Slat" + i, parent, new Vector3(0f, y, -0.62f), new Vector3(0.96f, 0.02f, 0.25f), m.Door, false);
            }
        }

        /// <summary>The base warehouse on a footprint (centred on it): walls, roof with its overhang and plinth.</summary>
        public static void BuildWarehouse(Transform parent, float footprintX, float footprintZ, FacilityBuildMaterials materials, FacilityModelKit kit = null)
        {
            FacilityModelKit.BuildingBox(FacilityModelKit.WarehouseBase, footprintX, footprintZ, out var center, out var size);
            if (FacilityModelSlot.Place(kit, FacilityModelKit.WarehouseBase, parent, center, size) != null)
                return;
            BuildWarehousePrimitives(parent, footprintX, footprintZ, materials);
        }

        /// <summary>The primitive base warehouse (the default <see cref="FacilityModelKit.WarehouseBase"/> prefab).</summary>
        public static void BuildWarehousePrimitives(Transform parent, float footprintX, float footprintZ, FacilityBuildMaterials materials)
        {
            var m = materials ?? new FacilityBuildMaterials();
            Block(m, "Walls", parent, new Vector3(0f, WarehouseHeight * 0.5f, 0f), new Vector3(footprintX, WarehouseHeight, footprintZ), m.Wall, true);
            Block(m, "Roof", parent, new Vector3(0f, WarehouseHeight + 0.2f, 0f), new Vector3(footprintX + 0.6f, 0.4f, footprintZ + 0.6f), m.Roof, true);
            Block(m, "Plinth", parent, new Vector3(0f, 0.25f, 0f), new Vector3(footprintX + 0.3f, 0.5f, footprintZ + 0.3f), m.Concrete, true);
        }

        static void Roller(FacilityBuildMaterials materials, string name, Transform parent, Vector3 localPosition, float length, Material material)
        {
            // The cylinder is 2 units tall along Y; turned onto X it becomes a roller along the belt's width.
            var roller = Shape(name, PrimitiveType.Cylinder, materials.Roller);
            roller.transform.SetParent(parent, false);
            roller.transform.localPosition = localPosition;
            roller.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            roller.transform.localScale = new Vector3(0.12f, length * 0.5f, 0.12f);
            var renderer = roller.GetComponent<MeshRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Width of a ramp's roll-up door on a module <paramref name="moduleWidth"/> metres wide.</summary>
        public static float DoorWidth(float moduleWidth)
        {
            return Mathf.Max(0.5f, moduleWidth - 1.2f);
        }

        /// <summary>Horizontal slats on a roll-up door.</summary>
        public const int DoorSlats = 4;

        /// <summary>True for the moving parts of a ramp's roll-up door ("Door", "Slat1".."Slat4"): never static.</summary>
        public static bool IsDoorPart(string name)
        {
            return name == "Door" || (name != null && name.StartsWith("Slat", StringComparison.Ordinal));
        }

        /// <summary>Height of the dock light beside the door.</summary>
        public const float DockLightHeight = 3.6f;

        /// <summary>The ramp canopy: high above the door and shallow, so the door stays in view from the isometric camera.</summary>
        public const float CanopyHeight = DoorHeight + 1.1f;
        public const float CanopyDepth = 1.2f;

        /// <summary>How far the roll-up door's plane stands out from the dock face (the ramp module's north edge).</summary>
        public const float DoorInset = 0.08f;

        /// <summary>
        /// The ramp gauge's anchor: exactly the top centre of the ramp's roll-up door (the door's top edge at
        /// <see cref="DoorHeight"/>, in the door's plane <see cref="DoorInset"/> out from the dock face, at the ramp's
        /// centre). The truck yard reports it as the ramp's door position (<see cref="FacilityYardRoutes.Door"/>); the HUD
        /// hangs the gauge above it.
        /// </summary>
        public const float GaugeAnchorHeight = DoorHeight;
        public const float GaugeAnchorOut = DoorInset;

        /// <summary>
        /// The building wing an extra ramp adds (FACILITY_CONTRACT §0.3 dock slot wing): a lower warehouse block east of
        /// the base building, so the dock face grows outward with every extra ramp.
        /// </summary>
        public static void BuildWing(Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials, FacilityModelKit kit = null)
        {
            var lx = w * cellSize;
            var lz = h * cellSize;
            FacilityModelKit.BuildingBox(FacilityModelKit.Wing, lx, lz, out var center, out var size);
            if (FacilityModelSlot.Place(kit, FacilityModelKit.Wing, parent, center, size) != null)
                return;
            BuildWingPrimitives(parent, lx, lz, materials);
        }

        /// <summary>The primitive wing on a footprint <paramref name="lx"/> × <paramref name="lz"/> metres (the default <see cref="FacilityModelKit.Wing"/> prefab).</summary>
        public static void BuildWingPrimitives(Transform parent, float lx, float lz, FacilityBuildMaterials materials)
        {
            var m = materials ?? new FacilityBuildMaterials();
            Block(m, "Plinth", parent, new Vector3(0f, 0.25f, 0f), new Vector3(lx, 0.5f, lz), m.Concrete, true);
            Block(m, "Walls", parent, new Vector3(0f, WingHeight * 0.5f, 0f), new Vector3(lx - 0.1f, WingHeight, lz - 0.1f), m.Wall, true);
            Block(m, "Roof", parent, new Vector3(0f, WingHeight + 0.15f, 0f), new Vector3(lx + 0.2f, 0.3f, lz + 0.3f), m.Roof, true);
        }

        /// <summary>The cold room: an insulated section against the building with its door south and a refrigeration unit on the roof.</summary>
        public static void BuildColdRoom(Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials, FacilityModelKit kit = null)
        {
            var lx = w * cellSize;
            var lz = h * cellSize;
            FacilityModelKit.BuildingBox(FacilityModelKit.ColdRoom, lx, lz, out var center, out var size);
            if (FacilityModelSlot.Place(kit, FacilityModelKit.ColdRoom, parent, center, size) != null)
                return;
            BuildColdRoomPrimitives(parent, lx, lz, materials);
        }

        /// <summary>The primitive cold room on a footprint <paramref name="lx"/> × <paramref name="lz"/> metres (the default <see cref="FacilityModelKit.ColdRoom"/> prefab).</summary>
        public static void BuildColdRoomPrimitives(Transform parent, float lx, float lz, FacilityBuildMaterials materials)
        {
            var m = materials ?? new FacilityBuildMaterials();
            var panel = m.ColdPanel != null ? m.ColdPanel : m.Wall;
            var machine = m.Machine != null ? m.Machine : m.Concrete;
            var bodyHeight = ColdRoomHeight - 0.5f;
            Block(m, "Plinth", parent, new Vector3(0f, 0.25f, 0f), new Vector3(lx - 0.1f, 0.5f, lz - 0.1f), m.Concrete, true);
            Block(m, "Walls", parent, new Vector3(0f, 0.5f + bodyHeight * 0.5f, 0f), new Vector3(lx - 0.3f, bodyHeight, lz - 0.3f), panel, true);
            PaintedRoof(m, Block(m, "Roof", parent, new Vector3(0f, ColdRoomHeight + 0.1f, 0f), new Vector3(lx - 0.1f, 0.2f, lz - 0.1f), m.Roof, true));
            Block(m, "Door", parent, new Vector3(0f, 2f, -lz * 0.5f + 0.1f), new Vector3(lx * 0.35f, 3f, 0.12f), m.Door, true);
            Block(m, "DoorStrip", parent, new Vector3(0f, 3.65f, -lz * 0.5f + 0.08f), new Vector3(lx * 0.4f, 0.2f, 0.12f), m.Safety, false);

            var unit = new GameObject("RefrigerationUnit").transform;
            unit.SetParent(parent, false);
            unit.localPosition = new Vector3(0f, ColdRoomHeight + 0.2f, lz * 0.15f);
            Block(m, "Housing", unit, new Vector3(0f, 0.55f, 0f), new Vector3(lx * 0.5f, 1.1f, lz * 0.3f), machine, true);
            Fan(m, "FanA", unit, new Vector3(-lx * 0.12f, 1.15f, 0f));
            Fan(m, "FanB", unit, new Vector3(lx * 0.12f, 1.15f, 0f));
            Block(m, "Pipe", unit, new Vector3(lx * 0.3f, -1.2f, 0f), new Vector3(0.25f, 2.6f, 0.25f), machine, true);
        }

        static void Fan(FacilityBuildMaterials materials, string name, Transform parent, Vector3 localPosition)
        {
            var material = materials.Rubber;
            var fan = Shape(name, PrimitiveType.Cylinder, materials.SeenRound);
            fan.transform.SetParent(parent, false);
            fan.transform.localPosition = localPosition;
            fan.transform.localScale = new Vector3(1.1f, 0.06f, 1.1f);
            var renderer = fan.GetComponent<MeshRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Foundation slab with corner posts and rails: the "under construction" look for any structure.</summary>
        public static void BuildScaffold(Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials)
        {
            var lx = w * cellSize;
            var lz = h * cellSize;
            var m = materials ?? new FacilityBuildMaterials();
            Block(m, "Foundation", parent, new Vector3(0f, 0.15f, 0f), new Vector3(lx - 0.4f, 0.3f, lz - 0.4f), m.Foundation, true);

            var px = lx * 0.5f - 0.35f;
            var pz = lz * 0.5f - 0.35f;
            var postScale = new Vector3(0.15f, ScaffoldHeight, 0.15f);
            var postY = ScaffoldHeight * 0.5f;
            Block(m, "PostA", parent, new Vector3(-px, postY, -pz), postScale, m.Scaffold, true);
            Block(m, "PostB", parent, new Vector3(px, postY, -pz), postScale, m.Scaffold, true);
            Block(m, "PostC", parent, new Vector3(-px, postY, pz), postScale, m.Scaffold, true);
            Block(m, "PostD", parent, new Vector3(px, postY, pz), postScale, m.Scaffold, true);
            Block(m, "RailFront", parent, new Vector3(0f, ScaffoldHeight, -pz), new Vector3(px * 2f, 0.12f, 0.12f), m.Scaffold, true);
            Block(m, "RailBack", parent, new Vector3(0f, ScaffoldHeight, pz), new Vector3(px * 2f, 0.12f, 0.12f), m.Scaffold, true);
            Block(m, "RailLeft", parent, new Vector3(-px, ScaffoldHeight, 0f), new Vector3(0.12f, 0.12f, pz * 2f), m.Scaffold, true);
            Block(m, "RailRight", parent, new Vector3(px, ScaffoldHeight, 0f), new Vector3(0.12f, 0.12f, pz * 2f), m.Scaffold, true);
            Block(m, "RailMid", parent, new Vector3(0f, ScaffoldHeight * 0.5f, -pz), new Vector3(px * 2f, 0.1f, 0.1f), m.Scaffold, true);
        }

        /// <summary>The name of the wall that goes up inside a construction site's scaffold as the build progresses.</summary>
        public const string RiseName = "Rise";

        /// <summary>The top of a site's foundation slab: where the rising wall stands.</summary>
        public const float FoundationTop = 0.3f;

        /// <summary>How far in from the scaffold's posts the rising wall stays, in metres.</summary>
        const float RiseInset = 0.75f;

        /// <summary>The rising wall's full height: it stops just under the scaffold's top rail.</summary>
        public static float RiseHeight => ScaffoldHeight - FoundationTop - 0.2f;

        /// <summary>
        /// Shows a site's rising wall at <paramref name="progress"/> (0..1, the backend's construction progress): hidden
        /// before the first course, then a block standing on the foundation, as tall as the progress. Does not allocate.
        /// </summary>
        public static void PoseRise(Transform rise, float progress)
        {
            if (rise == null)
                return;

            var height = RiseHeight * Mathf.Clamp01(progress);
            var shown = height > 0.02f;
            if (rise.gameObject.activeSelf != shown)
                rise.gameObject.SetActive(shown);
            if (!shown)
                return;

            var scale = rise.localScale;
            rise.localScale = new Vector3(scale.x, height, scale.z);
            var position = rise.localPosition;
            rise.localPosition = new Vector3(position.x, FoundationTop + height * 0.5f, position.z);
        }

        /// <summary>
        /// The construction site on a slot (w × h cells): a foundation slab, the scaffold with the wall that rises inside
        /// it (<see cref="PoseRise"/>), red-and-white barriers along its south side and construction tape on posts
        /// around it. Low poly: about twenty boxes.
        /// </summary>
        public static void BuildConstructionSite(Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials)
        {
            var m = materials ?? new FacilityBuildMaterials();
            var lx = w * cellSize;
            var lz = h * cellSize;
            BuildScaffold(parent, cellSize, w, h, m);
            // The wall that goes up inside the scaffold; hidden until the build has progress to show.
            var rise = Block(m, RiseName, parent, new Vector3(0f, FoundationTop, 0f), new Vector3(Mathf.Max(0.2f, lx - RiseInset * 2f), 0.01f, Mathf.Max(0.2f, lz - RiseInset * 2f)), m.Wall, true);
            PoseRise(rise.transform, 0f);

            var barrier = m.Barrier != null ? m.Barrier : m.Safety;
            var tape = m.Tape != null ? m.Tape : m.Safety;
            var south = -lz * 0.5f - 0.6f;
            var count = Mathf.Max(2, Mathf.FloorToInt(lx / 1.6f));
            var span = lx / count;
            for (var i = 0; i < count; i++)
            {
                var x = -lx * 0.5f + span * (i + 0.5f);
                Block(m, "Barrier" + i, parent, new Vector3(x, 0.4f, south), new Vector3(span - 0.25f, 0.8f, 0.35f), (i & 1) == 0 ? barrier : m.Marking, true);
            }

            var hx = lx * 0.5f + 0.3f;
            var hz = lz * 0.5f + 0.3f;
            var postScale = new Vector3(0.1f, 1.1f, 0.1f);
            Block(m, "TapePostA", parent, new Vector3(-hx, 0.55f, hz), postScale, m.Marking, false);
            Block(m, "TapePostB", parent, new Vector3(hx, 0.55f, hz), postScale, m.Marking, false);
            Block(m, "TapePostC", parent, new Vector3(-hx, 0.55f, -hz), postScale, m.Marking, false);
            Block(m, "TapePostD", parent, new Vector3(hx, 0.55f, -hz), postScale, m.Marking, false);
            Block(m, "TapeNorth", parent, new Vector3(0f, 0.95f, hz), new Vector3(hx * 2f, 0.08f, 0.02f), tape, false);
            Block(m, "TapeSouth", parent, new Vector3(0f, 0.95f, -hz), new Vector3(hx * 2f, 0.08f, 0.02f), tape, false);
            Block(m, "TapeWest", parent, new Vector3(-hx, 0.95f, 0f), new Vector3(0.02f, 0.08f, hz * 2f), tape, false);
            Block(m, "TapeEast", parent, new Vector3(hx, 0.95f, 0f), new Vector3(0.02f, 0.08f, hz * 2f), tape, false);
        }

        /// <summary>
        /// The ghost of a structure on its assigned place, in <paramref name="material"/> (made see-through by the caller):
        /// an extra ramp shows its dock and, when its slot has one, its building wing at <paramref name="wingOffset"/>
        /// (world metres from the ramp's centre); a cold room shows its insulated block. Returns the renderers so the caller
        /// can tint them.
        /// </summary>
        public static Renderer[] BuildGhost(
            string structureType,
            Transform parent,
            float cellSize,
            int w,
            int h,
            bool hasWing,
            Vector3 wingOffset,
            int wingW,
            int wingH,
            Material material)
        {
            switch (structureType)
            {
                case ClientFacilityVocabulary.ExtraRamp:
                    Block(null, "Dock", parent, new Vector3(0f, DockHeight * 0.5f, 0f), new Vector3(w * cellSize - 0.1f, DockHeight, h * cellSize), material, false);
                    if (hasWing)
                    {
                        var wing = new GameObject("Wing").transform;
                        wing.SetParent(parent, false);
                        wing.localPosition = wingOffset;
                        Block(null, "Body", wing, new Vector3(0f, WingHeight * 0.5f, 0f), new Vector3(wingW * cellSize - 0.1f, WingHeight, wingH * cellSize - 0.1f), material, false);
                    }

                    break;
                case ClientFacilityVocabulary.ColdRoom:
                    Block(null, "Body", parent, new Vector3(0f, ColdRoomHeight * 0.5f, 0f), new Vector3(w * cellSize - 0.2f, ColdRoomHeight, h * cellSize - 0.2f), material, false);
                    break;
                default:
                    Block(null, "Body", parent, new Vector3(0f, GhostHeight * 0.5f, 0f), new Vector3(w * cellSize - 0.1f, GhostHeight, h * cellSize - 0.1f), material, false);
                    break;
            }

            return parent.GetComponentsInChildren<Renderer>(true);
        }

        public static GameObject Block(FacilityBuildMaterials materials, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material, bool castShadows)
        {
            var mesh = materials == null ? null : castShadows ? materials.ShadowBox : materials.SeenBox;
            var block = Shape(name, PrimitiveType.Cube, mesh);
            block.transform.SetParent(parent, false);
            block.transform.localPosition = localPosition;
            block.transform.localScale = localScale;

            var renderer = block.GetComponent<MeshRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return block;
        }

        /// <summary>A block whose model slot switches shadows on later: it has the faces a caster needs from the start.</summary>
        static GameObject ShadowBlock(FacilityBuildMaterials materials, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material, bool castShadows)
        {
            var block = Block(materials, name, parent, localPosition, localScale, material, castShadows);
            if (materials.ShadowBox != null)
                block.GetComponent<MeshFilter>().sharedMesh = materials.ShadowBox;
            return block;
        }

        /// <summary>An object showing <paramref name="mesh"/>, or the whole primitive when there is none.</summary>
        static GameObject Shape(string name, PrimitiveType primitive, Mesh mesh)
        {
            if (mesh == null)
            {
                var whole = GameObject.CreatePrimitive(primitive);
                whole.name = name;
                RemoveCollider(whole);
                return whole;
            }

            var shape = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            return shape;
        }

        internal static void RemoveCollider(GameObject target)
        {
            var collider = target.GetComponent<Collider>();
            if (collider == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(collider);
            else
                Object.DestroyImmediate(collider);
        }
    }
}
