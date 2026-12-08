using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Optional low-poly models for the facility scene (for example CC0 kits; every file added is listed in
    /// docs/assets-lisanslar.md with its source, licence and date). <see cref="FacilitySceneSetup"/> asks for a model per
    /// slot; when the slot's file is in <see cref="Folder"/> it is placed, fitted to the slot's box, and the primitive
    /// placeholder is left out. When it is missing (the default: no model files are committed) the setup builds the
    /// primitives as before, so the scene works with or without models.
    /// <para>
    /// A slot's file is <c>&lt;Folder&gt;/&lt;slot&gt;.prefab</c>, <c>.fbx</c> or <c>.obj</c> (formats Unity 6.3 imports with no
    /// extra package). The model's front must face local −Z (as the yard's trucks and forklift do) or be turned by
    /// <see cref="SlotYaw"/>. It is scaled uniformly so it fits the slot's box, centred on the box and standing on its
    /// floor; its colliders are removed.
    /// </para>
    /// </summary>
    public static class FacilityModelKit
    {
        public const string DefaultFolder = "Assets/Game/Facility/Models";

        /// <summary>The truck's cab with its chassis and front wheels, front towards −Z.</summary>
        public const string TruckCab = "TruckCab";

        /// <summary>A box trailer with its wheels, rear towards +Z.</summary>
        public const string Trailer = "Trailer";

        /// <summary>A forklift body without forks (the forks and pallet stay the animated primitives).</summary>
        public const string Forklift = "Forklift";

        /// <summary>A standing worker, about 1.8 m.</summary>
        public const string Worker = "Worker";

        /// <summary>One loaded pallet (pallet and load), about 1.2 m square.</summary>
        public const string Pallet = "Pallet";

        public static readonly string[] Slots = { TruckCab, Trailer, Forklift, Worker, Pallet };

        static readonly string[] Extensions = { ".prefab", ".fbx", ".obj" };

        /// <summary>Name prefix of a placed model's root, so tests and the scene can tell it from the primitives.</summary>
        public const string ModelPrefix = "Model_";

        static string _folder = DefaultFolder;

        /// <summary>Where the setup looks for models. Tests point it at a scratch folder and set it back.</summary>
        internal static string Folder
        {
            get => _folder;
            set => _folder = string.IsNullOrEmpty(value) ? DefaultFolder : value;
        }

        /// <summary>Yaw added to a slot's model, degrees: 0 when the model's front already faces −Z.</summary>
        public static float SlotYaw(string slot)
        {
            return 0f;
        }

        /// <summary>The slot's model asset in <see cref="Folder"/>, or null when there is none.</summary>
        public static GameObject Load(string slot)
        {
            if (string.IsNullOrEmpty(slot))
                return null;
            for (var i = 0; i < Extensions.Length; i++)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + slot + Extensions[i]);
                if (asset != null)
                    return asset;
            }

            return null;
        }

        /// <summary>True when the slot has a model in <see cref="Folder"/>.</summary>
        public static bool Has(string slot)
        {
            return Load(slot) != null;
        }

        /// <summary>
        /// Places the slot's model under <paramref name="parent"/>, fitted into the box at <paramref name="center"/> of
        /// <paramref name="size"/> (parent-local metres; the parent must not be rotated or scaled while the scene is built).
        /// Returns the model's root, or null when the slot has no model: the caller then builds its primitives.
        /// </summary>
        public static Transform TryPlace(string slot, Transform parent, Vector3 center, Vector3 size, bool isStatic, bool castShadows = true)
        {
            var asset = Load(slot);
            if (asset == null || parent == null)
                return null;

            var model = (GameObject)UnityEngine.Object.Instantiate(asset);
            model.name = ModelPrefix + slot;
            var root = model.transform;
            root.SetParent(parent, false);
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.Euler(0f, SlotYaw(slot), 0f);
            root.localScale = Vector3.one;

            foreach (var collider in model.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0 || !TryLocalBounds(parent, renderers, out var bounds))
            {
                UnityEngine.Object.DestroyImmediate(model);
                return null;
            }

            var scale = Fit(bounds.size, size);
            root.localScale = Vector3.one * scale;
            var anchor = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            root.localPosition = new Vector3(center.x, center.y - size.y * 0.5f, center.z) - anchor * scale;

            for (var i = 0; i < renderers.Length; i++)
                renderers[i].shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, isStatic ? StaticEditorFlags.BatchingStatic : 0);

            return root;
        }

        /// <summary>The uniform scale that fits <paramref name="modelSize"/> inside <paramref name="boxSize"/>.</summary>
        public static float Fit(Vector3 modelSize, Vector3 boxSize)
        {
            var scale = float.PositiveInfinity;
            if (modelSize.x > 1e-4f)
                scale = Mathf.Min(scale, boxSize.x / modelSize.x);
            if (modelSize.y > 1e-4f)
                scale = Mathf.Min(scale, boxSize.y / modelSize.y);
            if (modelSize.z > 1e-4f)
                scale = Mathf.Min(scale, boxSize.z / modelSize.z);
            return float.IsInfinity(scale) || !(scale > 0f) ? 1f : scale;
        }

        /// <summary>The renderers' bounds in the parent's local space (the parent unrotated and unscaled).</summary>
        static bool TryLocalBounds(Transform parent, Renderer[] renderers, out Bounds bounds)
        {
            bounds = default;
            var any = false;
            for (var i = 0; i < renderers.Length; i++)
            {
                var world = renderers[i].bounds;
                if (world.size == Vector3.zero)
                    continue;
                var local = new Bounds(parent.InverseTransformPoint(world.center), world.size);
                if (!any)
                {
                    bounds = local;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(local);
                }
            }

            return any;
        }
    }
}
