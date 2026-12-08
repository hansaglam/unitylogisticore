using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the shared bottom tab bar. The bar fills the screen bottom,
    /// including the home-indicator inset and the side insets, and the five equal tabs sit on the
    /// safe band above that inset. Each tab is at least one touch target (44 points) high.
    /// Canvas units come from the shared 1920×1080, match 0.5 reference.
    /// </summary>
    public static class AppTabBarLayout
    {
        public const float LabelPoints = 13f;
        public const float IconPoints = 20f;
        public const float MinLabelPoints = 11f;
        public const float HeightShare = 0.18f;

        public readonly struct Metrics
        {
            public readonly Rect Bar;
            public readonly Rect Band;
            public readonly float TabWidth;
            public readonly float IconPixels;
            public readonly float LabelPixels;
            public readonly float Padding;
            public readonly float TouchPixels;
            public readonly float CanvasScale;

            public Metrics(
                Rect bar,
                Rect band,
                float tabWidth,
                float iconPixels,
                float labelPixels,
                float padding,
                float touchPixels,
                float canvasScale)
            {
                Bar = bar;
                Band = band;
                TabWidth = tabWidth;
                IconPixels = iconPixels;
                LabelPixels = labelPixels;
                Padding = padding;
                TouchPixels = touchPixels;
                CanvasScale = canvasScale;
            }

            /// <summary>
            /// Screen y of the bar's top edge. Content above the bar starts here.
            /// </summary>
            public float Top => Bar.yMax;

            public float TabHeight => Band.height;

            public Rect Tab(int index)
            {
                return new Rect(Band.xMin + TabWidth * index, Band.yMin, TabWidth, Band.height);
            }
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea)
        {
            var width = Mathf.Max(1f, screenWidth);
            var height = Mathf.Max(1f, screenHeight);
            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, width, height)
                : safeArea;
            var scale = MapHudLayout.CanvasScale(width, height);
            if (scale < 0.0001f)
                scale = 1f;

            var point = MapCommandLayout.PointScale(width, height);
            var touch = MapCommandLayout.TouchPixels(width, height);
            var font = MapCommandLayout.FontPixelsFor(safe.height);
            var label = Mathf.Max(LabelPoints * point, font * 0.86f);
            var icon = Mathf.Max(IconPoints * point, font * 1.3f);
            var pad = 4f * point;
            var band = Mathf.Max(touch, icon + label * 1.25f + pad * 3f);
            var cap = Mathf.Max(touch, safe.height * HeightShare);
            if (band > cap)
            {
                var k = Mathf.Max(0.1f, (cap - pad * 3f) / Mathf.Max(1f, icon + label * 1.25f));
                icon *= k;
                label = Mathf.Max(MinLabelPoints * point, label * k);
                band = cap;
            }

            var tabWidth = safe.width / AppNavigation.TabCount;
            var minLabel = MinLabelPoints * point;
            while (label > minLabel && !LabelFits(ShellContent.LongestTabLabel, label, tabWidth - pad * 2f))
                label = Mathf.Max(minLabel, label - 0.5f * point);

            return new Metrics(
                new Rect(0f, 0f, width, safe.yMin + band),
                new Rect(safe.xMin, safe.yMin, safe.width, band),
                tabWidth,
                icon,
                label,
                pad,
                touch,
                scale);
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
