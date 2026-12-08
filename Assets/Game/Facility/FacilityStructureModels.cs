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
    }

    /// <summary>
    /// Low-poly placeholder models for the buildable structures, made of Unity primitives at runtime. A model is
    /// built in local space with its rotation-0 footprint width (backend x) along local +Z and height (backend y)
    /// along local +X, centered on the footprint; local −Z is the side facing the starter building at rotation 0
    /// (see <see cref="FacilityPlotLayout"/>). Built only when the facility state changes, never per frame.
    /// </summary>
    public static class FacilityStructureModels
    {
        public const float ScaffoldHeight = 3f;
        public const float GhostHeight = 0.6f;

        /// <summary>Height above the ground where world-space UI (construction progress) can sit for a structure type.</summary>
        public static float LabelHeight(string structureType)
        {
            switch (structureType)
            {
                case ClientFacilityVocabulary.StorageSection:
                    return 6f;
                case ClientFacilityVocabulary.ExtraRamp:
                    return 4.5f;
                default:
                    return ScaffoldHeight + 0.5f;
            }
        }

        public static void BuildCompleted(string structureType, Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials)
        {
            var lx = h * cellSize;
            var lz = w * cellSize;
            var m = materials ?? new FacilityBuildMaterials();
            switch (structureType)
            {
                case ClientFacilityVocabulary.ExtraRamp:
                    Block("Pad", parent, new Vector3(0f, 0.02f, 0f), new Vector3(lx - 0.2f, 0.04f, lz - 0.2f), m.Concrete, false);
                    Block("Platform", parent, new Vector3(0f, 0.6f, -lz * 0.5f + 1f), new Vector3(lx - 0.2f, 1.2f, 2f), m.Concrete, true);
                    Block("Door", parent, new Vector3(0f, 3f, -lz * 0.5f + 0.1f), new Vector3(lx * 0.6f, 3.6f, 0.15f), m.Door, true);
                    Block("Ramp", parent, new Vector3(0f, 1.15f, -lz * 0.5f + 2.3f), new Vector3(lx * 0.75f, 0.1f, 0.6f), m.Safety, true);
                    Block("GuideLeft", parent, new Vector3(-lx * 0.42f, 0.05f, 1f), new Vector3(0.15f, 0.02f, lz - 2.4f), m.Safety, false);
                    Block("GuideRight", parent, new Vector3(lx * 0.42f, 0.05f, 1f), new Vector3(0.15f, 0.02f, lz - 2.4f), m.Safety, false);
                    break;
                case ClientFacilityVocabulary.WaitingArea:
                    Block("Pad", parent, new Vector3(0f, 0.015f, 0f), new Vector3(lx - 0.2f, 0.03f, lz - 0.2f), m.Pad, false);
                    Block("LineLeft", parent, new Vector3(-lx * 0.5f + 0.3f, 0.035f, 0f), new Vector3(0.15f, 0.02f, lz - 0.6f), m.Marking, false);
                    Block("LineMiddle", parent, new Vector3(0f, 0.035f, 0f), new Vector3(0.15f, 0.02f, lz - 0.6f), m.Marking, false);
                    Block("LineRight", parent, new Vector3(lx * 0.5f - 0.3f, 0.035f, 0f), new Vector3(0.15f, 0.02f, lz - 0.6f), m.Marking, false);
                    break;
                case ClientFacilityVocabulary.StorageSection:
                    Block("Plinth", parent, new Vector3(0f, 0.25f, 0f), new Vector3(lx - 0.3f, 0.5f, lz - 0.3f), m.Concrete, true);
                    Block("Walls", parent, new Vector3(0f, 2.75f, 0f), new Vector3(lx - 0.6f, 4.5f, lz - 0.6f), m.Wall, true);
                    Block("Roof", parent, new Vector3(0f, 5.15f, 0f), new Vector3(lx - 0.4f, 0.3f, lz - 0.4f), m.Roof, true);
                    Block("Door", parent, new Vector3(0f, 1.9f, lz * 0.5f - 0.29f), new Vector3(lx * 0.4f, 2.8f, 0.1f), m.Door, true);
                    break;
                default:
                    Block("Body", parent, new Vector3(0f, 0.5f, 0f), new Vector3(lx - 0.2f, 1f, lz - 0.2f), m.Concrete, true);
                    break;
            }
        }

        /// <summary>Foundation slab with corner posts and rails: the "under construction" look for any structure.</summary>
        public static void BuildScaffold(Transform parent, float cellSize, int w, int h, FacilityBuildMaterials materials)
        {
            var lx = h * cellSize;
            var lz = w * cellSize;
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

        /// <summary>Ghost: a translucent slab over the footprint and a marker on the side facing the building at rotation 0.</summary>
        public static Renderer[] BuildGhost(Transform parent, Material material)
        {
            var body = Block("Body", parent, new Vector3(0f, GhostHeight * 0.5f, 0f), Vector3.one, material, false);
            var front = Block("Front", parent, new Vector3(0f, GhostHeight + 0.05f, -0.4f), new Vector3(0.6f, 0.1f, 0.2f), material, false);
            return new[] { body.GetComponent<Renderer>(), front.GetComponent<Renderer>() };
        }

        /// <summary>Sizes a ghost built by <see cref="BuildGhost"/> for a rotation-0 footprint of w × h cells.</summary>
        public static void SizeGhost(Transform parent, float cellSize, int w, int h)
        {
            if (parent == null || parent.childCount < 2)
                return;
            var lx = h * cellSize;
            var lz = w * cellSize;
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
            var collider = block.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying)
                    Object.Destroy(collider);
                else
                    Object.DestroyImmediate(collider);
            }

            var renderer = block.GetComponent<MeshRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return block;
        }
    }
}
