using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Region selector glyphs: the globe and chevron from the Material Symbols set
    /// (<see cref="UiIcons"/>), and the rounded plate shape behind the chip and its menu.
    /// </summary>
    public static class MapRegionGlyphs
    {
        static Sprite _plate;

        public static Sprite Globe => UiIcons.Get(UiIcons.Globe);
        public static Sprite Chevron => UiIcons.Get(UiIcons.ChevronDown);
        public static Sprite Plate => _plate != null ? _plate : (_plate = MakePlate());

        static Sprite MakePlate()
        {
            const int n = 32;
            const int radius = 6;
            var pixels = new Color32[n * n];
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                {
                    if (Inside(x, y, n, radius))
                        pixels[y * n + x] = new Color32(255, 255, 255, 255);
                }
            }

            return SpriteOf(pixels, n, new Vector4(radius, radius, radius, radius));
        }

        static bool Inside(int x, int y, int n, int radius)
        {
            var left = x < radius;
            var right = x >= n - radius;
            var bottom = y < radius;
            var top = y >= n - radius;
            if (!left && !right && !bottom && !top)
                return true;

            var cx = left ? radius : (right ? n - 1 - radius : x);
            var cy = bottom ? radius : (top ? n - 1 - radius : y);
            var dx = x - cx;
            var dy = y - cy;
            return dx * dx + dy * dy <= radius * radius;
        }

        static Sprite SpriteOf(Color32[] pixels, int n, Vector4 border)
        {
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
