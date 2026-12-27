using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The pictures of the road moments: a car with its bonnet open, a flat wheel, the parcels, and the service van that
    /// comes when roadside help is called side by side on one sheet; the signpost, the tea, the loose load and the fuel
    /// pump on a second one (the owner's Gemini pictures, texts in <c>docs/design/aksam-seferi/gemini-prompt.md</c>).
    /// The wedding convoy keeps the picture it has on the map. The game cuts a sprite from a sheet the first time it is
    /// shown.
    /// </summary>
    public static class MapMomentSheet
    {
        public const string Resource = "MapRoad/MapMoments";
        public const string MoreResource = "MapRoad/MapMomentsMore";
        public const int Cell = 192;
        public const int Columns = 4;
        public const int Service = 3;

        static readonly string[] Names = { Resource, MoreResource };
        static readonly Sprite[] Sprites = new Sprite[Columns * 2];
        static readonly Texture2D[] Sheets = new Texture2D[2];
        static readonly bool[] Asked = new bool[2];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            System.Array.Clear(Sprites, 0, Sprites.Length);
            System.Array.Clear(Sheets, 0, Sheets.Length);
            System.Array.Clear(Asked, 0, Asked.Length);
        }

        /// <summary>A kind's cell from the left, the second sheet after the first; −1 for a kind on neither.</summary>
        public static int IndexOf(ClientRoadMomentType type)
        {
            switch (type)
            {
                case ClientRoadMomentType.StrandedCar:
                    return 0;
                case ClientRoadMomentType.FlatTire:
                    return 1;
                case ClientRoadMomentType.ExtraParcel:
                    return 2;
                case ClientRoadMomentType.Shortcut:
                    return Columns;
                case ClientRoadMomentType.RestStop:
                    return Columns + 1;
                case ClientRoadMomentType.LooseLoad:
                    return Columns + 2;
                case ClientRoadMomentType.CheapFuel:
                    return Columns + 3;
                default:
                    return -1;
            }
        }

        /// <summary>The picture in a cell, or null when there is none (the caller then draws an icon).</summary>
        public static Sprite Get(int index)
        {
            if (index < 0 || index >= Sprites.Length)
                return null;
            if (Sprites[index] != null)
                return Sprites[index];
            var at = index / Columns;
            if (!Asked[at])
            {
                Asked[at] = true;
                Sheets[at] = Resources.Load<Texture2D>(Names[at]);
            }

            if (Sheets[at] == null)
                return null;
            var sprite = Sprite.Create(Sheets[at], new Rect(index % Columns * Cell, 0f, Cell, Cell), new Vector2(0.5f, 0.5f), Cell, 0, SpriteMeshType.FullRect);
            sprite.name = "MapMoment" + index;
            sprite.hideFlags = HideFlags.DontSave;
            Sprites[index] = sprite;
            return sprite;
        }
    }
}
