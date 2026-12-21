using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Spacing, corners and component sizes of the art direction guide (approved 16 Dec), in design points.
    /// Multiply by <see cref="UiScale"/> to get pixels or canvas units. Screen-specific sizes (map marks,
    /// facility gauges) live with their screens.
    /// </summary>
    public static class UiMetrics
    {
        /// <summary>Every floating piece keeps this distance from the screen edge.</summary>
        public const float Edge = 8f;
        public const float GapIcon = 4f;
        public const float GapCards = 6f;
        public const float PanelPad = 10f;

        /// <summary>The touch area of anything that can be tapped; the visible shape may be smaller.</summary>
        public const float MinTouch = 44f;

        public const float RadiusPanel = 14f;
        public const float RadiusTabBar = 16f;
        public const float RadiusPrimary = 11f;
        public const float RadiusCard = 10f;
        public const float RadiusIconButton = 9f;
        public const float RadiusBadge = 6f;

        public const float LineWidth = 1f;
        public const float LineSelected = 1.4f;

        public const float TopChipHeight = 34f;

        /// <summary>A top chip: 11 pt corners, 10 pt inside its sides, 6 pt between its parts and to the next chip.</summary>
        public const float RadiusChip = 11f;
        public const float TopChipPad = 10f;
        public const float TopChipGap = 6f;

        /// <summary>The band the top chips take from the top of the safe area: the edge gap and the chips.</summary>
        public const float TopBand = Edge + TopChipHeight;
        public const float CardHeight = 44f;
        public const float BadgeHeight = 18f;

        /// <summary>The amber face and the dark edge under it; pressed, the face drops by the edge.</summary>
        public const float PrimaryFace = 40f;
        public const float PrimaryEdge = 3f;
        public const float PrimaryHeight = PrimaryFace + PrimaryEdge;
        public const float SecondaryHeight = 36f;

        /// <summary>
        /// Akış 11 (owner): the shared height of a card's action row (a dialog's Back / Confirm, the headquarters
        /// screen's button): the touch height, so the drawn button is as tall as what takes the tap. A Primary there
        /// fills it (<see cref="UiButtons.FillHeight"/>).
        /// </summary>
        public const float ActionHeight = MinTouch;
        public const float IconButtonBox = 30f;

        public const float TabBarWidth = 316f;
        public const float TabBarHeight = 48f;

        /// <summary>
        /// Inside the tab bar: 4 pt around the tab cells, 12 pt cell corners. A cell is never narrower than one
        /// touch target, and its label keeps 6 pt to each side.
        /// </summary>
        public const float TabBarPad = 4f;
        public const float RadiusTabCell = 12f;
        public const float TabLabelPad = 6f;

        /// <summary>The small status chip above the tab bar ("no connection", "2 deliveries on the road").</summary>
        public const float StatusHeight = 26f;
        public const float RadiusStatus = 10f;

        public const float StatusDot = 6f;

        /// <summary>The five icon sizes: in a line of text, in a chip or row, navigation and icon buttons, titles and empty states, reward moments.</summary>
        public const float IconInline = 12f;
        public const float IconRow = 16f;
        public const float IconNav = 20f;
        public const float IconTitle = 24f;
        public const float IconReward = 32f;

        /// <summary>The right-hand panel takes this share of the screen width, at most <see cref="PanelMaxWidth"/> points.</summary>
        public const float PanelWidthShare = 0.35f;
        public const float PanelMaxWidth = 360f;

        /// <summary>Panel width in pixels on a screen <paramref name="screenWidth"/> pixels wide at <paramref name="scale"/> pixels per point.</summary>
        public static float PanelWidthPixels(float screenWidth, float scale)
        {
            return Mathf.Min(screenWidth * PanelWidthShare, PanelMaxWidth * scale);
        }
    }
}
