using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>One text role: size and line height in design points, weight and colour.</summary>
    public readonly struct UiTextStyle
    {
        public readonly float Size;
        public readonly float Line;
        public readonly bool SemiBold;
        public readonly Color Color;

        public UiTextStyle(float size, float line, bool semiBold, Color color)
        {
            Size = size;
            Line = line;
            SemiBold = semiBold;
            Color = color;
        }

        /// <summary>Font size at <paramref name="unit"/> units per point, a whole number, at least 1.</summary>
        public int FontSize(float unit)
        {
            return Mathf.Max(1, Mathf.RoundToInt(Size * unit));
        }

        public float LineHeight(float unit)
        {
            return Line * unit;
        }
    }

    /// <summary>
    /// The type scale of the art direction guide (scale B, approved 16 Dec). Barlow in two weights: Regular is
    /// what is read; SemiBold is for titles, numbers, buttons and the selected item. Nothing is below 12 pt,
    /// nothing is upper-cased or letter-spaced.
    /// </summary>
    public static class UiType
    {
        public const float MinPoints = 12f;

        public static readonly UiTextStyle ScreenTitle = new UiTextStyle(22f, 26f, true, MapHudPalette.Ink);
        public static readonly UiTextStyle CityName = new UiTextStyle(22f, 24f, true, MapHudPalette.Ink);
        public static readonly UiTextStyle PanelTitle = new UiTextStyle(18f, 22f, true, MapHudPalette.Ink);
        public static readonly UiTextStyle Section = new UiTextStyle(13f, 16f, true, MapHudPalette.InkSecondary);

        /// <summary>The small label above a title ("Şehir", "Ulaşım", "LGC").</summary>
        public static readonly UiTextStyle Label = new UiTextStyle(12f, 14f, false, MapHudPalette.InkMuted);

        /// <summary>A card's route: the origin in this role, the destination in <see cref="CardTitleStrong"/>.</summary>
        public static readonly UiTextStyle CardTitle = new UiTextStyle(15f, 18f, false, MapHudPalette.InkSecondary);
        public static readonly UiTextStyle CardTitleStrong = new UiTextStyle(15f, 18f, true, MapHudPalette.Ink);
        public static readonly UiTextStyle Body = new UiTextStyle(14f, 17f, false, MapHudPalette.Ink);
        public static readonly UiTextStyle Secondary = new UiTextStyle(13f, 16f, false, MapHudPalette.InkSecondary);
        public static readonly UiTextStyle Badge = new UiTextStyle(12f, 18f, false, MapHudPalette.InkSecondary);

        /// <summary>The licence plate badge.</summary>
        public static readonly UiTextStyle BadgeStrong = new UiTextStyle(12f, 18f, true, MapHudPalette.Ink);

        /// <summary>The reward amount: the only amber text.</summary>
        public static readonly UiTextStyle Reward = new UiTextStyle(16f, 19f, true, MapHudPalette.Amber);
        public static readonly UiTextStyle Balance = new UiTextStyle(15f, 18f, true, MapHudPalette.Ink);
        public static readonly UiTextStyle Duration = new UiTextStyle(13f, 16f, false, MapHudPalette.InkSecondary);
        public static readonly UiTextStyle ButtonPrimary = new UiTextStyle(16f, 19f, true, MapHudPalette.AmberInk);
        public static readonly UiTextStyle ButtonSecondary = new UiTextStyle(15f, 18f, true, MapHudPalette.Ink);

        /// <summary>A text button ("Tüm işler ›").</summary>
        public static readonly UiTextStyle Link = new UiTextStyle(14f, 17f, true, MapHudPalette.Cyan);
        public static readonly UiTextStyle Tab = new UiTextStyle(12f, 14f, false, MapHudPalette.InkMuted);
        public static readonly UiTextStyle TabSelected = new UiTextStyle(12f, 14f, true, MapHudPalette.Ink);
        public static readonly UiTextStyle MapCity = new UiTextStyle(12f, 14f, false, MapHudPalette.Ink);

        /// <summary>The selected city and the depot city on the map.</summary>
        public static readonly UiTextStyle MapCityStrong = new UiTextStyle(13f, 16f, true, MapHudPalette.Ink);

        /// <summary>Why a button is off, and the error line next to a button.</summary>
        public static readonly UiTextStyle Reason = new UiTextStyle(12f, 14f, false, MapHudPalette.Warn);

        /// <summary>Every role, for the rules that hold for all of them.</summary>
        internal static readonly UiTextStyle[] All =
        {
            ScreenTitle, CityName, PanelTitle, Section, Label, CardTitle, CardTitleStrong, Body, Secondary, Badge,
            BadgeStrong, Reward, Balance, Duration, ButtonPrimary, ButtonSecondary, Link, Tab, TabSelected, MapCity,
            MapCityStrong, Reason
        };
    }
}
