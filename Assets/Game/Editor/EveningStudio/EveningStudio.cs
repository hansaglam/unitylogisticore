using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// The studio of our own visual line, "Akşam Seferi" (25 December, docs/design/ui-gorsel-cila/gorsel-kimlik.md §12): dusk
    /// light on soft shapes, painted over with a brush. It traces light through a scene of distance functions on the
    /// editor's graphics card (<c>EveningStudio.compute</c>, <c>EveningShapes.hlsl</c>) and hands back a finished picture.
    /// Editor only: the game ships the pictures, never the scene, so detail costs a player nothing.
    /// </summary>
    public static class EveningStudio
    {
        const string ShaderPath = "Assets/Game/Editor/EveningStudio/EveningStudio.compute";
        const string PaintPath = "Assets/Game/Editor/EveningStudio/EveningPaint.compute";

        /// <summary>One dispatch covers this many pixels a side: short enough that the graphics card always answers in time.</summary>
        const int Tile = 160;

        const int MaxLamps = 18;
        const int MaxPlants = 40;
        const int MaxPosts = 6;
        const int MaxThings = 24;

        public enum Scene
        {
            /// <summary>The Black Sea coast road.</summary>
            Land,

            /// <summary>The Aegean coast road: white houses, a windmill, olives.</summary>
            Aegean,

            /// <summary>The road over the Anatolian steppe: fairy chimneys, balloons, Erciyes.</summary>
            Anatolia,

            /// <summary>The truck alone on an evening yard: the reference picture.</summary>
            Stand,

            /// <summary>Plants on nothing, seen along parallel lines: cut-out pictures for the Facility.</summary>
            Plant,

            /// <summary>One of the map's small pictures on nothing (<see cref="Shot.Token"/>).</summary>
            Token,

            /// <summary>The company's own depot with its trucks at the docks: the Company screen's picture.</summary>
            Yard,

            /// <summary>The road over the steppe from the driver's seat.</summary>
            CabinRoad,

            /// <summary>The depot from the driver's seat of a truck standing in its yard.</summary>
            CabinYard
        }

        public enum PlantKind
        {
            Spruce = 0,
            Broadleaf = 1,
            Poplar = 2,
            Shrub = 3,
            Tuft = 4
        }

        public struct Lamp
        {
            public Vector3 At;
            public Vector3 Aim;
            public Color Color;
            public float Strength;

            /// <summary>Cosines: where the cone ends and where it is full; −1 ends nowhere (light to every side).</summary>
            public float End;
            public float Full;
            public float Size;
        }

        public struct Plant
        {
            public PlantKind Kind;
            public Vector3 At;
            public float Height;
            public float Radius;
            public float Seed;
            public Color Tone;

            /// <summary>Shrubs only: how much of the crown is in flower, and how many of the flowers take the second colour.</summary>
            public float Petals;
            public float Second;
        }

        public enum ThingKind
        {
            House = 0,
            Windmill = 1,
            Boat = 2,
            Chimney = 3,
            Balloon = 4
        }

        /// <summary>Something built or flying: a house's half width, height, half depth; a chimney's radius, height, seed; a balloon's radius and colours.</summary>
        public struct Thing
        {
            public ThingKind Kind;
            public Vector4 At;
            public Vector3 Size;
        }

        public sealed class Shot
        {
            public Scene Scene;
            public int Width;
            public int Height;

            /// <summary>Drawn this many times larger, then brought down: a finer brush.</summary>
            public int Scale = 2;
            public int Samples = 96;

            public Vector3 Eye;
            public Vector3 Ahead = Vector3.forward;

            /// <summary>Upright field of view in degrees; or, with <see cref="Parallel"/>, half the height in metres.</summary>
            public float View = 34f;
            public bool Parallel;

            /// <summary>Moves the picture without turning the eye (tangents): walls that face us stay straight.</summary>
            public Vector2 Shift;
            public float Aperture;
            public float Focus = 20f;

            public Vector3 KeyDir = Vector3.up;
            public float KeySoftness = 0.1f;
            public Vector3 KeyColor = Vector3.one;
            public Vector3 GlowDir = Vector3.forward;
            public Vector3 Ambient = Vector3.one;
            public Vector3 GroundTint = Vector3.zero;

            public Vector2 RoadStart;
            public float RoadHeading;
            public float RoadStraight;
            public float RoadRadius = 40f;
            public float RoadSweep;
            public Vector4 Truck;

            /// <summary>Which small picture <see cref="Scene.Token"/> draws (EveningTokens.hlsl).</summary>
            public int Token;
            public Vector4 House;
            public Vector4 HouseB;
            public readonly List<Vector4> Posts = new List<Vector4>();
            public readonly List<Lamp> Lamps = new List<Lamp>();
            public readonly List<Plant> Plants = new List<Plant>();
            public readonly List<Thing> Things = new List<Thing>();

            /// <summary>Left and right change places in the finished picture.</summary>
            public bool Mirror;
            public Color PetalA = Color.white;
            public Color PetalB = Color.white;

            public float Exposure = 1f;
            public float Saturation = 1.06f;
            public float Contrast = 0.25f;
            public float Bloom = 0.12f;
            public float Warmth;
            public float Brush = 0.85f;
            public int BrushRadius = 4;
            public bool Cutout;
        }

        /// <summary>A direction on the ground plan: 0 ahead (+z), turning towards +x.</summary>
        public static Vector2 Heading(float radians)
        {
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        /// <summary>The ground plan turned the way the shader turns it (<c>Rot</c>).</summary>
        public static Vector2 Turn(Vector2 p, float radians)
        {
            var s = Mathf.Sin(radians);
            var c = Mathf.Cos(radians);
            return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
        }

        /// <summary>A point given in a turned thing's own space, back in the world.</summary>
        public static Vector3 FromLocal(Vector4 at, Vector3 local)
        {
            var p = Turn(new Vector2(local.x, local.z), -at.w);
            return new Vector3(at.x + p.x, at.y + local.y, at.z + p.y);
        }

        /// <summary>Draws the shot and returns the finished picture (the caller destroys it).</summary>
        public static Texture2D Draw(Shot shot)
        {
            var shader = Load(ShaderPath);
            var brush = Load(PaintPath);

            var w = shot.Width * shot.Scale;
            var h = shot.Height * shot.Scale;
            var textures = new List<RenderTexture>();
            RenderTexture Make()
            {
                var made = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { enableRandomWrite = true, filterMode = FilterMode.Bilinear };
                made.Create();
                textures.Add(made);
                return made;
            }

            try
            {
                var sum = Make();
                Clear(sum);
                Set(shader, shot, w, h);
                var kernel = shader.FindKernel(shot.Scene.ToString());
                shader.SetTexture(kernel, "_Sum", sum);
                for (var frame = 0; frame < shot.Samples; frame++)
                {
                    shader.SetInt("_Frame", frame);
                    for (var y = 0; y < h; y += Tile)
                    {
                        for (var x = 0; x < w; x += Tile)
                        {
                            shader.SetInts("_Corner", x, y, 0, 0);
                            shader.Dispatch(kernel, Tile / 8, Tile / 8, 1);
                        }

                        GL.Flush();
                    }

                    // Let the card catch up: a queue of minutes would freeze the desktop.
                    Wait(sum);
                }

                return Develop(brush, shot, sum, Make, w, h);
            }
            finally
            {
                RenderTexture.active = null;
                foreach (var texture in textures)
                {
                    texture.Release();
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }
        }

        static ComputeShader Load(string path)
        {
            var shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(path);
            if (shader == null)
                throw new InvalidOperationException("The evening studio's shader is missing: " + path);
            return shader;
        }

        /// <summary>
        /// Through a texture of one pixel: asking for one pixel of the big one sets the whole picture's room aside each time,
        /// and the card's memory ran out after a few large pictures in a row.
        /// </summary>
        static void Wait(RenderTexture texture)
        {
            var one = RenderTexture.GetTemporary(1, 1, 0, texture.format, RenderTextureReadWrite.Linear);
            Graphics.CopyTexture(texture, 0, 0, 0, 0, 1, 1, one, 0, 0, 0, 0);
            AsyncGPUReadback.Request(one).WaitForCompletion();
            RenderTexture.ReleaseTemporary(one);
        }

        static void Clear(RenderTexture texture)
        {
            var before = RenderTexture.active;
            RenderTexture.active = texture;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
        }

        static void Set(ComputeShader shader, Shot shot, int w, int h)
        {
            var ahead = shot.Ahead.normalized;
            var right = Vector3.Cross(Vector3.up, ahead).normalized;
            var up = Vector3.Cross(ahead, right);
            var half = shot.Parallel ? shot.View : Mathf.Tan(shot.View * 0.5f * Mathf.Deg2Rad);
            shader.SetInts("_Size", w, h, 0, 0);
            shader.SetVector("_CamPos", shot.Eye);
            shader.SetVector("_CamRight", new Vector4(right.x, right.y, right.z, (shot.Mirror ? -half : half) * shot.Width / shot.Height));
            shader.SetVector("_CamUp", new Vector4(up.x, up.y, up.z, half));
            var axis = ahead + right * shot.Shift.x + up * shot.Shift.y;
            shader.SetVector("_CamAhead", new Vector4(axis.x, axis.y, axis.z, shot.Parallel ? 1f : 0f));
            shader.SetVector("_Lens", new Vector4(shot.Aperture, shot.Focus, 0f, 0f));
            var key = shot.KeyDir.normalized;
            shader.SetVector("_KeyDir", new Vector4(key.x, key.y, key.z, shot.KeySoftness));
            shader.SetVector("_KeyColor", shot.KeyColor);
            shader.SetVector("_GlowDir", new Vector3(shot.GlowDir.x, 0f, shot.GlowDir.z).normalized);
            shader.SetVector("_Ambient", shot.Ambient);
            shader.SetVector("_GroundTint", shot.GroundTint);
            shader.SetVector("_RoadA", new Vector4(shot.RoadStart.x, shot.RoadStart.y, shot.RoadHeading, shot.RoadStraight));
            shader.SetVector("_RoadB", new Vector4(shot.RoadRadius, shot.RoadSweep, 0f, 0f));
            shader.SetVector("_TruckAt", shot.Truck);
            shader.SetInt("_Token", shot.Token);
            shader.SetVector("_HouseAt", shot.House);
            shader.SetVector("_HouseB", shot.HouseB);

            var posts = new Vector4[MaxPosts];
            var postCount = Mathf.Min(shot.Posts.Count, MaxPosts);
            for (var i = 0; i < postCount; i++)
                posts[i] = shot.Posts[i];
            shader.SetInt("_Posts", postCount);
            shader.SetVectorArray("_Post", posts);

            var at = new Vector4[MaxLamps];
            var aim = new Vector4[MaxLamps];
            var color = new Vector4[MaxLamps];
            var lamps = Mathf.Min(shot.Lamps.Count, MaxLamps);
            for (var i = 0; i < lamps; i++)
            {
                var lamp = shot.Lamps[i];
                var d = lamp.Aim.sqrMagnitude > 0f ? lamp.Aim.normalized : Vector3.down;
                at[i] = new Vector4(lamp.At.x, lamp.At.y, lamp.At.z, lamp.Size);
                aim[i] = new Vector4(d.x, d.y, d.z, lamp.End);
                color[i] = new Vector4(lamp.Color.r * lamp.Strength, lamp.Color.g * lamp.Strength, lamp.Color.b * lamp.Strength, lamp.Full);
            }

            shader.SetInt("_Lamps", lamps);
            shader.SetVectorArray("_LampPos", at);
            shader.SetVectorArray("_LampDir", aim);
            shader.SetVectorArray("_LampColor", color);

            var plantAt = new Vector4[MaxPlants];
            var plantSize = new Vector4[MaxPlants];
            var plantTone = new Vector4[MaxPlants];
            var plants = Mathf.Min(shot.Plants.Count, MaxPlants);
            for (var i = 0; i < plants; i++)
            {
                var plant = shot.Plants[i];
                plantAt[i] = new Vector4(plant.At.x, plant.At.y, plant.At.z, (float)plant.Kind);
                plantSize[i] = new Vector4(plant.Height, plant.Radius, plant.Seed, plant.Petals);
                plantTone[i] = new Vector4(plant.Tone.r, plant.Tone.g, plant.Tone.b, plant.Second);
            }

            var thingAt = new Vector4[MaxThings];
            var thingSize = new Vector4[MaxThings];
            var things = Mathf.Min(shot.Things.Count, MaxThings);
            for (var i = 0; i < things; i++)
            {
                var thing = shot.Things[i];
                thingAt[i] = thing.At;
                thingSize[i] = new Vector4(thing.Size.x, thing.Size.y, thing.Size.z, (float)thing.Kind);
            }

            shader.SetInt("_Things", things);
            shader.SetVectorArray("_ThingAt", thingAt);
            shader.SetVectorArray("_ThingSize", thingSize);

            shader.SetInt("_Plants", plants);
            shader.SetVectorArray("_PlantAt", plantAt);
            shader.SetVectorArray("_PlantSize", plantSize);
            shader.SetVectorArray("_PlantTone", plantTone);
            shader.SetVector("_PetalA", shot.PetalA);
            shader.SetVector("_PetalB", shot.PetalB);
        }

        /// <summary>From light to a painting: glow round the lamps, film tones, the brush, then down to the picture's size.</summary>
        static Texture2D Develop(ComputeShader shader, Shot shot, RenderTexture sum, Func<RenderTexture> make, int w, int h)
        {
            var groupsX = (w + 7) / 8;
            var groupsY = (h + 7) / 8;
            shader.SetInts("_Size", w, h, 0, 0);
            var blurX = shader.FindKernel("BlurX");
            var blurY = shader.FindKernel("BlurY");
            var glows = new RenderTexture[3];
            for (var i = 0; i < 3; i++)
            {
                var sigma = w / 1280f * (i == 0 ? 3.5f : i == 1 ? 13f : 42f);
                shader.SetFloat("_Sigma", sigma);
                shader.SetInt("_Radius", Mathf.CeilToInt(sigma * 2.6f));
                var half = make();
                shader.SetTexture(blurX, "_Source", sum);
                shader.SetTexture(blurX, "_Sum", half);
                shader.Dispatch(blurX, groupsX, groupsY, 1);
                glows[i] = make();
                shader.SetTexture(blurY, "_Source", half);
                shader.SetTexture(blurY, "_Sum", glows[i]);
                shader.Dispatch(blurY, groupsX, groupsY, 1);
                Wait(glows[i]);
            }

            var graded = make();
            var grade = shader.FindKernel("Grade");
            shader.SetFloat("_Exposure", shot.Exposure);
            shader.SetInt("_Samples", shot.Samples);
            shader.SetInt("_Cutout", shot.Cutout ? 1 : 0);
            shader.SetVector("_GradeA", new Vector4(shot.Saturation, shot.Contrast, shot.Bloom, shot.Warmth));
            shader.SetTexture(grade, "_Source", sum);
            shader.SetTexture(grade, "_Glow0", glows[0]);
            shader.SetTexture(grade, "_Glow1", glows[1]);
            shader.SetTexture(grade, "_Glow2", glows[2]);
            shader.SetTexture(grade, "_Sum", graded);
            shader.Dispatch(grade, groupsX, groupsY, 1);

            var painted = make();
            var paint = shader.FindKernel("Paint");
            shader.SetFloat("_Brush", shot.Brush);
            shader.SetInt("_Radius", shot.BrushRadius);
            shader.SetTexture(paint, "_Source", graded);
            shader.SetTexture(paint, "_Sum", painted);
            shader.Dispatch(paint, groupsX, groupsY, 1);

            var before = RenderTexture.active;
            RenderTexture.active = painted;
            var big = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            big.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = before;
            try
            {
                return Down(big.GetPixels(), w, h, shot.Scale);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(big);
            }
        }

        /// <summary>Averages every <paramref name="scale"/> × <paramref name="scale"/> pixels into one.</summary>
        static Texture2D Down(Color[] from, int w, int h, int scale)
        {
            var width = w / scale;
            var height = h / scale;
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var sum = Vector4.zero;
                    for (var j = 0; j < scale; j++)
                    {
                        for (var i = 0; i < scale; i++)
                            sum += (Vector4)from[(y * scale + j) * w + x * scale + i];
                    }

                    pixels[y * width + x] = sum / (scale * scale);
                }
            }

            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false, false) { name = "EveningPicture" };
            picture.SetPixels(pixels);
            picture.Apply(false);
            return picture;
        }
    }
}
