using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Small builders shared by the full-screen overlays (reward popup, first-run guide): plain images,
    /// labels and buttons created at play, never saved into a scene, placed from screen-pixel rects.
    /// </summary>
    internal static class OverlayWidgets
    {
        public static readonly Color Dim = new Color(0.005f, 0.012f, 0.022f, 0.72f);

        /// <summary>
        /// İ9 (owner, 21 Dec): the background behind a full-screen panel or dialog is dark and opaque, so the map and
        /// its city names never show through. It is the palette's screen ground (<see cref="MapHudPalette.Ground"/>,
        /// alpha 1), not a new colour. The first-run guide keeps <see cref="Dim"/>: it must show the tab it points at.
        /// </summary>
        public static readonly Color PanelBackdrop = MapHudPalette.Ground;
        public static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        /// <summary>
        /// A panel or dialog card's fill: the panel glass colour made opaque (owner's rule: panels are opaque), so no
        /// map label, marker or event icon shows through it (as Settings' card).
        /// </summary>
        public static readonly Color OpaqueCard = new Color(MapHudPalette.Glass.r, MapHudPalette.Glass.g, MapHudPalette.Glass.b, 1f);

        public static RectTransform Node(Transform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform));
            ShellWidgets.Mark(item);
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        public static Image Image(Transform parent, string name, Color color, bool rounded, bool raycast)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ShellWidgets.Mark(item);
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            if (rounded)
            {
                image.sprite = MapHudGlyphs.Rounded();
                image.type = UnityEngine.UI.Image.Type.Sliced;
            }

            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Image Icon(Transform parent, string name, string icon, Color color)
        {
            var image = Image(parent, name, color, false, false);
            image.sprite = UiIcons.Get(icon);
            image.preserveAspect = true;
            return image;
        }

        public static Text Label(Transform parent, string name, Font font, FontStyle style, Color color, TextAnchor anchor)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            ShellWidgets.Mark(item);
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = style;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = string.Empty;
            return text;
        }

        public static Button Button(Transform parent, string name, Font font, Color face, Color ink, out Text label)
        {
            var image = Image(parent, name, face, true, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.92f);
            colors.pressedColor = new Color(0.78f, 0.86f, 0.9f, 1f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
            button.colors = colors;
            label = Label(image.transform, "Text", font, FontStyle.Bold, ink, TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(label.rectTransform);
            return button;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Places <paramref name="rect"/> at a screen-pixel rect, relative to a full-screen parent.</summary>
        public static void Place(RectTransform rect, Rect screen, float scale)
        {
            if (rect == null)
                return;

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(screen.x / scale, screen.y / scale);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, screen.width / scale), Mathf.Max(0f, screen.height / scale));
        }

        /// <summary>Places a child of a card at a screen-pixel rect, relative to the card's screen rect.</summary>
        public static void PlaceIn(RectTransform rect, Rect card, Rect screen, float scale)
        {
            if (rect == null)
                return;

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2((screen.x - card.x) / scale, (screen.y - card.y) / scale);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, screen.width / scale), Mathf.Max(0f, screen.height / scale));
        }

        /// <summary>Places a card centred on its screen rect so it can scale about its middle.</summary>
        public static void PlaceCentered(RectTransform rect, Rect screen, float scale)
        {
            if (rect == null)
                return;

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(screen.center.x / scale, screen.center.y / scale);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, screen.width / scale), Mathf.Max(0f, screen.height / scale));
        }

        public static string Format(string template, string value)
        {
            if (string.IsNullOrEmpty(template))
                return string.Empty;
            return template.Replace("{0}", value ?? string.Empty);
        }

        public static string Format(string template, string first, string second)
        {
            if (string.IsNullOrEmpty(template))
                return string.Empty;
            return template.Replace("{0}", first ?? string.Empty).Replace("{1}", second ?? string.Empty);
        }
    }
}
