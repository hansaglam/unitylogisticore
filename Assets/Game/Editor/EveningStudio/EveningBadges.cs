using LogistiCore.UI;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Editor only: draws the badges' sheet (<see cref="AchievementPictures"/>) in the evening studio: one of three enamel
    /// plates, and on it the thing the company did. The game shows painted badges since 25 Dec; these drawings go to the
    /// design folder as references and never over the game's pictures.
    /// </summary>
    public static class EveningBadges
    {
        const string Path = "docs/design/aksam-seferi/rozetler/" + AchievementPictures.Sheet + ".png";

        /// <summary>The plates' tokens in the shader, by metal.</summary>
        const int Plate = 59;

        struct Badge
        {
            public int Metal;
            public EveningPrizes.Picture Thing;

            /// <summary>Where the thing's middle stands on the plate, in shares of the cell.</summary>
            public Vector2 At;

            /// <summary>The same thing once more, behind the first; zero is not drawn.</summary>
            public Vector2 Again;
        }

        static Badge Make(int metal, int token, float yaw, float pitch, float fill, float x = 0f, float y = 0f)
        {
            return new Badge { Metal = metal, Thing = EveningPrizes.Make(token, yaw, pitch, fill), At = new Vector2(x, y) };
        }

        static Badge Twice(Badge badge, float x, float y)
        {
            badge.Again = new Vector2(x, y);
            return badge;
        }

        // In the contract's order (ACHIEVEMENT_CONTRACT §2).
        static readonly Badge[] Badges =
        {
            Make(0, 50, 0.50f, 26f, 0.62f),
            Make(0, 39, 2.55f, 26f, 0.86f),
            Make(0, 51, 0.30f, 26f, 0.76f, 0f, 0.02f),
            Make(0, 52, 0.18f, 6f, 0.74f),
            Make(1, 53, 0.52f, 24f, 0.72f),
            Twice(Make(1, 39, 2.55f, 26f, 0.72f, 0.05f, -0.09f), -0.06f, 0.13f),
            Make(1, 54, 0.42f, 14f, 0.74f),
            Make(1, 43, 2.35f, 24f, 0.82f),
            Make(2, 55, 0.26f, 12f, 0.82f),
            Make(2, 56, 0.34f, 12f, 0.70f),
            Make(2, 57, 2.55f, 22f, 0.84f),
            Make(2, 58, 0.10f, 6f, 0.86f)
        };

        [MenuItem("LogistiCore/UI/Draw Badge References")]
        public static void DrawAll() => Draw(0, Badges.Length, 96);

        /// <summary>Draws the badges <paramref name="from"/>…<paramref name="to"/> again; the others stay as they are.</summary>
        internal static void Draw(int from, int to, int samples)
        {
            const int cell = AchievementPictures.Cell;
            const int width = AchievementPictures.Columns * cell;
            const int height = AchievementPictures.Rows * cell;
            var sheet = EveningPrizes.Sheet(Path, width, height);
            var plates = new Color[3][];
            for (var i = from; i < to; i++)
            {
                var badge = Badges[i];
                plates[badge.Metal] ??= EveningPrizes.Alone(EveningPrizes.Make(Plate + badge.Metal, 0.16f, 8f, 0.99f), cell, samples);
                var pixels = (Color[])plates[badge.Metal].Clone();
                var thing = EveningPrizes.Alone(badge.Thing, cell, samples);
                if (badge.Again != Vector2.zero)
                    Lay(pixels, thing, cell, Mathf.RoundToInt(badge.Again.x * cell), Mathf.RoundToInt(badge.Again.y * cell));
                Lay(pixels, thing, cell, Mathf.RoundToInt(badge.At.x * cell), Mathf.RoundToInt(badge.At.y * cell));
                EveningPrizes.Put(sheet, width, i % AchievementPictures.Columns * cell, i / AchievementPictures.Columns * cell, pixels, cell);
            }

            EveningTokens.Write(Path, sheet, width, height);
        }

        static void Lay(Color[] under, Color[] over, int size, int dx, int dy)
        {
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    int u = x - dx, v = y - dy;
                    if (u < 0 || v < 0 || u >= size || v >= size)
                        continue;
                    var o = over[v * size + u];
                    if (o.a <= 0.002f)
                        continue;
                    var b = under[y * size + x];
                    var a = o.a + b.a * (1f - o.a);
                    var c = (o * o.a + b * (b.a * (1f - o.a))) / a;
                    c.a = a;
                    under[y * size + x] = c;
                }
            }
        }
    }
}
