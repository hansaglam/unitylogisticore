using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for one step of the first-run guide. The step's bottom tab is the highlight (a
    /// hole in the dimmed screen with a frame around it); the card sits just above the tab bar, centred over
    /// the highlighted tab and kept inside the safe area: header (icon and "2 / 5"), title, body (up to three
    /// lines), then Skip and Next. Buttons stay at least <see cref="TouchPoints"/> tall; on a short screen the
    /// text rows shrink, never below <see cref="MinReadablePoints"/>.
    /// </summary>
    public static class AppTutorialLayout
    {
        public const float MarginPoints = 10f;
        public const float MaxWidthPoints = 480f;
        public const float PadPoints = 14f;
        public const float GapPoints = 6f;
        public const float HeaderPoints = 28f;
        public const float TitlePoints = 26f;
        public const float BodyPoints = 62f;
        public const float TouchPoints = 44f;
        public const float ButtonWidthPoints = 132f;
        public const float HolePadPoints = 3f;
        public const float FramePoints = 3f;

        public const float StepTextPoints = 13f;
        public const float TitleTextPoints = 18f;
        public const float BodyTextPoints = 14f;
        public const float ButtonTextPoints = 15f;
        public const float MinReadablePoints = 12f;

        public readonly struct Metrics
        {
            public readonly Rect Screen;
            public readonly Rect Safe;
            public readonly Rect Hole;
            public readonly Rect Card;
            public readonly Rect Icon;
            public readonly Rect Step;
            public readonly Rect Title;
            public readonly Rect Body;
            public readonly Rect Skip;
            public readonly Rect Next;
            readonly Rect[] _dims;
            public readonly float Point;
            public readonly float CanvasScale;
            public readonly float Fit;

            public Metrics(Rect screen, Rect safe, Rect hole, Rect card, Rect icon, Rect step, Rect title, Rect body, Rect skip, Rect next, Rect[] dims, float point, float canvasScale, float fit)
            {
                Screen = screen;
                Safe = safe;
                Hole = hole;
                Card = card;
                Icon = icon;
                Step = step;
                Title = title;
                Body = body;
                Skip = skip;
                Next = next;
                _dims = dims;
                Point = point;
                CanvasScale = canvasScale;
                Fit = fit;
            }

            /// <summary>The four dimmed rects around the hole: below, above, left, right.</summary>
            public Rect Dim(int index)
            {
                return _dims != null && index >= 0 && index < _dims.Length ? _dims[index] : default;
            }

            public int CanvasFont(float points, bool shrink = true)
            {
                var pts = shrink ? Mathf.Max(MinReadablePoints, points * Fit) : points;
                return Mathf.Max(1, Mathf.RoundToInt(pts * Point / CanvasScale));
            }
        }

        public static float NaturalHeightPoints => PadPoints * 2f + HeaderPoints + TitlePoints + BodyPoints + TouchPoints + GapPoints * 3f;

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, AppTab tab)
        {
            var safe = RewardOverlayLayout.Normalize(screenWidth, screenHeight, safeArea);
            return Evaluate(screenWidth, screenHeight, safeArea, tab, AppTabBarLayout.Evaluate(screenWidth, screenHeight, safe));
        }

        /// <summary>
        /// As above, around the tab as the live bar laid it out (<paramref name="tabs"/>): the bar's cells are as
        /// wide as their labels, so the cell to point at comes from the bar itself.
        /// </summary>
        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, AppTab tab, AppTabBarLayout.Metrics tabs)
        {
            var screen = new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight));
            var safe = RewardOverlayLayout.Normalize(screenWidth, screenHeight, safeArea);
            var point = MapCommandLayout.PointScale(screenWidth, screenHeight);
            var scale = ShellFrameLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;

            var index = Mathf.Clamp((int)tab, 0, AppNavigation.TabCount - 1);
            var tabRect = tabs.Tab(index);
            var holePad = HolePadPoints * point;
            var hole = Rect.MinMaxRect(
                Mathf.Max(screen.xMin, tabRect.xMin - holePad),
                Mathf.Max(screen.yMin, tabRect.yMin - holePad),
                Mathf.Min(screen.xMax, tabRect.xMax + holePad),
                Mathf.Min(screen.yMax, tabRect.yMax + holePad));

            var dims = new[]
            {
                Rect.MinMaxRect(screen.xMin, screen.yMin, screen.xMax, hole.yMin),
                Rect.MinMaxRect(screen.xMin, hole.yMax, screen.xMax, screen.yMax),
                Rect.MinMaxRect(screen.xMin, hole.yMin, hole.xMin, hole.yMax),
                Rect.MinMaxRect(hole.xMax, hole.yMin, screen.xMax, hole.yMax)
            };

            var margin = MarginPoints * point;
            var above = Rect.MinMaxRect(safe.xMin + margin, Mathf.Max(safe.yMin, hole.yMax) + margin, safe.xMax - margin, safe.yMax - margin);
            if (above.height < 1f || above.width < 1f)
                above = safe;

            var touch = TouchPoints * point;
            var fixedH = (PadPoints * 2f + GapPoints * 3f) * point + touch;
            var textNatural = (HeaderPoints + TitlePoints + BodyPoints) * point;
            var fit = Mathf.Clamp01((above.height - fixedH) / textNatural);
            fit = Mathf.Max(fit, MinReadablePoints / BodyTextPoints * 0.85f);
            var width = Mathf.Min(above.width, MaxWidthPoints * point);
            var height = Mathf.Min(above.height, fixedH + textNatural * fit);
            var x = Mathf.Clamp(hole.center.x - width * 0.5f, above.xMin, above.xMax - width);
            var card = new Rect(x, above.yMin, width, height);

            var pad = PadPoints * point;
            var gap = GapPoints * point;
            var inner = Rect.MinMaxRect(card.xMin + pad, card.yMin + pad, card.xMax - pad, card.yMax - pad);
            var buttonW = Mathf.Min((inner.width - gap) * 0.5f, Mathf.Max(touch, ButtonWidthPoints * point));
            var next = new Rect(inner.xMax - buttonW, inner.yMin, buttonW, touch);
            var skip = new Rect(inner.xMin, inner.yMin, buttonW, touch);
            var y = inner.yMax;
            var headerH = HeaderPoints * point * fit;
            var icon = new Rect(inner.xMin, y - headerH, headerH, headerH);
            var step = new Rect(inner.xMin + headerH + gap, y - headerH, inner.width - headerH - gap, headerH);
            y -= headerH + gap * 0.5f;
            var titleH = TitlePoints * point * fit;
            var title = new Rect(inner.xMin, y - titleH, inner.width, titleH);
            y -= titleH + gap * 0.5f;
            var body = Rect.MinMaxRect(inner.xMin, next.yMax + gap, inner.xMax, Mathf.Max(next.yMax + gap + 1f, y));
            return new Metrics(screen, safe, hole, card, icon, step, title, body, skip, next, dims, point, scale, fit);
        }
    }
}
