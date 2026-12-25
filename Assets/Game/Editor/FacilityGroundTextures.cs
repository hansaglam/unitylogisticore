using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// The facility's procedural ground texture: a small seamless grass tile made from code (no external asset), written
    /// by <see cref="FacilitySceneSetup"/> as a PNG and tiled over the ground plane. Calm evening greens (25 December) in broad
    /// drifts, painted over with short strokes that follow each other. Deterministic: the same pixels every run.
    /// </summary>
    public static class FacilityGroundTextures
    {
        /// <summary>The tile's side in pixels: 32 to the metre, about 170 KB compressed.</summary>
        public const int GrassSize = 512;

        static readonly Color Deep = new Color(0.186f, 0.302f, 0.226f);
        static readonly Color Dark = new Color(0.212f, 0.344f, 0.238f);
        static readonly Color Light = new Color(0.280f, 0.418f, 0.260f);
        static readonly Color Dry = new Color(0.352f, 0.426f, 0.284f);

        /// <summary>Brush strokes over a tile, and a stroke's length in pixels.</summary>
        const int Strokes = 9000;
        const int StrokeLength = 11;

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
            var painted = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                    painted[y * size + x] = GrassTone((float)x / size, (float)y / size);
            }

            // Short strokes, a tone lighter or darker than the drift they lie in; neighbours lean the same way.
            var strokes = Strokes * size / 512 * size / 512;
            for (var i = 0; i < strokes; i++)
            {
                var u = Hash(i, 1, 61);
                var v = Hash(i, 2, 67);
                var tone = GrassTone(u, v) * (0.84f + 0.36f * Hash(i, 3, 71));
                var turn = (PeriodicNoise(u, v, 5, 73) - 0.5f) * 3.4f + 1.5f + (Hash(i, 4, 79) - 0.5f) * 0.7f;
                var dx = Mathf.Cos(turn);
                var dy = Mathf.Sin(turn);
                var length = StrokeLength * (0.5f + 0.8f * Hash(i, 5, 83));
                for (var s = 0f; s < length; s += 0.7f)
                {
                    var x = Wrap(Mathf.RoundToInt(u * size + dx * s), size);
                    var y = Wrap(Mathf.RoundToInt(v * size + dy * s), size);
                    // Pressed in the middle, lifted at both ends.
                    var press = 0.42f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((s + 0.7f) / (length + 0.7f)));
                    painted[y * size + x] = Color.Lerp(painted[y * size + x], tone, press);
                    var beside = Wrap(x + 1, size) + y * size;
                    painted[beside] = Color.Lerp(painted[beside], tone, press * 0.55f);
                }
            }

            for (var i = 0; i < pixels.Length; i++)
            {
                painted[i].a = 1f;
                pixels[i] = painted[i];
            }

            return pixels;
        }

        /// <summary>The grass's tone at a place of the tile (0..1): drifts of deep, dark and light green, dry here and there.</summary>
        internal static Color GrassTone(float u, float v)
        {
            var broad = PeriodicNoise(u, v, 3, 11) * 0.38f + PeriodicNoise(u, v, 7, 29) * 0.36f + PeriodicNoise(u, v, 19, 41) * 0.26f;
            var color = broad < 0.5f ? Color.Lerp(Deep, Dark, Mathf.InverseLerp(0.18f, 0.5f, broad)) : Color.Lerp(Dark, Light, Mathf.InverseLerp(0.5f, 0.86f, broad));
            var dry = PeriodicNoise(u, v, 9, 47) * 0.7f + PeriodicNoise(u, v, 31, 43) * 0.3f;
            return Color.Lerp(color, Dry, 0.42f * Mathf.InverseLerp(0.62f, 0.90f, dry));
        }

        /// <summary>One blade's colour at a grass edge.</summary>
        internal static Color BladeTone(float pick)
        {
            return pick < 0.5f ? Color.Lerp(Dark, Light, pick * 2f) : Color.Lerp(Light, Dry, (pick - 0.5f) * 1.3f);
        }

        /// <summary>The periodic noise, for the plants' sheet (<see cref="FacilityPlants"/>).</summary>
        internal static float Noise(float u, float v, int period, int seed)
        {
            return PeriodicNoise(u, v, period, seed);
        }

        static int Wrap(int value, int size)
        {
            return ((value % size) + size) % size;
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
