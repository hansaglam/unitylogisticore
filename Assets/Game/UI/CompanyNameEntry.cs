using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The one line a company's name is typed into: the glass field with its icon, used by the first setup
    /// (<see cref="CompanyNamePanel"/>) and by the change of name (<see cref="CompanyRenameDialog"/>).
    /// </summary>
    internal sealed class CompanyNameEntry
    {
        public const float Height = UiMetrics.SecondaryHeight;
        const float Edge = 8f;

        public RectTransform Root { get; private set; }
        public InputField Field { get; private set; }
        public Text Text { get; private set; }
        public Text Hint { get; private set; }
        RectTransform _icon;

        /// <summary>
        /// The field's typing bound: well above the backend's 20 code points (so its own reason shows) and far below
        /// its 512-byte request bound. Not a rule: the backend decides what a valid name is.
        /// </summary>
        public const int CharacterLimit = 64;

        public static CompanyNameEntry Build(Transform parent, string name, float unit)
        {
            var entry = new CompanyNameEntry { Root = UiGlass.Card(parent, name, unit, out var fill) };
            fill.raycastTarget = true;
            entry.Text = UiGlass.Label(entry.Root, "Text", UiType.Body, unit);
            entry.Text.horizontalOverflow = HorizontalWrapMode.Overflow;
            entry.Hint = UiGlass.Label(entry.Root, "Hint", UiType.Body, unit);
            entry.Hint.color = MapHudPalette.InkMuted;
            entry._icon = (RectTransform)UiGlass.Icon(entry.Root, "Icon", UiIcons.Company, UiMetrics.IconRow, MapHudPalette.InkMuted, unit).transform;
            entry._icon.anchorMin = entry._icon.anchorMax = entry._icon.pivot = new Vector2(0f, 0.5f);
            var field = entry.Root.gameObject.AddComponent<InputField>();
            field.targetGraphic = fill;
            field.textComponent = entry.Text;
            field.placeholder = entry.Hint;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = CharacterLimit;
            field.contentType = InputField.ContentType.Standard;
            field.keyboardType = TouchScreenKeyboardType.Default;
            field.customCaretColor = true;
            field.caretColor = MapHudPalette.Cyan;
            field.caretWidth = 2;
            entry.Field = field;
            entry.Fit(unit);
            return entry;
        }

        /// <summary>The words and the icon at the layout's unit.</summary>
        public void Fit(float unit)
        {
            Text.fontSize = Hint.fontSize = UiType.Body.FontSize(unit);
            _icon.sizeDelta = Vector2.one * (UiMetrics.IconRow * unit);
            _icon.anchoredPosition = new Vector2(Edge * 1.5f * unit, 0f);
            Inset(Text.rectTransform, unit);
            Inset(Hint.rectTransform, unit);
        }

        static void Inset(RectTransform rect, float unit)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2((Edge * 2.5f + UiMetrics.IconRow) * unit, 0f);
            rect.offsetMax = new Vector2(-Edge * 1.5f * unit, 0f);
        }
    }
}
