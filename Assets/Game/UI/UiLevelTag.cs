using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// "Opens at level 4": one small label for it on every screen (owner, 28 Dec), a lock and the words in the level's
    /// own cyan on a faint cyan plate, as the level badge at the top of the screen. It dresses a label the screen
    /// already has; the words stay the screen's, from the tables with the backend's level.
    /// </summary>
    public sealed class UiLevelTag
    {
        /// <summary>The words on the tag: the smallest size of the scale, SemiBold, so no screen has to make them smaller.</summary>
        public static readonly UiTextStyle Style = new UiTextStyle(12f, UiMetrics.BadgeHeight, true, MapHudPalette.Cyan);

        const float Pad = 6f;
        const float Before = Pad + UiMetrics.IconInline + UiMetrics.GapIcon;

        readonly Text _label;
        readonly Image _plate;
        readonly Image _line;
        readonly Image _lock;
        readonly Font _font;
        readonly int _fontSize;
        readonly Color _color;
        readonly TextAnchor _alignment;

        UiLevelTag(Text label)
        {
            _label = label;
            _font = label.font;
            _fontSize = label.fontSize;
            _color = label.color;
            _alignment = label.alignment;
            _plate = OverlayWidgets.Image(label.transform.parent, "LevelTag", MapHudPalette.CyanFill, false, false);
            _line = OverlayWidgets.Image(_plate.transform, "Line", MapHudPalette.CyanLine, false, false);
            OverlayWidgets.Stretch(_line.rectTransform);
            _lock = OverlayWidgets.Icon(_plate.transform, "Lock", UiIcons.Lock, MapHudPalette.Cyan);
            _lock.enabled = _lock.sprite != null;
            // Under the words, over what the words stood on.
            _plate.transform.SetSiblingIndex(label.transform.GetSiblingIndex());
            _plate.gameObject.SetActive(false);
        }

        /// <summary>A tag for <paramref name="label"/>, not shown yet: <see cref="Place"/> shows it, <see cref="Hide"/> gives the label back.</summary>
        public static UiLevelTag For(Text label) => new UiLevelTag(label);

        public bool Shown => _plate != null && _plate.gameObject.activeSelf;

        internal RectTransform Plate => _plate.rectTransform;

        /// <summary>What the plate adds to the width of its words, in units.</summary>
        public static float Extra(float unit) => (Before + Pad) * unit;

        /// <summary>How wide the tag is with <paramref name="text"/> whole.</summary>
        public float Width(string text, float unit)
        {
            Dress(unit);
            return MapTextFit.Width(_label, text) + 1f + Extra(unit);
        }

        /// <summary>
        /// Puts the tag <paramref name="x"/> from the parent's left, in the middle of a row <paramref name="top"/> below its top;
        /// at most <paramref name="most"/> wide. Returns its width.
        /// </summary>
        public float Place(string text, float x, float top, float row, float most, float unit)
        {
            var width = Mathf.Min(Width(text, unit), Mathf.Max(Extra(unit), most));
            var height = UiMetrics.BadgeHeight * unit;
            _plate.gameObject.SetActive(true);
            Box(_plate.rectTransform, x, top + (row - height) * 0.5f, width, height);
            UiShapes.Round(_plate, UiShapes.Fill(), UiMetrics.RadiusBadge * unit);
            UiShapes.Round(_line, UiShapes.Line(UiMetrics.RadiusBadge, UiMetrics.LineWidth), UiMetrics.RadiusBadge * unit);
            _line.fillCenter = false;
            var size = UiMetrics.IconInline * unit;
            Box(_lock.rectTransform, Pad * unit, (height - size) * 0.5f, size, size);
            Box(_label.rectTransform, x + Before * unit, top + (row - height) * 0.5f, width - Extra(unit), height);
            _label.horizontalOverflow = HorizontalWrapMode.Overflow;
            _label.verticalOverflow = VerticalWrapMode.Overflow;
            _label.text = MapTextFit.Width(_label, text) <= width - Extra(unit) ? text : MapManagementLayout.ClipLine(_label, text, width - Extra(unit));
            return width;
        }

        /// <summary>The label as the screen made it, without the tag; its place is the screen's again.</summary>
        public void Hide()
        {
            if (!Shown)
                return;
            _plate.gameObject.SetActive(false);
            _label.font = _font;
            _label.fontSize = _fontSize;
            _label.color = _color;
            _label.alignment = _alignment;
        }

        void Dress(float unit)
        {
            _label.font = UiFonts.For(Style.SemiBold);
            _label.fontStyle = FontStyle.Normal;
            _label.fontSize = Style.FontSize(unit);
            _label.color = Style.Color;
            _label.alignment = TextAnchor.MiddleLeft;
        }

        static void Box(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
