using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Akış-2 (2), owner's Play at dac6e41 (2a): with Konya chosen at 844x390 the two lit free neighbours sat under the
    /// headquarters panel (Aksaray at its edge, Karaman hidden). Choosing a city now frames it and both neighbours in
    /// the map left of the panel; pure, at 844x390 and 1920x1080, from the opening view and from the closest zoom,
    /// for Konya and for cities on each border.
    /// </summary>
    public sealed class MapHeadquartersFramingTests
    {
        static readonly string[][] Triples =
        {
            new[] { "tr-42-konya", "tr-70-karaman", "tr-68-aksaray" },
            new[] { "tr-30-hakkari", "tr-65-van", "tr-73-sirnak" },
            new[] { "tr-22-edirne", "tr-39-kirklareli", "tr-59-tekirdag" },
            new[] { "tr-31-hatay", "tr-80-osmaniye", "tr-01-adana" },
            new[] { "tr-57-sinop", "tr-37-kastamonu", "tr-55-samsun" },
            new[] { "tr-75-ardahan", "tr-36-kars", "tr-08-artvin" }
        };

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void ChosenCityAndBothNeighbours_ShowLeftOfThePanel(float width, float height)
        {
            var safe = new Rect(0f, 0f, width, height);
            var point = UiScale.Factor(height);
            var aspect = width / height;
            var card = MapHeadquartersLayout.Evaluate(width, height, safe, point).Card;
            var window = MapHeadquartersLayout.MapWindow(width, height, safe, point);
            Assert.LessOrEqual(window.xMax, card.xMin, "the window ends left of the panel");
            Assert.Greater(window.width, 48f * point, "room to show them");
            MapPlayArea.OpeningFrame(aspect, width, height, MapPlayArea.FreeMap(width, height, safe, point), out _, out var opening);
            var starts = new[] { opening, MapFrames.MinimumOrthographicSize(aspect) };
            var points = new Vector2[3];
            foreach (var triple in Triples)
            {
                foreach (var start in starts)
                {
                    var label = triple[0] + " " + width + "x" + height + " from size " + start;
                    var count = MapHeadquartersPanel.FramePoints(MapCities.IndexOf(triple[0]), triple[1], triple[2], points);
                    Assert.AreEqual(3, count, label);
                    Assert.IsTrue(
                        MapCameraRig.FrameStep(MapScope.Turkey, points, count, start, aspect, width, height, safe, window, Vector2.zero, Vector2.zero, out var center, out var size),
                        label);
                    Assert.GreaterOrEqual(size, MapFrames.MinimumOrthographicSize(aspect) - 0.0001f, label + " never past the closest zoom");
                    Assert.LessOrEqual(size, MapCameraRig.MaxSize(MapScope.Turkey, aspect) + 0.0001f, label);
                    var units = MapMarkerLod.UnitsPerPixel(size, height);
                    for (var i = 0; i < count; i++)
                    {
                        var at = MapMarkerLod.ToScreen(points[i], center, units, width, height);
                        Assert.IsTrue(window.Contains(at), label + " " + triple[i] + " at " + at + " in " + window);
                        Assert.IsFalse(card.Contains(at), label + " " + triple[i] + " not under the panel");
                    }
                }
            }
        }

        /// <summary>First minutes (31 Dec): the choice comes close to its region; Van lay under the panel, so there the cities alone.</summary>
        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void ChosenCity_ComesClose_AndStaysLeftOfThePanel(float width, float height)
        {
            var safe = new Rect(0f, 0f, width, height);
            var point = UiScale.Factor(height);
            var aspect = width / height;
            var window = MapHeadquartersLayout.MapWindow(width, height, safe, point);
            var points = new Vector2[5];
            var close = 0;
            for (var i = 0; i < MapCities.All.Length; i++)
            {
                var id = MapCities.All[i].Id;
                var count = MapHeadquartersPanel.FramePoints(i, "", "", points);
                foreach (var triple in Triples)
                {
                    if (triple[0] == id)
                        count = MapHeadquartersPanel.FramePoints(i, triple[1], triple[2], points);
                }

                var region = MapHeadquartersPanel.AddRegion(points, count);
                if (MapCameraRig.FrameClose(MapScope.Turkey, points, region, aspect, width, height, safe, window, Vector2.zero, Vector2.zero, out var center, out var size))
                    close++;
                else
                    Assert.IsTrue(MapCameraRig.FrameClose(MapScope.Turkey, points, count, aspect, width, height, safe, window, Vector2.zero, Vector2.zero, out center, out size), id);
                var at = MapMarkerLod.ToScreen(points[0], center, MapMarkerLod.UnitsPerPixel(size, height), width, height);
                Assert.IsTrue(window.Contains(at), id + " at " + at + " in " + window);
                Assert.Less(size, MapCameraRig.MaxSize(MapScope.Turkey, aspect), id + ": nearer than the whole country");
            }

            Assert.Greater(close, MapCities.All.Length / 2, "most cities show with their region");
        }

        [Test]
        public void WithoutThePreview_TheCityAloneIsFramed_AndUnknownNeighboursAreLeftOut()
        {
            var points = new Vector2[3];
            var konya = MapCities.IndexOf("tr-42-konya");
            Assert.AreEqual(1, MapHeadquartersPanel.FramePoints(konya, "", "", points));
            Assert.AreEqual(2, MapHeadquartersPanel.FramePoints(konya, "tr-70-karaman", "not-a-city", points));
            Assert.AreEqual(0, MapHeadquartersPanel.FramePoints(-1, "tr-70-karaman", "tr-68-aksaray", points));
        }

        [Test]
        public void AtAZoomThatAlreadyShowsThem_OnlyTheCentreMoves()
        {
            const float width = 1920f;
            const float height = 1080f;
            var safe = new Rect(0f, 0f, width, height);
            var point = UiScale.Factor(height);
            var window = MapHeadquartersLayout.MapWindow(width, height, safe, point);
            var points = new Vector2[3];
            var count = MapHeadquartersPanel.FramePoints(MapCities.IndexOf("tr-42-konya"), "tr-70-karaman", "tr-68-aksaray", points);
            var aspect = width / height;
            Assert.IsTrue(MapCameraRig.FrameStep(MapScope.Turkey, points, count, MapFrames.MinimumOrthographicSize(aspect), aspect, width, height, safe, window, Vector2.zero, Vector2.zero, out _, out var close));
            var kept = close * 1.5f;
            Assert.IsTrue(MapCameraRig.FrameStep(MapScope.Turkey, points, count, kept, aspect, width, height, safe, window, Vector2.zero, Vector2.zero, out _, out var size));
            Assert.AreEqual(kept, size, 0.0001f, "the player's zoom stays when the three fit at it");
        }
    }
}
