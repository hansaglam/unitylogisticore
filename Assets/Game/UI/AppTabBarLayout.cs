using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the shared bottom tab bar (visual identity, 16 Dec): a compact glass bar that
    /// floats centred at the bottom, 344 × 48 pt, 8 pt above the safe area's lower edge; what is behind shows
    /// to its sides. Six tab cells sit 4 pt inside it. A cell is as wide as its label needs and never
    /// narrower than one touch target; a tab takes touches over the bar's whole height. Sizes are design points
    /// times <see cref="UiScale.Screen"/>. Canvas units come from the shared 1920×1080, match 0.5 reference.
    /// </summary>
    public static class AppTabBarLayout
    {
        public const float LabelPoints = 12f;

        /// <summary>
        /// The bar's own icon size, a step above the 20 pt of the icon buttons (owner, 28 Dec): 1 pt, the icon, the label's
        /// 14 pt and 2 pt fill the 40 pt cell.
        /// </summary>
        public const float IconPoints = 23f;
        public const float MinLabelPoints = 12f;

        /// <summary>
        /// Cell widths in points when the labels are not known yet: the first tab ("Dünya Haritası") is the long
        /// one, as drawn in the approved layout.
        /// </summary>
        static readonly float[] DefaultCells = { 96f, 48f, 48f, 48f, 48f, 48f };

        public readonly struct Metrics
        {
            /// <summary>The glass bar.</summary>
            public readonly Rect Bar;

            /// <summary>The row of tab cells inside the bar.</summary>
            public readonly Rect Band;

            /// <summary>The average cell width; each cell's own width comes from <see cref="Tab"/>.</summary>
            public readonly float TabWidth;
            public readonly float IconPixels;
            public readonly float LabelPixels;
            public readonly float Padding;
            public readonly float TouchPixels;
            public readonly float CanvasScale;

            /// <summary>Screen pixels per design point (<see cref="UiScale.Screen"/>).</summary>
            public readonly float PointPixels;

            readonly float _w0;
            readonly float _w1;
            readonly float _w2;
            readonly float _w3;
            readonly float _w4;
            readonly float _w5;

            public Metrics(
                Rect bar,
                Rect band,
                float iconPixels,
                float labelPixels,
                float padding,
                float touchPixels,
                float canvasScale,
                float pointPixels,
                float w0,
                float w1,
                float w2,
                float w3,
                float w4,
                float w5)
            {
                Bar = bar;
                Band = band;
                TabWidth = band.width / AppNavigation.TabCount;
                IconPixels = iconPixels;
                LabelPixels = labelPixels;
                Padding = padding;
                TouchPixels = touchPixels;
                CanvasScale = canvasScale;
                PointPixels = pointPixels;
                _w0 = w0;
                _w1 = w1;
                _w2 = w2;
                _w3 = w3;
                _w4 = w4;
                _w5 = w5;
            }

            /// <summary>
            /// Screen y of the bar's top edge. Content above the bar starts here.
            /// </summary>
            public float Top => Bar.yMax;

            public float TabHeight => Band.height;

            /// <summary>The width of cell <paramref name="index"/>.</summary>
            public float CellWidth(int index)
            {
                switch (index)
                {
                    case 0: return _w0;
                    case 1: return _w1;
                    case 2: return _w2;
                    case 3: return _w3;
                    case 4: return _w4;
                    default: return _w5;
                }
            }

            /// <summary>The cell of tab <paramref name="index"/>: what is drawn and lit when it is selected.</summary>
            public Rect Tab(int index)
            {
                var x = Band.xMin;
                for (var i = 0; i < index && i < AppNavigation.TabCount; i++)
                    x += CellWidth(i);
                return new Rect(x, Band.yMin, CellWidth(index), Band.height);
            }

            /// <summary>Where tab <paramref name="index"/> takes touches: its cell over the bar's whole height.</summary>
            public Rect Touch(int index)
            {
                var cell = Tab(index);
                return new Rect(cell.xMin, Bar.yMin, cell.width, Bar.height);
            }
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea)
        {
            return Evaluate(screenWidth, screenHeight, safeArea, null);
        }

        /// <summary>
        /// The bar with its cells shared out by the labels: <paramref name="labelPixels"/> holds each tab label's
        /// drawn width in screen pixels (six values; null for the default shares). Every cell gets its label,
        /// the label's side gaps and an equal part of what is left; a set of labels too long for 344 pt widens the
        /// bar, up to the safe area less the edge gaps.
        /// </summary>
        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, float[] labelPixels)
        {
            return Evaluate(screenWidth, screenHeight, safeArea, labelPixels, 0f);
        }

        /// <summary>
        /// The same with <paramref name="rightInset"/> screen pixels of the safe area's right side taken by a panel
        /// (the city panel): the bar is centred in what is left, so it moves aside with the panel instead of
        /// going under it. An inset that leaves too little room for the bar is ignored (<see cref="FitsBeside"/>).
        /// </summary>
        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, float[] labelPixels, float rightInset)
        {
            var width = Mathf.Max(1f, screenWidth);
            var height = Mathf.Max(1f, screenHeight);
            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, width, height)
                : safeArea;
            var scale = MapHudLayout.CanvasScale(width, height);
            if (scale < 0.0001f)
                scale = 1f;

            var point = UiScale.Screen(height);
            var touch = MapCommandLayout.TouchPixels(width, height);
            var edge = UiMetrics.Edge * point;
            var pad = UiMetrics.TabBarPad * point;
            var barHeight = UiMetrics.TabBarHeight * point;
            var widest = Mathf.Max(1f, safe.width - edge * 2f);
            var barWidth = Mathf.Min(UiMetrics.TabBarWidth * point, widest);
            var inner = Mathf.Max(1f, barWidth - pad * 2f);

            var count = AppNavigation.TabCount;
            var w0 = 0f;
            var w1 = 0f;
            var w2 = 0f;
            var w3 = 0f;
            var w4 = 0f;
            var w5 = 0f;
            if (labelPixels == null || labelPixels.Length < count)
            {
                var total = 0f;
                for (var i = 0; i < count; i++)
                    total += DefaultCells[i];
                var k = inner / total;
                w0 = DefaultCells[0] * k;
                w1 = DefaultCells[1] * k;
                w2 = DefaultCells[2] * k;
                w3 = DefaultCells[3] * k;
                w4 = DefaultCells[4] * k;
                w5 = DefaultCells[5] * k;
            }
            else
            {
                var minCell = UiMetrics.MinTouch * point;
                var side = UiMetrics.TabLabelPad * point;
                var needed = 0f;
                for (var i = 0; i < count; i++)
                    needed += Mathf.Max(minCell, labelPixels[i] + side * 2f);
                if (needed > inner)
                {
                    inner = Mathf.Min(needed, Mathf.Max(1f, widest - pad * 2f));
                    barWidth = inner + pad * 2f;
                }

                // Room left over is shared equally; too little room shrinks every cell by the same share.
                var spare = needed < inner ? (inner - needed) / count : 0f;
                var squeeze = needed > inner ? inner / needed : 1f;
                w0 = (Mathf.Max(minCell, labelPixels[0] + side * 2f) + spare) * squeeze;
                w1 = (Mathf.Max(minCell, labelPixels[1] + side * 2f) + spare) * squeeze;
                w2 = (Mathf.Max(minCell, labelPixels[2] + side * 2f) + spare) * squeeze;
                w3 = (Mathf.Max(minCell, labelPixels[3] + side * 2f) + spare) * squeeze;
                w4 = (Mathf.Max(minCell, labelPixels[4] + side * 2f) + spare) * squeeze;
                w5 = (Mathf.Max(minCell, labelPixels[5] + side * 2f) + spare) * squeeze;
            }

            // 8 pt above the screen's lower edge; where the safe area's inset is larger (a home indicator),
            // the bar sits on the safe area's edge instead of 8 pt above that.
            var free = rightInset > 0f && safe.width - rightInset >= barWidth + edge * 2f ? safe.width - rightInset : safe.width;
            var bar = new Rect(safe.xMin + (free - barWidth) * 0.5f, Mathf.Max(safe.yMin, edge), barWidth, barHeight);
            var band = new Rect(bar.xMin + pad, bar.yMin + pad, inner, barHeight - pad * 2f);
            return new Metrics(
                bar,
                band,
                IconPoints * point,
                LabelPoints * point,
                pad,
                touch,
                scale,
                point,
                w0,
                w1,
                w2,
                w3,
                w4,
                w5);
        }

        /// <summary>
        /// True when a bar <paramref name="barWidth"/> pixels wide keeps its 8 pt gaps beside a panel that takes
        /// <paramref name="rightInset"/> pixels of the safe area's right side.
        /// </summary>
        public static bool FitsBeside(float screenHeight, Rect safeArea, float barWidth, float rightInset)
        {
            var edge = UiMetrics.Edge * UiScale.Screen(Mathf.Max(1f, screenHeight));
            return rightInset > 0f && safeArea.width - rightInset >= barWidth + edge * 2f;
        }

        public static bool LabelFits(string text, float labelPixels, float width)
        {
            return MapCommandLayout.LabelFits(text, labelPixels, width);
        }

        /// <summary>
        /// The safe rect left for a screen once the bar takes the bottom. Only the bottom edge moves.
        /// </summary>
        public static Rect Above(float screenWidth, float screenHeight, Rect safeArea)
        {
            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight))
                : safeArea;
            var top = Evaluate(screenWidth, screenHeight, safe).Top;
            if (top <= safe.yMin)
                return safe;

            var yMax = Mathf.Max(top + 1f, safe.yMax);
            return Rect.MinMaxRect(safe.xMin, top, safe.xMax, yMax);
        }
    }
}
