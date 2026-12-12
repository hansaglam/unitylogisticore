using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Text fitting rules of the map panels (owner feedback on İ4): a line never breaks inside a word. A one-line
    /// label keeps its size and ends with "…" when it is too long (<see cref="MapManagementLayout.ClipLine(Text, string, float)"/>,
    /// as the rest of the UI does); a title may first step down a little (never below <c>minSize</c>). A wrapped label
    /// steps down until its longest word fits the width, so Unity never has to cut a word, and falls back to one
    /// clipped line when even <c>minSize</c> is too big. Measured with the label's own font; layout time only.
    /// </summary>
    public static class MapTextFit
    {
        /// <summary>One line at <paramref name="size"/>, stepping down to <paramref name="minSize"/>, then "…".</summary>
        public static void Line(Text label, string text, int size, int minSize)
        {
            if (label == null)
                return;
            text = text ?? "";
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            var width = label.rectTransform.rect.width;
            label.fontSize = size;
            label.text = text;
            if (label.font == null || width <= 8f || text.Length == 0)
                return;
            for (var s = size; s >= Mathf.Min(size, minSize); s--)
            {
                label.fontSize = s;
                if (Width(label, text) <= width)
                    return;
            }

            label.text = MapManagementLayout.ClipLine(label, text, width);
        }

        /// <summary>
        /// Wrapped at word boundaries at <paramref name="size"/>, stepping down until the longest word fits; when even
        /// <paramref name="minSize"/> cannot hold it, one clipped line. Returns the label's preferred height.
        /// </summary>
        public static float Words(Text label, string text, int size, int minSize)
        {
            if (label == null)
                return 0f;
            text = text ?? "";
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.fontSize = size;
            label.text = text;
            var width = label.rectTransform.rect.width;
            if (label.font == null || width <= 8f || text.Length == 0)
                return label.preferredHeight;
            for (var s = size; s >= Mathf.Min(size, minSize); s--)
            {
                label.fontSize = s;
                if (LongestWord(label, text) <= width)
                    return label.preferredHeight;
            }

            label.fontSize = size;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.text = MapManagementLayout.ClipLine(label, text, width);
            return label.preferredHeight;
        }

        /// <summary>True when every word of <paramref name="label"/>'s text fits its width at its current size.</summary>
        public static bool WordsFit(Text label)
        {
            if (label == null || label.font == null || string.IsNullOrEmpty(label.text))
                return true;
            var width = label.rectTransform.rect.width;
            if (label.horizontalOverflow == HorizontalWrapMode.Overflow)
                return Width(label, label.text) <= width + 0.5f;
            return LongestWord(label, label.text) <= width + 0.5f;
        }

        /// <summary>The width of <paramref name="text"/> in <paramref name="label"/>'s rect units, as it draws it.</summary>
        public static float Width(Text label, string text)
        {
            if (label == null || label.font == null || string.IsNullOrEmpty(text))
                return 0f;
            var settings = label.GetGenerationSettings(Vector2.zero);
            var unit = label.pixelsPerUnit > 0.0001f ? label.pixelsPerUnit : 1f;
            return label.cachedTextGeneratorForLayout.GetPreferredWidth(text, settings) / unit;
        }

        static float LongestWord(Text label, string text)
        {
            var longest = 0f;
            var start = 0;
            for (var i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && !char.IsWhiteSpace(text[i]))
                    continue;
                if (i > start)
                    longest = Mathf.Max(longest, Width(label, text.Substring(start, i - start)));
                start = i + 1;
            }

            return longest;
        }
    }
}
