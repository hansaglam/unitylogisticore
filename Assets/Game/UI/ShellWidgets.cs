using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Shared uGUI pieces for the landscape shell screens. Decorative graphics do not take touches.
    /// </summary>
    public static class ShellWidgets
    {
        public readonly struct Column
        {
            public readonly RectTransform Viewport;
            public readonly RectTransform Content;
            public readonly VerticalLayoutGroup Layout;
            public readonly ScrollRect Scroll;
            public readonly RectMask2D Mask;
            public readonly ContentSizeFitter Fitter;

            public Column(
                RectTransform viewport,
                RectTransform content,
                VerticalLayoutGroup layout,
                ScrollRect scroll,
                RectMask2D mask,
                ContentSizeFitter fitter)
            {
                Viewport = viewport;
                Content = content;
                Layout = layout;
                Scroll = scroll;
                Mask = mask;
                Fitter = fitter;
            }
        }

        public static Font Builtin()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
                return font;

            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        public static Column ScrollColumn(Transform safe)
        {
            var viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            viewportObject.transform.SetParent(safe, false);
            Mark(viewportObject);
            var viewport = (RectTransform)viewportObject.transform;
            Stretch(viewport);
            var scroll = viewportObject.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 24f;
            var mask = viewportObject.GetComponent<RectMask2D>();
            mask.enabled = false;

            var contentObject = new GameObject("Column", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewport, false);
            Mark(contentObject);
            var content = (RectTransform)contentObject.transform;
            Stretch(content);
            var layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = contentObject.GetComponent<ContentSizeFitter>();
            fitter.enabled = false;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            return new Column(viewport, content, layout, scroll, mask, fitter);
        }

        public static void UseScroll(Column column, bool overflow)
        {
            column.Scroll.vertical = overflow;
            column.Scroll.horizontal = false;
            column.Mask.enabled = overflow;
            column.Fitter.enabled = overflow;
            if (overflow)
            {
                column.Content.anchorMin = new Vector2(0f, 1f);
                column.Content.anchorMax = new Vector2(1f, 1f);
                column.Content.pivot = new Vector2(0.5f, 1f);
                column.Content.anchoredPosition = Vector2.zero;
                column.Content.sizeDelta = new Vector2(0f, 0f);
            }
            else
            {
                Stretch(column.Content);
            }
        }

        public static RectTransform Overview(Transform parent, Font font, out Text status, out Text body)
        {
            var frameObject = new GameObject(
                "Overview",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(LayoutElement));
            frameObject.transform.SetParent(parent, false);
            Mark(frameObject);
            var face = frameObject.GetComponent<Image>();
            face.color = ShellPalette.Card;
            face.raycastTarget = false;
            var element = frameObject.GetComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            Surface((RectTransform)frameObject.transform, false, ShellPalette.Border);
            var inner = new GameObject("Inner", typeof(RectTransform), typeof(VerticalLayoutGroup));
            inner.transform.SetParent(frameObject.transform, false);
            Mark(inner);
            Stretch((RectTransform)inner.transform);
            var layout = inner.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.spacing = 14f;
            layout.padding = new RectOffset(28, 28, 28, 28);
            IconWell((RectTransform)inner.transform, UiIcons.Company, 112f);
            status = Text(inner.transform, "Status", font, FontStyle.Bold, ShellPalette.Text, TextAnchor.MiddleCenter);
            var rule = Rule(inner.transform, 128f);
            rule.GetComponent<Image>().color = new Color(ShellPalette.Accent.r, ShellPalette.Accent.g, ShellPalette.Accent.b, 0.78f);
            body = Text(inner.transform, "Body", font, FontStyle.Normal, ShellPalette.TextMuted, TextAnchor.MiddleCenter);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.alignment = TextAnchor.MiddleCenter;
            return (RectTransform)frameObject.transform;
        }

        public static Button ActionBar(Transform parent, string name, Font font, string icon, out Text label)
        {
            var button = Face(parent, name, ShellPalette.Action, out var root);
            var colors = button.colors;
            colors.normalColor = ShellPalette.Action;
            colors.highlightedColor = ShellPalette.Highlighted;
            colors.pressedColor = ShellPalette.Pressed;
            colors.selectedColor = ShellPalette.Highlighted;
            button.colors = colors;
            Surface(root, true, ShellPalette.BorderStrong);
            var cluster = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            cluster.childAlignment = TextAnchor.MiddleCenter;
            cluster.childControlWidth = true;
            cluster.childControlHeight = true;
            cluster.childForceExpandWidth = false;
            cluster.childForceExpandHeight = false;
            cluster.spacing = 14f;
            var glyph = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            glyph.transform.SetParent(root, false);
            Mark(glyph);
            var glyphImage = glyph.GetComponent<Image>();
            glyphImage.sprite = UiIcons.Get(icon);
            glyphImage.preserveAspect = true;
            glyphImage.color = ShellPalette.Accent;
            glyphImage.raycastTarget = false;
            var glyphElement = glyph.GetComponent<LayoutElement>();
            glyphElement.preferredWidth = 48f;
            glyphElement.preferredHeight = 48f;
            glyphElement.minWidth = 48f;
            glyphElement.minHeight = 48f;
            glyphElement.flexibleWidth = 0f;
            glyphElement.flexibleHeight = 0f;
            glyphElement.ignoreLayout = false;
            label = Text(root, "Label", font, FontStyle.Bold, ShellPalette.Text, TextAnchor.MiddleCenter);
            var labelElement = label.GetComponent<LayoutElement>();
            labelElement.flexibleWidth = 0f;
            labelElement.ignoreLayout = false;
            return button;
        }

        /// <summary>
        /// A full-width row whose children sit side by side at their preferred widths.
        /// </summary>
        public static RectTransform HorizontalBand(Transform parent, string name, float spacing)
        {
            var band = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            band.transform.SetParent(parent, false);
            Mark(band);
            var layout = band.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            layout.spacing = spacing;
            band.GetComponent<LayoutElement>().flexibleWidth = 1f;
            return (RectTransform)band.transform;
        }

        /// <summary>
        /// Fixes one box's width so a <see cref="HorizontalBand"/> lays it out at exactly that width.
        /// </summary>
        public static void SetWidth(LayoutElement element, float canvasWidth)
        {
            if (element == null)
                return;

            element.minWidth = canvasWidth;
            element.preferredWidth = canvasWidth;
            element.flexibleWidth = 0f;
        }

        /// <summary>
        /// Points the shell's canvas at the shared landscape reference (1920×1080, match 0.5),
        /// the same one the map and the tab bar use. Scenes saved with the portrait reference are corrected at play.
        /// </summary>
        public static void UseLandscapeReference(Component shell)
        {
            if (shell == null)
                return;

            var scaler = shell.GetComponentInParent<CanvasScaler>();
            if (scaler == null)
                return;

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ShellFrameLayout.ReferenceWidth, ShellFrameLayout.ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = ShellFrameLayout.Match;
        }

        /// <summary>
        /// Insets the column viewport inside the safe rect so it fills only the frame between the bars.
        /// </summary>
        public static void FitFrame(Column column, Rect safeArea, float screenWidth, float screenHeight, Rect frame, float canvasScale)
        {
            if (column.Viewport == null)
                return;

            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight))
                : safeArea;
            var scale = canvasScale < 0.0001f ? 1f : canvasScale;
            column.Viewport.anchorMin = Vector2.zero;
            column.Viewport.anchorMax = Vector2.one;
            column.Viewport.offsetMin = new Vector2(0f, Mathf.Max(0f, frame.yMin - safe.yMin) / scale);
            column.Viewport.offsetMax = new Vector2(0f, -Mathf.Max(0f, safe.yMax - frame.yMax) / scale);
        }

        public static void SetLine(Text text, int size, int lines)
        {
            if (text == null)
                return;

            text.fontSize = size;
            text.resizeTextForBestFit = false;
            var element = text.GetComponent<LayoutElement>();
            if (element == null)
                return;

            var height = size * Mathf.Max(1, lines) + 4f;
            element.minHeight = height;
            element.preferredHeight = height;
            element.flexibleHeight = 0f;
        }

        public static void SetBox(LayoutElement element, float canvasHeight)
        {
            if (element == null)
                return;

            element.minHeight = canvasHeight;
            element.preferredHeight = canvasHeight;
            element.flexibleHeight = 0f;
            element.flexibleWidth = 1f;
        }

        static Button Face(Transform parent, string name, Color face, out RectTransform root)
        {
            var buttonObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button),
                typeof(LayoutElement));
            buttonObject.transform.SetParent(parent, false);
            Mark(buttonObject);
            root = (RectTransform)buttonObject.transform;
            var image = buttonObject.GetComponent<Image>();
            image.color = Color.white;
            image.raycastTarget = true;
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = face;
            colors.highlightedColor = ShellPalette.Highlighted;
            colors.pressedColor = ShellPalette.Pressed;
            colors.selectedColor = ShellPalette.Highlighted;
            colors.disabledColor = face;
            colors.fadeDuration = 0.08f;
            colors.colorMultiplier = 1f;
            button.colors = colors;
            var element = buttonObject.GetComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            return button;
        }

        /// <summary>
        /// A square well with one Material Symbols icon in it.
        /// </summary>
        static void IconWell(RectTransform parent, string icon, float preferredHeight)
        {
            var host = new GameObject("Motif", typeof(RectTransform), typeof(LayoutElement));
            host.transform.SetParent(parent, false);
            Mark(host);
            var element = host.GetComponent<LayoutElement>();
            element.preferredWidth = ShellTypography.Motif;
            element.minWidth = ShellTypography.Motif;
            element.flexibleWidth = 0f;
            if (preferredHeight > 0f)
            {
                element.preferredHeight = preferredHeight;
                element.minHeight = preferredHeight;
                element.flexibleHeight = 0f;
            }

            var rect = (RectTransform)host.transform;
            var well = new GameObject("Well", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            well.transform.SetParent(rect, false);
            Mark(well);
            Stretch((RectTransform)well.transform);
            var wellImage = well.GetComponent<Image>();
            wellImage.color = ShellPalette.Well;
            wellImage.raycastTarget = false;
            Glyph(rect, "Icon", icon, ShellPalette.Accent, 0.62f);
        }

        /// <summary>
        /// A Material Symbols icon centred in its parent at the given share of the parent's size.
        /// </summary>
        static Image Glyph(RectTransform parent, string name, string icon, Color color, float share)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.transform.SetParent(parent, false);
            Mark(item);
            var rect = (RectTransform)item.transform;
            var inset = (1f - share) * 0.5f;
            rect.anchorMin = new Vector2(inset, inset);
            rect.anchorMax = new Vector2(1f - inset, 1f - inset);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = item.GetComponent<Image>();
            image.sprite = UiIcons.Get(icon);
            image.preserveAspect = true;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Surface(RectTransform root, bool primary, Color side)
        {
            Plate(root, primary ? Lift(ShellPalette.CardRaised, 0.035f) : Lift(ShellPalette.Card, 0.03f), 8f);
            Edge(root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 2f), primary ? ShellPalette.BorderStrong : new Color(1f, 1f, 1f, 0.10f));
            Edge(root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), ShellPalette.EdgeShadow);
            Edge(root, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(primary ? 5f : 2f, 0f), primary ? ShellPalette.Accent : side);
            Edge(root, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(2f, 0f), side);
        }

        static void Plate(RectTransform root, Color color, float inset)
        {
            var item = new GameObject("Plate", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            item.transform.SetParent(root, false);
            Mark(item);
            var rect = (RectTransform)item.transform;
            Stretch(rect);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            item.GetComponent<LayoutElement>().ignoreLayout = true;
        }

        static Color Lift(Color color, float amount)
        {
            return new Color(
                Mathf.Clamp01(color.r + amount),
                Mathf.Clamp01(color.g + amount),
                Mathf.Clamp01(color.b + amount),
                1f);
        }

        static void Edge(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Color color)
        {
            var item = new GameObject("Edge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.transform.SetParent(parent, false);
            Mark(item);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            var element = item.AddComponent<LayoutElement>();
            element.ignoreLayout = true;
        }

        public static Text Text(Transform parent, string name, Font font, FontStyle style, Color color, TextAnchor anchor)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(LayoutElement));
            item.transform.SetParent(parent, false);
            Mark(item);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = style;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.resizeTextForBestFit = false;
            text.raycastTarget = false;
            text.text = string.Empty;
            var element = item.GetComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            return text;
        }

        public static RectTransform Rule(Transform parent, float width = 0f)
        {
            var item = new GameObject("Rule", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            item.transform.SetParent(parent, false);
            Mark(item);
            var image = item.GetComponent<Image>();
            image.color = ShellPalette.Rule;
            image.raycastTarget = false;
            var element = item.GetComponent<LayoutElement>();
            element.minHeight = ShellTypography.Rule;
            element.preferredHeight = ShellTypography.Rule;
            element.flexibleHeight = 0f;
            if (width > 0f)
            {
                element.preferredWidth = width;
                element.minWidth = width;
                element.flexibleWidth = 0f;
            }
            else
            {
                element.flexibleWidth = 1f;
            }

            return (RectTransform)item.transform;
        }

        public static RectTransform Notice(Transform parent, Font font, out Text body)
        {
            var frame = new GameObject(
                "Notice",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(HorizontalLayoutGroup),
                typeof(LayoutElement));
            frame.transform.SetParent(parent, false);
            Mark(frame);
            var image = frame.GetComponent<Image>();
            image.color = ShellPalette.NoticeFill;
            image.raycastTarget = false;
            var layout = frame.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.spacing = 14f;
            layout.padding = new RectOffset(18, 18, 16, 16);
            var element = frame.GetComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            var pip = new GameObject("Pip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            pip.transform.SetParent(frame.transform, false);
            Mark(pip);
            var pipImage = pip.GetComponent<Image>();
            pipImage.color = ShellPalette.AccentQuiet;
            pipImage.raycastTarget = false;
            var pipElement = pip.GetComponent<LayoutElement>();
            pipElement.preferredWidth = 10f;
            pipElement.preferredHeight = 10f;
            pipElement.minWidth = 10f;
            pipElement.minHeight = 10f;
            pipElement.flexibleWidth = 0f;
            pipElement.flexibleHeight = 0f;
            body = Text(frame.transform, "Body", font, FontStyle.Normal, ShellPalette.TextMuted, TextAnchor.MiddleLeft);
            body.GetComponent<LayoutElement>().flexibleWidth = 1f;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            return (RectTransform)frame.transform;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        public static void Mark(GameObject item)
        {
            item.hideFlags = HideFlags.DontSave;
        }
    }
}
