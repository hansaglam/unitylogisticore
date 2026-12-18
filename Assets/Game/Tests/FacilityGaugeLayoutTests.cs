using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The short ramp gauges (<see cref="FacilityHudLayout.LayoutGauges"/>): each anchored to its own door
    /// (centred on it, bottom just above it) and following it, never stacked or moved up or down (at most a
    /// small sideways nudge off a panel or the screen edge); a gauge with no room at its door hides (free
    /// ramps before busy ones) instead of moving. Never overlapping each
    /// other or the panels, never clipped by the frame, the same layout for the same input, at the three
    /// reference screens. Pure geometry: no scene.
    /// </summary>
    public sealed class FacilityGaugeLayoutTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2868f, 1320f),
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(186f, 60f, 2496f, 1200f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(59f, 21f, 814f, 409f)
        };

        [Test]
        public void SeparateDoors_EachGaugeSitsCentredJustAboveItsDoor()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var m = Metrics(s);
                var label = Label(s);
                for (var ramps = 2; ramps <= FacilityHud.MaxRamps; ramps++)
                {
                    // Doors far enough apart for their gauges (at most 1.3 gauge widths, inside the frame).
                    var gap = FacilityHudLayout.GaugeGapPoints * m.Point;
                    var spacing = Mathf.Min(m.GaugeSize.x * 1.3f, (m.Frame.width - m.GaugeSize.x - 2f) / (ramps - 1));
                    var points = Doors(m, ramps, spacing, 0.35f);
                    var result = Layout(m, points, ramps, null, 0, out var shown);
                    AssertClear(m, shown, ramps, null, 0, label);
                    AssertAnchored(m, points, shown, ramps, label);
                    if (spacing < m.GaugeSize.x + gap)
                        continue;

                    Assert.AreEqual(ramps, result, label + " ramps " + ramps);
                    for (var i = 0; i < ramps; i++)
                    {
                        Assert.IsTrue(shown.Shown[i], label + " gauge " + i);
                        Assert.AreEqual(points[i].x, shown.Rects[i].center.x, 0.01f, label + " gauge " + i + " centred on its door");
                    }
                }
            }
        }

        [Test]
        public void CrowdedDoors_HideGaugesButNeverMoveOrOverlapThem()
        {
            float[] spacings = { 0f, 0.1f, 0.35f, 0.6f, 0.9f };
            float[] heights = { 0.1f, 0.35f, 0.6f, 0.85f };
            for (var s = 0; s < Screens.Length; s++)
            {
                var m = Metrics(s);
                var label = Label(s);
                for (var sp = 0; sp < spacings.Length; sp++)
                {
                    for (var h = 0; h < heights.Length; h++)
                    {
                        var points = Doors(m, FacilityHud.MaxRamps, m.GaugeSize.x * spacings[sp], heights[h]);
                        var result = Layout(m, points, FacilityHud.MaxRamps, null, 0, out var shown);
                        var tag = label + " spacing " + spacings[sp] + " height " + heights[h];
                        AssertClear(m, shown, FacilityHud.MaxRamps, null, 0, tag);
                        AssertAnchored(m, points, shown, FacilityHud.MaxRamps, tag);
                        // The first ramp's spot is free when it fits the frame: it always shows.
                        if (Fits(m, points[0]))
                        {
                            Assert.IsTrue(shown.Shown[0], tag + ": the first gauge shows");
                            Assert.GreaterOrEqual(result, 1, tag);
                        }

                        // Every hidden gauge had no room at its own door.
                        for (var i = 0; i < FacilityHud.MaxRamps; i++)
                        {
                            if (!shown.Shown[i])
                                Assert.IsFalse(Fits(m, points[i]) && ClearOf(Anchored(m, points[i]), shown, i), tag + " gauge " + i + " hid with room at its door");
                        }
                    }
                }
            }
        }

        [Test]
        public void CrowdedDoors_BusyRampsKeepTheirGaugesOverFreeOnes()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var m = Metrics(s);
                var label = Label(s);
                // Five doors packed into less than one gauge width: only one gauge fits.
                var points = Doors(m, FacilityHud.MaxRamps, m.GaugeSize.x * 0.1f, 0.4f);
                var priority = new int[FacilityHud.MaxRamps];
                priority[3] = FacilityHudLayout.GaugePriorityBusy;
                var result = Layout(m, points, FacilityHud.MaxRamps, null, 0, priority, out var shown);
                Assert.AreEqual(1, result, label);
                Assert.IsTrue(shown.Shown[3], label + ": the loading ramp keeps its gauge");
                AssertAnchored(m, points, shown, FacilityHud.MaxRamps, label);

                // Two busy ramps: the lower ramp index wins the tie; free ramps give way to both.
                priority[1] = FacilityHudLayout.GaugePriorityBusy;
                Layout(m, points, FacilityHud.MaxRamps, null, 0, priority, out shown);
                Assert.IsTrue(shown.Shown[1], label);
                Assert.IsFalse(shown.Shown[0], label);
                Assert.IsFalse(shown.Shown[3], label);
            }
        }

        [Test]
        public void Gauges_FollowTheirDoorsAsTheCameraMoves()
        {
            var m = Metrics(1);
            var points = Doors(m, 2, m.GaugeSize.x * 1.5f, 0.4f);
            Layout(m, points, 2, null, 0, out var before);
            var shift = new Vector3(37f, -21f, 0f);
            points[0] += shift;
            points[1] += shift;
            Layout(m, points, 2, null, 0, out var after);
            for (var i = 0; i < 2; i++)
            {
                Assert.IsTrue(before.Shown[i] && after.Shown[i]);
                Assert.AreEqual(before.Rects[i].x + shift.x, after.Rects[i].x, 0.01f);
                Assert.AreEqual(before.Rects[i].y + shift.y, after.Rects[i].y, 0.01f);
            }
        }

        [Test]
        public void GaugeWithoutRoomAboveItsDoor_HidesInsteadOfMoving()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var m = Metrics(s);
                var label = Label(s);
                // A door just under the top bar: its gauge would cross the bar, so it hides.
                var points = Doors(m, 2, m.GaugeSize.x * 1.5f, 0.4f);
                points[1] = new Vector3(points[1].x, m.Frame.yMax - m.GaugeSize.y * 0.5f, 10f);
                var result = Layout(m, points, 2, null, 0, out var shown);
                Assert.AreEqual(1, result, label);
                Assert.IsTrue(shown.Shown[0], label);
                Assert.IsFalse(shown.Shown[1], label + ": under the top bar it hides");

                // A door at the frame's side edge: half its gauge would be off screen, so it hides.
                points[1] = new Vector3(m.Frame.xMin + 2f, points[0].y, 10f);
                Layout(m, points, 2, null, 0, out shown);
                Assert.IsFalse(shown.Shown[1], label + ": clipped by the edge it hides");

                // A panel just clipping the spot: the gauge shifts a little sideways and stays over its door.
                points = Doors(m, 2, m.GaugeSize.x * 1.5f, 0.4f);
                var spot = Anchored(m, points[1]);
                var edge = new[] { new Rect(spot.xMax - spot.width * 0.1f, spot.y - 4f, spot.width, spot.height + 8f) };
                result = Layout(m, points, 2, edge, 1, out shown);
                Assert.AreEqual(2, result, label);
                Assert.IsTrue(shown.Shown[1], label + ": a small nudge clears the panel");
                Assert.Less(shown.Rects[1].center.x, points[1].x, label + ": nudged away from the panel");
                Assert.That(points[1].x, Is.InRange(shown.Rects[1].xMin, shown.Rects[1].xMax), label + ": still over its door");
                Assert.AreEqual(spot.y, shown.Rects[1].y, 0.01f, label + ": never moved up or down");
                AssertClear(m, shown, 2, edge, 1, label);
                AssertAnchored(m, points, shown, 2, label);

                // A panel over the door's spot hides the gauge, it does not slide far off the panel.
                points = Doors(m, 2, m.GaugeSize.x * 1.5f, 0.4f);
                var panel = Anchored(m, points[1]);
                panel = new Rect(panel.x + panel.width * 0.5f, panel.y, panel.width, panel.height);
                var avoid = new[] { panel };
                result = Layout(m, points, 2, avoid, 1, out shown);
                Assert.AreEqual(1, result, label);
                Assert.IsFalse(shown.Shown[1], label + ": covered by a panel it hides");
                AssertClear(m, shown, 2, avoid, 1, label);
            }
        }

        [Test]
        public void Gauges_KeepClearOfTheHudPanelsAndTheButtons()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var m = Metrics(s);
                var label = Label(s);
                var build = FacilityBuildLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s], false);
                var staff = FacilityStaffLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s]);
                var avoid = new[] { m.Ramp, m.Card, build.Entry, build.Chip, staff.Entry };

                // Doors along the top band (under the ramp summary and the card), the middle and the bottom
                // band (over the buttons): the gauges shown cover none of them and stay on their doors.
                float[] heights = { 0.05f, 0.5f, 0.92f };
                for (var h = 0; h < heights.Length; h++)
                {
                    var points = Doors(m, FacilityHud.MaxRamps, m.GaugeSize.x * 0.5f, heights[h]);
                    Layout(m, points, FacilityHud.MaxRamps, avoid, avoid.Length, out var shown);
                    var tag = label + " height " + heights[h];
                    AssertClear(m, shown, FacilityHud.MaxRamps, avoid, avoid.Length, tag);
                    AssertAnchored(m, points, shown, FacilityHud.MaxRamps, tag);
                }
            }
        }

        /// <summary>
        /// Visual identity step 7: a gauge takes only the room of what it says, so two short labels on doors closer
        /// than a full gauge both show, side by side, each over its own door.
        /// </summary>
        [Test]
        public void ShortGauges_OnCloseDoors_BothShow()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var m = Metrics(s);
                var label = Label(s);
                var points = Doors(m, 2, m.GaugeSize.x * 0.6f, 0.5f);
                var blocked = new Rect[2];
                var order = new int[FacilityHud.MaxRamps];
                var rects = new Rect[FacilityHud.MaxRamps];
                var shown = new bool[FacilityHud.MaxRamps];

                Assert.AreEqual(1, FacilityHudLayout.LayoutGauges(m, points, 2, m.GaugeSize, null, 0, blocked, order, rects, shown, null, null), label + " full widths: one gives way");

                var widths = new[] { m.GaugeSize.x * 0.5f, m.GaugeSize.x * 0.5f };
                Assert.AreEqual(2, FacilityHudLayout.LayoutGauges(m, points, 2, m.GaugeSize, null, 0, blocked, order, rects, shown, null, widths), label + " short widths: both show");
                Assert.IsFalse(rects[0].Overlaps(rects[1]), label);
                for (var i = 0; i < 2; i++)
                {
                    Assert.AreEqual(widths[i], rects[i].width, 0.01f, label + " gauge " + i + " width");
                    Assert.AreEqual(points[i].x, rects[i].center.x, 0.01f, label + " gauge " + i + " over its door");
                }
            }
        }

        [Test]
        public void SameInput_GivesTheSameLayout()
        {
            var m = Metrics(2);
            var points = Doors(m, 5, m.GaugeSize.x * 0.2f, 0.4f);
            Layout(m, points, 5, null, 0, out var first);
            for (var run = 0; run < 3; run++)
            {
                Layout(m, points, 5, null, 0, out var again);
                for (var i = 0; i < 5; i++)
                {
                    Assert.AreEqual(first.Shown[i], again.Shown[i]);
                    Assert.AreEqual(first.Rects[i], again.Rects[i]);
                }
            }
        }

        [Test]
        public void DoorsOffFrameOrBehindTheCamera_HideOnlyTheirGauges()
        {
            var m = Metrics(1);
            var points = Doors(m, 3, m.GaugeSize.x * 1.5f, 0.4f);
            points[0] = new Vector3(points[0].x, points[0].y, -1f);
            points[2] = new Vector3(m.Frame.xMax + 50f, points[2].y, 10f);
            var result = Layout(m, points, 3, null, 0, out var shown);
            Assert.AreEqual(1, result);
            Assert.IsFalse(shown.Shown[0], "behind the camera");
            Assert.IsTrue(shown.Shown[1]);
            Assert.IsFalse(shown.Shown[2], "off the frame");
        }

        [Test]
        public void ShortGaugeText_FitsTheGaugeInEveryLanguageAndReads()
        {
            Assert.GreaterOrEqual(FacilityHudLayout.GaugePoints, FacilityHudLayout.MinReadablePoints);
            // Inner width in points: the gauge less its side padding (6 pt each side).
            var width = FacilityHudLayout.GaugeWidthPoints - 12f;
            string[] keys = { OpsContent.FacilityGaugeLoading, OpsContent.FacilityGaugeDocking, OpsContent.FacilityGaugeFree };
            string[] percents = { "100%", "%100", "100 %" };
            for (var k = 0; k < keys.Length; k++)
            {
                var line = Find(keys[k]);
                string[] values = { line.English, line.Turkish, line.German };
                for (var l = 0; l < values.Length; l++)
                {
                    Assert.IsTrue(values[l].StartsWith("R{0}"), keys[k] + " is short: " + values[l]);
                    var text = string.Format(values[l], "5", percents[l]);
                    Assert.AreEqual(text, MapManagementLayout.ClipLine(text, FacilityHudLayout.GaugePoints, width), keys[k] + " " + l + " fits");
                }
            }

            Assert.AreEqual("R1 · %78", string.Format(Find(OpsContent.FacilityGaugeLoading).Turkish, "1", "%78"));
            Assert.AreEqual("R2 · Boş", string.Format(Find(OpsContent.FacilityGaugeFree).Turkish, "2"));
            Assert.AreEqual("R2 · Free", string.Format(Find(OpsContent.FacilityGaugeFree).English, "2"));
        }

        [Test]
        public void RampSummary_CopyHasNoPluralNouns()
        {
            // Count next to a label or an adjective: correct for one and for many in all three languages.
            Assert.AreEqual("Ramps · 2", string.Format(Find(OpsContent.FacilityRampsTitle).English, "2"));
            Assert.AreEqual("1 loading", string.Format(Find(OpsContent.FacilityRampsLoading).English, "1"));
            Assert.AreEqual("1 free", string.Format(Find(OpsContent.FacilityRampsFree).English, "1"));
            Assert.AreEqual("1 yükleniyor", string.Format(Find(OpsContent.FacilityRampsLoading).Turkish, "1"));
            Assert.AreEqual("3 frei", string.Format(Find(OpsContent.FacilityRampsFree).German, "3"));
            string[] keys = { OpsContent.FacilityRampsTitle, OpsContent.FacilityRampsLoading, OpsContent.FacilityRampsDocking, OpsContent.FacilityRampsFree };
            for (var i = 0; i < keys.Length; i++)
            {
                var line = Find(keys[i]);
                StringAssert.Contains("{0}", line.English, keys[i]);
                StringAssert.Contains("{0}", line.Turkish, keys[i]);
                StringAssert.Contains("{0}", line.German, keys[i]);
            }

            // Every language's longest case (5 ramps, all three kinds) wraps into the box's two lines
            // and no line is clipped.
            var column = FacilityHudLayout.RampWidthPoints - FacilityHudLayout.RampTextInsetPoints;
            for (var l = 0; l < 3; l++)
            {
                var parts = new string[3];
                string[] lineKeys = { OpsContent.FacilityRampsLoading, OpsContent.FacilityRampsDocking, OpsContent.FacilityRampsFree };
                for (var k = 0; k < 3; k++)
                {
                    var line = Find(lineKeys[k]);
                    var template = l == 0 ? line.English : l == 1 ? line.Turkish : line.German;
                    parts[k] = string.Format(template, k == 2 ? "3" : "1");
                }

                var text = FacilityHudLayout.WrapParts(parts, 3, FacilityHudLayout.StatePoints, column, FacilityHudLayout.SummaryLines);
                var lines = text.Split('\n');
                Assert.LessOrEqual(lines.Length, FacilityHudLayout.SummaryLines, text);
                for (var i = 0; i < lines.Length; i++)
                    Assert.AreEqual(lines[i], MapManagementLayout.ClipLine(lines[i], FacilityHudLayout.StatePoints, column), "language " + l + " line " + i + " fits");
                StringAssert.Contains(parts[0], text);
                StringAssert.Contains(parts[2], text);
            }

            // Two kinds fit one line in English: "1 loading · 1 free".
            Assert.AreEqual("1 loading · 1 free", FacilityHudLayout.WrapParts(new[] { "1 loading", "1 free" }, 2, FacilityHudLayout.StatePoints, column, 2));
        }

        static OpsContent.Line Find(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i];
            }

            Assert.Fail("missing line " + key);
            return default;
        }

        sealed class Placed
        {
            public readonly Rect[] Rects = new Rect[FacilityHud.MaxRamps];
            public readonly bool[] Shown = new bool[FacilityHud.MaxRamps];
        }

        static int Layout(FacilityHudLayout.Metrics m, Vector3[] points, int count, Rect[] avoid, int avoidCount, out Placed placed)
        {
            return Layout(m, points, count, avoid, avoidCount, null, out placed);
        }

        static int Layout(FacilityHudLayout.Metrics m, Vector3[] points, int count, Rect[] avoid, int avoidCount, int[] priority, out Placed placed)
        {
            placed = new Placed();
            var blocked = new Rect[avoidCount + FacilityHud.MaxRamps];
            var order = new int[FacilityHud.MaxRamps];
            return FacilityHudLayout.LayoutGauges(m, points, count, m.GaugeSize, avoid, avoidCount, blocked, order, placed.Rects, placed.Shown, priority);
        }

        /// <summary>The gauge's one spot: centred on the door, its bottom one gap above it.</summary>
        static Rect Anchored(FacilityHudLayout.Metrics m, Vector3 door)
        {
            var gap = FacilityHudLayout.GaugeGapPoints * m.Point;
            return new Rect(door.x - m.GaugeSize.x * 0.5f, door.y + gap, m.GaugeSize.x, m.GaugeSize.y);
        }

        static bool Fits(FacilityHudLayout.Metrics m, Vector3 door)
        {
            return door.z > 0f && ShellFrameLayout.Contains(m.Frame, Anchored(m, door));
        }

        static bool ClearOf(Rect rect, Placed placed, int skip)
        {
            for (var i = 0; i < placed.Shown.Length; i++)
            {
                if (i != skip && placed.Shown[i] && rect.Overlaps(placed.Rects[i]))
                    return false;
            }

            return true;
        }

        static void AssertAnchored(FacilityHudLayout.Metrics m, Vector3[] points, Placed placed, int count, string label)
        {
            for (var i = 0; i < count; i++)
            {
                if (!placed.Shown[i])
                    continue;

                var expected = Anchored(m, points[i]);
                var reach = m.GaugeSize.x * FacilityHudLayout.GaugeNudgeShare + 0.01f;
                Assert.LessOrEqual(Mathf.Abs(points[i].x - placed.Rects[i].center.x), reach, label + " gauge " + i + " over its door, at most a small nudge sideways");
                Assert.AreEqual(expected.y, placed.Rects[i].y, 0.01f, label + " gauge " + i + " just above its door");
                Assert.Greater(placed.Rects[i].yMin, points[i].y, label + " gauge " + i + " above its door");
            }
        }

        static void AssertClear(FacilityHudLayout.Metrics m, Placed placed, int count, Rect[] avoid, int avoidCount, string label)
        {
            for (var i = 0; i < count; i++)
            {
                if (!placed.Shown[i])
                    continue;

                var rect = placed.Rects[i];
                Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, rect), label + " gauge " + i + " " + rect + " inside " + m.Frame);
                Assert.AreEqual(m.GaugeSize.x, rect.width, 0.01f, label + " gauge " + i + " whole width");
                Assert.AreEqual(m.GaugeSize.y, rect.height, 0.01f, label + " gauge " + i + " whole height");
                for (var j = i + 1; j < count; j++)
                {
                    if (placed.Shown[j])
                        Assert.IsFalse(rect.Overlaps(placed.Rects[j]), label + " gauges " + i + " and " + j);
                }

                for (var a = 0; a < avoidCount; a++)
                    Assert.IsFalse(rect.Overlaps(avoid[a]), label + " gauge " + i + " over avoid " + a);
            }
        }

        /// <summary>Doors left to right around the frame centre, <paramref name="spacing"/> pixels apart, at a share of the frame height.</summary>
        static Vector3[] Doors(FacilityHudLayout.Metrics m, int count, float spacing, float height)
        {
            var points = new Vector3[FacilityHud.MaxRamps];
            var y = m.Frame.yMin + m.Frame.height * height;
            var start = m.Frame.center.x - spacing * (count - 1) * 0.5f;
            for (var i = 0; i < count; i++)
                points[i] = new Vector3(start + spacing * i, y, 10f);
            return points;
        }

        static FacilityHudLayout.Metrics Metrics(int screen)
        {
            return FacilityHudLayout.Evaluate(Screens[screen].x, Screens[screen].y, Safes[screen]);
        }

        static string Label(int screen)
        {
            return Screens[screen].x + "x" + Screens[screen].y;
        }
    }
}
