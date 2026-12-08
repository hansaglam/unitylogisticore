using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Placeholder truck (cab plus trailer). The trailer side panels share one livery material whose
    /// base map can be swapped per truck without creating material instances, so brand liveries
    /// arrive later as textures only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityTruckView : MonoBehaviour
    {
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] Transform cab;
        [SerializeField] Transform trailer;
        [SerializeField] Renderer[] liveryRenderers;

        MaterialPropertyBlock _block;

        public Transform Cab => cab;
        public Transform Trailer => trailer;
        public int LiverySlotCount => liveryRenderers == null ? 0 : liveryRenderers.Length;

        /// <summary>Sets the livery texture and tint on every livery slot. A null texture restores the shared material.</summary>
        public void SetLivery(Texture texture, Color tint)
        {
            if (liveryRenderers == null)
                return;

            if (texture == null)
            {
                ClearLivery();
                return;
            }

            if (_block == null)
                _block = new MaterialPropertyBlock();

            for (var i = 0; i < liveryRenderers.Length; i++)
            {
                var slot = liveryRenderers[i];
                if (slot == null)
                    continue;

                slot.GetPropertyBlock(_block);
                _block.SetTexture(BaseMapId, texture);
                _block.SetColor(BaseColorId, tint);
                slot.SetPropertyBlock(_block);
            }
        }

        public void ClearLivery()
        {
            if (liveryRenderers == null)
                return;

            for (var i = 0; i < liveryRenderers.Length; i++)
            {
                if (liveryRenderers[i] != null)
                    liveryRenderers[i].SetPropertyBlock(null);
            }
        }
    }
}
