using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the staff's half of the Facility panel. The Staff button sits left of the Build button
    /// (<see cref="FacilityBuildLayout"/>). The panel is the one both halves share (<see cref="FacilityPanelLayout"/>):
    /// three role cards side by side, or one role's card at the left and its employees beside it; the dismiss question
    /// stands in its middle. Sizes are design points on the game's one scale (<see cref="UiScale.Screen"/>); every
    /// control's rect is its touch area, at least <see cref="TouchPoints"/> each way.
    /// </summary>
    public static class FacilityStaffLayout
    {
        public const float MarginPoints = UiMetrics.Edge;
        public const float TouchPoints = UiMetrics.MinTouch;
        public const float EntryWidthPoints = 116f;
        public const float EntryHeightPoints = 44f;
        public const float GapPoints = UiMetrics.GapCards;

        /// <summary>One card per role: worker, operator, manager.</summary>
        public const int Columns = 3;
        public const float BodyPoints = 175f;

        /// <summary>A role's card, from its top: the picture with the name on its foot, what one does and earns, the levels, the button.</summary>
        public const float PicturePoints = 58f;
        public const float NameTopPoints = 36f;
        public const float NamePoints = 20f;
        public const float LinesTopPoints = 59f;
        public const float LinePoints = 17f;
        public const float LevelsTopPoints = 94f;
        public const float LevelsPoints = 27f;
        public const float CardPadPoints = 9f;
        public const float ButtonBottomPoints = 6f;
        public const float CountTopPoints = 6f;
        public const float CountPoints = 20f;

        /// <summary>A role's employees beside its card: a title row, then one row each.</summary>
        public const float TeamTitlePoints = 26f;
        public const float RowPoints = 44f;
        public const float RowGapPoints = UiMetrics.GapCards;
        public const float ButtonWidthPoints = 78f;

        /// <summary>The dismiss question: up to two lines, one line of warning, two buttons.</summary>
        public const float ConfirmWidthPoints = 340f;
        public const float ConfirmPoints = 124f;
        public const float ConfirmPadPoints = 10f;

        /// <summary>How far the employees fade out along the list's lower edge while there is more to scroll to.</summary>
        public const float ListFadePoints = 14f;

        /// <summary>The smallest type the panel draws, in points.</summary>
        public const float MinReadablePoints = UiType.MinPoints;

        public readonly struct Metrics
        {
            public readonly Rect Frame;
            public readonly Rect Inner;
            public readonly Rect Entry;
            public readonly FacilityPanelLayout.Metrics Shared;
            public readonly float CardWidth;
            public readonly Rect Team;
            public readonly Rect TeamTitle;
            public readonly Rect List;
            public readonly Rect Confirm;
            public readonly Rect ConfirmKeep;
            public readonly Rect ConfirmFire;
            public readonly float Point;
            public readonly float CanvasScale;
            public readonly float Touch;

            public Metrics(
                Rect frame,
                Rect inner,
                Rect entry,
                FacilityPanelLayout.Metrics shared,
                float cardWidth,
                Rect team,
                Rect teamTitle,
                Rect list,
                Rect confirm,
                Rect confirmKeep,
                Rect confirmFire,
                float point,
                float canvasScale,
                float touch)
            {
                Frame = frame;
                Inner = inner;
                Entry = entry;
                Shared = shared;
                CardWidth = cardWidth;
                Team = team;
                TeamTitle = teamTitle;
                List = list;
                Confirm = confirm;
                ConfirmKeep = confirmKeep;
                ConfirmFire = confirmFire;
                Point = point;
                CanvasScale = canvasScale;
                Touch = touch;
            }

            public Rect Panel => Shared.Panel;
            public Rect Close => Shared.Close;

            /// <summary>The screen rect of role card <paramref name="index"/> (0..Columns-1); a role shown with its employees stands on the first.</summary>
            public Rect Card(int index)
            {
                var i = Mathf.Clamp(index, 0, Columns - 1);
                return new Rect(Shared.Body.x + i * (CardWidth + GapPoints * Point), Shared.Body.y, CardWidth, Shared.Body.height);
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
            var build = FacilityBuildLayout.Evaluate(screenWidth, screenHeight, safeArea);
            var inner = build.Inner;
            var point = build.Point;
            var touch = TouchPoints * point;
            var gap = GapPoints * point;

            // Left of the Build button, same height and bottom line.
            var entryW = Mathf.Max(touch, Mathf.Min(EntryWidthPoints * point, inner.width * 0.3f));
            var entry = new Rect(build.Entry.xMin - gap - entryW, build.Entry.y, entryW, build.Entry.height);

            var shared = FacilityPanelLayout.Evaluate(inner, point, BodyPoints);
            var body = shared.Body;
            var cardW = Mathf.Max(0f, (body.width - (Columns - 1) * gap) / Columns);
            var team = Rect.MinMaxRect(body.xMin + cardW + gap, body.yMin, body.xMax, body.yMax);
            var titleH = Mathf.Min(TeamTitlePoints * point, team.height);
            var title = new Rect(team.x, team.yMax - titleH, team.width, titleH);
            var list = Rect.MinMaxRect(team.xMin, team.yMin, team.xMax, title.yMin);

            // The dismiss question, in the middle of the cards: it leaves the header and the list's title whole.
            var pad = ConfirmPadPoints * point;
            var confirmW = Mathf.Min(ConfirmWidthPoints * point, body.width);
            var confirmH = Mathf.Min(ConfirmPoints * point, Mathf.Max(touch, body.height));
            var middle = body.center;
            var confirm = new Rect(middle.x - confirmW * 0.5f, middle.y - confirmH * 0.5f, confirmW, confirmH);
            var buttonW = Mathf.Max(touch, (confirmW - pad * 2f - gap) * 0.5f);
            var keep = new Rect(confirm.xMin + pad, confirm.yMin + gap, buttonW, touch);
            var fire = new Rect(confirm.xMax - pad - buttonW, confirm.yMin + gap, buttonW, touch);
            return new Metrics(build.Frame, inner, entry, shared, cardW, team, title, list, confirm, keep, fire, point, build.CanvasScale, touch);
        }
    }
}
