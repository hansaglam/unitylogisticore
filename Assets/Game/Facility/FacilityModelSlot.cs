using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace LogistiCore.Facility
{
    /// <summary>Told when a model slot under it put in a new model (for example to find the new wheels).</summary>
    public interface IFacilityModelSlotListener
    {
        void OnModelSlotRebuilt(FacilityModelSlot slot);
    }

    /// <summary>
    /// A model slot's anchor in the facility (docs/design/model-slotlari.md): the object that owns one placed model,
    /// fitted into the slot's fixed box (<see cref="Center"/>, <see cref="Size"/>, anchor-local). The anchor itself (its
    /// name, place and any animation on it, such as the door rolling up or the body bobbing) never changes with the model.
    /// <para>
    /// In play, on Awake, it checks its kit once: when the slot now holds another prefab than the one placed (a model
    /// dropped into the kit after the scene was generated), it replaces its model, so a swap needs no other step. Placing
    /// allocates; it runs when the scene is built or on that one check, never per frame.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityModelSlot : MonoBehaviour
    {
        [SerializeField] FacilityModelKit kit;
        [SerializeField] string slot = "";
        [SerializeField] Vector3 center;
        [SerializeField] Vector3 size = Vector3.one;
        [SerializeField] bool castShadows = true;
        [SerializeField] bool isStatic;
        [SerializeField] GameObject builtFrom;
        [SerializeField] Transform model;

        public string Slot => slot;
        public Vector3 Center => center;
        public Vector3 Size => size;
        public FacilityModelKit Kit => kit;

        /// <summary>The prefab the current model was made from.</summary>
        public GameObject BuiltFrom => builtFrom;

        /// <summary>The placed model's root, a child of this anchor.</summary>
        public Transform Model => model;

        void Awake()
        {
            if (Application.isPlaying)
                Refresh();
        }

        /// <summary>
        /// Replaces the model when the kit's prefab for the slot is not the one placed. Returns true when it did. A
        /// static anchor (batched scenery) is left for the scene setup: its model may already be in a combined mesh.
        /// </summary>
        public bool Refresh()
        {
            if (kit == null || isStatic)
                return false;
            var prefab = kit.Get(slot);
            if (prefab == null || prefab == builtFrom)
                return false;
            Rebuild(prefab);
            return true;
        }

        void Rebuild(GameObject prefab)
        {
            if (model != null)
                DestroySafe(model.gameObject);
            model = Spawn(prefab, transform, slot, center, size, castShadows);
            builtFrom = prefab;

            var listeners = GetComponentsInParent<IFacilityModelSlotListener>(true);
            for (var i = 0; i < listeners.Length; i++)
                listeners[i].OnModelSlotRebuilt(this);
        }

        /// <summary>
        /// Places <paramref name="kit"/>'s model for <paramref name="slotName"/> under <paramref name="anchor"/>, fitted into
        /// the box at <paramref name="boxCenter"/> of <paramref name="boxSize"/> (anchor-local; the anchor must not be
        /// rotated or scaled relative to its own space while placing, only its children's bounds count), and records it on
        /// the anchor's <see cref="FacilityModelSlot"/>. Returns the model's root, or null when the slot is empty or there is
        /// no kit: the caller then builds the primitives.
        /// </summary>
        public static Transform Place(
            FacilityModelKit kit,
            string slotName,
            Transform anchor,
            Vector3 boxCenter,
            Vector3 boxSize,
            bool castShadows = true,
            bool isStatic = false)
        {
            var prefab = FacilityModelKit.Resolve(kit, slotName);
            if (prefab == null || anchor == null)
                return null;

            var root = Spawn(prefab, anchor, slotName, boxCenter, boxSize, castShadows);
            if (root == null)
                return null;

            var record = anchor.GetComponent<FacilityModelSlot>();
            if (record == null)
                record = anchor.gameObject.AddComponent<FacilityModelSlot>();
            record.kit = kit;
            record.slot = slotName;
            record.center = boxCenter;
            record.size = boxSize;
            record.castShadows = castShadows;
            record.isStatic = isStatic;
            record.builtFrom = prefab;
            record.model = root;
            return root;
        }

        /// <summary>Copies the prefab under the anchor, strips its colliders and fits it into the box.</summary>
        static Transform Spawn(GameObject prefab, Transform anchor, string slotName, Vector3 boxCenter, Vector3 boxSize, bool castShadows)
        {
            GameObject copy = null;
#if UNITY_EDITOR
            // In the editor the scene keeps a prefab link, so editing or replacing the prefab file shows in the scene.
            if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabAsset(prefab))
                copy = PrefabUtility.InstantiatePrefab(prefab, anchor) as GameObject;
#endif
            if (copy == null)
                copy = Object.Instantiate(prefab, anchor, false);

            copy.name = FacilityModelKit.ModelPrefix + slotName;
            var root = copy.transform;
            root.SetParent(anchor, false);
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;

            foreach (var collider in copy.GetComponentsInChildren<Collider>(true))
                RemoveCollider(collider);

            var renderers = copy.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
                renderers[i].shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            var marker = copy.GetComponent<FacilityModelPrefab>();
            var fit = marker != null ? marker.Fit : FacilityModelKit.DefaultFit(slotName);
            if (fit == FacilityModelFit.AsAuthored)
                return root;

            Vector3 authoredCenter;
            Vector3 authoredSize;
            if (marker != null && fit == FacilityModelFit.Stretch && marker.AuthoredSize.x > 1e-4f && marker.AuthoredSize.y > 1e-4f && marker.AuthoredSize.z > 1e-4f)
            {
                authoredCenter = marker.AuthoredCenter;
                authoredSize = marker.AuthoredSize;
            }
            else if (TryLocalBounds(anchor, renderers, out var bounds))
            {
                authoredCenter = bounds.center;
                authoredSize = bounds.size;
            }
            else
            {
                return root;
            }

            if (fit == FacilityModelFit.Stretch)
            {
                var scale = StretchScale(authoredSize, boxSize);
                root.localScale = scale;
                root.localPosition = boxCenter - Vector3.Scale(authoredCenter, scale);
            }
            else
            {
                var scale = UniformScale(authoredSize, boxSize);
                root.localScale = Vector3.one * scale;
                var floor = new Vector3(authoredCenter.x, authoredCenter.y - authoredSize.y * 0.5f, authoredCenter.z);
                root.localPosition = new Vector3(boxCenter.x, boxCenter.y - boxSize.y * 0.5f, boxCenter.z) - floor * scale;
            }

            return root;
        }

        /// <summary>The uniform scale that fits <paramref name="modelSize"/> inside <paramref name="boxSize"/>.</summary>
        public static float UniformScale(Vector3 modelSize, Vector3 boxSize)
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

        /// <summary>The per-axis scale that turns <paramref name="authoredSize"/> into <paramref name="boxSize"/>; a flat axis keeps 1.</summary>
        public static Vector3 StretchScale(Vector3 authoredSize, Vector3 boxSize)
        {
            return new Vector3(
                authoredSize.x > 1e-4f ? boxSize.x / authoredSize.x : 1f,
                authoredSize.y > 1e-4f ? boxSize.y / authoredSize.y : 1f,
                authoredSize.z > 1e-4f ? boxSize.z / authoredSize.z : 1f);
        }

        /// <summary>The renderers' bounds in the anchor's local space, from their local bounds (exact under any rotation).</summary>
        static bool TryLocalBounds(Transform anchor, IList<Renderer> renderers, out Bounds bounds)
        {
            bounds = default;
            var any = false;
            var toAnchor = anchor.worldToLocalMatrix;
            for (var i = 0; i < renderers.Count; i++)
            {
                var renderer = renderers[i];
                var local = renderer.localBounds;
                if (local.size == Vector3.zero)
                    continue;
                var matrix = toAnchor * renderer.localToWorldMatrix;
                var min = local.min;
                var max = local.max;
                for (var corner = 0; corner < 8; corner++)
                {
                    var point = matrix.MultiplyPoint3x4(new Vector3(
                        (corner & 1) == 0 ? min.x : max.x,
                        (corner & 2) == 0 ? min.y : max.y,
                        (corner & 4) == 0 ? min.z : max.z));
                    if (!any)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }
            }

            return any;
        }

        static void RemoveCollider(Collider collider)
        {
#if UNITY_EDITOR
            // A prefab instance in the editor keeps its link: its collider is switched off rather than removed.
            if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabInstance(collider))
            {
                collider.enabled = false;
                return;
            }
#endif
            DestroySafe(collider);
        }

        static void DestroySafe(Object target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }
    }
}
