using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Melts a picture into what is behind it: at each edge its alpha eases from nothing to full over a share of its
    /// width or height. The picture's own mesh is cut into a small grid and the alpha goes into the vertex colours, so
    /// there is no texture, no shader and no second graphic over it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiPictureMelt : BaseMeshEffect
    {
        const int Across = 14;
        const int Down = 8;

        float _left;
        float _right;
        float _top;
        float _bottom;

        /// <summary>The share of the picture (0–1) each edge takes to melt; 0 keeps the edge as it is.</summary>
        public void Set(float left, float right, float top, float bottom)
        {
            if (Mathf.Approximately(left, _left) && Mathf.Approximately(right, _right) && Mathf.Approximately(top, _top) && Mathf.Approximately(bottom, _bottom))
                return;
            _left = left;
            _right = right;
            _top = top;
            _bottom = bottom;
            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (vh == null || !IsActive() || vh.currentVertCount != 4)
                return;
            var from = default(UIVertex);
            var to = default(UIVertex);
            // A plain quad: 0 is its lower left, 2 its upper right.
            vh.PopulateUIVertex(ref from, 0);
            vh.PopulateUIVertex(ref to, 2);
            Color tint = from.color;
            vh.Clear();
            for (var row = 0; row <= Down; row++)
            {
                var v = row / (float)Down;
                var high = Ease(v, _bottom) * Ease(1f - v, _top);
                for (var column = 0; column <= Across; column++)
                {
                    var u = column / (float)Across;
                    var color = tint;
                    color.a *= high * Ease(u, _left) * Ease(1f - u, _right);
                    vh.AddVert(
                        new Vector3(Mathf.Lerp(from.position.x, to.position.x, u), Mathf.Lerp(from.position.y, to.position.y, v), 0f),
                        color,
                        new Vector2(Mathf.Lerp(from.uv0.x, to.uv0.x, u), Mathf.Lerp(from.uv0.y, to.uv0.y, v)));
                }
            }

            for (var row = 0; row < Down; row++)
            {
                for (var column = 0; column < Across; column++)
                {
                    var at = row * (Across + 1) + column;
                    vh.AddTriangle(at, at + Across + 1, at + Across + 2);
                    vh.AddTriangle(at, at + Across + 2, at + 1);
                }
            }
        }

        static float Ease(float at, float share)
        {
            if (share <= 0f)
                return 1f;
            var t = Mathf.Clamp01(at / share);
            return t * t * (3f - 2f * t);
        }
    }
}
