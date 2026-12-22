using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// One line of text in two colours: what is drawn between <see cref="From"/> and <see cref="To"/> (rect units from
    /// the label's left edge) keeps the label's colour, the rest takes <see cref="Rest"/>. The job head's line uses
    /// it: " · 4.125 LGC · Teklif 14 dk" is one label and one string, the reward amount in amber and the separators
    /// and the countdown in the secondary ink. A glyph is coloured whole, by where its middle falls.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiTextSplitColor : BaseMeshEffect
    {
        float _from = float.NegativeInfinity;
        float _to = float.PositiveInfinity;
        Color _rest = Color.white;

        public float From => _from;
        public float To => _to;
        public Color Rest => _rest;

        /// <summary>Everything outside <paramref name="from"/>..<paramref name="to"/> is drawn in <paramref name="rest"/>.</summary>
        public void Set(float from, float to, Color rest)
        {
            if (Mathf.Approximately(from, _from) && Mathf.Approximately(to, _to) && rest == _rest)
                return;
            _from = from;
            _to = to;
            _rest = rest;
            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        /// <summary>The whole label in its own colour again.</summary>
        public void Clear()
        {
            Set(float.NegativeInfinity, float.PositiveInfinity, _rest);
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (vh == null || !IsActive() || (float.IsNegativeInfinity(_from) && float.IsPositiveInfinity(_to)))
                return;
            var left = ((RectTransform)transform).rect.xMin;
            var count = vh.currentVertCount;
            var vertex = default(UIVertex);
            for (var i = 0; i + 3 < count; i += 4)
            {
                var min = float.MaxValue;
                var max = float.MinValue;
                for (var k = 0; k < 4; k++)
                {
                    vh.PopulateUIVertex(ref vertex, i + k);
                    min = Mathf.Min(min, vertex.position.x);
                    max = Mathf.Max(max, vertex.position.x);
                }

                var middle = (min + max) * 0.5f - left;
                if (middle >= _from && middle < _to)
                    continue;
                for (var k = 0; k < 4; k++)
                {
                    vh.PopulateUIVertex(ref vertex, i + k);
                    vertex.color = _rest;
                    vh.SetUIVertex(vertex, i + k);
                }
            }
        }
    }
}
