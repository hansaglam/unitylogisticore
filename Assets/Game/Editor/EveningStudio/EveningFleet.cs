using LogistiCore.Map;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Editor only: draws the Fleet screen's scenes (<see cref="FleetPictures"/>) in the evening studio: our truck on the road, at a
    /// dock, parked and in for service, a trailer on its legs, and the cab as its driver sees it. The words stand on the
    /// pictures' left, so what matters is on their right.
    /// </summary>
    public static class EveningFleet
    {
        const float Front = 58f;

        /// <summary>The road: past wheat with Erciyes behind, driving to the right.</summary>
        public static EveningStudio.Shot Road(int width, int height, int scale, int samples)
        {
            var shot = EveningPictures.Steppe(scale, samples);
            shot.Width = width;
            shot.Height = height;
            shot.View = 23f;
            shot.Shift = new Vector2(0.150f, 0.010f);
            return shot;
        }

        /// <summary>The yard before the depot with one truck (or a part of it) in it.</summary>
        static EveningStudio.Shot Yard(int width, int height, int scale, int samples, int part, Vector2 at, float turn, Vector3 eye, float view, Vector2 shift)
        {
            var shot = EveningCompany.Yard(0, width, scale, samples);
            shot.Height = height;
            shot.Eye = eye;
            shot.Ahead = Vector3.forward;
            shot.View = view;
            shot.Shift = shift;
            // Without the board: it would be empty here.
            shot.House = new Vector4(shot.House.x, 0f, Front, part);
            shot.HouseB = new Vector4(1f, shot.HouseB.y, 900f, shot.HouseB.w);
            shot.Truck = new Vector4(at.x, 0f, at.y, Mathf.PI + turn);
            shot.Exposure = 2.5f;
            return shot;
        }

        static void Light(EveningStudio.Shot shot, Vector3 at, Vector3 to, float strength, float size = 0.4f)
        {
            shot.Lamps.Add(new EveningStudio.Lamp { At = at, Aim = to - at, Color = new Color(1f, 0.76f, 0.50f), Strength = strength, Full = 0.94f, End = 0.70f, Size = size });
        }

        /// <summary>Parked for the night, its lamps off.</summary>
        public static EveningStudio.Shot Parked(int width, int height, int scale, int samples)
        {
            var shot = Yard(width, height, scale, samples, 10, new Vector2(4.6f, 19f), 1.0f, new Vector3(0f, 2.3f, 0f), 26f, new Vector2(0.225f, -0.03f));
            Light(shot, new Vector3(-3f, 9f, 6f), new Vector3(6.5f, 1.6f, 19f), 420f);
            return shot;
        }

        /// <summary>Backed up to a lit dock, its lamps on.</summary>
        public static EveningStudio.Shot Loading(int width, int height, int scale, int samples)
        {
            var shot = Yard(width, height, scale, samples, 0, new Vector2(14.6f, Front - 14.95f), 0f, new Vector3(3.5f, 2.8f, 27f), 27f, new Vector2(0.36f, 0.02f));
            Light(shot, new Vector3(4f, 9f, 30f), new Vector3(14f, 1.6f, 46f), 520f);
            return shot;
        }

        /// <summary>In for service: the cab tipped over the engine, a lamp on it.</summary>
        public static EveningStudio.Shot Service(int width, int height, int scale, int samples)
        {
            var shot = Yard(width, height, scale, samples, 14, new Vector2(5.2f, 18.5f), 1.08f, new Vector3(0f, 2.6f, 0f), 27f, new Vector2(0.245f, 0.0f));
            Light(shot, new Vector3(-2f, 8f, 8f), new Vector3(7f, 1.4f, 20f), 520f);
            Light(shot, new Vector3(3.2f, 2.6f, 22.5f), new Vector3(7.6f, 1.5f, 19.8f), 90f, 0.12f);
            return shot;
        }

        /// <summary>A trailer on its own legs.</summary>
        public static EveningStudio.Shot Trailer(int width, int height, int scale, int samples)
        {
            var shot = Yard(width, height, scale, samples, 13, new Vector2(2.6f, 17.5f), 1.0f, new Vector3(0f, 2.3f, 0f), 25f, new Vector2(0.235f, -0.03f));
            Light(shot, new Vector3(-3f, 9f, 6f), new Vector3(7f, 1.8f, 20f), 420f);
            return shot;
        }

        /// <summary>The driver's own view: the wheel, the dials, the cap on the dash; over it the road (or the depot).</summary>
        static EveningStudio.Shot Seat(EveningStudio.Shot shot, EveningStudio.Scene scene, int width, int height)
        {
            shot.Scene = scene;
            shot.Mirror = false;
            shot.Width = width;
            shot.Height = height;
            shot.Eye = new Vector3(0f, 2.65f, 0f);
            shot.Ahead = Vector3.forward;
            shot.View = 60f;
            shot.Shift = new Vector2(-0.36f, -0.27f);
            shot.Exposure = 2.5f;
            shot.Aperture = 0f;
            shot.Focus = 1f;
            // The dials' and the screen's own light on the hands' places.
            Glow(shot, new Vector3(0f, -0.40f, 0.62f), 0.030f);
            Glow(shot, new Vector3(0.36f, -0.40f, 0.62f), 0.030f);
            // The small lamp in the roof.
            shot.Lamps.Add(new EveningStudio.Lamp { At = shot.Eye + new Vector3(0.45f, 0.52f, 0.02f), Aim = Vector3.down, Color = new Color(1f, 0.72f, 0.48f), Strength = 0.75f, Full = 0f, End = -1f, Size = 0.21f });
            return shot;
        }

        static void Glow(EveningStudio.Shot shot, Vector3 at, float strength)
        {
            shot.Lamps.Add(new EveningStudio.Lamp { At = shot.Eye + at, Aim = Vector3.back, Color = new Color(0.30f, 0.80f, 1f), Strength = strength, Full = 0f, End = -1f, Size = 0.21f });
        }

        public static EveningStudio.Shot SeatOnRoad(int width, int height, int scale, int samples)
        {
            var shot = EveningPictures.Steppe(scale, samples);
            shot.Posts.Clear();
            shot.Lamps.Clear();
            // On the right-hand lane; the driver sits left of the truck's middle.
            shot.RoadStart = new Vector2(-1.3f, 0f);
            shot.RoadHeading = 0f;
            shot.RoadStraight = 46f;
            shot.RoadRadius = 70f;
            shot.RoadSweep = 22f * Mathf.Deg2Rad;
            shot.Truck = new Vector4(0f, -400f, 0f, 0f);
            for (var side = -1; side <= 1; side += 2)
                shot.Lamps.Add(new EveningStudio.Lamp { At = new Vector3(0.55f + side, 0.84f, 2.0f), Aim = new Vector3(side * 0.04f, -0.07f, 1f), Color = new Color(1f, 0.82f, 0.55f), Strength = 1100f, Full = 0.985f, End = 0.35f, Size = 0.21f });
            EveningPictures.StreetLamps(shot, 34f, 62f);
            return Seat(shot, EveningStudio.Scene.CabinRoad, width, height);
        }

        public static EveningStudio.Shot SeatInYard(int width, int height, int scale, int samples)
        {
            var shot = EveningCompany.Yard(1, width, scale, samples);
            shot.House = new Vector4(shot.House.x - 6f, 0f, Front - 24f, 0f);
            shot.HouseB = new Vector4(1f, shot.HouseB.y, 900f, shot.HouseB.w);
            var away = new Vector3(-6f, 0f, -24f);
            for (var i = 0; i < shot.Lamps.Count; i++)
            {
                var lamp = shot.Lamps[i];
                lamp.At += away;
                shot.Lamps[i] = lamp;
            }

            shot.Truck = new Vector4(shot.Truck.x - 6f, 0f, shot.Truck.z - 24f, Mathf.PI);
            return Seat(shot, EveningStudio.Scene.CabinYard, width, height);
        }

        const string Folder = "Assets/Game/Map/Resources/" + FleetPictures.Folder;

        static EveningStudio.Shot Shot(string picture, int samples)
        {
            const int w = FleetPictures.Width;
            const int h = FleetPictures.Height;
            switch (picture)
            {
                case FleetPictures.Road:
                    return Road(w, h, 2, samples);
                case FleetPictures.Dock:
                    return Loading(w, h, 2, samples);
                case FleetPictures.Service:
                    return Service(w, h, 2, samples);
                case FleetPictures.Trailer:
                    return Trailer(w, h, 2, samples);
                case FleetPictures.SeatRoad:
                    return SeatOnRoad(w, h, 2, samples);
                case FleetPictures.SeatYard:
                    return SeatInYard(w, h, 2, samples);
                default:
                    return Parked(w, h, 2, samples);
            }
        }

        [MenuItem("LogistiCore/UI/Draw Fleet Pictures")]
        public static void DrawAll()
        {
            foreach (var picture in FleetPictures.All)
                Draw(picture, 72);
        }

        internal static void Draw(string picture, int samples)
        {
            System.IO.Directory.CreateDirectory(Folder);
            var path = Folder + picture + ".jpg";
            EveningPictures.Save(Shot(picture, samples), path, 90);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            // Drawn large in the detail and small in the list: with small copies, without holes.
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
    }
}
