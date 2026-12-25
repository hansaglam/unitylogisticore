using System;
using System.IO;
using LogistiCore.Facility;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// The Facility's trees, shrubs, flowers and grass edges in the evening line (25 December,
    /// docs/design/ui-gorsel-cila/gorsel-kimlik.md §12). The Facility's camera never turns, so a plant is a painted cut-out
    /// picture facing it: a full crown for two triangles. All pictures share one sheet and one material, so a merged grove is
    /// one draw call. <see cref="DrawSheet"/> paints the sheet with <see cref="EveningStudio"/> once; the scene setup only
    /// places its cells.
    /// </summary>
    public static class FacilityPlants
    {
        public const string SheetPath = "Assets/Game/Facility/Models/FacilityPlants.png";
        public const string MaterialPath = FacilitySceneSetup.GeneratedFolder + "/FacilityPlants.mat";

        /// <summary>Our own small shader: URP's see-through ones do not write depth, and a crown must hide what stands behind it.</summary>
        const string ShaderName = "LogistiCore/Facility Plants";

        /// <summary>The sheet's side in pixels.</summary>
        public const int SheetSize = 1024;

        /// <summary>Below this much cover a pixel is left out altogether, so it hides nothing behind it.</summary>
        const float Cutoff = 0.06f;

        /// <summary>A picture on the sheet: its pixels, its scale and how far up from its lower edge the plant's foot is.</summary>
        public readonly struct Cell
        {
            public Cell(int x, int y, int width, int height, float pixelsPerMeter, float below)
            {
                Pixels = new RectInt(x, y, width, height);
                PixelsPerMeter = pixelsPerMeter;
                Below = below;
            }

            public RectInt Pixels { get; }
            public float PixelsPerMeter { get; }

            /// <summary>Metres of the picture under the foot: the crown's near side hangs lower than the trunk's foot.</summary>
            public float Below { get; }

            public Vector2 Size => new Vector2(Pixels.width, Pixels.height) / PixelsPerMeter;
            public Rect Uv => new Rect((float)Pixels.x / SheetSize, (float)Pixels.y / SheetSize, (float)Pixels.width / SheetSize, (float)Pixels.height / SheetSize);
        }

        const float TreeScale = 52f;
        const float ShrubScale = 72f;
        const float FlowerScale = 62f;

        public const int Conifers = 4;
        public const int Poplars = 2;
        public const int Rounds = 4;
        public const int ShrubKinds = 4;
        public const int FlowerKinds = 4;

        public static Cell Conifer(int kind) => new Cell(168 * kind, 576, 168, 320, TreeScale, 0.92f);
        public static Cell Poplar(int kind) => new Cell(672 + 128 * kind, 576, 128, 320, TreeScale, 0.42f);
        public static Cell Round(int kind) => new Cell(208 * kind, 320, 208, 256, TreeScale, 0.46f);
        public static Cell Shrub(int kind) => new Cell(128 * kind, 192, 128, 128, ShrubScale, 0.44f);
        public static Cell Flowers(int kind) => new Cell(152 * kind, 896, 152, 128, FlowerScale, 0.88f);
        static readonly Cell Shade = new Cell(0, 64, 128, 128, 42f, 0f);
        static readonly Cell Soil = new Cell(128, 64, 256, 128, FlowerScale, 0f);

        /// <summary>The grass edge runs over the sheet's whole width, so it can repeat along a road.</summary>
        static readonly Cell Edge = new Cell(0, 0, SheetSize, 64, 73f, 0f);

        /// <summary>The picture for a tree of the yard's plan: <paramref name="index"/> picks one of its kind's.</summary>
        public static Cell Tree(FacilityTreeKind kind, int index)
        {
            switch (kind)
            {
                case FacilityTreeKind.Conifer: return Conifer(index % Conifers);
                case FacilityTreeKind.Poplar: return Poplar(index % Poplars);
                default: return Round(index % Rounds);
            }
        }

        /// <summary>True when the sheet is there; without it the scene keeps the low-poly models.</summary>
        public static bool Painted => File.Exists(SheetPath);

        // ----- Placing -----

        static Vector3 ToCamera => FacilityUnseenFaces.ToCamera;
        static Vector3 PictureUp => Quaternion.Euler(FacilityCameraRig.DefaultPitch, FacilityCameraRig.DefaultYaw, 0f) * Vector3.up;
        static Vector3 PictureRight => Quaternion.Euler(0f, FacilityCameraRig.DefaultYaw, 0f) * Vector3.right;

        /// <summary>How near the camera a place is: draw the smaller first.</summary>
        public static float Nearness(Vector3 world) => Vector3.Dot(world, ToCamera);

        /// <summary>
        /// A plant's picture standing at <paramref name="foot"/> (world), square to the camera and drawn towards it until its
        /// lower edge clears the ground: along parallel lines that does not move it on the screen. Never mirrored: the evening's
        /// light is painted on its right side.
        /// </summary>
        public static void Card(Transform parent, Material material, in Cell cell, Vector3 foot, float scale, Color low, Color high)
        {
            var size = cell.Size * scale;
            var below = cell.Below * scale;
            var at = foot + ToCamera * (below / Mathf.Tan(FacilityCameraRig.DefaultPitch * Mathf.Deg2Rad) + 0.12f);
            var right = PictureRight * (size.x * 0.5f);
            var up = PictureUp;
            Quad(parent, "Card", material,
                at - right - up * below, at + right - up * below, at + right + up * (size.y - below), at - right + up * (size.y - below),
                cell.Uv, low, high);
        }

        /// <summary>The navy shadow under a plant, falling away from the evening's light.</summary>
        public static void Shadow(Transform parent, Material material, Vector3 foot, float radius, float reach, float strength)
        {
            var sun = FacilityUnseenFaces.ToSun(FacilityLight.BlueHour);
            var away = -new Vector3(sun.x, 0f, sun.z).normalized;
            var side = new Vector3(away.z, 0f, -away.x) * radius;
            var near = foot - away * radius + Vector3.up * 0.018f;
            var far = foot + away * (radius + reach) + Vector3.up * 0.018f;
            var tint = new Color(1f, 1f, 1f, strength);
            Quad(parent, "Shade", material, near - side, near + side, far + side, far - side, Shade.Uv, tint, tint);
        }

        /// <summary>The dug, uneven earth a clump of flowers stands in.</summary>
        public static void Earth(Transform parent, Material material, Vector3 center, Vector2 size)
        {
            var x = Vector3.right * (size.x * 0.5f);
            var z = Vector3.forward * (size.y * 0.5f);
            var at = center + Vector3.up * 0.024f;
            Quad(parent, "Earth", material, at - x - z, at + x - z, at + x + z, at - x + z, Soil.Uv, Color.white, Color.white);
        }

        /// <summary>
        /// Grass growing over a hard edge from <paramref name="from"/> to <paramref name="to"/> (world, on the edge):
        /// <paramref name="over"/> points onto the hard ground. Lying flat, or standing against a fence's foot.
        /// </summary>
        public static void GrassEdge(Transform parent, Material material, Vector3 from, Vector3 to, Vector3 over, float height, float shift, bool standing)
        {
            var size = Edge.Size;
            var length = Vector3.Distance(from, to);
            var uv = new Rect(shift, Edge.Uv.y, length / size.x, Edge.Uv.height);
            var lift = Vector3.up * height;
            // The picture's lower two fifths lie on the grass, the rest reaches over the edge.
            var back = standing ? over * -0.10f : over * (size.y * -0.42f);
            var front = standing ? over * -0.10f + Vector3.up * (size.y * 0.62f) : over * (size.y * 0.58f);
            if (standing)
                uv = new Rect(uv.x, uv.y + uv.height * 0.22f, uv.width, uv.height * 0.78f);
            var a = from + back + lift;
            var b = to + back + lift;
            var c = to + front + lift;
            var d = from + front + lift;
            // Whichever way the edge runs, its face looks up (or at the camera).
            if (Vector3.Dot(Vector3.Cross(d - a, b - a), ToCamera) < 0f)
                Quad(parent, "GrassEdge", material, b, a, d, c, new Rect(uv.x + uv.width, uv.y, -uv.width, uv.height), GrassLight, GrassLight);
            else
                Quad(parent, "GrassEdge", material, a, b, c, d, uv, GrassLight, GrassLight);
        }

        /// <summary>The edge's grass is the ground texture's own; this is the evening light the ground is lit with.</summary>
        internal static readonly Color GrassLight = EveningOnTheGround();

        static Color EveningOnTheGround()
        {
            var light = FacilityLight.BlueHour;
            var sun = light.Sun.linear * (light.SunIntensity * Mathf.Max(FacilityUnseenFaces.ToSun(light).y, 0f));
            var sky = light.AmbientSky.linear;
            var tint = FacilitySceneSetup.GrassTint.linear;
            return new Color((sun.r + sky.r) * tint.r, (sun.g + sky.g) * tint.g, (sun.b + sky.b) * tint.b, 1f).gamma;
        }

        static void Quad(Transform parent, string name, Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv, Color low, Color high)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            item.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            // The project works in linear light and vertex colours pass as they are.
            var l = Linear(low);
            var h = Linear(high);
            var normal = Vector3.Cross(d - a, b - a).normalized;
            var mesh = new Mesh
            {
                name = name,
                vertices = new[] { Local(item, a), Local(item, b), Local(item, c), Local(item, d) },
                uv = new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) },
                colors = new[] { l, l, h, h },
                normals = new[] { normal, normal, normal, normal },
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            mesh.RecalculateBounds();
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Vector3 Local(GameObject item, Vector3 world) => item.transform.InverseTransformPoint(world);

        static Color Linear(Color color)
        {
            var linear = color.linear;
            linear.a = color.a;
            return linear;
        }

        /// <summary>The plants' one material: the sheet, blended softly, still hiding what stands behind a crown.</summary>
        public static Material EnsureMaterial()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            if (sheet == null)
                return null;
            ImportSheet();
            var shader = Shader.Find(ShaderName);
            if (shader == null)
                throw new InvalidOperationException("The shader " + ShaderName + " was not found.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.shader = shader;
            material.SetTexture("_BaseMap", sheet);
            material.SetFloat("_Cutoff", Cutoff);
            material.renderQueue = -1;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void ImportSheet()
        {
            if (!(AssetImporter.GetAtPath(SheetPath) is TextureImporter importer))
                return;
            if (importer.wrapModeU == TextureWrapMode.Repeat && importer.wrapModeV == TextureWrapMode.Clamp && importer.alphaIsTransparency
                && importer.mipmapEnabled && importer.maxTextureSize == SheetSize && !importer.isReadable)
                return;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.maxTextureSize = SheetSize;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        // ----- Painting the sheet -----

        [MenuItem("LogistiCore/Facility/Draw Evening Plants")]
        static void DrawFromMenu()
        {
            DrawSheet(SheetPath, 64);
            AssetDatabase.ImportAsset(SheetPath, ImportAssetOptions.ForceSynchronousImport);
            EnsureMaterial();
        }

        /// <summary>Paints every cell and writes the sheet; the studio needs the editor's graphics card.</summary>
        public static void DrawSheet(string path, int samples)
        {
            var sheet = new Color[SheetSize * SheetSize];
            var needles = new[] { new Color(0.034f, 0.082f, 0.058f), new Color(0.044f, 0.096f, 0.056f), new Color(0.030f, 0.072f, 0.060f), new Color(0.050f, 0.100f, 0.062f) };
            for (var i = 0; i < Conifers; i++)
            {
                var plant = Of(EveningStudio.PlantKind.Spruce, new[] { 5.5f, 5.0f, 5.75f, 4.6f }[i], new[] { 1.36f, 1.42f, 1.22f, 1.30f }[i], 3f + i * 5f, needles[i]);
                Paint(sheet, Conifer(i), samples, plant);
            }

            var flames = new[] { new Color(0.075f, 0.130f, 0.048f), new Color(0.060f, 0.112f, 0.052f) };
            for (var i = 0; i < Poplars; i++)
                Paint(sheet, Poplar(i), samples, Of(EveningStudio.PlantKind.Poplar, 5.75f - 0.25f * i, 0.86f + 0.06f * i, 2f + i * 4f, flames[i]));

            var leaves = new[] { new Color(0.070f, 0.128f, 0.044f), new Color(0.056f, 0.110f, 0.050f), new Color(0.088f, 0.135f, 0.042f), new Color(0.050f, 0.100f, 0.054f) };
            for (var i = 0; i < Rounds; i++)
                Paint(sheet, Round(i), samples, Of(EveningStudio.PlantKind.Broadleaf, new[] { 4.5f, 4.1f, 4.7f, 3.9f }[i], new[] { 1.40f, 1.50f, 1.40f, 1.44f }[i], 1f + i * 3f, leaves[i]));

            for (var i = 0; i < ShrubKinds; i++)
            {
                var shrub = Of(EveningStudio.PlantKind.Shrub, new[] { 1.05f, 0.82f, 1.12f, 0.90f }[i], new[] { 0.50f, 0.54f, 0.46f, 0.50f }[i], 2f + i * 7f, leaves[(i + 1) % Rounds]);
                shrub.Petals = i == 3 ? 0.10f : 0f;
                Paint(sheet, Shrub(i), samples, shrub);
            }

            for (var i = 0; i < FlowerKinds; i++)
                Paint(sheet, Flowers(i), samples, Clump(i));

            PaintShade(sheet);
            PaintSoil(sheet);
            PaintGrassEdge(sheet);

            var texture = new Texture2D(SheetSize, SheetSize, TextureFormat.RGBA32, false);
            try
            {
                texture.SetPixels(sheet);
                texture.Apply(false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        static EveningStudio.Plant Of(EveningStudio.PlantKind kind, float height, float radius, float seed, Color tone)
        {
            return new EveningStudio.Plant { Kind = kind, Height = height, Radius = radius, Seed = seed, Tone = tone };
        }

        /// <summary>A loose clump of flowering plants of different heights with grass between them.</summary>
        static EveningStudio.Plant[] Clump(int kind)
        {
            const int count = 11;
            var clump = new EveningStudio.Plant[count];
            for (var i = 0; i < count; i++)
            {
                var a = Rnd(kind, i, 1);
                var b = Rnd(kind, i, 2);
                var c = Rnd(kind, i, 3);
                var along = Mathf.Lerp(-1.04f, 1.04f, (i + 0.15f + 0.7f * a) / count);
                var deep = (b - 0.5f) * 0.62f * Mathf.Sqrt(Mathf.Max(1f - along * along / 1.5f, 0.1f));
                var grass = i % 4 == 3;
                var plant = grass
                    ? Of(EveningStudio.PlantKind.Tuft, 0.42f + 0.22f * c, 0.20f, 5f + i * 3f + kind, new Color(0.085f, 0.140f, 0.055f))
                    : Of(EveningStudio.PlantKind.Shrub, 0.30f + 0.28f * c, 0.17f + 0.10f * a, 11f + i * 5f + kind * 3f, new Color(0.055f, 0.110f, 0.045f));
                plant.At = new Vector3(along, 0f, deep);
                plant.Petals = grass ? 0f : 0.20f + 0.20f * b;
                // Drifts of one colour, not one of each in turn.
                plant.Second = Mathf.PerlinNoise(along * 1.1f + kind * 7.3f, 0.4f) > 0.48f ? 0.88f : 0.12f;
                clump[i] = plant;
            }

            return clump;
        }

        static void Paint(Color[] sheet, in Cell cell, int samples, params EveningStudio.Plant[] plants)
        {
            var light = FacilityLight.BlueHour;
            var sun = light.Sun.linear;
            var size = cell.Size;
            var middle = PictureUp * (size.y * 0.5f - cell.Below);
            var shot = new EveningStudio.Shot
            {
                Scene = EveningStudio.Scene.Plant,
                Width = cell.Pixels.width,
                Height = cell.Pixels.height,
                Scale = 3,
                Samples = samples,
                Eye = middle + ToCamera * 14f,
                Ahead = -ToCamera,
                View = size.y * 0.5f,
                Parallel = true,
                KeyDir = FacilityUnseenFaces.ToSun(light),
                KeySoftness = 0.16f,
                KeyColor = new Vector3(sun.r, sun.g, sun.b) * 3.0f,
                Ambient = new Vector3(0.37f, 0.53f, 0.80f),
                GroundTint = new Vector3(0.030f, 0.046f, 0.052f),
                PetalA = new Color(0.58f, 0.16f, 0.26f),
                PetalB = new Color(0.52f, 0.37f, 0.62f),
                Exposure = 1.55f,
                Saturation = 1.0f,
                Contrast = 0.22f,
                Bloom = 0f,
                Brush = 0.72f,
                BrushRadius = 3,
                Cutout = true
            };
            shot.Plants.AddRange(plants);
            var picture = EveningStudio.Draw(shot);
            try
            {
                var from = picture.GetPixels();
                for (var y = 0; y < cell.Pixels.height; y++)
                {
                    for (var x = 0; x < cell.Pixels.width; x++)
                    {
                        var p = from[y * cell.Pixels.width + x];
                        // The cell's rim stays clear, so neighbours never show.
                        var rim = Mathf.Min(Mathf.Min(x, y), Mathf.Min(cell.Pixels.width - 1 - x, cell.Pixels.height - 1 - y));
                        var a = rim < 1 ? 0f : Mathf.Clamp01((p.a - 0.03f) / 0.94f);
                        var k = p.a > 0.004f ? 1f / p.a : 0f;
                        sheet[(cell.Pixels.y + y) * SheetSize + cell.Pixels.x + x] = new Color(Mathf.Clamp01(p.r * k), Mathf.Clamp01(p.g * k), Mathf.Clamp01(p.b * k), a);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(picture);
            }
        }

        static void PaintShade(Color[] sheet)
        {
            var cell = Shade.Pixels;
            for (var y = 0; y < cell.height; y++)
            {
                for (var x = 0; x < cell.width; x++)
                {
                    var u = (x + 0.5f) / cell.width * 2f - 1f;
                    var v = (y + 0.5f) / cell.height * 2f - 1f;
                    var away = Mathf.Sqrt(u * u + v * v) + (FacilityGroundTextures.Noise(x / 128f, y / 128f, 9, 71) - 0.5f) * 0.22f;
                    var cover = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.12f, 0.92f, away));
                    sheet[(cell.y + y) * SheetSize + cell.x + x] = new Color(0.030f, 0.052f, 0.098f, cover * 0.86f);
                }
            }
        }

        static void PaintSoil(Color[] sheet)
        {
            var cell = Soil.Pixels;
            for (var y = 0; y < cell.height; y++)
            {
                for (var x = 0; x < cell.width; x++)
                {
                    var u = (x + 0.5f) / cell.width * 2f - 1f;
                    var v = (y + 0.5f) / cell.height * 2f - 1f;
                    var broad = FacilityGroundTextures.Noise(x / 256f, y / 256f, 11, 31);
                    var fine = FacilityGroundTextures.Noise(x / 256f, y / 256f, 64, 37);
                    var away = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 2.6f) + Mathf.Pow(Mathf.Abs(v), 2.6f), 1f / 2.6f) + (broad - 0.5f) * 0.42f + (fine - 0.5f) * 0.10f;
                    var cover = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.62f, 0.86f, away));
                    var tone = 0.70f + 0.45f * broad + 0.35f * (fine - 0.5f);
                    sheet[(cell.y + y) * SheetSize + cell.x + x] = new Color(0.150f * tone, 0.142f * tone, 0.150f * tone, cover * 0.94f);
                }
            }
        }

        /// <summary>
        /// The edge of the grass, in the ground texture's own colours: from the grass (below) it thickens, ends unevenly and
        /// sends blades out over the hard ground, with their shadow under them. Repeats along its length.
        /// </summary>
        static void PaintGrassEdge(Color[] sheet)
        {
            var w = SheetSize;
            var h = Edge.Pixels.height;
            var strip = new Color[w * h];
            float Line(int x)
            {
                var u = (float)x / w;
                return 21f + (FacilityGroundTextures.Noise(u, 0.31f, 14, 5) - 0.5f) * 15f + (FacilityGroundTextures.Noise(u, 0.77f, 52, 9) - 0.5f) * 9f;
            }

            for (var x = 0; x < w; x++)
            {
                var line = Line(x);
                for (var y = 0; y < h; y++)
                {
                    var shadow = 0.50f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(line, line + 17f, y));
                    var body = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 13f, y)) * Mathf.Clamp01(line - y + 0.5f);
                    var grass = FacilityGroundTextures.GrassTone((float)x / w * 0.875f, (float)y / w);
                    var color = new Color(0.05f, 0.075f, 0.075f, y < line ? 0f : shadow);
                    strip[y * w + x] = Over(new Color(grass.r, grass.g, grass.b, body), color);
                }
            }

            const int blades = 1500;
            for (var i = 0; i < blades; i++)
            {
                var x0 = Rnd(1, i, 11) * w;
                var foot = Line((int)x0 % w) - 1f - 9f * Rnd(1, i, 12);
                var length = 7f + 21f * Mathf.Pow(Rnd(1, i, 13), 1.8f);
                var lean = (Rnd(1, i, 14) - 0.5f) * 1.5f;
                var wide = 0.75f + 0.6f * Rnd(1, i, 15);
                var tone = FacilityGroundTextures.BladeTone(Rnd(1, i, 16)) * 0.95f;
                for (var s = 0f; s < length; s += 0.5f)
                {
                    var t = s / length;
                    var x = x0 + lean * length * t * t;
                    var y = foot + s * (1f - 0.18f * t * Mathf.Abs(lean));
                    Stamp(strip, w, h, x, y, wide * (1f - 0.8f * t), tone * (0.72f + 0.42f * t));
                }
            }

            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var p = strip[y * w + x];
                    // The rows next to the other pictures stay clear.
                    if (y >= h - 2)
                        p.a = 0f;
                    sheet[y * SheetSize + x] = p;
                }
            }
        }

        static void Stamp(Color[] strip, int w, int h, float x, float y, float radius, Color color)
        {
            for (var j = Mathf.FloorToInt(y - radius - 1f); j <= Mathf.CeilToInt(y + radius + 1f); j++)
            {
                if (j < 0 || j >= h)
                    continue;
                for (var i = Mathf.FloorToInt(x - radius - 1f); i <= Mathf.CeilToInt(x + radius + 1f); i++)
                {
                    var away = Mathf.Sqrt((i - x) * (i - x) + (j - y) * (j - y));
                    var cover = Mathf.Clamp01(radius + 0.5f - away);
                    if (cover <= 0f)
                        continue;
                    var at = j * w + ((i % w) + w) % w;
                    strip[at] = Over(new Color(color.r, color.g, color.b, cover * 0.85f), strip[at]);
                }
            }
        }

        static Color Over(Color top, Color under)
        {
            var a = top.a + under.a * (1f - top.a);
            if (a <= 0f)
                return new Color(top.r, top.g, top.b, 0f);
            var k = under.a * (1f - top.a);
            return new Color((top.r * top.a + under.r * k) / a, (top.g * top.a + under.g * k) / a, (top.b * top.a + under.b * k) / a, a);
        }

        /// <summary>A repeatable 0..1 value.</summary>
        internal static float Rnd(int a, int b, int seed)
        {
            unchecked
            {
                var h = (uint)(a * 374761393 + b * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
