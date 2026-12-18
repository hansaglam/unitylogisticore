using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the facility staff panel. The Staff button sits left of the Build button
    /// (<see cref="FacilityBuildLayout"/>). The panel is a glass panel on the right edge of the band between the
    /// top bar and the tab bar, like the map's city panel: at most <see cref="PanelMaxWidthPoints"/> wide and
    /// never more than <see cref="PanelMaxShare"/> of the band, so the facility stays in view beside it. From
    /// the top: the title with the totals line under it and the close button, the two tabs ("Your staff" /
    /// "Hire"), the list, and one note line. Sizes are design points on the game's one scale (<see cref="UiScale.Screen"/>);
    /// every control's rect is its touch area, at least <see cref="TouchPoints"/> each way.
    /// </summary>
    public static class FacilityStaffLayout
    {
        public const float MarginPoints = UiMetrics.Edge;
        public const float TouchPoints = UiMetrics.MinTouch;
        public const float EntryWidthPoints = 116f;
        public const float EntryHeightPoints = 44f;
        public const float PanelMaxWidthPoints = UiMetrics.PanelMaxWidth;
        public const float PanelMaxShare = 0.46f;

        /// <summary>The title with the totals line under it, beside the close button.</summary>
        public const float HeaderPoints = 44f;
        public const float HeaderTitlePoints = 22f;
        public const float SummaryPoints = 14f;
        public const float HeaderTopPoints = 4f;
        public const float TabsPoints = 44f;
        public const float NotePoints = 20f;
        public const float PadPoints = 10f;
        public const float GapPoints = 6f;

        /// <summary>A list's own title row, drawn only when both lists share one scroll (no tabs).</summary>
        public const float SectionPoints = 26f;
        public const float RoleRowPoints = 26f;

        /// <summary>A hired employee's card: role and level, then the salary and what the employee does.</summary>
        public const float RowPoints = 62f;

        /// <summary>A hire option's card: level, then hire price, salary and effect, one under the other.</summary>
        public const float OptionRowPoints = 78f;
        public const float RowGapPoints = 6f;
        public const float ButtonWidthPoints = 84f;

        /// <summary>The dismiss confirm: the question on up to two lines, one line of warning, two buttons.</summary>
        public const float ConfirmPoints = 124f;

        /// <summary>How far the list fades out along its lower edge while there is more to scroll to.</summary>
        public const float ListFadePoints = 14f;

        public const float TitlePoints = 18f;
        public const float BodyPoints = 13f;
        public const float CaptionPoints = 12f;
        public const float ButtonPoints = 15f;

        /// <summary>The smallest type the screen draws, in points.</summary>
        public const float MinReadablePoints = 12f;

        public readonly struct Metrics
        {
            public readonly Rect Frame;
            public readonly Rect Inner;
            public readonly Rect Entry;
            public readonly Rect Panel;
            public readonly Rect Header;
            public readonly Rect Close;
            public readonly Rect Summary;
            public readonly Rect Tabs;
            public readonly Rect TabHired;
            public readonly Rect TabHire;
            public readonly Rect List;
            public readonly Rect Note;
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
                Rect panel,
                Rect header,
                Rect close,
                Rect summary,
                Rect tabs,
                Rect tabHired,
                Rect tabHire,
                Rect list,
                Rect note,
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
                Panel = panel;
                Header = header;
                Close = close;
                Summary = summary;
                Tabs = tabs;
                TabHired = tabHired;
                TabHire = tabHire;
                List = list;
                Note = note;
                Confirm = confirm;
                ConfirmKeep = confirmKeep;
                ConfirmFire = confirmFire;
                Point = point;
                CanvasScale = canvasScale;
                Touch = touch;
            }

            /// <summary>The hired staff's list: the one list rect, shown while its tab is selected.</summary>
            public Rect Hired => List;

            /// <summary>The hire options' list: the same rect, shown while its tab is selected.</summary>
            public Rect Hire => List;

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
            return Evaluate(screenWidth, screenHeight, safeArea, true);
        }

        /// <param name="tabs">False for the one-list variant: no tab row, the list takes its room.</param>
        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, bool tabs)
        {
            return Evaluate(screenWidth, screenHeight, safeArea, tabs, true);
        }

        /// <param name="tabs">False for the one-list variant: no tab row, the list takes its room.</param>
        /// <param name="note">
        /// True while the panel has a line to say under the list (a result or a problem): the line gets its own band,
        /// a full gap under the list. False: the list runs down to the panel's foot.
        /// </param>
        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, bool tabs, bool note)
        {
            var build = FacilityBuildLayout.Evaluate(screenWidth, screenHeight, safeArea);
            var frame = build.Frame;
            var inner = build.Inner;
            var point = build.Point;
            var scale = build.CanvasScale;
            var touch = TouchPoints * point;
            var pad = PadPoints * point;
            var gap = GapPoints * point;

            // Left of the Build button, same height and bottom line.
            var entryW = Mathf.Max(touch, Mathf.Min(EntryWidthPoints * point, inner.width * 0.3f));
            var entry = new Rect(build.Entry.xMin - gap - entryW, build.Entry.y, entryW, build.Entry.height);

            // The right-hand glass panel.
            var panelW = Mathf.Max(Mathf.Min(touch * 4f, inner.width), Mathf.Min(PanelMaxWidthPoints * point, inner.width * PanelMaxShare));
            var panel = new Rect(inner.xMax - panelW, inner.yMin, panelW, inner.height);
            var bodyW = Mathf.Max(1f, panelW - pad * 2f);
            var headerH = Mathf.Min(Mathf.Max(touch, HeaderPoints * point), panel.height);
            var header = new Rect(panel.xMin, panel.yMax - headerH, panelW, headerH);
            var close = new Rect(panel.xMax - touch, panel.yMax - touch, touch, touch);
            var summaryH = SummaryPoints * point;
            var summaryTop = header.yMax - (HeaderTopPoints + HeaderTitlePoints) * point;
            var summary = new Rect(panel.xMin + pad, summaryTop - summaryH, Mathf.Max(1f, bodyW - touch), summaryH);
            var tabsH = tabs ? Mathf.Max(touch, TabsPoints * point) : 0f;
            var tabRow = new Rect(panel.xMin + pad, header.yMin - tabsH, bodyW, tabsH);
            var half = bodyW * 0.5f;
            var tabHired = new Rect(tabRow.xMin, tabRow.yMin, half, tabsH);
            var tabHire = new Rect(tabRow.xMin + half, tabRow.yMin, half, tabsH);
            var noteH = NotePoints * point;
            var noteRect = new Rect(panel.xMin + pad, panel.yMin + gap * 0.5f, bodyW, noteH);
            var listTop = tabRow.yMin - (tabs ? 0f : gap);
            // The note's band and the list never share a pixel: a whole gap lies between them.
            var listBottom = note ? noteRect.yMax + gap : panel.yMin + gap;
            var list = new Rect(panel.xMin + pad, listBottom, bodyW, Mathf.Max(1f, listTop - listBottom));
            if (!note)
                noteRect = new Rect(noteRect.x, noteRect.y, noteRect.width, 0f);

            // The dismiss confirm, over the foot of the panel.
            var confirmH = Mathf.Min(ConfirmPoints * point, Mathf.Max(touch, panel.height - pad * 2f));
            var confirm = new Rect(panel.xMin + pad, panel.yMin + pad, bodyW, confirmH);
            var buttonW = Mathf.Max(touch, (bodyW - pad * 2f - gap) * 0.5f);
            var confirmKeep = new Rect(confirm.xMin + pad, confirm.yMin + gap, buttonW, touch);
            var confirmFire = new Rect(confirm.xMax - pad - buttonW, confirm.yMin + gap, buttonW, touch);
            return new Metrics(
                frame, inner, entry, panel, header, close, summary, tabRow, tabHired, tabHire, list, noteRect,
                confirm, confirmKeep, confirmFire, point, scale, touch);
        }
    }
}
