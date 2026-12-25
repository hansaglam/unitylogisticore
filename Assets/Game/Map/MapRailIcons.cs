using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Module and transport icon kinds (tab bar, transport menu), served from the Material Symbols
    /// set (<see cref="UiIcons"/>). White, tinted by the row.
    /// </summary>
    public static class MapRailIcons
    {
        public const int Map = 0;
        public const int Truck = 1;
        public const int Clipboard = 2;
        public const int Warehouse = 3;
        public const int Chart = 4;
        public const int Road = 5;
        public const int Train = 6;
        public const int Ship = 7;
        public const int Plane = 8;
        public const int Company = 9;
        public const int Lock = 10;
        public const int Shop = 11;
        public const int Count = 12;

        public static Sprite Get(int kind)
        {
            var name = Themed(kind);
            return name != null ? UiIcons.Get(name) : null;
        }

        static string Themed(int kind)
        {
            switch (kind)
            {
                case Map: return UiIcons.Map;
                case Truck: return UiIcons.Truck;
                case Clipboard: return UiIcons.Contracts;
                case Warehouse: return UiIcons.Warehouse;
                case Chart: return UiIcons.Market;
                case Road: return UiIcons.Road;
                case Train: return UiIcons.Train;
                case Ship: return UiIcons.Ship;
                case Plane: return UiIcons.Plane;
                case Company: return UiIcons.Company;
                case Lock: return UiIcons.Lock;
                case Shop: return UiIcons.Shop;
                default: return null;
            }
        }
    }
}
