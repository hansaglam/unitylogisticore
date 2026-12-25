using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The badges' pictures (25 Dec), in our own line: an enamel plate in a bronze, silver or gold rim with a small scene
    /// on it. Painted pictures in the line of the city pictures (prompts in
    /// <c>docs/design/aksam-seferi/gemini-prompt.md</c>).
    /// </summary>
    public static class AchievementPictures
    {
        public const string Sheet = "Company/Achievements";
        public const int Cell = 256;
        public const int Columns = 4;
        public const int Rows = 3;

        static readonly Sprite[] Sprites = new Sprite[Columns * Rows];
        static Texture2D _sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            _sheet = null;
            System.Array.Clear(Sprites, 0, Sprites.Length);
        }

        /// <summary>The picture of the badge at <paramref name="index"/> in the contract's order; null when there is none.</summary>
        public static Sprite Get(int index)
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
            sprite.name = "Badge" + index;
            sprite.hideFlags = HideFlags.DontSave;
            Sprites[index] = sprite;
            return sprite;
        }
    }
}
