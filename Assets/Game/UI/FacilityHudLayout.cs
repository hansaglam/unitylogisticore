using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the facility HUD. Everything sits inside the band between the
    /// shared top bar and the tab bar (<see cref="ShellFrameLayout.Frame"/>), which already respects
    /// the safe area. Sizes are points: 1920×1080 and 932×430 are point-sized, 2868×1320 is the 3x
    /// phone class (<see cref="MapCommandLayout.PointScale"/>). Canvas units are screen pixels divided
    /// by the shared 1920×1080, match 0.5 canvas scale.
    /// </summary>
    public static class FacilityHudLayout
    {
        public const float MarginPoints = 10f;
        public const float RampWidthPoints = 220f;
        public const float RampHeightPoints = 48f;
        public const float RampMaxShare = 0.42f;
        public const float CardWidthPoints = 280f;
        public const float CardMinWidthPoints = 200f;
        public const float CardHeaderPoints = 30f;
        public const float CardRowPoints = 22f;
        public const float CardPadPoints = 10f;
        public const int CardRows = 4;
        public const float GaugeWidthPoints = 150f;
        public const float GaugeHeightPoints = 34f;
        public const float SiteWidthPoints = 132f;

        /// <summary>Gap between a world label and its anchor, and between a label and what it moves away from.</summary>
        public const float GaugeGapPoints = 6f;

        public const float TitlePoints = 15f;
        public const float BodyPoints = 13f;
        public const float CaptionPoints = 12f;
        public const float StatePoints = 16f;
        public const float PercentPoints = 15f;

        /// <summary>The smallest type the HUD draws, in points.</summary>
        public const float MinReadablePoints = 12f;

        public readonly struct Metrics
        {
            public readonly Rect Frame;
            public readonly Rect Ramp;
            public readonly Rect Card;
            public readonly Rect CardEmpty;
            public readonly Vector2 GaugeSize;
            public readonly Vector2 SiteSize;
            public readonly float Point;
            public readonly float CanvasScale;
            public readonly float Margin;

            public Metrics(Rect frame, Rect ramp, Rect card, Rect cardEmpty, Vector2 gaugeSize, Vector2 siteSize, float point, float canvasScale, float margin)
            {
                Frame = frame;
                Ramp = ramp;
                Card = card;
                CardEmpty = cardEmpty;
                GaugeSize = gaugeSize;
                SiteSize = siteSize;
                Point = point;
                CanvasScale = canvasScale;
                Margin = margin;
            }

            /// <summary>Canvas units for a size given in points.</summary>
            public float Canvas(float points)
            {
                return points * Point / CanvasScale;
            }

            public int CanvasFont(float points)
            {
                return Mathf.Max(1, Mathf.RoundToInt(Canvas(points)));
            }
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea)
        {
            var frame = ShellFrameLayout.Frame(screenWidth, screenHeight, safeArea);
            var point = MapCommandLayout.PointScale(screenWidth, screenHeight);
            var scale = ShellFrameLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;

            var margin = MarginPoints * point;
            if (margin * 2f > frame.width || margin * 2f > frame.height)
                margin = 0f;
            var inner = Rect.MinMaxRect(frame.xMin + margin, frame.yMin + margin, frame.xMax - margin, frame.yMax - margin);

            var rampW = Mathf.Min(RampWidthPoints * point, inner.width * RampMaxShare);
            var rampH = Mathf.Min(RampHeightPoints * point, inner.height);
            var ramp = new Rect(inner.xMin, inner.yMax - rampH, rampW, rampH);

            var fullH = Mathf.Min((CardHeaderPoints + CardRows * CardRowPoints + CardPadPoints * 2f) * point, inner.height);
            var emptyH = Mathf.Min((CardHeaderPoints + CardRowPoints + CardPadPoints * 2f) * point, fullH);
            var beside = inner.width - rampW - margin;
            var cardW = Mathf.Min(CardWidthPoints * point, inner.width);
            Rect card;
            Rect empty;
            if (beside >= CardMinWidthPoints * point)
            {
                // Top right, beside the ramp status.
                cardW = Mathf.Min(cardW, beside);
                card = new Rect(inner.xMax - cardW, inner.yMax - fullH, cardW, fullH);
                empty = new Rect(card.x, inner.yMax - emptyH, cardW, emptyH);
            }
            else
            {
                // Too narrow for both side by side: the card goes under the ramp status.
                var top = ramp.yMin - margin;
                var room = Mathf.Max(0f, top - inner.yMin);
                fullH = Mathf.Min(fullH, room);
                emptyH = Mathf.Min(emptyH, room);
                card = new Rect(inner.xMin, top - fullH, cardW, fullH);
                empty = new Rect(inner.xMin, top - emptyH, cardW, emptyH);
            }

            var gauge = new Vector2(GaugeWidthPoints * point, GaugeHeightPoints * point);
            var site = new Vector2(SiteWidthPoints * point, GaugeHeightPoints * point);
            return new Metrics(frame, ramp, card, empty, gauge, site, point, scale, margin);
        }

        /// <summary>
        /// The screen rect of a world-anchored label (a ramp gauge or the construction label) for a
        /// world point already projected to the screen (viewport × screen size). The label sits
        /// centred just above the point, kept inside the frame (so never under the top bar or the tab
        /// bar) and clear of every rect in <paramref name="avoid"/> (buttons, panels, other labels):
        /// when its spot is taken it moves the shortest way above, below or beside what is in the way.
        /// False when the point is behind the camera or outside the frame, or when no clear spot is
        /// found; the label is then hidden rather than drawn over a button. Allocates nothing.
        /// </summary>
        public static bool TryAnchoredRect(Metrics metrics, Vector3 screenPoint, Vector2 size, Rect[] avoid, int avoidCount, out Rect rect)
        {
            rect = default;
            if (!(screenPoint.z > 0f) || float.IsNaN(screenPoint.x) || float.IsNaN(screenPoint.y))
                return false;

            var frame = metrics.Frame;
            if (screenPoint.x < frame.xMin || screenPoint.x > frame.xMax || screenPoint.y < frame.yMin || screenPoint.y > frame.yMax)
                return false;
            if (!(size.x > 0f) || !(size.y > 0f) || size.x > frame.width || size.y > frame.height)
                return false;

            var count = avoid == null ? 0 : Mathf.Clamp(avoidCount, 0, avoid.Length);
            var gap = GaugeGapPoints * metrics.Point;
            var bx = Mathf.Clamp(screenPoint.x - size.x * 0.5f, frame.xMin, frame.xMax - size.x);
            var by = Mathf.Clamp(screenPoint.y + gap, frame.yMin, frame.yMax - size.y);
            if (IsClear(bx, by, size, avoid, count))
            {
                rect = new Rect(bx, by, size.x, size.y);
                return true;
            }

            var found = false;
            var best = float.MaxValue;
            var bestX = bx;
            var bestY = by;
            for (var i = 0; i < count; i++)
            {
                var a = avoid[i];
                if (!(a.width > 0f) || !(a.height > 0f))
                    continue;

                for (var c = 0; c < 4; c++)
                {
                    var x = bx;
                    var y = by;
                    switch (c)
                    {
                        case 0:
                            y = a.yMax + gap;
                            break;
                        case 1:
                            y = a.yMin - gap - size.y;
                            break;
                        case 2:
                            x = a.xMin - gap - size.x;
                            break;
                        default:
                            x = a.xMax + gap;
                            break;
                    }

                    if (x < frame.xMin - 0.01f || x + size.x > frame.xMax + 0.01f || y < frame.yMin - 0.01f || y + size.y > frame.yMax + 0.01f)
                        continue;

                    var distance = Mathf.Abs(x - bx) + Mathf.Abs(y - by);
                    if (distance >= best || !IsClear(x, y, size, avoid, count))
                        continue;

                    found = true;
                    best = distance;
                    bestX = x;
                    bestY = y;
                }
            }

            if (!found)
                return false;

            rect = new Rect(bestX, bestY, size.x, size.y);
            return true;
        }

        static bool IsClear(float x, float y, Vector2 size, Rect[] avoid, int count)
        {
            var candidate = new Rect(x, y, size.x, size.y);
            for (var i = 0; i < count; i++)
            {
                var a = avoid[i];
                if (a.width > 0f && a.height > 0f && candidate.Overlaps(a))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Remaining whole seconds as a short clock: "1:45", "12:05", "1:02:03". Digits and colons
        /// only; the words around it come from the Ops table.
        /// </summary>
        public static string Clock(long seconds)
        {
            if (seconds < 0)
                seconds = 0;
            var hours = seconds / 3600;
            var minutes = seconds / 60 % 60;
            var secs = seconds % 60;
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            return hours > 0
                ? hours.ToString(invariant) + ":" + minutes.ToString("00", invariant) + ":" + secs.ToString("00", invariant)
                : minutes.ToString(invariant) + ":" + secs.ToString("00", invariant);
        }

        /// <summary>Whole loading percent, 0..100, for a progress value of 0..1.</summary>
        public static int Percent(float progress)
        {
            if (float.IsNaN(progress))
                return 0;

            return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(progress) * 100f + 0.0001f), 0, 100);
        }
    }
}
