using System.Collections.Generic;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 28 Dec (seen four times in the simulator): when the first-run guide opened, the map had slid east and the
    /// headquarters (Adana) lay under the guide's card or off the screen. Neither guide moved the camera: they opened over
    /// the view the headquarters screen left (the city and its neighbours framed left of that screen's own card) or over
    /// the opening view, and their cards stand in the middle above the tab bar. At its first step a guide now brings the
    /// headquarters into the map its card leaves free (<see cref="MapGuideFocus"/>).
    /// </summary>
    public sealed class MapGuideFocusTests
    {
        // Phones in landscape in pixels, with their density and safe-area insets (left/right, bottom), and a desktop
        // (a density so high the phone cap does nothing).
        static readonly float[][] Screens =
        {
            new[] { 2532f, 1170f, 460f, 141f, 63f },
            new[] { 2796f, 1290f, 460f, 177f, 63f },
            new[] { 1334f, 750f, 326f, 0f, 0f },
            new[] { 2400f, 1080f, 401f, 80f, 0f },
            new[] { 1920f, 1080f, 100000f, 0f, 0f }
        };

        float _dpi;

        [SetUp]
        public void SetUp()
        {
            _dpi = UiScale.TestDpi;
        }

        [TearDown]
        public void TearDown()
        {
            UiScale.TestDpi = _dpi;
        }

        static Rect Safe(float[] s) => new Rect(s[3], s[4], s[0] - s[3] * 2f, s[1] - s[4]);

        static float Point(float[] s)
        {
            UiScale.TestDpi = s[2];
            return UiScale.Screen(s[1]);
        }

        static Vector2 Where(Vector2 world, Vector2 center, float size, float[] s)
        {
            return MapMarkerLod.ToScreen(world, center, MapMarkerLod.UnitsPerPixel(size, s[1]), s[0], s[1]);
        }

        /// <summary>The view the headquarters screen leaves on "Done": the city and two neighbours left of its card.</summary>
        static void HeadquartersView(int index, float[] s, out Vector2 center, out float size)
        {
            var w = s[0];
            var h = s[1];
            var safe = Safe(s);
            var point = Point(s);
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapCameraRig.TurkeyOpening(w / h, w, h, safe, point, out var opening, out var openingSize);
            Nearest(index, out var first, out var second);
            var points = new Vector2[3];
            var count = MapHeadquartersPanel.FramePoints(index, first, second, points);
            var window = MapHeadquartersLayout.MapWindow(w, h, safe, point);
            MapCameraRig.FrameStep(MapScope.Turkey, points, count, openingSize, w / h, w, h, safe, window, worldMin, worldMax, out center, out size);
        }

        static void Nearest(int index, out string first, out string second)
        {
            var home = MapProjection.Project(MapCities.All[index].Latitude, MapCities.All[index].Longitude);
            var best = float.MaxValue;
            var next = float.MaxValue;
            first = "";
            second = "";
            for (var i = 0; i < MapCities.All.Length; i++)
            {
                if (i == index)
                    continue;
                var d = (MapProjection.Project(MapCities.All[i].Latitude, MapCities.All[i].Longitude) - home).sqrMagnitude;
                if (d < best)
                {
                    next = best;
                    second = first;
                    best = d;
                    first = MapCities.All[i].Id;
                }
                else if (d < next)
                {
                    next = d;
                    second = MapCities.All[i].Id;
                }
            }
        }

        static IEnumerable<int> TurkishCities()
        {
            for (var i = 0; i < MapCities.All.Length; i++)
            {
                if (MapCities.All[i].Id.StartsWith("tr-"))
                    yield return i;
            }
        }

        [Test]
        public void Windows_AreTheMapAroundTheCard_WithRoomForTheDotAndItsName()
        {
            var free = Rect.MinMaxRect(100f, 100f, 1100f, 700f);
            var card = Rect.MinMaxRect(400f, 250f, 800f, 400f);
            var into = new Rect[MapGuideFocus.MaxWindows];
            var count = MapGuideFocus.Windows(free, card, 1f, into);
            Assert.AreEqual(4, count, "above, below, left and right of the card");
            var side = MapCommandShell.CityNameRoomPoints + UiMetrics.Edge;
            // The name stands above the dot: under it only the rings need room.
            var below = MapCityMarks.OuterRingPoints * 0.5f + UiMetrics.Edge * 0.5f;
            var top = MapCityMarks.OuterRingPoints * 0.5f + MapMarkerLayer.SelectedName.Line;
            Assert.AreEqual(Rect.MinMaxRect(100f + side, 400f + below, 1100f - side, 700f - top), into[0], "above");
            Assert.AreEqual(Rect.MinMaxRect(100f + side, 100f + below, 1100f - side, 250f - top), into[1], "below");
            Assert.AreEqual(Rect.MinMaxRect(100f + side, 100f + below, 400f - side, 700f - top), into[2], "left");
            Assert.AreEqual(Rect.MinMaxRect(800f + side, 100f + below, 1100f - side, 700f - top), into[3], "right");
            for (var i = 0; i < count; i++)
                Assert.IsFalse(into[i].Overlaps(card), "window " + i + " stays off the card");

            // A thin strip of map under the card is no window; a card off the map leaves all of it.
            Assert.AreEqual(3, MapGuideFocus.Windows(free, Rect.MinMaxRect(400f, 110f, 800f, 400f), 1f, into));
            Assert.AreEqual(1, MapGuideFocus.Windows(free, Rect.MinMaxRect(0f, 0f, 90f, 90f), 1f, into));
            Assert.AreEqual(Rect.MinMaxRect(100f + side, 100f + below, 1100f - side, 700f - top), into[0]);
            Assert.AreEqual(0, MapGuideFocus.Windows(free, card, 1f, null));
        }

        [Test]
        public void TheWindow_KeepsTheZoomFirst_ThenTakesTheShortestSlide()
        {
            var s = Screens[4];
            var w = s[0];
            var h = s[1];
            var safe = Safe(s);
            var point = Point(s);
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapCameraRig.TurkeyOpening(w / h, w, h, safe, point, out var center, out var size);
            Assert.IsTrue(MapCities.TryGet("tr-06-ankara", out var ankara));
            var points = new[] { MapProjection.Project(ankara.Latitude, ankara.Longitude) };
            var at = Where(points[0], center, size, s);

            // Two windows beside the city: the nearer one wins.
            var near = Rect.MinMaxRect(at.x + 40f, at.y - 40f, at.x + 140f, at.y + 40f);
            var far = Rect.MinMaxRect(at.x - 400f, at.y - 40f, at.x - 300f, at.y + 40f);
            Assert.AreEqual(1, MapCameraRig.RevealAnyStep(MapScope.Turkey, points, 1, center, size, w / h, w, h, safe, new[] { far, near }, 2, worldMin, worldMax, out var to, out var zoom));
            Assert.AreEqual(size, zoom, "a slide, no zoom");
            var slack = Rect.MinMaxRect(near.xMin - 1.5f, near.yMin - 1.5f, near.xMax + 1.5f, near.yMax + 1.5f);
            Assert.IsTrue(slack.Contains(Where(points[0], to, zoom, s)), "the city lands in the near window");

            // The city already in a window: nothing moves.
            var around = Rect.MinMaxRect(at.x - 50f, at.y - 50f, at.x + 50f, at.y + 50f);
            Assert.AreEqual(1, MapCameraRig.RevealAnyStep(MapScope.Turkey, points, 1, center, size, w / h, w, h, safe, new[] { far, around }, 2, worldMin, worldMax, out to, out zoom));
            Assert.AreEqual(center, to);
            Assert.AreEqual(size, zoom);

            // No window, or only empty ones: -1 and the same view.
            Assert.AreEqual(-1, MapCameraRig.RevealAnyStep(MapScope.Turkey, points, 1, center, size, w / h, w, h, safe, new[] { new Rect(10f, 10f, 0f, 0f) }, 1, worldMin, worldMax, out to, out zoom));
            Assert.AreEqual(center, to);
            Assert.AreEqual(size, zoom);
        }

        [Test]
        public void AdanaAfterTheHeadquartersScreen_LayUnderTheGuidesCard_AndNowComesOutFromUnderIt()
        {
            var s = Screens[0];
            var w = s[0];
            var h = s[1];
            var safe = Safe(s);
            var point = Point(s);
            var index = MapCities.IndexOf("tr-01-adana");
            Assert.GreaterOrEqual(index, 0);
            var city = MapProjection.Project(MapCities.All[index].Latitude, MapCities.All[index].Longitude);
            MapCameraRig.TurkeyOpening(w / h, w, h, safe, point, out var opening, out _);
            HeadquartersView(index, s, out var center, out var size);
            Assert.Greater(center.x, opening.x, "the headquarters screen slid the map east of the opening view");
            var card = AppTutorialLayout.Evaluate(w, h, safe, AppTab.WorldMap).Card;
            Assert.IsTrue(card.Contains(Where(city, center, size, s)), "the root cause: the guide opened with Adana under its card");

            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            Assert.IsTrue(MapGuideFocus.Step(MapScope.Turkey, city, center, size, w, h, safe, point, card, worldMin, worldMax, out var to, out var zoom));
            Assert.IsFalse(card.Contains(Where(city, to, zoom, s)), "Adana is beside the card now");
        }

        [Test]
        public void EveryHeadquarters_ShowsClearOfTheTourCardAndTheStrip_OnEveryScreen()
        {
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            var failures = new List<string>();
            var checkedCount = 0;
            foreach (var s in Screens)
            {
                var w = s[0];
                var h = s[1];
                var safe = Safe(s);
                var point = Point(s);
                var free = MapPlayArea.FreeMap(w, h, safe, point);
                var ring = MapCityMarks.OuterRingPoints * 0.5f * point;
                var cards = new[]
                {
                    AppTutorialLayout.Evaluate(w, h, safe, AppTab.WorldMap).Card,
                    MapFirstJobGuide.StripBox(w, h, safe, point, false, false),
                    MapFirstJobGuide.StripBox(w, h, safe, point, false, true)
                };
                MapCameraRig.TurkeyOpening(w / h, w, h, safe, point, out var opening, out var openingSize);
                foreach (var index in TurkishCities())
                {
                    var id = MapCities.All[index].Id;
                    var city = MapProjection.Project(MapCities.All[index].Latitude, MapCities.All[index].Longitude);
                    HeadquartersView(index, s, out var framed, out var framedSize);
                    var starts = new[] { (framed, framedSize, "after the headquarters screen"), (opening, openingSize, "from the opening view") };
                    for (var c = 0; c < cards.Length; c++)
                    {
                        var card = cards[c];
                        var covered = Rect.MinMaxRect(card.xMin - ring, card.yMin - ring, card.xMax + ring, card.yMax + ring);
                        foreach (var (center, size, from) in starts)
                        {
                            checkedCount++;
                            var label = id + " " + w + "x" + h + " card " + c + " " + from;
                            if (!MapGuideFocus.Step(MapScope.Turkey, city, center, size, w, h, safe, point, card, worldMin, worldMax, out var to, out var zoom))
                            {
                                failures.Add(label + ": no view");
                                continue;
                            }

                            var at = Where(city, to, zoom, s);
                            if (covered.Contains(at))
                                failures.Add(label + ": under the card at " + at);
                            else if (!Rect.MinMaxRect(free.xMin - 1.5f, free.yMin - 1.5f, free.xMax + 1.5f, free.yMax + 1.5f).Contains(at))
                                failures.Add(label + ": off the free map at " + at);
                        }
                    }
                }
            }

            Assert.Greater(checkedCount, 81 * 3 * 2 * 4);
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
