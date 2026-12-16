using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Colours a graphic from <see cref="Top"/> to <see cref="Bottom"/> through its vertex colours: the face of
    /// the primary button. No texture and no shader; the graphic's own colour should be white.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiVerticalGradient : BaseMeshEffect
    {
        [SerializeField] Color _top = Color.white;
        [SerializeField] Color _bottom = Color.white;

        public Color Top => _top;
        public Color Bottom => _bottom;

        public void Set(Color top, Color bottom)
        {
            _top = top;
            _bottom = bottom;
            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (vh == null || !IsActive())
                return;
            var count = vh.currentVertCount;
            if (count == 0)
                return;

            var vertex = default(UIVertex);
            var min = float.MaxValue;
            var max = float.MinValue;
            for (var i = 0; i < count; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                min = Mathf.Min(min, vertex.position.y);
                max = Mathf.Max(max, vertex.position.y);
            }

            var span = max - min;
            if (span <= 0f)
                return;

            for (var i = 0; i < count; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                var tint = Color.Lerp(_bottom, _top, (vertex.position.y - min) / span);
                Color own = vertex.color;
                vertex.color = new Color(own.r * tint.r, own.g * tint.g, own.b * tint.b, own.a * tint.a);
                vh.SetUIVertex(vertex, i);
            }
        }
    }
}
