using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The Company screen's pictures (25 Dec), in our own line: the player's own depot at dusk with as many trucks at its
    /// docks as the company owns, and what the four numbers under it stand for. Drawn once in the editor's evening studio
    /// (<c>EveningCompany</c>).
    /// </summary>
    public static class CompanyPictures
    {
        /// <summary>The depot with an empty yard, the whole picture.</summary>
        public const string EmptyYard = "Company/Yard";

        /// <summary>The part of it that changes, with one truck to four: two by two.</summary>
        public const string Trucks = "Company/YardTrucks";

        public const string Sheet = "Company/CompanyPictures";

        public const int Width = 1200;
        public const int Height = 672;

        /// <summary>The part from its foot that always shows (most of it); the rest is sky for a high scene.</summary>
        public const int Yard = 500;

        /// <summary>The docks in the picture: the most trucks it can show.</summary>
        public const int Docks = 4;

        public const int TrucksPartWidth = 704;
        public const int TrucksPartHeight = 256;

        /// <summary>Where the changing part lies in the whole picture, in its pixels from the lower left.</summary>
        public static RectInt TrucksPart => new RectInt(Width - TrucksPartWidth, 0, TrucksPartWidth, TrucksPartHeight);

        public static RectInt TrucksCell(int trucks)
        {
            var i = Mathf.Clamp(trucks, 1, Docks) - 1;
            return new RectInt(i % 2 * TrucksPartWidth, i / 2 * TrucksPartHeight, TrucksPartWidth, TrucksPartHeight);
        }

        /// <summary>The board for the company's name, as shares of the whole picture.</summary>
        public static readonly Rect Board = new Rect(0.4685f, 0.4018f, 0.2700f, 0.0766f);

        /// <summary>Where the first truck begins, as a share of the picture's width.</summary>
        public const float TrucksFrom = 0.428f;

        public const int Cell = 256;
        public const int Columns = 2;
        public const int Rows = 2;

        internal const int Score = 0;
        internal const int Week = 1;
        internal const int Driver = 2;
        internal const int Truck = 3;

        static readonly Sprite[] Sprites = new Sprite[Columns * Rows];
        static Texture2D _sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            _sheet = null;
            System.Array.Clear(Sprites, 0, Sprites.Length);
        }

        internal static Sprite Get(int index)
        {
            if (index < 0 || index >= Sprites.Length)
                return null;
            if (Sprites[index] != null)
                return Sprites[index];
            if (_sheet == null)
                _sheet = Resources.Load<Texture2D>(Sheet);
            if (_sheet == null)
                return null;
            var sprite = Sprite.Create(_sheet, new Rect(index % Columns * Cell, index / Columns * Cell, Cell, Cell), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = "Company" + index;
            sprite.hideFlags = HideFlags.DontSave;
            Sprites[index] = sprite;
            return sprite;
        }
    }
}
