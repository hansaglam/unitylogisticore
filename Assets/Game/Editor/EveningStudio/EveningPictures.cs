using System.IO;
using LogistiCore.Map;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// What the evening studio draws (<see cref="EveningStudio"/>): the Black Sea pack's picture and our truck on its own,
    /// the reference for a painted version. Menu: <c>LogistiCore → Store</c>.
    /// </summary>
    public static class EveningPictures
    {
        /// <summary>The pack pictures' size (<see cref="MapPackPictures"/>).</summary>
        const int Width = 1280;
        const int Height = 800;

        const string AegeanPath = StorePictureStudio.Folder + MapPackPictures.Aegean + ".jpg";
        const string AnatoliaPath = StorePictureStudio.Folder + MapPackPictures.Anatolia + ".jpg";
        const string BlackSeaPath = StorePictureStudio.Folder + MapPackPictures.BlackSea + ".jpg";

        [MenuItem("LogistiCore/Store/Draw Black Sea Picture (Evening)")]
        static void DrawBlackSea()
        {
            Save(BlackSea(2, 48), BlackSeaPath, 90);
            AssetDatabase.ImportAsset(BlackSeaPath, ImportAssetOptions.ForceSynchronousImport);
        }

        [MenuItem("LogistiCore/Store/Draw Aegean Picture (Evening)")]
        static void DrawAegean()
        {
            Save(Aegean(2, 48), AegeanPath, 90);
            AssetDatabase.ImportAsset(AegeanPath, ImportAssetOptions.ForceSynchronousImport);
        }

        [MenuItem("LogistiCore/Store/Draw Anatolia Picture (Evening)")]
        static void DrawAnatolia()
        {
            Save(Anatolia(2, 48), AnatoliaPath, 90);
            AssetDatabase.ImportAsset(AnatoliaPath, ImportAssetOptions.ForceSynchronousImport);
        }

        /// <summary>
        /// The coast road at dusk: our truck comes towards us on the sea side with its lamps lit, tea terraces and a timber
        /// house above the bend, mist in the valleys, mountains fading out over the sea.
        /// </summary>
        public static EveningStudio.Shot BlackSea(int scale, int samples)
        {
            var shot = new EveningStudio.Shot
            {
                Scene = EveningStudio.Scene.Land,
                Width = Width,
                Height = Height,
                Scale = scale,
                Samples = samples,
                Eye = new Vector3(0f, 4.6f, 0f),
                Ahead = Quaternion.Euler(4.6f, 0f, 0f) * Vector3.forward,
                View = 34f,
                Aperture = 0.02f,
                Focus = 21f,
                KeyDir = new Vector3(-0.90f, 0.20f, 0.12f),
                KeySoftness = 0.14f,
                KeyColor = new Vector3(1.45f, 0.60f, 0.36f),
                GlowDir = new Vector3(-0.36f, 0f, 0.93f),
                Ambient = Vector3.one * 1.3f,
                RoadHeading = 28f * Mathf.Deg2Rad,
                RoadStraight = 21f,
                RoadRadius = 36f,
                RoadSweep = 54f * Mathf.Deg2Rad,
                Exposure = 2.1f,
                Saturation = 1.14f,
                Contrast = 0.42f
            };

            // The truck drives on the right: for us its lane is the sea side's.
            var along = EveningStudio.Heading(shot.RoadHeading);
            var across = new Vector2(along.y, -along.x);
            var front = new Vector2(-4.0f, 20.6f);
            shot.RoadStart = front + across * 1.85f;
            shot.Truck = new Vector4(front.x, 0f, front.y, shot.RoadHeading + Mathf.PI);
            for (var side = -1; side <= 1; side += 2)
            {
                var from = EveningStudio.FromLocal(shot.Truck, new Vector3(side * 0.985f, 0.84f, 0.16f));
                var aim = EveningStudio.FromLocal(shot.Truck, new Vector3(side * 0.985f + side * 0.35f, 0.18f, 9f)) - from;
                shot.Lamps.Add(new EveningStudio.Lamp { At = from, Aim = aim, Color = new Color(1f, 0.82f, 0.55f), Strength = 1100f, Full = 0.985f, End = 0.35f, Size = 0.07f });
            }

            shot.House = new Vector4(17.5f, 6.4f, 64f, 34f * Mathf.Deg2Rad);
            shot.HouseB = new Vector4(40f, 14.5f, 98f, 20f * Mathf.Deg2Rad);
            Windows(shot, shot.House, 26f);
            Windows(shot, shot.HouseB, 26f);

            foreach (var along_ in new[] { 25f, 47f, 70f })
            {
                var at = RoadPoint(shot, along_, 5.35f, out var heading);
                var arm = heading - Mathf.PI * 0.5f;
                shot.Posts.Add(new Vector4(at.x, -0.05f, at.y, arm));
                var lamp = EveningStudio.FromLocal(new Vector4(at.x, 0f, at.y, arm), new Vector3(0f, 6.98f, 1.97f));
                shot.Lamps.Add(new EveningStudio.Lamp { At = lamp, Aim = Vector3.down, Color = new Color(1f, 0.56f, 0.22f), Strength = 420f, Full = 0.72f, End = 0.12f, Size = 0.12f });
            }

            // The next street lamp, out of the picture on the right, lights the truck's near side.
            shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(10.5f, 7.5f, 15f), Aim = new Vector3(-0.66f, -0.36f, 0.66f), Color = new Color(1f, 0.60f, 0.30f), Strength = 460f, Full = 0.94f, End = 0.80f, Size = 0.35f });

            var spruce = new Color(0.026f, 0.052f, 0.030f);
            var leaf = new Color(0.050f, 0.092f, 0.026f);
            Tree(shot, EveningStudio.PlantKind.Spruce, 30.5f, 5.4f, 63f, 12.5f, 3.2f, 1f, spruce);
            Tree(shot, EveningStudio.PlantKind.Spruce, 26.6f, 6.6f, 72f, 10.5f, 2.8f, 4f, spruce);
            Tree(shot, EveningStudio.PlantKind.Spruce, 9.6f, 7.0f, 84f, 10.5f, 2.8f, 9f, spruce);
            Tree(shot, EveningStudio.PlantKind.Spruce, 27.5f, 7.6f, 78f, 12f, 3.0f, 12f, spruce);
            Tree(shot, EveningStudio.PlantKind.Broadleaf, 10.4f, 5.0f, 66f, 5.0f, 2.3f, 6f, leaf);
            Tree(shot, EveningStudio.PlantKind.Spruce, 15.6f, -0.2f, 25f, 7.6f, 2.0f, 15f, spruce);
            return shot;
        }

        /// <summary>
        /// The Aegean coast at dusk: a stone windmill and whitewashed houses with blue shutters on a dry slope, olives and
        /// bougainvillea by the road, a sail and islands on a calm sea.
        /// </summary>
        public static EveningStudio.Shot Aegean(int scale, int samples)
        {
            var shot = Coast(EveningStudio.Scene.Aegean, scale, samples);
            shot.RoadHeading = 23f * Mathf.Deg2Rad;
            shot.RoadStraight = 24f;
            shot.RoadRadius = 40f;
            shot.RoadSweep = 52f * Mathf.Deg2Rad;
            shot.GlowDir = new Vector3(-0.30f, 0f, 0.95f);
            Drive(shot, new Vector2(-3.5f, 19.4f), 1f);
            StreetLamps(shot, 26f, 50f, 74f);

            shot.House = new Vector4(20f, 4.4f, 70f, 22f * Mathf.Deg2Rad);
            shot.HouseB = new Vector4(22f, 36f, 0.30f, 0f);
            Build(shot, EveningStudio.ThingKind.Windmill, 9.8f, 63f, 20f, Vector3.one);
            // Small houses, no two turned the same way, stepping up the slope.
            Build(shot, EveningStudio.ThingKind.House, 17.2f, 67.5f, 30f, new Vector3(2.5f, 3.3f, 2.5f));
            Build(shot, EveningStudio.ThingKind.House, 23.6f, 68f, 14f, new Vector3(2.7f, 3.3f, 2.4f));
            Build(shot, EveningStudio.ThingKind.House, 30.2f, 69.5f, 40f, new Vector3(2.6f, 5.9f, 2.5f));
            Build(shot, EveningStudio.ThingKind.House, 19.0f, 77f, 20f, new Vector3(2.6f, 5.9f, 2.4f));
            Build(shot, EveningStudio.ThingKind.House, 26.2f, 78f, 44f, new Vector3(2.7f, 3.4f, 2.6f));
            Build(shot, EveningStudio.ThingKind.House, 33.6f, 80f, 18f, new Vector3(2.8f, 3.4f, 2.5f));
            Build(shot, EveningStudio.ThingKind.House, 22.6f, 86f, 34f, new Vector3(2.6f, 3.4f, 2.5f));
            Build(shot, EveningStudio.ThingKind.House, 30.4f, 88f, 24f, new Vector3(2.7f, 5.9f, 2.5f));
            Build(shot, EveningStudio.ThingKind.House, 38.6f, 90f, 40f, new Vector3(2.7f, 3.4f, 2.5f));
            Build(shot, EveningStudio.ThingKind.House, 27.4f, 100f, 28f, new Vector3(2.6f, 3.4f, 2.5f));
            Place(shot, EveningStudio.ThingKind.Boat, new Vector4(-43f, -5.6f, 112f, 50f * Mathf.Deg2Rad), Vector3.one);

            // Lanterns in the lanes warm the white walls.
            Lantern(shot, 13.6f, 62.0f, 3.0f, 30f);
            Lantern(shot, 20.4f, 64.5f, 3.0f, 26f);
            Lantern(shot, 27.0f, 66.0f, 3.0f, 26f);
            Lantern(shot, 22.6f, 74.0f, 3.2f, 26f);
            Lantern(shot, 27.0f, 85.0f, 3.2f, 30f);

            var olive = new Color(0.125f, 0.150f, 0.085f);
            var pine = new Color(0.050f, 0.085f, 0.030f);
            Tree(shot, EveningStudio.PlantKind.Broadleaf, 11.6f, -0.1f, 26.5f, 5.0f, 2.0f, 6f, olive);
            Tree(shot, EveningStudio.PlantKind.Broadleaf, 13.4f, Slope(shot, 13.4f, 58f) - 0.4f, 58f, 4.2f, 1.9f, 3f, olive);
            Tree(shot, EveningStudio.PlantKind.Broadleaf, 25.6f, Slope(shot, 25.6f, 58.5f) - 0.4f, 58.5f, 4.0f, 1.9f, 11f, olive);
            Tree(shot, EveningStudio.PlantKind.Broadleaf, 5.2f, Slope(shot, 5.2f, 70f) - 0.4f, 70f, 4.4f, 2.0f, 8f, olive);
            Tree(shot, EveningStudio.PlantKind.Poplar, 14.2f, Slope(shot, 14.2f, 76f) - 0.3f, 76f, 8.0f, 0.9f, 5f, pine);
            Tree(shot, EveningStudio.PlantKind.Poplar, 29.2f, Slope(shot, 29.2f, 81f) - 0.3f, 81f, 8.5f, 0.95f, 9f, pine);
            shot.PetalA = new Color(0.46f, 0.045f, 0.17f);
            shot.PetalB = new Color(0.60f, 0.12f, 0.28f);
            Bloom(shot, 9.6f, 0.1f, 21.5f, 1.4f, 1.15f, 4f, 0.62f);
            Bloom(shot, 20.4f, Slope(shot, 20.4f, 65.6f) - 0.2f, 65.6f, 1.7f, 1.2f, 7f, 0.7f);
            Bloom(shot, 27.0f, Slope(shot, 27.0f, 67.2f) - 0.2f, 67.2f, 1.8f, 1.2f, 13f, 0.7f);
            return shot;
        }

        /// <summary>
        /// The steppe at dusk, seen from the other side of the road: fairy chimneys with lit rooms, balloons glowing over them,
        /// Erciyes with the last light on its snow, wheat along the verge.
        /// </summary>
        public static EveningStudio.Shot Anatolia(int scale, int samples)
        {
            var shot = Coast(EveningStudio.Scene.Anatolia, scale, samples);
            shot.Mirror = true;
            shot.RoadHeading = 31f * Mathf.Deg2Rad;
            shot.RoadStraight = 20f;
            shot.RoadRadius = 46f;
            shot.RoadSweep = 30f * Mathf.Deg2Rad;
            shot.GlowDir = new Vector3(-0.30f, 0f, 0.95f);
            Drive(shot, new Vector2(-2.4f, 20.2f), -1f);
            StreetLamps(shot, 30f);

            // The chimneys' slope; HouseB.w: where Erciyes stands (radians right of straight ahead, before the mirror).
            shot.House = new Vector4(-15f, 0.8f, 72f, -10f * Mathf.Deg2Rad);
            shot.HouseB = new Vector4(24f, 40f, 0.06f, 0.045f);
            Chimney(shot, -8.6f, 60f, 2.1f, 6.6f, 1f);
            Chimney(shot, -12.8f, 63f, 2.8f, 9.6f, 2f);
            Chimney(shot, -18.2f, 60f, 2.4f, 7.4f, 3f);
            Chimney(shot, -23.4f, 65f, 3.0f, 10.4f, 4f);
            Chimney(shot, -9.6f, 77f, 3.0f, 8.0f, 5f);
            Chimney(shot, -19.6f, 78f, 3.6f, 11.4f, 6f);
            Chimney(shot, -30.5f, 74f, 3.0f, 8.6f, 7f);
            Chimney(shot, -5.0f, 74f, 1.7f, 4.8f, 8f);
            Chimney(shot, -15.4f, 57f, 1.5f, 3.8f, 12f);
            Chimney(shot, 22.0f, 98f, 3.0f, 8.0f, 9f);
            Chimney(shot, 27.5f, 102f, 3.4f, 10.2f, 10f);
            Chimney(shot, 17.6f, 105f, 2.4f, 6.0f, 11f);

            Place(shot, EveningStudio.ThingKind.Balloon, new Vector4(-19.6f, 22.6f, 112f, 0.3f), new Vector3(4.9f, 0f, 0f));
            Place(shot, EveningStudio.ThingKind.Balloon, new Vector4(-6.5f, 25.5f, 172f, 0.9f), new Vector3(4.9f, 0f, 1f));
            Place(shot, EveningStudio.ThingKind.Balloon, new Vector4(-73f, 32f, 178f, 0.1f), new Vector3(4.9f, 0f, 2f));
            Place(shot, EveningStudio.ThingKind.Balloon, new Vector4(23f, 23f, 235f, 0.5f), new Vector3(5.2f, 0f, 2f));

            Lantern(shot, -10.8f, 57.5f, 1.4f, 34f);
            Lantern(shot, -15.8f, 60.5f, 1.4f, 34f);
            Lantern(shot, -21.0f, 59.5f, 1.4f, 34f);
            Lantern(shot, -14.6f, 72.0f, 1.6f, 60f);

            var leaf = new Color(0.070f, 0.105f, 0.036f);
            Tree(shot, EveningStudio.PlantKind.Poplar, 30f, 0.6f, 74f, 12.5f, 1.5f, 2f, leaf);
            Tree(shot, EveningStudio.PlantKind.Poplar, 33.4f, 0.6f, 76f, 14f, 1.6f, 5f, leaf);
            Tree(shot, EveningStudio.PlantKind.Poplar, 36.8f, 0.6f, 75f, 12f, 1.5f, 8f, leaf);
            Tree(shot, EveningStudio.PlantKind.Broadleaf, 15.4f, 0.2f, 58f, 4.6f, 2.2f, 4f, leaf);
            return shot;
        }

        /// <summary>The same road without what the pack is known by: wheat, poplars and Erciyes (the Fleet screen's road).</summary>
        internal static EveningStudio.Shot Steppe(int scale, int samples)
        {
            var shot = Anatolia(scale, samples);
            shot.Things.Clear();
            shot.Lamps.RemoveAll(lamp => lamp.Size == LanternSize);
            return shot;
        }

        /// <summary>What all three roads share: the eye, the lens and the evening's light.</summary>
        static EveningStudio.Shot Coast(EveningStudio.Scene scene, int scale, int samples)
        {
            return new EveningStudio.Shot
            {
                Scene = scene,
                Width = Width,
                Height = Height,
                Scale = scale,
                Samples = samples,
                Eye = new Vector3(0f, 4.6f, 0f),
                Ahead = Quaternion.Euler(4.6f, 0f, 0f) * Vector3.forward,
                View = 34f,
                Aperture = 0.02f,
                Focus = 21f,
                KeyDir = new Vector3(-0.90f, 0.20f, 0.12f),
                KeySoftness = 0.14f,
                KeyColor = new Vector3(1.45f, 0.60f, 0.36f),
                Ambient = Vector3.one * 1.3f,
                Exposure = 2.1f,
                Saturation = 1.14f,
                Contrast = 0.42f
            };
        }

        /// <summary>Puts our truck on its lane (<paramref name="side"/> −1 for a mirrored picture) with its headlamps lit.</summary>
        static void Drive(EveningStudio.Shot shot, Vector2 front, float side)
        {
            var along = EveningStudio.Heading(shot.RoadHeading);
            shot.RoadStart = front + new Vector2(along.y, -along.x) * (1.85f * side);
            shot.Truck = new Vector4(front.x, 0f, front.y, shot.RoadHeading + Mathf.PI);
            for (var lamp = -1; lamp <= 1; lamp += 2)
            {
                var from = EveningStudio.FromLocal(shot.Truck, new Vector3(lamp * 0.985f, 0.84f, 0.16f));
                var aim = EveningStudio.FromLocal(shot.Truck, new Vector3(lamp * 1.335f, 0.18f, 9f)) - from;
                shot.Lamps.Add(new EveningStudio.Lamp { At = from, Aim = aim, Color = new Color(1f, 0.82f, 0.55f), Strength = 1100f, Full = 0.985f, End = 0.35f, Size = 0.07f });
            }

            // The next street lamp, out of the picture, lights the truck's near side.
            shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(10.5f, 7.5f, 15f), Aim = new Vector3(-0.66f, -0.36f, 0.66f), Color = new Color(1f, 0.60f, 0.30f), Strength = 460f, Full = 0.94f, End = 0.80f, Size = 0.35f });
        }

        internal static void StreetLamps(EveningStudio.Shot shot, params float[] along)
        {
            foreach (var s in along)
            {
                var at = RoadPoint(shot, s, 5.35f, out var heading);
                var arm = heading - Mathf.PI * 0.5f;
                shot.Posts.Add(new Vector4(at.x, -0.05f, at.y, arm));
                var lamp = EveningStudio.FromLocal(new Vector4(at.x, 0f, at.y, arm), new Vector3(0f, 6.98f, 1.97f));
                shot.Lamps.Add(new EveningStudio.Lamp { At = lamp, Aim = Vector3.down, Color = new Color(1f, 0.56f, 0.22f), Strength = 420f, Full = 0.72f, End = 0.12f, Size = 0.12f });
            }
        }

        /// <summary>The village's or the chimneys' slope, as the shader lays it (<c>Bare</c>).</summary>
        static float Slope(EveningStudio.Shot shot, float x, float z)
        {
            return shot.House.y + shot.HouseB.z * Vector2.Dot(new Vector2(x - shot.House.x, z - shot.House.z), EveningStudio.Heading(shot.House.w));
        }

        static void Build(EveningStudio.Shot shot, EveningStudio.ThingKind kind, float x, float z, float turn, Vector3 size)
        {
            Place(shot, kind, new Vector4(x, Slope(shot, x, z), z, turn * Mathf.Deg2Rad), size);
        }

        static void Chimney(EveningStudio.Shot shot, float x, float z, float radius, float height, float seed)
        {
            var near = new Vector2(x - shot.House.x, z - shot.House.z).magnitude < shot.HouseB.x;
            Place(shot, EveningStudio.ThingKind.Chimney, new Vector4(x, near ? Slope(shot, x, z) - 0.3f : 0f, z, 0f), new Vector3(radius, height, seed));
        }

        static void Place(EveningStudio.Shot shot, EveningStudio.ThingKind kind, Vector4 at, Vector3 size)
        {
            shot.Things.Add(new EveningStudio.Thing { Kind = kind, At = at, Size = size });
        }

        const float LanternSize = 0.3f;

        static void Lantern(EveningStudio.Shot shot, float x, float z, float up, float strength)
        {
            shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(x, Slope(shot, x, z) + up, z), Aim = Vector3.down, Color = new Color(1f, 0.55f, 0.22f), Strength = strength, Full = 0f, End = -1f, Size = LanternSize });
        }

        static void Bloom(EveningStudio.Shot shot, float x, float y, float z, float height, float radius, float seed, float petals)
        {
            shot.Plants.Add(new EveningStudio.Plant { Kind = EveningStudio.PlantKind.Shrub, At = new Vector3(x, y, z), Height = height, Radius = radius, Seed = seed, Tone = new Color(0.045f, 0.075f, 0.026f), Petals = petals, Second = 0.35f });
        }

        /// <summary>Our truck on its own in the evening: the reference a painter keeps the truck by.</summary>
        public static EveningStudio.Shot Truck(int width, int height, int scale, int samples, float yaw, float view, Vector3 look, float distance, float height_)
        {
            var shot = new EveningStudio.Shot
            {
                Scene = EveningStudio.Scene.Stand,
                Width = width,
                Height = height,
                Scale = scale,
                Samples = samples,
                View = view,
                KeyDir = new Vector3(-0.80f, 0.42f, -0.45f),
                KeySoftness = 0.25f,
                KeyColor = new Vector3(1.9f, 1.05f, 0.70f),
                GlowDir = new Vector3(-0.55f, 0f, 0.83f),
                Ambient = Vector3.one * 1.25f,
                Exposure = 2.1f,
                Truck = new Vector4(0f, 0f, 0f, Mathf.PI)
            };
            var from = Quaternion.Euler(0f, yaw, 0f) * Vector3.back * distance;
            shot.Eye = look + from + Vector3.up * (height_ - look.y);
            shot.Ahead = look - shot.Eye;
            shot.Focus = distance;
            for (var side = -1; side <= 1; side += 2)
            {
                var at = EveningStudio.FromLocal(shot.Truck, new Vector3(side * 0.985f, 0.84f, 0.16f));
                var aim = EveningStudio.FromLocal(shot.Truck, new Vector3(side * 1.3f, 0.18f, 9f)) - at;
                shot.Lamps.Add(new EveningStudio.Lamp { At = at, Aim = aim, Color = new Color(1f, 0.82f, 0.55f), Strength = 60f, Full = 0.975f, End = 0.80f, Size = 0.07f });
            }

            return shot;
        }

        static void Windows(EveningStudio.Shot shot, Vector4 house, float strength)
        {
            var aim = EveningStudio.FromLocal(house, new Vector3(0f, 0f, -1f)) - EveningStudio.FromLocal(house, Vector3.zero);
            for (var side = -1; side <= 1; side += 2)
            {
                shot.Lamps.Add(new EveningStudio.Lamp
                {
                    At = EveningStudio.FromLocal(house, new Vector3(side * 2.1f - 0.5f, 3.5f, -4.1f)), Aim = aim + Vector3.down * 0.25f,
                    Color = new Color(1f, 0.53f, 0.19f), Strength = strength, Full = 0.55f, End = -0.05f, Size = 0.4f
                });
            }
        }

        static void Tree(EveningStudio.Shot shot, EveningStudio.PlantKind kind, float x, float y, float z, float height, float radius, float seed, Color tone)
        {
            shot.Plants.Add(new EveningStudio.Plant { Kind = kind, At = new Vector3(x, y, z), Height = height, Radius = radius, Seed = seed, Tone = tone });
        }

        /// <summary>A point beside the road: metres along its middle line, metres across (right of the way it runs).</summary>
        static Vector2 RoadPoint(EveningStudio.Shot shot, float s, float l, out float heading)
        {
            var along = EveningStudio.Heading(shot.RoadHeading);
            var across = new Vector2(along.y, -along.x);
            heading = shot.RoadHeading;
            if (s <= shot.RoadStraight)
                return shot.RoadStart + along * s + across * l;
            var center = shot.RoadStart + along * shot.RoadStraight + across * shot.RoadRadius;
            var turned = Mathf.Min((s - shot.RoadStraight) / shot.RoadRadius, shot.RoadSweep);
            heading += turned;
            var way = EveningStudio.Heading(heading);
            var side = new Vector2(way.y, -way.x);
            var rest = s - shot.RoadStraight - turned * shot.RoadRadius;
            return center - side * (shot.RoadRadius - l) + way * rest;
        }

        public static void Save(EveningStudio.Shot shot, string path, int quality)
        {
            var picture = EveningStudio.Draw(shot);
            try
            {
                File.WriteAllBytes(path, path.EndsWith(".png", System.StringComparison.Ordinal) ? picture.EncodeToPNG() : picture.EncodeToJPG(quality));
            }
            finally
            {
                Object.DestroyImmediate(picture);
            }
        }
    }
}
