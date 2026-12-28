using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The one panel "Build" and "Staff" share (owner, 28 Dec), bottom centre between the bars: a header row with the two
    /// tabs, what the tab has to say and the close button, then the tab's own cards. Both tabs have the same width, foot and
    /// header, so changing the tab only changes the cards. Sizes are design points; every control's rect is its touch area.
    /// </summary>
    public static class FacilityPanelLayout
    {
        public const float WidthPoints = 653f;
        public const float PadPoints = 8f;
        public const float TopPoints = 2f;
        public const float HeaderPoints = UiMetrics.MinTouch;
        public const float TabPoints = 116f;
        public const float InfoGapPoints = 12f;
        public const float GapPoints = UiMetrics.GapCards;

        public readonly struct Metrics
        {
            public readonly Rect Panel;
            public readonly Rect Header;
            public readonly Rect BuildTab;
            public readonly Rect StaffTab;
            public readonly Rect Info;
            public readonly Rect Close;
            public readonly Rect Body;

            public Metrics(Rect panel, Rect header, Rect buildTab, Rect staffTab, Rect info, Rect close, Rect body)
            {
                Panel = panel;
                Header = header;
                BuildTab = buildTab;
                StaffTab = staffTab;
                Info = info;
                Close = close;
                Body = body;
            }
        }

        /// <param name="inner">The band between the bars, inside the safe area and the margins, in screen pixels.</param>
        /// <param name="bodyPoints">How high the tab's own part is.</param>
        public static Metrics Evaluate(Rect inner, float point, float bodyPoints)
        {
            var pad = PadPoints * point;
            var headerH = HeaderPoints * point;
            var width = Mathf.Min(inner.width, WidthPoints * point);
            var height = Mathf.Min(inner.height, (TopPoints + HeaderPoints + bodyPoints + PadPoints) * point);
            var panel = new Rect(inner.center.x - width * 0.5f, inner.yMin, width, height);
            var header = new Rect(panel.x + pad, panel.yMax - TopPoints * point - headerH, Mathf.Max(0f, width - pad * 2f), headerH);
            var tab = Mathf.Min(TabPoints * point, header.width * 0.25f);
            var build = new Rect(header.x, header.y, tab, headerH);
            var staff = new Rect(build.xMax, header.y, tab, headerH);
            // The close button's box ends where the cards end; its touch area reaches to the panel's edge.
            var close = new Rect(panel.xMax - point - headerH, header.y, headerH, headerH);
            var info = Rect.MinMaxRect(staff.xMax + InfoGapPoints * point, header.yMin, close.xMin, header.yMax);
            var body = Rect.MinMaxRect(header.xMin, panel.yMin + pad, header.xMax, Mathf.Max(panel.yMin + pad, header.yMin));
            return new Metrics(panel, header, build, staff, info, close, body);
        }
    }
}
