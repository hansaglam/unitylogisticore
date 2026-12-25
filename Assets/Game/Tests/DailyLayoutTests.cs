using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 7 Daily screen geometry at the three landscape targets: everything inside the safe frame
    /// between the top bar and the tab bar, no overlaps, readable type and touch-sized controls, and room
    /// for the widest day tile amount ("10,000") and the German copy.
    /// </summary>
    public sealed class DailyLayoutTests
    {
        internal static readonly Vector2[] Screens =
        {
            new Vector2(2868f, 1320f),
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f)
        };

        internal static readonly Rect[] Safes =
        {
            new Rect(186f, 60f, 2496f, 1200f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(59f, 21f, 814f, 409f)
        };

        /// <summary>Digits and a comma in the panel's bold built-in font (Arial metrics: 0.556 and 0.278 em).</summary>
        static float BoldWidth(string amount, int size)
        {
            var em = 0f;
            for (var i = 0; i < amount.Length; i++)
                em += char.IsDigit(amount[i]) ? 0.556f : 0.278f;
            return em * size;
        }

        [Test]
        public void Layout_StaysInsideTheFrameWithoutOverlaps()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                var label = w + "x" + h;
                var m = DailyLayout.Evaluate(w, h, safe);
                var frame = ShellFrameLayout.Frame(w, h, safe);
                Assert.AreEqual(frame, m.Frame, label);
                Assert.IsTrue(ShellFrameLayout.Contains(safe, m.Panel), label + " panel in safe area");
                Assert.IsTrue(ShellFrameLayout.Contains(frame, m.Panel), label + " panel in frame");
                Assert.GreaterOrEqual(m.Panel.yMin, AppTabBarLayout.Evaluate(w, h, safe).Top - 0.5f, label + " over the tab bar");

                Rect[] blocks =
                {
                    m.Header, m.Note, m.Login, m.QuestColumn
                };
                foreach (var block in blocks)
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Panel, block), label + " block " + block);
                Assert.IsTrue(ShellFrameLayout.Contains(m.Panel, m.Close), label + " close");
                Assert.IsFalse(m.Login.Overlaps(m.QuestColumn), label + " columns");
                Assert.IsFalse(m.Login.Overlaps(m.Header), label + " login under header");
                Assert.IsFalse(m.QuestColumn.Overlaps(m.Header), label + " quests under header");
                Assert.IsFalse(m.Login.Overlaps(m.Note), label + " login under the note");
                Assert.IsFalse(m.QuestColumn.Overlaps(m.Note), label + " quests under the note");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Header, m.Note), label + " the note is in the header");
                Assert.IsFalse(m.Note.Overlaps(m.Close), label + " the note ends before the close button");

                // Login column: the title with the streak beside it, the week, today's reward with the claim button.
                Assert.IsTrue(ShellFrameLayout.Contains(m.Login, m.LoginTitle), label);
                Assert.IsTrue(ShellFrameLayout.Contains(m.Login, m.Streak), label);
                Assert.IsTrue(ShellFrameLayout.Contains(m.Login, m.Claim), label);
                Assert.IsFalse(m.LoginTitle.Overlaps(m.Streak), label + " the streak is beside the title");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Login, m.Today), label);
                Assert.IsTrue(ShellFrameLayout.Contains(m.Today, m.Claim), label);
                Assert.IsTrue(ShellFrameLayout.Contains(m.Today, m.TodayPicture), label);
                Assert.IsFalse(m.TodayPicture.Overlaps(m.Claim), label + " the picture is beside the button");
                Assert.GreaterOrEqual(m.TodayNext.yMin, m.Claim.yMax - 0.01f, label);
                Assert.GreaterOrEqual(m.TodayTitle.yMin, m.TodayNext.yMax - 0.01f, label);
                Assert.GreaterOrEqual(m.TodayNext.height, DailyLayout.CaptionPoints * m.Point, label + " a line fits over the button");
                for (var i = 0; i < DailyLayout.Days; i++)
                {
                    var tile = m.Tile(i);
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Login, tile), label + " tile " + i);
                    Assert.GreaterOrEqual(m.Streak.yMin, tile.yMax - 0.01f, label + " tile under streak " + i);
                    Assert.GreaterOrEqual(tile.yMin, m.Today.yMax - 0.01f, label + " tile over today's reward " + i);
                    if (i > 0)
                        Assert.IsFalse(tile.Overlaps(m.Tile(i - 1)), label + " tiles " + i);
                    // A day tile carries "Tag 7", its picture and "10,000" one under the other.
                    var canvasW = tile.width / m.CanvasScale;
                    // The amount's real width in the panel's bold font: the character estimate is a fifth too wide for digits.
                    Assert.LessOrEqual(BoldWidth("10,000", m.CanvasFont(DailyLayout.CaptionPoints)), canvasW - 4f, label + " amount fits " + i);
                    Assert.IsTrue(ShellFrameLayout.LabelFits("Tag 7", m.CanvasFont(DailyLayout.CaptionPoints), canvasW - 4f), label + " day fits " + i);
                    Assert.GreaterOrEqual(tile.height, DailyLayout.CaptionPoints * 3f * m.Point, label + " tile tall enough " + i);
                }

                Assert.GreaterOrEqual(m.Claim.height, m.Touch - 0.5f, label + " claim height");
                Assert.GreaterOrEqual(m.Close.height, m.Touch - 0.5f, label + " close height");
                Assert.GreaterOrEqual(m.Close.width, m.Touch - 0.5f, label + " close width");

                // Quest rows: three, stacked, each with a touch-sized button inside it.
                Assert.IsTrue(ShellFrameLayout.Contains(m.QuestColumn, m.QuestTitle), label);
                for (var i = 0; i < DailyLayout.Quests; i++)
                {
                    var row = m.Row(i);
                    var button = m.RowButton(i);
                    Assert.IsTrue(ShellFrameLayout.Contains(m.QuestColumn, row), label + " row " + i);
                    Assert.IsTrue(ShellFrameLayout.Contains(row, button), label + " button in row " + i);
                    Assert.GreaterOrEqual(button.height, m.Touch - 0.5f, label + " button height " + i);
                    Assert.GreaterOrEqual(button.width, m.Touch - 0.5f, label + " button width " + i);
                    Assert.GreaterOrEqual(m.QuestTitle.yMin, row.yMax - 0.01f, label + " row under title " + i);
                    if (i > 0)
                        Assert.IsFalse(row.Overlaps(m.Row(i - 1)), label + " rows " + i);
                    // Two text lines at body and caption size beside the button.
                    Assert.GreaterOrEqual(row.height, (DailyLayout.BodyPoints + DailyLayout.CaptionPoints * 2f) * m.Point, label + " row tall enough " + i);
                    // The words stand between the picture and the button (DailyPictureTests reads the drawn ones).
                    var picture = m.RowPicture(i);
                    Assert.IsTrue(ShellFrameLayout.Contains(row, picture), label + " picture in row " + i);
                    Assert.Greater(picture.width, 40f * m.Point, label + " picture is seen " + i);
                    Assert.Greater(button.xMin - picture.xMax, 140f * m.Point, label + " room for the words " + i);
                }

                // Readable type: every font is at least the minimum readable size in screen points.
                Assert.GreaterOrEqual(m.CanvasFont(DailyLayout.CaptionPoints) * m.CanvasScale, DailyLayout.MinReadablePoints * m.Point - 0.6f, label);
            }
        }

        [Test]
        public void Layout_FillsTheFrameAtEveryTarget()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var m = DailyLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s]);
                var label = Screens[s].x + "x" + Screens[s].y;
                Assert.Greater(m.Login.width, m.Panel.width * 0.4f, label);
                Assert.Greater(m.QuestColumn.width, m.Panel.width * 0.45f, label);
                Assert.Greater(m.Row(0).height, 0f, label);
                Assert.LessOrEqual(m.Row(2).yMin, m.Row(0).yMin, label + " rows go down");
            }
        }
    }
}
