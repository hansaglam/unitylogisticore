using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The top of every screen (visual identity, 16 Dec): no bar, only separate glass chips that float 8 pt
    /// inside the safe area, 34 pt high, 6 pt apart; the map or the scene shows between them. Left: the brand,
    /// the region, the level. Right: the balance and settings. The map header and the bar off the map
    /// (<see cref="ShellTopBar"/>) both place their chips with these helpers, so they cannot drift apart.
    /// A chip that is a button keeps a 44 pt touch area around its 34 pt face.
    /// </summary>
    internal static class UiTopChips
    {
        public const string GlassName = "Glass";
        public const string FaceName = "Face";
        public const string BrandChipName = "BrandChip";

        /// <summary>The brand is a title: 18 pt SemiBold, "Logisti" in the text colour and "Core" in cyan.</summary>
        public static readonly UiTextStyle Brand = new UiTextStyle(18f, 22f, true, MapHudPalette.Ink);

        /// <summary>What a chip says: 13 pt SemiBold (the region name, "Seviye 3").</summary>
        public static readonly UiTextStyle ChipText = new UiTextStyle(13f, 16f, true, MapHudPalette.Ink);

        public const float ChevronPoints = UiMetrics.IconInline;
        public const float GlyphPoints = UiMetrics.IconRow;
        public const float ButtonGlyphPoints = UiMetrics.IconNav;

        /// <summary>
        /// Adds a chip's glass under <paramref name="host"/>, behind everything else there. A chip that only shows
        /// something (<paramref name="blocksTouches"/>) stops a touch from reaching the map under it; a chip
        /// that is a button leaves the touch to the button.
        /// </summary>
        public static RectTransform Glass(Transform host, bool blocksTouches)
        {
            var glass = UiGlass.Chip(host, GlassName, 1f, UiMetrics.RadiusChip, out var fill);
            fill.raycastTarget = blocksTouches;
            OverlayWidgets.Stretch(glass);
            glass.SetAsFirstSibling();
            return glass;
        }

        /// <summary>Keeps a chip's corners, line and shadow in points after the screen changed size.</summary>
        public static void Fit(Transform host, float unit)
        {
            if (host == null)
                return;
            UiGlass.Refit(host.Find(GlassName), UiMetrics.RadiusChip, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, unit);
        }

        /// <summary>
        /// Places a chip in the header: <paramref name="x"/> from the header's left edge, sitting on the header's
        /// lower edge (the header band is the edge gap plus the chip height), <paramref name="width"/> wide.
        /// Canvas units.
        /// </summary>
        public static void Place(RectTransform chip, float x, float width, float unit)
        {
            if (chip == null)
                return;

            chip.anchorMin = Vector2.zero;
            chip.anchorMax = Vector2.zero;
            chip.pivot = Vector2.zero;
            chip.anchoredPosition = new Vector2(x, 0f);
            chip.sizeDelta = new Vector2(Mathf.Max(1f, width), UiMetrics.TopChipHeight * unit);
            Fit(chip, unit);
        }

        /// <summary>
        /// Places a chip that is a button: the face is <paramref name="faceWidth"/> × 34 pt at
        /// <paramref name="x"/>, and the button itself reaches a 44 pt touch area around it. The face is the
        /// child named <see cref="FaceName"/>.
        /// </summary>
        public static void PlaceButton(RectTransform button, float x, float faceWidth, float unit)
        {
            if (button == null)
                return;

            var height = UiMetrics.TopChipHeight * unit;
            var touch = UiMetrics.MinTouch * unit;
            var width = Mathf.Max(faceWidth, touch);
            var tall = Mathf.Max(height, touch);
            button.anchorMin = Vector2.zero;
            button.anchorMax = Vector2.zero;
            button.pivot = Vector2.zero;
            button.sizeDelta = new Vector2(width, tall);
            button.anchoredPosition = new Vector2(x - (width - faceWidth) * 0.5f, -(tall - height) * 0.5f);
            var face = button.Find(FaceName) as RectTransform;
            if (face == null)
                return;

            face.anchorMin = new Vector2(0.5f, 0.5f);
            face.anchorMax = new Vector2(0.5f, 0.5f);
            face.pivot = new Vector2(0.5f, 0.5f);
            face.anchoredPosition = Vector2.zero;
            face.sizeDelta = new Vector2(faceWidth, height);
            Fit(face, unit);
        }

        /// <summary>The left edge of a placed button's face, in the header's canvas units.</summary>
        public static float FaceLeft(RectTransform button, float faceWidth)
        {
            return button.anchoredPosition.x + (button.sizeDelta.x - faceWidth) * 0.5f;
        }

        /// <summary>The right edge of a placed button's face (the child named <see cref="FaceName"/>), in the header's canvas units.</summary>
        public static float FaceRight(RectTransform button)
        {
            var face = button.Find(FaceName) as RectTransform;
            var inset = face != null ? Mathf.Max(0f, (button.sizeDelta.x - face.sizeDelta.x) * 0.5f) : 0f;
            return button.anchoredPosition.x + button.sizeDelta.x - inset;
        }

        /// <summary>Gives a text one of the guide's roles: its typeface, weight, colour and size.</summary>
        public static void Style(Text text, UiTextStyle style, float unit)
        {
            if (text == null)
                return;

            text.font = UiFonts.For(style.SemiBold);
            text.fontStyle = FontStyle.Normal;
            text.color = style.Color;
            text.fontSize = style.FontSize(unit);
        }

        /// <summary>
        /// The brand chip: its glass behind the two brand words, which stay the header's own children. Returns
        /// the canvas x where the chip ends.
        /// </summary>
        public static float PlaceBrand(RectTransform chip, Text lead, Text tail, float leftPad, float unit)
        {
            var x = leftPad + UiMetrics.Edge * unit;
            if (lead == null || tail == null)
                return x;

            Style(lead, Brand, unit);
            Style(tail, Brand, unit);
            tail.color = MapHudPalette.Cyan;
            var pad = UiMetrics.TopChipPad * unit;
            var leadWidth = Mathf.Max(1f, lead.preferredWidth);
            var tailWidth = Mathf.Max(1f, tail.preferredWidth);
            var width = pad + leadWidth + tailWidth + pad;
            Place(chip, x, width, unit);
            Word(lead, x + pad, leadWidth, unit);
            // A little room after the last glyph: a bold "e" overhangs its advance.
            Word(tail, x + pad + leadWidth, tailWidth + pad * 0.5f, unit);
            return x + width;
        }

        static void Word(Text text, float x, float width, float unit)
        {
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(width, UiMetrics.TopChipHeight * unit);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>
        /// The region chip: globe, the region's name, a chevron. Returns the face width for the name as it is
        /// written, never wider than <paramref name="room"/>; the caller places the button with it.
        /// </summary>
        public static float RegionFaceWidth(Text name, float room, float unit)
        {
            Style(name, ChipText, unit);
            var pad = UiMetrics.TopChipPad * unit;
            var gap = UiMetrics.TopChipGap * unit;
            var width = pad + GlyphPoints * unit + gap + Mathf.Max(1f, name.preferredWidth) + gap + ChevronPoints * unit + pad;
            return Mathf.Max(UiMetrics.MinTouch * unit, Mathf.Min(width, room));
        }

        /// <summary>Lays the globe, the name and the chevron out inside a placed region button.</summary>
        public static void PlaceRegionParts(RectTransform button, float faceWidth, RectTransform globe, Text name, RectTransform chevron, float unit)
        {
            var pad = UiMetrics.TopChipPad * unit;
            var gap = UiMetrics.TopChipGap * unit;
            var glyph = GlyphPoints * unit;
            var mark = ChevronPoints * unit;
            var inset = (button.sizeDelta.x - faceWidth) * 0.5f;
            if (globe != null)
            {
                globe.anchorMin = new Vector2(0f, 0.5f);
                globe.anchorMax = new Vector2(0f, 0.5f);
                globe.pivot = new Vector2(0f, 0.5f);
                globe.sizeDelta = new Vector2(glyph, glyph);
                globe.anchoredPosition = new Vector2(inset + pad, 0f);
            }

            if (chevron != null)
            {
                chevron.anchorMin = new Vector2(1f, 0.5f);
                chevron.anchorMax = new Vector2(1f, 0.5f);
                // Round its middle: the open menu turns the arrow over where it stands.
                chevron.pivot = new Vector2(0.5f, 0.5f);
                chevron.sizeDelta = new Vector2(mark, mark);
                chevron.anchoredPosition = new Vector2(-(inset + pad + mark * 0.5f), 0f);
            }

            if (name != null)
            {
                var rect = name.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(inset + pad + glyph + gap, 0f);
                rect.offsetMax = new Vector2(-(inset + pad + mark + gap), 0f);
                name.alignment = TextAnchor.MiddleLeft;
            }
        }

        /// <summary>The name's room inside a region face of <paramref name="faceWidth"/>.</summary>
        public static float RegionNameRoom(float faceWidth, float unit)
        {
            var pad = UiMetrics.TopChipPad * unit;
            var gap = UiMetrics.TopChipGap * unit;
            return faceWidth - (pad + GlyphPoints * unit + gap) - (pad + ChevronPoints * unit + gap);
        }
    }
}
