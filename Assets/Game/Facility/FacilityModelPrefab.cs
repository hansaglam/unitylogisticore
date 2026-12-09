using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Optional marker on a model prefab's root saying how it fills its slot box (<see cref="FacilityModelFit"/>) and for
    /// which box it was authored. The scene setup puts it on the generated primitive defaults (with
    /// <see cref="Generated"/> set, so the setup may rewrite them); a prefab without it is fitted with the slot's
    /// <see cref="FacilityModelKit.DefaultFit"/>. No per-frame work.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityModelPrefab : MonoBehaviour
    {
        [SerializeField] FacilityModelFit fit = FacilityModelFit.Uniform;

        [Tooltip("Stretch: the box the model was authored for, in its own space. Zero uses its renderers' bounds.")]
        [SerializeField] Vector3 authoredCenter;
        [SerializeField] Vector3 authoredSize;

        [Tooltip("Written by the scene setup from the primitives; the setup rewrites it. Clear it to keep your edits.")]
        [SerializeField] bool generated;

        public FacilityModelFit Fit => fit;
        public Vector3 AuthoredCenter => authoredCenter;
        public Vector3 AuthoredSize => authoredSize;
        public bool Generated => generated;

        /// <summary>Sets the marker (the scene setup's default prefabs, and tests).</summary>
        internal void Configure(FacilityModelFit fitMode, Vector3 center, Vector3 size, bool isGenerated)
        {
            fit = fitMode;
            authoredCenter = center;
            authoredSize = size;
            generated = isGenerated;
        }
    }
}
