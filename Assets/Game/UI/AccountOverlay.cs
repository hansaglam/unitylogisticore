using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Shared frame of the İ7 account overlays (sign-in panel, delete-account dialog): a dimmed full-screen
    /// backdrop that swallows taps, a child fitted to the safe area, and a centred landscape card in it. Every
    /// position is an anchor fraction of the card, so it fits any landscape screen; labels use best fit with the
    /// readable minimum (<see cref="MapTopHud.MinReadableFont"/>).
    /// </summary>
    internal static class AccountOverlay
    {
        internal static readonly Color Card = new Color(0.035f, 0.075f, 0.11f, 0.98f);
        internal static readonly Color Face = new Color(0.07f, 0.13f, 0.18f, 1f);
        internal static readonly Color Danger = new Color(0.78f, 0.22f, 0.2f, 1f);
        internal const int MaxFont = 40;

        /// <summary>Builds the backdrop on <paramref name="root"/> (full stretch) and returns the card.</summary>
        internal static RectTransform Frame(RectTransform root, string cardName, Vector2 min, Vector2 max)
        {
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            var backdrop = root.GetComponent<Image>();
            backdrop.color = OverlayWidgets.PanelBackdrop;
            backdrop.raycastTarget = true;

            var safe = OverlayWidgets.Node(root, "Safe");
            OverlayWidgets.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaRect>();

            var card = OverlayWidgets.Image(safe, cardName, Card, true, true).rectTransform;
            card.anchorMin = min;
            card.anchorMax = max;
            card.offsetMin = Vector2.zero;
            card.offsetMax = Vector2.zero;
            MapPanelCover.Mark(card);
            return card;
        }

        /// <summary>A best-fit label spanning the card's anchor band.</summary>
        internal static Text Label(RectTransform card, string name, Font font, FontStyle style, Color color, TextAnchor anchor,
            float xMin, float yMin, float xMax, float yMax)
        {
            var text = OverlayWidgets.Label(card, name, font, style, color, anchor);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = MapTopHud.MinReadableFont;
            text.resizeTextMaxSize = MaxFont;
            Band(text.rectTransform, xMin, yMin, xMax, yMax);
            return text;
        }

        /// <summary>A rounded button with a Material Symbols icon on the left and a best-fit label.</summary>
        internal static Button Button(RectTransform card, string name, Font font, string icon, Color face,
            float xMin, float yMin, float xMax, float yMax, out Text label)
        {
            var button = OverlayWidgets.Button(card, name, font, face, MapHudPalette.Text, out label);
            Band((RectTransform)button.transform, xMin, yMin, xMax, yMax);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = MapTopHud.MinReadableFont;
            label.resizeTextMaxSize = MaxFont;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            var labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0.18f, 0.1f);
            labelRect.anchorMax = new Vector2(0.96f, 0.9f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            if (!string.IsNullOrEmpty(icon))
            {
                var glyph = OverlayWidgets.Icon(button.transform, "Icon", icon, MapHudPalette.Text);
                Band(glyph.rectTransform, 0.04f, 0.2f, 0.15f, 0.8f);
            }

            return button;
        }

        internal static void Band(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Finds <typeparamref name="T"/> named <paramref name="name"/> on the root canvas above <paramref name="anchor"/>, or creates it inactive.</summary>
        internal static T FindOrCreate<T>(Transform anchor, string name) where T : Component
        {
            if (anchor == null)
                return null;
            var canvas = anchor.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : anchor.root;
            var existing = root.Find(name);
            if (existing != null && existing.TryGetComponent<T>(out var found))
                return found;

            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(root, false);
            item.SetActive(false);
            return item.AddComponent<T>();
        }
    }
}
