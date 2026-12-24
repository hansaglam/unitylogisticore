using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the facility HUD. Everything sits inside the band between the
    /// shared top bar and the tab bar (<see cref="ShellFrameLayout.Frame"/>), which already respects
    /// the safe area. Sizes are design points on the one scale the whole game uses
    /// (<see cref="UiScale.Screen"/>: screen height / 390, capped by the device's density). Canvas units
    /// are screen pixels divided by the shared 1920×1080, match 0.5 canvas scale. The pieces hug the
    /// corners so the middle of the scene stays open: the ramp summary at the top left, the shipment
    /// summary at the top right (one row; it opens downward into the full card).
    /// </summary>
    public static class FacilityHudLayout
    {
        public const float MarginPoints = UiMetrics.Edge;

        /// <summary>
        /// The most room the ramp summary takes: a caption ("Ramps · 2") over up to
        /// <see cref="SummaryLines"/> lines of counts ("1 loading · 1 free"). The chip drawn hugs its text
        /// and is one count line high (<see cref="RampRowPoints"/>) unless the counts wrap.
        /// </summary>
        public const float RampWidthPoints = 300f;
        public const float RampHeightPoints = 60f;

        /// <summary>The ramp summary with one line of counts: a full touch row high.</summary>
        public const float RampRowPoints = 44f;
        public const float RampMinWidthPoints = 132f;
        public const int SummaryLines = 2;

        /// <summary>Insets of the summary text column inside the ramp chip (icon and status dot on the left).</summary>
        public const float RampTextInsetPoints = 56f;
        public const float RampMaxShare = 0.42f;
        public const float CardWidthPoints = 236f;
        public const float CardMinWidthPoints = 180f;

        /// <summary>The shipment summary row: the title over one line ("General cargo · Ankara"). A full touch row.</summary>
        public const float CardHeaderPoints = 44f;
        public const float CardRowPoints = 20f;
        public const float CardPadPoints = 10f;
        public const int CardRows = 4;

        /// <summary>
        /// A short ramp label ("R1 · 78%", "R2 · Free"): a glass pill with a status dot, wide enough for
        /// the longest short line ("R5 · Yanaşıyor") at <see cref="GaugePoints"/> without clipping, and as high as a badge
        /// (24 December; 24 pt before): the opening view with five ramps has the doors 20 pt apart on a phone, and every
        /// ramp keeps its label.
        /// </summary>
        public const float GaugeWidthPoints = 134f;
        public const float GaugeHeightPoints = UiMetrics.BadgeHeight;
        public const float SiteWidthPoints = 134f;
        public const float SiteHeightPoints = 24f;

        /// <summary>World label text size: the badge size, the smallest the game draws.</summary>
        public const float GaugePoints = 12f;

        /// <summary>Gap between a world label and its anchor, and between a label and what it moves away from.</summary>
        public const float GaugeGapPoints = 6f;

        public const float TitlePoints = 12f;
        public const float BodyPoints = 14f;
        public const float CaptionPoints = 12f;
        public const float StatePoints = 14f;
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
            var point = UiScale.Screen(screenHeight);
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

            // Open: the summary row, then the four detail rows. Closed (and with no shipment): the row alone.
            var fullH = Mathf.Min((CardHeaderPoints + CardRows * CardRowPoints + CardPadPoints) * point, inner.height);
            var emptyH = Mathf.Min(CardHeaderPoints * point, fullH);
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
            var site = new Vector2(SiteWidthPoints * point, SiteHeightPoints * point);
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
        /// <param name="rightOrUp">The label may only move right or up (the construction label: trucks stand left of and below its site).</param>
        public static bool TryAnchoredRect(Metrics metrics, Vector3 screenPoint, Vector2 size, Rect[] avoid, int avoidCount, out Rect rect, bool rightOrUp = false)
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

                    // Above something that lies lower is still a move down.
                    if (rightOrUp && (x < bx - 0.01f || y < by - 0.01f))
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

        /// <summary>
        /// The most a gauge may shift sideways from its door, as a share of its width, to clear a panel, a
        /// button or the screen edge; the door stays under the gauge's middle half. Never up or down.
        /// </summary>
        public const float GaugeNudgeShare = 0.25f;

        /// <summary>Gauge priority: a free ramp's gauge gives way first.</summary>
        public const int GaugePriorityFree = 0;

        /// <summary>Gauge priority: a ramp with a truck (docking or loading) keeps its gauge.</summary>
        public const int GaugePriorityBusy = 1;

        /// <summary>
        /// Same as the overload with priorities, every gauge at the same priority (lower ramp index wins).
        /// </summary>
        public static int LayoutGauges(
            Metrics metrics,
            Vector3[] points,
            int count,
            Vector2 size,
            Rect[] avoid,
            int avoidCount,
            Rect[] blocked,
            int[] order,
            Rect[] rects,
            bool[] shown)
        {
            return LayoutGauges(metrics, points, count, size, avoid, avoidCount, blocked, order, rects, shown, null);
        }

        /// <summary>
        /// Lays out the ramp gauges, deterministically, for door points already projected to the screen
        /// (viewport × screen size). Each gauge is anchored to its own door: centred on the door's x with
        /// its bottom one gap above the door, so it follows the door as the camera pans and zooms. A gauge
        /// is never stacked or moved up or down: when its spot would reach under the top bar or the tab bar,
        /// or covers a gauge already placed, it is hidden. To clear a rect in <paramref name="avoid"/>
        /// (panels, buttons) or the screen's side edge it may shift sideways by at most
        /// <see cref="GaugeNudgeShare"/> of its width (it stays over its door); with no such spot it is hidden.
        /// Gauges are placed by <paramref name="priority"/> (higher first; null means all equal, see
        /// <see cref="GaugePriorityBusy"/>), ties by ramp index, so when doors crowd together at a far zoom
        /// the docking or loading ramps keep their gauges and the free ones give way. A door behind the
        /// camera or off the frame shows no gauge. <paramref name="blocked"/> is scratch of at least
        /// avoidCount + count rects and <paramref name="order"/> of at least count ints; nothing is
        /// allocated. Returns how many gauges are shown.
        /// </summary>
        public static int LayoutGauges(
            Metrics metrics,
            Vector3[] points,
            int count,
            Vector2 size,
            Rect[] avoid,
            int avoidCount,
            Rect[] blocked,
            int[] order,
            Rect[] rects,
            bool[] shown,
            int[] priority)
        {
            return LayoutGauges(metrics, points, count, size, avoid, avoidCount, blocked, order, rects, shown, priority, null);
        }

        /// <summary>
        /// Same, with each gauge's own width in <paramref name="widths"/> (screen pixels, at most
        /// <paramref name="size"/>'s): a gauge takes only the room of what it says, so short labels on doors
        /// close together do not hide each other. Null or a zero entry means the full width.
        /// </summary>
        public static int LayoutGauges(
            Metrics metrics,
            Vector3[] points,
            int count,
            Vector2 size,
            Rect[] avoid,
            int avoidCount,
            Rect[] blocked,
            int[] order,
            Rect[] rects,
            bool[] shown,
            int[] priority,
            float[] widths)
        {
            if (points == null || rects == null || shown == null || blocked == null || order == null)
                return 0;

            count = Mathf.Clamp(count, 0, Mathf.Min(points.Length, Mathf.Min(rects.Length, Mathf.Min(shown.Length, order.Length))));
            var frame = metrics.Frame;
            var avoidN = avoid == null ? 0 : Mathf.Clamp(avoidCount, 0, avoid.Length);
            var n = 0;
            for (var i = 0; i < avoidN && n < blocked.Length; i++)
                blocked[n++] = avoid[i];

            var valid = 0;
            for (var i = 0; i < count; i++)
            {
                shown[i] = false;
                rects[i] = default;
                var p = points[i];
                if (!(p.z > 0f) || float.IsNaN(p.x) || float.IsNaN(p.y)
                    || p.x < frame.xMin || p.x > frame.xMax || p.y < frame.yMin || p.y > frame.yMax)
                    continue;

                // Insertion by priority (higher first), ties by ramp index: the same input always gives the same layout.
                var rank = Priority(priority, i);
                var at = valid;
                while (at > 0 && Priority(priority, order[at - 1]) < rank)
                {
                    order[at] = order[at - 1];
                    at--;
                }

                order[at] = i;
                valid++;
            }

            if (!(size.x > 0f) || !(size.y > 0f) || size.x > frame.width || size.y > frame.height)
                return 0;

            var gap = GaugeGapPoints * metrics.Point;
            var placed = 0;
            var whole = size;
            for (var k = 0; k < valid; k++)
            {
                size = whole;
                var i = order[k];
                var p = points[i];
                if (widths != null && i < widths.Length && widths[i] > 0f && widths[i] < whole.x)
                    size.x = widths[i];
                var centred = p.x - size.x * 0.5f;
                var y = p.y + gap;
                // Never moved up or down: a gauge that would reach under the top bar or the tab bar hides.
                if (y < frame.yMin - 0.01f || y + size.y > frame.yMax + 0.01f)
                    continue;
                // Another gauge on this spot wins (placed first by priority): this one hides, it is not stacked.
                if (!IsClear(centred, y, size, blocked, n, avoidN))
                    continue;

                var reach = size.x * GaugeNudgeShare;
                var best = float.MaxValue;
                var x = 0f;
                Nudge(centred, centred, y, reach, size, frame, blocked, n, ref best, ref x);
                if (best > 0f)
                {
                    Nudge(frame.xMin, centred, y, reach, size, frame, blocked, n, ref best, ref x);
                    Nudge(frame.xMax - size.x, centred, y, reach, size, frame, blocked, n, ref best, ref x);
                    for (var b = 0; b < avoidN; b++)
                    {
                        var a = blocked[b];
                        if (!(a.width > 0f) || !(a.height > 0f) || a.yMax <= y || a.yMin >= y + size.y)
                            continue;

                        Nudge(a.xMax + gap, centred, y, reach, size, frame, blocked, n, ref best, ref x);
                        Nudge(a.xMin - gap - size.x, centred, y, reach, size, frame, blocked, n, ref best, ref x);
                    }
                }

                if (best == float.MaxValue)
                    continue;

                rects[i] = new Rect(x, y, size.x, size.y);
                shown[i] = true;
                placed++;
                if (n < blocked.Length)
                    blocked[n++] = rects[i];
            }

            return placed;
        }

        /// <summary>
        /// Takes <paramref name="x"/> when it is inside the frame, at most <paramref name="reach"/> from the
        /// centred spot, clear of everything in <paramref name="blocked"/>, and nearer than the best so far.
        /// </summary>
        static void Nudge(float x, float centred, float y, float reach, Vector2 size, Rect frame, Rect[] blocked, int n, ref float best, ref float bestX)
        {
            var distance = Mathf.Abs(x - centred);
            if (distance > reach + 0.01f || distance >= best)
                return;
            if (x < frame.xMin - 0.01f || x + size.x > frame.xMax + 0.01f)
                return;
            if (!IsClear(x, y, size, blocked, n))
                return;

            best = distance;
            bestX = x;
        }

        static int Priority(int[] priority, int index)
        {
            return priority != null && index < priority.Length ? priority[index] : GaugePriorityFree;
        }

        static bool IsClear(float x, float y, Vector2 size, Rect[] avoid, int count)
        {
            return IsClear(x, y, size, avoid, count, 0);
        }

        /// <summary>Whether the rect at (x, y) overlaps none of avoid[from .. count).</summary>
        static bool IsClear(float x, float y, Vector2 size, Rect[] avoid, int count, int from)
        {
            var candidate = new Rect(x, y, size.x, size.y);
            for (var i = from; i < count; i++)
            {
                var a = avoid[i];
                if (a.width > 0f && a.height > 0f && candidate.Overlaps(a))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Joins the summary parts with " · " into at most <paramref name="maxLines"/> lines, starting a
        /// new line when the next part would not fit <paramref name="width"/> at <paramref name="fontSize"/>
        /// (the same width estimate the clip uses). Parts after the last line are added to it (the clip
        /// then shortens it). Called only when the counts change.
        /// </summary>
        public static string WrapParts(string[] parts, int count, float fontSize, float width, int maxLines)
        {
            if (parts == null)
                return string.Empty;

            var text = string.Empty;
            var line = string.Empty;
            var lines = 1;
            count = Mathf.Clamp(count, 0, parts.Length);
            for (var i = 0; i < count; i++)
            {
                var part = parts[i];
                if (string.IsNullOrEmpty(part))
                    continue;

                if (line.Length == 0)
                {
                    line = part;
                    continue;
                }

                var joined = line + " · " + part;
                if (lines < maxLines && width > 8f && MapManagementLayout.ClipLine(joined, fontSize, width) != joined)
                {
                    text = text.Length == 0 ? line : text + "\n" + line;
                    line = part;
                    lines++;
                }
                else
                {
                    line = joined;
                }
            }

            if (line.Length > 0)
                text = text.Length == 0 ? line : text + "\n" + line;
            return text;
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
