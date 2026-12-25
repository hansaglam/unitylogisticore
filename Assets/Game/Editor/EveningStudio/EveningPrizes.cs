using LogistiCore.UI;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Editor only: draws the Daily screen's sheet (<see cref="DailyPictures"/>) in the evening studio: the week's money,
    /// from one bundle to a full container, and one picture for each kind of daily quest. The screen shows painted
    /// pictures since 25 Dec; these drawings go to the design folder as references and never over the screen's pictures.
    /// </summary>
    public static class EveningPrizes
    {
        const string Path = "docs/design/aksam-seferi/gunluk/" + DailyPictures.Resource + ".png";

        internal struct Picture
        {
            public int Token;
            public float Yaw;
            public float Pitch;

            /// <summary>The share of its cell the picture fills: the week's rewards grow.</summary>
            public float Fill;
        }

        internal static Picture Make(int token, float yaw, float pitch, float fill)
        {
            return new Picture { Token = token, Yaw = yaw, Pitch = pitch, Fill = fill };
        }

        // In the sheet's order: seven days, then the quests (DailyPictures' constants).
        static readonly Picture[] Pictures =
        {
            Make(30, 0.55f, 34f, 0.62f),
            Make(31, 0.50f, 34f, 0.72f),
            Make(32, 0.50f, 32f, 0.80f),
            Make(33, 0.45f, 32f, 0.88f),
            Make(34, 0.45f, 32f, 0.94f),
            Make(35, 0.55f, 28f, 0.97f),
            Make(36, 0.42f, 20f, 1.00f),
            Make(37, 2.55f, 20f, 0.98f),
            Make(38, 0.62f, 34f, 1.00f),
            Make(39, 2.55f, 26f, 1.00f),
            Make(40, 0.62f, 24f, 0.90f),
            Make(41, 0.15f, 16f, 0.96f),
            Make(42, 0.40f, 24f, 0.96f),
            Make(43, 2.35f, 24f, 0.98f),
            Make(10, 0f, 34f, 0.98f),
            Make(12, 0f, 30f, 0.98f)
        };

        static EveningStudio.Shot Shot(Picture picture, Vector2 middle, float halfMetres, int pixels, int samples, int scale)
        {
            var shot = EveningTokens.Shot(picture.Token, picture.Yaw, Vector3.zero, halfMetres, pixels, samples, scale);
            var pitch = picture.Pitch * Mathf.Deg2Rad;
            shot.Ahead = new Vector3(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch));
            var up = new Vector3(0f, Mathf.Cos(pitch), Mathf.Sin(pitch));
            shot.Eye = Vector3.right * middle.x + up * middle.y - shot.Ahead * 40f;
            shot.KeyDir = new Vector3(-0.55f, 0.75f, -0.42f);
            return shot;
        }

        [MenuItem("LogistiCore/UI/Draw Daily References")]
        public static void DrawAll() => Draw(0, Pictures.Length, 96);

        /// <summary>Draws the cells <paramref name="from"/>…<paramref name="to"/> again; the others stay as they are.</summary>
        internal static void Draw(int from, int to, int samples)
        {
            Draw(Path, Pictures, DailyPictures.Cell, DailyPictures.Columns, DailyPictures.Rows, from, to, samples);
        }

        internal static void Draw(string path, Picture[] pictures, int cell, int columns, int rows, int from, int to, int samples)
        {
            var width = columns * cell;
            var height = rows * cell;
            var sheet = Sheet(path, width, height);
            for (var i = from; i < to; i++)
            {
                Put(sheet, width, i % columns * cell, i / columns * cell, Alone(pictures[i], cell, samples), cell);
            }

            EveningTokens.Write(path, sheet, width, height);
        }

        /// <summary>The sheet as it is on disk, or an empty one of this size.</summary>
        internal static Color[] Sheet(string path, int width, int height)
        {
            if (!System.IO.File.Exists(path))
                return new Color[width * height];
            var old = new Texture2D(2, 2);
            old.LoadImage(System.IO.File.ReadAllBytes(path));
            var pixels = old.width == width && old.height == height ? old.GetPixels() : new Color[width * height];
            Object.DestroyImmediate(old);
            return pixels;
        }

        internal static void Put(Color[] sheet, int width, int left, int bottom, Color[] pixels, int cell)
        {
            for (var y = 0; y < cell; y++)
            {
                for (var x = 0; x < cell; x++)
                    sheet[(bottom + y) * width + left + x] = pixels[y * cell + x];
            }
        }

        /// <summary>One picture alone in its cell, on its own soft shadow.</summary>
        internal static Color[] Alone(Picture picture, int cell, int samples)
        {
            // A quick small drawing finds the picture's box; the real one fills its share of the cell with it.
            const int probe = 128;
            const float wide = 14f;
            var found = EveningTokens.Draw(Shot(picture, Vector2.zero, wide, probe, 4, 1));
            var min = new Vector2(probe, probe);
            var max = Vector2.zero;
            for (var y = 0; y < probe; y++)
            {
                for (var x = 0; x < probe; x++)
                {
                    if (found[y * probe + x].a < 0.3f)
                        continue;
                    min = Vector2.Min(min, new Vector2(x, y));
                    max = Vector2.Max(max, new Vector2(x + 1, y + 1));
                }
            }

            var perPixel = wide * 2f / probe;
            var middle = ((min + max) * 0.5f - Vector2.one * probe * 0.5f) * perPixel;
            var half = Mathf.Max(max.x - min.x, max.y - min.y) * 0.5f * perPixel * 1.07f / picture.Fill;
            var pixels = EveningTokens.Draw(Shot(picture, middle, half, cell, samples, 2));
            EveningTokens.Ground(pixels, cell, 1f, -4f, 3.2f, 0.42f);
            return pixels;
        }
    }
}
