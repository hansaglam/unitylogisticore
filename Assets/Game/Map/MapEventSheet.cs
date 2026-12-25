using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The pictures of the road events for the world map: small scenes from the same toy box as our truck (an excavator
    /// and its cones, two cars that met, firs in the snow, a flock on the road…). Drawn once in the editor's evening
    /// studio (<c>EveningTokens</c>) into one sheet; the game cuts a sprite from it the first time a type is shown. A
    /// sprite's pivot is the point of the road the scene stands on, its height is one unit.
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
        /// Where the road runs under each scene, as shares of its cell; printed by <c>EveningTokens.DrawEvents</c>, which
        /// fits every scene to its cell.
        /// </summary>
        static readonly Vector2[] Road =
        {
            new Vector2(0.566f, 0.476f),
            new Vector2(0.506f, 0.477f),
            new Vector2(0.481f, 0.387f),
            new Vector2(0.481f, 0.437f),
            new Vector2(0.500f, 0.197f),
            new Vector2(0.506f, 0.378f),
            new Vector2(0.492f, 0.274f),
            new Vector2(0.521f, 0.445f),
            new Vector2(0.565f, 0.455f),
            new Vector2(0.512f, 0.302f)
        };

        public static Vector2 RoadAt(int index) => Road[index];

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
