using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 21 Dec: a city name that would sit under the floating tab bar or the top chips is hidden, its dot
    /// stays, and the name comes back when the map moves it clear. The owner's frame: 844×390, the map moved as far
    /// north as it goes (camera y 77.90, size 10.24), Mersin, Adana, Gaziantep, Şanlıurfa and Antalya drawn under
    /// the tab bar. Engine-free: the names are placed with the layer's own rules (<see cref="MapCityLabelLod.Place"/>,
    /// then <see cref="MapCityLabelLod.HideUnderChrome"/>) over the HUD rectangles of <see cref="MapPlayArea.Chrome"/>.
    /// <c>MapCityMarksTests.Names_HideUnderTheTabBarAndTheTopChips_WhenTheMapIsMovedNorth_AndComeBack</c> checks
    /// the same on the scene's layer.
    /// </summary>
    public sealed class MapCityNameChromeTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(1920f, 1080f)
        };

        static readonly string[] OwnersCities =
        {
            "tr-33-mersin",
            "tr-01-adana",
            "tr-27-gaziantep",
            "tr-63-sanliurfa",
            "tr-07-antalya"
        };

        // A name's size without the font (the font needs Unity): about 0.55 em a letter at the 13 pt city size, the
        // 2 pt ends the layer keeps, and the 16 pt line. A quiet dot's reach and the clear radius are the layer's
        // (MapMarkerLayer.NameReach, NameClearRadius) from MapCityMarks' points: the layer's statics need Unity.
        const float NamePoints = 13f;
        const float LetterShare = 0.55f;
        const float LinePoints = 16f;

        sealed class Frame
        {
            public int Count;
            public Vector2[] Screen;
            public bool[] Eligible;
            public Vector2[] Half;
            public int[] Order;
            public int[] Side;
            public bool[] Open;
            public Vector2[] Center;
            public float[] Reach;
            public Rect[] Obstacles;
            public Rect[] Chrome;
            public Rect TopBand;
            public Rect TabBar;
            public Rect Viewport;
            public float Clear;
            public float Point;
            public int MaxTier = 2;
        }

        [Test]
        public void Chrome_IsWhatTheFreeMapLeavesOut()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var screen = Screens[s];
                var safe = new Rect(0f, 0f, screen.x, screen.y);
                var point = UiScale.Factor(screen.y);
                MapPlayArea.Chrome(screen.x, screen.y, safe, point, out var top, out var bar);
                var free = MapPlayArea.FreeMap(screen.x, screen.y, safe, point);
                var gap = MapPlayArea.HudGapPoints * point;
                var label = screen.ToString();
                Assert.AreEqual(top.yMin - gap, free.yMax, 0.01f, label + " the free map stops under the top chips");
                Assert.AreEqual(bar.yMax + gap, free.yMin, 0.01f, label + " the free map starts above the tab bar");
                Assert.AreEqual(UiMetrics.TopBand * point, top.height, 0.01f, label);
                Assert.AreEqual(screen.y, top.yMax, 0.01f, label);
                Assert.AreEqual(UiMetrics.TabBarWidth * point, bar.width, 0.01f, label);
                Assert.AreEqual(UiMetrics.TabBarHeight * point, bar.height, 0.01f, label);
                Assert.AreEqual(UiMetrics.Edge * point, bar.yMin, 0.01f, label + " 8 pt above the lower edge");
                Assert.AreEqual(screen.x * 0.5f, bar.center.x, 0.01f, label + " centred");
            }
        }

        /// <summary>The chrome against the HUD as laid out on the running screen (needs Unity: device density).</summary>
        [Test]
        public void Chrome_MatchesTheDrawnTabBarAndTopChips()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var screen = Screens[s];
                var safe = new Rect(0f, 0f, screen.x, screen.y);
                MapPlayArea.Chrome(screen.x, screen.y, safe, UiScale.Screen(screen.y), out var top, out var bar);
                var drawn = AppTabBarLayout.Evaluate(screen.x, screen.y, safe).Bar;
                var header = MapCommandLayout.Evaluate(screen.x, screen.y, safe, false).Header;
                var label = screen.ToString();
                Assert.AreEqual(drawn.xMin, bar.xMin, 0.01f, label + " tab bar");
                Assert.AreEqual(drawn.yMin, bar.yMin, 0.01f, label + " tab bar");
                Assert.AreEqual(drawn.width, bar.width, 0.01f, label + " tab bar");
                Assert.AreEqual(drawn.height, bar.height, 0.01f, label + " tab bar");
                Assert.AreEqual(header.yMin, top.yMin, 0.01f, label + " top chips");
            }
        }

        [Test]
        public void HideUnderChrome_ClosesOnlyNamesThatOverlap()
        {
            var open = new[] { true, true, true, true, false };
            var center = new[]
            {
                new Vector2(100f, 30f), // inside the bar
                new Vector2(100f, 70f), // its lower edge touches the bar's top: stays
                new Vector2(100f, 385f), // under the top band
                new Vector2(400f, 200f), // clear
                new Vector2(100f, 30f) // closed already
            };
            var half = new[] { new Vector2(20f, 8f), new Vector2(20f, 10f), new Vector2(20f, 8f), new Vector2(20f, 8f), new Vector2(20f, 8f) };
            var side = new[] { 0, 1, 2, 3, -1 };
            var chrome = new[] { new Rect(0f, 360f, 844f, 30f), new Rect(50f, 12f, 200f, 48f) };
            var hidden = MapCityLabelLod.HideUnderChrome(5, open, center, half, side, chrome, 2);
            Assert.AreEqual(2, hidden);
            CollectionAssert.AreEqual(new[] { false, true, false, true, false }, open);
            CollectionAssert.AreEqual(new[] { -1, 1, -1, 3, -1 }, side);
            Assert.AreEqual(0, MapCityLabelLod.HideUnderChrome(5, open, center, half, side, chrome, 0), "no chrome, nothing hidden");
            Assert.AreEqual(0, MapCityLabelLod.HideUnderChrome(5, open, center, half, side, null, 2));
        }

        /// <summary>
        /// The owner's frame: with the tab bar missing from what the names avoid (the state the owner saw), the
        /// owner's names sit under it (here Şanlıurfa's makes way for Gaziantep's); the chrome pass hides them all.
        /// </summary>
        [Test]
        public void OwnersFrame_NamesUnderTheTabBarHide_EvenWhenThePlacementMissedTheBar()
        {
            var screen = Screens[0];
            var frame = NewFrame(screen);
            North(screen, out var center, out var size);
            Assert.AreEqual(77.90f, center.y, 0.01f, "the owner's camera y");
            Assert.AreEqual(10.24f, size, 0.01f, "the owner's camera size");

            // Without the bar among what the names avoid and without the pass, the owner's names sit under it.
            Place(frame, screen, center, size, 0, false);
            var wasUnder = new bool[OwnersCities.Length];
            var under = 0;
            for (var c = 0; c < OwnersCities.Length; c++)
            {
                var i = MapCities.IndexOf(OwnersCities[c]);
                Assert.GreaterOrEqual(i, 0, OwnersCities[c]);
                Assert.Less(frame.Screen[i].y, frame.TabBar.yMax, OwnersCities[c] + " its dot is at the bar's height");
                wasUnder[c] = frame.Open[i] && Overlaps(frame, i, frame.TabBar);
                if (wasUnder[c])
                    under++;
            }

            Assert.GreaterOrEqual(under, 4, "the owner's frame: Mersin, Adana, Gaziantep and Antalya under the tab bar");

            // The same placement with the chrome pass: every name under the bar or the top chips is hidden.
            Place(frame, screen, center, size, 0, true);
            AssertClear(frame, "844x390 north, bar missed");
            for (var c = 0; c < OwnersCities.Length; c++)
            {
                if (wasUnder[c])
                    Assert.IsFalse(frame.Open[MapCities.IndexOf(OwnersCities[c])], OwnersCities[c] + " its name is hidden");
            }

            // With the bar to avoid as well (the layer's normal case) no name is under the chrome either.
            Place(frame, screen, center, size, 1, true);
            AssertClear(frame, "844x390 north");
        }

        [Test]
        public void MovedNorth_NoNameUnderTheChrome_AndBackAtTheOpeningEveryNameShowsAgain_TwoScreens()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var screen = Screens[s];
                var label = screen.x + "x" + screen.y;
                var safe = new Rect(0f, 0f, screen.x, screen.y);
                var aspect = screen.x / screen.y;
                var point = UiScale.Factor(screen.y);
                MapCameraRig.TurkeyOpening(aspect, screen.x, screen.y, safe, point, out var opening, out var size);

                // The opening as it was: the names the layer placed with the tab bar to avoid, no chrome pass.
                var before = NewFrame(screen);
                Place(before, screen, opening, size, 1, false);
                var shownBefore = CountOpen(before);
                Assert.GreaterOrEqual(shownBefore, 4, label + " names show at the opening");

                // Now with the pass: the same names, in the same places.
                var frame = NewFrame(screen);
                Place(frame, screen, opening, size, 1, true);
                AssertSame(before, frame, label + " opening unchanged");

                North(screen, out var north, out var northSize);
                Assert.AreEqual(size, northSize, 0.0001f, label);
                Place(frame, screen, north, size, 1, true);
                AssertClear(frame, label + " north");
                var hidden = 0;
                for (var i = 0; i < frame.Count; i++)
                {
                    if (frame.Eligible[i] && !frame.Open[i] && frame.TabBar.Contains(frame.Screen[i]))
                        hidden++;
                }

                Assert.Greater(hidden, 0, label + " some names whose dots are under the bar are hidden");

                // Back at the opening every name that showed shows again (a name may keep the side it took).
                Place(frame, screen, opening, size, 1, true);
                AssertClear(frame, label + " back at the opening");
                for (var i = 0; i < frame.Count; i++)
                    Assert.AreEqual(before.Open[i], frame.Open[i], label + " back at the opening: " + MapCities.All[i].Id + " shown");
            }
        }

        static Frame NewFrame(Vector2 screen)
        {
            var count = MapCities.All.Length;
            var safe = new Rect(0f, 0f, screen.x, screen.y);
            var point = UiScale.Factor(screen.y);
            var frame = new Frame
            {
                Count = count,
                Screen = new Vector2[count],
                Eligible = new bool[count],
                Half = new Vector2[count],
                Order = new int[count],
                Side = new int[count],
                Open = new bool[count],
                Center = new Vector2[count],
                Reach = new float[count],
                Obstacles = new Rect[1],
                Chrome = new Rect[2],
                Point = point,
                Clear = (MapCityMarks.JobsPoints * 0.5f + MapCityMarks.ClearGapPoints) * point
            };
            for (var i = 0; i < count; i++)
                frame.Side[i] = -1;
            MapCityLabelLod.PriorityOrder(MapCities.All, null, frame.Order);
            MapPlayArea.Chrome(screen.x, screen.y, safe, point, out frame.TopBand, out frame.TabBar);
            // MapCommandLayout's viewport with the panel closed: the safe area below the top chips' band.
            frame.Viewport = Rect.MinMaxRect(safe.xMin, safe.yMin, safe.xMax, frame.TopBand.yMin);
            frame.Obstacles[0] = frame.TabBar;
            frame.Chrome[0] = frame.TopBand;
            frame.Chrome[1] = frame.TabBar;
            return frame;
        }

        /// <summary>The camera moved as far north as the play area lets it, from the opening.</summary>
        static void North(Vector2 screen, out Vector2 center, out float size)
        {
            var safe = new Rect(0f, 0f, screen.x, screen.y);
            var aspect = screen.x / screen.y;
            MapCameraRig.TurkeyOpening(aspect, screen.x, screen.y, safe, UiScale.Factor(screen.y), out var opening, out size);
            MapPlayArea.Bounds(out _, out var max);
            center = MapPlayArea.Clamp(new Vector2(opening.x, max.y), size, aspect);
        }

        /// <summary>
        /// One placement as the layer does it. <paramref name="obstacles"/> is how many of the frame's obstacles (the
        /// tab bar) the names avoid; <paramref name="pass"/> runs the chrome pass after.
        /// </summary>
        static void Place(Frame frame, Vector2 screen, Vector2 center, float size, int obstacles, bool pass)
        {
            var aspect = screen.x / screen.y;
            var units = MapMarkerLod.UnitsPerPixel(size, screen.y);
            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            MapViewMath.Fit(turkeyMin, turkeyMax, aspect, MapFrames.TurkeyFocusPadding, out _, out var turkeyFrame);
            frame.MaxTier = MapCityLabelLod.MaxTier(size, turkeyFrame, frame.MaxTier);
            var cities = MapCities.All;
            for (var i = 0; i < frame.Count; i++)
            {
                var city = cities[i];
                var world = MapProjection.Project(city.Latitude, city.Longitude);
                frame.Screen[i] = MapMarkerLod.ToScreen(world, center, units, screen.x, screen.y);
                frame.Eligible[i] = MapCityLabelLod.TierShows(city.Tier, false, frame.MaxTier);
                var name = city.NameTr ?? string.Empty;
                var width = name.Length * NamePoints * LetterShare * frame.Point;
                frame.Half[i] = new Vector2(width * 0.5f + MapMarkerLayer.NamePadPoints * frame.Point, LinePoints * frame.Point * 0.5f);
                frame.Reach[i] = (MapCityMarks.QuietPoints * 0.5f + MapCityMarks.NameGapPoints) * frame.Point;
            }

            MapCityLabelLod.Place(
                frame.Count,
                frame.Screen,
                frame.Eligible,
                frame.Half,
                -1,
                frame.Order,
                frame.Viewport,
                frame.Side,
                frame.Open,
                frame.Center,
                frame.Obstacles,
                obstacles,
                frame.Clear,
                frame.Reach);
            if (pass)
                MapCityLabelLod.HideUnderChrome(frame.Count, frame.Open, frame.Center, frame.Half, frame.Side, frame.Chrome, 2);
        }

        static bool Overlaps(Frame frame, int i, Rect rect)
        {
            var c = frame.Center[i];
            var h = frame.Half[i];
            return new Rect(c.x - h.x, c.y - h.y, h.x * 2f, h.y * 2f).Overlaps(rect);
        }

        static void AssertClear(Frame frame, string label)
        {
            for (var i = 0; i < frame.Count; i++)
            {
                if (!frame.Open[i])
                    continue;
                var id = MapCities.All[i].Id;
                Assert.IsFalse(Overlaps(frame, i, frame.TabBar), label + ": " + id + " sits under the tab bar");
                Assert.IsFalse(Overlaps(frame, i, frame.TopBand), label + ": " + id + " sits under the top chips");
            }
        }

        static int CountOpen(Frame frame)
        {
            var shown = 0;
            for (var i = 0; i < frame.Count; i++)
            {
                if (frame.Open[i])
                    shown++;
            }

            return shown;
        }

        static void AssertSame(Frame expected, Frame actual, string label)
        {
            for (var i = 0; i < expected.Count; i++)
            {
                var id = MapCities.All[i].Id;
                Assert.AreEqual(expected.Open[i], actual.Open[i], label + ": " + id + " shown");
                if (!expected.Open[i])
                    continue;
                Assert.AreEqual(expected.Center[i].x, actual.Center[i].x, 0.01f, label + ": " + id + " x");
                Assert.AreEqual(expected.Center[i].y, actual.Center[i].y, 0.01f, label + ": " + id + " y");
            }
        }
    }
}
