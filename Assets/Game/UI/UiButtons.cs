using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Builds the four button kinds of the art direction guide (button system, approved 16 Dec):
    /// <list type="bullet">
    /// <item>Primary: amber, a 40 pt face on a 3 pt dark edge; pressed, the face drops onto the edge. At most one per panel or screen.</item>
    /// <item>Secondary: flat card-coloured glass, 36 pt, thin line.</item>
    /// <item>Link: cyan text with no plate ("Tüm işler ›").</item>
    /// <item>Icon: a 30 pt glass box with a 20 pt icon (close, settings, map buttons).</item>
    /// </list>
    /// Every one takes touches on at least 44 × 44 pt. States live on <see cref="UiButtonFace"/>, the press on
    /// <see cref="UiPressFeel"/>. Sizes are asked in <c>unit</c>: canvas units per design point
    /// (<see cref="UiScale.Unit"/>). The caller sets the label text from the string tables and the width.
    /// </summary>
    public static class UiButtons
    {
        const float ReasonGap = 4f;
        const float ButtonShadowStrength = 0.9f;

        public static Button Primary(Transform parent, string name, float unit)
        {
            var face = Root(parent, name, UiButtonKind.Primary, unit, out var button);
            var root = (RectTransform)button.transform;
            root.sizeDelta = new Vector2(root.sizeDelta.x, UiMetrics.PrimaryHeight * unit);

            var shadow = MapHudPalette.Shadow;
            shadow.a *= ButtonShadowStrength;
            face.Shadow = UiGlass.Shadow(root, UiMetrics.RadiusPrimary, UiShapes.ButtonShadowOffset, UiShapes.ButtonShadowBlur, shadow, unit);

            face.Edge = UiGlass.Plate(root, "Edge", MapHudPalette.AmberEdge, UiMetrics.RadiusPrimary, unit, false);
            TopStrip((RectTransform)face.Edge.transform, UiMetrics.PrimaryFace * unit, -UiMetrics.PrimaryEdge * unit);

            face.Plate = UiGlass.Plate(root, "Face", Color.white, UiMetrics.RadiusPrimary, unit, false);
            face.Face = (RectTransform)face.Plate.transform;
            TopStrip(face.Face, UiMetrics.PrimaryFace * unit, 0f);
            face.Gradient = face.Plate.gameObject.AddComponent<UiVerticalGradient>();
            face.Gradient.Set(MapHudPalette.AmberTop, MapHudPalette.AmberBottom);

            face.Shine = UiGlass.TopLight(face.Face, MapHudPalette.AmberShine, UiMetrics.RadiusPrimary, unit);
            face.Shine.name = "Shine";
            face.DisabledLine = UiGlass.Outline(face.Face, MapHudPalette.LineQuiet, UiMetrics.RadiusPrimary, UiMetrics.LineWidth, unit);
            face.DisabledLine.enabled = false;

            AddLabel(face, face.Face, UiType.ButtonPrimary, unit);
            AddSpinner(face, face.Face, UiType.ButtonPrimary.Size, MapHudPalette.AmberInk, unit);
            AddReason(face, root, unit);

            button.targetGraphic = face.Plate;
            face.Feel = UiPressFeel.Add(button).Drop(face.Face, UiMetrics.PrimaryEdge * unit);
            face.FitTouch();
            return button;
        }

        /// <summary>
        /// A secondary button. <paramref name="irreversible"/> marks work that cannot be undone
        /// ("Kalıcı olarak sil"): its text and line turn warning pink.
        /// </summary>
        public static Button Secondary(Transform parent, string name, float unit, bool irreversible = false)
        {
            var face = Root(parent, name, UiButtonKind.Secondary, unit, out var button);
            var root = (RectTransform)button.transform;
            root.sizeDelta = new Vector2(root.sizeDelta.x, UiMetrics.SecondaryHeight * unit);

            face.Plate = UiGlass.Plate(root, "Face", MapHudPalette.CardGlass, UiMetrics.RadiusCard, unit, false);
            face.Face = (RectTransform)face.Plate.transform;
            face.Group = face.Plate.gameObject.AddComponent<CanvasGroup>();
            face.Group.blocksRaycasts = false;
            UiGlass.TopLight(face.Face, MapHudPalette.TopLight, UiMetrics.RadiusCard, unit);
            UiGlass.Outline(face.Face, irreversible ? MapHudPalette.WarnLine : MapHudPalette.Line, UiMetrics.RadiusCard, UiMetrics.LineWidth, unit);

            AddLabel(face, face.Face, UiType.ButtonSecondary, unit);
            if (irreversible)
            {
                face.LabelColor = MapHudPalette.Warn;
                face.Label.color = MapHudPalette.Warn;
            }

            AddSpinner(face, face.Face, UiType.ButtonSecondary.Size, MapHudPalette.InkSecondary, unit);
            AddReason(face, root, unit);

            button.targetGraphic = face.Plate;
            face.Feel = UiPressFeel.Add(button).Shrink(UiFeel.SoftPressScale);
            face.FitTouch();
            return button;
        }

        /// <summary>A text button: cyan SemiBold text, no plate. The caller writes the "›" into the label.</summary>
        public static Button Link(Transform parent, string name, float unit)
        {
            var face = Root(parent, name, UiButtonKind.Link, unit, out var button);
            var root = (RectTransform)button.transform;
            root.sizeDelta = new Vector2(root.sizeDelta.x, UiType.Link.LineHeight(unit));

            AddLabel(face, root, UiType.Link, unit);
            AddSpinner(face, root, UiType.Link.Size, MapHudPalette.Cyan, unit);

            button.targetGraphic = face.Label;
            face.Feel = UiPressFeel.Add(button).Shrink(UiFeel.SoftPressScale);
            face.FitTouch();
            return button;
        }

        /// <summary>An icon button: 30 pt glass box, 20 pt icon in the text colour, 44 pt touch area.</summary>
        public static Button Icon(Transform parent, string name, string icon, float unit)
        {
            var face = Root(parent, name, UiButtonKind.Icon, unit, out var button);
            var root = (RectTransform)button.transform;
            root.sizeDelta = new Vector2(UiMetrics.IconButtonBox * unit, UiMetrics.IconButtonBox * unit);

            face.Plate = UiGlass.Plate(root, "Face", MapHudPalette.CardGlass, UiMetrics.RadiusIconButton, unit, false);
            face.Face = (RectTransform)face.Plate.transform;
            face.Group = face.Plate.gameObject.AddComponent<CanvasGroup>();
            face.Group.blocksRaycasts = false;
            UiGlass.Outline(face.Face, MapHudPalette.Line, UiMetrics.RadiusIconButton, UiMetrics.LineWidth, unit);

            face.Icon = UiGlass.Icon(face.Face, "Icon", icon, UiMetrics.IconNav, MapHudPalette.Ink, unit);
            AddSpinner(face, face.Face, UiMetrics.IconRow, MapHudPalette.Ink, unit);

            button.targetGraphic = face.Plate;
            face.Feel = UiPressFeel.Add(button);
            face.FitTouch();
            return button;
        }

        /// <summary>The size of the area that takes a button's touches, in canvas units.</summary>
        internal static Vector2 TouchSize(Button button)
        {
            var face = button.GetComponent<UiButtonFace>();
            face.FitTouch();
            return ((RectTransform)button.transform).rect.size + face.Hit.sizeDelta;
        }

        static UiButtonFace Root(Transform parent, string name, UiButtonKind kind, float unit, out Button button)
        {
            var root = OverlayWidgets.Node(parent, name);
            button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            var face = root.gameObject.AddComponent<UiButtonFace>();
            face.Kind = kind;
            face.Unit = unit;
            face.Button = button;

            // The only thing that takes the touch: invisible, and at least 44 pt each way.
            var hit = OverlayWidgets.Image(root, "Hit", OverlayWidgets.Clear, false, true);
            face.Hit = (RectTransform)hit.transform;
            OverlayWidgets.Stretch(face.Hit);
            return face;
        }

        static void TopStrip(RectTransform rect, float height, float y)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, y);
        }

        static void AddLabel(UiButtonFace face, Transform parent, UiTextStyle style, float unit)
        {
            var label = UiGlass.Label(parent, "Text", style, unit);
            label.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(label.rectTransform);
            face.Label = label;
            face.LabelStyle = style;
            face.LabelColor = style.Color;
        }

        static void AddSpinner(UiButtonFace face, Transform parent, float sizePoints, Color color, float unit)
        {
            var image = UiGlass.Icon(parent, "Spinner", UiIcons.Spinner, sizePoints, color, unit);
            face.Spinner = image.gameObject.AddComponent<UiSpinner>();
            image.gameObject.SetActive(false);
        }

        static void AddReason(UiButtonFace face, RectTransform root, float unit)
        {
            var reason = UiGlass.Label(root, "Reason", UiType.Reason, unit);
            reason.alignment = TextAnchor.UpperCenter;
            reason.horizontalOverflow = HorizontalWrapMode.Wrap;
            var rect = reason.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, UiType.Reason.LineHeight(unit));
            rect.anchoredPosition = new Vector2(0f, -ReasonGap * unit);
            reason.gameObject.SetActive(false);
            face.Reason = reason;
        }
    }
}
