using System.IO;
using LogistiCore.Map;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Editor only: draws the world map's small pictures in the evening studio, each alone on nothing: our truck seen
    /// from above in every heading (<see cref="MapTruckSheet"/>), its cab and trailer apart, and the road events. The map
    /// shows painted road events since 26 Dec; their drawing here goes to the design folder as a reference and never over
    /// the map's sheet.
    /// </summary>
    public static class EveningTokens
    {
        public const string Folder = "Assets/Game/Map/Resources/";
        const string EventsPath = "docs/design/aksam-seferi/olaylar/MapEvents.png";
        const int CabToken = 0;
        const int TrailerToken = 1;
        const int ColdToken = 2;

        internal static EveningStudio.Shot Shot(int token, float heading, Vector3 look, float halfMetres, int pixels, int samples, int scale = 2)
        {
            var pitch = MapTruckSheet.Pitch * Mathf.Deg2Rad;
            var ahead = new Vector3(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch));
            return new EveningStudio.Shot
            {
                Scene = EveningStudio.Scene.Token,
                Token = token,
                Width = pixels,
                Height = pixels,
                Scale = scale,
                Samples = samples,
                Parallel = true,
                View = halfMetres,
                Ahead = ahead,
                Eye = look - ahead * 40f,
                Truck = new Vector4(0f, 0f, 0f, heading),
                KeyDir = new Vector3(-0.55f, 0.80f, -0.12f),
                KeySoftness = 0.12f,
                KeyColor = new Vector3(4.6f, 3.9f, 3.2f),
                Ambient = new Vector3(0.80f, 0.90f, 1.10f),
                GroundTint = new Vector3(0.14f, 0.17f, 0.24f),
                Exposure = 1.30f,
                Saturation = 1.15f,
                Contrast = 0.22f,
                Bloom = 0f,
                Brush = 0.2f,
                BrushRadius = 2,
                Cutout = true
            };
        }

        // The scenes in the shader's order (EveningTokens.hlsl, from 10), matching the event types from 1 on.
        const int FirstEvent = 10;

        /// <summary>Draws every road event's scene, each as large as its cell allows, and returns where this drawing's road runs.</summary>
        [MenuItem("LogistiCore/Map/Draw Evening Road Events")]
        public static void DrawRoadEvents() => Debug.Log(DrawEvents());

        internal static string DrawEvents()
        {
            const int w = MapEventSheet.Width;
            const int cell = MapEventSheet.Cell;
            var sheet = new Color[w * MapEventSheet.Height];
            var table = new System.Text.StringBuilder();
            var up = Mathf.Cos(MapTruckSheet.Pitch * Mathf.Deg2Rad);
            for (var i = 0; i < MapEventSheet.Columns * MapEventSheet.Rows; i++)
            {
                // A quick small drawing finds the scene's box; the real one fills the cell with it.
                const int probe = 128;
                const float wide = 6f;
                var found = Draw(Shot(FirstEvent + i, 0f, Vector3.zero, wide, probe, 4, 1));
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
                var half = Mathf.Max(max.x - min.x, max.y - min.y) * 0.5f * perPixel * 1.09f;
                var pixels = Draw(Shot(FirstEvent + i, 0f, new Vector3(middle.x, middle.y / up, 0f), half, cell, 96));
                Ground(pixels, cell, 2f, -3f, 2.2f, 0.45f);
                var rect = MapEventSheet.CellRect(i);
                for (var y = 0; y < cell; y++)
                {
                    for (var x = 0; x < cell; x++)
                        sheet[(rect.y + y) * w + rect.x + x] = pixels[y * cell + x];
                }

                table.Append("new Vector2(").Append((0.5f - middle.x / (half * 2f)).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append("f, ")
                    .Append((0.5f - middle.y / (half * 2f)).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append("f),\n");
            }

            Write(EventsPath, sheet, w, MapEventSheet.Height);
            return table.ToString();
        }

        internal static Color[] Draw(EveningStudio.Shot shot)
        {
            var picture = EveningStudio.Draw(shot);
            try
            {
                return picture.GetPixels();
            }
            finally
            {
                Object.DestroyImmediate(picture);
            }
        }

        [MenuItem("LogistiCore/Map/Draw Evening Truck")]
        public static void DrawTruck()
        {
            const int w = MapTruckSheet.Width;
            const int h = MapTruckSheet.Height;
            var sheet = new Color[w * h];
            for (var i = 0; i < MapTruckSheet.Headings; i++)
            {
                Cell(sheet, w, MapTruckSheet.CabRect(i), CabToken, i, MapTruckSheet.CabMiddle);
                Cell(sheet, w, MapTruckSheet.TrailerRect(i, false), TrailerToken, i, MapTruckSheet.TrailerMiddle);
                Cell(sheet, w, MapTruckSheet.TrailerRect(i, true), ColdToken, i, MapTruckSheet.TrailerMiddle);
            }

            Write(Folder + MapTruckSheet.Resource + ".png", sheet, w, h);
        }

        static void Cell(Color[] sheet, int width, RectInt cell, int token, int heading, Vector2 middle)
        {
            var radians = MapTruckSheet.Radians(heading);
            var at = EveningStudio.FromLocal(new Vector4(0f, 0f, 0f, radians), new Vector3(0f, middle.x, middle.y));
            var pixels = Draw(Shot(token, radians, at, cell.width * 0.5f / MapTruckSheet.PixelsPerMetre, cell.width, 40));
            Ground(pixels, cell.width, 2f, -2f, 1.6f, 0.42f);
            for (var y = 0; y < cell.height; y++)
            {
                for (var x = 0; x < cell.width; x++)
                    sheet[(cell.y + y) * width + cell.x + x] = pixels[y * cell.width + x];
            }
        }

        /// <summary>
        /// Puts a soft dark shadow and a thin dark rim behind a cut-out, so it stands on the map instead of floating
        /// over it: the shadow falls (<paramref name="dx"/>, <paramref name="dy"/>) pixels away.
        /// </summary>
        internal static void Ground(Color[] pixels, int size, float dx, float dy, float blur, float strength)
        {
            var alpha = new float[pixels.Length];
            for (var i = 0; i < pixels.Length; i++)
                alpha[i] = pixels[i].a;
            var reach = Mathf.CeilToInt(blur * 2f);
            var dark = new Color(0.012f, 0.030f, 0.060f, 1f);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var shade = 0f;
                    var weight = 0f;
                    var rim = 0f;
                    for (var j = -reach; j <= reach; j++)
                    {
                        for (var i = -reach; i <= reach; i++)
                        {
                            var g = Mathf.Exp(-(i * i + j * j) / (2f * blur * blur));
                            weight += g;
                            shade += g * At(alpha, size, x + i - Mathf.RoundToInt(dx), y + j - Mathf.RoundToInt(dy));
                            if (i * i + j * j <= 1)
                                rim = Mathf.Max(rim, At(alpha, size, x + i, y + j));
                        }
                    }

                    var under = Mathf.Max(shade / weight * strength, rim * 0.55f);
                    var c = pixels[y * size + x];
                    var a = c.a + under * (1f - c.a);
                    if (a <= 0.002f)
                    {
                        pixels[y * size + x] = new Color(dark.r, dark.g, dark.b, 0f);
                        continue;
                    }

                    var mixed = (c * c.a + dark * (under * (1f - c.a))) / a;
                    mixed.a = a;
                    pixels[y * size + x] = mixed;
                }
            }
        }

        static float At(float[] alpha, int size, int x, int y)
        {
            return x < 0 || y < 0 || x >= size || y >= size ? 0f : alpha[y * size + x];
        }

        internal static void Write(string path, Color[] pixels, int width, int height)
        {
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            picture.SetPixels(pixels);
            picture.Apply(false);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            if (!path.StartsWith("Assets/"))
                return;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }
}
