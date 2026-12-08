using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel frame shared by the screens outside the map (Company, later Facility): the
    /// shared top bar takes the top of the safe area and the tab bar the bottom; content sits in
    /// the band between them. Type sizes are canvas units; CanvasScaler (1920×1080, match 0.5, the
    /// map's reference) converts them to screen pixels.
    /// </summary>
    public static class ShellFrameLayout
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;
        public const float Match = 0.5f;
        public const float MinButtonPixels = 48f;

        /// <summary>
        /// The safe band between the shared top bar and the bottom tab bar, in screen pixels.
        /// </summary>
        public static Rect Frame(float screenWidth, float screenHeight, Rect safeArea)
        {
            var safe = Normalize(screenWidth, screenHeight, safeArea);
            // The same header the shared top bar draws (laid out above the tab bar, as on the map).
            var top = ShellTopBar.HeaderMetrics(screenWidth, screenHeight, safe).Header.yMin;
            var bottom = AppTabBarLayout.Evaluate(screenWidth, screenHeight, safe).Top;
            if (top < bottom + 1f)
                top = bottom + 1f;
            return Rect.MinMaxRect(safe.xMin, bottom, safe.xMax, top);
        }

        public static float CanvasScale(float screenWidth, float screenHeight)
        {
            return MapHudLayout.CanvasScale(
                screenWidth,
                screenHeight,
                new Vector2(ReferenceWidth, ReferenceHeight),
                Match);
        }

        public static bool Contains(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin - 0.5f &&
                   inner.yMin >= outer.yMin - 0.5f &&
                   inner.xMax <= outer.xMax + 0.5f &&
                   inner.yMax <= outer.yMax + 0.5f;
        }

        public static bool LabelFits(string text, int canvasFontSize, float canvasWidth)
        {
            return MapHudLayout.FitsOneLine(text, canvasFontSize, canvasWidth);
        }

        static Rect Normalize(float screenWidth, float screenHeight, Rect safeArea)
        {
            if (safeArea.width < 1f || safeArea.height < 1f)
                return new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight));

            return safeArea;
        }
    }
}
