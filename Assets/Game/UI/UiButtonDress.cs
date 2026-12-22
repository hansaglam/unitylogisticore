using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Dresses a button that already exists as one of the guide's buttons (button system, approved 16 Dec): the amber
    /// primary (a 40 pt face on a 3 pt dark edge; pressed, the face drops onto the edge) or the glass secondary
    /// (36 pt, thin line), with an optional icon left of its label. The button keeps its own rect as the touch area
    /// and its own image as the tap target, now invisible; the visible face is centred in it. The owner sets the
    /// label's text and size, calls <see cref="Fit"/> with the canvas units per point and <see cref="Arrange"/> after
    /// the label is fitted. <see cref="UiButtons"/> builds new buttons; this is for a panel that keeps its buttons.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiButtonDress : MonoBehaviour
    {
        const float SidePad = 10f;
        const float IconGap = 5f;
        const float OffAlpha = 0.45f;

        Button _button;
        RectTransform _dress;
        CanvasGroup _group;
        string _icon = "";
        float _unit = -1f;
        bool _on = true;
        Color _ink = MapHudPalette.Ink;

        public UiButtonKind Kind { get; private set; }

        /// <summary>The visible plate; the label sits on it.</summary>
        public RectTransform Face { get; private set; }

        /// <summary>The amber face of a primary button; null on a secondary one.</summary>
        public UiVerticalGradient Gradient { get; private set; }

        /// <summary>The icon left of the label; null without one.</summary>
        public Image Icon { get; private set; }

        public Text Label { get; private set; }

        public static UiButtonDress Primary(Button button, Text label)
        {
            return Add(button, label, UiButtonKind.Primary, "");
        }

        public static UiButtonDress Secondary(Button button, Text label, string icon = "")
        {
            return Add(button, label, UiButtonKind.Secondary, icon);
        }

        static UiButtonDress Add(Button button, Text label, UiButtonKind kind, string icon)
        {
            var dress = button.gameObject.AddComponent<UiButtonDress>();
            dress.Kind = kind;
            dress._button = button;
            dress.Label = label;
            dress._icon = icon ?? "";
            // The button's own image only takes the tap from here on.
            var hit = button.targetGraphic as Image;
            if (hit != null)
            {
                hit.sprite = null;
                hit.color = OverlayWidgets.Clear;
            }

            button.transition = Selectable.Transition.None;
            return dress;
        }

        /// <summary>Builds the look at <paramref name="unit"/> canvas units per point; again only when the unit changed.</summary>
        public void Fit(float unit)
        {
            if (unit <= 0f || (_dress != null && Mathf.Approximately(unit, _unit)))
                return;
            _unit = unit;
            if (_dress != null)
            {
                // The label lives on the face: it comes out before the old look goes.
                if (Label != null)
                    Label.transform.SetParent(transform, false);
                var old = _dress.gameObject;
                old.SetActive(false);
                if (Application.isPlaying)
                    Destroy(old);
                else
                    DestroyImmediate(old);
            }

            Build();
            Show(_on);
        }

        /// <summary>
        /// The width (canvas units) the button needs to show its whole label at <paramref name="fontSize"/>, with its
        /// icon and side margins, at <paramref name="unit"/> canvas units per point.
        /// </summary>
        public float Need(float unit, int fontSize)
        {
            if (Label == null)
                return 0f;
            var keep = Label.fontSize;
            Label.fontSize = fontSize;
            var text = MapTextFit.Width(Label, Label.text);
            Label.fontSize = keep;
            var icon = string.IsNullOrEmpty(_icon) ? 0f : UiMetrics.IconRow + IconGap;
            return Mathf.Ceil(text) + 2f + (SidePad * 2f + icon) * unit;
        }

        /// <summary>
        /// A secondary button's state mark: <paramref name="icon"/> left of its label ("" for none) and the ink of both,
        /// e.g. the cyan tick of a chosen row's "Selected". The tap is unchanged.
        /// </summary>
        public void Mark(string icon, Color ink)
        {
            if (Kind != UiButtonKind.Secondary)
                return;
            icon = icon ?? "";
            _ink = ink;
            if (icon != _icon)
            {
                _icon = icon;
                if (Icon != null)
                {
                    var old = Icon.gameObject;
                    old.SetActive(false);
                    if (Application.isPlaying)
                        Destroy(old);
                    else
                        DestroyImmediate(old);
                    Icon = null;
                }

                if (Face != null && icon.Length > 0)
                    Icon = UiGlass.Icon(Face, "Icon", icon, UiMetrics.IconRow, ink, _unit);
            }

            if (Icon != null)
                Icon.color = ink;
            if (Label != null)
                Label.color = ink;
            Arrange();
        }

        /// <summary>The look of a button that takes no tap right now; the owner still sets <c>interactable</c>.</summary>
        public void Show(bool on)
        {
            _on = on;
            if (_group != null)
                _group.alpha = on ? 1f : OffAlpha;
        }

        /// <summary>
        /// Centres the icon and the label together on the face. Call after the label's text and size are set.
        /// </summary>
        public void Arrange()
        {
            if (Label == null || Face == null)
                return;
            var pad = SidePad * _unit;
            var label = Label.rectTransform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            if (Icon == null)
            {
                label.offsetMin = new Vector2(pad, 0f);
                label.offsetMax = new Vector2(-pad, 0f);
                return;
            }

            var size = UiMetrics.IconRow * _unit;
            var gap = IconGap * _unit;
            label.offsetMin = new Vector2(pad + size + gap, 0f);
            label.offsetMax = new Vector2(-pad, 0f);
            Label.alignment = TextAnchor.MiddleCenter;
            var room = Mathf.Max(0f, Face.rect.width - pad * 2f - size - gap);
            var text = Mathf.Min(room, MapTextFit.Width(Label, Label.text));
            var rect = Icon.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(pad + (room - text) * 0.5f, 0f);
        }

        void Build()
        {
            _dress = OverlayWidgets.Node(transform, "Dress");
            _dress.SetAsFirstSibling();
            var primary = Kind == UiButtonKind.Primary;
            var height = (primary ? UiMetrics.PrimaryHeight : UiMetrics.SecondaryHeight) * _unit;
            _dress.anchorMin = new Vector2(0f, 0.5f);
            _dress.anchorMax = new Vector2(1f, 0.5f);
            _dress.pivot = new Vector2(0.5f, 0.5f);
            _dress.sizeDelta = new Vector2(0f, height);
            _dress.anchoredPosition = Vector2.zero;
            _group = _dress.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            Gradient = null;
            Icon = null;
            var feel = UiPressFeel.Add(_button);
            if (primary)
            {
                var edge = UiGlass.Plate(_dress, "Edge", MapHudPalette.AmberEdge, UiMetrics.RadiusPrimary, _unit, false);
                TopStrip((RectTransform)edge.transform, UiMetrics.PrimaryFace * _unit, -UiMetrics.PrimaryEdge * _unit);
                var plate = UiGlass.Plate(_dress, "Face", Color.white, UiMetrics.RadiusPrimary, _unit, false);
                Face = (RectTransform)plate.transform;
                TopStrip(Face, UiMetrics.PrimaryFace * _unit, 0f);
                Gradient = plate.gameObject.AddComponent<UiVerticalGradient>();
                Gradient.Set(MapHudPalette.AmberTop, MapHudPalette.AmberBottom);
                var shine = UiGlass.TopLight(Face, MapHudPalette.AmberShine, UiMetrics.RadiusPrimary, _unit);
                shine.name = "Shine";
                if (feel != null)
                    feel.Drop(Face, UiMetrics.PrimaryEdge * _unit);
            }
            else
            {
                var plate = UiGlass.Plate(_dress, "Face", MapHudPalette.CardGlass, UiMetrics.RadiusCard, _unit, false);
                Face = (RectTransform)plate.transform;
                UiGlass.TopLight(Face, MapHudPalette.TopLight, UiMetrics.RadiusCard, _unit);
                UiGlass.Outline(Face, MapHudPalette.Line, UiMetrics.RadiusCard, UiMetrics.LineWidth, _unit);
                if (_icon.Length > 0)
                    Icon = UiGlass.Icon(Face, "Icon", _icon, UiMetrics.IconRow, _ink, _unit);
                if (feel != null)
                    feel.Shrink(UiFeel.SoftPressScale);
            }

            if (Label == null)
                return;
            Label.transform.SetParent(Face, false);
            Label.transform.SetAsLastSibling();
            Label.font = UiFonts.SemiBold;
            Label.fontStyle = FontStyle.Normal;
            Label.color = primary ? MapHudPalette.AmberInk : _ink;
            Arrange();
        }

        static void TopStrip(RectTransform rect, float height, float y)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, y);
        }
    }
}
