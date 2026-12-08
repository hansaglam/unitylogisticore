using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Placeholder forklift built from primitives. Shows a <see cref="FacilityForklift"/>: moves the root
    /// between the pickup and drop points, raises and lowers the forks, and shows the pallet while one is
    /// on the forks. The model faces world -Z (forks towards the truck) and is never turned.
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

            FacilityForklift.Pose(forklift.State, forklift.StateProgress, pickup, drop, out var position, out var lift);
            transform.position = position;

            if (forks != null)
            {
                var local = forks.localPosition;
                local.y = Mathf.Lerp(forkLowered, forkRaised, lift);
                forks.localPosition = local;
            }

            var carrying = forklift.IsCarrying;
            if (pallet != null && pallet.activeSelf != carrying)
                pallet.SetActive(carrying);
        }
    }
}
