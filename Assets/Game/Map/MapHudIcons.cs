using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Small HUD glyphs. White pixels, tinted by the control. Not a brand logo.
    /// </summary>
    public static class MapHudIcons
    {
        public const int Wallet = 0;
        public const int Badge = 1;
        public const int Coin = 2;
        public const int Bell = 3;
        public const int Gear = 4;
        public const int Plus = 5;
        public const int Count = 6;
        const int Size = 64;

        static Sprite[] _icons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _icons = null;
        }

        public static Sprite Get(int kind)
        {
            var themed = UiIcons.Get(Themed(kind));
            if (themed != null)
                return themed;

            if (_icons == null)
            {
                _icons = new Sprite[Count];
                _icons[Wallet] = Make(DrawWallet);
                _icons[Badge] = Make(DrawBadge);
                _icons[Coin] = Make(DrawCoin);
                _icons[Bell] = Make(DrawBell);
                _icons[Gear] = Make(DrawGear);
                _icons[Plus] = Make(DrawPlus);
            }

            if (kind < 0 || kind >= _icons.Length)
                return _icons[Wallet];
            return _icons[kind];
        }

        /// <summary>
        /// Material Symbols name for a kind. The level badge is a plain disc behind the number, not an icon.
        /// </summary>
        static string Themed(int kind)
        {
            switch (kind)
            {
                case Wallet: return UiIcons.Wallet;
                case Coin: return UiIcons.Gold;
                case Bell: return UiIcons.Notifications;
                case Gear: return UiIcons.Settings;
                case Plus: return UiIcons.Add;
                default: return null;
            }
        }

        static Sprite Make(System.Action<Color32[], int> draw)
        {
            var pixels = new Color32[Size * Size];
            draw(pixels, Size);
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static void DrawWallet(Color32[] pixels, int n)
        {
            Fill(pixels, n, 10, 18, 44, 30);
            Clear(pixels, n, 14, 22, 36, 22);
            Fill(pixels, n, 12, 16, 40, 6);
            Fill(pixels, n, 40, 28, 10, 10);
        }

        static void DrawBadge(Color32[] pixels, int n)
        {
            var cx = n * 0.5f;
            var cy = n * 0.5f;
            var r = n * 0.42f;
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                {
                    var dx = x + 0.5f - cx;
                    var dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= r * r)
                        pixels[y * n + x] = new Color32(255, 255, 255, 255);
                }
            }
        }

        /// <summary>
        /// Premium currency (Altın): a ring with a raised centre, read as a coin.
        /// </summary>
        static void DrawCoin(Color32[] pixels, int n)
        {
            Disc(pixels, n, n * 0.5f, n * 0.5f, n * 0.42f, true);
            Disc(pixels, n, n * 0.5f, n * 0.5f, n * 0.32f, false);
            Disc(pixels, n, n * 0.5f, n * 0.5f, n * 0.2f, true);
        }

        static void DrawBell(Color32[] pixels, int n)
        {
            Disc(pixels, n, n * 0.5f, n * 0.58f, n * 0.24f, true);
            Fill(pixels, n, 20, 18, 24, 20);
            Fill(pixels, n, 12, 14, 40, 6);
            Fill(pixels, n, 28, 6, 8, 6);
            Fill(pixels, n, 30, 50, 4, 6);
        }

        static void DrawGear(Color32[] pixels, int n)
        {
            Disc(pixels, n, n * 0.5f, n * 0.5f, n * 0.3f, true);
            Fill(pixels, n, 28, 4, 8, 56);
            Fill(pixels, n, 4, 28, 56, 8);
            for (var d = 0; d < 10; d++)
            {
                Fill(pixels, n, 12 + d * 3, 12 + d * 3, 6, 6);
                Fill(pixels, n, 46 - d * 3, 12 + d * 3, 6, 6);
            }

            Disc(pixels, n, n * 0.5f, n * 0.5f, n * 0.12f, false);
        }

        static void DrawPlus(Color32[] pixels, int n)
        {
            Fill(pixels, n, 28, 12, 8, 40);
            Fill(pixels, n, 12, 28, 40, 8);
        }

        static void Disc(Color32[] pixels, int n, float cx, float cy, float r, bool on)
        {
            var color = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                {
                    var dx = x + 0.5f - cx;
                    var dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= r * r)
                        pixels[y * n + x] = color;
                }
            }
        }

        static void Fill(Color32[] pixels, int n, int x, int y, int w, int h)
        {
            var white = new Color32(255, 255, 255, 255);
            for (var yy = y; yy < y + h; yy++)
            {
                if (yy < 0 || yy >= n)
                    continue;
                for (var xx = x; xx < x + w; xx++)
                {
                    if (xx < 0 || xx >= n)
                        continue;
                    pixels[yy * n + xx] = white;
                }
            }
        }

        static void Clear(Color32[] pixels, int n, int x, int y, int w, int h)
        {
            var empty = new Color32(0, 0, 0, 0);
            for (var yy = y; yy < y + h; yy++)
            {
                if (yy < 0 || yy >= n)
                    continue;
                for (var xx = x; xx < x + w; xx++)
                {
                    if (xx < 0 || xx >= n)
                        continue;
                    pixels[yy * n + xx] = empty;
                }
            }
        }
    }
}
