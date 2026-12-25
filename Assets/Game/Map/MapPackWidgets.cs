using System;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The pieces the pack cards, the pack window and the city panel's pack row share: a picture in rounded corners, the
    /// Altın sign, an icon with its value, the "Recommended" tag and a price button. Sizes are design points.
    /// </summary>
    internal static class MapPackWidgets
    {
        /// <summary>The dark base a card's picture fades into; opaque, so nothing under the panel reads through a card.</summary>
        public static readonly Color Base = new Color(0x14 / 255f, 0x25 / 255f, 0x36 / 255f, 1f);

        public static void Put(RectTransform rect, float x, float y, float w, float h, float unit)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * unit, -y * unit);
            rect.sizeDelta = new Vector2(w * unit, h * unit);
        }

        /// <summary>A rounded window (its corners cut by a mask) pictures and fades are put into.</summary>
        public static RectTransform Window(Transform parent, string name, float x, float y, float w, float h, float radius, Color back, float unit)
        {
            var plate = OverlayWidgets.Image(parent, name, back, false, false);
            UiShapes.Round(plate, UiShapes.Fill(), radius * unit);
            plate.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Put(plate.rectTransform, x, y, w, h, unit);
            return plate.rectTransform;
        }

        /// <summary>
        /// Fills a box with a picture, never stretched: what does not fit is cut round the focus
        /// (<paramref name="focusX"/>, <paramref name="focusY"/>: 0–1 from the picture's lower left).
        /// </summary>
        public static RawImage Picture(Transform parent, string name, Texture2D texture, float x, float y, float w, float h, float focusX, float focusY, float unit)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            ShellWidgets.Mark(item);
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = texture;
            image.enabled = texture != null;
            Put(image.rectTransform, x, y, w, h, unit);
            if (texture == null || w <= 0f || h <= 0f)
                return image;
            var picture = texture.width / (float)texture.height;
            var slot = w / h;
            image.uvRect = slot < picture
                ? new Rect(Mathf.Clamp(focusX - slot / picture * 0.5f, 0f, 1f - slot / picture), 0f, slot / picture, 1f)
                : new Rect(0f, Mathf.Clamp(focusY - picture / slot * 0.5f, 0f, 1f - picture / slot), 1f, picture / slot);
            return image;
        }

        /// <summary>
        /// A city's banner in a small box, closed in on what the city is known by (<see cref="MapPackPictures.Landmark"/>):
        /// whole, twenty banners of one evening sky look alike at this size.
        /// </summary>
        public static RawImage City(Transform parent, string name, string cityId, float x, float y, float w, float h, float unit)
        {
            var texture = MapCityBanners.Get(cityId);
            var image = Picture(parent, name, texture, x, y, w, h, 0.5f, 0.5f, unit);
            if (texture == null || w <= 0f || h <= 0f)
                return image;
            image.uvRect = CityPart(cityId, texture, h / w);
            return image;
        }

        /// <summary>The part of a city's banner that fills a box <paramref name="shape"/> times as high as wide, closed in on its landmark.</summary>
        public static Rect CityPart(string cityId, Texture2D texture, float shape)
        {
            var mark = MapPackPictures.Landmark(cityId);
            var wide = mark.z;
            var tall = wide * texture.width / texture.height * shape;
            if (tall > 1f)
            {
                wide /= tall;
                tall = 1f;
            }

            return new Rect(Mathf.Clamp(mark.x - wide * 0.5f, 0f, 1f - wide), Mathf.Clamp(1f - mark.y - tall * 0.5f, 0f, 1f - tall), wide, tall);
        }

        /// <summary>A strip that goes from clear at its top to <paramref name="color"/> at its bottom.</summary>
        public static void Fade(Transform parent, Color color, float x, float y, float w, float h, float unit)
        {
            var image = OverlayWidgets.Image(parent, "Fade", Color.white, false, false);
            Put(image.rectTransform, x, y, w, h, unit);
            var clear = color;
            clear.a = 0f;
            image.gameObject.AddComponent<UiVerticalGradient>().Set(clear, color);
        }

        /// <summary>
        /// A pack's landscape in a card or window that is dark from <paramref name="pictureH"/> down. The picture is as wide
        /// as the window (wider where the window is tall) and placed so that the truck's wheels stand just above the dark
        /// part, whatever the shape; the ground under them fades into it.
        /// </summary>
        public static void Scene(Transform window, string packId, float w, float pictureH, float h, float focusX, float unit)
        {
            const float into = 8f;
            const float fade = 16f;
            const float clear = 5f;
            var texture = MapPackPictures.Region(packId);
            var boxH = pictureH + into;
            var picture = Picture(window, "Picture", texture, 0f, 0f, w, boxH, focusX, 0.5f, unit);
            if (texture != null)
            {
                var wheels = MapPackPictures.WheelLine;
                var full = w * texture.height / texture.width;
                var scale = Mathf.Max(1f, (pictureH - clear) / (wheels * full), (into + clear) / ((1f - wheels) * full));
                var tall = full * scale;
                var top = wheels * tall - (pictureH - clear);
                var wide = 1f / scale;
                picture.uvRect = new Rect(Mathf.Clamp(focusX - wide * 0.5f, 0f, 1f - wide), 1f - (top + boxH) / tall, wide, boxH / tall);
            }

            Fade(window, Base, 0f, boxH - fade, w, fade, unit);
            var foot = OverlayWidgets.Image(window, "Foot", Base, false, false);
            Put(foot.rectTransform, 0f, pictureH + into - 0.5f, w, h - pictureH - into + 1f, unit);
        }

        /// <summary>The one Altın sign, <paramref name="size"/> points across, in its own colours.</summary>
        public static RawImage Gold(Transform parent, string name, float x, float y, float size, float unit)
        {
            return Picture(parent, name, MapPackPictures.Gold, x, y, size, size, 0.5f, 0.5f, unit);
        }

        /// <summary>An icon (or the Altın sign, when <paramref name="icon"/> is null) and its value; returns where the next one starts.</summary>
        public static float Stat(Transform parent, string name, string icon, string text, UiTextStyle style, float x, float y, float h, float unit)
        {
            const float gap = 4f;
            var size = UiMetrics.IconRow;
            if (icon == null)
            {
                Gold(parent, name + "Icon", x, y + (h - size) * 0.5f, size, unit);
            }
            else
            {
                var image = UiGlass.Icon(parent, name + "Icon", icon, size, MapHudPalette.InkSecondary, unit);
                Put(image.rectTransform, x, y + (h - size) * 0.5f, size, size, unit);
            }

            var label = UiGlass.Label(parent, name, style, unit);
            label.text = text;
            var width = MapTextFit.Width(label, text) / unit + 1f;
            Put(label.rectTransform, x + size + gap, y, width, h, unit);
            return x + size + gap + width;
        }

        /// <summary>The width <see cref="Stat"/> would take.</summary>
        public static float StatWidth(Text probe, string text, UiTextStyle style, float unit)
        {
            probe.font = UiFonts.For(style.SemiBold);
            probe.fontSize = style.FontSize(unit);
            return UiMetrics.IconRow + 4f + MapTextFit.Width(probe, text) / unit + 1f;
        }

        /// <summary>The "Recommended" tag: cyan, the colour of what is picked out; returns its width.</summary>
        public static float Tag(Transform parent, string text, float x, float y, float unit)
        {
            var plate = OverlayWidgets.Image(parent, "PackTag", MapHudPalette.Cyan, false, false);
            UiShapes.Round(plate, UiShapes.Fill(), UiMetrics.RadiusBadge * unit);
            var label = UiGlass.Label(plate.transform, "Label", UiType.BadgeStrong, unit);
            label.color = MapHudPalette.Ground;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = text;
            OverlayWidgets.Stretch(label.rectTransform);
            var width = MapTextFit.Width(label, text) / unit + 16f;
            Put(plate.rectTransform, x, y, width, 20f, unit);
            return width;
        }

        /// <summary>"Badge" with its sign on dark glass, for the corner of a picture; it ends at <paramref name="right"/>.</summary>
        public static float BadgeTag(Transform parent, string text, float right, float y, float unit)
        {
            var plate = OverlayWidgets.Image(parent, "PackBadge", new Color(MapHudPalette.Ground.r, MapHudPalette.Ground.g, MapHudPalette.Ground.b, 0.92f), false, false);
            UiShapes.Round(plate, UiShapes.Fill(), UiMetrics.RadiusBadge * unit);
            var icon = UiGlass.Icon(plate.transform, "Icon", UiIcons.SpeedPremium, UiMetrics.IconInline, MapHudPalette.Cyan, unit);
            Put(icon.rectTransform, 6f, (20f - UiMetrics.IconInline) * 0.5f, UiMetrics.IconInline, UiMetrics.IconInline, unit);
            var label = UiGlass.Label(plate.transform, "Label", UiType.BadgeStrong, unit);
            label.text = text;
            var textW = MapTextFit.Width(label, text) / unit + 1f;
            Put(label.rectTransform, 6f + UiMetrics.IconInline + 4f, 0f, textW, 20f, unit);
            var width = 6f + UiMetrics.IconInline + 4f + textW + 7f;
            Put(plate.rectTransform, right - width, y, width, 20f, unit);
            return width;
        }

        /// <summary>One line at the label's size, stepping down to <paramref name="least"/> points; its box never cuts the letters' tops.</summary>
        public static void FitLine(Text label, float least, float unit)
        {
            FitLine(label, label.fontSize, least, unit);
        }

        /// <summary>The same from a size of its own: for a line that is written again and again.</summary>
        public static void FitLine(Text label, int most, float least, float unit)
        {
            MapTextFit.Line(label, label.text, most, Mathf.RoundToInt(least * unit));
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>A button with the store's price on it: amber for the one main offer, glass for the others.</summary>
        public static Button Price(Transform parent, string name, string text, bool main, float x, float y, float w, float h, float unit, Action onTap)
        {
            var button = main ? UiButtons.Primary(parent, name, unit) : UiButtons.Secondary(parent, name, unit);
            Put((RectTransform)button.transform, x, y, w, h, unit);
            var face = button.GetComponent<UiButtonFace>();
            face.FitTouch();
            face.Label.text = text;
            var pad = 4f * unit;
            face.Label.rectTransform.offsetMin = new Vector2(pad, 0f);
            face.Label.rectTransform.offsetMax = new Vector2(-pad, 0f);
            FitLine(face.Label, UiType.MinPoints, unit);
            if (onTap != null)
                button.onClick.AddListener(() => onTap());
            return button;
        }

        /// <summary>"Yours" where the price was: a pack is bought once.</summary>
        public static void OwnedPlate(Transform parent, float x, float y, float w, float h, float unit)
        {
            var plate = OverlayWidgets.Image(parent, "PackOwned", MapHudPalette.CyanFill, false, false);
            UiShapes.Round(plate, UiShapes.Fill(), UiMetrics.RadiusCard * unit);
            Put(plate.rectTransform, x, y, w, h, unit);
            var label = UiGlass.Label(plate.transform, "Label", UiType.CardTitleStrong, unit);
            label.color = MapHudPalette.Cyan;
            label.text = MapPackCopy.Line(LogistiCore.Localization.OpsContent.StoreOwned);
            const float icon = UiMetrics.IconRow;
            Put(label.rectTransform, 0f, 0f, w - icon - 18f, h, unit);
            FitLine(label, UiType.MinPoints, unit);
            var text = MapTextFit.Width(label, label.text) / unit + 1f;
            var from = (w - icon - 5f - text) * 0.5f;
            var check = UiGlass.Icon(plate.transform, "Icon", UiIcons.Check, icon, MapHudPalette.Cyan, unit);
            Put(check.rectTransform, from, (h - icon) * 0.5f, icon, icon, unit);
            Put(label.rectTransform, from + icon + 5f, 0f, text, h, unit);
        }

        /// <summary>Makes a whole card take a tap, with the soft press the job cards have.</summary>
        public static Button Tappable(RectTransform card, Image face, Action onTap)
        {
            var button = card.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = face;
            UiPressFeel.Add(button).Shrink(UiFeel.SoftPressScale);
            if (onTap != null)
                button.onClick.AddListener(() => onTap());
            return button;
        }
    }
}
