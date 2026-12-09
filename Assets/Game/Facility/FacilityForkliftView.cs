using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Placeholder forklift built from primitives. Shows a <see cref="FacilityForklift"/>: moves the root
    /// between the pickup and drop points, raises and lowers the forks, and shows the pallet while one is
    /// on the forks (eased, with the mast tilting back while carrying: <see cref="FacilityForklift.ForkMotion"/>). The body
    /// is the <see cref="FacilityModelKit.Forklift"/> slot; the forks and the carried pallet are animated parts. The model
    /// faces world -Z (forks towards the truck) and is never turned.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityForkliftView : MonoBehaviour
    {
        public const float DefaultForkLowered = 0.15f;
        public const float DefaultForkRaised = 0.55f;

        [SerializeField] Transform forks;
        [SerializeField] GameObject pallet;
        [SerializeField] float forkLowered = DefaultForkLowered;
        [SerializeField] float forkRaised = DefaultForkRaised;

        public Transform Forks => forks;
        public GameObject Pallet => pallet;

        public void Apply(FacilityForklift forklift, Vector3 pickup, Vector3 drop)
        {
            if (forklift == null)
                return;

            FacilityForklift.Pose(forklift.State, forklift.StateProgress, pickup, drop, out var position, out _);
            transform.position = position;

            ApplyForks(forklift.State, forklift.StateProgress);
        }

        /// <summary>
        /// Moves the forks for a state and its progress (<see cref="FacilityForklift.ForkMotion"/>): eased lift, the mast's
        /// tilt back while carrying, and the pallet shown only while it is on the forks. Does not allocate.
        /// </summary>
        internal void ApplyForks(FacilityForkliftState state, float progress)
        {
            FacilityForklift.ForkMotion(state, progress, out var lift, out var tilt, out var carrying);
            if (forks != null)
            {
                var local = forks.localPosition;
                local.y = Mathf.Lerp(forkLowered, forkRaised, lift);
                forks.localPosition = local;
                forks.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            }

            if (pallet != null && pallet.activeSelf != carrying)
                pallet.SetActive(carrying);
        }
    }
}
