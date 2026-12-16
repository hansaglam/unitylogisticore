using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The three layers of the "serin cam" look (art direction guide, approved 16 Dec): the floating glass panel
    /// (translucent colour, thin light line, a light along the top, a soft shadow), the card inside it (one tone
    /// lighter, quiet line, no shadow) and the badge. "Glass" is translucent colour, not blur.
    /// Sizes are asked in <c>unit</c>: canvas units per design point (<see cref="UiScale.Unit"/>).
    /// </summary>
    public static class UiGlass
    {
        /// <summary>A floating panel. Children added to the returned root sit on the glass.</summary>
        public static RectTransform Panel(Transform parent, string name, float unit, out Image fill)
        {
            return Panel(parent, name, unit, UiMetrics.RadiusPanel, out fill);
        }

        /// <summary>A floating panel with its own corner (the tab bar's is 16 pt, a top chip's 10 pt).</summary>
        public static RectTransform Panel(Transform parent, string name, float unit, float radiusPoints, out Image fill)
        {
            var root = OverlayWidgets.Node(parent, name);
            Shadow(root, radiusPoints, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, MapHudPalette.Shadow, unit);
            fill = Plate(root, "Fill", MapHudPalette.Glass, radiusPoints, unit, true);
            Outline(root, MapHudPalette.Line, radiusPoints, UiMetrics.LineWidth, unit);
            TopLight(root, MapHudPalette.TopLight, radiusPoints, unit);
            return root;
        }

        /// <summary>
        /// A small floating glass surface: a top chip, the status chip. The same glass as a panel with a corner of
        /// <paramref name="radiusPoints"/> and the lighter shadow a small thing casts.
        /// </summary>
        public static RectTransform Chip(Transform parent, string name, float unit, float radiusPoints, out Image fill)
        {
            var root = OverlayWidgets.Node(parent, name);
            Shadow(root, radiusPoints, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, MapHudPalette.Shadow, unit);
            fill = Plate(root, "Fill", MapHudPalette.Glass, radiusPoints, unit, true);
            Outline(root, MapHudPalette.Line, radiusPoints, UiMetrics.LineWidth, unit);
            TopLight(root, MapHudPalette.TopLight, radiusPoints, unit);
            return root;
        }

        /// <summary>
        /// Fits glass built by <see cref="Panel(Transform,string,float,out Image)"/> or <see cref="Chip"/> to a
        /// new <paramref name="unit"/> (the screen changed size): corners, line and shadow keep their points.
        /// </summary>
        public static void Refit(Transform glass, float radiusPoints, float shadowOffsetPoints, float shadowBlurPoints, float unit)
        {
            if (glass == null)
                return;

            var radius = radiusPoints * unit;
            Corner(glass.Find("Fill"), radius);
            Corner(glass.Find("Line"), radius);
            Corner(glass.Find("TopLight"), radius);
            var shadow = glass.Find("Shadow") as RectTransform;
            if (shadow == null)
                return;

            Corner(shadow, radius);
            var side = UiShapes.ShadowSide(shadowBlurPoints) * unit;
            shadow.offsetMin = new Vector2(-side, -UiShapes.ShadowBottom(shadowOffsetPoints, shadowBlurPoints) * unit);
            shadow.offsetMax = new Vector2(side, UiShapes.ShadowTop(shadowOffsetPoints, shadowBlurPoints) * unit);
        }

        static void Corner(Transform part, float radiusUnits)
        {
            var image = part != null ? part.GetComponent<Image>() : null;
            if (image != null)
                image.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, radiusUnits);
        }

        /// <summary>A card inside a panel: one tone lighter, quiet line, no shadow.</summary>
        public static RectTransform Card(Transform parent, string name, float unit, out Image fill)
        {
            var root = OverlayWidgets.Node(parent, name);
            fill = Plate(root, "Fill", MapHudPalette.CardGlass, UiMetrics.RadiusCard, unit, true);
            Outline(root, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineWidth, unit);
            return root;
        }

        /// <summary>The dark well behind a badge (plate number, region, "Demo"). Decorative: takes no touches.</summary>
        public static RectTransform Badge(Transform parent, string name, float unit, out Image fill)
        {
            fill = OverlayWidgets.Image(parent, name, MapHudPalette.Well, false, false);
            UiShapes.Round(fill, UiShapes.Fill(), UiMetrics.RadiusBadge * unit);
            return (RectTransform)fill.transform;
        }

        /// <summary>One line of text in a role of the type scale.</summary>
        public static Text Label(Transform parent, string name, UiTextStyle style, float unit)
        {
            var text = OverlayWidgets.Label(parent, name, UiFonts.For(style.SemiBold), FontStyle.Normal, style.Color, TextAnchor.MiddleLeft);
            text.fontSize = style.FontSize(unit);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        /// <summary>An icon from the set at one of the five sizes (<see cref="UiMetrics.IconRow"/> and its neighbours).</summary>
        public static Image Icon(Transform parent, string name, string icon, float sizePoints, Color color, float unit)
        {
            var image = OverlayWidgets.Icon(parent, name, icon, color);
            ((RectTransform)image.transform).sizeDelta = new Vector2(sizePoints * unit, sizePoints * unit);
            return image;
        }

        /// <summary>A stretched rounded plate.</summary>
        internal static Image Plate(Transform parent, string name, Color color, float radiusPoints, float unit, bool raycast)
        {
            var image = OverlayWidgets.Image(parent, name, color, false, raycast);
            UiShapes.Round(image, UiShapes.Fill(), radiusPoints * unit);
            OverlayWidgets.Stretch((RectTransform)image.transform);
            return image;
        }

        /// <summary>A stretched rounded outline named "Line".</summary>
        internal static Image Outline(Transform parent, Color color, float radiusPoints, float widthPoints, float unit)
        {
            var image = OverlayWidgets.Image(parent, "Line", color, false, false);
            UiShapes.Round(image, UiShapes.Line(radiusPoints, widthPoints), radiusPoints * unit);
            OverlayWidgets.Stretch((RectTransform)image.transform);
            return image;
        }

        /// <summary>The light along a plate's top edge, named "TopLight".</summary>
        internal static Image TopLight(Transform parent, Color color, float radiusPoints, float unit)
        {
            var image = OverlayWidgets.Image(parent, "TopLight", color, false, false);
            UiShapes.Round(image, UiShapes.TopEdge(radiusPoints, UiMetrics.LineWidth), radiusPoints * unit);
            OverlayWidgets.Stretch((RectTransform)image.transform);
            return image;
        }

        /// <summary>The soft shadow under a plate, named "Shadow": larger than the plate and hollow under it.</summary>
        internal static Image Shadow(Transform parent, float radiusPoints, float offsetPoints, float blurPoints, Color color, float unit)
        {
            var image = OverlayWidgets.Image(parent, "Shadow", color, false, false);
            UiShapes.Round(image, UiShapes.Shadow(radiusPoints, offsetPoints, blurPoints), radiusPoints * unit);
            image.fillCenter = false;
            var rect = (RectTransform)image.transform;
            OverlayWidgets.Stretch(rect);
            var side = UiShapes.ShadowSide(blurPoints) * unit;
            rect.offsetMin = new Vector2(-side, -UiShapes.ShadowBottom(offsetPoints, blurPoints) * unit);
            rect.offsetMax = new Vector2(side, UiShapes.ShadowTop(offsetPoints, blurPoints) * unit);
            return image;
        }
    }
}
