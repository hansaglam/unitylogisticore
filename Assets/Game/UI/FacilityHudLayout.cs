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
        public const float LabelWidthPoints = 96f;
        public const float LabelHeightPoints = 40f;
        public const float LabelGapPoints = 6f;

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
            public readonly Vector2 LabelSize;
            public readonly float Point;
            public readonly float CanvasScale;
            public readonly float Margin;

            public Metrics(Rect frame, Rect ramp, Rect card, Rect cardEmpty, Vector2 labelSize, float point, float canvasScale, float margin)
            {
                Frame = frame;
                Ramp = ramp;
                Card = card;
                CardEmpty = cardEmpty;
                LabelSize = labelSize;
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

            var label = new Vector2(LabelWidthPoints * point, LabelHeightPoints * point);
            return new Metrics(frame, ramp, card, empty, label, point, scale, margin);
        }

        /// <summary>
        /// The truck label's screen rect for a world point already projected to the screen
        /// (Camera.WorldToScreenPoint). The label sits centred above that point and is kept inside
        /// the frame. False when the point is behind the camera or outside the frame, so the label
        /// never points at a truck the player cannot see or floats over the bars.
        /// </summary>
        public static bool TryLabelRect(Metrics metrics, Vector3 screenPoint, out Rect rect)
        {
            rect = default;
            if (!(screenPoint.z > 0f) || float.IsNaN(screenPoint.x) || float.IsNaN(screenPoint.y))
                return false;

            var frame = metrics.Frame;
            if (screenPoint.x < frame.xMin || screenPoint.x > frame.xMax || screenPoint.y < frame.yMin || screenPoint.y > frame.yMax)
                return false;

            var size = metrics.LabelSize;
            if (size.x > frame.width || size.y > frame.height)
                return false;

            var x = screenPoint.x - size.x * 0.5f;
            var y = screenPoint.y + LabelGapPoints * metrics.Point;
            x = Mathf.Clamp(x, frame.xMin, frame.xMax - size.x);
            y = Mathf.Clamp(y, frame.yMin, frame.yMax - size.y);
            rect = new Rect(x, y, size.x, size.y);
            return true;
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
