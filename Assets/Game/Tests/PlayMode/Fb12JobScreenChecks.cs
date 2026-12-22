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
            // fb13 (owner decision): a short viewport (a landscape phone) opens the compact head; 1920×1080 keeps the
            // full detail.
            Assert.AreEqual(!large, jobs.DetailCompact, label + (large ? " a tall viewport keeps the full detail" : " a short viewport opens the compact head"));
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
            if (!jobs.DetailCompact)
            {
                var name = Band(jobs, jobs.DetailNameLabel);
                var status = Band(jobs, jobs.DetailStatusLabel);
                Assert.AreEqual(6f, status.Top - name.Bottom, 0.6f, label + " the status line follows the title");
            }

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
            else
            {
                AssertCompactHead(jobs, label);
            }

            // Owner rule fb8-4: unscrolled, the viewport's bottom edge cuts no row.
            AssertNoRowCutAtTheFold(jobs, label);

            // The frame is final: one more layout pass changes nothing.
            var before = Snapshot(jobs.transform);
            jobs.Refresh();
            Canvas.ForceUpdateCanvases();
            var after = Snapshot(jobs.transform);
            Assert.AreEqual(before, after, label + " a second layout pass still moved or changed something");
        }

        /// <summary>
        /// fb13 (owner decision on fb12 open point 1, a short viewport): the job opens unscrolled with a compact head
        /// pinned at the detail's top: the job's name, its reward and offer countdown on one line (the name whole, never
        /// "…"; the reward and countdown may take a compact form or drop back to their own rows), then the step tabs
        /// with their whole labels; the first route row is in view under them.
        /// </summary>
        public static void AssertCompactHead(MapJobsView jobs, string label)
        {
            Assert.IsTrue(jobs.DetailCompact, label + " the compact head");
            var head = jobs.DetailHeadRect;
            var name = jobs.DetailNameLabel;
            var tail = jobs.DetailHeadTailLabel;
            var card = jobs.RouteCard;
            var viewport = jobs.DetailViewport;
            var detail = (RectTransform)viewport.parent.parent;
            Assert.IsTrue(head.gameObject.activeInHierarchy, label + " the head shows");
            Assert.IsTrue(name.transform.IsChildOf(head), label + " the job's name sits in the pinned head, not in the scrolled part");
            Assert.IsTrue(card.StepsRow.IsChildOf(head), label + " the step tabs sit in the pinned head");
            Assert.IsTrue(Contains(World(detail), World(head)), label + " the head is inside the detail");
            Assert.GreaterOrEqual(World(head).yMin, World(viewport).yMax - 0.5f, label + " the scrolled part starts under the head");
            Assert.AreEqual(World(detail).yMax, World(head).yMax, 0.5f, label + " the head is at the detail's top");

            // The name: whole, on one line, inside the detail and clear of the close button.
            Assert.IsTrue(name.gameObject.activeInHierarchy, label + " the job's name shows");
            Assert.IsFalse(name.text.EndsWith("…") || name.text.EndsWith("..."), label + " \"" + name.text + "\" is cut");
            Assert.LessOrEqual(MapTextFit.Width(name, name.text), name.rectTransform.rect.width + 0.5f, label + " the whole name fits its row");
            Assert.AreEqual(1, name.cachedTextGenerator.lineCount, label + " the name is one line: \"" + name.text + "\"");
            AssertNoTallerThanItsText(name, 2f, label + " name");
            Assert.GreaterOrEqual(name.rectTransform.rect.height + 0.5f, name.preferredHeight, label + " the name's line is not cut");
            var nameRect = World(name.rectTransform);
            Assert.IsTrue(Contains(World(detail), nameRect), label + " the name is inside the detail");
            AssertClearOfClose(jobs, nameRect, label + " the name");

            // The tail: " · reward · countdown" right after the name on the same line, or the compact form that fits.
            var expected = "";
            if (jobs.HeadShowsReward)
                expected += MapJobsView.HeadSeparator + jobs.HeadRewardText;
            if (jobs.HeadShowsCountdown)
                expected += MapJobsView.HeadSeparator + jobs.HeadCountdownText;
            TestContext.WriteLine(label + " head \"" + name.text + "\" + \"" + tail.text + "\" name=" + name.fontSize + " tail=" + tail.fontSize
                + " width=" + name.rectTransform.rect.width + "+" + tail.rectTransform.rect.width + " of " + head.rect.width);
            Assert.AreEqual(expected, tail.gameObject.activeInHierarchy ? tail.text : "", label + " the head's tail");
            if (expected.Length > 0)
            {
                var tailRect = World(tail.rectTransform);
                Assert.AreEqual(1, tail.cachedTextGenerator.lineCount, label + " the tail is on the name's line");
                Assert.LessOrEqual(MapTextFit.Width(tail, tail.text), tail.rectTransform.rect.width + 0.5f, label + " the whole tail shows");
                Assert.AreEqual(nameRect.yMin, tailRect.yMin, 0.5f, label + " the tail shares the name's line");
                Assert.AreEqual(nameRect.xMax, tailRect.xMin, 1.5f, label + " the tail follows the name");
                Assert.IsTrue(Contains(World(detail), tailRect), label + " the tail is inside the detail");
                AssertClearOfClose(jobs, tailRect, label + " the tail");
                Assert.LessOrEqual(tail.fontSize, name.fontSize, label + " the tail is never larger than the name");
                Assert.GreaterOrEqual(tail.fontSize, jobs.DetailCargoTitleLabel.fontSize, label + " the tail is at least the label size");
                AssertNoTallerThanItsText(tail, 2f, label + " tail");
            }

            // What the head does not carry stays in the rows below; what it carries is not repeated there.
            var reward = jobs.DetailRewardLabel;
            if (jobs.HeadShowsReward)
                Assert.IsFalse(reward.gameObject.activeInHierarchy && reward.text.Length > 0, label + " the reward is not repeated below");
            else if (jobs.HeadRewardText.Length > 0)
                Assert.AreEqual(jobs.HeadRewardText, reward.text, label + " a reward the line has no room for keeps its row");
            var body = jobs.DetailBodyLabel.text ?? "";
            if (jobs.HeadShowsCountdown)
                StringAssert.DoesNotContain(jobs.HeadCountdownValue, body, label + " the countdown is not repeated below");
            else if (jobs.HeadCountdownValue.Length > 0)
                StringAssert.Contains(jobs.HeadCountdownValue, body, label + " a countdown the line has no room for keeps its line");

            // fb14 (owner test): the head's countdown says it is the offer's ("Teklif 14 dk", "Offer 14 min",
            // "Angebot 14 Min."), so it is not read as the travel time. The facts line it drops back to already says so.
            if (jobs.HeadCountdownValue.Length > 0)
            {
                var named = string.Format(LocaleService.CurrentCulture, Copy(OpsContent.CountdownOfferShort), jobs.HeadCountdownValue);
                Assert.AreEqual(named, jobs.HeadCountdownText, label + " the head's countdown is labelled as the offer's");
                StringAssert.StartsWith(OfferLabel(), jobs.HeadCountdownText, label + " the head's countdown starts with the offer label");
                if (jobs.HeadShowsCountdown)
                    StringAssert.EndsWith(MapJobsView.HeadSeparator + named, tail.text, label + " the line ends with the labelled countdown");
            }

            // The step tabs under the line, with their whole labels.
            Assert.IsTrue(card.StepsShown, label);
            Assert.IsFalse(card.StepsPinned, label + " the head needs no backdrop over scrolled rows");
            Assert.IsTrue(Contains(World(head), World(card.StepsRow)), label + " the tabs are inside the head");
            Assert.GreaterOrEqual(nameRect.yMin, World(card.StepsRow).yMax - 0.5f, label + " the tabs are under the name");
            AssertClearOfClose(jobs, World(card.StepsRow), label + " the tabs");
            var keys = new[] { OpsContent.RouteStepRoute, OpsContent.RouteStepAssign, OpsContent.RouteStepDepart };
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(Copy(keys[i]), card.StepLabel(i).text, label + " tab " + i + " reads its whole label");
                Assert.LessOrEqual(MapTextFit.Width(card.StepLabel(i), card.StepLabel(i).text), card.StepLabel(i).rectTransform.rect.width + 0.5f, label + " tab " + i + " fits");
                Assert.IsTrue(card.StepButton(i).interactable && card.StepButton(i).gameObject.activeInHierarchy, label + " tab " + i + " takes taps");
            }

            // The first route row, whole, in view under the head; the card's "Choose a route" title gives way to the lit
            // "Route" tab.
            Assert.IsFalse(card.TitleLabel.gameObject.activeInHierarchy, label + " the lit Route tab names the section");
            AssertInside(card.OptionRect(0), viewport, label + " the first route row is in view");
            Assert.AreEqual(((RectTransform)viewport.parent).rect.height, viewport.rect.height, 0.5f, label + " the viewport keeps its height");
        }

        /// <summary>fb13: a scroll moves the rows under the head; the head (name, tail, tabs) does not move.</summary>
        public static void AssertHeadStaysPinned(MapJobsView jobs, string label)
        {
            var content = jobs.DetailContent;
            var viewport = jobs.DetailViewport;
            var card = jobs.RouteCard;
            var name = World(jobs.DetailNameLabel.rectTransform);
            var tail = World(jobs.DetailHeadTailLabel.rectTransform);
            var steps = World(card.StepsRow);
            var room = Mathf.Max(0f, content.sizeDelta.y - viewport.rect.height);
            Assert.Greater(room, 0f, label + " the detail scrolls on a short viewport (its facts follow the route)");
            content.anchoredPosition = new Vector2(0f, room);
            jobs.DetailScrollRect.onValueChanged.Invoke(Vector2.zero);
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(name, World(jobs.DetailNameLabel.rectTransform), label + " the name stays at the top");
            Assert.AreEqual(tail, World(jobs.DetailHeadTailLabel.rectTransform), label + " the reward and countdown stay at the top");
            Assert.AreEqual(steps, World(card.StepsRow), label + " the tabs stay at the top");
            for (var i = 0; i < 3; i++)
                Assert.IsTrue(card.StepButton(i).interactable && card.StepButton(i).gameObject.activeInHierarchy, label + " tab " + i + " still takes taps");

            // The Route tab brings the route rows back under the head.
            card.StepButton(0).onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(0f, jobs.DetailScrollY, 0.5f, label + " the Route tab scrolls back to the route rows");
            Assert.AreEqual(name, World(jobs.DetailNameLabel.rectTransform), label + " the name did not move");
            Assert.AreEqual(steps, World(card.StepsRow), label + " the tabs did not move");
            AssertInside(card.OptionRect(0), viewport, label + " the first route row is in view again");
        }

        /// <summary>Owner rule fb8-4: at scroll 0 no detail row crosses the viewport's bottom edge.</summary>
        public static void AssertNoRowCutAtTheFold(MapJobsView jobs, string label)
        {
            if (jobs.DetailScrollY > 0.5f)
                return;
            var bottom = jobs.DetailViewport.rect.height;
            foreach (var graphic in jobs.DetailContent.GetComponentsInChildren<Graphic>(false))
            {
                var text = graphic as Text;
                if (text != null ? string.IsNullOrEmpty(text.text) : graphic.GetComponent<Selectable>() == null)
                    continue;
                var band = Band(jobs, graphic);
                if (band.Bottom - band.Top <= 0.5f)
                    continue;
                Assert.IsFalse(band.Top < bottom - 0.5f && band.Bottom > bottom + 0.5f,
                    label + ": the viewport's bottom edge cuts " + graphic.name + " [" + band.Top + ", " + band.Bottom + "] at " + bottom);
            }
        }

        static void AssertClearOfClose(MapJobsView jobs, Rect rect, string label)
        {
            var close = jobs.DetailCloseRect;
            if (close != null && close.gameObject.activeInHierarchy)
                Assert.IsFalse(Overlaps(rect, World(close)), label + " is clear of the detail's close button");
            var management = jobs.GetComponentInParent<MapManagementPanel>();
            if (management != null && management.CloseButton != null && management.CloseButton.gameObject.activeInHierarchy)
                Assert.IsFalse(Overlaps(rect, World((RectTransform)management.CloseButton.transform)), label + " is clear of the panel's close button");
        }

        /// <summary>The owner's offer label at the start of the phone head's countdown, in the current language.</summary>
        public static string OfferLabel()
        {
            var locale = LocaleService.CurrentCode;
            return locale == LocaleCodes.Turkish ? "Teklif " : locale == LocaleCodes.German ? "Angebot " : "Offer ";
        }

        /// <summary>
        /// fb14 (owner test, a short viewport): exactly one close control stands in the job detail's top right corner,
        /// the panel's own ×, which keeps the corner's behaviour (a one-tap job returns where it came from, else the
        /// panel closes); the detail's second × under it is gone. Its touch area is at least 44 × 44 pt
        /// (<see cref="MapCommandLayout.TouchPixels"/> on a <paramref name="screenWidth"/> × <paramref name="screenHeight"/>
        /// screen), it takes taps, and the head's line and tabs keep clear of it.
        /// </summary>
        public static void AssertOneCloseInTheCorner(MapJobsView jobs, float screenWidth, float screenHeight, string label)
        {
            Assert.IsTrue(jobs.DetailCompact, label + " the compact head");
            var management = jobs.GetComponentInParent<MapManagementPanel>();
            Assert.IsNotNull(management, label + " the jobs view sits in the management panel");
            var detail = World((RectTransform)jobs.DetailViewport.parent.parent);
            var head = World(jobs.DetailHeadRect);
            var closeSprite = MapPanelIcons.Get(MapPanelIcons.Close);
            Assert.IsNotNull(closeSprite, label + " the close icon loads");

            // Every shown × in the corner: right half of the detail, from the head's bottom up to the panel's top.
            var found = new StringBuilder();
            var count = 0;
            Button corner = null;
            foreach (var image in management.GetComponentsInChildren<Image>(false))
            {
                if (!image.gameObject.activeInHierarchy || image.sprite == null || image.sprite.name != closeSprite.name)
                    continue;
                var button = image.GetComponentInParent<Button>();
                var rect = World(button != null ? (RectTransform)button.transform : image.rectTransform);
                if (rect.center.x < detail.center.x || rect.center.y < head.yMin)
                    continue;
                count++;
                corner = button;
                found.Append(' ').Append(button != null ? button.name : image.name).Append(rect);
            }

            Assert.AreEqual(1, count, label + " one close control in the detail's top right, found" + found);
            Assert.IsFalse(jobs.DetailCloseVisible, label + " the detail's own × gives way to the panel's");
            Assert.AreSame(management.CloseButton, corner, label + " the corner's × is the panel's");
            Assert.IsTrue(corner.interactable && corner.enabled, label + " the × takes taps");
            Assert.IsNotNull(corner.targetGraphic, label);
            Assert.IsTrue(corner.targetGraphic.raycastTarget, label + " the × is hit-tested");
            var need = MapCommandLayout.TouchPixels(screenWidth, screenHeight) - 0.5f;
            var hit = management.CloseHitPixels();
            Assert.GreaterOrEqual(hit.width, need, label + " the × is at least 44 pt wide " + hit);
            Assert.GreaterOrEqual(hit.height, need, label + " the × is at least 44 pt high " + hit);

            // It is the detail's top right: its right edge at the detail's (within the panel's padding). Owner, 22 Dec: it
            // may share the row of the job's name (the layout of 21 Dec), clear of the name and of the tabs.
            var close = World((RectTransform)corner.transform);
            Assert.LessOrEqual(Mathf.Abs(close.xMax - detail.xMax), close.width * 0.5f, label + " the × is at the detail's right edge");
            AssertClearOfClose(jobs, World(jobs.DetailNameLabel.rectTransform), label + " the name");
            AssertClearOfClose(jobs, World(jobs.RouteCard.StepsRow), label + " the tabs");
        }

        /// <summary>
        /// Owner, 22 Dec: the offer countdown is in the head's line or, where that is too narrow, at the end of the row
        /// right under it: exactly once in what the player sees first, named as the offer's and whole.
        /// </summary>
        public static void AssertOfferCountdownShowsOnce(MapJobsView jobs, string label)
        {
            var value = jobs.HeadCountdownValue;
            Assert.Greater(value.Length, 0, label + " the offer has a countdown");
            var head = World(jobs.DetailHeadRect);
            var viewport = World(jobs.DetailViewport);
            var shown = 0;
            Text only = null;
            foreach (var text in jobs.DetailViewport.parent.parent.GetComponentsInChildren<Text>(false))
            {
                if (!text.enabled || !text.text.Contains(value))
                    continue;
                var rect = World(text.rectTransform);
                if (!rect.Overlaps(text.transform.IsChildOf(jobs.DetailHeadRect) ? head : viewport))
                    continue;
                shown++;
                only = text;
            }

            Assert.AreEqual(1, shown, label + " the offer countdown shows exactly once");
            Assert.AreSame(jobs.HeadShowsCountdown ? jobs.DetailHeadTailLabel : jobs.OfferCountdownLabel, only, label + " it is in the head's line or right under it");
            StringAssert.EndsWith(jobs.HeadCountdownText, only.text, label + " the countdown is whole");
            StringAssert.StartsWith(OfferLabel(), jobs.HeadCountdownText, label + " it is named as the offer's");
            Assert.LessOrEqual(MapTextFit.Width(only, only.text), only.rectTransform.rect.width + 0.5f, label + " the countdown is not cut");
            Assert.IsTrue(Contains(head, World(only.rectTransform)), label + " the countdown is in the pinned head");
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
