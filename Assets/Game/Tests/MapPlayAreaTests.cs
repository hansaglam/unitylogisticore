using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 21 Dec (item 2): the player moves the map only around Türkiye, now 21–51°E and 33–45°N (second and
    /// third requests). The view never shows past that rectangle, the farthest zoom leaves room to move on both axes,
    /// and a pan eases into the edge. Engine-free:
    /// the rig's own pan and zoom steps (<see cref="MapCameraRig.PanStep"/>, <see cref="MapCameraRig.ZoomStep"/>).
    /// </summary>
    public sealed class MapPlayAreaTests
    {
        internal static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f),
            new Vector2(2868f, 1320f),
            new Vector2(1280f, 720f)
        };

        const float Tolerance = 0.0005f;

        [Test]
        public void Bounds_AreTheOwnersRectangle()
        {
            MapPlayArea.Bounds(out var min, out var max);
            Assert.IsTrue(MapProjection.TryUnproject(min, out var south, out var west));
            Assert.IsTrue(MapProjection.TryUnproject(max, out var north, out var east));
            // Owner, 21 Dec (second request): 21°E to 51°E, so the Caspian's west shore shows when the map is moved
            // east. Third request: ~33°N to 45°N, so the map moves up to the Black Sea and down past Cyprus; the south
            // edge is 32.6°N so Cyprus clears the floating tab bar on every phone (manager decision, 21 Dec).
            Assert.AreEqual(21d, west, 0.001d);
            Assert.AreEqual(51d, east, 0.001d);
            Assert.AreEqual(32.6d, south, 0.001d);
            Assert.AreEqual(45d, north, 0.001d);
            var caspianWestShore = MapProjection.Project(40.4d, 49.87d); // Baku
            Assert.Greater(max.x, caspianWestShore.x + 1f, "the Caspian's west shore is inside");
            var cyprusSouth = MapProjection.Project(34.56d, 32.95d); // Cape Gata, Cyprus's southern tip
            Assert.Less(min.y, cyprusSouth.y - 1f, "all of Cyprus is inside");
            var crimeaSouth = MapProjection.Project(44.39d, 33.75d); // Crimea's southern tip, across the Black Sea
            Assert.Greater(max.y, crimeaSouth.y + 1f, "the Black Sea is inside up to Crimea");

            // The opening view is framed in the first rectangle (23-49°E, 34-44°N), which lies inside.
            MapPlayArea.OpeningBounds(out var openMin, out var openMax);
            Assert.IsTrue(MapProjection.TryUnproject(openMin, out var openSouth, out var openWest));
            Assert.IsTrue(MapProjection.TryUnproject(openMax, out var openNorth, out var openEast));
            Assert.AreEqual(23d, openWest, 0.001d);
            Assert.AreEqual(49d, openEast, 0.001d);
            Assert.AreEqual(34d, openSouth, 0.001d);
            Assert.AreEqual(44d, openNorth, 0.001d);

            // Türkiye and every one of its 81 provinces lie inside.
            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            Assert.Less(min.x, turkeyMin.x);
            Assert.Less(min.y, turkeyMin.y);
            Assert.Greater(max.x, turkeyMax.x);
            Assert.Greater(max.y, turkeyMax.y);
            for (var i = 0; i < MapCities.All.Length; i++)
            {
                var city = MapProjection.Project(MapCities.All[i].Latitude, MapCities.All[i].Longitude);
                Assert.IsTrue(city.x > min.x && city.x < max.x && city.y > min.y && city.y < max.y, MapCities.All[i].Id);
            }

            Assert.AreEqual(MapScope.Turkey, (MapScope)MapLockedRegions.OpenRegion);
            MapCameraRig.TravelFor(MapScope.Turkey, 1f, 844f, 390f, new Rect(0f, 0f, 844f, 390f), Vector2.zero, Vector2.one, out var travelMin, out var travelMax);
            Assert.AreEqual(min, travelMin);
            Assert.AreEqual(max, travelMax);
        }

        [Test]
        public void FarthestZoom_LeavesRoomToMoveOnBothAxesAndNeverShowsPastIt()
        {
            MapPlayArea.Bounds(out var min, out var max);
            var spanX = max.x - min.x;
            var spanY = max.y - min.y;
            for (var s = 0; s < Screens.Length; s++)
            {
                var aspect = Screens[s].x / Screens[s].y;
                var farthest = MapPlayArea.MaximumOrthographicSize(aspect);
                Assert.AreEqual(farthest, MapCameraRig.MaxSize(MapScope.Turkey, aspect), 0.00001f, Screens[s].ToString());
                Assert.Less(farthest, MapFrames.MaximumOrthographicSize(aspect), Screens[s].ToString());
                Assert.GreaterOrEqual(farthest, MapFrames.MinimumOrthographicSize(aspect), Screens[s].ToString());
                var center = (min + max) * 0.5f;
                Assert.IsTrue(MapPlayArea.Contains(center, farthest, aspect, Tolerance), Screens[s].ToString());

                // Owner, 21 Dec (second request): at the farthest view the map still moves left-right and up-down.
                // Every side keeps at least FarthestPanRoom each way (the lower bound), and the farthest view is never
                // farther than before the area grew taller (FarthestCap, 10.512; manager decision, 21 Dec).
                var room = MapPlayArea.PanRoom(farthest, aspect);
                Assert.GreaterOrEqual(room.x, MapPlayArea.FarthestPanRoom - Tolerance, Screens[s] + " east-west room");
                Assert.GreaterOrEqual(room.y, MapPlayArea.FarthestPanRoom - Tolerance, Screens[s] + " north-south room");
                Assert.LessOrEqual(farthest, MapPlayArea.FarthestCap() + Tolerance, Screens[s] + " never farther than before");
                Assert.AreEqual(10.512f, MapPlayArea.FarthestCap(), 0.001f);
                if (Mathf.Min(room.x, room.y) > MapPlayArea.FarthestPanRoom + 0.001f)
                    Assert.AreEqual(MapPlayArea.FarthestCap(), farthest, 0.0001f, Screens[s] + " the cap limits it");
                else
                    Assert.AreEqual(MapPlayArea.FarthestPanRoom, Mathf.Min(room.x, room.y), 0.001f, Screens[s] + " the room limits it");
                Assert.AreEqual(spanX * 0.5f - farthest * aspect, room.x, 0.001f, Screens[s].ToString());
                Assert.AreEqual(spanY * 0.5f - farthest, room.y, 0.001f, Screens[s].ToString());

                // A pan at the farthest view moves the camera on both axes, and stays inside.
                var w = Screens[s].x;
                var h = Screens[s].y;
                var moved = MapCameraRig.PanStep(MapScope.Turkey, center, new Vector2(-w * 0.2f, -h * 0.2f), farthest, aspect, w, h, new Rect(0f, 0f, w, h), Vector2.zero, Vector2.zero);
                Assert.Greater(moved.x - center.x, 0.1f, Screens[s] + " moves east");
                Assert.Greater(moved.y - center.y, 0.1f, Screens[s] + " moves north");
                Assert.IsTrue(MapPlayArea.Contains(moved, farthest, aspect, Tolerance), Screens[s].ToString());

                // The opening view is never farther than the farthest zoom (a zoom-out from it never jumps in).
                MapCameraRig.TurkeyOpening(aspect, w, h, new Rect(0f, 0f, w, h), UiScale.Factor(h), out _, out var opening);
                Assert.LessOrEqual(opening, farthest + Tolerance, Screens[s] + " opening");
            }

            // On both target screens the cap limits the farthest view: the phones move about 3.9° left-right and
            // about 2.4° up-down there, 16:9 more.
            foreach (var aspect in new[] { 844f / 390f, 1920f / 1080f })
            {
                Assert.AreEqual(MapPlayArea.FarthestCap(), MapPlayArea.MaximumOrthographicSize(aspect), 0.0001f, aspect.ToString());
                var room = MapPlayArea.PanRoom(MapPlayArea.FarthestCap(), aspect);
                Assert.Greater(room.x, 3f, aspect + " east-west room (world units each way)");
                Assert.Greater(room.y, 2.5f, aspect + " north-south room (world units each way)");
            }

            // Zooming out at the farthest view from anywhere goes no farther and stays inside.
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var aspect = w / h;
                var farthest = MapPlayArea.MaximumOrthographicSize(aspect);
                var center = MapPlayArea.Clamp(new Vector2(min.x, max.y), farthest, aspect);
                for (var i = 0; i < 40; i++)
                {
                    MapCameraRig.ZoomStep(MapScope.Turkey, center, farthest, new Vector2(w * 0.1f, h * 0.9f), 0.5f, aspect, w, h, new Rect(0f, 0f, w, h), Vector2.zero, Vector2.zero, out center, out var size);
                    Assert.AreEqual(farthest, size, 0.00001f, Screens[s].ToString());
                    Assert.IsTrue(MapPlayArea.Contains(center, size, aspect, Tolerance), Screens[s].ToString());
                }
            }
        }

        [Test]
        public void RandomPansAndZooms_NeverLeaveTheRectangle()
        {
            var random = new System.Random(2112);
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var aspect = w / h;
                var safe = new Rect(0f, 0f, w, h);
                MapPlayArea.Bounds(out var min, out var max);
                var center = (min + max) * 0.5f;
                var size = MapPlayArea.MaximumOrthographicSize(aspect) * 0.7f;
                for (var step = 0; step < 4000; step++)
                {
                    if (random.NextDouble() < 0.6d)
                    {
                        var delta = new Vector2((float)(random.NextDouble() * 2d - 1d) * w, (float)(random.NextDouble() * 2d - 1d) * h);
                        center = MapCameraRig.PanStep(MapScope.Turkey, center, delta, size, aspect, w, h, safe, Vector2.zero, Vector2.zero);
                    }
                    else
                    {
                        var focus = new Vector2((float)random.NextDouble() * w, (float)random.NextDouble() * h);
                        var factor = (float)(0.3d + random.NextDouble() * 2.2d);
                        MapCameraRig.ZoomStep(MapScope.Turkey, center, size, focus, factor, aspect, w, h, safe, Vector2.zero, Vector2.zero, out center, out size);
                    }

                    var at = Screens[s] + " step " + step;
                    Assert.IsTrue(MapPlayArea.Contains(center, size, aspect, Tolerance), at + " center " + center.ToString("F4") + " size " + size);
                    Assert.LessOrEqual(size, MapPlayArea.MaximumOrthographicSize(aspect) + 0.00001f, at);
                    Assert.GreaterOrEqual(size, MapFrames.MinimumOrthographicSize(aspect) - 0.00001f, at);
                }
            }
        }

        [Test]
        public void Pan_EasesIntoTheEdgeWithoutJitterAndLeavesItAtFullSpeed()
        {
            const float w = 844f;
            const float h = 390f;
            var aspect = w / h;
            var safe = new Rect(0f, 0f, w, h);
            MapPlayArea.Bounds(out var min, out var max);
            var size = MapPlayArea.MaximumOrthographicSize(aspect) * 0.5f;
            var edge = max.x - size * aspect;
            var center = new Vector2((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f);
            // A finger dragging left moves the view east, 30 px a frame.
            var drag = new Vector2(-30f, 0f);
            var full = 30f * size * 2f / h;
            var lastStep = float.MaxValue;
            var reached = -1;
            var slowed = false;
            for (var frame = 0; frame < 400; frame++)
            {
                var next = MapCameraRig.PanStep(MapScope.Turkey, center, drag, size, aspect, w, h, safe, Vector2.zero, Vector2.zero);
                var step = next.x - center.x;
                Assert.GreaterOrEqual(step, 0f, "never backs off: frame " + frame);
                Assert.LessOrEqual(next.x, edge + 0.00001f, "never past the edge: frame " + frame);
                Assert.LessOrEqual(step, lastStep + 0.000001f, "never speeds up towards the edge: frame " + frame);
                Assert.AreEqual(center.y, next.y, 0.000001f);
                if (step < full - 0.000001f && step > 0f)
                    slowed = true;
                lastStep = step;
                center = next;
                if (Mathf.Abs(center.x - edge) < 0.000001f)
                {
                    reached = frame;
                    break;
                }
            }

            Assert.IsTrue(slowed, "the pan slows down before the edge");
            Assert.GreaterOrEqual(reached, 0, "the pan reaches the edge");

            // Resting at the edge: more pushing does not move or shake the view.
            for (var frame = 0; frame < 10; frame++)
                Assert.AreEqual(center, MapCameraRig.PanStep(MapScope.Turkey, center, drag, size, aspect, w, h, safe, Vector2.zero, Vector2.zero));

            // Away from the edge at full speed.
            var back = MapCameraRig.PanStep(MapScope.Turkey, center, -drag, size, aspect, w, h, safe, Vector2.zero, Vector2.zero);
            Assert.AreEqual(full, center.x - back.x, 0.00001f);
        }

        [Test]
        public void ZoomOut_SlowsNearTheFarthestViewAndRestsThere()
        {
            var farthest = MapPlayArea.MaximumOrthographicSize(844f / 390f);
            var size = farthest * 0.5f;
            var last = 0f;
            for (var i = 0; i < 200 && size < farthest; i++)
            {
                var next = MapPlayArea.SoftZoomOut(size, size * 1.25f, farthest);
                Assert.Greater(next, size);
                Assert.LessOrEqual(next, farthest);
                if (size > farthest * (1f - MapPlayArea.SoftZoneShare))
                    Assert.Less(next - size, size * 0.25f, "slowed near the farthest view");
                last = next;
                size = next;
            }

            Assert.AreEqual(farthest, last, 0.00001f);
            Assert.AreEqual(farthest, MapPlayArea.SoftZoomOut(farthest, farthest * 2f, farthest));
            Assert.AreEqual(farthest * 0.4f, MapPlayArea.SoftZoomOut(farthest * 0.5f, farthest * 0.4f, farthest), 0.00001f, "zooming in is not slowed");
        }

        /// <summary>
        /// PlayMode red at 60d092c (MapJobDetailButtonsPlayModeTests:140): "Varışı göster" did not move the camera.
        /// At the opening view the play area leaves the centre almost no room, so Ankara (origin) and Yalova
        /// (destination) both clamped to the same corner. "Show on map" now zooms in just enough to centre the city.
        /// </summary>
        [Test]
        public void ShowOnMap_CentresTheCityInsideThePlayArea_FromTheOpeningView()
        {
            Assert.IsTrue(MapCities.TryGet("tr-06-ankara", out var ankaraCity));
            Assert.IsTrue(MapCities.TryGet("tr-77-yalova", out var yalovaCity));
            var ankara = MapProjection.Project(ankaraCity.Latitude, ankaraCity.Longitude);
            var yalova = MapProjection.Project(yalovaCity.Latitude, yalovaCity.Longitude);
            for (var s = 0; s < Screens.Length; s++)
            {
                var screen = Screens[s];
                var aspect = screen.x / screen.y;
                var safe = new Rect(0f, 0f, screen.x, screen.y);
                MapCameraRig.TurkeyOpening(aspect, screen.x, screen.y, safe, UiScale.Factor(screen.y), out _, out var openingSize);
                var closest = MapFrames.MinimumOrthographicSize(aspect);

                // The cause, in the first play area (23-49°E, 34-44°N, now MapPlayArea.OpeningBounds): at the opening
                // zoom the old focus (zoom kept, centre clamped) took both cities to the same centre on 844×390 and
                // 1920×1080. (The later, larger areas leave more room, so the clamp alone now centres some cities; the
                // focus below centres every one of them either way.)
                if (s < 2)
                {
                    MapPlayArea.OpeningBounds(out var firstMin, out var firstMax);
                    var keptAnkara = MapViewMath.ClampCenter(ankara, openingSize, aspect, firstMin, firstMax);
                    var keptYalova = MapViewMath.ClampCenter(yalova, openingSize, aspect, firstMin, firstMax);
                    Assert.Less(Vector2.Distance(keptAnkara, keptYalova), 0.01f, screen + " the old focus could not move");
                }

                Focus(ankara, openingSize, aspect, screen, out var atAnkara, out var ankaraSize);
                Assert.AreEqual(ankara.x, atAnkara.x, Tolerance, screen + " Ankara centred");
                Assert.AreEqual(ankara.y, atAnkara.y, Tolerance, screen + " Ankara centred");
                Assert.LessOrEqual(ankaraSize, openingSize + Tolerance, screen + " it never zooms out");
                Assert.IsTrue(MapPlayArea.Contains(atAnkara, ankaraSize, aspect, Tolerance), screen.ToString());

                Focus(yalova, ankaraSize, aspect, screen, out var atYalova, out var yalovaSize);
                Assert.AreEqual(yalova.x, atYalova.x, Tolerance, screen + " Yalova centred");
                Assert.AreEqual(yalova.y, atYalova.y, Tolerance, screen + " Yalova centred");
                Assert.Greater(Vector2.Distance(atAnkara, atYalova), 0.01f, screen + " the camera moved to the destination");
                Assert.GreaterOrEqual(yalovaSize, closest - Tolerance, screen.ToString());
                Assert.IsTrue(MapPlayArea.Contains(atYalova, yalovaSize, aspect, Tolerance), screen.ToString());

                // Every province from the opening view: inside the play area, never past the closest zoom, the city
                // on screen, and centred wherever the closest zoom allows it.
                for (var i = 0; i < MapCities.All.Length; i++)
                {
                    var city = MapProjection.Project(MapCities.All[i].Latitude, MapCities.All[i].Longitude);
                    var id = screen + " " + MapCities.All[i].Id;
                    Focus(city, openingSize, aspect, screen, out var center, out var size);
                    Assert.IsTrue(MapPlayArea.Contains(center, size, aspect, Tolerance), id);
                    Assert.LessOrEqual(size, openingSize + Tolerance, id);
                    Assert.GreaterOrEqual(size, closest - Tolerance, id);
                    Assert.LessOrEqual(Mathf.Abs(city.x - center.x), size * aspect, id + " on screen");
                    Assert.LessOrEqual(Mathf.Abs(city.y - center.y), size, id + " on screen");
                    if (size > closest + Tolerance)
                        Assert.Less(Vector2.Distance(city, center), Tolerance, id + " centred");
                }
            }

            // Other scopes keep the zoom, as before (no screen: the world limits without the HUD's bleed).
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapCameraRig.FocusStep(MapScope.World, ankara, 40f, 844f / 390f, 0f, 0f, default, worldMin, worldMax, out var worldCenter, out var worldSize);
            Assert.AreEqual(40f, worldSize);
            Assert.AreEqual(MapViewMath.ClampCenter(ankara, 40f, 844f / 390f, worldMin, worldMax), worldCenter);
        }

        static void Focus(Vector2 city, float size, float aspect, Vector2 screen, out Vector2 newCenter, out float newSize)
        {
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapCameraRig.FocusStep(MapScope.Turkey, city, size, aspect, screen.x, screen.y, new Rect(0f, 0f, screen.x, screen.y), worldMin, worldMax, out newCenter, out newSize);
        }

        [Test]
        public void OtherScopes_KeepTheWorldLimits()
        {
            var aspect = 844f / 390f;
            Assert.AreEqual(MapFrames.MaximumOrthographicSize(aspect), MapCameraRig.MaxSize(MapScope.World, aspect));
            Assert.AreEqual(MapFrames.MaximumOrthographicSize(aspect), MapCameraRig.MaxSize(MapScope.Europe, aspect));
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapCameraRig.TravelFor(MapScope.Europe, 10f, 844f, 390f, new Rect(0f, 0f, 844f, 390f), worldMin, worldMax, out var min, out var max);
            Assert.AreEqual(worldMin, min);
            Assert.AreEqual(worldMax, max);
        }
    }
}
