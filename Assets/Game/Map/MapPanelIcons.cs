using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Panel expand, collapse and close icons, served from the Material Symbols set (<see cref="UiIcons"/>).
    /// </summary>
    public static class MapPanelIcons
    {
        public const int Expand = 0;
        public const int Collapse = 1;
        public const int Close = 2;
        public const int Count = 3;

        public static Sprite Get(int kind)
        {
            switch (kind)
            {
                case Expand: return UiIcons.Get(UiIcons.Expand);
                case Collapse: return UiIcons.Get(UiIcons.Collapse);
                case Close: return UiIcons.Get(UiIcons.Close);
                default: return null;
            }
        }
    }
}
