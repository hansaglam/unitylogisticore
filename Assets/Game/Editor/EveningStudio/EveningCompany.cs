using LogistiCore.UI;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Editor only: draws the Company screen's pictures (<see cref="CompanyPictures"/>) in the evening studio: our depot at
    /// dusk with an empty yard and with a truck at each of its docks. The name on its board is written by the game.
    /// </summary>
    public static class EveningCompany
    {
        /// <summary>Metres: where the first dock stands, how far apart the docks are, how far away the front is.</summary>
        const float FirstDock = 10.6f;
        const float Spacing = 4f;
        const float Front = 58f;
        const float EyeHeight = 5.4f;

        /// <summary>The picture's edges where the depot's front stands (metres).</summary>
        const float Left = -9.4f;
        const float Wide = 43.2f;
        const float Low = -3.6f;

        /// <summary>The name board's middle, right of the first dock and over the yard, and its half size.</summary>
        const float BoardX = 6f;
        const float BoardY = 7.05f;

        public static EveningStudio.Shot Yard(int trucks, int width, int scale, int samples)
        {
            var height = Mathf.RoundToInt(width * CompanyPictures.Height / (float)CompanyPictures.Width);
            var high = Wide * height / width;
            var shot = new EveningStudio.Shot
            {
                Scene = EveningStudio.Scene.Yard,
                Width = width,
                Height = height,
                Scale = scale,
                Samples = samples,
                Eye = new Vector3(0f, EyeHeight, 0f),
                Ahead = Vector3.forward,
                View = 2f * Mathf.Atan(high * 0.5f / Front) * Mathf.Rad2Deg,
                Shift = new Vector2((Left + Wide * 0.5f) / Front, (Low + high * 0.5f - EyeHeight) / Front),
                Aperture = 0f,
                Focus = 45f,
                KeyDir = new Vector3(-0.86f, 0.30f, -0.18f),
                KeySoftness = 0.20f,
                KeyColor = new Vector3(0.95f, 0.46f, 0.34f),
                GlowDir = new Vector3(-0.30f, 0f, 0.95f),
                Ambient = Vector3.one * 1.02f,
                Exposure = 2.1f,
                Saturation = 1.12f,
                Contrast = 0.40f,
                House = new Vector4(FirstDock, 0f, Front, 0f),
                HouseB = new Vector4(trucks, Spacing, BoardX, BoardY),
                Truck = new Vector4(FirstDock, 0f, Front - 14.95f, Mathf.PI)
            };

            var warm = new Color(1f, 0.66f, 0.34f);
            for (var dock = 0; dock < CompanyPictures.Docks; dock++)
            {
                var x = FirstDock + dock * Spacing;
                // Under the canopy, and inside the hall.
                shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(x, 5.12f, Front - 1.0f), Aim = new Vector3(0f, -1f, -0.28f), Color = warm, Strength = 95f, Full = 0.62f, End = 0.05f, Size = 0.26f });
                shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(x, 5.2f, Front + 4.4f), Aim = Vector3.down, Color = new Color(1f, 0.74f, 0.44f), Strength = 44f, Full = 0f, End = -1f, Size = 0.4f });
                if (dock < trucks)
                    shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(x, 0.84f, Front - 15.15f), Aim = new Vector3(-0.05f, -0.10f, -1f), Color = new Color(1f, 0.84f, 0.60f), Strength = 240f, Full = 0.975f, End = 0.45f, Size = 0.10f });
            }

            // Two lamps on the long wall past the docks, one over the office's door.
            Wall(shot, FirstDock + 16.6f, 6.0f, Front);
            Wall(shot, FirstDock + 21.4f, 6.0f, Front);
            Wall(shot, FirstDock - 5.35f, 3.55f, Front - 1.1f);

            // A mast at the lawn's edge, and one behind us that lights the cabs.
            Mast(shot, -3.4f, 47f, 260f);
            shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(-2f, 11f, 20f), Aim = new Vector3(0.52f, -0.24f, 0.82f), Color = new Color(1f, 0.80f, 0.58f), Strength = 780f, Full = 0.95f, End = 0.72f, Size = 0.5f });

            var leaf = new Color(0.050f, 0.092f, 0.030f);
            var dark = new Color(0.030f, 0.060f, 0.034f);
            Tree(shot, EveningStudio.PlantKind.Poplar, -7.2f, 66f, 13.5f, 1.5f, 2f, dark);
            Tree(shot, EveningStudio.PlantKind.Poplar, -10.8f, 68f, 14.5f, 1.6f, 5f, dark);
            Tree(shot, EveningStudio.PlantKind.Poplar, -4.0f, 72f, 12.5f, 1.4f, 8f, dark);
            Tree(shot, EveningStudio.PlantKind.Broadleaf, -8.6f, 55f, 6.4f, 2.6f, 6f, leaf);
            Tree(shot, EveningStudio.PlantKind.Shrub, -4.6f, 56.4f, 1.2f, 1.3f, 3f, leaf);
            Tree(shot, EveningStudio.PlantKind.Shrub, -5.2f, 53.0f, 1.1f, 1.2f, 7f, leaf);
            return shot;
        }

        internal static void Wall(EveningStudio.Shot shot, float x, float y, float z)
        {
            shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(x, y, z - 0.42f), Aim = new Vector3(0f, -1f, 0.10f), Color = new Color(1f, 0.64f, 0.32f), Strength = 34f, Full = 0.80f, End = 0.10f, Size = 0.16f });
        }

        static void Mast(EveningStudio.Shot shot, float x, float z, float strength)
        {
            shot.Posts.Add(new Vector4(x, 0f, z, Mathf.PI * 0.5f));
            shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(x + 1.25f, 9.38f, z), Aim = new Vector3(0.25f, -1f, 0f), Color = new Color(1f, 0.70f, 0.38f), Strength = strength, Full = 0.72f, End = 0.12f, Size = 0.14f });
        }

        static void Tree(EveningStudio.Shot shot, EveningStudio.PlantKind kind, float x, float z, float height, float radius, float seed, Color tone)
        {
            shot.Plants.Add(new EveningStudio.Plant { Kind = kind, At = new Vector3(x, 0f, z), Height = height, Radius = radius, Seed = seed, Tone = tone });
        }

        const string Folder = "Assets/Game/UI/Resources/";

        // In the sheet's order (CompanyPictures' constants).
        static readonly EveningPrizes.Picture[] Things =
        {
            EveningPrizes.Make(44, 0.30f, 14f, 1.00f),
            EveningPrizes.Make(45, 0.42f, 20f, 1.00f),
            EveningPrizes.Make(46, 0.40f, 8f, 1.00f),
            EveningPrizes.Make(39, 2.55f, 26f, 1.00f)
        };

        [MenuItem("LogistiCore/UI/Draw Company Pictures")]
        public static void DrawAll()
        {
            DrawYard(96);
            DrawThings(0, Things.Length, 96);
        }

        internal static void DrawThings(int from, int to, int samples)
        {
            EveningPrizes.Draw(Folder + CompanyPictures.Sheet + ".png", Things, CompanyPictures.Cell, CompanyPictures.Columns, CompanyPictures.Rows, from, to, samples);
        }

        /// <summary>
        /// The empty yard as a whole picture, then only the part that changes with one, two, three and four trucks in,
        /// melting into the empty one at its edges.
        /// </summary>
        internal static void DrawYard(int samples)
        {
            const int w = CompanyPictures.Width;
            const int h = CompanyPictures.Height;
            var empty = EveningTokens.Draw(Yard(0, w, 2, samples));
            Write(Folder + CompanyPictures.EmptyYard + ".png", empty, w, h);
            var part = CompanyPictures.TrucksPart;
            const int sheetW = CompanyPictures.TrucksPartWidth * 2;
            const int sheetH = CompanyPictures.TrucksPartHeight * 2;
            var sheet = new Color[sheetW * sheetH];
            for (var trucks = 1; trucks <= CompanyPictures.Docks; trucks++)
            {
                var full = EveningTokens.Draw(Yard(trucks, w, 2, samples));
                var cell = CompanyPictures.TrucksCell(trucks);
                for (var y = 0; y < part.height; y++)
                {
                    for (var x = 0; x < part.width; x++)
                    {
                        var at = (part.y + y) * w + part.x + x;
                        var melt = Mathf.Clamp01(Mathf.Min(x, part.height - 1 - y) / 14f);
                        sheet[(cell.y + y) * sheetW + cell.x + x] = Color.Lerp(empty[at], full[at], melt * melt * (3f - 2f * melt));
                    }
                }
            }

            Write(Folder + CompanyPictures.Trucks + ".png", sheet, sheetW, sheetH);
        }

        /// <summary>Pictures without holes: no alpha, no small copies.</summary>
        static void Write(string path, Color[] pixels, int width, int height)
        {
            for (var i = 0; i < pixels.Length; i++)
                pixels[i].a = 1f;
            EveningTokens.Write(path, pixels, width, height);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
    }
}
