using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Screen-pixel geometry of the delivery result card, in points. The card sits centred in the map
    /// viewport (the band between the map header and the tab bar, inside the safe area): a header
    /// with the check icon and title, the route, then one landscape row of columns, and a continue
    /// button one touch target high.
    ///
    /// The columns are the earnings tile (net headline, gross line), the cost breakdown (fuel,
    /// driver, maintenance, toll and, when the backend sent one, the warehouse bonus; only for a v2
    /// settlement) and a side column with the trip time and,
    /// once the backend sends it, the Company Score tile. Hidden columns give their width to the
    /// others.
    /// </summary>
    public static class MapContractResultLayout
    {
        public const float MarginPoints = 8f;
        public const float PadPoints = 16f;
        public const float HeaderPoints = 28f;
        public const float IconPoints = 24f;
        public const float RoutePoints = 20f;
        public const float GapPoints = 8f;
        public const float BodyPoints = 96f;
        public const float ColumnGapPoints = 8f;
        public const float MaxWidthPoints = 680f;
        public const float ButtonMinWidthPoints = 160f;

        /// <summary>Earnings share of the row with the breakdown; without it the earnings tile is wider.</summary>
        public const float EarningsShare = 0.37f;
        public const float EarningsShareAlone = 0.55f;
        public const float BreakdownShare = 0.38f;

        public const float TitleType = 17f;
        public const float RouteType = 14f;
        public const float LabelType = 13f;
        public const float ValueType = 16f;
        public const float HeadlineType = 22f;
        public const float RowType = 13f;
        public const float ButtonType = 15f;

        /// <summary>The smallest type the card draws, in points.</summary>
        public const float MinReadablePoints = 12f;

        public const int CostRows = MapDeliverySettlement.CostCount;

        /// <summary>Breakdown rows with the warehouse bonus row under the costs.</summary>
        public const int RowsWithBonus = CostRows + 1;

        public readonly struct Metrics
        {
            readonly Rect _row0;
            readonly Rect _row1;
            readonly Rect _row2;
            readonly Rect _row3;

            public readonly Rect Card;

            /// <summary>The warehouse bonus row, under the toll row; empty without a bonus.</summary>
            public readonly Rect BonusRow;
            public readonly bool HasBonus;
            public readonly Rect Icon;
            public readonly Rect Title;
            public readonly Rect Route;
            public readonly Rect Earnings;

            /// <summary>The breakdown column; empty when the delivery has no settlement.</summary>
            public readonly Rect Breakdown;
            public readonly Rect Duration;

            /// <summary>The Company Score tile; empty while the score is hidden.</summary>
            public readonly Rect Score;
            public readonly Rect Button;
            public readonly float Point;
            public readonly float Touch;
            public readonly bool HasBreakdown;
            public readonly bool HasScore;

            public Metrics(
                Rect card,
                Rect icon,
                Rect title,
                Rect route,
                Rect earnings,
                Rect breakdown,
                Rect row0,
                Rect row1,
                Rect row2,
                Rect row3,
                Rect duration,
                Rect score,
                Rect button,
                float point,
                float touch,
                bool hasBreakdown,
                bool hasScore,
                Rect bonusRow = default,
                bool hasBonus = false)
            {
                Card = card;
                Icon = icon;
                Title = title;
                Route = route;
                Earnings = earnings;
                Breakdown = breakdown;
                _row0 = row0;
                _row1 = row1;
                _row2 = row2;
                _row3 = row3;
                Duration = duration;
                Score = score;
                Button = button;
                Point = point;
                Touch = touch;
                HasBreakdown = hasBreakdown;
                HasScore = hasScore;
                BonusRow = bonusRow;
                HasBonus = hasBonus;
            }

            /// <summary>One breakdown row (fuel, driver, maintenance, toll); empty without a breakdown.</summary>
            public Rect CostRow(int index)
            {
                switch (index)
                {
                    case 0:
                        return _row0;
                    case 1:
                        return _row1;
                    case 2:
                        return _row2;
                    default:
                        return _row3;
                }
            }
        }

        /// <summary>Height the card needs, in points.</summary>
        public static float NeededPoints(float touchPoints)
        {
            return PadPoints + HeaderPoints + RoutePoints + GapPoints + BodyPoints + GapPoints
                + Mathf.Max(touchPoints, MapCommandLayout.MinTouchPixels) + PadPoints;
        }

        public static Metrics Evaluate(Rect viewport, float screenWidth, float screenHeight, bool breakdown, bool score)
        {
            return Evaluate(viewport, screenWidth, screenHeight, breakdown, score, false);
        }

        /// <summary>
        /// The card with a warehouse bonus row (<paramref name="bonus"/>, only with a breakdown): the
        /// breakdown column splits into five rows instead of four, the card keeps its size.
        /// </summary>
        public static Metrics Evaluate(Rect viewport, float screenWidth, float screenHeight, bool breakdown, bool score, bool bonus)
        {
            bonus = bonus && breakdown;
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

            var bodyH = BodyPoints * point;
            var bodyY = top - bodyH;
            var gap = ColumnGapPoints * point;
            var earningsW = Mathf.Max(1f, inner * (breakdown ? EarningsShare : EarningsShareAlone));
            var breakdownW = breakdown ? Mathf.Max(1f, inner * BreakdownShare) : 0f;
            var x = card.xMin + pad;
            var earnings = new Rect(x, bodyY, earningsW, bodyH);
            x = earnings.xMax + gap;
            var breakdownRect = default(Rect);
            Rect row0 = default, row1 = default, row2 = default, row3 = default, bonusRow = default;
            if (breakdown)
            {
                breakdownRect = new Rect(x, bodyY, breakdownW, bodyH);
                var rows = bonus ? RowsWithBonus : CostRows;
                var rowH = bodyH / rows;
                var first = bodyY + rowH * (rows - 1);
                row0 = new Rect(x, first, breakdownW, rowH);
                row1 = new Rect(x, first - rowH, breakdownW, rowH);
                row2 = new Rect(x, first - rowH * 2f, breakdownW, rowH);
                row3 = new Rect(x, first - rowH * 3f, breakdownW, rowH);
                if (bonus)
                    bonusRow = new Rect(x, bodyY, breakdownW, rowH);
                x = breakdownRect.xMax + gap;
            }

            var sideW = Mathf.Max(1f, card.xMax - pad - x);
            Rect duration;
            var scoreRect = default(Rect);
            if (score)
            {
                var half = (bodyH - gap) * 0.5f;
                duration = new Rect(x, bodyY + half + gap, sideW, half);
                scoreRect = new Rect(x, bodyY, sideW, half);
            }
            else
            {
                duration = new Rect(x, bodyY, sideW, bodyH);
            }

            var buttonW = Mathf.Min(inner, Mathf.Max(touch * 3f, ButtonMinWidthPoints * point));
            var button = new Rect(card.xMax - pad - buttonW, card.yMin + pad, buttonW, touch);
            return new Metrics(
                card,
                icon,
                title,
                route,
                earnings,
                breakdownRect,
                row0,
                row1,
                row2,
                row3,
                duration,
                scoreRect,
                button,
                point,
                touch,
                breakdown,
                score,
                bonusRow,
                bonus);
        }

        /// <summary>A canvas font size that is <paramref name="points"/> on screen.</summary>
        public static int CanvasFont(float points, float point, float canvasScale)
        {
            var scale = canvasScale < 0.0001f ? 1f : canvasScale;
            return Mathf.Max(1, Mathf.RoundToInt(points * point / scale));
        }
    }
}
