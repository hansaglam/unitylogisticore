using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the facility staff screen (personel), in the band between the shared
    /// top bar and the tab bar (<see cref="ShellFrameLayout.Frame"/>, inside the safe area). Sizes are
    /// points as in <see cref="FacilityBuildLayout"/>. The Staff button sits at the bottom right, just
    /// left of the Build button; the open screen fills the frame: a header (title, demo mark, close),
    /// the totals line, the hired staff on the left, the hire options on the right (both scroll), and
    /// a note line along the bottom.
    /// </summary>
    public static class FacilityStaffLayout
    {
        public const float MarginPoints = 10f;
        public const float TouchPoints = 44f;
        public const float EntryWidthPoints = 132f;
        public const float EntryHeightPoints = 48f;
        public const float HeaderPoints = 44f;
        public const float SummaryPoints = 22f;
        public const float NotePoints = 22f;
        public const float PadPoints = 10f;
        public const float GapPoints = 8f;
        public const float HiredShare = 0.4f;

        /// <summary>Column title, then rows: a role header and three-line rows with a button at the right.</summary>
        public const float SectionPoints = 26f;
        public const float RoleRowPoints = 30f;
        public const float RowPoints = 64f;
        public const float RowGapPoints = 6f;
        public const float ButtonWidthPoints = 104f;

        public const float TitlePoints = 16f;
        public const float BodyPoints = 13f;
        public const float CaptionPoints = 12f;
        public const float ButtonPoints = 14f;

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
            public readonly Rect Hired;
            public readonly Rect Hire;
            public readonly Rect Note;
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
                Rect hired,
                Rect hire,
                Rect note,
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
                Hired = hired;
                Hire = hire;
                Note = note;
                Point = point;
                CanvasScale = canvasScale;
                Touch = touch;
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
            var frame = build.Frame;
            var inner = build.Inner;
            var point = build.Point;
            var scale = build.CanvasScale;
            var touch = TouchPoints * point;
            var margin = MarginPoints * point;

            // Left of the Build button, same height and bottom line.
            var entryW = Mathf.Max(touch, Mathf.Min(EntryWidthPoints * point, inner.width * 0.25f));
            var entry = new Rect(build.Entry.xMin - margin - entryW, build.Entry.y, entryW, build.Entry.height);

            var panel = inner;
            var pad = PadPoints * point;
            var gap = GapPoints * point;
            var headerH = Mathf.Max(touch, HeaderPoints * point);
            var header = new Rect(panel.xMin, panel.yMax - headerH, panel.width, headerH);
            var close = new Rect(panel.xMax - touch, panel.yMax - touch, touch, touch);
            var summaryH = SummaryPoints * point;
            var summary = new Rect(panel.xMin + pad, header.yMin - summaryH, Mathf.Max(1f, panel.width - pad * 2f), summaryH);
            var noteH = NotePoints * point;
            var note = new Rect(panel.xMin + pad, panel.yMin + pad * 0.5f, Mathf.Max(1f, panel.width - pad * 2f), noteH);
            var bodyTop = summary.yMin - gap;
            var bodyBottom = note.yMax + gap;
            var bodyH = Mathf.Max(1f, bodyTop - bodyBottom);
            var bodyW = Mathf.Max(1f, panel.width - pad * 2f - gap);
            var hiredW = bodyW * HiredShare;
            var hired = new Rect(panel.xMin + pad, bodyBottom, hiredW, bodyH);
            var hire = new Rect(hired.xMax + gap, bodyBottom, bodyW - hiredW, bodyH);
            return new Metrics(frame, inner, entry, panel, header, close, summary, hired, hire, note, point, scale, touch);
        }
    }
}
