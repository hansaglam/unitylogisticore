using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The point of a moment's mark: it grows from the round mark's rim towards the thing the mark is about, so a mark that
    /// had to make room beside its thing still says which one it means. Near its thing it is a short pin tip; further off a
    /// thin line carries on from the tip and ends in a dot on the thing. Drawn towards its own right and turned by its
    /// transform, so following a moving thing only turns it; the shape is made again only when the length changes.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FacilityMarkPointer : MaskableGraphic
    {
        /// <summary>Half the tip's width at the rim, how far the tip reaches from it, and the line's half width and dot, points.</summary>
        internal const float HalfBase = 7f;
        internal const float TipPoints = 9f;
        const float LineHalf = 0.9f;
        const float DotRadius = 2.6f;
        const int DotSides = 12;

        /// <summary>A change smaller than this keeps the shape, points.</summary>
        const float LengthStep = 0.75f;

        float _unit = 1f;
        float _rim = 20f;
        float _length;

        /// <summary>How far the point reaches from the mark's middle, points; 0 while it is away.</summary>
        internal float Length => gameObject.activeSelf ? _length : 0f;

        internal static FacilityMarkPointer Create(RectTransform mark, float rimPoints, Color tint, float unit)
        {
            var item = new GameObject("Pointer", typeof(RectTransform), typeof(CanvasRenderer)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(mark, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            var pointer = item.AddComponent<FacilityMarkPointer>();
            pointer.raycastTarget = false;
            pointer.color = tint;
            pointer._unit = unit;
            pointer._rim = rimPoints;
            item.SetActive(false);
            return pointer;
        }

        /// <summary>
        /// Points from the mark's middle by <paramref name="offsetPoints"/>. A thing that reaches under the mark needs no point:
        /// the mark is already on it.
        /// </summary>
        internal void Aim(Vector2 offsetPoints)
        {
            var length = offsetPoints.magnitude;
            var show = length > _rim + 2f;
            if (gameObject.activeSelf != show)
                gameObject.SetActive(show);
            if (!show)
                return;
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offsetPoints.y, offsetPoints.x) * Mathf.Rad2Deg);
            if (Mathf.Abs(length - _length) < LengthStep)
                return;
            _length = length;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (_length <= _rim)
                return;
            // The tip starts a little inside the rim, under the mark's ring, so no gap shows between them.
            var from = (_rim - 1f) * _unit;
            var tip = Mathf.Min(_length, _rim + TipPoints) * _unit;
            var half = HalfBase * _unit;
            var soft = 0.6f * _unit;
            Tip(vertices, from, tip, half, soft);
            if (_length <= _rim + TipPoints + DotRadius * 2f)
                return;
            var end = _length * _unit;
            Line(vertices, tip - 2f * _unit, end, LineHalf * _unit, soft);
            Dot(vertices, end, DotRadius * _unit, soft);
        }

        void Tip(VertexHelper vertices, float from, float tip, float half, float soft)
        {
            var clear = Clear();
            var start = vertices.currentVertCount;
            vertices.AddVert(new Vector3(from, half), color, Vector4.zero);
            vertices.AddVert(new Vector3(from, -half), color, Vector4.zero);
            vertices.AddVert(new Vector3(tip, 0f), color, Vector4.zero);
            vertices.AddVert(new Vector3(from, half + soft), clear, Vector4.zero);
            vertices.AddVert(new Vector3(from, -half - soft), clear, Vector4.zero);
            vertices.AddVert(new Vector3(tip + soft, 0f), clear, Vector4.zero);
            vertices.AddTriangle(start, start + 2, start + 1);
            Quad(vertices, start, start + 3, start + 5, start + 2);
            Quad(vertices, start + 2, start + 5, start + 4, start + 1);
        }

        void Line(VertexHelper vertices, float from, float to, float half, float soft)
        {
            var clear = Clear();
            var start = vertices.currentVertCount;
            for (var side = 1; side >= -1; side -= 2)
            {
                vertices.AddVert(new Vector3(from, half * side), color, Vector4.zero);
                vertices.AddVert(new Vector3(to, half * side), color, Vector4.zero);
                vertices.AddVert(new Vector3(from, (half + soft) * side), clear, Vector4.zero);
                vertices.AddVert(new Vector3(to, (half + soft) * side), clear, Vector4.zero);
            }

            Quad(vertices, start, start + 1, start + 5, start + 4);
            Quad(vertices, start + 2, start + 3, start + 1, start);
            Quad(vertices, start + 4, start + 5, start + 7, start + 6);
        }

        void Dot(VertexHelper vertices, float at, float radius, float soft)
        {
            var clear = Clear();
            var start = vertices.currentVertCount;
            vertices.AddVert(new Vector3(at, 0f), color, Vector4.zero);
            for (var i = 0; i < DotSides; i++)
            {
                var angle = i * Mathf.PI * 2f / DotSides;
                var way = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
                vertices.AddVert(new Vector3(at, 0f) + way * radius, color, Vector4.zero);
                vertices.AddVert(new Vector3(at, 0f) + way * (radius + soft), clear, Vector4.zero);
            }

            for (var i = 0; i < DotSides; i++)
            {
                var a = start + 1 + i * 2;
                var b = start + 1 + (i + 1) % DotSides * 2;
                vertices.AddTriangle(start, b, a);
                Quad(vertices, a, b, b + 1, a + 1);
            }
        }

        Color32 Clear()
        {
            var clear = color;
            clear.a = 0f;
            return clear;
        }

        static void Quad(VertexHelper vertices, int a, int b, int c, int d)
        {
            vertices.AddTriangle(a, b, c);
            vertices.AddTriangle(a, c, d);
        }
    }
}
