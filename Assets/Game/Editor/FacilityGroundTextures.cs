using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// The facility's procedural ground texture: a small seamless grass tile made from code (no external asset), written
    /// once by <see cref="FacilitySceneSetup"/> as a PNG and tiled over the ground plane. Two octaves of periodic value
    /// noise blend between greens, with a light speckle of blades and dry spots. Deterministic: the same pixels every run.
    /// </summary>
    public static class FacilityGroundTextures
    {
        /// <summary>The tile's side in pixels; small, so it costs little memory on a phone.</summary>
        public const int GrassSize = 128;

        static readonly Color Dark = new Color(0.27f, 0.44f, 0.20f);
        static readonly Color Light = new Color(0.40f, 0.58f, 0.26f);
        static readonly Color Dry = new Color(0.52f, 0.58f, 0.30f);
        static readonly Color Blade = new Color(0.46f, 0.66f, 0.30f);

        /// <summary>The conveyor belt tile's side in pixels.</summary>
        public const int BeltSize = 16;

        static readonly Color BeltRubber = new Color(0.12f, 0.12f, 0.13f);
        static readonly Color BeltRib = new Color(0.30f, 0.30f, 0.32f);

        /// <summary>
        /// The conveyor belt tile: dark rubber with one light rib across it (rows, so the rib runs across the belt and
        /// moves when the texture scrolls along it) and darker edges. Seamless along the belt; deterministic.
        /// </summary>
        public static Color32[] BeltPixels(int size)
        {
            if (size < 4)
                size = 4;
            var pixels = new Color32[size * size];
            var ribFrom = size / 2 - size / 8;
            var ribTo = size / 2 + size / 8;
            for (var y = 0; y < size; y++)
            {
                var rib = y >= ribFrom && y < ribTo;
                for (var x = 0; x < size; x++)
                {
                    var color = rib ? BeltRib : BeltRubber;
                    if (x == 0 || x == size - 1)
                        color *= 0.7f;
                    color.a = 1f;
                    pixels[y * size + x] = color;
                }
            }

            return pixels;
        }

        /// <summary>The fence panel's side in pixels: 4 m of fence across, its full height up.</summary>
        public const int WireSize = 128;

        /// <summary>Wire crossings along one panel, and a wire's width in pixels: thicker than real, so it still shows as wire on a phone.</summary>
        const int WireMeshes = 8;
        const int WireWidth = 2;

        /// <summary>
        /// One panel of the wire fence, white with its shape in the alpha: a post on the tile's edge, a rail at the top and
        /// at the bottom, and diagonal wire between them. Seamless along the fence.
        /// </summary>
        public static Color32[] WirePixels(int size)
        {
            if (size < 32)
                size = 32;
            var pixels = new Color32[size * size];
            var step = size / WireMeshes;
            var post = size / 42;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var alpha = 0f;
                    // A panel is wider than high: two pixels up go with one along, so the meshes stand upright.
                    var up = y / 2;
                    if ((x + up) % step < WireWidth || (x - up + size * 2) % step < WireWidth)
                        alpha = 0.6f;
                    if (y >= size - size / 16 || y < size / 32)
                        alpha = 0.8f;
                    if (x < post || x >= size - post)
                        alpha = 1f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            return pixels;
        }

        /// <summary>The grass tile's pixels, row by row from the bottom; seamless when tiled.</summary>
        public static Color32[] GrassPixels(int size)
        {
            if (size < 8)
                size = 8;

            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var u = (float)x / size;
                    var v = (float)y / size;
                    var broad = PeriodicNoise(u, v, 4, 11);
                    var fine = PeriodicNoise(u, v, 16, 29);
                    var t = Mathf.Clamp01(broad * 0.7f + fine * 0.3f);
                    var color = Color.Lerp(Dark, Light, t);
                    var speck = Hash(x, y, 53);
                    if (speck > 0.94f)
                        color = Color.Lerp(color, Blade, 0.7f);
                    else if (speck < 0.03f)
                        color = Color.Lerp(color, Dry, 0.6f);
                    pixels[y * size + x] = color;
                }
            }

            return pixels;
        }

        /// <summary>Smooth value noise on a <paramref name="period"/> × <paramref name="period"/> lattice that wraps at 0..1.</summary>
        static float PeriodicNoise(float u, float v, int period, int seed)
        {
            var fx = u * period;
            var fy = v * period;
            var x0 = Mathf.FloorToInt(fx);
            var y0 = Mathf.FloorToInt(fy);
            var tx = Smooth(fx - x0);
            var ty = Smooth(fy - y0);
            var a = Lattice(x0, y0, period, seed);
            var b = Lattice(x0 + 1, y0, period, seed);
            var c = Lattice(x0, y0 + 1, period, seed);
            var d = Lattice(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static float Lattice(int x, int y, int period, int seed)
        {
            return Hash(((x % period) + period) % period, ((y % period) + period) % period, seed);
        }

        static float Smooth(float t)
        {
            return t * t * (3f - 2f * t);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                var h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
