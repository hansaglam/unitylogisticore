using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The short ramp gauges laid out together (<see cref="FacilityHudLayout.LayoutGauges"/>): above
    /// their doors, never overlapping each other or the panels, never clipped by the frame, the same
    /// layout for the same input, at the three reference screens. Pure geometry: no scene.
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
                    Assert.AreEqual(ramps, result, label + " ramps " + ramps);
                    AssertClear(m, shown, ramps, null, 0, label);
                    if (spacing < m.GaugeSize.x + gap)
                        continue;

                    for (var i = 0; i < ramps; i++)
                    {
                        Assert.IsTrue(shown.Shown[i], label + " gauge " + i);
                        Assert.AreEqual(points[i].x, shown.Rects[i].center.x, 0.5f, label + " gauge " + i + " centred over its door");
                        Assert.Greater(shown.Rects[i].yMin, points[i].y, label + " gauge " + i + " above its door");
                        Assert.Less(shown.Rects[i].yMin - points[i].y, m.GaugeSize.y, label + " gauge " + i + " just above, not a row up");
                    }
                }
            }
        }

        [Test]
        public void CrowdedDoors_StackOrSlideButNeverOverlapOrClip()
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
                        Assert.AreEqual(FacilityHud.MaxRamps, result, tag + ": every ramp keeps its gauge");
                        AssertClear(m, shown, FacilityHud.MaxRamps, null, 0, tag);
                    }
                }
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

                // Doors along the top band (under the ramp summary and the card) and the bottom band
                // (over the buttons): the gauges find room and cover none of them.
                float[] heights = { 0.05f, 0.5f, 0.92f };
                for (var h = 0; h < heights.Length; h++)
                {
                    var points = Doors(m, FacilityHud.MaxRamps, m.GaugeSize.x * 0.5f, heights[h]);
                    var result = Layout(m, points, FacilityHud.MaxRamps, avoid, avoid.Length, out var shown);
                    var tag = label + " height " + heights[h];
                    Assert.Greater(result, 0, tag);
                    AssertClear(m, shown, FacilityHud.MaxRamps, avoid, avoid.Length, tag);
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
            placed = new Placed();
            var blocked = new Rect[avoidCount + FacilityHud.MaxRamps];
            var order = new int[FacilityHud.MaxRamps];
            return FacilityHudLayout.LayoutGauges(m, points, count, m.GaugeSize, avoid, avoidCount, blocked, order, placed.Rects, placed.Shown);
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
