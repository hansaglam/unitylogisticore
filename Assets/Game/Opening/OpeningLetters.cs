using UnityEngine;

namespace LogistiCore.Opening
{
    /// <summary>
    /// The name and the line under it as painted letters (Art/OpeningLetters.png): Outfit Bold, SIL OFL 1.1
    /// (docs/assets-lisanslar.md). Only these letters are in the game, not the font file. Widths and offsets are parts of
    /// the letter size; the line's spacing includes the font's own kerning.
    /// </summary>
    static class OpeningLetters
    {
        public readonly struct Glyph
        {
            /// <summary>How far the next letter starts.</summary>
            public readonly float Advance;

            /// <summary>The letter's place on the sheet, uv (y up); no width: a space.</summary>
            public readonly Rect Uv;

            /// <summary>The picture's top left from the letter's start on the base line, and its size (y down).</summary>
            public readonly Vector2 Offset;
            public readonly Vector2 Size;

            public Glyph(float advance)
            {
                Advance = advance;
                Uv = default;
                Offset = default;
                Size = default;
            }

            public Glyph(float advance, int x, int y, int width, int height, float left, float top)
            {
                Advance = advance;
                var em = height > LineSize ? NameSize : top < 0f && y > LineRow ? LineSize : NameSize;
                Uv = new Rect(x / SheetWidth, 1f - (y + height) / SheetHeight, width / SheetWidth, height / SheetHeight);
                Offset = new Vector2(left, top);
                Size = new Vector2(width, height) / em;
            }
        }

        const float SheetWidth = 832f;
        const float SheetHeight = 528f;

        // The sheet's letters were painted at these sizes; the small line's row starts below LineRow.
        const float NameSize = 290f;
        const float LineSize = 72f;
        const int LineRow = 460;

        /// <summary>"LogistiCore": the first seven letters are white, the rest turquoise.</summary>
        public const int LeadLetters = 7;

        public static readonly Glyph[] Name =
        {
            new Glyph(0.561f, 8, 8, 147, 215, 0.05172f, -0.73103f),
            new Glyph(0.568f, 163, 8, 166, 156, 0.00345f, -0.51034f),
            new Glyph(0.584f, 337, 8, 157, 215, 0.00345f, -0.51034f),
            new Glyph(0.261f, 502, 8, 57, 219, 0.03448f, -0.74483f),
            new Glyph(0.458f, 567, 8, 133, 156, -0.01034f, -0.51034f),
            new Glyph(0.399f, 708, 8, 120, 206, -0.01034f, -0.7f),
            new Glyph(0.261f, 502, 8, 57, 219, 0.03448f, -0.74483f),
            new Glyph(0.689f, 8, 235, 192, 220, 0.02069f, -0.73103f),
            new Glyph(0.565f, 163, 8, 166, 156, 0.00345f, -0.51034f),
            new Glyph(0.444f, 208, 235, 125, 151, 0.03448f, -0.51034f),
            new Glyph(0.517f, 341, 235, 157, 156, 0.00345f, -0.51034f)
        };

        /// <summary>"BUILD YOUR ROUTE".</summary>
        public static readonly Glyph[] Line =
        {
            new Glyph(0.641f, 8, 463, 47, 57, 0.01389f, -0.75f),
            new Glyph(0.702f, 63, 463, 50, 58, 0f, -0.75f),
            new Glyph(0.293f, 121, 463, 19, 57, 0.01389f, -0.75f),
            new Glyph(0.561f, 148, 463, 41, 57, 0.01389f, -0.75f),
            new Glyph(0.754f, 197, 463, 55, 57, 0.01389f, -0.75f),
            new Glyph(0.19f),
            new Glyph(0.687f, 260, 463, 55, 57, -0.04167f, -0.75f),
            new Glyph(0.753f, 323, 463, 60, 59, -0.01389f, -0.76389f),
            new Glyph(0.702f, 63, 463, 50, 58, 0f, -0.75f),
            new Glyph(0.652f, 391, 463, 49, 57, 0.01389f, -0.75f),
            new Glyph(0.19f),
            new Glyph(0.652f, 391, 463, 49, 57, 0.01389f, -0.75f),
            new Glyph(0.789f, 323, 463, 60, 59, -0.01389f, -0.76389f),
            new Glyph(0.702f, 63, 463, 50, 58, 0f, -0.75f),
            new Glyph(0.6345f, 448, 463, 50, 57, -0.02778f, -0.75f),
            new Glyph(0.615f, 506, 463, 44, 57, 0.01389f, -0.75f)
        };

        /// <summary>The name's width at letter size 1, with <paramref name="spacing"/> between its letters.</summary>
        public static float Width(Glyph[] letters, float spacing)
        {
            var width = -spacing;
            for (var i = 0; i < letters.Length; i++)
                width += letters[i].Advance + spacing;
            return width;
        }
    }
}
