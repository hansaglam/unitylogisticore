using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The pictures of our truck for the world map: seen from above in every heading, the cab and the trailer apart, so
    /// the trailer can follow the cab round a bend. Drawn once in the editor's evening studio (<c>EveningTokens</c>) into
    /// one sheet; the game cuts a sprite from it the first time a heading is needed. Every sprite's pivot is the point on
    /// the road under the coupling, and its units are metres.
    /// </summary>
    public static class MapTruckSheet
    {
        public const string Resource = "MapRoad/MapTruck";

        /// <summary>Headings drawn round the circle (7.5° apart).</summary>
        public const int Headings = 48;

        /// <summary>How steeply the truck is looked at, degrees above the horizon.</summary>
        public const float Pitch = 52f;

        public const float PixelsPerMetre = 9f;
        public const int CabCell = 64;
        public const int TrailerCell = 96;
        public const int Width = 1152;
        public const int Height = 960;

        /// <summary>Where cab and trailer turn against each other: metres ahead of the bumper (so behind it, negative).</summary>
        public const float Coupling = -3.6f;

        /// <summary>Metres from the bumper to the trailer's back.</summary>
        public const float Length = 11.2f;

        /// <summary>From the coupling: ahead to the front axle, and back to the trailer's wheels.</summary>
        public const float CabReach = 2.2f;
        public const float TrailerReach = 5.4f;

        /// <summary>The middle of each part in the truck's own space, metres (up, ahead of the bumper).</summary>
        public static readonly Vector2 CabMiddle = new Vector2(2.2f, -1.45f);
        public static readonly Vector2 TrailerMiddle = new Vector2(2.3f, -7.05f);

        static readonly Sprite[] Cabs = new Sprite[Headings];
        static readonly Sprite[] Trailers = new Sprite[Headings * 2];
        static Texture2D _sheet;
        static Sprite _beam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            _sheet = null;
            _beam = null;
            System.Array.Clear(Cabs, 0, Cabs.Length);
            System.Array.Clear(Trailers, 0, Trailers.Length);
        }

        public static bool Ready => Sheet() != null;

        static Texture2D Sheet()
        {
            if (_sheet == null)
                _sheet = Resources.Load<Texture2D>(Resource);
            return _sheet;
        }

        /// <summary>
        /// The drawn heading whose truck lies along <paramref name="screen"/>, a direction on the map. The pictures are
        /// looked at from an angle, which flattens them north to south; this takes that back out, so the truck's side
        /// runs along the road and not beside it.
        /// </summary>
        public static int Heading(Vector2 screen)
        {
            var heading = Mathf.RoundToInt(Steps(screen)) % Headings;
            return heading < 0 ? heading + Headings : heading;
        }

        /// <summary>The heading that lies along <paramref name="screen"/>, in steps of the drawings and fractions of them.</summary>
        static float Steps(Vector2 screen)
        {
            return screen.sqrMagnitude < 1e-12f
                ? Headings / 4
                : Mathf.Atan2(screen.x, screen.y / Mathf.Sin(Pitch * Mathf.Deg2Rad)) / (2f * Mathf.PI) * Headings;
        }

        /// <summary>
        /// <see cref="Heading(Vector2)"/> for a truck that already shows <paramref name="shown"/>: it keeps that drawing until
        /// the next one is clearly nearer, so a truck on a road between two of them does not flick from one to the other.
        /// </summary>
        public static int Heading(Vector2 screen, int shown)
        {
            if (shown < 0)
                return Heading(screen);
            var off = Mathf.Repeat(Steps(screen) - shown + Headings * 0.5f, Headings) - Headings * 0.5f;
            return Mathf.Abs(off) < KeepSteps ? shown : Heading(screen);
        }

        /// <summary>How far off a drawing may be, in steps, before the nearest one takes its place (that is so from a half).</summary>
        public const float KeepSteps = 0.8f;

        /// <summary>Degrees a drawing still has to be turned, counter-clockwise, to lie exactly along <paramref name="screen"/>.</summary>
        public static float Rest(Vector2 screen, int heading)
        {
            var a = Radians(heading);
            return Vector2.SignedAngle(new Vector2(Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(Pitch * Mathf.Deg2Rad)), screen);
        }

        /// <summary>Radians clockwise from north of a drawn heading, on the ground.</summary>
        public static float Radians(int heading)
        {
            return heading * 2f * Mathf.PI / Headings;
        }

        public static RectInt CabRect(int heading)
        {
            return new RectInt(heading % 18 * CabCell, 768 + heading / 18 * CabCell, CabCell, CabCell);
        }

        public static RectInt TrailerRect(int heading, bool cold)
        {
            return new RectInt(heading % 12 * TrailerCell, (heading / 12 + (cold ? 4 : 0)) * TrailerCell, TrailerCell, TrailerCell);
        }

        /// <summary>The coupling's place in a part's cell, pixels from its middle.</summary>
        public static Vector2 PivotPixels(int heading, Vector2 middle)
        {
            var pitch = Pitch * Mathf.Deg2Rad;
            var a = Radians(heading);
            var back = Coupling - middle.y;
            return new Vector2(Mathf.Sin(a) * back, Mathf.Cos(a) * back * Mathf.Sin(pitch) - middle.x * Mathf.Cos(pitch)) * PixelsPerMetre;
        }

        public static Sprite Cab(int heading)
        {
            if (Cabs[heading] == null)
                Cabs[heading] = Cut(CabRect(heading), PivotPixels(heading, CabMiddle));
            return Cabs[heading];
        }

        public static Sprite Trailer(int heading, bool cold)
        {
            var i = heading + (cold ? Headings : 0);
            if (Trailers[i] == null)
                Trailers[i] = Cut(TrailerRect(heading, cold), PivotPixels(heading, TrailerMiddle));
            return Trailers[i];
        }

        /// <summary>The headlamps' light on the road ahead: pivot at the lamps, pointing up, metres.</summary>
        public static Sprite Beam()
        {
            if (_beam != null)
                return _beam;
            const int w = 48;
            const int h = 64;
            var pixels = new Color32[w * h];
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var along = (y + 0.5f) / h;
                    var across = Mathf.Abs((x + 0.5f) / w * 2f - 1f) / Mathf.Lerp(0.20f, 0.92f, along);
                    var a = Mathf.Clamp01(1f - across * across);
                    a = a * a * Mathf.Pow(1f - along, 1.35f) * Mathf.Clamp01(along * 14f);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * a));
                }
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "MapTruckBeam", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _beam = Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0f), h / 9f, 0, SpriteMeshType.FullRect);
            _beam.name = "MapTruckBeam";
            _beam.hideFlags = HideFlags.DontSave;
            return _beam;
        }

        static Sprite Cut(RectInt cell, Vector2 pivot)
        {
            var sheet = Sheet();
            if (sheet == null)
                return null;
            var sprite = Sprite.Create(
                sheet,
                new Rect(cell.x, cell.y, cell.width, cell.height),
                new Vector2(0.5f + pivot.x / cell.width, 0.5f + pivot.y / cell.height),
                PixelsPerMetre,
                0,
                SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
