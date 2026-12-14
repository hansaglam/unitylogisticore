using System.Text;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// fb12 1: the checks on the frame the big job screen opens in, shared by the EditMode test (fresh scene, the
    /// call itself) and the PlayMode test (the running scene, one rendered frame after the tap).
    /// </summary>
    public static class Fb12JobScreenChecks
    {
        /// <summary>
        /// What the player sees in the frame the screen opens: whole tab names (no "…" while they fit), no text row
        /// taller than its text (the gap under the title), the route row in view on 1920×1080, and nothing that a
        /// second layout pass would still change.
        /// </summary>
        public static void AssertFirstFrame(MapJobsView jobs, string label, bool large)
        {
            Assert.IsTrue(jobs.DetailVisible, label + " the job's detail shows at once");
            var card = jobs.RouteCard;
            Assert.IsTrue(card.Visible, label + " the route card shows");
            Assert.AreEqual(1, card.OptionCount, label + " the single-route offer has its one route");
            Assert.AreEqual(0f, jobs.DetailScrollY, 0.01f, label + " opens at the top, not scrolled");
            Assert.IsTrue(card.StepsShown, label);

            var keys = new[] { OpsContent.RouteStepRoute, OpsContent.RouteStepAssign, OpsContent.RouteStepDepart };
            for (var i = 0; i < 3; i++)
            {
                var tab = card.StepLabel(i);
                var whole = Copy(keys[i]);
                var width = tab.rectTransform.rect.width;
                Assert.Greater(width, 8f, label + " tab " + i + " has its width");
                var fits = MapTextFit.Width(tab, whole) <= width;
                TestContext.WriteLine(label + " tab " + i + " \"" + tab.text + "\" width=" + width + " whole=" + MapTextFit.Width(tab, whole));
                Assert.AreNotEqual("…", tab.text, label + " tab " + i + " is not just \"…\"");
                if (fits)
                    Assert.AreEqual(whole, tab.text, label + " tab " + i + " fits, so it reads whole");
                else
                    Assert.AreEqual(MapManagementLayout.ClipLine(tab, whole, width), tab.text, label + " tab " + i + " is cut at its own width");
                Assert.IsTrue(MapTextFit.WordsFit(tab), label + " tab " + i + " stays inside its tab");
            }

            // No row taller than its text at its own width: the title's gap above "Status" came from a title measured
            // at the label's default 100 units (2.6 lines for one).
            AssertNoTallerThanItsText(jobs.DetailNameLabel, 2f, label + " title");
            AssertNoTallerThanItsText(jobs.DetailStatusLabel, 2f, label + " status");
            AssertNoTallerThanItsText(jobs.DetailBodyLabel, 4f, label + " body");
            AssertNoTallerThanItsText(card.TitleLabel, 2f, label + " route title");
            AssertDetailRowsWhole(jobs, label);
            var name = Band(jobs, jobs.DetailNameLabel);
            var status = Band(jobs, jobs.DetailStatusLabel);
            Assert.AreEqual(6f, status.Top - name.Bottom, 0.6f, label + " the status line follows the title");

            var viewport = jobs.DetailViewport;
            var option = card.OptionRect(0);
            TestContext.WriteLine(label + " viewport=" + viewport.rect.height + " scroll=" + ((RectTransform)viewport.parent).rect.height
                + " option=" + Band(jobs, option.GetComponent<Graphic>()).Top + ".." + Band(jobs, option.GetComponent<Graphic>()).Bottom
                + " steps=" + jobs.DetailStepsTop);
            if (large)
            {
                // 1920×1080: the tabs and the route row are on screen without a scroll.
                Assert.AreEqual(((RectTransform)viewport.parent).rect.height, viewport.rect.height, 0.5f, label + " the viewport keeps its height");
                AssertInside(card.StepsRow, viewport, label + " the step tabs are in view");
                AssertInside(option, viewport, label + " the route row is in view");
            }

            // The frame is final: one more layout pass changes nothing.
            var before = Snapshot(jobs.transform);
            jobs.Refresh();
            Canvas.ForceUpdateCanvases();
            var after = Snapshot(jobs.transform);
            Assert.AreEqual(before, after, label + " a second layout pass still moved or changed something");
        }

        /// <summary>
        /// Owner rule fb8-4 (no row is cut) on the detail's text rows: each is exactly as tall as its wrapped text (not
        /// shorter: a truncated line; not taller: a gap) and none ends in "…".
        /// </summary>
        public static void AssertDetailRowsWhole(MapJobsView jobs, string label)
        {
            var rows = new[]
            {
                jobs.DetailNameLabel, jobs.DetailStatusLabel, jobs.DetailCargoTitleLabel, jobs.DetailCargoValueLabel,
                jobs.DetailColdLabel, jobs.DetailRewardTitleLabel, jobs.DetailRewardLabel, jobs.DetailBodyLabel
            };
            var names = new[] { "title", "status", "cargo title", "cargo", "cold", "reward title", "reward", "body" };
            for (var i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                Assert.IsNotNull(row, label + " " + names[i]);
                if (!row.gameObject.activeInHierarchy || string.IsNullOrEmpty(row.text))
                    continue;
                var what = label + " " + names[i] + " \"" + row.text + "\"";
                Assert.IsFalse(row.text.EndsWith("…") || row.text.EndsWith("..."), what + " is cut with an ellipsis");
                var height = row.rectTransform.rect.height;
                Assert.GreaterOrEqual(height + 0.5f, row.preferredHeight, what + " is " + height + " high, shorter than its text (" + row.preferredHeight + "): a line is cut");
                AssertNoTallerThanItsText(row, 4f, what);
                Assert.IsTrue(MapTextFit.WordsFit(row), what + " has a word wider than its row");
            }
        }

        public static void AssertNoTallerThanItsText(Text text, float slack, string label)
        {
            Assert.IsNotNull(text, label);
            if (!text.gameObject.activeInHierarchy || string.IsNullOrEmpty(text.text))
                return;
            var height = text.rectTransform.rect.height;
            var needed = Mathf.Max(text.fontSize * 1.2f, text.preferredHeight + slack);
            Assert.LessOrEqual(height, needed + 0.5f, label + " \"" + text.text + "\" is " + height + " high, its text needs " + needed);
        }

        public static void AssertInside(RectTransform rect, RectTransform viewport, string label)
        {
            var inner = World(rect);
            var outer = World(viewport);
            Assert.IsTrue(rect.gameObject.activeInHierarchy, label + " (shown)");
            Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.5f, label + ": bottom " + inner.yMin + " below the viewport's " + outer.yMin);
            Assert.LessOrEqual(inner.yMax, outer.yMax + 0.5f, label + ": top " + inner.yMax + " above the viewport's " + outer.yMax);
        }

        public struct RowBand
        {
            public float Top;
            public float Bottom;
        }

        public static RowBand Band(MapJobsView jobs, Graphic graphic)
        {
            var corners = new Vector3[4];
            graphic.rectTransform.GetWorldCorners(corners);
            var content = jobs.DetailContent;
            var a = content.InverseTransformPoint(corners[0]).y;
            var b = content.InverseTransformPoint(corners[1]).y;
            return new RowBand { Top = -Mathf.Max(a, b), Bottom = -Mathf.Min(a, b) };
        }

        public static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        public static bool Contains(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin - 0.5f && inner.xMax <= outer.xMax + 0.5f
                && inner.yMin >= outer.yMin - 0.5f && inner.yMax <= outer.yMax + 0.5f;
        }

        public static bool Overlaps(Rect a, Rect b)
        {
            var x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            var y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return x > 0.5f && y > 0.5f;
        }

        /// <summary>Every shown rect and text under <paramref name="root"/>, in hierarchy order, as one comparable string.</summary>
        public static string Snapshot(Transform root)
        {
            var text = new StringBuilder();
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(false))
            {
                text.Append(rect.name).Append(' ')
                    .Append(Round(rect.anchorMin)).Append(Round(rect.anchorMax))
                    .Append(Round(rect.anchoredPosition)).Append(Round(rect.sizeDelta));
                var label = rect.GetComponent<Text>();
                if (label != null)
                    text.Append(" \"").Append(label.text).Append("\" ").Append(label.fontSize);
                text.Append('\n');
            }

            return text.ToString();
        }

        public static string Round(Vector2 value)
        {
            return "(" + Mathf.Round(value.x * 10f) / 10f + "," + Mathf.Round(value.y * 10f) / 10f + ")";
        }

        public static string Copy(string key)
        {
            var locale = LocaleService.CurrentCode;
            foreach (var line in OpsContent.Lines)
            {
                if (line.Key == key)
                    return locale == LocaleCodes.Turkish ? line.Turkish : locale == LocaleCodes.German ? line.German : line.English;
            }

            return key;
        }
    }
}
