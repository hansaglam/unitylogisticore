using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Top-bar icon kinds, served from the Material Symbols set (<see cref="UiIcons"/>). White, tinted
    /// by the control. The level badge is a plain disc behind the number, so <see cref="Badge"/> has no icon.
    /// </summary>
    public static class MapHudIcons
    {
        public const int Wallet = 0;
        public const int Badge = 1;
        public const int Coin = 2;
        public const int Bell = 3;
        public const int Gear = 4;
        public const int Plus = 5;
        public const int Count = 6;

        public static Sprite Get(int kind)
        {
            var name = Themed(kind);
            return name != null ? UiIcons.Get(name) : null;
        }

        static string Themed(int kind)
        {
            switch (kind)
            {
                case Wallet: return UiIcons.Wallet;
                case Coin: return UiIcons.Gold;
                case Bell: return UiIcons.Notifications;
                case Gear: return UiIcons.Settings;
                case Plus: return UiIcons.Add;
                default: return null;
            }
        }
    }
}
