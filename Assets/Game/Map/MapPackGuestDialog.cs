using System;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Before a guest pays (STORE_PURCHASE_CONTRACT §8): the company does not follow to a new phone, and Altın cannot be
    /// restored. Linking the account first is the main button; buying as a guest stays one tap away. Closing buys nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapPackGuestDialog : MonoBehaviour
    {
        public const string ObjectName = "PackGuest";
        const float Pad = 16f;

        internal RectTransform Card { get; private set; }
        internal Button Link { get; private set; }
        internal Button Buy { get; private set; }
        internal Button CloseButton { get; private set; }

        /// <summary><paramref name="gold"/>: Altın is part of what is bought.</summary>
        public static MapPackGuestDialog Open(Transform anchor, bool gold, float screenWidth, float screenHeight, Action onLink, Action onBuy)
        {
            var old = Root(anchor)?.Find(ObjectName);
            if (old != null)
                old.GetComponent<MapPackGuestDialog>().Close();
            var root = Root(anchor);
            if (root == null)
                return null;
            var item = new GameObject(ObjectName, typeof(RectTransform));
            ShellWidgets.Mark(item);
            item.transform.SetParent(root, false);
            OverlayWidgets.Stretch((RectTransform)item.transform);
            var dialog = item.AddComponent<MapPackGuestDialog>();
            dialog.Build(gold, UiScale.Unit(screenHeight, Mathf.Max(0.0001f, MapHudLayout.CanvasScale(screenWidth, screenHeight))), onLink, onBuy);
            item.transform.SetAsLastSibling();
            return dialog;
        }

        static Transform Root(Transform anchor)
        {
            var canvas = anchor != null ? anchor.GetComponentInParent<Canvas>() : null;
            return canvas != null ? canvas.rootCanvas.transform : anchor;
        }

        void Build(bool gold, float unit, Action onLink, Action onBuy)
        {
            const float w = 400f;
            var veil = OverlayWidgets.Image(transform, "Veil", OverlayWidgets.Dim, false, true);
            OverlayWidgets.Stretch(veil.rectTransform);
            Card = UiGlass.Panel(transform, "Card", unit, out var fill);
            fill.color = OverlayWidgets.OpaqueCard;
            fill.raycastTarget = true;
            MapPanelCover.Mark(Card);
            UiPanelFade.Attach(Card.gameObject);
            var icon = UiGlass.Icon(Card, "Icon", UiIcons.Company, UiMetrics.IconTitle, MapHudPalette.Cyan, unit);
            MapPackWidgets.Put(icon.rectTransform, Pad, Pad, UiMetrics.IconTitle, UiMetrics.IconTitle, unit);
            CloseButton = UiButtons.Icon(Card, "Close", UiIcons.Close, unit);
            MapPackWidgets.Put((RectTransform)CloseButton.transform, w - 8f - UiMetrics.IconButtonBox, 8f, UiMetrics.IconButtonBox, UiMetrics.IconButtonBox, unit);
            CloseButton.GetComponent<UiButtonFace>().FitTouch();
            CloseButton.onClick.AddListener(Close);
            var titleX = Pad + UiMetrics.IconTitle + 8f;
            var title = UiGlass.Label(Card, "Title", UiType.PanelTitle, unit);
            title.text = MapPackCopy.Line(OpsContent.StoreGuestTitle);
            MapPackWidgets.Put(title.rectTransform, titleX, Pad, w - titleX - UiMetrics.IconButtonBox - 16f, 24f, unit);
            MapPackWidgets.FitLine(title, UiType.MinPoints, unit);
            var y = Pad + 32f;
            y = Paragraph("Body", OpsContent.StoreGuestBody, UiType.Body, UiType.Body.Color, y, w, unit) + 6f;
            if (gold)
                y = Paragraph("Gold", OpsContent.StoreGuestGold, UiType.CardTitleStrong, MapHudPalette.Warn, y, w, unit) + 6f;
            y += 8f;
            var half = (w - Pad * 2f - 10f) * 0.5f;
            Buy = UiButtons.Secondary(Card, "BuyAsGuest", unit);
            Place(Buy, OpsContent.StoreGuestBuy, Pad, y + (UiMetrics.PrimaryFace - UiMetrics.SecondaryHeight) * 0.5f, half, UiMetrics.SecondaryHeight, unit, onBuy);
            Link = UiButtons.Primary(Card, "LinkFirst", unit);
            Place(Link, OpsContent.StoreGuestLink, Pad + half + 10f, y, half, UiMetrics.PrimaryHeight, unit, onLink);
            Card.anchorMin = Card.anchorMax = Card.pivot = new Vector2(0.5f, 0.5f);
            Card.anchoredPosition = Vector2.zero;
            Card.sizeDelta = new Vector2(w * unit, (y + UiMetrics.PrimaryHeight + Pad) * unit);
        }

        float Paragraph(string name, string key, UiTextStyle style, Color ink, float y, float w, float unit)
        {
            var label = UiGlass.Label(Card, name, style, unit);
            label.color = ink;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = MapPackCopy.Line(key);
            MapPackWidgets.Put(label.rectTransform, Pad, y, w - Pad * 2f, 17f, unit);
            var h = Mathf.Ceil(label.preferredHeight / unit) + 2f;
            MapPackWidgets.Put(label.rectTransform, Pad, y, w - Pad * 2f, h, unit);
            return y + h;
        }

        void Place(Button button, string key, float x, float y, float w, float h, float unit, Action onTap)
        {
            MapPackWidgets.Put((RectTransform)button.transform, x, y, w, h, unit);
            var face = button.GetComponent<UiButtonFace>();
            face.FitTouch();
            face.Label.text = MapPackCopy.Line(key);
            MapPackWidgets.FitLine(face.Label, UiType.MinPoints, unit);
            button.onClick.AddListener(() =>
            {
                Close();
                onTap?.Invoke();
            });
        }

        public void Close()
        {
            gameObject.SetActive(false);
            transform.SetParent(null, false);
            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }
    }
}
