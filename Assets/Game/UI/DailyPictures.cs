using LogistiCore.Backend;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The Daily screen's pictures: the week's rewards (LGC that grows from one bundle to a full container) and what each
    /// quest asks for. Painted pictures in the line of the city pictures (25 Dec, prompts in
    /// <c>docs/design/aksam-seferi/gemini-prompt.md</c>) on one sheet; the game cuts a sprite from it the first time it is
    /// shown.
    /// </summary>
    public static class DailyPictures
    {
        public const string Resource = "Daily/DailyPictures";
        public const int Cell = 256;
        public const int Columns = 4;
        public const int Rows = 4;

        // The cells after the seven days.
        internal const int Delivery = 7;
        internal const int LongRoad = 8;
        internal const int Fleet = 9;
        internal const int Staff = 10;
        internal const int Reroute = 11;
        internal const int Avoid = 12;
        internal const int Facility = 13;
        internal const int Build = 14;
        internal const int Winter = 15;

        static readonly Sprite[] Sprites = new Sprite[Columns * Rows];
        static Texture2D _sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            _sheet = null;
            System.Array.Clear(Sprites, 0, Sprites.Length);
        }

        public static RectInt CellRect(int index)
        {
            return new RectInt(index % Columns * Cell, index / Columns * Cell, Cell, Cell);
        }

        /// <summary>The reward of a day of the week, 1 to 7.</summary>
        public static Sprite Day(int day) => Get(Mathf.Clamp(day, 1, DailyLayout.Days) - 1);

        /// <summary>The money a claimed quest brings (the reward popup).</summary>
        internal const int QuestReward = 1;

        /// <summary>What a quest asks for. A city quest's own picture is that city's banner; this is what it falls back to.</summary>
        public static Sprite Quest(ClientDailyQuest quest)
        {
            switch (quest.Type)
            {
                case ClientDailyQuestTypes.Delivery:
                    return Get(quest.MinDistanceKm > 0 ? LongRoad : Delivery);
                case ClientDailyQuestTypes.City:
                    var icon = MapCityIcons.Get(quest.CityId);
                    return icon != null ? icon : Get(Delivery);
                case ClientDailyQuestTypes.Build:
                    return Get(Build);
                case ClientDailyQuestTypes.Staff:
                    return Get(Staff);
                case ClientDailyQuestTypes.Fleet:
                    return Get(Fleet);
                case ClientDailyQuestTypes.Facility:
                    return Get(Facility);
                case ClientDailyQuestTypes.Road:
                    switch (quest.Kind)
                    {
                        case ClientDailyRoadKinds.AvoidEvent:
                            return Get(Avoid);
                        case ClientDailyRoadKinds.RerouteEvent:
                            return Get(Reroute);
                        case ClientDailyRoadKinds.WinterPass:
                            return Get(Winter);
                    }

                    break;
            }

            // A quest this client does not know: its reward, nothing that could be misread.
            return Get(QuestReward);
        }

        /// <summary>What waits on the Daily screen: today's login reward, else a finished quest's money, else what tomorrow brings.</summary>
        public static Sprite Waiting(ClientDailyState state)
        {
            if (state == null)
                return Day(1);
            if (state.Login.ClaimableToday)
                return Day(state.Login.TodayDay);
            for (var i = 0; i < state.Quests.Length; i++)
            {
                if (state.Quests[i].Claimable)
                    return Get(QuestReward);
            }

            return Day(DailyCopy.Next(state.Login) + 1);
        }

        internal static Sprite Get(int index)
        {
            if (index < 0 || index >= Sprites.Length)
                return null;
            if (Sprites[index] != null)
                return Sprites[index];
            if (_sheet == null)
                _sheet = Resources.Load<Texture2D>(Resource);
            if (_sheet == null)
                return null;
            var cell = CellRect(index);
            var sprite = Sprite.Create(_sheet, new Rect(cell.x, cell.y, cell.width, cell.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = "Daily" + index;
            sprite.hideFlags = HideFlags.DontSave;
            Sprites[index] = sprite;
            return sprite;
        }
    }
}
