using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The rounded shapes behind the glass surfaces and buttons: a filled plate, a thin outline, the light along
    /// a top edge and a soft shadow. Shapes, not icons (icons come only from <see cref="UiIcons"/>). Each is a
    /// small white texture drawn once with smooth edges and sliced, so one texture serves every size;
    /// <see cref="Round"/> sets the corner radius an image shows. No blur and no special shader.
    /// </summary>
    public static class UiShapes
    {
        /// <summary>Corner radius of the master textures in texture pixels; enough for a 16 pt corner on a 3× phone.</summary>
        public const int MasterRadius = 48;

        /// <summary>A floating panel's shadow: this far below the panel and this soft, in points.</summary>
        public const float PanelShadowOffset = 8f;
        public const float PanelShadowBlur = 22f;

        /// <summary>A top chip and the status chip: 4 pt down, 12 pt soft.</summary>
        public const float ChipShadowOffset = 4f;
        public const float ChipShadowBlur = 12f;

        /// <summary>The primary button's shadow.</summary>
        public const float ButtonShadowOffset = 6f;
        public const float ButtonShadowBlur = 10f;

        // The straight run between two corners. Longer than the thickest line or top light, so the stretched
        // middle of each side never carries a trace of the corner's curve.
        const int Flat = 32;
        const int Size = MasterRadius * 2 + Flat;

        enum Kind
        {
            Fill,
            Line,
            TopEdge
        }

        static Sprite _fill;
        static Sprite _light;
        static readonly Dictionary<int, Sprite> Lines = new Dictionary<int, Sprite>();
        static readonly Dictionary<int, Sprite> TopEdges = new Dictionary<int, Sprite>();
        static readonly Dictionary<int, Sprite> Shadows = new Dictionary<int, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _fill = null;
            _light = null;
            Lines.Clear();
            TopEdges.Clear();
            Shadows.Clear();
        }

        /// <summary>A solid rounded plate.</summary>
        public static Sprite Fill()
        {
            if (_fill == null)
                _fill = Make("UiShapeFill", Kind.Fill, 0f);
            return _fill;
        }

        /// <summary>A round pool of light, full in the middle and gone at its rim: what a lit picture stands in.</summary>
        public static Sprite Light()
        {
            if (_light != null)
                return _light;
            const int size = 64;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var from = new Vector2(x - (size - 1) * 0.5f, y - (size - 1) * 0.5f).magnitude / (size * 0.5f - 1f);
                    var t = Mathf.Clamp01(1f - from);
                    pixels[y * size + x] = White(t * t * (3f - 2f * t));
                }
            }

            _light = Create("UiShapeLight", pixels, size, size, Vector4.zero);
            return _light;
        }

        /// <summary>
        /// A rounded outline that is <paramref name="widthPoints"/> thick when shown at a corner of
        /// <paramref name="radiusPoints"/>. Cached per radius and width.
        /// </summary>
        public static Sprite Line(float radiusPoints, float widthPoints)
        {
            var key = Key(radiusPoints, widthPoints, 0f);
            if (Lines.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var sprite = Make("UiShapeLine", Kind.Line, Pixels(radiusPoints, widthPoints));
            Lines[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// The light along the top edge of a plate, <paramref name="widthPoints"/> thick at the top and thinning
        /// to nothing down the corners. Cached per radius and width.
        /// </summary>
        public static Sprite TopEdge(float radiusPoints, float widthPoints)
        {
            var key = Key(radiusPoints, widthPoints, 0f);
            if (TopEdges.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var sprite = Make("UiShapeTopEdge", Kind.TopEdge, Pixels(radiusPoints, widthPoints));
            TopEdges[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// The shadow a plate of <paramref name="radiusPoints"/> casts <paramref name="offsetPoints"/> below
        /// itself. Hollow where the plate is, so a translucent panel is not darkened by its own shadow. Shown
        /// on a rect that is larger than the plate by <see cref="ShadowSide"/>, <see cref="ShadowTop"/> and
        /// <see cref="ShadowBottom"/>.
        /// </summary>
        public static Sprite Shadow(float radiusPoints, float offsetPoints, float blurPoints)
        {
            var key = Key(radiusPoints, offsetPoints, blurPoints);
            if (Shadows.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var sprite = MakeShadow(radiusPoints, offsetPoints, blurPoints);
            Shadows[key] = sprite;
            return sprite;
        }

        /// <summary>How far a shadow reaches past the plate's sides, in points.</summary>
        public static float ShadowSide(float blurPoints)
        {
            return blurPoints * 0.5f;
        }

        public static float ShadowTop(float offsetPoints, float blurPoints)
        {
            return Mathf.Max(0f, blurPoints * 0.5f - offsetPoints);
        }

        public static float ShadowBottom(float offsetPoints, float blurPoints)
        {
            return offsetPoints + blurPoints * 0.5f;
        }

        /// <summary>Shows <paramref name="sprite"/> on <paramref name="image"/> with a corner of <paramref name="radiusUnits"/> canvas units.</summary>
        public static void Round(Image image, Sprite sprite, float radiusUnits)
        {
            if (image == null)
                return;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = MasterRadius / Mathf.Max(0.01f, radiusUnits);
        }

        /// <summary>Opacity of one texture pixel of a shape; tests read the drawing with it.</summary>
        internal static float Alpha(Sprite sprite, int x, int y)
        {
            return sprite.texture.GetPixel(x, y).a;
        }

        static int Key(float a, float b, float c)
        {
            return Mathf.RoundToInt(a * 10f) * 1000000 + Mathf.RoundToInt(b * 10f) * 1000 + Mathf.RoundToInt(c * 10f);
        }

        /// <summary>Texture pixels for <paramref name="points"/> on a master that stands for <paramref name="radiusPoints"/>.</summary>
        static float Pixels(float radiusPoints, float points)
        {
            return MasterRadius * points / Mathf.Max(1f, radiusPoints);
        }

        static Sprite Make(string name, Kind kind, float thickness)
        {
            var pixels = new Color32[Size * Size];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var inside = Mathf.Clamp01(0.5f - Distance(x, y));
                    var alpha = inside;
                    if (kind == Kind.Line)
                        alpha = inside - Mathf.Clamp01(0.5f - (Distance(x, y) + thickness));
                    else if (kind == Kind.TopEdge)
                        alpha = inside - Mathf.Clamp01(0.5f - Distance(x, y + thickness));
                    pixels[y * Size + x] = White(alpha);
                }
            }

            return Create(name, pixels, Size, Size, new Vector4(MasterRadius, MasterRadius, MasterRadius, MasterRadius));
        }

        static Sprite MakeShadow(float radiusPoints, float offsetPoints, float blurPoints)
        {
            var side = Mathf.CeilToInt(Pixels(radiusPoints, ShadowSide(blurPoints)));
            var top = Mathf.CeilToInt(Pixels(radiusPoints, ShadowTop(offsetPoints, blurPoints)));
            var bottom = Mathf.CeilToInt(Pixels(radiusPoints, ShadowBottom(offsetPoints, blurPoints)));
            var offset = Pixels(radiusPoints, offsetPoints);
            var blur = Mathf.Max(1f, Pixels(radiusPoints, blurPoints));
            var width = Size + side * 2;
            var height = Size + top + bottom;
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var px = x - side;
                    var py = y - bottom;
                    // The plate's shape moved down by the offset, soft over the blur; nothing under the plate itself.
                    var t = Mathf.Clamp01(0.5f - Distance(px, py + offset) / blur);
                    var soft = t * t * (3f - 2f * t);
                    var outside = Mathf.Clamp01(Distance(px, py) + 0.5f);
                    pixels[y * width + x] = White(soft * outside);
                }
            }

            return Create(
                "UiShapeShadow",
                pixels,
                width,
                height,
                new Vector4(side + MasterRadius, bottom + MasterRadius, side + MasterRadius, top + MasterRadius));
        }

        static Color32 White(float alpha)
        {
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
        }

        static Sprite Create(string name, Color32[] pixels, int width, int height, Vector4 border)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                border);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        /// <summary>Signed distance from a pixel centre to the master's rounded outline: negative inside.</summary>
        static float Distance(float x, float y)
        {
            const float half = Size * 0.5f;
            var qx = Mathf.Abs(x + 0.5f - half) - (half - MasterRadius);
            var qy = Mathf.Abs(y + 0.5f - half) - (half - MasterRadius);
            var ox = Mathf.Max(qx, 0f);
            var oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - MasterRadius;
        }
    }
}
