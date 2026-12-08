using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Screen-pixel geometry of the delivery result card, in points. The card sits centred in the map
    /// viewport (the band between the map header and the tab bar, inside the safe area): a header
    /// with the check icon and title, the route, three stat tiles side by side (reward, trip time,
    /// score) for landscape, and a continue button one touch target high.
    /// </summary>
    public static class MapContractResultLayout
    {
        public const float MarginPoints = 12f;
        public const float PadPoints = 16f;
        public const float HeaderPoints = 32f;
        public const float IconPoints = 28f;
        public const float RoutePoints = 22f;
        public const float GapPoints = 10f;
        public const float TilePoints = 64f;
        public const float TileGapPoints = 8f;
        public const float MaxWidthPoints = 640f;
        public const float ButtonMinWidthPoints = 160f;
        public const float RewardShare = 0.42f;

        public const float TitleType = 18f;
        public const float RouteType = 14f;
        public const float LabelType = 13f;
        public const float ValueType = 17f;
        public const float RewardType = 22f;
        public const float ButtonType = 15f;

        /// <summary>The smallest type the card draws, in points.</summary>
        public const float MinReadablePoints = 12f;

        public const int TileCount = 3;
        public const int RewardTile = 0;
        public const int DurationTile = 1;
        public const int ScoreTile = 2;

        public readonly struct Metrics
        {
            public readonly Rect Card;
            public readonly Rect Icon;
            public readonly Rect Title;
            public readonly Rect Route;
            public readonly Rect Reward;
            public readonly Rect Duration;
            public readonly Rect Score;
            public readonly Rect Button;
            public readonly float Point;
            public readonly float Touch;

            public Metrics(
                Rect card,
                Rect icon,
                Rect title,
                Rect route,
                Rect reward,
                Rect duration,
                Rect score,
                Rect button,
                float point,
                float touch)
            {
                Card = card;
                Icon = icon;
                Title = title;
                Route = route;
                Reward = reward;
                Duration = duration;
                Score = score;
                Button = button;
                Point = point;
                Touch = touch;
            }

            public Rect Tile(int index)
            {
                switch (index)
                {
                    case RewardTile:
                        return Reward;
                    case DurationTile:
                        return Duration;
                    default:
                        return Score;
                }
            }
        }

        /// <summary>Height the card needs, in points.</summary>
        public static float NeededPoints(float touchPoints)
        {
            return PadPoints + HeaderPoints + RoutePoints + GapPoints + TilePoints + GapPoints
                + Mathf.Max(touchPoints, MapCommandLayout.MinTouchPixels) + PadPoints;
        }

        public static Metrics Evaluate(Rect viewport, float screenWidth, float screenHeight)
        {
            var point = Mathf.Max(0.0001f, MapCommandLayout.PointScale(screenWidth, screenHeight));
            var touch = Mathf.Max(MapCommandLayout.TouchPixels(screenWidth, screenHeight), MapCommandLayout.MinTouchPixels * point);
            var margin = MarginPoints * point;
            var pad = PadPoints * point;
            var width = Mathf.Max(1f, Mathf.Min(viewport.width - margin * 2f, MaxWidthPoints * point));
            var needed = NeededPoints(touch / point) * point;
            var height = Mathf.Max(1f, Mathf.Min(viewport.height - margin * 2f, needed));
            var card = new Rect(
                viewport.center.x - width * 0.5f,
                viewport.center.y - height * 0.5f,
                width,
                height);

            var inner = Mathf.Max(1f, width - pad * 2f);
            var top = card.yMax - pad;
            var headerH = HeaderPoints * point;
            var iconSize = IconPoints * point;
            var icon = new Rect(card.xMin + pad, top - headerH + (headerH - iconSize) * 0.5f, iconSize, iconSize);
            var titleX = icon.xMax + 8f * point;
            var title = new Rect(titleX, top - headerH, Mathf.Max(1f, card.xMax - pad - titleX), headerH);
            top -= headerH;
            var routeH = RoutePoints * point;
            var route = new Rect(card.xMin + pad, top - routeH, inner, routeH);
            top -= routeH + GapPoints * point;

            var tileH = TilePoints * point;
            var tileGap = TileGapPoints * point;
            var rewardW = Mathf.Max(1f, inner * RewardShare);
            var otherW = Mathf.Max(1f, (inner - rewardW - tileGap * 2f) * 0.5f);
            var reward = new Rect(card.xMin + pad, top - tileH, rewardW, tileH);
            var duration = new Rect(reward.xMax + tileGap, top - tileH, otherW, tileH);
            var score = new Rect(duration.xMax + tileGap, top - tileH, otherW, tileH);

            var buttonW = Mathf.Min(inner, Mathf.Max(touch * 3f, ButtonMinWidthPoints * point));
            var button = new Rect(card.xMax - pad - buttonW, card.yMin + pad, buttonW, touch);
            return new Metrics(card, icon, title, route, reward, duration, score, button, point, touch);
        }

        /// <summary>A canvas font size that is <paramref name="points"/> on screen.</summary>
        public static int CanvasFont(float points, float point, float canvasScale)
        {
            var scale = canvasScale < 0.0001f ? 1f : canvasScale;
            return Mathf.Max(1, Mathf.RoundToInt(points * point / scale));
        }
    }
}
