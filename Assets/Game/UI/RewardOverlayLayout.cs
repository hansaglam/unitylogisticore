using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the reward and level-up popup: a card centred in the safe area over a dimmed
    /// screen. Top to bottom: icon, title, headline (amount or "Level N"), a sub line (XP, or "Now available"),
    /// up to <see cref="UnlockRows"/> unlock rows, and the "tap to continue" hint. Sizes are points as in
    /// <see cref="DailyLayout"/>; on a short screen every row shrinks together so the card stays inside the
    /// safe area, but type never goes below <see cref="MinReadablePoints"/>.
    /// </summary>
    public static class RewardOverlayLayout
    {
        public const int UnlockRows = 3;

        public const float MarginPoints = 10f;
        public const float MaxWidthPoints = 440f;
        public const float PadPoints = 14f;
        public const float GapPoints = 4f;
        public const float IconPoints = 48f;

        /// <summary>A daily reward shows its picture where the icon was.</summary>
        public const float PicturePoints = 118f;

        /// <summary>A city's painted picture is as tall as this and as wide as its own shape makes it.</summary>
        public const float CityPoints = 136f;
        public const float TitlePoints = 26f;
        public const float HeadlinePoints = 40f;
        public const float SubPoints = 24f;
        public const float RowPoints = 22f;
        public const float HintPoints = 20f;

        public const float TitleTextPoints = 18f;
        public const float HeadlineTextPoints = 30f;
        public const float SubTextPoints = 15f;
        public const float RowTextPoints = 14f;
        public const float HintTextPoints = 12f;
        public const float MinReadablePoints = 12f;

        public readonly struct Metrics
        {
            public readonly Rect Safe;
            public readonly Rect Card;
            public readonly Rect Icon;
            public readonly Rect Title;
            public readonly Rect Headline;
            public readonly Rect Sub;
            public readonly Rect Hint;
            readonly Rect[] _rows;
            public readonly float Point;
            public readonly float CanvasScale;

            /// <summary>1 on a screen with room; below 1 when the rows were shrunk to fit.</summary>
            public readonly float Fit;

            public Metrics(Rect safe, Rect card, Rect icon, Rect title, Rect headline, Rect sub, Rect hint, Rect[] rows, float point, float canvasScale, float fit)
            {
                Safe = safe;
                Card = card;
                Icon = icon;
                Title = title;
                Headline = headline;
                Sub = sub;
                Hint = hint;
                _rows = rows;
                Point = point;
                CanvasScale = canvasScale;
                Fit = fit;
            }

            public Rect Row(int index)
            {
                return _rows != null && index >= 0 && index < _rows.Length ? _rows[index] : default;
            }

            /// <summary>Canvas font size for a size in points, never below the readable minimum.</summary>
            public int CanvasFont(float points)
            {
                var size = Mathf.Max(MinReadablePoints, points * Fit) * Point / CanvasScale;
                return Mathf.Max(1, Mathf.RoundToInt(size));
            }
        }

        public static Rect Normalize(float screenWidth, float screenHeight, Rect safeArea)
        {
            if (safeArea.width < 1f || safeArea.height < 1f)
                return new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight));
            return safeArea;
        }

        /// <summary>The card's height in points before any shrinking.</summary>
        public static float NaturalHeightPoints => HeightPoints(UnlockRows);

        /// <summary>The same for a card with <paramref name="rows"/> unlock rows (a reward has none and is that much shorter).</summary>
        public static float HeightPoints(int rows, float iconPoints = IconPoints, bool sub = true)
        {
            return PadPoints * 2f + iconPoints + TitlePoints + HeadlinePoints + (sub ? SubPoints + GapPoints : 0f) + RowPoints * rows + HintPoints + GapPoints * 5f;
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, int unlockRows = UnlockRows, float iconPoints = IconPoints, bool withSub = true, float iconAspect = 1f)
        {
            var safe = Normalize(screenWidth, screenHeight, safeArea);
            var point = MapCommandLayout.PointScale(screenWidth, screenHeight);
            var scale = ShellFrameLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;

            var margin = MarginPoints * point;
            var room = Rect.MinMaxRect(safe.xMin + margin, safe.yMin + margin, safe.xMax - margin, safe.yMax - margin);
            if (room.width < 1f || room.height < 1f)
                room = safe;
            var natural = HeightPoints(unlockRows, iconPoints, withSub) * point;
            var fit = Mathf.Min(1f, room.height / natural);
            var width = Mathf.Min(room.width, MaxWidthPoints * point);
            var height = natural * fit;
            var card = new Rect(room.center.x - width * 0.5f, room.center.y - height * 0.5f, width, height);

            var unit = point * fit;
            var pad = PadPoints * unit;
            var gap = GapPoints * unit;
            var inner = Rect.MinMaxRect(card.xMin + pad, card.yMin + pad, card.xMax - pad, card.yMax - pad);
            var y = inner.yMax;
            var iconSize = iconPoints * unit;
            var iconWidth = Mathf.Min(inner.width, iconSize * Mathf.Max(1f, iconAspect));
            var icon = new Rect(inner.center.x - iconWidth * 0.5f, y - iconSize, iconWidth, iconSize);
            y = icon.yMin - gap;
            var title = Band(inner, ref y, TitlePoints * unit, gap);
            var headline = Band(inner, ref y, HeadlinePoints * unit, gap);
            var sub = withSub ? Band(inner, ref y, SubPoints * unit, gap) : new Rect(inner.xMin, y, inner.width, 0f);
            var rows = new Rect[unlockRows];
            for (var i = 0; i < unlockRows; i++)
                rows[i] = Band(inner, ref y, RowPoints * unit, 0f);
            var hint = new Rect(inner.xMin, inner.yMin, inner.width, HintPoints * unit);
            return new Metrics(safe, card, icon, title, headline, sub, hint, rows, point, scale, fit);
        }

        static Rect Band(Rect inner, ref float top, float height, float gap)
        {
            var rect = new Rect(inner.xMin, top - height, inner.width, height);
            top = rect.yMin - gap;
            return rect;
        }
    }
}
