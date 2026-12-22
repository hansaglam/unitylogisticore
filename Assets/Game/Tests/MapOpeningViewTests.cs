using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 21 Dec (item 3): the map opens on the whole of Türkiye with a little room at the edges, a little
    /// farther out than before, and at 844×390 the top chips and the floating tab bar do not cover it. The opening
    /// view stays inside the play area (item 2). Engine-free except <see cref="FreeMap_MatchesTheDrawnTopChipsAndTabBar"/>.
    /// </summary>
    public sealed class MapOpeningViewTests
    {
        static readonly Vector2[] Screens = { new Vector2(844f, 390f), new Vector2(1920f, 1080f) };

        /// <summary>The two owner screens, full and with a phone's notch and home-indicator insets.</summary>
        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 844f, 390f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(47f, 21f, 750f, 369f)
        };

        [Test]
        public void Opening_ShowsAllOfTurkeyClearOfTheHudAndInsideThePlayArea()
        {
            for (var i = 0; i < Safes.Length; i++)
            {
                var screen = i < Screens.Length ? Screens[i] : Screens[0];
                var safe = Safes[i];
                var at = screen + " safe " + safe;
                var aspect = screen.x / screen.y;
                var point = UiScale.Factor(screen.y);
                MapCameraRig.TurkeyOpening(aspect, screen.x, screen.y, safe, point, out var center, out var size);

                Assert.IsTrue(MapPlayArea.Contains(center, size, aspect, 0.0005f), at + " inside the play area");
                Assert.LessOrEqual(size, MapPlayArea.MaximumOrthographicSize(aspect) + 0.00001f, at);

                // Türkiye's extent lies inside the free map: under the top chips' band and above the tab bar.
                var top = safe.yMax - UiMetrics.TopBand * point;
                var bar = Mathf.Max(safe.yMin, UiMetrics.Edge * point) + UiMetrics.TabBarHeight * point;
                MapFrames.Turkey(out var min, out var max);
                var units = MapMarkerLod.UnitsPerPixel(size, screen.y);
                var low = MapMarkerLod.ToScreen(min, center, units, screen.x, screen.y);
                var high = MapMarkerLod.ToScreen(max, center, units, screen.x, screen.y);
                Assert.GreaterOrEqual(low.x, safe.xMin, at + " west");
                Assert.LessOrEqual(high.x, safe.xMax, at + " east");
                Assert.GreaterOrEqual(low.y, bar - 0.5f, at + " clear of the tab bar");
                Assert.LessOrEqual(high.y, top + 0.5f, at + " clear of the top chips");

                // Every province's marker is on the map the HUD leaves free.
                for (var c = 0; c < MapCities.All.Length; c++)
                {
                    var city = MapMarkerLod.ToScreen(MapProjection.Project(MapCities.All[c].Latitude, MapCities.All[c].Longitude), center, units, screen.x, screen.y);
                    Assert.IsTrue(city.x > safe.xMin && city.x < safe.xMax && city.y > bar && city.y < top, at + " " + MapCities.All[c].Id);
                }
            }
        }

        /// <summary>
        /// Owner, 21 Dec (second and third requests): the play area grew to 21-51°E and then to 32.6-45°N, and the
        /// opening view did not change. The
        /// values are the opening at 60d092c (before the area was widened): 844×390, 1920×1080, 844×390 with phone
        /// insets, 932×430, 2868×1320 (both with insets) and 1280×720.
        /// </summary>
        [TestCase(844f, 390f, 0f, 0f, 844f, 390f, 62.30636f, 73.73247f, 10.24156f)]
        [TestCase(1920f, 1080f, 0f, 0f, 1920f, 1080f, 61.5107574f, 73.73247f, 10.24156f)]
        [TestCase(844f, 390f, 47f, 21f, 750f, 369f, 62.8318558f, 73.65019f, 10.4843826f)]
        [TestCase(932f, 430f, 32f, 16f, 868f, 398f, 62.8318558f, 73.939064f, 10.46823f)]
        [TestCase(2868f, 1320f, 186f, 60f, 2496f, 1200f, 62.8318558f, 73.93945f, 10.4427643f)]
        [TestCase(1280f, 720f, 0f, 0f, 1280f, 720f, 61.5107574f, 73.73247f, 10.2415609f)]
        public void Opening_IsTheSameAsBeforeThePlayAreaWasWidened(
            float width,
            float height,
            float safeX,
            float safeY,
            float safeWidth,
            float safeHeight,
            float centerX,
            float centerY,
            float size)
        {
            var aspect = width / height;
            MapCameraRig.TurkeyOpening(aspect, width, height, new Rect(safeX, safeY, safeWidth, safeHeight), UiScale.Factor(height), out var center, out var opening);
            Assert.AreEqual(centerX, center.x, 0.0005f);
            Assert.AreEqual(centerY, center.y, 0.0005f);
            Assert.AreEqual(size, opening, 0.0005f);

            // From the opening the map moves on both axes inside the wider area.
            var room = MapPlayArea.PanRoom(opening, aspect);
            Assert.Greater(room.x, 0.5f);
            Assert.Greater(room.y, 0.5f);
            Assert.IsTrue(MapPlayArea.Contains(center, opening, aspect, 0.0005f));
        }

        [Test]
        public void Opening_KeepsALittleRoomAndIsFartherThanTheOldFrame()
        {
            // The phone is the screen where the old frame sat inside the play area.
            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            MapViewMath.Fit(turkeyMin, turkeyMax, 844f / 390f, MapFrames.TurkeyFocusPadding, out _, out var phoneOld);
            Assert.Less(phoneOld, MapPlayArea.MaximumOrthographicSize(844f / 390f));
            for (var i = 0; i < Screens.Length; i++)
            {
                var screen = Screens[i];
                var safe = new Rect(0f, 0f, screen.x, screen.y);
                var aspect = screen.x / screen.y;
                var point = UiScale.Factor(screen.y);
                MapCameraRig.TurkeyOpening(aspect, screen.x, screen.y, safe, point, out var center, out var size);
                var free = MapPlayArea.FreeMap(screen.x, screen.y, safe, point);
                MapFrames.Turkey(out var min, out var max);
                var units = MapMarkerLod.UnitsPerPixel(size, screen.y);
                var low = MapMarkerLod.ToScreen(min, center, units, screen.x, screen.y);
                var high = MapMarkerLod.ToScreen(max, center, units, screen.x, screen.y);
                // Room on every side of Türkiye inside the free map (the margin), a few pixels at least.
                var room = Mathf.Min(Mathf.Min(low.x - free.xMin, free.xMax - high.x), Mathf.Min(low.y - free.yMin, free.yMax - high.y));
                Assert.GreaterOrEqual(room, 2f, screen + " room " + room);

                // The old opening fitted Türkiye × 1.28 to the whole screen. On the phone the new view is a little
                // farther out. On 1920×1080 the old frame was wider than the first play area allowed (item 2), so the
                // new view is the margin fit there, at most the opening's farthest size. (The opening keeps the first
                // area's cap, OpeningMaximumSize; the larger area of the later requests does not move it.)
                MapViewMath.Fit(min, max, aspect, MapFrames.TurkeyFocusPadding, out _, out var old);
                if (old < MapPlayArea.OpeningMaximumSize(aspect))
                {
                    Assert.Greater(size, old, screen.ToString());
                    Assert.Less(size, old * 1.25f, screen + " only a little farther");
                }
                else
                {
                    Assert.LessOrEqual(size, MapPlayArea.OpeningMaximumSize(aspect), screen.ToString());
                    Assert.LessOrEqual(size, MapPlayArea.MaximumOrthographicSize(aspect), screen.ToString());
                }
            }
        }

        [Test]
        public void FreeMap_LeavesTheTopBandAndTheTabBarOut()
        {
            for (var i = 0; i < Safes.Length; i++)
            {
                var screen = i < Screens.Length ? Screens[i] : Screens[0];
                var safe = Safes[i];
                var point = UiScale.Factor(screen.y);
                var free = MapPlayArea.FreeMap(screen.x, screen.y, safe, point);
                Assert.AreEqual(safe.yMax - UiMetrics.TopBand * point - MapPlayArea.HudGapPoints * point, free.yMax, 0.01f, safe.ToString());
                Assert.AreEqual(Mathf.Max(safe.yMin, UiMetrics.Edge * point) + (UiMetrics.TabBarHeight + MapPlayArea.HudGapPoints) * point, free.yMin, 0.01f, safe.ToString());
                Assert.AreEqual(safe.xMin + UiMetrics.Edge * point, free.xMin, 0.01f, safe.ToString());
                Assert.AreEqual(safe.xMax - UiMetrics.Edge * point, free.xMax, 0.01f, safe.ToString());
            }
        }

        /// <summary>The free map against the HUD as laid out on the running screen (needs Unity: device density).</summary>
        [Test]
        public void FreeMap_MatchesTheDrawnTopChipsAndTabBar()
        {
            for (var i = 0; i < Safes.Length; i++)
            {
                var screen = i < Screens.Length ? Screens[i] : Screens[0];
                var safe = Safes[i];
                var point = UiScale.Screen(screen.y);
                var free = MapPlayArea.FreeMap(screen.x, screen.y, safe, point);
                var above = AppTabBarLayout.Above(screen.x, screen.y, safe);
                var header = MapCommandLayout.Evaluate(screen.x, screen.y, safe, false).Header;
                Assert.GreaterOrEqual(free.yMin, above.yMin, safe + " above the tab bar");
                Assert.LessOrEqual(free.yMax, header.yMin, safe + " below the top chips");
            }
        }
    }
}
