using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>The planned transport modes. Only <see cref="Road"/> runs in v2.0; the others are styled and tested for later.</summary>
    public enum MapTransportMode
    {
        Road = 0,
        Rail = 1,
        Sea = 2,
        Air = 3
    }

    /// <summary>How a route line is drawn (the route shader's <c>_Pattern</c>; the numbers are fixed).</summary>
    public enum MapRoutePattern
    {
        Solid = 0,
        Ties = 1,
        Dashed = 2,
        Dotted = 3
    }

    /// <summary>The look of one transport mode's route line and vehicle icon.</summary>
    public readonly struct MapTransportStyle
    {
        public readonly MapTransportMode Mode;
        public readonly Color Color;
        public readonly MapRoutePattern Pattern;

        /// <summary>Line width in pixels on a 1080-pixel-high screen (scaled with the screen height).</summary>
        public readonly float WidthPixels;

        /// <summary>Length of one tie, dash or dot cycle in the same reference pixels; 0 for a solid line.</summary>
        public readonly float PeriodPixels;

        /// <summary>Share of a cycle that is drawn (tie or dash length); unused for solid and dotted lines.</summary>
        public readonly float Duty;

        /// <summary>How far the line bends away from straight, as a share of its length (the air arc); 0 is straight.</summary>
        public readonly float Arc;

        /// <summary>The vehicle's Material Symbols icon (<see cref="UiIcons"/>).</summary>
        public readonly string Icon;

        /// <summary>True when the icon art faces up (the plane): it turns with the route. Others face right and only mirror.</summary>
        public readonly bool IconTurns;

        public MapTransportStyle(
            MapTransportMode mode,
            Color color,
            MapRoutePattern pattern,
            float widthPixels,
            float periodPixels,
            float duty,
            float arc,
            string icon,
            bool iconTurns)
        {
            Mode = mode;
            Color = color;
            Pattern = pattern;
            WidthPixels = widthPixels;
            PeriodPixels = periodPixels;
            Duty = duty;
            Arc = arc;
            Icon = icon;
            IconTurns = iconTurns;
        }

        /// <summary>The vehicle icon's tint: the line colour lifted towards white so it reads on the line.</summary>
        public Color IconColor => Color.Lerp(Color, UnityEngine.Color.white, 0.35f);
    }

    /// <summary>
    /// Transport colours and line patterns (13 Dec plan): road orange solid, rail purple with cross ties, sea light
    /// blue dashed, air pink dotted arc. Constants only; the route layer and its tests read them.
    /// </summary>
    public static class MapTransportStyles
    {
        public static readonly Color RoadOrange = new Color(1f, 0.56f, 0.14f, 1f);
        public static readonly Color RailPurple = new Color(0.64f, 0.40f, 0.90f, 1f);
        public static readonly Color SeaBlue = new Color(0.48f, 0.80f, 0.98f, 1f);
        public static readonly Color AirPink = new Color(0.98f, 0.46f, 0.74f, 1f);

        public static readonly MapTransportMode[] Modes =
        {
            MapTransportMode.Road,
            MapTransportMode.Rail,
            MapTransportMode.Sea,
            MapTransportMode.Air
        };

        public static readonly MapTransportStyle Road = new MapTransportStyle(
            MapTransportMode.Road, RoadOrange, MapRoutePattern.Solid, 6f, 0f, 1f, 0f, UiIcons.Truck, false);

        public static readonly MapTransportStyle Rail = new MapTransportStyle(
            MapTransportMode.Rail, RailPurple, MapRoutePattern.Ties, 9f, 9f, 0.3f, 0f, UiIcons.Train, false);

        public static readonly MapTransportStyle Sea = new MapTransportStyle(
            MapTransportMode.Sea, SeaBlue, MapRoutePattern.Dashed, 5f, 18f, 0.55f, 0.12f, UiIcons.Ship, false);

        public static readonly MapTransportStyle Air = new MapTransportStyle(
            MapTransportMode.Air, AirPink, MapRoutePattern.Dotted, 5f, 12f, 0.5f, 0.28f, UiIcons.Plane, true);

        /// <summary>Share of the rail line's width taken by the rail itself; the ties span the full width.</summary>
        public const float RailCoreShare = 0.36f;

        public static MapTransportStyle Get(MapTransportMode mode)
        {
            switch (mode)
            {
                case MapTransportMode.Rail: return Rail;
                case MapTransportMode.Sea: return Sea;
                case MapTransportMode.Air: return Air;
                default: return Road;
            }
        }

        /// <summary>v2.0 rule: only road is open (and only inside the player's country).</summary>
        public static bool OpenInThisVersion(MapTransportMode mode)
        {
            return mode == MapTransportMode.Road;
        }
    }
}
