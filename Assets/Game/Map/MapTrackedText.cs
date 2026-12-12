using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Letter spacing for a single-line, centre-aligned legacy <see cref="Text"/>: every glyph quad moves by
    /// <see cref="Spacing"/> canvas units per glyph from the centre, so the line keeps its centre and grows by
    /// <c>Spacing × (glyphs − 1)</c>. Whitespace adds no quad (or an empty one) and takes no extra spacing, which
    /// matches <see cref="MapWaterLabels.Glyphs"/>. Add it before any <see cref="Shadow"/> so the shadow copies
    /// the spaced glyphs. The mesh changes only when the text or the spacing changes; nothing runs per frame and
    /// nothing is allocated.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapTrackedText : BaseMeshEffect
    {
        float _spacing;

        public float Spacing
        {
            get => _spacing;
            set
            {
                if (Mathf.Abs(_spacing - value) < 0.01f)
                    return;
                _spacing = value;
                if (graphic != null)
                    graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh == null || Mathf.Abs(_spacing) < 0.01f)
                return;

            var quads = vh.currentVertCount / 4;
            if (quads < 2)
                return;

            var vertex = new UIVertex();
            var glyphs = 0;
            for (var q = 0; q < quads; q++)
            {
                if (QuadWidth(vh, q, ref vertex) > 0.01f)
                    glyphs++;
            }

            if (glyphs < 2)
                return;

            var index = -1;
            var middle = (glyphs - 1) * 0.5f;
            for (var q = 0; q < quads; q++)
            {
                if (QuadWidth(vh, q, ref vertex) > 0.01f)
                    index++;

                var offset = ((index < 0 ? 0 : index) - middle) * _spacing;
                for (var v = 0; v < 4; v++)
                {
                    vh.PopulateUIVertex(ref vertex, q * 4 + v);
                    var position = vertex.position;
                    position.x += offset;
                    vertex.position = position;
                    vh.SetUIVertex(vertex, q * 4 + v);
                }
            }
        }

        static float QuadWidth(VertexHelper vh, int quad, ref UIVertex vertex)
        {
            vh.PopulateUIVertex(ref vertex, quad * 4);
            var left = vertex.position.x;
            vh.PopulateUIVertex(ref vertex, quad * 4 + 1);
            return Mathf.Abs(vertex.position.x - left);
        }
    }
}
