using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Map command icons (world, Turkey, zoom in/out, restore), served from the Material Symbols set
    /// (<see cref="UiIcons"/>), plus the rounded plate shape behind buttons and badges.
    /// </summary>
    public static class MapHudGlyphs
    {
        public const int World = 0;
        public const int Turkey = 1;
        public const int ZoomIn = 2;
        public const int ZoomOut = 3;
        public const int Restore = 4;

        static Sprite _rounded;
        static Sprite _holeCorner;

        static string Themed(int kind)
        {
            switch (kind)
            {
                case World: return UiIcons.Globe;
                case Turkey: return UiIcons.Pin;
                case ZoomIn: return UiIcons.ZoomIn;
                case ZoomOut: return UiIcons.ZoomOut;
                case Restore: return UiIcons.Restore;
                default: return null;
            }
        }

        /// <summary>
        /// A white rounded rectangle, sliced, for plates behind controls. A shape, not an icon.
        /// </summary>
        public static Sprite Rounded()
        {
            if (_rounded == null)
                _rounded = MakeRounded();
            return _rounded;
        }

        public static Sprite Get(int kind)
        {
            var name = Themed(kind);
            return name != null ? UiIcons.Get(name) : null;
        }

        /// <summary>
        /// The lower left corner of a hole with round corners: white outside the quarter circle, clear inside it. Turned
        /// by 90° for the next corner. A shape, not an icon.
        /// </summary>
        public static Sprite HoleCorner()
        {
            if (_holeCorner == null)
                _holeCorner = MakeHoleCorner();
            return _holeCorner;
        }

        static Sprite MakeHoleCorner()
        {
            const int n = 32;
            var pixels = new Color32[n * n];
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                {
                    var dx = n - x - 0.5f;
                    var dy = n - y - 0.5f;
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) - n + 0.5f)));
                }
            }

            return SpriteFrom(pixels, n, Vector4.zero);
        }

        static Sprite MakeRounded()
        {
            const int n = 64;
            const int radius = 16;
            var pixels = new Color32[n * n];
            var fill = new Color32(255, 255, 255, 255);
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                {
                    if (InsideRound(x, y, n, radius))
                        pixels[y * n + x] = fill;
                }
            }

            return SpriteFrom(pixels, n, new Vector4(radius, radius, radius, radius));
        }

        static bool InsideRound(int x, int y, int n, int radius)
        {
            var dx = 0;
            if (x < radius)
                dx = radius - x;
            else if (x >= n - radius)
                dx = x - (n - radius - 1);
            var dy = 0;
            if (y < radius)
                dy = radius - y;
            else if (y >= n - radius)
                dy = y - (n - radius - 1);
            return dx * dx + dy * dy <= radius * radius;
        }

        static Sprite SpriteFrom(Color32[] pixels, int size, Vector4 border)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                size,
                0,
                SpriteMeshType.FullRect,
                border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
