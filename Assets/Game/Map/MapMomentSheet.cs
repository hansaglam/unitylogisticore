using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The pictures of the road moments: a car with its bonnet open, a flat wheel, the parcels, and the service van that
    /// comes when roadside help is called (the owner's Gemini picture, text in
    /// <c>docs/design/aksam-seferi/gemini-prompt.md</c>) side by side on one sheet. The wedding convoy keeps the picture
    /// it has on the map. The game cuts a sprite from the sheet the first time it is shown.
    /// </summary>
    public static class MapMomentSheet
    {
        public const string Resource = "MapRoad/MapMoments";
        public const int Cell = 192;
        public const int Columns = 4;
        public const int Service = 3;

        static readonly Sprite[] Sprites = new Sprite[Columns];
        static Texture2D _sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            _sheet = null;
            System.Array.Clear(Sprites, 0, Sprites.Length);
        }

        /// <summary>A kind's cell from the left; −1 for a kind that is not on the sheet.</summary>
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
                default:
                    return -1;
            }
        }

        /// <summary>The picture in a cell, or null when there is none (the caller then draws an icon).</summary>
        public static Sprite Get(int index)
        {
            if (index < 0 || index >= Columns)
                return null;
            if (Sprites[index] != null)
                return Sprites[index];
            if (_sheet == null)
                _sheet = Resources.Load<Texture2D>(Resource);
            if (_sheet == null)
                return null;
            var sprite = Sprite.Create(_sheet, new Rect(index * Cell, 0f, Cell, Cell), new Vector2(0.5f, 0.5f), Cell, 0, SpriteMeshType.FullRect);
            sprite.name = "MapMoment" + index;
            sprite.hideFlags = HideFlags.DontSave;
            Sprites[index] = sprite;
            return sprite;
        }
    }
}
