using System;
using LogistiCore.Backend;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LogistiCore.Facility
{
    /// <summary>Materials for the build-mode placeholders. Any missing one falls back to the primitive's default material.</summary>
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
        /// <summary>Red overlay for zones closed to building (the truck lane).</summary>
        public Material Closed;
        public Material ColdPanel;
        public Material Machine;
        public Material Rubber;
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

        /// <summary>Height of a ramp's wing, under the warehouse roof.</summary>
        public const float WingHeight = 6f;

        public const float ColdRoomHeight = 6.5f;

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

        public static void BuildCompleted(string structureType, Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials)
        {
            switch (structureType)
            {
                case ClientFacilityVocabulary.ExtraRamp:
                    BuildRamp(parent, cellSize, w, h, materials);
                    break;
                case ClientFacilityVocabulary.ColdRoom:
                    BuildColdRoom(parent, cellSize, w, h, materials);
                    break;
                default:
                    var m = materials ?? new FacilityBuildMaterials();
                    Block("Body", parent, new Vector3(0f, 0.5f, 0f), new Vector3(w * cellSize - 0.2f, 1f, h * cellSize - 0.2f), m.Concrete, true);
                    break;
            }
        }

        /// <summary>
        /// A loading dock module on the building's south face: the dock floor out to the bay, a dock leveler and bumpers
        /// at its south edge, and a wing (side walls, roof, rolled-up door) that grows the building outward. The starter
        /// ramps and the built extra ramps use the same model.
        /// </summary>
        public static void BuildRamp(Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials)
        {
            var m = materials ?? new FacilityBuildMaterials();
            var lx = w * cellSize;
            var lz = h * cellSize;
            var south = -lz * 0.5f;
            Block("Platform", parent, new Vector3(0f, DockHeight * 0.5f, 0f), new Vector3(lx - 0.1f, DockHeight, lz), m.Concrete, true);
            Block("Leveler", parent, new Vector3(0f, DockHeight + 0.02f, south + 0.35f), new Vector3(lx * 0.65f, 0.05f, 0.7f), m.Safety, false);
            Block("BumperLeft", parent, new Vector3(-lx * 0.38f, DockHeight * 0.65f, south - 0.05f), new Vector3(0.35f, 0.5f, 0.1f), m.Rubber, true);
            Block("BumperRight", parent, new Vector3(lx * 0.38f, DockHeight * 0.65f, south - 0.05f), new Vector3(0.35f, 0.5f, 0.1f), m.Rubber, true);
            var wallHeight = WingHeight - DockHeight;
            var wallY = DockHeight + wallHeight * 0.5f;
            Block("WingLeft", parent, new Vector3(-lx * 0.5f + 0.1f, wallY, 0.2f), new Vector3(0.2f, wallHeight, lz - 0.4f), m.Wall, true);
            Block("WingRight", parent, new Vector3(lx * 0.5f - 0.1f, wallY, 0.2f), new Vector3(0.2f, wallHeight, lz - 0.4f), m.Wall, true);
            Block("WingRoof", parent, new Vector3(0f, WingHeight + 0.15f, 0f), new Vector3(lx + 0.2f, 0.3f, lz + 0.2f), m.Roof, true);
            Block("Door", parent, new Vector3(0f, WingHeight - 0.8f, south + 0.3f), new Vector3(lx - 0.4f, 1.3f, 0.12f), m.Door, true);
        }

        /// <summary>The cold room: an insulated section against the building with its door south and a refrigeration unit on the roof.</summary>
        public static void BuildColdRoom(Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials)
        {
            var m = materials ?? new FacilityBuildMaterials();
            var lx = w * cellSize;
            var lz = h * cellSize;
            var panel = m.ColdPanel != null ? m.ColdPanel : m.Wall;
            var machine = m.Machine != null ? m.Machine : m.Concrete;
            var bodyHeight = ColdRoomHeight - 0.5f;
            Block("Plinth", parent, new Vector3(0f, 0.25f, 0f), new Vector3(lx - 0.1f, 0.5f, lz - 0.1f), m.Concrete, true);
            Block("Walls", parent, new Vector3(0f, 0.5f + bodyHeight * 0.5f, 0f), new Vector3(lx - 0.3f, bodyHeight, lz - 0.3f), panel, true);
            Block("Roof", parent, new Vector3(0f, ColdRoomHeight + 0.1f, 0f), new Vector3(lx - 0.1f, 0.2f, lz - 0.1f), m.Roof, true);
            Block("Door", parent, new Vector3(0f, 2f, -lz * 0.5f + 0.1f), new Vector3(lx * 0.35f, 3f, 0.12f), m.Door, true);
            Block("DoorStrip", parent, new Vector3(0f, 3.65f, -lz * 0.5f + 0.08f), new Vector3(lx * 0.4f, 0.2f, 0.12f), m.Safety, false);

            var unit = new GameObject("RefrigerationUnit").transform;
            unit.SetParent(parent, false);
            unit.localPosition = new Vector3(0f, ColdRoomHeight + 0.2f, lz * 0.15f);
            Block("Housing", unit, new Vector3(0f, 0.55f, 0f), new Vector3(lx * 0.5f, 1.1f, lz * 0.3f), machine, true);
            Fan("FanA", unit, new Vector3(-lx * 0.12f, 1.15f, 0f), m.Rubber);
            Fan("FanB", unit, new Vector3(lx * 0.12f, 1.15f, 0f), m.Rubber);
            Block("Pipe", unit, new Vector3(lx * 0.3f, -1.2f, 0f), new Vector3(0.25f, 2.6f, 0.25f), machine, true);
        }

        static void Fan(string name, Transform parent, Vector3 localPosition, Material material)
        {
            var fan = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fan.name = name;
            fan.transform.SetParent(parent, false);
            fan.transform.localPosition = localPosition;
            fan.transform.localScale = new Vector3(1.1f, 0.06f, 1.1f);
            RemoveCollider(fan);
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
            Block("Foundation", parent, new Vector3(0f, 0.15f, 0f), new Vector3(lx - 0.4f, 0.3f, lz - 0.4f), m.Foundation, true);

            var px = lx * 0.5f - 0.35f;
            var pz = lz * 0.5f - 0.35f;
            var postScale = new Vector3(0.15f, ScaffoldHeight, 0.15f);
            var postY = ScaffoldHeight * 0.5f;
            Block("PostA", parent, new Vector3(-px, postY, -pz), postScale, m.Scaffold, true);
            Block("PostB", parent, new Vector3(px, postY, -pz), postScale, m.Scaffold, true);
            Block("PostC", parent, new Vector3(-px, postY, pz), postScale, m.Scaffold, true);
            Block("PostD", parent, new Vector3(px, postY, pz), postScale, m.Scaffold, true);
            Block("RailFront", parent, new Vector3(0f, ScaffoldHeight, -pz), new Vector3(px * 2f, 0.12f, 0.12f), m.Scaffold, true);
            Block("RailBack", parent, new Vector3(0f, ScaffoldHeight, pz), new Vector3(px * 2f, 0.12f, 0.12f), m.Scaffold, true);
            Block("RailLeft", parent, new Vector3(-px, ScaffoldHeight, 0f), new Vector3(0.12f, 0.12f, pz * 2f), m.Scaffold, true);
            Block("RailRight", parent, new Vector3(px, ScaffoldHeight, 0f), new Vector3(0.12f, 0.12f, pz * 2f), m.Scaffold, true);
            Block("RailMid", parent, new Vector3(0f, ScaffoldHeight * 0.5f, -pz), new Vector3(px * 2f, 0.1f, 0.1f), m.Scaffold, true);
        }

        /// <summary>Ghost: a translucent slab over the footprint and a marker on its south side.</summary>
        public static Renderer[] BuildGhost(Transform parent, Material material)
        {
            var body = Block("Body", parent, new Vector3(0f, GhostHeight * 0.5f, 0f), Vector3.one, material, false);
            var front = Block("Front", parent, new Vector3(0f, GhostHeight + 0.05f, -0.4f), new Vector3(0.6f, 0.1f, 0.2f), material, false);
            return new[] { body.GetComponent<Renderer>(), front.GetComponent<Renderer>() };
        }

        /// <summary>Sizes a ghost built by <see cref="BuildGhost"/> for a footprint of w × h cells.</summary>
        public static void SizeGhost(Transform parent, float cellSize, int w, int h)
        {
            if (parent == null || parent.childCount < 2)
                return;
            var lx = w * cellSize;
            var lz = h * cellSize;
            var body = parent.GetChild(0);
            body.localScale = new Vector3(lx - 0.1f, GhostHeight, lz - 0.1f);
            var front = parent.GetChild(1);
            front.localPosition = new Vector3(0f, GhostHeight + 0.05f, -lz * 0.5f + 0.4f);
            front.localScale = new Vector3(lx * 0.6f, 0.1f, 0.3f);
        }

        public static GameObject Block(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material, bool castShadows)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = localPosition;
            block.transform.localScale = localScale;
            RemoveCollider(block);

            var renderer = block.GetComponent<MeshRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return block;
        }

        static void RemoveCollider(GameObject target)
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
