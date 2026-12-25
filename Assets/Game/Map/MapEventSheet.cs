using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The pictures of the road events for the world map: small painted scenes in the line of the city and Shop
    /// pictures (an excavator and its cones, two cars that met, firs in the snow, a flock on the road…; the owner's
    /// Gemini pictures, texts in <c>docs/design/aksam-seferi/gemini-prompt.md</c>) on one sheet; the game cuts a sprite
    /// from it the first time a type is shown. A sprite's pivot is the point of the road the scene stands on, its
    /// height is one unit.
    /// </summary>
    public static class MapEventSheet
    {
        public const string Resource = "MapRoad/MapEvents";
        public const int Cell = 128;
        public const int Columns = 5;
        public const int Rows = 2;
        public const int Width = Cell * Columns;
        public const int Height = Cell * Rows;

        static readonly Sprite[] Sprites = new Sprite[Columns * Rows];
        static Texture2D _sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            _sheet = null;
            System.Array.Clear(Sprites, 0, Sprites.Length);
        }

        /// <summary>A type's cell, left to right and bottom to top; −1 for a type without a picture.</summary>
        public static int IndexOf(MapRoadEventType type)
        {
            var index = (int)type - 1;
            return index >= 0 && index < Columns * Rows ? index : -1;
        }

        public static RectInt CellRect(int index)
        {
            return new RectInt(index % Columns * Cell, index / Columns * Cell, Cell, Cell);
        }

        /// <summary>
        /// Where the road runs under each scene, as shares of its cell: under the wheels, the feet of the barrier and the
        /// lamp post, the snow patch, and below the cloud. Measured on the painted sheet; a new sheet needs new numbers.
        /// </summary>
        static readonly Vector2[] Road =
        {
            new Vector2(0.480f, 0.240f),
            new Vector2(0.510f, 0.420f),
            new Vector2(0.500f, 0.200f),
            new Vector2(0.500f, 0.250f),
            new Vector2(0.500f, 0.090f),
            new Vector2(0.470f, 0.340f),
            new Vector2(0.470f, 0.260f),
            new Vector2(0.490f, 0.300f),
            new Vector2(0.500f, 0.420f),
            new Vector2(0.460f, 0.260f)
        };

        public static Vector2 RoadAt(int index) => Road[index];

        /// <summary>
        /// How large a type's picture is drawn against the others: every scene fills its cell's longer side, so the row
        /// of three cars would be the smallest thing on the map, and the no-entry sign too small to read.
        /// </summary>
        public static float ScaleOf(MapRoadEventType type)
        {
            return type == MapRoadEventType.Traffic ? 1.25f : type == MapRoadEventType.PassClosure ? 1.12f : 1f;
        }

        /// <summary>The picture of <paramref name="type"/>, or null when there is none (the caller then draws an icon).</summary>
        public static Sprite Get(MapRoadEventType type)
        {
            var index = IndexOf(type);
            if (index < 0)
                return null;
            if (Sprites[index] != null)
                return Sprites[index];
            if (_sheet == null)
                _sheet = Resources.Load<Texture2D>(Resource);
            if (_sheet == null)
                return null;
            var cell = CellRect(index);
            var sprite = Sprite.Create(_sheet, new Rect(cell.x, cell.y, cell.width, cell.height), Road[index], Cell, 0, SpriteMeshType.FullRect);
            sprite.name = "MapEvent" + type;
            sprite.hideFlags = HideFlags.DontSave;
            Sprites[index] = sprite;
            return sprite;
        }
    }
}
